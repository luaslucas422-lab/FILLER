using System;
using UnityEngine;
using Filler.Core;

namespace Filler.Movement
{
    /// <summary>
    /// Gorilla-Tag-style arm locomotion: your hands stick to whatever they touch, and pushing them
    /// moves your body the other way. Let go while moving fast and you fly with that speed.
    ///
    /// Tuned "classic &amp; floaty". The collision approach follows the open-source GorillaLocomotion
    /// project by Another Axiom (MIT licence) - see THIRD_PARTY_NOTICES.md.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Rigidbody))]
    public class ArmLocomotion : MonoBehaviour
    {
        public static ArmLocomotion Local { get; private set; }

        [Header("Rig")]
        public SphereCollider headCollider;
        public CapsuleCollider bodyCollider;
        public Transform leftHandTracked;
        public Transform rightHandTracked;
        public Transform leftHandFollower;
        public Transform rightHandFollower;

        [Header("Feel - classic and floaty")]
        public float maxArmLength = 1.5f;
        public float unStickDistance = 1f;
        public float velocityLimit = 0.4f;
        public float maxJumpSpeed = 6.5f;
        public float jumpMultiplier = 1.1f;
        public float minimumRaycastDistance = 0.05f;
        public float defaultSlideFactor = 0.03f;
        public float defaultPrecision = 0.995f;
        public int velocityHistorySize = 8;
        public LayerMask locomotionLayers = Layers.ClimbMask;

        [Header("Runtime")]
        public bool disableMovement;
        [Tooltip("Multiplies max jump speed and jump multiplier (Filler players get a boost).")]
        public float speedMultiplier = 1f;

        /// <summary>Fired when a hand first touches a surface: hand, contact point, hand speed (m/s), collider touched.</summary>
        public event Action<Hand, Vector3, float, Collider> HandTouched;

        public bool LeftTouching => wasLeftTouching;
        public bool RightTouching => wasRightTouching;
        public Vector3 Velocity => body ? body.GetVelocity() : Vector3.zero;
        public Vector3 HandVelocity(Hand h) => h == Hand.Left ? leftHandSpeed : rightHandSpeed;

        Rigidbody body;
        Vector3 lastLeftHand, lastRightHand, lastHead, lastPosition;
        Vector3[] velocityHistory;
        int velocityIndex;
        Vector3 averageVelocity;
        bool wasLeftTouching, wasRightTouching;
        Vector3 prevTrackedLeft, prevTrackedRight, leftHandSpeed, rightHandSpeed;
        Collider lastHitCollider;

        void Awake()
        {
            Local = this;
            body = GetComponent<Rigidbody>();
            body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation.None;
            InitializeValues();
        }

        public void InitializeValues()
        {
            velocityHistory = new Vector3[Mathf.Max(1, velocityHistorySize)];
            velocityIndex = 0;
            lastLeftHand = leftHandFollower ? leftHandFollower.position : transform.position;
            lastRightHand = rightHandFollower ? rightHandFollower.position : transform.position;
            lastHead = headCollider ? headCollider.transform.position : transform.position;
            lastPosition = transform.position;
            prevTrackedLeft = CurrentLeftHand();
            prevTrackedRight = CurrentRightHand();
            wasLeftTouching = wasRightTouching = false;
        }

        /// <summary>Instantly move the rig so the head ends up above <paramref name="feet"/>.</summary>
        public void Teleport(Vector3 feet, float yaw)
        {
            if (body) body.SetVelocity(Vector3.zero);
            var head = headCollider.transform;
            float yawDelta = yaw - head.eulerAngles.y;
            transform.RotateAround(head.position, Vector3.up, yawDelta);
            Vector3 headOffset = head.position - transform.position;
            headOffset.y = 0f;
            transform.position = feet - headOffset;
            Physics.SyncTransforms();
            leftHandFollower.position = CurrentLeftHand();
            rightHandFollower.position = CurrentRightHand();
            InitializeValues();
        }

        Vector3 Clamp(Vector3 hand)
        {
            Vector3 head = headCollider.transform.position;
            Vector3 d = hand - head;
            return d.magnitude < maxArmLength ? hand : head + d.normalized * maxArmLength;
        }

        Vector3 CurrentLeftHand() => leftHandTracked && headCollider ? Clamp(leftHandTracked.position) : transform.position;
        Vector3 CurrentRightHand() => rightHandTracked && headCollider ? Clamp(rightHandTracked.position) : transform.position;

        void Update()
        {
            if (!headCollider || !leftHandTracked || !rightHandTracked) return;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);

            bool leftColliding = false, rightColliding = false;
            Collider leftHit = null, rightHit = null;
            Vector3 firstLeft = Vector3.zero, firstRight = Vector3.zero;
            Vector3 gravityNudge = Vector3.down * 2f * 9.8f * dt * dt;

            // --- 1. how far each hand wants to move, and does it hit something on the way?
            Vector3 travel = CurrentLeftHand() - lastLeftHand + gravityNudge;
            if (IterativeSphereCast(lastLeftHand, minimumRaycastDistance, travel, defaultPrecision, out Vector3 final))
            {
                firstLeft = (wasLeftTouching ? lastLeftHand : final) - CurrentLeftHand();
                body.SetVelocity(Vector3.zero);
                leftColliding = true;
                leftHit = lastHitCollider;
            }

            travel = CurrentRightHand() - lastRightHand + gravityNudge;
            if (IterativeSphereCast(lastRightHand, minimumRaycastDistance, travel, defaultPrecision, out final))
            {
                firstRight = (wasRightTouching ? lastRightHand : final) - CurrentRightHand();
                body.SetVelocity(Vector3.zero);
                rightColliding = true;
                rightHit = lastHitCollider;
            }

            Vector3 bodyMove;
            if ((leftColliding || wasLeftTouching) && (rightColliding || wasRightTouching))
                bodyMove = (firstLeft + firstRight) / 2f;
            else
                bodyMove = firstLeft + firstRight;

            // --- 2. don't let the head go through walls
            Vector3 head = headCollider.transform.position;
            if (IterativeSphereCast(lastHead, headCollider.radius, head + bodyMove - lastHead, defaultPrecision, out final))
            {
                bodyMove = final - lastHead;
                Vector3 dir = head - lastHead + bodyMove;
                if (Physics.Raycast(lastHead, dir, out _, dir.magnitude + headCollider.radius * defaultPrecision * 0.999f, locomotionLayers, QueryTriggerInteraction.Ignore))
                    bodyMove = lastHead - head;
            }

            if (bodyMove != Vector3.zero && !disableMovement)
                transform.position += bodyMove;

            lastHead = headCollider.transform.position;

            // --- 3. settle the visible hands
            travel = CurrentLeftHand() - lastLeftHand;
            if (IterativeSphereCast(lastLeftHand, minimumRaycastDistance, travel, defaultPrecision, out final))
            {
                lastLeftHand = final;
                leftColliding = true;
                leftHit ??= lastHitCollider;
            }
            else lastLeftHand = CurrentLeftHand();

            travel = CurrentRightHand() - lastRightHand;
            if (IterativeSphereCast(lastRightHand, minimumRaycastDistance, travel, defaultPrecision, out final))
            {
                lastRightHand = final;
                rightColliding = true;
                rightHit ??= lastHitCollider;
            }
            else lastRightHand = CurrentRightHand();

            StoreVelocities(dt);

            // --- 4. jump: push off with speed
            if ((leftColliding || rightColliding) && !disableMovement)
            {
                float maxSpeed = maxJumpSpeed * speedMultiplier;
                float mult = jumpMultiplier * Mathf.Lerp(1f, speedMultiplier, 0.5f);
                if (averageVelocity.magnitude > velocityLimit)
                {
                    if (averageVelocity.magnitude * mult > maxSpeed)
                        body.SetVelocity(averageVelocity.normalized * maxSpeed);
                    else
                        body.SetVelocity(mult * averageVelocity);
                }
            }

            // --- 5. unstick a hand that got left behind
            head = headCollider.transform.position;
            if (leftColliding && (CurrentLeftHand() - lastLeftHand).magnitude > unStickDistance &&
                !Physics.SphereCast(head, minimumRaycastDistance * defaultPrecision, CurrentLeftHand() - head, out _,
                    (CurrentLeftHand() - head).magnitude - minimumRaycastDistance, locomotionLayers, QueryTriggerInteraction.Ignore))
            {
                lastLeftHand = CurrentLeftHand();
                leftColliding = false;
            }
            if (rightColliding && (CurrentRightHand() - lastRightHand).magnitude > unStickDistance &&
                !Physics.SphereCast(head, minimumRaycastDistance * defaultPrecision, CurrentRightHand() - head, out _,
                    (CurrentRightHand() - head).magnitude - minimumRaycastDistance, locomotionLayers, QueryTriggerInteraction.Ignore))
            {
                lastRightHand = CurrentRightHand();
                rightColliding = false;
            }

            leftHandFollower.position = lastLeftHand;
            rightHandFollower.position = lastRightHand;
            leftHandFollower.rotation = leftHandTracked.rotation;
            rightHandFollower.rotation = rightHandTracked.rotation;

            // hand speed (for movement noise + throwing)
            Vector3 l = CurrentLeftHand(), r = CurrentRightHand();
            leftHandSpeed = (l - prevTrackedLeft) / dt;
            rightHandSpeed = (r - prevTrackedRight) / dt;
            prevTrackedLeft = l;
            prevTrackedRight = r;

            if (leftColliding && !wasLeftTouching)
            {
                XRInput.Haptic(Hand.Left, 0.3f, 0.04f);
                HandTouched?.Invoke(Hand.Left, lastLeftHand, leftHandSpeed.magnitude, leftHit);
            }
            if (rightColliding && !wasRightTouching)
            {
                XRInput.Haptic(Hand.Right, 0.3f, 0.04f);
                HandTouched?.Invoke(Hand.Right, lastRightHand, rightHandSpeed.magnitude, rightHit);
            }

            wasLeftTouching = leftColliding;
            wasRightTouching = rightColliding;

            // keep the body capsule under the head
            if (bodyCollider)
            {
                Vector3 local = transform.InverseTransformPoint(headCollider.transform.position);
                bodyCollider.center = new Vector3(local.x, local.y - bodyCollider.height * 0.5f - headCollider.radius, local.z);
            }
        }

        void StoreVelocities(float dt)
        {
            velocityIndex = (velocityIndex + 1) % velocityHistory.Length;
            velocityHistory[velocityIndex] = (transform.position - lastPosition) / dt;
            Vector3 sum = Vector3.zero;
            foreach (var v in velocityHistory) sum += v;
            averageVelocity = sum / velocityHistory.Length;
            lastPosition = transform.position;
        }

        bool IterativeSphereCast(Vector3 start, float radius, Vector3 move, float precision, out Vector3 end)
        {
            if (SphereCast(start, radius * precision, move, precision, out end, out RaycastHit hit))
            {
                Vector3 first = end;
                float slide = defaultSlideFactor;
                var surface = hit.collider ? hit.collider.GetComponent<SurfaceSlip>() : null;
                if (surface) slide = surface.slip;
                lastHitCollider = hit.collider;

                Vector3 projected = Vector3.ProjectOnPlane(start + move - first, hit.normal) * slide;
                if (SphereCast(end, radius, projected, precision * precision, out end, out _)) return true;
                if (SphereCast(projected + first, radius, start + move - (projected + first), precision * precision * precision, out end, out _)) return true;
                end = Vector3.zero;
                return false;
            }

            if (SphereCast(start, radius * precision * 0.66f, move.normalized * (move.magnitude + radius * precision * 0.34f), precision * 0.66f, out end, out hit))
            {
                lastHitCollider = hit.collider;
                end = start;
                return true;
            }

            end = Vector3.zero;
            return false;
        }

        bool SphereCast(Vector3 start, float radius, Vector3 move, float precision, out Vector3 final, out RaycastHit hit)
        {
            if (Physics.SphereCast(start, radius * precision, move, out hit, move.magnitude + radius * (1f - precision), locomotionLayers, QueryTriggerInteraction.Ignore))
            {
                final = hit.point + hit.normal * radius;
                Vector3 toFinal = final - start;
                if (Physics.SphereCast(start, radius * precision * precision, toFinal, out RaycastHit inner, toFinal.magnitude + radius * (1f - precision * precision), locomotionLayers, QueryTriggerInteraction.Ignore))
                {
                    final = start + toFinal.normalized * Mathf.Max(0f, hit.distance - radius * (1f - precision * precision));
                    hit = inner;
                }
                else if (Physics.Raycast(start, toFinal, out inner, toFinal.magnitude + radius * precision * precision * 0.999f, locomotionLayers, QueryTriggerInteraction.Ignore))
                {
                    final = start;
                    hit = inner;
                }
                return true;
            }

            if (Physics.Raycast(start, move, out hit, move.magnitude + radius * precision * 0.999f, locomotionLayers, QueryTriggerInteraction.Ignore))
            {
                final = start;
                return true;
            }

            final = Vector3.zero;
            return false;
        }
    }
}
