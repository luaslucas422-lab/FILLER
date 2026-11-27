#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using UnityEngine;
using Filler.Core;
using Filler.Network;

namespace Filler.Modes
{
    /// <summary>
    /// One game mode. RoundManager calls the Master* methods on the master client only,
    /// and the Local* methods on every client.
    /// </summary>
    public abstract class GameModeBase : MonoBehaviourPun
    {
        public abstract GameModeId Id { get; }

        public int minPlayers = 1;
        public float roundSeconds = 300f;
        public bool usesFillerAI;
        public Transform[] spawnPoints;

        public virtual void MasterPrepareRound() { }
        public virtual void MasterTick() { }
        public virtual bool MasterIsRoundOver() => AllSurvivorsDone();

        public virtual void LocalRoundStart() { }
        public virtual void LocalTick() { }
        public virtual void LocalRoundEnd() { }

        /// <summary>Tickets the local player earned this round.</summary>
        public abstract int LocalPayout(out string reason);

        /// <summary>Head of whoever is hunting right now (for the monster cam).</summary>
        public virtual Transform MonsterHead()
        {
            var rm = RoundManager.Instance;
            return rm && rm.filler ? rm.filler.eyes : null;
        }

        public virtual Transform LocalSpawnPoint()
        {
            if (spawnPoints == null || spawnPoints.Length == 0) return null;
            int i = PhotonNetwork.LocalPlayer != null ? PhotonNetwork.LocalPlayer.ActorNumber : 0;
            return spawnPoints[Mathf.Abs(i) % spawnPoints.Length];
        }

        /// <summary>True when nobody is left who can still be caught / still needs to finish.</summary>
        protected static bool AllSurvivorsDone()
        {
            int players = 0;
            foreach (var p in NetworkPlayer.All)
            {
                if (p.IsMonster) continue;
                players++;
                if (!p.IsCaught && !p.IsEscaped && !p.IsFinished) return false;
            }
            return players > 0;
        }

        protected static bool LocalCaught => NetworkPlayer.LocalPlayer && NetworkPlayer.LocalPlayer.IsCaught;
        protected static bool LocalEscaped => NetworkPlayer.LocalPlayer && NetworkPlayer.LocalPlayer.IsEscaped;
    }
}
#endif
