using UnityEngine;

namespace Filler.Visual
{
    /// <summary>Broken park lights that buzz and flicker. Some die completely for a few seconds.</summary>
    [RequireComponent(typeof(Light))]
    public class FlickerLight : MonoBehaviour
    {
        public float minIntensity = 0.1f;
        public float maxIntensity = 1.4f;
        public float speed = 9f;
        [Range(0f, 1f)] public float blackoutChance = 0.04f;

        Light l;
        float seed, blackoutUntil;

        void Start()
        {
            l = GetComponent<Light>();
            seed = Random.value * 100f;
        }

        void Update()
        {
            if (Time.time < blackoutUntil) { l.intensity = 0f; return; }
            if (Random.value < blackoutChance * Time.deltaTime) blackoutUntil = Time.time + Random.Range(0.5f, 4f);
            float n = Mathf.PerlinNoise(seed, Time.time * speed);
            l.intensity = Mathf.Lerp(minIntensity, maxIntensity, n * n);
        }
    }
}
