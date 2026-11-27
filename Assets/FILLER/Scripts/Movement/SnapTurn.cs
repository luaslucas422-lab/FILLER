using UnityEngine;
using Filler.Core;

namespace Filler.Movement
{
    /// <summary>Optional right-stick snap turn (can be switched off on the wrist menu).</summary>
    public class SnapTurn : MonoBehaviour
    {
        public ArmLocomotion locomotion;
        public float angle = 45f;
        bool armed = true;

        void Update()
        {
            if (!LocalSettings.SnapTurn || !locomotion) return;
            float x = XRInput.Stick(Hand.Right).x;
            if (armed && Mathf.Abs(x) > 0.75f)
            {
                armed = false;
                var head = locomotion.headCollider.transform;
                locomotion.transform.RotateAround(head.position, Vector3.up, Mathf.Sign(x) * angle);
                locomotion.InitializeValues();
            }
            else if (Mathf.Abs(x) < 0.3f) armed = true;
        }
    }
}
