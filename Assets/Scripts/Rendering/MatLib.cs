using System.Collections.Generic;
using UnityEngine;

namespace Overrun.Rendering
{
    /// <summary>Cached runtime materials built on the project's custom shaders (Assets/Resources/Shaders).</summary>
    public static class MatLib
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static void Clear() { cache.Clear(); }

        static Shader Find(string name)
        {
            Shader s = Shader.Find(name);
            if (s == null)
            {
                Debug.LogWarning("[Overrun] Shader not found: " + name + " (falling back)");
                s = Shader.Find("Standard");
            }
            return s;
        }

        static string Key(Color c) => ColorUtility.ToHtmlStringRGBA(c);

        static bool TryGet(string key, out Material m)
        {
            m = null;
            return cache.TryGetValue(key, out m) && m != null;
        }

        public static Material Toon(Color c, float rim = 0.35f)
        {
            string key = "toon" + Key(c) + rim;
            Material m = null;
            if (TryGet(key, out m)) return m;
            m = new Material(Find("Overrun/Toon"));
            m.SetColor("_Color", c);
            m.SetFloat("_RimStrength", rim);
            cache[key] = m;
            return m;
        }

        public static Material ToonGlow(Color c, Color emission)
        {
            string key = "toonglow" + Key(c) + Key(emission);
            Material m = null;
            if (TryGet(key, out m)) return m;
            m = new Material(Find("Overrun/Toon"));
            m.SetColor("_Color", c);
            m.SetColor("_Emission", emission);
            m.SetFloat("_RimStrength", 0.6f);
            cache[key] = m;
            return m;
        }

        public static Material Additive(Color c, float softV = 0f, float softR = 0f)
        {
            string key = "add" + Key(c) + softV + "_" + softR;
            Material m = null;
            if (TryGet(key, out m)) return m;
            m = new Material(Find("Overrun/Additive"));
            m.SetColor("_Color", c);
            m.SetFloat("_SoftV", softV);
            m.SetFloat("_SoftR", softR);
            m.renderQueue = 3050;
            cache[key] = m;
            return m;
        }

        /// <summary>Per-object additive material (for things that animate their own colour).</summary>
        public static Material AdditiveInstance(Color c, float softV = 0f, float softR = 0f)
        {
            Material m = new Material(Find("Overrun/Additive"));
            m.SetColor("_Color", c);
            m.SetFloat("_SoftV", softV);
            m.SetFloat("_SoftR", softR);
            m.renderQueue = 3050;
            return m;
        }

        public static Material Particle(bool additive)
        {
            string key = additive ? "partadd" : "partalpha";
            Material m = null;
            if (TryGet(key, out m)) return m;
            m = new Material(Find("Overrun/Particle"));
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.renderQueue = 3100;
            cache[key] = m;
            return m;
        }

        public static Material Ground()
        {
            Material m = null;
            if (TryGet("ground", out m)) return m;
            m = new Material(Find("Overrun/Ground"));
            cache["ground"] = m;
            return m;
        }

        public static Material Sky()
        {
            Material m = null;
            if (TryGet("sky", out m)) return m;
            m = new Material(Find("Overrun/Sky"));
            cache["sky"] = m;
            return m;
        }
    }
}
