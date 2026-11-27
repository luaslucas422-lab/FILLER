using UnityEngine;

namespace Filler.Gameplay
{
    /// <summary>Glowing ring that shows a survivor's position through walls for a couple of seconds.</summary>
    public class SonarPing : MonoBehaviour
    {
        public float life = 2.5f;
        float t;
        Renderer r;
        MaterialPropertyBlock mpb;

        static Material mat;

        public static void Spawn(Vector3 position)
        {
            if (!mat)
            {
                var sh = Visual.ShaderRefs.Sonar;
                mat = new Material(sh ? sh : Shader.Find("Sprites/Default"));
            }
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.name = "SonarPing";
            go.transform.position = position;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.AddComponent<SonarPing>();
        }

        void Start()
        {
            r = GetComponent<Renderer>();
            mpb = new MaterialPropertyBlock();
        }

        void Update()
        {
            t += Time.deltaTime;
            float k = t / life;
            transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.4f, Mathf.Repeat(t * 1.5f, 1f));
            mpb.SetColor("_Color", new Color(0.3f, 1f, 0.8f, 1f - k));
            r.SetPropertyBlock(mpb);
            if (t >= life) Destroy(gameObject);
        }
    }
}
