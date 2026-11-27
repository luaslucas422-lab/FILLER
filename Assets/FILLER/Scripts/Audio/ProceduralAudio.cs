using System.Collections.Generic;
using UnityEngine;

namespace Filler.Audio
{
    /// <summary>
    /// All of FILLER's sounds are generated in code so the repo has no audio files.
    /// Swap any of these for real recordings later by assigning AudioClips in the inspector.
    /// </summary>
    public static class ProceduralAudio
    {
        const int Rate = 22050;
        static readonly Dictionary<string, AudioClip> cache = new();

        static AudioClip Make(string name, float seconds, System.Func<float, float> f)
        {
            if (cache.TryGetValue(name, out var c) && c) return c;
            int n = Mathf.CeilToInt(seconds * Rate);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
            c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(data, 0);
            cache[name] = c;
            return c;
        }

        static float Sine(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);
        static float Noise(int seed, float t) => Mathf.PerlinNoise(t * 3000f, seed) * 2f - 1f;
        static float Hash(float t) { float x = Mathf.Sin(t * 12.9898f * 1000f) * 43758.5453f; return (x - Mathf.Floor(x)) * 2f - 1f; }

        /// <summary>Out-of-tune music box carnival tune - loops on the Filler mascot.</summary>
        public static AudioClip MusicBox() => Make("musicbox", 6.4f, t =>
        {
            // little melody (semitones from A4)
            int[] notes = { 0, 4, 7, 12, 11, 7, 4, 2, 0, 3, 7, 10, 8, 7, 3, -1 };
            float step = 0.4f;
            int i = Mathf.FloorToInt(t / step) % notes.Length;
            float local = t % step;
            float hz = 440f * Mathf.Pow(2f, notes[i] / 12f) * (1f - 0.012f * Mathf.Sin(t * 1.3f)); // wobbly tuning
            float env = Mathf.Exp(-local * 7f);
            return 0.35f * env * (Sine(hz, t) + 0.3f * Sine(hz * 2.01f, t) + 0.15f * Sine(hz * 3.98f, t));
        });

        /// <summary>Low drone for ambience.</summary>
        public static AudioClip Drone() => Make("drone", 8f, t =>
            0.18f * (Sine(55f, t) + 0.6f * Sine(55.7f, t) + 0.25f * Sine(110.4f, t)) * (0.7f + 0.3f * Sine(0.125f, t)));

        /// <summary>Jumpscare stinger.</summary>
        public static AudioClip Stinger() => Make("stinger", 1.2f, t =>
        {
            float env = Mathf.Exp(-t * 3f);
            return env * (0.6f * Hash(t) + 0.5f * Sine(180f + 900f * Mathf.Exp(-t * 6f), t) + 0.4f * Sine(233f, t));
        });

        public static AudioClip Splash() => Make("splash", 0.9f, t => Mathf.Exp(-t * 5f) * 0.7f * Hash(t) * (0.5f + 0.5f * Sine(8f, t)));

        public static AudioClip Ping() => Make("ping", 1.5f, t => Mathf.Exp(-t * 3f) * 0.6f * (Sine(1320f, t) + 0.4f * Sine(1980f, t)));

        public static AudioClip Clank() => Make("clank", 0.6f, t => Mathf.Exp(-t * 9f) * 0.8f * (Sine(310f, t) + 0.7f * Sine(587f, t) + 0.5f * Hash(t)));

        public static AudioClip Coin() => Make("coin", 0.35f, t => Mathf.Exp(-t * 8f) * 0.5f * (t < 0.08f ? Sine(988f, t) : Sine(1319f, t)));

        public static AudioClip Click() => Make("click", 0.05f, t => Mathf.Exp(-t * 80f) * Hash(t) * 0.6f);

        public static AudioClip Footstep() => Make("step", 0.25f, t => Mathf.Exp(-t * 18f) * (0.7f * Sine(70f, t) + 0.4f * Hash(t)));

        /// <summary>Play a one-shot at a point in 3D.</summary>
        public static void PlayAt(AudioClip clip, Vector3 pos, float volume = 1f, float spatial = 1f)
        {
            if (!clip) return;
            var go = new GameObject("sfx_" + clip.name);
            go.transform.position = pos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.spatialBlend = spatial;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.maxDistance = 30f;
            src.Play();
            Object.Destroy(go, clip.length + 0.1f);
        }
    }
}
