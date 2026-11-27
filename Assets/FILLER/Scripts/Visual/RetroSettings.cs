using UnityEngine;
using UnityEngine.XR;
using Filler.Core;

namespace Filler.Visual
{
    /// <summary>
    /// The rest of the PS1 look: render the headset at a lower resolution, thick dark fog,
    /// and lock Quest to a steady frame rate.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class RetroSettings : MonoBehaviour
    {
        [Range(0.5f, 1f)] public float eyeResolutionScale = 0.75f;
        public Color fogColor = new(0.03f, 0.02f, 0.035f);
        public float fogDensity = 0.06f;
        public Color ambient = new(0.06f, 0.05f, 0.07f);
        public int targetFrameRate = 72;

        void Start()
        {
            XRSettings.eyeTextureResolutionScale = eyeResolutionScale;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            Application.targetFrameRate = targetFrameRate;
            QualitySettings.vSyncCount = 0;
            AudioListener.volume = LocalSettings.Volume;
            var cam = Camera.main;
            if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = fogColor; }
        }
    }
}
