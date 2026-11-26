using UnityEngine;
using Overrun.Core;
using Overrun.Player;
using Overrun.Rendering;

namespace Overrun.Weapons
{
    /// <summary>
    /// Slow, visible, dodgeable orb fired by Shooters. Spawn/end are host events; every peer moves it
    /// identically (constant velocity), only the host tests collisions and applies damage.
    /// </summary>
    public class EnemyProjectile : MonoBehaviour
    {
        public ushort Id;
        public Vector3 Velocity;
        public float Damage;
        public bool HostSim;
        public bool Ended;
        float life;

        static readonly Color Pink = new Color(1f, 0.35f, 0.85f, 1f);

        public static EnemyProjectile Create(ushort id, Vector3 pos, Vector3 vel, float dmg, bool host)
        {
            GameObject g = new GameObject("Projectile" + id);
            g.transform.position = pos;
            EnemyProjectile p = g.AddComponent<EnemyProjectile>();
            p.Id = id;
            p.Velocity = vel;
            p.Damage = dmg;
            p.HostSim = host;

            Util.Prim(PrimitiveType.Sphere, g.transform, Vector3.zero, Vector3.one * 0.32f, MatLib.ToonGlow(Pink, Pink * 1.8f));
            GameObject halo = Util.Prim(PrimitiveType.Quad, g.transform, Vector3.zero, Vector3.one * 1.3f, MatLib.Additive(new Color(1f, 0.3f, 0.8f, 0.7f), 0f, 1f));
            halo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Util.NoShadows(g);

            TrailRenderer tr = g.AddComponent<TrailRenderer>();
            tr.time = 0.3f;
            tr.startWidth = 0.28f;
            tr.endWidth = 0f;
            tr.minVertexDistance = 0.1f;
            tr.sharedMaterial = MatLib.Additive(Color.white, 1f, 0f);
            tr.startColor = new Color(1f, 0.4f, 0.9f, 0.8f);
            tr.endColor = new Color(0.6f, 0.2f, 1f, 0f);
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            return p;
        }

        void Update()
        {
            if (Ended && HostSim) return;
            float dt = Time.deltaTime;
            life += dt;
            Vector3 p0 = transform.position;
            Vector3 step = Velocity * dt;
            float dist = step.magnitude;

            if (HostSim)
            {
                CombatSystem cs = CombatSystem.I;
                RaycastHit h;
                if (dist > 1e-5f && Physics.Raycast(p0, step / dist, out h, dist + 0.15f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                {
                    cs.HostEndProjectile(this, h.point);
                    return;
                }
                PlayerManager pm = PlayerManager.I;
                if (pm != null)
                {
                    for (int i = 0; i < pm.List.Count; i++)
                    {
                        PlayerAvatar av = pm.List[i];
                        if (av == null || !av.Alive || av.Dodging) continue;
                        Vector3 c = av.transform.position + Vector3.up * 1f;
                        if (Util.DistPointSegment(c, p0, p0 + step) < 0.6f)
                        {
                            pm.HostDamagePlayer(av, Damage, Util.Flat(Velocity).normalized * 5f);
                            cs.HostEndProjectile(this, c);
                            return;
                        }
                    }
                }
                if (life > 5f)
                {
                    cs.HostEndProjectile(this, p0);
                    return;
                }
            }
            else if (life > 6f)
            {
                if (CombatSystem.I != null) CombatSystem.I.ForgetProjectile(Id);
                Destroy(gameObject);
                return;
            }
            transform.position = p0 + step;
        }
    }
}
