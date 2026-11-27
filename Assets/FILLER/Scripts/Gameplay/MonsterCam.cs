using UnityEngine;

namespace Filler.Gameplay
{
    /// <summary>
    /// "Monster cam" on the big screen in the Spectator Booth. Caught players watch the hunt
    /// through the Filler's eyes. Only renders while the local player is caught (saves Quest GPU).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class MonsterCam : MonoBehaviour
    {
        public static MonsterCam Instance { get; private set; }
        public Renderer screen;
        public int width = 512, height = 288;

        /// <summary>Set by the mode each frame: the head of whoever is the monster right now.</summary>
        public Transform Target { get; set; }
        public bool Watching { get; set; }

        Camera cam;
        RenderTexture rt;

        void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
            cam.stereoTargetEye = StereoTargetEyeMask.None;
            rt = new RenderTexture(width, height, 16) { filterMode = FilterMode.Point };
            cam.targetTexture = rt;
            cam.fieldOfView = 75f;
            if (screen)
            {
                var m = screen.material;
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", rt);
                m.mainTexture = rt;
            }
            cam.enabled = false;
        }

        void LateUpdate()
        {
            cam.enabled = Watching && Target;
            if (!cam.enabled) return;
            transform.SetPositionAndRotation(Target.position + Target.forward * 0.25f, Target.rotation);
        }

        void OnDestroy() { if (rt) rt.Release(); }
    }
}
