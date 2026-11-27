using UnityEngine;
using UnityEngine.XR;

namespace Filler.Core
{
    /// <summary>Moves this transform (local space) to the pose of an XR node: head, left or right controller.</summary>
    [DefaultExecutionOrder(-100)]
    public class TrackedNode : MonoBehaviour
    {
        public XRNode node = XRNode.Head;

        void OnEnable() => Application.onBeforeRender += Apply;
        void OnDisable() => Application.onBeforeRender -= Apply;
        void Update() => Apply();

        void Apply()
        {
            var d = InputDevices.GetDeviceAtXRNode(node);
            if (!d.isValid) return;
            if (d.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p)) transform.localPosition = p;
            if (d.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion r)) transform.localRotation = r;
        }
    }
}
