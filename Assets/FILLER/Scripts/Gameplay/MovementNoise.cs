#if PHOTON_UNITY_NETWORKING
using UnityEngine;
using Filler.Audio;
using Filler.Core;
using Filler.Movement;
using Filler.Network;

namespace Filler.Gameplay
{
    /// <summary>Slamming your hands into things is loud. Gentle climbing is quiet.</summary>
    public class MovementNoise : MonoBehaviour
    {
        public ArmLocomotion locomotion;
        [Tooltip("Hand speed (m/s) below which touches are silent.")]
        public float quietSpeed = 2.2f;
        public float radiusPerSpeed = 3f;
        public float maxRadius = 22f;

        void OnEnable() { if (locomotion) locomotion.HandTouched += OnTouch; }
        void OnDisable() { if (locomotion) locomotion.HandTouched -= OnTouch; }

        void OnTouch(Hand hand, Vector3 point, float speed, Collider col)
        {
            ProceduralAudio.PlayAt(ProceduralAudio.Footstep(), point, Mathf.Clamp01(speed / 6f) * 0.6f);
            if (speed < quietSpeed) return;
            NoiseSystem.Emit(point, Mathf.Min(maxRadius, (speed - quietSpeed + 1f) * radiusPerSpeed), NoiseKind.Movement);
        }
    }
}
#endif
