using UnityEngine;
using Overrun.Core;
using Overrun.Rendering;

namespace Overrun.Enemies
{
    /// <summary>Builds an enemy's primitive body. Every mesh part is registered for hit-flash and ragdoll-lite.</summary>
    public static class EnemyBuilder
    {
        public static void Build(Enemy e)
        {
            EnemyDef d = e.Def;
            Transform vis = Util.Pivot(e.transform, "Visual", Vector3.zero);
            vis.localScale = Vector3.one * d.Scale;
            e.Visual = vis;

            Material body = MatLib.Toon(d.Body, 0.45f);
            Material accent = MatLib.Toon(d.Accent, 0.4f);
            Material eye = MatLib.ToonGlow(d.Eye, d.Eye * 2.4f);
            Material dark = MatLib.Toon(new Color(0.12f, 0.06f, 0.14f), 0.3f);
            float w = d.Width;

            Part(e, Util.Prim(PrimitiveType.Capsule, vis, new Vector3(0f, 0.98f, 0f), new Vector3(0.78f * w, 0.52f, 0.62f * w), body));
            Part(e, Util.Prim(PrimitiveType.Sphere, vis, new Vector3(0f, 0.95f, 0.2f * w), new Vector3(0.5f * w, 0.5f, 0.35f), accent));
            Transform head = Util.Pivot(vis, "Head", new Vector3(0f, 1.62f, 0.04f));
            e.Head = head;
            Part(e, Util.Prim(PrimitiveType.Sphere, head, Vector3.zero, new Vector3(0.52f, 0.48f, 0.52f), body));
            Part(e, Util.Prim(PrimitiveType.Sphere, head, new Vector3(-0.12f, 0.04f, 0.22f), Vector3.one * 0.11f, eye));
            Part(e, Util.Prim(PrimitiveType.Sphere, head, new Vector3(0.12f, 0.04f, 0.22f), Vector3.one * 0.11f, eye));
            Part(e, Util.Prim(PrimitiveType.Cube, head, new Vector3(0f, -0.12f, 0.22f), new Vector3(0.24f, 0.05f, 0.06f), dark));

            e.ArmL = Util.Pivot(vis, "ArmL", new Vector3(-0.46f * w, 1.32f, 0f));
            e.ArmR = Util.Pivot(vis, "ArmR", new Vector3(0.46f * w, 1.32f, 0f));
            e.LegL = Util.Pivot(vis, "LegL", new Vector3(-0.2f * w, 0.52f, 0f));
            e.LegR = Util.Pivot(vis, "LegR", new Vector3(0.2f * w, 0.52f, 0f));
            float armThick = d.Type == EnemyType.Brute ? 0.26f : 0.18f;
            Part(e, Util.Prim(PrimitiveType.Capsule, e.ArmL, new Vector3(0f, -0.34f, 0f), new Vector3(armThick, 0.36f, armThick), body));
            Part(e, Util.Prim(PrimitiveType.Capsule, e.ArmR, new Vector3(0f, -0.34f, 0f), new Vector3(armThick, 0.36f, armThick), body));
            Part(e, Util.Prim(PrimitiveType.Sphere, e.ArmL, new Vector3(0f, -0.7f, 0f), Vector3.one * (armThick * 1.25f), accent));
            Part(e, Util.Prim(PrimitiveType.Sphere, e.ArmR, new Vector3(0f, -0.7f, 0f), Vector3.one * (armThick * 1.25f), accent));
            Part(e, Util.Prim(PrimitiveType.Capsule, e.LegL, new Vector3(0f, -0.26f, 0f), new Vector3(0.22f, 0.27f, 0.22f), accent));
            Part(e, Util.Prim(PrimitiveType.Capsule, e.LegR, new Vector3(0f, -0.26f, 0f), new Vector3(0.22f, 0.27f, 0.22f), accent));

            switch (d.Type)
            {
                case EnemyType.Brute:
                {
                    GameObject h1 = Util.Prim(PrimitiveType.Capsule, head, new Vector3(-0.22f, 0.22f, 0.05f), new Vector3(0.1f, 0.18f, 0.1f), accent);
                    h1.transform.localRotation = Quaternion.Euler(0f, 0f, 35f);
                    Part(e, h1);
                    GameObject h2 = Util.Prim(PrimitiveType.Capsule, head, new Vector3(0.22f, 0.22f, 0.05f), new Vector3(0.1f, 0.18f, 0.1f), accent);
                    h2.transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
                    Part(e, h2);
                    Part(e, Util.Prim(PrimitiveType.Cube, vis, new Vector3(0f, 1.38f, -0.1f), new Vector3(0.95f, 0.22f, 0.5f), dark));
                    break;
                }
                case EnemyType.Shooter:
                {
                    Part(e, Util.Prim(PrimitiveType.Cylinder, e.ArmR, new Vector3(0f, -0.62f, 0f), new Vector3(0.22f, 0.2f, 0.22f), dark));
                    Part(e, Util.Prim(PrimitiveType.Sphere, e.ArmR, new Vector3(0f, -0.84f, 0f), Vector3.one * 0.16f, eye));
                    for (int i = 0; i < 3; i++)
                        Part(e, Util.Prim(PrimitiveType.Sphere, vis, new Vector3(0f, 1.15f + i * 0.2f, -0.32f), Vector3.one * (0.18f - i * 0.03f), accent));
                    break;
                }
                case EnemyType.Runner:
                {
                    Part(e, Util.Prim(PrimitiveType.Cube, head, new Vector3(0f, 0.2f, -0.12f), new Vector3(0.08f, 0.22f, 0.3f), accent));
                    break;
                }
                default:
                    Part(e, Util.Prim(PrimitiveType.Cube, head, new Vector3(0f, 0.26f, 0f), new Vector3(0.3f, 0.06f, 0.3f), accent));
                    break;
            }

            // Brute charge telegraph: flat glowing lane on the floor (not part of the body).
            if (d.Type == EnemyType.Brute)
            {
                e.TelegraphMat = MatLib.AdditiveInstance(new Color(1f, 0.15f, 0.1f, 0.5f), 0f, 0f);
                GameObject tg = Util.Prim(PrimitiveType.Quad, e.transform, Vector3.zero, new Vector3(1.8f, 9f, 1f), e.TelegraphMat);
                Util.NoShadows(tg);
                e.Telegraph = tg.transform;
                tg.SetActive(false);
            }
        }

        static void Part(Enemy e, GameObject g)
        {
            e.Parts.Add(g.transform);
            Renderer r = g.GetComponent<Renderer>();
            if (r != null) e.Renderers.Add(r);
        }
    }
}
