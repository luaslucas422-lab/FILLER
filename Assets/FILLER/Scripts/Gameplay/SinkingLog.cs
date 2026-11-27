using UnityEngine;

namespace Filler.Gameplay
{
    /// <summary>
    /// LOG FLUME platform. Touch it and it wobbles, then sinks under the water, then floats back up.
    /// The sink is triggered over the network by LogFlumeMode so everyone sees the same log go down.
    /// </summary>
    public class SinkingLog : MonoBehaviour
    {
        public int index;
        public float wobbleTime = 1.1f;
        public float sinkDepth = 1.6f;
        public float sinkTime = 0.9f;
        public float stayDownTime = 2.5f;
        public float riseTime = 1.5f;

        Vector3 restPos;
        Quaternion restRot;
        float timer = -1f; // -1 = floating
        float bobSeed;

        public bool IsBusy => timer >= 0f;

        void Start()
        {
            restPos = transform.localPosition;
            restRot = transform.localRotation;
            bobSeed = Random.value * 10f;
        }

        public void Sink()
        {
            if (IsBusy) return;
            timer = 0f;
        }

        public void ResetLog()
        {
            timer = -1f;
            transform.localPosition = restPos;
            transform.localRotation = restRot;
        }

        void Update()
        {
            float bob = Mathf.Sin(Time.time * 1.3f + bobSeed) * 0.03f;
            if (timer < 0f)
            {
                transform.localPosition = restPos + Vector3.up * bob;
                return;
            }

            timer += Time.deltaTime;
            float t = timer;
            float depth;
            float wobble = 0f;
            if (t < wobbleTime) { depth = 0f; wobble = Mathf.Sin(t * 40f) * 4f * (t / wobbleTime); }
            else if ((t -= wobbleTime) < sinkTime) depth = Mathf.SmoothStep(0f, sinkDepth, t / sinkTime);
            else if ((t -= sinkTime) < stayDownTime) depth = sinkDepth;
            else if ((t -= stayDownTime) < riseTime) depth = Mathf.SmoothStep(sinkDepth, 0f, t / riseTime);
            else { timer = -1f; depth = 0f; }

            transform.localPosition = restPos + Vector3.up * (bob - depth);
            transform.localRotation = restRot * Quaternion.Euler(0f, 0f, wobble);
        }
    }
}
