#if PHOTON_UNITY_NETWORKING
using UnityEngine;
using Filler.Core;
using Filler.Movement;

namespace Filler.Gameplay
{
    /// <summary>Squeeze grip near a prize to pick it up, let go to drop or throw it.</summary>
    public class GrabHand : MonoBehaviour
    {
        public Hand hand;
        public ArmLocomotion locomotion;
        public float grabRadius = 0.22f;
        public Transform holdPoint;

        public Transform HoldPoint => holdPoint ? holdPoint : transform;
        public LootItem Holding { get; private set; }
        bool wasGripping;

        void Update()
        {
            bool grip = XRInput.Grip(hand) > 0.6f;
            if (grip && !wasGripping) TryGrab();
            else if (!grip && wasGripping && Holding) Drop();
            wasGripping = grip;
        }

        void TryGrab()
        {
            LootItem best = null;
            float bestD = grabRadius;
            foreach (var item in LootItem.All)
            {
                if (!item.CanGrab) continue;
                float d = Vector3.Distance(item.transform.position, HoldPoint.position);
                if (d < bestD) { bestD = d; best = item; }
            }
            if (!best) return;
            Holding = best;
            best.Grab(this);
            XRInput.Haptic(hand, 0.5f, 0.05f);
        }

        void Drop()
        {
            Vector3 v = locomotion ? locomotion.HandVelocity(hand) + locomotion.Velocity : Vector3.zero;
            Holding.Release(Vector3.ClampMagnitude(v, 10f));
            Holding = null;
        }

        public void ForceDrop() => Holding = null;
    }
}
#endif
