using System.Collections.Generic;
using UnityEngine;
using Overrun.Core;
using Overrun.Net;
using Overrun.Player;
using Overrun.Enemies;
using Overrun.Weapons;
using Overrun.UI;
using Overrun.Rendering;
using Overrun.Audio;

namespace Overrun.World
{
    /// <summary>Coins, health packs, ammo crates and weapon drops. Host spawns and decides who collects.</summary>
    public class PickupManager : MonoBehaviour
    {
        public static PickupManager I { get; private set; }

        public const float HealAmount = 35f;
        const int WorldChunk = 100;

        readonly Dictionary<ushort, Pickup> map = new Dictionary<ushort, Pickup>();
        readonly List<Pickup> list = new List<Pickup>();
        readonly HashSet<ushort> goneIds = new HashSet<ushort>(); // taken/expired: a late duplicate spawn must not resurrect it
        ushort nextId = 1;
        Transform root;

        void Awake()
        {
            I = this;
            root = new GameObject("Pickups").transform;
        }

        public void ClearAll()
        {
            for (int i = 0; i < list.Count; i++) if (list[i] != null) Destroy(list[i].gameObject);
            list.Clear();
            map.Clear();
            goneIds.Clear();
        }

        public int Count => list.Count;

        // ------------------------------------------------------------------ host

        public void HostSpawn(PickupType t, byte sub, int value, Vector3 pos)
        {
            NetManager nm = NetManager.I;
            if (nm == null || !nm.IsHost) return;
            ushort id = nextId++;
            if (nextId == 0) nextId = 1;
            pos = ArenaBuilder.Clamp(pos);
            pos.y = 0f;
            WriteSpawn(nm, id, t, sub, value, pos);
        }

        void WriteSpawn(NetManager nm, ushort id, PickupType t, byte sub, int value, Vector3 pos)
        {
            NetWriter ev = nm.BeginEvent(NetEvent.PickupSpawn);
            ev.WriteUShort(id);
            ev.WriteByte((byte)t);
            ev.WriteByte(sub);
            ev.WriteUShort((ushort)Mathf.Clamp(value, 0, 65535));
            ev.WriteCm(pos.x);
            ev.WriteCm(pos.z);
            nm.SendEvent();
        }

        /// <summary>
        /// Join-time world state for one peer: [count] { id, type, sub, value, x, z, age (0.1 s) } starting at
        /// <paramref name="start"/>, 12 bytes each. Returns the next start index.
        /// </summary>
        public int HostWriteWorld(NetWriter w, int start)
        {
            int end = Mathf.Min(list.Count, start + WorldChunk);
            int at = w.Length;
            w.WriteByte(0);
            int written = 0;
            for (int i = start; i < end; i++)
            {
                Pickup p = list[i];
                if (p == null) continue;
                Vector3 pos = p.transform.position;
                w.WriteUShort(p.Id);
                w.WriteByte((byte)p.Type);
                w.WriteByte(p.Sub);
                w.WriteUShort((ushort)Mathf.Clamp(p.Value, 0, 65535));
                w.WriteCm(pos.x);
                w.WriteCm(pos.z);
                w.WriteUShort((ushort)Mathf.Clamp(Mathf.RoundToInt((Time.time - p.SpawnTime) * 10f), 0, 65535));
                written++;
            }
            w.Buffer[at] = (byte)written;
            return end > start ? end : list.Count;
        }

        public void ReadWorld(NetReader r)
        {
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                ushort id = r.ReadUShort();
                byte t = r.ReadByte();
                byte sub = r.ReadByte();
                int value = r.ReadUShort();
                float x = r.ReadCm();
                float z = r.ReadCm();
                float age = r.ReadUShort() / 10f;
                if (!r.Ok) break;
                Create(id, t, sub, value, x, z, age);
            }
        }

        Pickup Create(ushort id, byte t, byte sub, int value, float x, float z, float age)
        {
            if (map.ContainsKey(id) || goneIds.Contains(id) || t > 3) return null;
            GameObject g = new GameObject("Pickup_" + (PickupType)t);
            g.transform.SetParent(root, false);
            g.transform.position = new Vector3(x, 0f, z);
            Pickup p = g.AddComponent<Pickup>();
            p.Id = id;
            p.Type = (PickupType)t;
            p.Sub = (byte)Mathf.Min(sub, WeaponDef.Count - 1);
            p.Value = value;
            p.SpawnTime = Time.time - age;
            p.Build();
            map[id] = p;
            list.Add(p);
            return p;
        }

        public void HostRollDrops(EnemyType t, Vector3 pos)
        {
            EnemyDef d = EnemyDef.Get(t);
            if (Random.value < (t == EnemyType.Brute ? 1f : 0.6f))
                HostSpawn(PickupType.Coin, 0, d.Coins, pos + Jitter(0.6f));
            float r = Random.value;
            if (t == EnemyType.Brute && Random.value < 0.55f) HostSpawn(PickupType.Weapon, RandomWeapon(), 0, pos + Jitter(1f));
            else if (r < 0.06f) HostSpawn(PickupType.Health, 0, 0, pos + Jitter(0.8f));
            else if (r < 0.15f) HostSpawn(PickupType.Ammo, 0, 0, pos + Jitter(0.8f));
            else if (r < 0.175f) HostSpawn(PickupType.Weapon, RandomWeapon(), 0, pos + Jitter(0.8f));
        }

        public void HostBreakDrops()
        {
            HostSpawn(PickupType.Ammo, 0, 0, new Vector3(Random.Range(-7f, 7f), 0f, Random.Range(-7f, 7f)));
            HostSpawn(PickupType.Health, 0, 0, new Vector3(Random.Range(-7f, 7f), 0f, Random.Range(-7f, 7f)));
            if (GameSession.I != null && GameSession.I.Wave % 2 == 0)
                HostSpawn(PickupType.Weapon, RandomWeapon(), 0, new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f)));
        }

        static byte RandomWeapon()
        {
            int k = Random.Range(0, 3);
            WeaponType w = k == 0 ? WeaponType.Shotgun : (k == 1 ? WeaponType.Smg : WeaponType.Rifle);
            return (byte)w;
        }

        static Vector3 Jitter(float r)
        {
            Vector2 c = Random.insideUnitCircle * r;
            return new Vector3(c.x, 0f, c.y);
        }

        void Update()
        {
            NetManager nm = NetManager.I;
            if (nm == null || list.Count == 0) return;
            if (!nm.IsHost)
            {
                // Client safety net: if every copy of a PickupTaken event was lost, don't keep the ghost forever.
                for (int i = list.Count - 1; i >= 0; i--)
                {
                    Pickup g = list[i];
                    if (g == null) { list.RemoveAt(i); continue; }
                    if (Time.time - g.SpawnTime > g.Lifetime + 4f)
                    {
                        goneIds.Add(g.Id);
                        map.Remove(g.Id);
                        list.RemoveAt(i);
                        Destroy(g.gameObject);
                    }
                }
                return;
            }
            PlayerManager pm = PlayerManager.I;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                Pickup p = list[i];
                if (p == null) { list.RemoveAt(i); continue; }
                if (Time.time - p.SpawnTime > p.Lifetime)
                {
                    SendTaken(nm, p, 255);
                    continue;
                }
                if (pm == null) continue;
                Vector3 pp = p.transform.position;
                for (int k = 0; k < pm.List.Count; k++)
                {
                    PlayerAvatar av = pm.List[k];
                    if (av == null || !av.Alive) continue;
                    if (Util.Flat(av.transform.position - pp).sqrMagnitude > p.Radius * p.Radius) continue;
                    if (p.Type == PickupType.Health && av.Hp >= av.MaxHp - 0.5f) continue;
                    if (p.Type == PickupType.Coin)
                    {
                        PlayerInfo pi = nm.InfoOf(av.Id);
                        if (pi != null) pi.Coins += p.Value;
                    }
                    else if (p.Type == PickupType.Health) av.Hp = Mathf.Min(av.MaxHp, av.Hp + HealAmount);
                    SendTaken(nm, p, av.Id);
                    break;
                }
            }
        }

        void SendTaken(NetManager nm, Pickup p, byte pid)
        {
            NetWriter ev = nm.BeginEvent(NetEvent.PickupTaken);
            ev.WriteUShort(p.Id);
            ev.WriteByte(pid);
            nm.SendEvent();
        }

        // ------------------------------------------------------------------ events (both sides)

        public void OnEvent(NetEvent e, NetReader r)
        {
            if (e == NetEvent.PickupSpawn)
            {
                ushort id = r.ReadUShort();
                byte t = r.ReadByte();
                byte sub = r.ReadByte();
                int value = r.ReadUShort();
                float x = r.ReadCm();
                float z = r.ReadCm();
                if (!r.Ok) return;
                Pickup p = Create(id, t, sub, value, x, z, 0f);
                if (p != null && Fx.I != null) Fx.I.Sparkle(p.transform.position + Vector3.up * 0.5f, new Color(1f, 0.9f, 0.6f, 1f), 5);
                return;
            }

            ushort pidk = r.ReadUShort();
            byte pid = r.ReadByte();
            if (!r.Ok) return;
            goneIds.Add(pidk);
            Pickup pk = null;
            if (!map.TryGetValue(pidk, out pk) || pk == null) { map.Remove(pidk); return; }
            map.Remove(pidk);
            list.Remove(pk);
            Vector3 pos = pk.transform.position + Vector3.up * 0.6f;
            PickupType type = pk.Type;
            byte sub2 = pk.Sub;
            int val = pk.Value;
            Destroy(pk.gameObject);
            if (pid == 255) return;

            Fx fx = Fx.I;
            AudioManager au = AudioManager.I;
            UIManager ui = UIManager.I;
            bool local = NetManager.I != null && pid == NetManager.I.LocalId;
            PlayerAvatar av = PlayerManager.I != null ? PlayerManager.I.Get(pid) : null;
            switch (type)
            {
                case PickupType.Coin:
                    if (fx != null) fx.Sparkle(pos, new Color(1f, 0.85f, 0.3f, 1f), 12);
                    if (local && au != null) au.Play2D(au.Coin, 0.6f, Random.Range(0.95f, 1.1f));
                    if (local && ui != null) ui.DamageNumber(pos, val, UIFactory.Gold, 0.8f, "+", " c");
                    break;
                case PickupType.Health:
                    if (fx != null) fx.Sparkle(pos, new Color(0.4f, 1f, 0.5f, 1f), 18);
                    if (local && au != null) au.Play2D(au.Heal, 0.7f, 1f);
                    if (local && ui != null) ui.Notify("+" + Mathf.RoundToInt(HealAmount) + " HP", new Color(0.5f, 1f, 0.6f));
                    break;
                case PickupType.Ammo:
                    if (av != null && av.Mode != AvatarMode.Remote) av.RefillAmmo();
                    if (fx != null) fx.Sparkle(pos, new Color(1f, 0.9f, 0.4f, 1f), 12);
                    if (local && au != null) au.Play2D(au.Pickup, 0.7f, 1f);
                    if (local && ui != null) ui.Notify("Ammo refilled", new Color(1f, 0.9f, 0.5f));
                    break;
                case PickupType.Weapon:
                    if (av != null && av.Mode != AvatarMode.Remote) av.GiveWeapon((WeaponType)sub2);
                    if (fx != null) fx.Sparkle(pos, WeaponDef.Get((WeaponType)sub2).TracerColor, 16);
                    if (local && au != null) au.Play2D(au.Pickup, 0.8f, 0.8f);
                    if (local && ui != null) ui.Notify("Picked up " + WeaponDef.Get((WeaponType)sub2).Name, WeaponDef.Get((WeaponType)sub2).TracerColor);
                    break;
            }
        }
    }
}
