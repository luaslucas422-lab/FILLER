#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using UnityEngine;
using Filler.Audio;
using Filler.Core;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Filler.Gameplay
{
    /// <summary>Hold the staff keycard against this reader to open the STAFF ONLY door to the maintenance tunnels.</summary>
    public class KeycardReader : MonoBehaviour
    {
        public string roomProperty = Props.StaffDoor;
        public float range = 0.35f;
        public Renderer lamp;

        void Update()
        {
            bool open = RoomBool(roomProperty);
            if (lamp)
            {
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_Emission", open ? Color.green : Color.red);
                lamp.SetPropertyBlock(mpb);
            }
            if (open || !PhotonNetwork.InRoom) return;

            foreach (var item in LootItem.All)
            {
                if (!item.isKeycard || !item.Held || !item.photonView.IsMine) continue;
                if (Vector3.Distance(item.transform.position, transform.position) < range)
                {
                    PhotonNetwork.CurrentRoom.SetCustomProperties(new Hashtable { { roomProperty, true } });
                    ProceduralAudio.PlayAt(ProceduralAudio.Ping(), transform.position);
                }
            }
        }

        public static bool RoomBool(string key) =>
            PhotonNetwork.CurrentRoom != null && PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(key, out var v) && v is bool b && b;
    }
}
#endif
