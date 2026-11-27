#if PHOTON_UNITY_NETWORKING
using Photon.Pun;
using UnityEngine;
using Filler.Audio;
using Filler.Core;
using Hashtable = ExitGames.Client.Photon.Hashtable;

namespace Filler.Gameplay
{
    /// <summary>
    /// Flashlight on the right hand, toggled with A. You need it to see -
    /// but the Filler can see it too.
    /// </summary>
    public class Flashlight : MonoBehaviour
    {
        public Light spot;
        public Hand hand = Hand.Right;
        readonly EdgeButton button = new();

        public bool On => spot && spot.enabled;

        void Start() { if (spot) spot.enabled = false; }

        void Update()
        {
            if (button.Down(XRInput.Primary(hand))) Set(!On);
        }

        public void Set(bool on)
        {
            if (!spot) return;
            spot.enabled = on;
            ProceduralAudio.PlayAt(ProceduralAudio.Click(), transform.position, 0.6f);
            XRInput.Haptic(hand, 0.2f, 0.03f);
            if (PhotonNetwork.InRoom)
                PhotonNetwork.LocalPlayer.SetCustomProperties(new Hashtable { { Props.Light, on } });
        }
    }
}
#endif
