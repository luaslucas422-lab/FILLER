using UnityEngine;
using Filler.Core;

namespace Filler.Gameplay
{
    /// <summary>
    /// Lantern Night Light - a gentler way to play for younger or nervous players.
    /// Local setting: brighter park, softer fog, no jumpscare.
    /// Room setting (private rooms, host only): the Filler also moves slower. Read by FillerMascotAI.
    /// </summary>
    public class LanternMode : MonoBehaviour
    {
        public static bool Active => LocalSettings.NightLight || RoomLantern;
        public static bool RoomLantern { get; set; }

        public Color nightAmbient = new(0.35f, 0.32f, 0.28f);
        public float nightFogDensity = 0.015f;

        Color scaryAmbient;
        float scaryFog;
        bool applied;

        void Start()
        {
            scaryAmbient = RenderSettings.ambientLight;
            scaryFog = RenderSettings.fogDensity;
            Apply(true);
        }

        void Update() => Apply(false);

        void Apply(bool force)
        {
            bool a = Active;
            if (!force && a == applied) return;
            applied = a;
            RenderSettings.ambientLight = a ? nightAmbient : scaryAmbient;
            RenderSettings.fogDensity = a ? nightFogDensity : scaryFog;
        }
    }
}
