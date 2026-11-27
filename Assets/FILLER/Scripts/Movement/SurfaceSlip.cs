using UnityEngine;

namespace Filler.Movement
{
    /// <summary>Put on a collider to make it slippery (0 = sticky, 1 = ice). Used on the wet log flume walls.</summary>
    public class SurfaceSlip : MonoBehaviour
    {
        [Range(0f, 1f)] public float slip = 0.03f;
    }
}
