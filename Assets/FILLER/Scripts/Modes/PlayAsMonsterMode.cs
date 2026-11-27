#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using Photon.Realtime;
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
    /// BE FILLER: one random player wears the Filler costume and hunts everyone for 2 minutes.
    /// Every 45 seconds a sonar ping shows every survivor through the walls. Caught players watch on the monster cam.
    /// </summary>
    public class PlayAsMonsterMode : GameModeBase
    {
        public override GameModeId Id => GameModeId.PlayAsMonster;

        public Transform monsterSpawn;
        public float sonarInterval = 45f;
        public float tagRange = 0.45f;
        public float monsterSpeedBoost = 1.3f;

        int sonarsSent;
        bool localIsMonster;
        float tagCooldown;

        void Reset()
        {
            roundSeconds = 120f;
            minPlayers = 2;
            usesFillerAI = false;
        }

        // ---------- master ----------

        public override void MasterPrepareRound()
        {
            var list = PhotonNetwork.PlayerList;
            var monster = list[Random.Range(0, list.Length)];
            monster.SetCustomProperties(new Hashtable { { Props.Monster, true } });
            sonarsSent = 0;
            var rm = RoundManager.Instance;
            if (rm.filler) rm.filler.ResetToSpawn();
        }

        public override void MasterTick()
        {
            float t = RoundManager.Instance.SecondsIn;
            if (t >= sonarInterval * (sonarsSent + 1))
            {
                sonarsSent++;
                photonView.RPC(nameof(RpcSonar), RpcTarget.All);
            }
        }

        public override bool MasterIsRoundOver()
        {
            bool anyMonster = false;
            foreach (var p in NetworkPlayer.All) if (p.IsMonster) anyMonster = true;
            // don't end before the monster flag has arrived
            if (!anyMonster) return RoundManager.Instance.SecondsIn > 5f;
            return AllSurvivorsDone();
        }

        [PunRPC]
        void RpcSonar()
        {
            foreach (var p in NetworkPlayer.All)
                if (p.CanBeHunted) SonarPing.Spawn(p.head.position);
            var rig = LocalRig.Instance;
            if (rig) ProceduralAudio.PlayAt(ProceduralAudio.Ping(), rig.head.position, 0.8f, 0f);
            Toast.Show("SONAR PING", 1.5f);
        }

        [PunRPC]
        void RpcRequestTag(int targetActor, PhotonMessageInfo info)
        {
            if (!PhotonNetwork.IsMasterClient) return;
            var hunter = NetworkPlayer.Find(info.Sender.ActorNumber);
            var target = NetworkPlayer.Find(targetActor);
            if (!hunter || !target || !hunter.IsMonster || !target.CanBeHunted) return;
            // sanity check with the synced positions (stops "tag from across the map" mods)
            if (target.DistanceTo(hunter.head.position) > 2.5f &&
                target.DistanceTo(hunter.leftHand.position) > 2.5f &&
                target.DistanceTo(hunter.rightHand.position) > 2.5f) return;
            target.Owner.SetCustomProperties(new Hashtable { { Props.Caught, true } });
            photonView.RPC(nameof(RpcCaught), target.Owner);
        }

        [PunRPC]
        void RpcCaught()
        {
            if (Jumpscare.Instance) Jumpscare.Instance.Play();
        }

        // ---------- local ----------

        public override Transform LocalSpawnPoint()
        {
            var me = NetworkPlayer.LocalPlayer;
            if (me && me.IsMonster && monsterSpawn) return monsterSpawn;
            return base.LocalSpawnPoint();
        }

        public override void LocalRoundStart() => localIsMonster = false;

        public override void LocalTick()
        {
            var me = NetworkPlayer.LocalPlayer;
            var rig = LocalRig.Instance;
            if (!me || !rig) return;

            // the monster flag can arrive a moment after the round starts
            if (me.IsMonster && !localIsMonster)
            {
                localIsMonster = true;
                rig.locomotion.speedMultiplier = monsterSpeedBoost;
                if (monsterSpawn) rig.Teleport(monsterSpawn);
                Toast.Show("YOU ARE FILLER\nTOUCH THEM ALL", 4f);
            }
            if (!me.IsMonster) return;

            tagCooldown -= Time.deltaTime;
            if (tagCooldown > 0f) return;
            foreach (var p in NetworkPlayer.All)
            {
                if (p == me || !p.CanBeHunted) continue;
                float d = Mathf.Min(p.DistanceTo(rig.leftHand.position), p.DistanceTo(rig.rightHand.position));
                d = Mathf.Min(d, p.DistanceTo(rig.head.position));
                if (d < tagRange)
                {
                    photonView.RPC(nameof(RpcRequestTag), RpcTarget.MasterClient, p.Actor);
                    XRInput.Haptic(Hand.Left, 0.8f, 0.1f);
                    XRInput.Haptic(Hand.Right, 0.8f, 0.1f);
                    tagCooldown = 0.4f;
                    break;
                }
            }
        }

        public override void LocalRoundEnd()
        {
            var rig = LocalRig.Instance;
            if (rig) rig.locomotion.speedMultiplier = 1f;
            localIsMonster = false;
        }

        public override Transform MonsterHead()
        {
            foreach (var p in NetworkPlayer.All) if (p.IsMonster) return p.head;
            return null;
        }

        public override int LocalPayout(out string reason)
        {
            var me = NetworkPlayer.LocalPlayer;
            bool survivorsLeft = false;
            foreach (var p in NetworkPlayer.All) if (!p.IsMonster && !p.IsCaught) survivorsLeft = true;

            if (me && me.IsMonster)
            {
                reason = survivorsLeft ? "SOME GOT AWAY" : "YOU CAUGHT EVERYONE";
                return survivorsLeft ? 20 : 80;
            }
            if (LocalCaught) { reason = "CAUGHT"; return 10; }
            reason = "YOU SURVIVED";
            return 40;
        }
    }
}
#endif
