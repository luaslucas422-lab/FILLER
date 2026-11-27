#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using UnityEngine;
using Filler.Audio;
using Filler.Core;
using Filler.Movement;
using Filler.Network;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Filler.Gameplay
{
    /// <summary>
    /// Standing in here marks you as "escaped" (LOOT RUN: clocked out at the turnstiles once the pot has tickets;
    /// ESCAPE RUN: through the back gate once it's open). LOG FLUME uses it as the finish dock.
    /// </summary>
    public class ExitZone : MonoBehaviour
    {
        public GameModeId mode = GameModeId.LootRun;
        public Vector3 size = new(4f, 3f, 3f);
        public string propertyToSet = Props.Escaped;
        public TextMesh label;

        bool inside;

        void Update()
        {
            var rig = LocalRig.Instance;
            var me = NetworkPlayer.LocalPlayer;
            if (!rig || !me || !PhotonNetwork.InRoom) return;

            bool playing = Modes.RoundManager.IsPlaying(mode);
            bool allowed = playing && !me.IsCaught && !me.IsMonster && Requirement();
            bool nowInside = allowed && new Bounds(transform.position, size).Contains(rig.head.position);

            if (label) label.text = playing ? (Requirement() ? LabelReady() : LabelLocked()) : "";

            if (nowInside == inside) return;
            // the finish dock is one-way: once you finish you stay finished
            if (!nowInside && propertyToSet == Props.Finished) return;
            inside = nowInside;
            PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { propertyToSet, inside } });
            if (inside) ProceduralAudio.PlayAt(ProceduralAudio.Coin(), rig.head.position, 0.8f, 0f);
        }

        bool Requirement() => mode switch
        {
            GameModeId.LootRun => Modes.RoundManager.Instance && Modes.RoundManager.Instance.Pot > 0,
            GameModeId.EscapeRun => KeycardReader.RoomBool(Props.GateOpen),
            _ => true
        };

        string LabelReady() => mode == GameModeId.LogFlume ? "FINISH" : "CLOCK OUT HERE";
        string LabelLocked() => mode == GameModeId.LootRun ? "DEPOSIT A PRIZE FIRST" : "GATE LOCKED";

        public void ResetLocal() => inside = false;

        void OnDrawGizmos()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(transform.position, size);
        }
    }
}
#endif
