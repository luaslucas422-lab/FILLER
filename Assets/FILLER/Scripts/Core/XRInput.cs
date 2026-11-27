using UnityEngine;
using UnityEngine.XR;

namespace Filler.Core
{
    public enum Hand { Left, Right }

    /// <summary>
    /// Thin wrapper over UnityEngine.XR.InputDevices. Works with OpenXR on Quest (standalone + Link) and SteamVR.
    /// </summary>
    public static class XRInput
    {
        static InputDevice left, right;

        public static InputDevice Device(Hand h)
        {
            if (h == Hand.Left)
            {
                if (!left.isValid) left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                return left;
            }
            if (!right.isValid) right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            return right;
        }

        public static bool Button(Hand h, InputFeatureUsage<bool> usage)
            => Device(h).TryGetFeatureValue(usage, out bool v) && v;

        public static float Axis(Hand h, InputFeatureUsage<float> usage)
            => Device(h).TryGetFeatureValue(usage, out float v) ? v : 0f;

        public static Vector2 Stick(Hand h)
            => Device(h).TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 v) ? v : Vector2.zero;

        public static float Grip(Hand h) => Axis(h, CommonUsages.grip);
        public static float Trigger(Hand h) => Axis(h, CommonUsages.trigger);
        /// <summary>A / X</summary>
        public static bool Primary(Hand h) => Button(h, CommonUsages.primaryButton);
        /// <summary>B / Y</summary>
        public static bool Secondary(Hand h) => Button(h, CommonUsages.secondaryButton);

        public static void Haptic(Hand h, float amplitude, float seconds)
        {
            var d = Device(h);
            if (d.isValid) d.SendHapticImpulse(0u, Mathf.Clamp01(amplitude), seconds);
        }
    }

    /// <summary>Turns a held button into a one-frame "pressed" event.</summary>
    public class EdgeButton
    {
        bool last;
        public bool Down(bool now)
        {
            bool d = now && !last;
            last = now;
            return d;
        }
    }
}
