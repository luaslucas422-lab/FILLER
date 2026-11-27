using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using Filler.Core;

namespace Filler.Movement
{
    /// <summary>References to the local player's VR rig, so other scripts can find the head and hands.</summary>
    public class LocalRig : MonoBehaviour
    {
        public static LocalRig Instance { get; private set; }

        public Transform head;
        public Transform leftTracked, rightTracked;
        public Transform leftHand, rightHand;   // followers (stop at walls)
        public Transform fingertip;             // right index tip, pokes wrist-menu buttons
        public ArmLocomotion locomotion;

        void Awake() => Instance = this;

        void Start()
        {
            // heights come from the real floor, so lemurs are the right size
            var subsystems = new List<XRInputSubsystem>();
            SubsystemManager.GetSubsystems(subsystems);
            foreach (var s in subsystems) s.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
        }

        public Transform HandTransform(Hand h) => h == Hand.Left ? leftHand : rightHand;

        public void Teleport(Transform spot) => Teleport(spot.position, spot.eulerAngles.y);

        public void Teleport(Vector3 feet, float yaw)
        {
            if (locomotion) locomotion.Teleport(feet, yaw);
        }
    }
}
