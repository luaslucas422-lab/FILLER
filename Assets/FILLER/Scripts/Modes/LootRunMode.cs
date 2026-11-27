#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using UnityEngine;
using Filler.Core;
using Filler.Gameplay;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Filler.Modes
{
    /// <summary>
    /// LOOT RUN: explore the closed-down Lemur Land with the team. Grab prizes, drop them in the Prize Counter
    /// for the ticket pot, find the staff keycard to open the maintenance tunnels (better prizes down there),
    /// then clock out at the turnstiles. Filler is listening.
    /// </summary>
    public class LootRunMode : GameModeBase
    {
        public override GameModeId Id => GameModeId.LootRun;

        public Transform[] keycardSpawns;

        void Reset()
        {
            roundSeconds = 600f;
            usesFillerAI = true;
            minPlayers = 1;
        }

        public override void MasterPrepareRound()
        {
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { Props.StaffDoor, false } });
            foreach (var item in LootItem.All)
            {
                if (item.isKeycard && keycardSpawns != null && keycardSpawns.Length > 0)
                    item.MasterReset(keycardSpawns[Random.Range(0, keycardSpawns.Length)].position);
                else
                    item.MasterResetToStart();
            }
            var rm = RoundManager.Instance;
            if (rm.filler) rm.filler.ResetToSpawn();
        }

        public override int LocalPayout(out string reason)
        {
            int players = Mathf.Max(1, PhotonNetwork.CurrentRoom.PlayerCount);
            int share = RoundManager.Instance.Pot / players;
            if (LocalEscaped) { reason = "CLOCKED OUT"; return Mathf.Max(5, share); }
            if (LocalCaught) { reason = "CAUGHT - HALF SHARE"; return Mathf.Max(5, share / 2); }
            reason = "PARK CLOSED ON YOU"; return Mathf.Max(5, share / 4);
        }
    }
}
#endif
