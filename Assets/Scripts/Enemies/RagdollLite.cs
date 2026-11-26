using System.Collections.Generic;
using UnityEngine;
using Overrun.Core;

namespace Overrun.Enemies
{
    /// <summary>
    /// "Ragdoll-lite": on death every body part becomes its own Rigidbody + BoxCollider, flung by the
    /// killing hit's velocity, then shrinks away after 3 s. Purely cosmetic and simulated locally on every peer.
    /// </summary>
    public class RagdollLite : MonoBehaviour
    {
        const int MaxActive = 24;
        static readonly List<RagdollLite> active = new List<RagdollLite>();
        static readonly int FlashId = Shader.PropertyToID("_Flash");

        readonly List<Transform> parts = new List<Transform>();
        readonly List<Vector3> baseScale = new List<Vector3>();
        readonly List<Renderer> renderers = new List<Renderer>();
        MaterialPropertyBlock mpb;
        float age;

        public static void Spawn(Enemy e, Vector3 fling)
        {
            if (e == null) return;
            while (active.Count >= MaxActive)
            {
                RagdollLite old = active[0];
                active.RemoveAt(0);
                if (old != null) Destroy(old.gameObject);
            }

            GameObject root = new GameObject("Ragdoll_" + e.Def.Name);
            RagdollLite rl = root.AddComponent<RagdollLite>();
            rl.mpb = new MaterialPropertyBlock();
            active.Add(rl);

            Vector3 center = e.transform.position + Vector3.up * e.Def.Height * 0.5f;
            float partMass = Mathf.Max(0.2f, e.Def.Mass / Mathf.Max(1, e.Parts.Count));
            for (int i = 0; i < e.Parts.Count; i++)
            {
                Transform p = e.Parts[i];
                if (p == null) continue;
                MeshFilter mf = p.GetComponent<MeshFilter>();
                MeshRenderer mr = p.GetComponent<MeshRenderer>();
                if (mf == null || mr == null || mf.sharedMesh == null) continue;

                GameObject g = new GameObject("Part");
                g.layer = Layers.Ragdoll;
                g.transform.SetParent(root.transform, false);
                g.transform.SetPositionAndRotation(p.position, p.rotation);
                g.transform.localScale = p.lossyScale;
                g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                MeshRenderer r = g.AddComponent<MeshRenderer>();
                r.sharedMaterial = mr.sharedMaterial;

                BoxCollider bc = g.AddComponent<BoxCollider>();
                Bounds b = mf.sharedMesh.bounds;
                bc.center = b.center;
                bc.size = b.size;

                Rigidbody rb = g.AddComponent<Rigidbody>();
                rb.mass = partMass;
                rb.drag = 0.3f;
                rb.angularDrag = 0.6f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                Vector3 outward = p.position - center;
                if (outward.sqrMagnitude < 1e-4f) outward = Random.onUnitSphere;
                rb.velocity = fling * Random.Range(0.75f, 1.25f) + outward.normalized * Random.Range(0.8f, 2.5f) + Vector3.up * Random.Range(0.5f, 2f);
                rb.angularVelocity = Random.insideUnitSphere * 12f;

                rl.parts.Add(g.transform);
                rl.baseScale.Add(g.transform.localScale);
                rl.renderers.Add(r);
            }
        }

        public static void ClearAll()
        {
            for (int i = 0; i < active.Count; i++) if (active[i] != null) Destroy(active[i].gameObject);
            active.Clear();
        }

        void Update()
        {
            age += Time.deltaTime;
            float flash = Mathf.Clamp01(1f - age * 5f);
            if (flash > 0f || age < 0.3f)
            {
                mpb.SetFloat(FlashId, flash);
                for (int i = 0; i < renderers.Count; i++) if (renderers[i] != null) renderers[i].SetPropertyBlock(mpb);
            }
            if (age > 3f)
            {
                float k = Mathf.Clamp01(1f - (age - 3f) / 0.6f);
                for (int i = 0; i < parts.Count; i++) if (parts[i] != null) parts[i].localScale = baseScale[i] * k;
                if (k <= 0f)
                {
                    active.Remove(this);
                    Destroy(gameObject);
                }
            }
        }
    }
}
