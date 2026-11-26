using System.Collections.Generic;
using UnityEngine;

namespace Overrun.Core
{
    /// <summary>Layer indices (user layers 8+ work by index without TagManager names).</summary>
    public static class Layers
    {
        public const int Default = 0;
        public const int IgnoreRaycast = 2;
        public const int Player = 8;
        public const int Enemy = 9;
        public const int Debris = 10;
        public const int Ragdoll = 11;
        public const int Prop = 12;

        /// <summary>What hitscan bullets can hit.</summary>
        public const int ShotMask = (1 << Default) | (1 << Enemy) | (1 << Prop);
        /// <summary>Static-ish obstacles for AI avoidance, projectiles and line of sight.</summary>
        public const int WorldMask = (1 << Default) | (1 << Prop);
        /// <summary>Physics bodies pushed by explosions: Debris = host-replicated crates, Ragdoll = local cosmetics.</summary>
        public const int PhysicsFxMask = (1 << Debris) | (1 << Ragdoll);
    }

    public static class Util
    {
        static readonly Dictionary<PrimitiveType, Mesh> primMeshes = new Dictionary<PrimitiveType, Mesh>();

        public static Mesh PrimMesh(PrimitiveType t)
        {
            Mesh m = null;
            if (primMeshes.TryGetValue(t, out m) && m != null) return m;
            GameObject g = GameObject.CreatePrimitive(t);
            m = g.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(g);
            primMeshes[t] = m;
            return m;
        }

        /// <summary>Primitive-looking object without the throwaway CreatePrimitive collider.</summary>
        public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool collider = false)
        {
            GameObject g = new GameObject(t.ToString());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = PrimMesh(t);
            g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider)
            {
                switch (t)
                {
                    case PrimitiveType.Cube: g.AddComponent<BoxCollider>(); break;
                    case PrimitiveType.Sphere: g.AddComponent<SphereCollider>(); break;
                    case PrimitiveType.Capsule:
                    case PrimitiveType.Cylinder: g.AddComponent<CapsuleCollider>(); break;
                    default: g.AddComponent<MeshCollider>(); break;
                }
            }
            return g;
        }

        public static Transform Pivot(Transform parent, string name, Vector3 localPos)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        public static void SetLayer(GameObject g, int layer)
        {
            g.layer = layer;
            foreach (Transform c in g.transform) SetLayer(c.gameObject, layer);
        }

        public static void NoShadows(GameObject g)
        {
            Renderer[] rs = g.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rs.Length; i++)
            {
                rs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rs[i].receiveShadows = false;
            }
        }

        public static float Range(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        /// <summary>Frame-rate independent exponential smoothing.</summary>
        public static float Damp(float a, float b, float lambda, float dt) => Mathf.Lerp(a, b, 1f - Mathf.Exp(-lambda * dt));
        public static Vector3 Damp(Vector3 a, Vector3 b, float lambda, float dt) => Vector3.Lerp(a, b, 1f - Mathf.Exp(-lambda * dt));

        public static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        public static Vector3 YawDir(float yaw)
        {
            float r = yaw * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
        }

        public static float DirYaw(Vector3 d) => Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        public static float DistPointSegment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / len2) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        public static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return (s / 60).ToString("0") + ":" + (s % 60).ToString("00");
        }
    }
}
