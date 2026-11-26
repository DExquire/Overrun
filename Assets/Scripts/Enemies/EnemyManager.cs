using System.Collections.Generic;
using UnityEngine;
using Overrun.Core;
using Overrun.Net;
using Overrun.World;
using Overrun.UI;
using Overrun.Rendering;
using Overrun.Audio;

namespace Overrun.Enemies
{
    /// <summary>Owns all enemies: host spawning/damage/death, snapshot replication, client ghosts.</summary>
    public class EnemyManager : MonoBehaviour
    {
        public static EnemyManager I { get; private set; }

        const int ChunkSize = 100;
        const float ClientTimeout = 1.5f;

        public readonly List<Enemy> List = new List<Enemy>();
        readonly Dictionary<ushort, Enemy> map = new Dictionary<ushort, Enemy>();
        readonly HashSet<ushort> deadIds = new HashSet<ushort>();
        readonly List<Enemy> scratch = new List<Enemy>();
        ushort nextId = 1;
        Transform root;

        public int Count => List.Count;

        void Awake()
        {
            I = this;
            root = new GameObject("Enemies").transform;
        }

        public Enemy Get(ushort id)
        {
            Enemy e = null;
            map.TryGetValue(id, out e);
            return e;
        }

        Enemy Create(ushort id, EnemyType t, bool host, float hpMul, Vector3 pos, float yaw)
        {
            GameObject g = new GameObject("Enemy_" + t + "_" + id);
            g.transform.SetParent(root, false);
            Enemy e = g.AddComponent<Enemy>();
            e.Init(id, t, host, hpMul, pos, yaw);
            map[id] = e;
            List.Add(e);
            if (Fx.I != null) Fx.I.Puff(pos + Vector3.up * 0.8f, new Color(0.55f, 0.25f, 0.75f, 0.7f), 10);
            return e;
        }

        void Remove(Enemy e)
        {
            if (e == null) return;
            map.Remove(e.Id);
            List.Remove(e);
            Destroy(e.gameObject);
        }

        public void ClearAll()
        {
            for (int i = 0; i < List.Count; i++) if (List[i] != null) Destroy(List[i].gameObject);
            List.Clear();
            map.Clear();
            deadIds.Clear();
            RagdollLite.ClearAll();
        }

        // ------------------------------------------------------------------ host

        public Enemy HostSpawn(EnemyType t, Vector3 pos, float hpMul)
        {
            ushort id = nextId++;
            if (nextId == 0) nextId = 1;
            pos.y = 0f;
            float yaw = Util.DirYaw(-Util.Flat(pos));
            return Create(id, t, true, hpMul, pos, yaw);
        }

        /// <param name="knockVel">Velocity change applied to the enemy (and used as ragdoll fling on death).</param>
        public void HostDamage(Enemy e, float dmg, Vector3 knockVel, byte attacker, Vector3 point)
        {
            if (e == null || e.Dead || dmg <= 0f) return;
            e.Hp -= dmg;
            e.HpFrac = Mathf.Clamp01(e.Hp / Mathf.Max(1f, e.MaxHp));
            e.HostKnock(knockVel);

            NetWriter ev = NetManager.I.BeginEvent(NetEvent.EnemyDamaged);
            ev.WriteUShort(e.Id);
            ev.WriteUShort((ushort)Mathf.Clamp(Mathf.RoundToInt(dmg), 1, 65535));
            ev.WriteVector3(point);
            ev.WriteByte(attacker);
            NetManager.I.SendEvent();

            if (e.Hp <= 0f) HostKill(e, knockVel, attacker);
        }

        void HostKill(Enemy e, Vector3 knockVel, byte attacker)
        {
            e.Dead = true;
            PlayerInfo pi = NetManager.I.InfoOf(attacker);
            if (pi != null) pi.Kills++;
            Vector3 pos = e.transform.position;
            Vector3 dir = Util.Flat(knockVel);
            float mag = Mathf.Clamp(dir.magnitude * 3f, 4f, 22f);
            Vector3 fling = (dir.sqrMagnitude > 1e-4f ? dir.normalized : Random.onUnitSphere) * mag + Vector3.up * (3f + Mathf.Max(0f, knockVel.y));
            fling.y = Mathf.Max(fling.y, 2f);

            if (PickupManager.I != null) PickupManager.I.HostRollDrops(e.Type, pos);

            NetWriter ev = NetManager.I.BeginEvent(NetEvent.EnemyDied);
            ev.WriteUShort(e.Id);
            ev.WriteByte((byte)e.Type);
            ev.WriteVector3(pos);
            ev.WriteVector3(fling);
            ev.WriteByte(attacker);
            NetManager.I.SendEvent();
        }

        public void HostBroadcastSnapshots(NetManager nm)
        {
            scratch.Clear();
            for (int i = 0; i < List.Count; i++) if (List[i] != null && !List[i].Dead) scratch.Add(List[i]);
            if (scratch.Count == 0) return;
            float t = nm.ServerTime;
            int idx = 0;
            while (idx < scratch.Count)
            {
                int n = Mathf.Min(ChunkSize, scratch.Count - idx);
                NetWriter w = nm.Begin(MsgType.EnemySnapshot);
                w.WriteFloat(t);
                w.WriteByte((byte)n);
                for (int k = 0; k < n; k++)
                {
                    Enemy e = scratch[idx + k];
                    Vector3 p = e.transform.position;
                    w.WriteUShort(e.Id);
                    w.WriteByte((byte)e.Type);
                    w.WriteCm(p.x);
                    w.WriteCm(p.z);
                    w.WriteAngle(e.Yaw);
                    w.WriteUnit(e.HpFrac);
                    w.WriteByte((byte)e.State);
                }
                nm.Broadcast();
                idx += n;
            }
        }

        // ------------------------------------------------------------------ client

        public void ReadSnapshot(NetReader r)
        {
            float t = r.ReadFloat();
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                ushort id = r.ReadUShort();
                byte type = r.ReadByte();
                float x = r.ReadCm();
                float z = r.ReadCm();
                float yaw = r.ReadAngle();
                float hp = r.ReadUnit();
                byte st = r.ReadByte();
                if (!r.Ok) break;
                if (deadIds.Contains(id) || type >= EnemyDef.Count) continue;
                Vector3 pos = new Vector3(x, 0f, z);
                Enemy e = Get(id);
                if (e == null) e = Create(id, (EnemyType)type, false, 1f, pos, yaw);
                e.ClientPush(t, pos, yaw, hp, (EnemyState)Mathf.Min(st, (byte)5));
            }
        }

        void Update()
        {
            NetManager nm = NetManager.I;
            if (nm == null || !nm.IsClient) return;
            float now = nm.Now;
            for (int i = List.Count - 1; i >= 0; i--)
            {
                Enemy e = List[i];
                if (e == null) { List.RemoveAt(i); continue; }
                if (now - e.LastSeen > ClientTimeout) Remove(e);
            }
        }

        // ------------------------------------------------------------------ events (both sides)

        public void OnDamaged(NetReader r)
        {
            ushort id = r.ReadUShort();
            int amount = r.ReadUShort();
            Vector3 point = r.ReadVector3();
            byte attacker = r.ReadByte();
            if (!r.Ok) return;
            Enemy e = Get(id);
            if (e != null) e.Flash();
            bool mine = NetManager.I != null && attacker == NetManager.I.LocalId;
            if (UIManager.I != null)
                UIManager.I.DamageNumber(point + Vector3.up * 0.4f, amount, mine ? UIFactory.Gold : new Color(1f, 1f, 1f, 0.75f), mine ? 1f : 0.7f);
            if (Fx.I != null) Fx.I.Splat(point, Vector3.up, 3);
            AudioManager au = AudioManager.I;
            if (au != null && mine) au.Play2D(au.Hit, 0.35f, Random.Range(0.9f, 1.15f));
        }

        public void OnDied(NetReader r)
        {
            ushort id = r.ReadUShort();
            byte type = r.ReadByte();
            Vector3 pos = r.ReadVector3();
            Vector3 fling = r.ReadVector3();
            byte killer = r.ReadByte();
            if (!r.Ok) return;
            deadIds.Add(id);
            Enemy e = Get(id);
            if (e != null)
            {
                RagdollLite.Spawn(e, fling);
                Remove(e);
            }
            if (Fx.I != null) Fx.I.Splat(pos + Vector3.up * 1f, Util.Flat(fling).normalized, type == (byte)EnemyType.Brute ? 30 : 16);
            AudioManager au = AudioManager.I;
            if (au != null) au.PlayAt(au.EnemyDie, pos, 0.8f, type == (byte)EnemyType.Brute ? 0.6f : Random.Range(0.9f, 1.2f));
            if (NetManager.I != null && killer == NetManager.I.LocalId)
            {
                // Hit-stop scales Time on this peer; on a host with peers that would stall everyone's authoritative sim.
                if (!NetManager.I.IsHost || NetManager.I.PeerCount == 0)
                    CameraRig.HitStop(type == (byte)EnemyType.Brute ? 0.09f : 0.045f);
                if (CameraRig.I != null) CameraRig.I.Shake(type == (byte)EnemyType.Brute ? 0.35f : 0.12f);
            }
        }
    }
}
