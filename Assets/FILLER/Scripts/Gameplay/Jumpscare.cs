using System.Collections;
using UnityEngine;
using Filler.Audio;
using Filler.Core;
using Filler.Movement;

namespace Filler.Gameplay
{
    /// <summary>The Filler's grin fills your view when you get caught. Off with Lantern Night Light.</summary>
    public class Jumpscare : MonoBehaviour
    {
        public static Jumpscare Instance { get; private set; }
        public GameObject face;      // child of the head camera, disabled
        public float duration = 0.7f;

        void Awake()
        {
            Instance = this;
            if (face) face.SetActive(false);
        }

        public void Play()
        {
            XRInput.Haptic(Hand.Left, 1f, 0.5f);
            XRInput.Haptic(Hand.Right, 1f, 0.5f);
            var rig = LocalRig.Instance;
            Vector3 p = rig ? rig.head.position : transform.position;

            if (LanternMode.Active)
            {
                ProceduralAudio.PlayAt(ProceduralAudio.Ping(), p, 0.6f, 0f);
                return;
            }
            ProceduralAudio.PlayAt(ProceduralAudio.Stinger(), p, 1f, 0f);
            if (face) StartCoroutine(Show());
        }

        IEnumerator Show()
        {
            face.SetActive(true);
            float t = 0f;
            Vector3 baseScale = face.transform.localScale;
            while (t < duration)
            {
                t += Time.deltaTime;
                face.transform.localScale = baseScale * (1f + t * 0.6f) + Random.insideUnitSphere * 0.02f;
                yield return null;
            }
            face.transform.localScale = baseScale;
            face.SetActive(false);
        }
    }
}
