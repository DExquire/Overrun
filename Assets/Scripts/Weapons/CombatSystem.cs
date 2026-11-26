using System.Collections.Generic;
using UnityEngine;
using Overrun.Core;
using Overrun.Net;
using Overrun.Player;
using Overrun.Enemies;
using Overrun.World;
using Overrun.Rendering;
using Overrun.Audio;

namespace Overrun.Weapons
{
    /// <summary>
    /// Hitscan resolution (host), shot rendering (everyone) and enemy projectiles.
    /// The shooter renders its own tracers instantly and ignores the host's Shot echo.
    /// </summary>
    public class CombatSystem : MonoBehaviour
    {
        public static CombatSystem I { get; private set; }

        public const float ShotHeight = 1.1f;
        const int MaxPellets = 12;
        const byte KindWorld = 0, KindEnemy = 1, KindProp = 2, KindNone = 3;

        readonly Vector3[] dirs = new Vector3[MaxPellets];
        readonly Vector3[] ends = new Vector3[MaxPellets];
        readonly byte[] kinds = new byte[MaxPellets];
        readonly List<Enemy> hitEnemies = new List<Enemy>();
        readonly List<float> hitDamage = new List<float>();
        readonly List<Vector3> hitPoint = new List<Vector3>();
        readonly List<Barrel> hitBarrels = new List<Barrel>();

        readonly Dictionary<ushort, EnemyProjectile> projectiles = new Dictionary<ushort, EnemyProjectile>();
        ushort nextProjectile = 1;

        void Awake() { I = this; }

        // ------------------------------------------------------------------ local (instant) visuals

        public void LocalShot(byte shooter, Vector3 origin, Vector3 dir, WeaponType w, int seed)
        {
            WeaponDef d = WeaponDef.Get(w);
            int n = WeaponDef.PelletDirs(dir, d, seed, dirs);
            for (int i = 0; i < n; i++)
            {
                RaycastHit h;
                if (Physics.Raycast(origin, dirs[i], out h, d.Range, Layers.ShotMask, QueryTriggerInteraction.Ignore))
                {
                    ends[i] = h.point;
                    kinds[i] = h.collider.GetComponentInParent<Enemy>() != null ? KindEnemy : KindWorld;
                }
                else
                {
                    ends[i] = origin + dirs[i] * d.Range;
                    kinds[i] = KindNone;
                }
            }
            RenderShot(origin, dir, n, w, true);
        }

        void RenderShot(Vector3 origin, Vector3 dir, int n, WeaponType w, bool local)
        {
            WeaponDef d = WeaponDef.Get(w);
            Fx fx = Fx.I;
            if (fx != null)
            {
                fx.MuzzleFlash(origin, dir, d.TracerColor);
                for (int i = 0; i < n; i++)
                {
                    fx.Tracer(origin, ends[i], d.TracerColor, d.TracerWidth);
                    if (kinds[i] == KindEnemy) fx.Splat(ends[i], -dir, 3);
                    else if (kinds[i] != KindNone) fx.Sparks(ends[i], -dir, 4);
                }
            }
            AudioManager au = AudioManager.I;
            if (au != null) au.PlayAt(au.ShotClip(w), origin, local ? 0.75f : 0.5f, Random.Range(0.93f, 1.07f));
        }

        // ------------------------------------------------------------------ host

        public void HostFire(byte shooter, Vector3 origin, Vector3 dir, WeaponType w, int seed)
        {
            PlayerManager pm = PlayerManager.I;
            if (pm == null) return;
            PlayerAvatar av = pm.Get(shooter);
            if (av == null || av.Dead) return;
            GameSession gs = GameSession.I;
            if (gs != null && gs.Phase == GamePhase.GameOver) return;

            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            dir.Normalize();
            Vector3 expected = av.transform.position + Vector3.up * ShotHeight;
            if ((origin - expected).sqrMagnitude > 9f || float.IsNaN(origin.x)) origin = expected + dir * 0.6f;
            origin.y = ShotHeight;

            WeaponDef d = WeaponDef.Get(w);
            float dmg = d.Damage * av.Stats.DamageMul;
            int n = WeaponDef.PelletDirs(dir, d, seed, dirs);
            hitEnemies.Clear();
            hitDamage.Clear();
            hitPoint.Clear();
            hitBarrels.Clear();

            for (int i = 0; i < n; i++)
            {
                RaycastHit h;
                if (Physics.Raycast(origin, dirs[i], out h, d.Range, Layers.ShotMask, QueryTriggerInteraction.Ignore))
                {
                    ends[i] = h.point;
                    Enemy e = h.collider.GetComponentInParent<Enemy>();
                    if (e != null && !e.Dead)
                    {
                        kinds[i] = KindEnemy;
                        int idx = hitEnemies.IndexOf(e);
                        if (idx < 0)
                        {
                            hitEnemies.Add(e);
                            hitDamage.Add(dmg);
                            hitPoint.Add(h.point);
                        }
                        else hitDamage[idx] += dmg;
                    }
                    else
                    {
                        Barrel b = h.collider.GetComponentInParent<Barrel>();
                        if (b != null)
                        {
                            kinds[i] = KindProp;
                            if (!hitBarrels.Contains(b)) hitBarrels.Add(b);
                        }
                        else kinds[i] = KindWorld;
                    }
                }
                else
                {
                    ends[i] = origin + dirs[i] * d.Range;
                    kinds[i] = KindNone;
                }
            }

            NetWriter ev = NetManager.I.BeginEvent(NetEvent.Shot);
            ev.WriteByte(shooter);
            ev.WriteByte((byte)w);
            ev.WriteVector3(origin);
            ev.WriteByte((byte)n);
            for (int i = 0; i < n; i++)
            {
                ev.WriteVector3(ends[i]);
                ev.WriteByte(kinds[i]);
            }
            NetManager.I.SendEvent();

            for (int i = 0; i < hitEnemies.Count; i++)
            {
                Enemy e = hitEnemies[i];
                if (e == null || e.Dead) continue;
                float share = hitDamage[i] / Mathf.Max(1f, dmg);
                Vector3 knock = dir * d.Knock * Mathf.Sqrt(share);
                EnemyManager.I.HostDamage(e, hitDamage[i], knock, shooter, hitPoint[i]);
            }
            for (int i = 0; i < hitBarrels.Count; i++) hitBarrels[i].HostDamage(dmg * 2f, shooter);
        }

        public void OnShotEvent(NetReader r)
        {
            byte shooter = r.ReadByte();
            WeaponType w = (WeaponType)Mathf.Min(r.ReadByte(), WeaponDef.Count - 1);
            Vector3 origin = r.ReadVector3();
            int n = Mathf.Min(r.ReadByte(), MaxPellets);
            for (int i = 0; i < n; i++)
            {
                ends[i] = r.ReadVector3();
                kinds[i] = r.ReadByte();
            }
            if (!r.Ok || n == 0) return;
            if (NetManager.I != null && shooter == NetManager.I.LocalId) return; // already rendered locally
            Vector3 dir = Util.Flat(ends[0] - origin);
            dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            RenderShot(origin, dir, n, w, false);
            PlayerAvatar av = PlayerManager.I != null ? PlayerManager.I.Get(shooter) : null;
            if (av != null && av.Rig != null) av.Rig.Kick();
        }

        // ------------------------------------------------------------------ projectiles

        public void HostSpawnProjectile(Vector3 pos, Vector3 vel, float dmg)
        {
            ushort id = nextProjectile++;
            if (nextProjectile == 0) nextProjectile = 1;
            NetWriter ev = NetManager.I.BeginEvent(NetEvent.ProjectileSpawn);
            ev.WriteUShort(id);
            ev.WriteVector3(pos);
            ev.WriteVector3(vel);
            ev.WriteUShort((ushort)Mathf.Clamp(Mathf.RoundToInt(dmg), 0, 65535));
            NetManager.I.SendEvent();
        }

        public void HostEndProjectile(EnemyProjectile p, Vector3 pos)
        {
            if (p == null || p.Ended) return;
            p.Ended = true;
            NetWriter ev = NetManager.I.BeginEvent(NetEvent.ProjectileEnd);
            ev.WriteUShort(p.Id);
            ev.WriteVector3(pos);
            NetManager.I.SendEvent();
        }

        public void OnEvent(NetEvent e, NetReader r)
        {
            if (e == NetEvent.ProjectileSpawn)
            {
                ushort id = r.ReadUShort();
                Vector3 pos = r.ReadVector3();
                Vector3 vel = r.ReadVector3();
                int dmg = r.ReadUShort();
                if (!r.Ok || projectiles.ContainsKey(id)) return;
                bool host = NetManager.I != null && NetManager.I.IsHost;
                EnemyProjectile p = EnemyProjectile.Create(id, pos, vel, dmg, host);
                projectiles[id] = p;
                AudioManager au = AudioManager.I;
                if (au != null) au.PlayAt(au.EnemyShoot, pos, 0.6f, Random.Range(0.9f, 1.1f));
            }
            else if (e == NetEvent.ProjectileEnd)
            {
                ushort id = r.ReadUShort();
                Vector3 pos = r.ReadVector3();
                if (!r.Ok) return;
                EnemyProjectile p = null;
                if (projectiles.TryGetValue(id, out p))
                {
                    projectiles.Remove(id);
                    if (p != null) Destroy(p.gameObject);
                }
                if (Fx.I != null) Fx.I.Sparkle(pos, new Color(1f, 0.4f, 0.9f, 1f), 10);
            }
        }

        public void ForgetProjectile(ushort id) { projectiles.Remove(id); }

        public void ClearProjectiles()
        {
            foreach (EnemyProjectile p in projectiles.Values) if (p != null) Destroy(p.gameObject);
            projectiles.Clear();
        }
    }
}
