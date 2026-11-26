using System.Collections.Generic;
using UnityEngine;
using Overrun.Core;
using Overrun.Net;
using Overrun.World;
using Overrun.UI;
using Overrun.Rendering;
using Overrun.Audio;

namespace Overrun.Player
{
    /// <summary>
    /// Owns all avatars (local, bots, remotes), their replication, and the host-side
    /// damage / downed / bleed-out / revive / game-over rules.
    /// </summary>
    public class PlayerManager : MonoBehaviour
    {
        public static PlayerManager I { get; private set; }

        public static readonly Color[] Palette =
        {
            new Color(0.95f, 0.45f, 0.32f), new Color(0.32f, 0.7f, 0.95f), new Color(0.55f, 0.85f, 0.35f),
            new Color(0.98f, 0.8f, 0.3f), new Color(0.72f, 0.5f, 0.95f), new Color(0.95f, 0.55f, 0.75f)
        };
        static readonly string[] BotNames = { "Bolt", "Pip", "Moss" };

        public readonly Dictionary<byte, PlayerAvatar> Avatars = new Dictionary<byte, PlayerAvatar>();
        public readonly List<PlayerAvatar> List = new List<PlayerAvatar>();
        public PlayerAvatar Local { get; private set; }

        readonly List<byte> scratch = new List<byte>();
        Transform root;

        void Awake()
        {
            I = this;
            root = new GameObject("Players").transform;
        }

        public PlayerAvatar Get(byte id)
        {
            PlayerAvatar a = null;
            Avatars.TryGetValue(id, out a);
            return a;
        }

        PlayerAvatar Create(byte id, AvatarMode mode, string name, Color color, Vector3 pos)
        {
            GameObject g = new GameObject("Player_" + id + "_" + name);
            g.transform.SetParent(root, false);
            PlayerAvatar a = g.AddComponent<PlayerAvatar>();
            a.Init(id, mode, name, color, pos);
            Avatars[id] = a;
            List.Add(a);
            return a;
        }

        public void SpawnLocal()
        {
            NetManager nm = NetManager.I;
            byte id = nm.LocalId;
            PlayerInfo pi = nm.InfoOf(id);
            string name = pi != null ? pi.Name : "Player";
            Color col = pi != null ? pi.Color : Color.white;
            Local = Create(id, AvatarMode.Local, name, col, ArenaBuilder.I.PlayerSpawn(id));
            if (CameraRig.I != null)
            {
                CameraRig.I.Target = Local.transform;
                CameraRig.I.Snap();
            }
        }

        public void HostSpawnBots(int n)
        {
            NetManager nm = NetManager.I;
            Color localCol = Local != null ? Local.Color : Color.white;
            int ci = 0;
            for (int i = 0; i < n && i < BotNames.Length; i++)
            {
                byte id = (byte)(200 + i);
                Color c = Palette[ci % Palette.Length];
                while (ColorClose(c, localCol) && ci < 20) { ci++; c = Palette[ci % Palette.Length]; }
                ci++;
                string name = BotNames[i] + " (bot)";
                nm.Players[id] = new PlayerInfo { Id = id, Name = name, Color = c, IsBot = true };
                Create(id, AvatarMode.Bot, name, c, ArenaBuilder.I.PlayerSpawn(i + 1));
            }
        }

        static bool ColorClose(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.1f;
        }

        /// <summary>Creates Remote avatars for listed players we don't have yet, removes ones that left.</summary>
        public void SyncRemotes()
        {
            NetManager nm = NetManager.I;
            if (nm == null) return;
            foreach (PlayerInfo pi in nm.Players.Values)
            {
                if (pi.Id == nm.LocalId || Avatars.ContainsKey(pi.Id)) continue;
                Create(pi.Id, AvatarMode.Remote, pi.Name, pi.Color, ArenaBuilder.I.PlayerSpawn(pi.Id));
            }
            scratch.Clear();
            foreach (byte id in Avatars.Keys) if (id != nm.LocalId && !nm.Players.ContainsKey(id)) scratch.Add(id);
            for (int i = 0; i < scratch.Count; i++) RemovePlayer(scratch[i]);
        }

        public void RemovePlayer(byte id)
        {
            PlayerAvatar a = Get(id);
            if (a == null || a == Local) return;
            Avatars.Remove(id);
            List.Remove(a);
            Destroy(a.gameObject);
        }

        public void Clear()
        {
            for (int i = 0; i < List.Count; i++) if (List[i] != null) Destroy(List[i].gameObject);
            List.Clear();
            Avatars.Clear();
            Local = null;
        }

        public PlayerAvatar NearestStanding(Vector3 pos, float maxDist)
        {
            PlayerAvatar best = null;
            float bd = maxDist * maxDist;
            for (int i = 0; i < List.Count; i++)
            {
                PlayerAvatar a = List[i];
                if (a == null || !a.Alive) continue;
                float d = Util.Flat(a.transform.position - pos).sqrMagnitude;
                if (d < bd) { bd = d; best = a; }
            }
            return best;
        }

        bool AnyStanding()
        {
            for (int i = 0; i < List.Count; i++) if (List[i] != null && List[i].Alive) return true;
            return false;
        }

        bool AnyDowned()
        {
            for (int i = 0; i < List.Count; i++) if (List[i] != null && List[i].Downed && !List[i].Dead) return true;
            return false;
        }

        // ------------------------------------------------------------------ replication

        public void SendLocalState()
        {
            PlayerAvatar a = Local;
            NetManager nm = NetManager.I;
            if (a == null || nm == null) return;
            NetWriter w = nm.Begin(MsgType.PlayerInput);
            Vector3 p = a.transform.position;
            w.WriteCm(p.x);
            w.WriteCm(p.z);
            w.WriteAngle(a.Yaw);
            byte f = 0;
            if (a.Dodging) f |= PlayerAvatar.FDodging;
            if (a.InteractHeld) f |= PlayerAvatar.FInteract;
            w.WriteByte(f);
            w.WriteByte((byte)a.CurrentWeapon);
            w.WriteByte(a.TeleportCounter);
            nm.SendToHost();
        }

        public void HostReceiveInput(byte pid, NetReader r)
        {
            float x = r.ReadCm();
            float z = r.ReadCm();
            float yaw = r.ReadAngle();
            byte flags = r.ReadByte();
            byte weapon = r.ReadByte();
            byte tp = r.ReadByte();
            if (!r.Ok) return;
            PlayerAvatar a = Get(pid);
            if (a == null || a.Mode != AvatarMode.Remote) return;
            a.Dodging = (flags & PlayerAvatar.FDodging) != 0;
            a.InteractHeld = (flags & PlayerAvatar.FInteract) != 0;
            a.RemoteWeapon = (Overrun.Weapons.WeaponType)Mathf.Min(weapon, Overrun.Weapons.WeaponDef.Count - 1);
            if (tp != a.TeleportCounter) return; // client hasn't applied our teleport yet
            if (float.IsNaN(x) || float.IsNaN(z)) return;
            Vector3 pos = ArenaBuilder.Clamp(new Vector3(x, 0f, z)); // sanity clamp (client-authoritative movement)
            a.PushRemoteSample(NetManager.I.ServerTime, pos, yaw);
        }

        public void HostWriteStates(NetWriter w, float t)
        {
            w.WriteFloat(t);
            w.WriteByte((byte)List.Count);
            for (int i = 0; i < List.Count; i++) List[i].WriteState(w);
        }

        public void ClientReceiveStates(NetReader r)
        {
            float t = r.ReadFloat();
            int n = r.ReadByte();
            for (int i = 0; i < n; i++)
            {
                byte id = r.ReadByte();
                byte flags = r.ReadByte();
                float x = r.ReadCm();
                float z = r.ReadCm();
                float yaw = r.ReadAngle();
                float hp = r.ReadUShort();
                float maxHp = r.ReadUShort();
                float bleed = r.ReadUnit();
                float revive = r.ReadUnit();
                byte weapon = r.ReadByte();
                byte tp = r.ReadByte();
                if (!r.Ok) break;
                PlayerAvatar a = Get(id);
                if (a == null) continue;
                a.ApplyHostState(t, flags, new Vector3(x, 0f, z), yaw, hp, maxHp, bleed, revive, weapon, tp);
            }
        }

        // ------------------------------------------------------------------ upgrades

        public void LocalPickUpgrade(UpgradeType u)
        {
            if (Local == null || NetManager.I == null) return;
            Local.Stats.Apply(u);
            Local.DodgeCharges = Mathf.Min(Local.DodgeMax, Local.DodgeCharges + 1f);
            NetWriter w = NetManager.I.BeginReliable(MsgType.UpgradePick);
            w.WriteByte((byte)u);
            NetManager.I.SendToHost(true);
            if (UIManager.I != null) UIManager.I.Notify("Upgrade: " + PlayerStats.Title(u), PlayerStats.ColorOf(u));
            AudioManager au = AudioManager.I;
            if (au != null) au.Play2D(au.Revive, 0.8f, 1.4f);
            if (Fx.I != null) Fx.I.Sparkle(Local.transform.position + Vector3.up, PlayerStats.ColorOf(u), 24);
        }

        public void HostApplyUpgrade(byte pid, UpgradeType u)
        {
            PlayerAvatar a = Get(pid);
            if (a == null) return;
            if (a.Mode != AvatarMode.Local) a.Stats.Apply(u);
            float newMax = PlayerAvatar.BaseHp + a.Stats.MaxHpBonus;
            if (newMax > a.MaxHp)
            {
                if (a.Alive) a.Hp += newMax - a.MaxHp;
                a.MaxHp = newMax;
            }
        }

        public void HostBotsPickUpgrades()
        {
            for (int i = 0; i < List.Count; i++)
            {
                PlayerAvatar a = List[i];
                if (a != null && a.Mode == AvatarMode.Bot)
                    HostApplyUpgrade(a.Id, (UpgradeType)Random.Range(0, PlayerStats.UpgradeCount));
            }
        }

        // ------------------------------------------------------------------ host rules

        public void HostDamagePlayer(PlayerAvatar a, float dmg, Vector3 knock)
        {
            if (a == null || !a.Alive || a.Dodging || dmg <= 0f) return;
            GameSession gs = GameSession.I;
            if (gs != null && !gs.Fighting) return;
            a.Hp -= dmg;
            if (a.Mode == AvatarMode.Bot) a.ApplyKnock(knock);

            NetWriter ev = NetManager.I.BeginEvent(NetEvent.PlayerHurt);
            ev.WriteByte(a.Id);
            ev.WriteUShort((ushort)Mathf.Clamp(Mathf.RoundToInt(dmg), 1, 65535));
            ev.WriteVector3(knock);
            NetManager.I.SendEvent();

            if (a.Hp <= 0f)
            {
                a.Hp = 0f;
                a.Downed = true;
                a.BleedOut = PlayerAvatar.BleedTime;
                a.ReviveProgress = 0f;
                NetWriter e2 = NetManager.I.BeginEvent(NetEvent.PlayerDowned);
                e2.WriteByte(a.Id);
                NetManager.I.SendEvent();
            }
        }

        void Update()
        {
            if (Local != null && CameraRig.I != null)
            {
                Transform want = Local.transform;
                if (Local.Dead)
                {
                    for (int i = 0; i < List.Count; i++)
                        if (List[i] != null && List[i] != Local && List[i].Alive) { want = List[i].transform; break; }
                }
                if (CameraRig.I.Target != want) CameraRig.I.Target = want;
            }

            NetManager nm = NetManager.I;
            GameSession gs = GameSession.I;
            if (nm != null && nm.IsHost && gs != null && gs.Fighting) HostUpdate(Time.deltaTime);
        }

        void HostUpdate(float dt)
        {
            GameSession gs = GameSession.I;
            bool allDown = !AnyStanding();
            for (int i = 0; i < List.Count; i++)
            {
                PlayerAvatar a = List[i];
                if (a == null || !a.Downed || a.Dead) continue;
                a.BleedOut -= dt;

                PlayerAvatar reviver = null;
                for (int k = 0; k < List.Count; k++)
                {
                    PlayerAvatar o = List[k];
                    if (o == null || o == a || !o.Alive || !o.InteractHeld) continue;
                    if (Util.Flat(o.transform.position - a.transform.position).magnitude <= PlayerAvatar.ReviveRange) { reviver = o; break; }
                }
                bool self = reviver == null && allDown && a.InteractHeld && gs.SelfReviveTokens > 0;
                if (reviver != null || self) a.ReviveProgress += dt / PlayerAvatar.ReviveTime;
                else a.ReviveProgress = Mathf.Max(0f, a.ReviveProgress - dt * 1.5f);

                if (a.ReviveProgress >= 1f)
                {
                    if (self) gs.SelfReviveTokens--;
                    a.Downed = false;
                    a.ReviveProgress = 0f;
                    a.Hp = Mathf.Max(1f, a.MaxHp * 0.35f);
                    NetWriter ev = NetManager.I.BeginEvent(NetEvent.PlayerRevived);
                    ev.WriteByte(a.Id);
                    ev.WriteByte(reviver != null ? reviver.Id : a.Id);
                    NetManager.I.SendEvent();
                    allDown = false;
                }
                else if (a.BleedOut <= 0f)
                {
                    a.Dead = true;
                    a.Downed = false;
                    a.BleedOut = 0f;
                    a.ReviveProgress = 0f;
                    NetWriter ev = NetManager.I.BeginEvent(NetEvent.PlayerDied);
                    ev.WriteByte(a.Id);
                    NetManager.I.SendEvent();
                }
            }

            if (List.Count > 0 && !AnyStanding())
            {
                bool canSelfRevive = gs.SelfReviveTokens > 0 && AnyDowned();
                if (!canSelfRevive) gs.HostGameOver();
            }
        }

        public void HostRespawnDead()
        {
            for (int i = 0; i < List.Count; i++)
            {
                PlayerAvatar a = List[i];
                if (a == null || !a.Dead) continue;
                a.Dead = false;
                a.Downed = false;
                a.Hp = a.MaxHp * 0.5f;
                PlayerAvatar anchor = NearestStanding(Vector3.zero, 999f);
                Vector3 p = anchor != null ? anchor.transform.position + new Vector3(1.2f, 0f, 0f) : ArenaBuilder.I.PlayerSpawn(a.Id);
                a.HostTeleport(ArenaBuilder.Clamp(p));
                NetWriter ev = NetManager.I.BeginEvent(NetEvent.PlayerRespawned);
                ev.WriteByte(a.Id);
                NetManager.I.SendEvent();
            }
        }

        /// <summary>Restart: everyone (all peers) drops upgrades and loadouts they simulate.</summary>
        public void OnRestartLocal()
        {
            for (int i = 0; i < List.Count; i++)
            {
                PlayerAvatar a = List[i];
                if (a == null) continue;
                a.Stats.Reset();
                if (a.Mode != AvatarMode.Remote) a.ResetLoadout();
            }
        }

        public void HostResetAll()
        {
            for (int i = 0; i < List.Count; i++)
            {
                PlayerAvatar a = List[i];
                if (a == null) continue;
                a.MaxHp = PlayerAvatar.BaseHp;
                a.Hp = a.MaxHp;
                a.Downed = false;
                a.Dead = false;
                a.BleedOut = 0f;
                a.ReviveProgress = 0f;
                a.HostTeleport(ArenaBuilder.I.PlayerSpawn(i));
            }
        }

        // ------------------------------------------------------------------ events (both sides)

        public void OnEvent(NetEvent e, NetReader r)
        {
            NetManager nm = NetManager.I;
            UIManager ui = UIManager.I;
            AudioManager au = AudioManager.I;
            byte local = nm != null ? nm.LocalId : (byte)0;
            switch (e)
            {
                case NetEvent.PlayerHurt:
                {
                    byte id = r.ReadByte();
                    int dmg = r.ReadUShort();
                    Vector3 knock = r.ReadVector3();
                    if (!r.Ok) return;
                    PlayerAvatar a = Get(id);
                    if (a == null) return;
                    if (a.Mode == AvatarMode.Local) a.ApplyKnock(knock);
                    if (a.Rig != null) a.Rig.Flash();
                    if (ui != null) ui.DamageNumber(a.transform.position + Vector3.up * 2.1f, dmg, new Color(1f, 0.3f, 0.3f), 0.8f, "-", "");
                    if (id == local)
                    {
                        if (ui != null) ui.HurtFlash(Mathf.Clamp01(dmg / 25f));
                        if (CameraRig.I != null) CameraRig.I.Shake(Mathf.Clamp(dmg / 40f, 0.15f, 0.6f));
                        if (au != null) au.Play2D(au.Hurt, 0.8f, Random.Range(0.9f, 1.1f));
                    }
                    break;
                }
                case NetEvent.PlayerDowned:
                {
                    byte id = r.ReadByte();
                    if (!r.Ok) return;
                    PlayerAvatar a = Get(id);
                    if (a != null && !nm.IsHost) a.Downed = true;
                    if (ui != null)
                    {
                        if (id == local) ui.Announce("YOU'RE DOWN!", "Hang on - a teammate can revive you (hold E)", new Color(1f, 0.4f, 0.35f));
                        else ui.Notify(nm.NameOf(id) + " is DOWN! Hold E near them to revive", new Color(1f, 0.5f, 0.4f));
                    }
                    if (au != null) au.Play2D(au.Downed, id == local ? 0.9f : 0.5f, 1f);
                    break;
                }
                case NetEvent.PlayerRevived:
                {
                    byte id = r.ReadByte();
                    byte by = r.ReadByte();
                    if (!r.Ok) return;
                    PlayerAvatar a = Get(id);
                    if (a != null && !nm.IsHost) a.Downed = false;
                    if (a != null && Fx.I != null) Fx.I.Sparkle(a.transform.position + Vector3.up, new Color(0.5f, 1f, 0.6f, 1f), 24);
                    if (ui != null)
                    {
                        string msg = by == id ? nm.NameOf(id) + " used a self-revive!" : nm.NameOf(by) + " revived " + nm.NameOf(id) + "!";
                        ui.Notify(msg, new Color(0.55f, 1f, 0.6f));
                    }
                    if (au != null) au.Play2D(au.Revive, 0.8f, 1f);
                    break;
                }
                case NetEvent.PlayerDied:
                {
                    byte id = r.ReadByte();
                    if (!r.Ok) return;
                    PlayerAvatar a = Get(id);
                    if (a != null && !nm.IsHost) { a.Dead = true; a.Downed = false; }
                    if (a != null && Fx.I != null) Fx.I.Puff(a.transform.position + Vector3.up * 0.5f, new Color(0.8f, 0.8f, 0.9f, 0.7f), 14);
                    if (ui != null) ui.Notify(nm.NameOf(id) + " bled out - back next break", new Color(0.8f, 0.8f, 0.85f));
                    break;
                }
                case NetEvent.PlayerRespawned:
                {
                    byte id = r.ReadByte();
                    if (!r.Ok) return;
                    PlayerAvatar a = Get(id);
                    if (a != null && !nm.IsHost) { a.Dead = false; a.Downed = false; }
                    if (a != null && Fx.I != null) Fx.I.Sparkle(a.transform.position + Vector3.up, Color.white, 20);
                    if (ui != null) ui.Notify(nm.NameOf(id) + " is back in the fight", new Color(0.7f, 0.9f, 1f));
                    break;
                }
            }
        }
    }
}
