using System;
using UnityEngine;
using Filler.Audio;
using Filler.Core;
using Filler.Movement;

namespace Filler.UI
{
    /// <summary>A small physical button on the wrist menu. Poke it with your right index fingertip.</summary>
    public class WristButton : MonoBehaviour
    {
        public Action onPress;
        public TextMesh label;
        public Renderer face;
        public Color idle = new(0.18f, 0.12f, 0.16f);
        public Color hot = new(0.9f, 0.35f, 0.45f);

        static float globalCooldown;
        bool wasInside, initialized;
        float flash;
        MaterialPropertyBlock mpb;

        void Update()
        {
            var rig = LocalRig.Instance;
            if (!rig || !rig.fingertip) return;

            // fingertip inside the button's face area, from 2cm in front of it to 1cm behind it.
            // (the panel faces the player, so "in front" is local -z)
            Vector3 local = transform.InverseTransformPoint(rig.fingertip.position);
            float depth = local.z * transform.lossyScale.z;
            bool inside = Mathf.Abs(local.x) < 0.5f && Mathf.Abs(local.y) < 0.5f && depth > -0.02f && depth < 0.01f;

            // a button that appears under your finger (page change) must not fire straight away
            if (!initialized) { initialized = true; wasInside = inside; }

            if (inside && !wasInside && Time.time > globalCooldown)
            {
                globalCooldown = Time.time + 0.25f;
                flash = 0.15f;
                XRInput.Haptic(Hand.Right, 0.4f, 0.03f);
                ProceduralAudio.PlayAt(ProceduralAudio.Click(), transform.position, 0.7f, 0f);
                onPress?.Invoke();
            }
            wasInside = inside;

            if (face)
            {
                mpb ??= new MaterialPropertyBlock();
                flash -= Time.deltaTime;
                mpb.SetColor("_BaseColor", flash > 0f ? hot : idle);
                face.SetPropertyBlock(mpb);
            }
        }
    }
}
