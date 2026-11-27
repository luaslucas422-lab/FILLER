#if PHOTON_UNITY_NETWORKING
using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using Filler.Core;
using Filler.Movement;
using Filler.Network;

namespace Filler.Safety
{
    /// <summary>
    /// Basic anti-cheat.
    ///  - Master client watches everyone's synced head: impossible speed or teleporting earns strikes; 3 strikes = kicked.
    ///  - The local rig is also speed-capped so a simple speed mod can't go past the limit.
    /// Round teleports (spawns, spectator booth) are ignored for a short grace period.
    /// This stops casual cheats; a determined modder needs a server-authoritative setup to stop fully.
    /// </summary>
    public class AntiCheat : MonoBehaviour
    {
        public float maxSpeed = 16f;          // m/s sustained over a sample
        public float teleportDistance = 9f;   // jump in one sample
        public float sampleInterval = 0.25f;
        public int strikesToKick = 3;
        public float strikeDecaySeconds = 30f;
        public float graceAfterPhaseChange = 3f;
        public float localHardSpeedCap = 12f;

        class Track { public Vector3 pos; public double time; public int strikes; public float lastStrike; }
        readonly Dictionary<int, Track> tracks = new();
        float timer;
        int lastPhase = -1;
        float graceUntil;

        void Update()
        {
            LocalCap();
            if (!PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient) { tracks.Clear(); return; }

            int phase = Modes.RoundManager.Instance ? (int)Modes.RoundManager.Instance.Phase : 0;
            if (phase != lastPhase) { lastPhase = phase; graceUntil = Time.time + graceAfterPhaseChange; tracks.Clear(); }

            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = sampleInterval;

            foreach (var p in NetworkPlayer.All)
            {
                if (p.photonView.IsMine || p.Owner == null) continue;
                int id = p.Actor;
                Vector3 now = p.head.position;
                if (!tracks.TryGetValue(id, out var t))
                {
                    tracks[id] = new Track { pos = now, time = PhotonNetwork.Time };
                    continue;
                }

                float dt = Mathf.Max(0.05f, (float)(PhotonNetwork.Time - t.time));
                float dist = Vector3.Distance(now, t.pos);
                bool caughtTeleport = p.IsCaught; // spectator booth teleport
                if (Time.time > graceUntil && !caughtTeleport && (dist > teleportDistance || dist / dt > maxSpeed))
                {
                    if (Time.time - t.lastStrike > strikeDecaySeconds) t.strikes = 0;
                    t.strikes++;
                    t.lastStrike = Time.time;
                    Debug.LogWarning($"[FILLER AntiCheat] {p.Owner.NickName}: {dist:F1}m in {dt:F2}s (strike {t.strikes})");
                    if (t.strikes >= strikesToKick)
                    {
                        Debug.LogWarning($"[FILLER AntiCheat] kicking {p.Owner.NickName}");
                        PhotonNetwork.CloseConnection(p.Owner);
                    }
                }
                t.pos = now;
                t.time = PhotonNetwork.Time;
            }
        }

        void LocalCap()
        {
            var loco = ArmLocomotion.Local;
            if (!loco) return;
            var rb = loco.GetComponent<Rigidbody>();
            if (!rb) return;
            Vector3 v = rb.GetVelocity();
            float cap = localHardSpeedCap * Mathf.Max(1f, loco.speedMultiplier);
            if (v.magnitude > cap) rb.SetVelocity(v.normalized * cap);
            if (loco.maxJumpSpeed > 8f) loco.maxJumpSpeed = 6.5f; // undo edited values
        }
    }
}
#endif
