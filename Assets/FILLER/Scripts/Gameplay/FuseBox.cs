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
    /// ESCAPE RUN: hold grip with your hand inside the fuse box to fix it. Fixing makes a loud clank
    /// the Filler will come to investigate. All 3 fixed = back gate opens.
    /// </summary>
    public class FuseBox : MonoBehaviourPun
    {
        public int index;
        public float holdSeconds = 6f;
        public float range = 0.4f;
        public TextMesh label;
        public Renderer lamp;

        float pending, sendTimer;
        float masterProgress; // master-side cache, room properties take a round trip
        string Key => Props.FusePrefix + index;

        public float Progress => PhotonNetwork.IsMasterClient ? Mathf.Max(RoomProgress, masterProgress) : RoomProgress;

        float RoomProgress =>
            PhotonNetwork.CurrentRoom != null && PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(Key, out var v) ? (float)v : 0f;

        void Update()
        {
            float p = Progress;
            if (label) label.text = p >= 1f ? "FIXED" : "FUSE " + (index + 1) + "\n" + Mathf.RoundToInt(p * 100f) + "%";
            if (lamp)
            {
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_Emission", p >= 1f ? Color.green : Color.Lerp(Color.red, Color.yellow, p));
                lamp.SetPropertyBlock(mpb);
            }

            var rig = LocalRig.Instance;
            if (!rig || p >= 1f || !Modes.RoundManager.IsPlaying(GameModeId.EscapeRun)) return;
            if (NetworkPlayer.LocalPlayer && NetworkPlayer.LocalPlayer.IsCaught) return;

            bool working =
                (XRInput.Grip(Hand.Left) > 0.6f && Vector3.Distance(rig.leftHand.position, transform.position) < range) ||
                (XRInput.Grip(Hand.Right) > 0.6f && Vector3.Distance(rig.rightHand.position, transform.position) < range);

            if (working)
            {
                pending += Time.deltaTime;
                if (Random.value < 0.1f) XRInput.Haptic(Hand.Right, 0.15f, 0.02f);
            }

            sendTimer -= Time.deltaTime;
            if (pending > 0f && sendTimer <= 0f)
            {
                photonView.RPC(nameof(RpcWork), RpcTarget.MasterClient, pending);
                pending = 0f;
                sendTimer = 0.25f;
            }
        }

        [PunRPC]
        void RpcWork(float seconds)
        {
            if (!PhotonNetwork.IsMasterClient) return;
            float before = Mathf.Max(Progress, masterProgress);
            float after = Mathf.Min(1f, before + Mathf.Min(seconds, 0.5f) / holdSeconds);
            masterProgress = after;
            PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { Key, after } });
            if (after >= 1f && before < 1f)
            {
                photonView.RPC(nameof(RpcFixed), RpcTarget.All);
                NoiseSystem.Emit(transform.position, 35f, NoiseKind.Object);
            }
        }

        public void MasterResetCache() => masterProgress = 0f;

        [PunRPC]
        void RpcFixed() => ProceduralAudio.PlayAt(ProceduralAudio.Clank(), transform.position, 1f);
    }
}
#endif
