using System.Collections.Generic;
using UnityEngine;
using Overrun.Core;
using Overrun.Net;
using Overrun.Player;
using Overrun.Enemies;
using Overrun.Rendering;
using Overrun.Audio;

namespace Overrun.World
{
    /// <summary>
    /// Builds the 50x50 evening arena from a seed (identical on every peer): tiled ground, perimeter walls,
    /// spawn gates, crates, cover walls, loose physics crates, explosive barrels and lamp posts.
    /// Also resolves barrel explosions (host damage + everyone's cosmetic physics) and replicates the
    /// loose physics crates (host simulates, clients interpolate PropSnapshots - see NetProp).
    /// </summary>
    public class ArenaBuilder : MonoBehaviour
    {
        public static ArenaBuilder I { get; private set; }

        public const float Half = 25f;
        public const float PlayHalf = 23.8f;
        public const float BlastRadius = 5.5f;

        public const int PropChunk = 100;

        public readonly List<Barrel> Barrels = new List<Barrel>();
        public readonly List<NetProp> Props = new List<NetProp>();
        public Vector3[] Gates { get; private set; }

        Transform root;
        readonly List<Vector3> placed = new List<Vector3>();

        struct PendingBoom
        {
            public Barrel B;
            public float T;
            public byte Attacker;
        }
        readonly List<PendingBoom> pending = new List<PendingBoom>();
        readonly List<NetProp> propScratch = new List<NetProp>();
        readonly Collider[] overlap = new Collider[16];

        void Awake()
        {
            I = this;
            Gates = new Vector3[]
            {
                new Vector3(0f, 0f, Half - 0.6f), new Vector3(0f, 0f, -Half + 0.6f),
                new Vector3(Half - 0.6f, 0f, 0f), new Vector3(-Half + 0.6f, 0f, 0f)
            };
        }

        public Vector3 RandomSpawnPoint()
        {
            int k = Random.Range(0, Gates.Length);
            Vector3 g = Gates[k];
            Vector3 inward = -g.normalized;
            Vector3 lateral = Vector3.Cross(Vector3.up, inward);
            return g + inward * Random.Range(1.4f, 2.4f) + lateral * Random.Range(-1.6f, 1.6f);
        }

        public Vector3 PlayerSpawn(int index)
        {
            float a = (index % 8) * 45f + 45f;
            return Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 2.2f);
        }

        public static Vector3 Clamp(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, -PlayHalf, PlayHalf);
            p.z = Mathf.Clamp(p.z, -PlayHalf, PlayHalf);
            return p;
        }

        public void Clear()
        {
            if (root != null) Destroy(root.gameObject);
            root = null;
            Barrels.Clear();
            Props.Clear();
            placed.Clear();
            pending.Clear();
        }

        public void Build(int seed)
        {
            Clear();
            root = new GameObject("Arena").transform;
            System.Random rng = new System.Random(seed);

            // Ground (extends beyond the walls into the fog).
            GameObject ground = Util.Prim(PrimitiveType.Cube, root, new Vector3(0f, -0.5f, 0f), new Vector3(160f, 1f, 160f), MatLib.Ground(), true);
            ground.name = "Ground";

            BuildWalls();
            BuildGates();

            Vector3[] lamps =
            {
                new Vector3(-11f, 0f, -11f), new Vector3(11f, 0f, -11f), new Vector3(-11f, 0f, 11f), new Vector3(11f, 0f, 11f),
                new Vector3(4f, 0f, 16.5f), new Vector3(-4f, 0f, -16.5f)
            };
            for (int i = 0; i < lamps.Length; i++)
            {
                BuildLamp(lamps[i]);
                placed.Add(lamps[i]);
            }

            for (int i = 0; i < 9; i++)
            {
                Vector3 p = Vector3.zero;
                if (!FindSpot(rng, 3.4f, out p)) continue;
                BuildCrateStack(rng, p);
            }
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = Vector3.zero;
                if (!FindSpot(rng, 3.8f, out p)) continue;
                BuildCoverWall(rng, p);
            }
            for (int i = 0; i < 10; i++)
            {
                Vector3 p = Vector3.zero;
                if (!FindSpot(rng, 2.6f, out p)) continue;
                BuildBarrel(p);
            }
            for (int i = 0; i < 16; i++)
            {
                Vector3 p = Vector3.zero;
                if (!FindSpot(rng, 1.4f, out p)) continue;
                BuildDebris(rng, p);
            }
            BuildDecor(rng);
        }

        bool FindSpot(System.Random rng, float spacing, out Vector3 pos)
        {
            pos = Vector3.zero;
            for (int attempt = 0; attempt < 120; attempt++)
            {
                Vector3 p = new Vector3(Util.Range(rng, -20.5f, 20.5f), 0f, Util.Range(rng, -20.5f, 20.5f));
                if (p.magnitude < 5f) continue;
                bool ok = true;
                for (int g = 0; g < Gates.Length && ok; g++) if ((p - Gates[g]).magnitude < 6f) ok = false;
                for (int k = 0; k < placed.Count && ok; k++) if ((p - placed[k]).magnitude < spacing) ok = false;
                if (!ok) continue;
                placed.Add(p);
                pos = p;
                return true;
            }
            return false;
        }

        void BuildWalls()
        {
            Material stone = MatLib.Toon(new Color(0.46f, 0.42f, 0.52f), 0.3f);
            Material trim = MatLib.Toon(new Color(0.6f, 0.55f, 0.64f), 0.35f);
            Material post = MatLib.Toon(new Color(0.34f, 0.3f, 0.4f), 0.3f);
            float h = 2.4f;
            float len = Half * 2f + 1f;
            Vector3[] centers = { new Vector3(0f, h * 0.5f, Half + 0.5f), new Vector3(0f, h * 0.5f, -Half - 0.5f), new Vector3(Half + 0.5f, h * 0.5f, 0f), new Vector3(-Half - 0.5f, h * 0.5f, 0f) };
            Vector3[] sizes = { new Vector3(len, h, 1f), new Vector3(len, h, 1f), new Vector3(1f, h, len), new Vector3(1f, h, len) };
            for (int i = 0; i < 4; i++)
            {
                GameObject wall = Util.Prim(PrimitiveType.Cube, root, centers[i], sizes[i], stone, true);
                wall.name = "Wall";
                Vector3 ts = sizes[i] + new Vector3(0.3f, 0f, 0.3f);
                ts.y = 0.25f;
                Util.Prim(PrimitiveType.Cube, root, centers[i] + Vector3.up * (h * 0.5f + 0.1f), ts, trim);
            }
            for (float x = -Half; x <= Half + 0.01f; x += 6.25f)
            {
                Util.Prim(PrimitiveType.Cube, root, new Vector3(x, 1.4f, Half + 0.5f), new Vector3(1.3f, 2.8f, 1.3f), post);
                Util.Prim(PrimitiveType.Cube, root, new Vector3(x, 1.4f, -Half - 0.5f), new Vector3(1.3f, 2.8f, 1.3f), post);
                Util.Prim(PrimitiveType.Cube, root, new Vector3(Half + 0.5f, 1.4f, x), new Vector3(1.3f, 2.8f, 1.3f), post);
                Util.Prim(PrimitiveType.Cube, root, new Vector3(-Half - 0.5f, 1.4f, x), new Vector3(1.3f, 2.8f, 1.3f), post);
            }
        }

        void BuildGates()
        {
            Material frame = MatLib.Toon(new Color(0.22f, 0.14f, 0.28f), 0.4f);
            Material rune = MatLib.ToonGlow(new Color(0.6f, 0.2f, 0.9f), new Color(0.7f, 0.2f, 1f));
            Material portal = MatLib.Additive(new Color(0.65f, 0.2f, 1f, 0.55f), 0f, 1f);
            for (int i = 0; i < Gates.Length; i++)
            {
                Vector3 g = Gates[i];
                Vector3 inward = -g.normalized;
                Transform t = Util.Pivot(root, "Gate" + i, new Vector3(g.x, 0f, g.z));
                t.rotation = Quaternion.LookRotation(inward, Vector3.up);
                Util.Prim(PrimitiveType.Cube, t, new Vector3(-2.3f, 1.8f, 0f), new Vector3(0.7f, 3.6f, 0.9f), frame, true);
                Util.Prim(PrimitiveType.Cube, t, new Vector3(2.3f, 1.8f, 0f), new Vector3(0.7f, 3.6f, 0.9f), frame, true);
                Util.Prim(PrimitiveType.Cube, t, new Vector3(0f, 3.8f, 0f), new Vector3(5.4f, 0.6f, 1f), frame);
                Util.Prim(PrimitiveType.Cube, t, new Vector3(0f, 3.8f, -0.52f), new Vector3(2.4f, 0.18f, 0.05f), rune);
                GameObject q = Util.Prim(PrimitiveType.Quad, t, new Vector3(0f, 1.75f, 0.1f), new Vector3(4f, 3.5f, 1f), portal);
                Util.NoShadows(q);
                GameObject glow = Util.Prim(PrimitiveType.Quad, t, new Vector3(0f, 0.03f, 1.6f), new Vector3(5f, 3.2f, 1f), MatLib.Additive(new Color(0.6f, 0.2f, 1f, 0.35f), 0f, 1f));
                glow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Util.NoShadows(glow);
                GameObject lg = new GameObject("GateLight");
                lg.transform.SetParent(t, false);
                lg.transform.localPosition = new Vector3(0f, 2f, 1.5f);
                Light l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(0.7f, 0.3f, 1f);
                l.range = 8f;
                l.intensity = 1.6f;
                l.shadows = LightShadows.None;
            }
        }

        void BuildLamp(Vector3 p)
        {
            Material pole = MatLib.Toon(new Color(0.16f, 0.15f, 0.2f), 0.4f);
            Material bulb = MatLib.ToonGlow(new Color(1f, 0.85f, 0.55f), new Color(1f, 0.75f, 0.4f) * 1.5f);
            Transform t = Util.Pivot(root, "Lamp", p);
            Util.Prim(PrimitiveType.Cylinder, t, new Vector3(0f, 0.15f, 0f), new Vector3(0.5f, 0.15f, 0.5f), pole);
            GameObject shaft = Util.Prim(PrimitiveType.Cylinder, t, new Vector3(0f, 1.9f, 0f), new Vector3(0.16f, 1.9f, 0.16f), pole, true);
            shaft.name = "LampPole";
            Util.Prim(PrimitiveType.Cube, t, new Vector3(0f, 3.75f, 0f), new Vector3(0.6f, 0.12f, 0.6f), pole);
            GameObject b = Util.Prim(PrimitiveType.Sphere, t, new Vector3(0f, 3.5f, 0f), Vector3.one * 0.45f, bulb);
            Util.NoShadows(b);
            GameObject pool = Util.Prim(PrimitiveType.Quad, t, new Vector3(0f, 0.03f, 0f), new Vector3(7f, 7f, 1f), MatLib.Additive(new Color(1f, 0.7f, 0.35f, 0.18f), 0f, 1f));
            pool.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Util.NoShadows(pool);
            GameObject lg = new GameObject("LampLight");
            lg.transform.SetParent(t, false);
            lg.transform.localPosition = new Vector3(0f, 3.3f, 0f);
            Light l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.72f, 0.42f);
            l.range = 11f;
            l.intensity = 2f;
            l.shadows = LightShadows.None;
        }

        void BuildCrateStack(System.Random rng, Vector3 p)
        {
            Material wood = MatLib.Toon(new Color(0.62f, 0.42f, 0.24f), 0.3f);
            Material band = MatLib.Toon(new Color(0.38f, 0.24f, 0.14f), 0.3f);
            Transform t = Util.Pivot(root, "Crates", p);
            t.rotation = Quaternion.Euler(0f, Util.Range(rng, 0f, 90f), 0f);
            int count = rng.Next(1, 4);
            for (int i = 0; i < count; i++)
            {
                float s = Util.Range(rng, 1.2f, 1.6f);
                Vector3 off = i == 0 ? Vector3.zero : (i == 1 ? new Vector3(s * 0.95f, 0f, Util.Range(rng, -0.3f, 0.3f)) : new Vector3(s * 0.4f, s, 0f));
                if (i == 2) off.y = 1.4f;
                GameObject c = Util.Prim(PrimitiveType.Cube, t, off + Vector3.up * (s * 0.5f), Vector3.one * s, wood, true);
                c.transform.localRotation = Quaternion.Euler(0f, Util.Range(rng, -12f, 12f), 0f);
                Util.Prim(PrimitiveType.Cube, c.transform, Vector3.zero, new Vector3(1.02f, 0.14f, 1.02f), band);
                Util.Prim(PrimitiveType.Cube, c.transform, Vector3.zero, new Vector3(0.14f, 1.02f, 1.02f), band);
            }
        }

        void BuildCoverWall(System.Random rng, Vector3 p)
        {
            Material stone = MatLib.Toon(new Color(0.55f, 0.5f, 0.56f), 0.3f);
            Material cap = MatLib.Toon(new Color(0.66f, 0.62f, 0.68f), 0.35f);
            Transform t = Util.Pivot(root, "Cover", p);
            t.rotation = Quaternion.Euler(0f, rng.Next(0, 2) == 0 ? 0f : 90f, 0f);
            float len = Util.Range(rng, 3f, 4.5f);
            Util.Prim(PrimitiveType.Cube, t, new Vector3(0f, 0.55f, 0f), new Vector3(len, 1.1f, 0.6f), stone, true);
            Util.Prim(PrimitiveType.Cube, t, new Vector3(0f, 1.15f, 0f), new Vector3(len + 0.15f, 0.12f, 0.75f), cap);
        }

        void BuildBarrel(Vector3 p)
        {
            Material red = MatLib.Toon(new Color(0.85f, 0.14f, 0.1f), 0.45f);
            Material ring = MatLib.Toon(new Color(0.3f, 0.08f, 0.06f), 0.3f);
            Material stripe = MatLib.ToonGlow(new Color(1f, 0.8f, 0.2f), new Color(0.5f, 0.35f, 0.05f));
            GameObject g = new GameObject("Barrel");
            g.transform.SetParent(root, false);
            g.transform.position = p;
            g.layer = Layers.Prop;
            CapsuleCollider cc = g.AddComponent<CapsuleCollider>();
            cc.radius = 0.42f;
            cc.height = 1.25f;
            cc.center = new Vector3(0f, 0.62f, 0f);
            Barrel b = g.AddComponent<Barrel>();
            b.Index = Barrels.Count;
            b.Col = cc;
            Transform vis = Util.Pivot(g.transform, "Visual", Vector3.zero);
            b.Visual = vis.gameObject;
            Util.Prim(PrimitiveType.Cylinder, vis, new Vector3(0f, 0.62f, 0f), new Vector3(0.8f, 0.6f, 0.8f), red);
            Util.Prim(PrimitiveType.Cylinder, vis, new Vector3(0f, 0.25f, 0f), new Vector3(0.84f, 0.03f, 0.84f), ring);
            Util.Prim(PrimitiveType.Cylinder, vis, new Vector3(0f, 1f, 0f), new Vector3(0.84f, 0.03f, 0.84f), ring);
            Util.Prim(PrimitiveType.Cylinder, vis, new Vector3(0f, 0.62f, 0f), new Vector3(0.82f, 0.08f, 0.82f), stripe);
            Util.Prim(PrimitiveType.Cylinder, vis, new Vector3(0.18f, 1.24f, 0.1f), new Vector3(0.12f, 0.03f, 0.12f), ring);
            Util.SetLayer(g, Layers.Prop);
            Barrels.Add(b);
        }

        void BuildDebris(System.Random rng, Vector3 p)
        {
            Material wood = MatLib.Toon(new Color(0.7f, 0.5f, 0.3f), 0.3f);
            Material band = MatLib.Toon(new Color(0.42f, 0.28f, 0.16f), 0.3f);
            float s = Util.Range(rng, 0.5f, 0.75f);
            GameObject c = Util.Prim(PrimitiveType.Cube, root, p + Vector3.up * (s * 0.5f + 0.02f), Vector3.one * s, wood, true);
            c.name = "LooseCrate";
            c.transform.rotation = Quaternion.Euler(0f, Util.Range(rng, 0f, 90f), 0f);
            Util.Prim(PrimitiveType.Cube, c.transform, Vector3.zero, new Vector3(1.03f, 0.18f, 1.03f), band);
            Util.SetLayer(c, Layers.Debris);
            Rigidbody rb = c.AddComponent<Rigidbody>();
            rb.mass = s * 2f;
            rb.drag = 0.4f;
            rb.angularDrag = 0.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            NetProp np = c.AddComponent<NetProp>();
            np.Index = Props.Count;
            np.Body = rb;
            np.SetAuthority(!(NetManager.I != null && NetManager.I.IsClient));
            Props.Add(np);
        }

        void BuildDecor(System.Random rng)
        {
            Material trunk = MatLib.Toon(new Color(0.32f, 0.22f, 0.18f), 0.3f);
            Material leaf = MatLib.Toon(new Color(0.24f, 0.36f, 0.26f), 0.4f);
            Material leaf2 = MatLib.Toon(new Color(0.34f, 0.3f, 0.42f), 0.4f);
            Material rock = MatLib.Toon(new Color(0.42f, 0.4f, 0.46f), 0.3f);
            for (int i = 0; i < 46; i++)
            {
                float a = Util.Range(rng, 0f, Mathf.PI * 2f);
                float r = Util.Range(rng, Half + 4f, Half + 18f);
                Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                Transform t = Util.Pivot(root, "Tree", p);
                float s = Util.Range(rng, 0.8f, 1.6f);
                Util.Prim(PrimitiveType.Cylinder, t, new Vector3(0f, 1.2f * s, 0f), new Vector3(0.4f, 1.2f, 0.4f) * s, trunk);
                Material lm = rng.Next(0, 3) == 0 ? leaf2 : leaf;
                Util.Prim(PrimitiveType.Sphere, t, new Vector3(0f, 3f * s, 0f), new Vector3(2.6f, 2.2f, 2.6f) * s, lm);
                Util.Prim(PrimitiveType.Sphere, t, new Vector3(0.6f * s, 3.8f * s, 0.2f), new Vector3(1.8f, 1.6f, 1.8f) * s, lm);
            }
            for (int i = 0; i < 26; i++)
            {
                Vector3 p = new Vector3(Util.Range(rng, -22f, 22f), 0f, Util.Range(rng, -22f, 22f));
                float s = Util.Range(rng, 0.2f, 0.5f);
                GameObject g = Util.Prim(PrimitiveType.Sphere, root, p, new Vector3(s * 1.4f, s * 0.6f, s), rock);
                g.transform.rotation = Quaternion.Euler(0f, Util.Range(rng, 0f, 360f), 0f);
            }
        }

        // ------------------------------------------------------------------ barrels

        public void HostExplode(Barrel b, byte attacker)
        {
            if (b == null || b.Exploded) return;
            NetManager nm = NetManager.I;
            if (nm == null || !nm.IsHost) return;
            Vector3 pos = b.transform.position + Vector3.up * 0.6f;

            NetWriter ev = nm.BeginEvent(NetEvent.BarrelExplode);
            ev.WriteByte((byte)b.Index);
            ev.WriteByte(attacker);
            nm.SendEvent(); // marks it exploded locally (collider off) + visuals

            Collider[] hits = Physics.OverlapSphere(pos, BlastRadius, (1 << Layers.Enemy) | (1 << Layers.Prop), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i];
                if (c == null) continue;
                Enemy e = c.GetComponentInParent<Enemy>();
                if (e != null && !e.Dead)
                {
                    Vector3 to = e.transform.position + Vector3.up - pos;
                    float d = to.magnitude;
                    float k = 1f - Mathf.Clamp01(d / BlastRadius);
                    Vector3 dir = Util.Flat(to).sqrMagnitude > 1e-4f ? Util.Flat(to).normalized : Random.onUnitSphere;
                    Vector3 knock = dir * (6f + 14f * k) + Vector3.up * (4f + 6f * k);
                    if (EnemyManager.I != null) EnemyManager.I.HostDamage(e, 30f + 130f * k, knock, attacker, e.transform.position + Vector3.up);
                    continue;
                }
                Barrel other = c.GetComponentInParent<Barrel>();
                if (other != null && !other.Exploded && other != b)
                    pending.Add(new PendingBoom { B = other, T = Time.time + Random.Range(0.12f, 0.25f), Attacker = attacker });
            }

            PlayerManager pm = PlayerManager.I;
            if (pm != null)
            {
                for (int i = 0; i < pm.List.Count; i++)
                {
                    PlayerAvatar av = pm.List[i];
                    if (av == null || !av.Alive) continue;
                    float d = Vector3.Distance(av.transform.position + Vector3.up, pos);
                    if (d < BlastRadius) pm.HostDamagePlayer(av, 6f + 30f * (1f - d / BlastRadius), Vector3.zero);
                }
            }
        }

        public void HostResetBarrels()
        {
            NetManager nm = NetManager.I;
            if (nm == null || !nm.IsHost) return;
            bool any = false;
            for (int i = 0; i < Barrels.Count; i++) if (Barrels[i].Exploded) any = true;
            pending.Clear();
            if (!any) return;
            nm.BeginEvent(NetEvent.BarrelsReset);
            nm.SendEvent();
        }

        void Update()
        {
            if (pending.Count == 0) return;
            for (int i = 0; i < pending.Count; i++)
            {
                if (pending[i].T > Time.time) continue;
                PendingBoom pb = pending[i];
                pending.RemoveAt(i);
                HostExplode(pb.B, pb.Attacker);
                return; // list may have grown; continue next frame
            }
        }

        /// <summary>Join-time world state: barrel count + exploded bitmask.</summary>
        public void WriteBarrelMask(NetWriter w)
        {
            int n = Mathf.Min(Barrels.Count, 255);
            w.WriteByte((byte)n);
            for (int i = 0; i < n; i += 8)
            {
                int bits = 0;
                for (int k = 0; k < 8 && i + k < n; k++) if (Barrels[i + k].Exploded) bits |= 1 << k;
                w.WriteByte((byte)bits);
            }
        }

        /// <summary>Client: applies the mask silently (no FX). Returns false on a truncated packet (nothing applied).</summary>
        public bool ReadBarrelMask(NetReader r)
        {
            int n = r.ReadByte();
            int bytes = (n + 7) / 8;
            byte[] mask = new byte[bytes];
            for (int i = 0; i < bytes; i++) mask[i] = r.ReadByte();
            if (!r.Ok) return false;
            for (int i = 0; i < n && i < Barrels.Count; i++)
            {
                bool ex = (mask[i >> 3] & (1 << (i & 7))) != 0;
                Barrel b = Barrels[i];
                if (ex && !b.Exploded) b.SetExploded();
                else if (!ex && b.Exploded) b.Restore();
            }
            return true;
        }

        // ------------------------------------------------------------------ physics props

        void WritePropPose(NetWriter w, NetProp p)
        {
            Vector3 pos = p.Pos;
            w.WriteByte((byte)p.Index);
            w.WriteCm(pos.x);
            w.WriteCm(pos.y);
            w.WriteCm(pos.z);
            w.WriteQuat(p.Rot);
        }

        /// <summary>Host, 20 Hz: props that moved since they were last sent (all of them when full). 11 bytes each, chunked.</summary>
        public void HostBroadcastProps(NetManager nm, bool full)
        {
            propScratch.Clear();
            for (int i = 0; i < Props.Count && i < 256; i++)
            {
                NetProp p = Props[i];
                if (p == null || p.Body == null) continue;
                if (full || p.HostMoved()) propScratch.Add(p);
            }
            if (propScratch.Count == 0) return;
            float t = nm.ServerTime;
            int idx = 0;
            while (idx < propScratch.Count)
            {
                int n = Mathf.Min(PropChunk, propScratch.Count - idx);
                NetWriter w = nm.Begin(MsgType.PropSnapshot);
                w.WriteFloat(t);
                w.WriteByte((byte)n);
                for (int k = 0; k < n; k++)
                {
                    NetProp p = propScratch[idx + k];
                    WritePropPose(w, p);
                    p.SentPos = p.Pos;
                    p.SentRot = p.Rot;
                }
                nm.Broadcast();
                idx += n;
            }
        }

        public void ReadPropSnapshot(NetReader r)
        {
            float t = r.ReadFloat();
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                int idx = r.ReadByte();
                float x = r.ReadCm();
                float y = r.ReadCm();
                float z = r.ReadCm();
                Quaternion q = r.ReadQuat();
                if (!r.Ok) break;
                if (idx >= Props.Count || Props[idx] == null) continue;
                Props[idx].Push(t, new Vector3(x, y, z), q);
            }
        }

        /// <summary>Join-time world state: [count] poses starting at <paramref name="start"/>. Returns the next start index.</summary>
        public int WritePropPoses(NetWriter w, int start)
        {
            int end = Mathf.Min(Mathf.Min(Props.Count, 256), start + PropChunk);
            int at = w.Length;
            w.WriteByte(0);
            int written = 0;
            for (int i = start; i < end; i++)
            {
                if (Props[i] == null) continue;
                WritePropPose(w, Props[i]);
                written++;
            }
            w.Buffer[at] = (byte)written;
            return end > start ? end : Props.Count;
        }

        public void ReadPropPoses(NetReader r)
        {
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                int idx = r.ReadByte();
                float x = r.ReadCm();
                float y = r.ReadCm();
                float z = r.ReadCm();
                Quaternion q = r.ReadQuat();
                if (!r.Ok) break;
                if (idx >= Props.Count || Props[idx] == null) continue;
                Props[idx].SnapTo(new Vector3(x, y, z), q); // ignored once live snapshots arrived
            }
        }

        /// <summary>
        /// Host: remote avatars have no collider here (their CharacterController lives on their own machine,
        /// where crates are kinematic), so emulate their walking push on the authoritative crates.
        /// </summary>
        void FixedUpdate()
        {
            NetManager nm = NetManager.I;
            PlayerManager pm = PlayerManager.I;
            if (nm == null || !nm.IsHost || pm == null || Props.Count == 0) return;
            for (int i = 0; i < pm.List.Count; i++)
            {
                PlayerAvatar av = pm.List[i];
                if (av == null || av.Mode != AvatarMode.Remote || av.Dead) continue;
                Vector3 v = Util.Flat(av.Velocity);
                float speed = v.magnitude;
                if (speed < 0.2f) continue;
                Vector3 dir = v / speed;
                Vector3 p = av.transform.position;
                int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.4f, p + Vector3.up * 1.4f, 0.5f, overlap, 1 << Layers.Debris, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    Rigidbody rb = overlap[k].attachedRigidbody;
                    if (rb == null || rb.isKinematic) continue;
                    if (Vector3.Dot(Util.Flat(rb.worldCenterOfMass - p), dir) <= 0f) continue; // only what's in front
                    float along = Vector3.Dot(rb.velocity, dir);
                    if (along < speed) rb.AddForce(dir * Mathf.Min(3f, speed - along), ForceMode.VelocityChange);
                }
            }
        }

        public void OnEvent(NetEvent e, NetReader r)
        {
            if (e == NetEvent.BarrelsReset)
            {
                for (int i = 0; i < Barrels.Count; i++)
                {
                    if (!Barrels[i].Exploded) continue;
                    Barrels[i].Restore();
                    if (Fx.I != null) Fx.I.Puff(Barrels[i].transform.position + Vector3.up * 0.6f, new Color(1f, 0.9f, 0.8f, 0.6f), 8);
                }
                return;
            }

            int idx = r.ReadByte();
            r.ReadByte();
            if (!r.Ok || idx < 0 || idx >= Barrels.Count) return;
            Barrel b = Barrels[idx];
            b.SetExploded();
            Vector3 pos = b.transform.position + Vector3.up * 0.6f;

            if (Fx.I != null) Fx.I.Explosion(pos, BlastRadius);
            AudioManager au = AudioManager.I;
            if (au != null) au.PlayAt(au.Explosion, pos, 1f, Random.Range(0.9f, 1.05f));

            // Loose crates (dynamic only on the host, replicated) and cosmetic ragdoll parts (local) get blown away.
            Collider[] hits = Physics.OverlapSphere(pos, BlastRadius * 1.6f, Layers.PhysicsFxMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Rigidbody rb = hits[i].attachedRigidbody;
                if (rb == null || rb.isKinematic) continue;
                rb.AddExplosionForce(15f, pos, BlastRadius * 1.6f, 1.5f, ForceMode.VelocityChange);
            }

            // Knock back avatars this peer simulates (own player, host bots).
            PlayerManager pm = PlayerManager.I;
            if (pm != null)
            {
                for (int i = 0; i < pm.List.Count; i++)
                {
                    PlayerAvatar av = pm.List[i];
                    if (av == null || av.Mode == AvatarMode.Remote || av.Dead) continue;
                    Vector3 to = Util.Flat(av.transform.position - pos);
                    float d = to.magnitude;
                    if (d >= BlastRadius * 1.3f) continue;
                    float k = 1f - d / (BlastRadius * 1.3f);
                    av.ApplyKnock((d > 0.01f ? to / d : Vector3.forward) * 16f * k);
                }
            }

            CameraRig cam = CameraRig.I;
            if (cam != null)
            {
                Vector3 focus = cam.Target != null ? cam.Target.position : Vector3.zero;
                float dist = Vector3.Distance(focus, pos);
                cam.Shake(Mathf.Lerp(0.7f, 0.15f, Mathf.Clamp01(dist / 25f)));
            }
        }
    }
}
