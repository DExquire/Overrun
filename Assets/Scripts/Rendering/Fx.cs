using UnityEngine;

namespace Overrun.Rendering
{
    /// <summary>All particle systems, tracers and flash lights are configured in code (no assets).</summary>
    public class Fx : MonoBehaviour
    {
        public static Fx I { get; private set; }

        public static readonly Color EnemyGoo = new Color(0.62f, 0.22f, 0.85f, 1f);

        ParticleSystem sparks, splat, muzzle, fire, smoke, puff, sparkle;

        class TracerLine
        {
            public LineRenderer L;
            public Vector3 A, B;
            public float T, Dur;
            public Color C;
            public bool On;
        }

        readonly TracerLine[] tracers = new TracerLine[48];
        int tracerNext;

        Light flashLight;
        float flashIntensity;
        readonly Light[] boomLights = new Light[3];
        readonly float[] boomT = new float[3];
        int boomNext;

        void Awake()
        {
            I = this;
            sparks = Create(transform, "Sparks", true, 0.35f, 9f, 0.09f, 600, 1.5f);
            ParticleSystemRenderer sr = sparks.GetComponent<ParticleSystemRenderer>();
            sr.renderMode = ParticleSystemRenderMode.Stretch;
            sr.velocityScale = 0.04f;
            sr.lengthScale = 1.5f;
            splat = Create(transform, "Splat", false, 0.8f, 5f, 0.26f, 600, 2f);
            muzzle = Create(transform, "Muzzle", true, 0.07f, 0.5f, 0.75f, 100, 0f);
            fire = Create(transform, "Fire", true, 0.55f, 7f, 1.7f, 300, -0.3f);
            smoke = Create(transform, "Smoke", false, 1.8f, 2.5f, 2.4f, 300, -0.12f);
            puff = Create(transform, "Puff", false, 0.8f, 2f, 0.8f, 400, -0.05f);
            sparkle = Create(transform, "Sparkle", true, 0.7f, 2.5f, 0.2f, 400, -0.25f);

            Material lineMat = MatLib.Additive(Color.white, 1f, 0f);
            for (int i = 0; i < tracers.Length; i++)
            {
                GameObject g = new GameObject("Tracer" + i);
                g.transform.SetParent(transform, false);
                LineRenderer l = g.AddComponent<LineRenderer>();
                l.positionCount = 2;
                l.useWorldSpace = true;
                l.sharedMaterial = lineMat;
                l.numCapVertices = 2;
                l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                l.receiveShadows = false;
                l.startWidth = 1f;
                l.endWidth = 1f;
                l.enabled = false;
                tracers[i] = new TracerLine { L = l };
            }

            flashLight = MakeLight("MuzzleLight", 7f);
            for (int i = 0; i < boomLights.Length; i++) boomLights[i] = MakeLight("BoomLight" + i, 14f);
        }

        Light MakeLight(string name, float range)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(transform, false);
            Light l = g.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = range;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        public static ParticleSystem Create(Transform parent, string name, bool additive, float lifetime, float speed, float size, int max, float gravity)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = Color.white;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 0f;

            ParticleSystem.ShapeModule sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.15f;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            ParticleSystem.SizeOverLifetimeModule sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.4f));

            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = MatLib.Particle(additive);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;

            ps.Play();
            return ps;
        }

        static void Burst(ParticleSystem ps, Vector3 pos, Vector3 dir, float spread, float minSpeed, float maxSpeed, int n, Color c, float sizeMul = 1f)
        {
            if (ps == null) return;
            ParticleSystem.MainModule main = ps.main;
            float baseSize = main.startSize.constantMax;
            float baseLife = main.startLifetime.constantMax;
            for (int i = 0; i < n; i++)
            {
                ParticleSystem.EmitParams ep = new ParticleSystem.EmitParams();
                ep.position = pos + Random.insideUnitSphere * 0.1f;
                Vector3 d = dir + Random.insideUnitSphere * spread;
                if (d.sqrMagnitude < 1e-4f) d = Vector3.up;
                ep.velocity = d.normalized * Random.Range(minSpeed, maxSpeed);
                ep.startColor = c;
                ep.startSize = baseSize * Random.Range(0.6f, 1f) * sizeMul;
                ep.startLifetime = baseLife * Random.Range(0.6f, 1f);
                ps.Emit(ep, 1);
            }
        }

        public void Tracer(Vector3 a, Vector3 b, Color c, float width)
        {
            TracerLine t = tracers[tracerNext];
            tracerNext = (tracerNext + 1) % tracers.Length;
            t.A = a;
            t.B = b;
            t.C = c;
            t.T = 0f;
            t.Dur = 0.1f;
            t.On = true;
            t.L.widthMultiplier = width;
            t.L.SetPosition(0, a);
            t.L.SetPosition(1, b);
            t.L.enabled = true;
        }

        public void MuzzleFlash(Vector3 pos, Vector3 dir, Color c)
        {
            Burst(muzzle, pos + dir * 0.15f, dir, 0.05f, 0.2f, 0.6f, 1, new Color(c.r, c.g, c.b, 0.9f), 1.2f);
            Burst(sparks, pos, dir, 0.35f, 5f, 12f, 3, c);
            flashLight.transform.position = pos + Vector3.up * 0.3f;
            flashLight.color = c;
            flashIntensity = 3.5f;
            flashLight.enabled = true;
        }

        public void Sparks(Vector3 pos, Vector3 normal, int n)
        {
            Burst(sparks, pos, normal, 0.8f, 3f, 9f, n, new Color(1f, 0.8f, 0.45f, 1f));
        }

        public void Splat(Vector3 pos, Vector3 dir, int n)
        {
            Burst(splat, pos, dir + Vector3.up * 0.5f, 0.7f, 1.5f, 6f, n, EnemyGoo);
            Burst(sparkle, pos, Vector3.up, 1f, 0.5f, 2f, Mathf.Max(1, n / 4), new Color(0.9f, 0.4f, 1f, 1f));
        }

        public void Puff(Vector3 pos, Color c, int n)
        {
            Burst(puff, pos, Vector3.up, 1f, 0.5f, 2.5f, n, c);
        }

        public void Sparkle(Vector3 pos, Color c, int n)
        {
            Burst(sparkle, pos, Vector3.up, 0.8f, 1f, 3.5f, n, c);
        }

        public void Dust(Vector3 pos)
        {
            Burst(puff, pos + Vector3.up * 0.1f, Vector3.up * 0.3f, 1f, 0.5f, 2f, 5, new Color(0.75f, 0.68f, 0.62f, 0.55f), 0.6f);
        }

        public void Explosion(Vector3 pos, float radius)
        {
            Burst(fire, pos, Vector3.up, 1f, 2f, radius * 1.4f, 26, new Color(1f, 0.6f, 0.2f, 1f));
            Burst(fire, pos, Vector3.up, 0.6f, 1f, 3f, 8, new Color(1f, 0.95f, 0.6f, 1f), 1.4f);
            Burst(sparks, pos, Vector3.up, 1.2f, 6f, 18f, 30, new Color(1f, 0.75f, 0.3f, 1f));
            Burst(smoke, pos + Vector3.up * 0.5f, Vector3.up, 0.9f, 0.5f, 3f, 14, new Color(0.18f, 0.15f, 0.17f, 0.75f));
            Light l = boomLights[boomNext];
            boomT[boomNext] = 1f;
            boomNext = (boomNext + 1) % boomLights.Length;
            l.transform.position = pos + Vector3.up * 1.5f;
            l.color = new Color(1f, 0.6f, 0.3f);
            l.enabled = true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < tracers.Length; i++)
            {
                TracerLine t = tracers[i];
                if (!t.On) continue;
                t.T += dt;
                float k = 1f - t.T / t.Dur;
                if (k <= 0f)
                {
                    t.On = false;
                    t.L.enabled = false;
                    continue;
                }
                t.L.SetPosition(0, Vector3.Lerp(t.A, t.B, (1f - k) * 0.75f));
                t.L.startColor = new Color(t.C.r, t.C.g, t.C.b, 0.2f * k);
                t.L.endColor = new Color(t.C.r, t.C.g, t.C.b, k);
            }

            flashIntensity = Mathf.MoveTowards(flashIntensity, 0f, dt * 40f);
            flashLight.intensity = flashIntensity;
            if (flashIntensity <= 0f && flashLight.enabled) flashLight.enabled = false;

            for (int i = 0; i < boomLights.Length; i++)
            {
                if (boomT[i] <= 0f) continue;
                boomT[i] = Mathf.MoveTowards(boomT[i], 0f, dt * 2.5f);
                boomLights[i].intensity = boomT[i] * 6f;
                if (boomT[i] <= 0f) boomLights[i].enabled = false;
            }
        }
    }
}
