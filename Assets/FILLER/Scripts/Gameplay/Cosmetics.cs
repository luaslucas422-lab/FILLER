using System.Collections.Generic;
using UnityEngine;

namespace Filler.Gameplay
{
    public enum CosmeticSlot { Hat, Skin }

    public class CosmeticDef
    {
        public string id, name;
        public int price;
        public CosmeticSlot slot;
        public Color color;
    }

    /// <summary>Everything in the wrist shop. Hats are built from primitives (see CosmeticVisuals) so no art is needed yet.</summary>
    public static class CosmeticCatalog
    {
        public static readonly List<CosmeticDef> All = new()
        {
            new CosmeticDef { id = "skin_ash",      name = "ASH FUR",        price = 0,   slot = CosmeticSlot.Skin, color = new Color(0.55f, 0.53f, 0.5f) },
            new CosmeticDef { id = "skin_midnight", name = "MIDNIGHT FUR",   price = 120, slot = CosmeticSlot.Skin, color = new Color(0.12f, 0.12f, 0.2f) },
            new CosmeticDef { id = "skin_cotton",   name = "COTTON CANDY",   price = 150, slot = CosmeticSlot.Skin, color = new Color(0.95f, 0.6f, 0.8f) },
            new CosmeticDef { id = "skin_rust",     name = "RUSTY RIDE",     price = 150, slot = CosmeticSlot.Skin, color = new Color(0.6f, 0.28f, 0.12f) },
            new CosmeticDef { id = "skin_ghost",    name = "GHOST FUR",      price = 400, slot = CosmeticSlot.Skin, color = new Color(0.9f, 0.95f, 1f) },
            new CosmeticDef { id = "hat_party",     name = "PARTY HAT",      price = 80,  slot = CosmeticSlot.Hat,  color = new Color(0.9f, 0.2f, 0.3f) },
            new CosmeticDef { id = "hat_top",       name = "RINGMASTER HAT", price = 200, slot = CosmeticSlot.Hat,  color = new Color(0.1f, 0.05f, 0.05f) },
            new CosmeticDef { id = "hat_ears",      name = "MASCOT EARS",    price = 150, slot = CosmeticSlot.Hat,  color = new Color(0.8f, 0.5f, 0.7f) },
            new CosmeticDef { id = "hat_lantern",   name = "LANTERN HAT",    price = 300, slot = CosmeticSlot.Hat,  color = new Color(1f, 0.75f, 0.3f) },
            new CosmeticDef { id = "hat_ticket",    name = "TICKET CROWN",   price = 750, slot = CosmeticSlot.Hat,  color = new Color(1f, 0.85f, 0.1f) },
        };

        public static CosmeticDef Get(string id) => All.Find(c => c.id == id);

        public static Color SkinColor(string id)
        {
            var d = Get(id);
            return d != null && d.slot == CosmeticSlot.Skin ? d.color : Get("skin_ash").color;
        }
    }

    public static class CosmeticVisuals
    {
        static Material mat;

        static Material Mat()
        {
            if (mat) return mat;
            var shader = Visual.ShaderRefs.PS1;
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Lit");
            mat = new Material(shader);
            return mat;
        }

        static GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color c, bool glow = false)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Mat();
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", c);
            if (glow) mpb.SetColor("_Emission", c * 0.8f);
            r.SetPropertyBlock(mpb);
            return go;
        }

        /// <summary>Replace whatever hat is on the anchor with the given one ("" = no hat).</summary>
        public static void ShowHat(Transform anchor, string id)
        {
            for (int i = anchor.childCount - 1; i >= 0; i--) Object.Destroy(anchor.GetChild(i).gameObject);
            var def = CosmeticCatalog.Get(id);
            if (def == null || def.slot != CosmeticSlot.Hat) return;
            Color c = def.color;
            switch (id)
            {
                case "hat_party":
                    Part(PrimitiveType.Cylinder, anchor, new Vector3(0, 0.08f, 0), new Vector3(0.12f, 0.08f, 0.12f), c);
                    Part(PrimitiveType.Cylinder, anchor, new Vector3(0, 0.18f, 0), new Vector3(0.07f, 0.06f, 0.07f), c);
                    Part(PrimitiveType.Sphere, anchor, new Vector3(0, 0.26f, 0), Vector3.one * 0.05f, Color.white);
                    break;
                case "hat_top":
                    Part(PrimitiveType.Cylinder, anchor, new Vector3(0, 0.01f, 0), new Vector3(0.3f, 0.01f, 0.3f), c);
                    Part(PrimitiveType.Cylinder, anchor, new Vector3(0, 0.12f, 0), new Vector3(0.18f, 0.11f, 0.18f), c);
                    Part(PrimitiveType.Cylinder, anchor, new Vector3(0, 0.05f, 0), new Vector3(0.185f, 0.02f, 0.185f), new Color(0.6f, 0.05f, 0.05f));
                    break;
                case "hat_ears":
                    Part(PrimitiveType.Sphere, anchor, new Vector3(-0.11f, 0.06f, 0), new Vector3(0.12f, 0.12f, 0.04f), c);
                    Part(PrimitiveType.Sphere, anchor, new Vector3(0.11f, 0.06f, 0), new Vector3(0.12f, 0.12f, 0.04f), c);
                    break;
                case "hat_lantern":
                    Part(PrimitiveType.Cylinder, anchor, new Vector3(0, 0.02f, 0), new Vector3(0.2f, 0.02f, 0.2f), new Color(0.2f, 0.15f, 0.1f));
                    Part(PrimitiveType.Cube, anchor, new Vector3(0, 0.1f, 0), new Vector3(0.09f, 0.12f, 0.09f), c, true);
                    break;
                case "hat_ticket":
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i / 5f * Mathf.PI * 2f;
                        var t = Part(PrimitiveType.Cube, anchor, new Vector3(Mathf.Cos(a) * 0.1f, 0.06f, Mathf.Sin(a) * 0.1f), new Vector3(0.06f, 0.1f, 0.01f), c, true);
                        t.transform.localRotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0);
                    }
                    break;
            }
        }
    }
}
