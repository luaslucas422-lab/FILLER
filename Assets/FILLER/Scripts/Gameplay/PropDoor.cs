#if PHOTON_UNITY_NETWORKING
using UnityEngine;
using Filler.Audio;

namespace Filler.Gameplay
{
    /// <summary>A door that slides open while a bool room property is true (staff door, back gate).</summary>
    public class PropDoor : MonoBehaviour
    {
        public string roomProperty;
        public Vector3 openOffset = new(0f, 3f, 0f);
        public float speed = 1.5f;

        Vector3 closedPos;
        bool wasOpen;

        void Start() => closedPos = transform.localPosition;

        void Update()
        {
            bool open = KeycardReader.RoomBool(roomProperty);
            if (open && !wasOpen) ProceduralAudio.PlayAt(ProceduralAudio.Clank(), transform.position);
            wasOpen = open;
            Vector3 target = open ? closedPos + openOffset : closedPos;
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, target, speed * Time.deltaTime);
        }
    }
}
#endif
