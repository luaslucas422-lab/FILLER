#if PHOTON_UNITY_NETWORKING
using System.Collections;
using Photon.Pun;
using UnityEngine;
using Filler.Audio;
using Filler.Core;
using Filler.Gameplay;
using Filler.Movement;
using Filler.Network;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Filler.Modes
{
    /// <summary>
    /// LOG FLUME: race across the flooded log flume on logs that sink when you touch them.
    /// Touch the water and the thing that lives in it gets you. First to the finish dock wins bonus tickets.
    /// </summary>
    public class LogFlumeMode : GameModeBase
    {
        public override GameModeId Id => GameModeId.LogFlume;

        public SinkingLog[] logs;
        public Transform waterSurface;
        [Tooltip("Area of the flume where touching the water counts (world space).")]
        public Bounds flumeArea = new(Vector3.zero, new Vector3(10f, 4f, 40f));
        public Transform lurker;   // the thing in the water

        bool hooked, splashed;

        void Reset()
        {
            roundSeconds = 180f;
            minPlayers = 1;
            usesFillerAI = false;
        }

        void OnEnable() => StartCoroutine(Hook());
        void OnDisable()
        {
            if (hooked && ArmLocomotion.Local) ArmLocomotion.Local.HandTouched -= OnHandTouched;
            hooked = false;
        }

        IEnumerator Hook()
        {
            while (!ArmLocomotion.Local) yield return null;
            ArmLocomotion.Local.HandTouched += OnHandTouched;
            hooked = true;
        }

        void OnHandTouched(Hand hand, Vector3 point, float speed, Collider col)
        {
            if (!col || !RoundManager.IsPlaying(Id) || LocalCaught) return;
            var log = col.GetComponentInParent<SinkingLog>();
            if (log && !log.IsBusy) photonView.RPC(nameof(RpcSink), RpcTarget.All, log.index);
        }

        [PunRPC]
        void RpcSink(int index)
        {
            if (logs != null && index >= 0 && index < logs.Length && logs[index]) logs[index].Sink();
        }

        // ---------- master ----------

        public override void MasterPrepareRound() => photonView.RPC(nameof(RpcResetLogs), RpcTarget.All);

        [PunRPC]
        void RpcResetLogs()
        {
            if (logs != null) foreach (var l in logs) if (l) l.ResetLog();
        }

        public override void MasterTick()
        {
            if (RoundManager.RoomInt(Props.Winner, -1) >= 0) return;
            foreach (var p in NetworkPlayer.All)
                if (p.IsFinished)
                {
                    PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { Props.Winner, p.Actor } });
                    photonView.RPC(nameof(RpcAnnounce), RpcTarget.All, p.Owner.NickName + " WINS THE FLUME!");
                    break;
                }
        }

        [PunRPC]
        void RpcAnnounce(string msg) => Toast.Show(msg, 3f);

        // ---------- local ----------

        public override void LocalRoundStart() => splashed = false;

        public override void LocalTick()
        {
            var rig = LocalRig.Instance;
            var me = NetworkPlayer.LocalPlayer;
            if (!rig || !me || me.IsCaught || me.IsFinished || splashed || !waterSurface) return;

            float y = waterSurface.position.y;
            Vector3 h = rig.head.position;
            bool inArea = flumeArea.Contains(new Vector3(h.x, flumeArea.center.y, h.z));
            if (!inArea) return;

            Vector3 hit = Vector3.zero;
            bool wet = false;
            if (h.y < y + 0.15f) { wet = true; hit = h; }
            else if (rig.leftHand.position.y < y) { wet = true; hit = rig.leftHand.position; }
            else if (rig.rightHand.position.y < y) { wet = true; hit = rig.rightHand.position; }
            if (!wet) return;

            splashed = true;
            PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { Props.Caught, true } });
            photonView.RPC(nameof(RpcSplash), RpcTarget.All, new Vector3(hit.x, y, hit.z));
            if (Jumpscare.Instance) Jumpscare.Instance.Play();
        }

        [PunRPC]
        void RpcSplash(Vector3 at)
        {
            ProceduralAudio.PlayAt(ProceduralAudio.Splash(), at);
            if (lurker) StartCoroutine(Lunge(at));
        }

        IEnumerator Lunge(Vector3 at)
        {
            lurker.gameObject.SetActive(true);
            float t = 0f;
            while (t < 1.4f)
            {
                t += Time.deltaTime;
                float up = Mathf.Sin(Mathf.Clamp01(t / 1.4f) * Mathf.PI) * 2.2f;
                lurker.position = at + Vector3.up * (up - 1.2f);
                yield return null;
            }
            lurker.gameObject.SetActive(false);
        }

        public override int LocalPayout(out string reason)
        {
            var me = NetworkPlayer.LocalPlayer;
            if (me && me.IsFinished)
            {
                bool won = RoundManager.RoomInt(Props.Winner, -1) == me.Actor;
                reason = won ? "FIRST ACROSS!" : "MADE IT ACROSS";
                return won ? 50 : 20;
            }
            reason = LocalCaught ? "SPLASHED" : "TOO SLOW";
            return 5;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(flumeArea.center, flumeArea.size);
        }
    }
}
#endif
