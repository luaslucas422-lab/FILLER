#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using UnityEngine;
using Filler.Core;
using Filler.Gameplay;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Filler.Modes
{
    /// <summary>
    /// ESCAPE RUN: the park's power is out and the gates are locked. Fix the 3 fuse boxes as a team
    /// (each fix makes a loud clank), the back gate opens, and everyone has to get out before the timer ends.
    /// </summary>
    public class EscapeRunMode : GameModeBase
    {
        public override GameModeId Id => GameModeId.EscapeRun;

        public FuseBox[] fuseBoxes;

        void Reset()
        {
            roundSeconds = 480f;
            minPlayers = 1;
            usesFillerAI = true;
        }

        public override void MasterPrepareRound()
        {
            var props = new Hashtable { { Props.GateOpen, false } };
            if (fuseBoxes != null)
                foreach (var f in fuseBoxes) if (f) { props[Props.FusePrefix + f.index] = 0f; f.MasterResetCache(); }
            PhotonNetwork.CurrentRoom.SetCustomProperties(props);
            var rm = RoundManager.Instance;
            if (rm.filler) rm.filler.ResetToSpawn();
        }

        public override void MasterTick()
        {
            // give the fresh fuse properties a moment to arrive before checking them
            if (RoundManager.Instance.SecondsIn < 2f) return;
            if (RoundManager.RoomBool(Props.GateOpen) || fuseBoxes == null || fuseBoxes.Length == 0) return;
            foreach (var f in fuseBoxes) if (f && f.Progress < 1f) return;
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { Props.GateOpen, true } });
            photonView.RPC(nameof(RpcGateOpen), RpcTarget.All);
        }

        [PunRPC]
        void RpcGateOpen() => Toast.Show("POWER IS BACK\nTHE BACK GATE IS OPEN - RUN", 4f);

        public override int LocalPayout(out string reason)
        {
            if (LocalEscaped) { reason = "YOU ESCAPED LEMUR LAND"; return 60; }
            reason = LocalCaught ? "FILLER GOT YOU" : "LOCKED IN AT CLOSING TIME";
            return 10;
        }
    }
}
#endif
