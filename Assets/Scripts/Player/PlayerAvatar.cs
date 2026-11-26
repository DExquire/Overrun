using UnityEngine;
using Overrun.Core;
using Overrun.Net;
using Overrun.Weapons;
using Overrun.World;
using Overrun.UI;
using Overrun.Rendering;
using Overrun.Audio;

namespace Overrun.Player
{
    public enum AvatarMode { Local, Bot, Remote }

    public struct PlayerInputFrame
    {
        public Vector2 Move;
        public Vector3 AimPoint;
        public bool HasAim;
        public bool FireHeld;
        public bool FirePressed;
        public bool Dodge;
        public bool Interact;
        public bool Reload;
        public bool Swap;
        public int Select; // 0 = none, 1..3 = slot
    }

    /// <summary>
    /// One player character. Local: driven by GameInput (client-side prediction = client-authoritative movement).
    /// Bot: same simulation driven by BotBrain (host only). Remote: interpolated from snapshots.
    /// HP / downed / bleed-out / revive are authoritative on the host and replicated.
    /// </summary>
    public class PlayerAvatar : MonoBehaviour
    {
        public const float BaseHp = 100f;
        public const float BleedTime = 20f;
        public const float ReviveTime = 2.5f;
        public const float ReviveRange = 2.2f;
        public const float DodgeTime = 0.36f;
        public const float DodgeRecharge = 1.2f;
        public const float MoveSpeed = 6.2f;
        public const byte FDowned = 1, FDead = 2, FDodging = 4, FInteract = 8;

        public byte Id;
        public AvatarMode Mode;
        public string Name;
        public Color Color;
        public float Hp = BaseHp;
        public float MaxHp = BaseHp;
        public bool Downed;
        public bool Dead;
        public float BleedOut;
        public float ReviveProgress;
        public float Yaw;
        public bool Dodging;
        public bool InteractHeld;
        public byte TeleportCounter;
        public WeaponType RemoteWeapon;
        public bool InfiniteAmmo;
        public Vector3 Velocity;
        public float DodgeCharges = 1f;
        public HumanRig Rig;
        public BotBrain Brain;
        public readonly PlayerStats Stats = new PlayerStats();
        public readonly WeaponSlot[] Slots = { new WeaponSlot(), new WeaponSlot(), new WeaponSlot() };
        public int CurrentSlot;

        CharacterController cc;
        readonly PoseBuffer buffer = new PoseBuffer();
        Vector3 latestPos;
        float latestYaw;
        Vector3 knockVel;
        Vector3 dodgeDir = Vector3.forward;
        float dodgeTimer;
        float fireCooldown;
        float reloadTimer;
        float reloadDuration;
        float targetYaw;
        bool remoteDodgePrev;
        float remoteDodgeTimer;
        float lastHp = BaseHp;
        int shownWeapon = -1;
        Vector3 lastRemotePos;

        public bool Alive => !Downed && !Dead;
        public int DodgeMax => 1 + Stats.ExtraDodges;
        public WeaponSlot Current => Slots[Mathf.Clamp(CurrentSlot, 0, 2)];
        public WeaponType CurrentWeapon => Mode == AvatarMode.Remote ? RemoteWeapon : Current.Type;
        public float Reload01 => reloadTimer > 0f && reloadDuration > 0f ? 1f - reloadTimer / reloadDuration : -1f;
        public float Dodge01 => dodgeTimer > 0f ? 1f - dodgeTimer / DodgeTime : 0f;
        public bool IsInfinite(WeaponSlot s) => InfiniteAmmo || WeaponDef.Get(s.Type).Infinite;

        public void Init(byte id, AvatarMode mode, string name, Color color, Vector3 pos)
        {
            Id = id;
            Mode = mode;
            Name = name;
            Color = color;
            transform.position = pos;
            latestPos = pos;
            lastRemotePos = pos;
            Yaw = 0f;
            targetYaw = 0f;
            GameObject rigGo = new GameObject("Rig");
            rigGo.transform.SetParent(transform, false);
            Rig = rigGo.AddComponent<HumanRig>();
            Rig.Build(color);

            if (mode != AvatarMode.Remote)
            {
                gameObject.layer = Layers.Player;
                cc = gameObject.AddComponent<CharacterController>();
                cc.center = new Vector3(0f, 0.9f, 0f);
                cc.height = 1.8f;
                cc.radius = 0.4f;
                cc.skinWidth = 0.05f;
                cc.stepOffset = 0.3f;
                cc.slopeLimit = 45f;
                cc.minMoveDistance = 0f;
            }
            if (mode == AvatarMode.Bot)
            {
                Brain = new BotBrain();
                InfiniteAmmo = true;
            }
            ResetLoadout();
        }

        public void ResetLoadout()
        {
            Slots[0].Give(WeaponType.Pistol);
            Slots[1].Give(WeaponType.Smg);
            Slots[2].Clear();
            CurrentSlot = 1;
            reloadTimer = 0f;
            fireCooldown = 0f;
            DodgeCharges = DodgeMax;
        }

        public void RefillAmmo()
        {
            for (int i = 0; i < Slots.Length; i++)
            {
                WeaponSlot s = Slots[i];
                if (!s.Has) continue;
                WeaponDef d = WeaponDef.Get(s.Type);
                if (d.Infinite) continue;
                s.Reserve = Mathf.Min(d.MaxReserve, s.Reserve + Mathf.Max(d.MaxReserve / 2, d.MagSize * 2));
            }
        }

        public void GiveWeapon(WeaponType t)
        {
            if (t == WeaponType.Pistol) return;
            for (int i = 1; i < Slots.Length; i++)
            {
                if (Slots[i].Has && Slots[i].Type == t)
                {
                    WeaponDef d = WeaponDef.Get(t);
                    Slots[i].Reserve = d.MaxReserve;
                    Slots[i].Mag = d.MagSize;
                    SwitchTo(i);
                    return;
                }
            }
            int slot = !Slots[2].Has ? 2 : (!Slots[1].Has ? 1 : (CurrentSlot == 0 ? 2 : CurrentSlot));
            Slots[slot].Give(t);
            SwitchTo(slot);
        }

        void SwitchTo(int slot)
        {
            if (slot < 0 || slot >= Slots.Length || !Slots[slot].Has) return;
            if (slot != CurrentSlot)
            {
                CurrentSlot = slot;
                reloadTimer = 0f;
                fireCooldown = Mathf.Max(fireCooldown, 0.15f);
            }
        }

        public void ApplyKnock(Vector3 v)
        {
            v.y = 0f;
            knockVel += v;
        }

        /// <summary>Host: move an avatar (respawn / restart). Clients snap when they see the new counter.</summary>
        public void HostTeleport(Vector3 pos)
        {
            TeleportCounter++;
            SetPositionImmediate(pos);
        }

        public void SetPositionImmediate(Vector3 pos)
        {
            pos.y = 0f;
            if (cc != null) cc.enabled = false;
            transform.position = pos;
            if (cc != null) cc.enabled = true;
            buffer.Clear();
            latestPos = pos;
            lastRemotePos = pos;
            knockVel = Vector3.zero;
            Velocity = Vector3.zero;
        }

        public void PushRemoteSample(float t, Vector3 pos, float yaw)
        {
            buffer.Add(t, pos, yaw);
            latestPos = pos;
            latestYaw = yaw;
        }

        // ------------------------------------------------------------------ replication

        public byte BuildFlags()
        {
            byte f = 0;
            if (Downed) f |= FDowned;
            if (Dead) f |= FDead;
            if (Dodging) f |= FDodging;
            if (InteractHeld) f |= FInteract;
            return f;
        }

        public void WriteState(NetWriter w)
        {
            Vector3 p = Mode == AvatarMode.Remote ? latestPos : transform.position;
            float yaw = Mode == AvatarMode.Remote ? latestYaw : Yaw;
            w.WriteByte(Id);
            w.WriteByte(BuildFlags());
            w.WriteCm(p.x);
            w.WriteCm(p.z);
            w.WriteAngle(yaw);
            w.WriteUShort((ushort)Mathf.Clamp(Mathf.CeilToInt(Hp), 0, 65535));
            w.WriteUShort((ushort)Mathf.Clamp(Mathf.RoundToInt(MaxHp), 1, 65535));
            w.WriteUnit(BleedOut / BleedTime);
            w.WriteUnit(ReviveProgress);
            w.WriteByte((byte)CurrentWeapon);
            w.WriteByte(TeleportCounter);
        }

        public void ApplyHostState(float t, byte flags, Vector3 pos, float yaw, float hp, float maxHp, float bleed01, float revive, byte weapon, byte tp)
        {
            Hp = hp;
            MaxHp = maxHp;
            Downed = (flags & FDowned) != 0;
            Dead = (flags & FDead) != 0;
            BleedOut = bleed01 * BleedTime;
            ReviveProgress = revive;
            if (Mode == AvatarMode.Remote)
            {
                Dodging = (flags & FDodging) != 0;
                InteractHeld = (flags & FInteract) != 0;
                RemoteWeapon = (WeaponType)Mathf.Min(weapon, WeaponDef.Count - 1);
                buffer.Add(t, pos, yaw);
            }
            else if (Mode == AvatarMode.Local && tp != TeleportCounter)
            {
                TeleportCounter = tp;
                SetPositionImmediate(pos);
                if (CameraRig.I != null) CameraRig.I.Snap();
            }
        }

        // ------------------------------------------------------------------ update

        void Update()
        {
            float dt = Time.deltaTime;
            if (Mode == AvatarMode.Remote) UpdateRemote(dt);
            else Simulate(dt);

            if (Hp < lastHp - 0.5f && Rig != null) Rig.Flash();
            lastHp = Hp;

            bool dodgeVis = Dodging;
            float d01 = Dodge01;
            if (Mode == AvatarMode.Remote)
            {
                if (Dodging && !remoteDodgePrev) remoteDodgeTimer = DodgeTime;
                remoteDodgePrev = Dodging;
                remoteDodgeTimer = Mathf.Max(0f, remoteDodgeTimer - dt);
                dodgeVis = remoteDodgeTimer > 0f;
                d01 = 1f - remoteDodgeTimer / DodgeTime;
            }
            if (shownWeapon != (int)CurrentWeapon)
            {
                shownWeapon = (int)CurrentWeapon;
                Rig.SetWeapon(CurrentWeapon);
            }
            Rig.Animate(Velocity, Yaw, Downed, Dead, dodgeVis, d01, dt);
        }

        void UpdateRemote(float dt)
        {
            NetManager nm = NetManager.I;
            if (nm == null) return;
            Vector3 p = transform.position;
            float y = Yaw;
            if (buffer.Sample(nm.RenderTime, out p, out y))
            {
                transform.position = p;
                Yaw = y;
            }
            Vector3 v = Util.Flat(transform.position - lastRemotePos) / Mathf.Max(dt, 1e-4f);
            lastRemotePos = transform.position;
            if (v.sqrMagnitude > 900f) v = Vector3.zero;
            Velocity = Util.Damp(Velocity, v, 12f, dt);
        }

        PlayerInputFrame ReadLocalInput()
        {
            PlayerInputFrame f = new PlayerInputFrame();
            UIManager ui = UIManager.I;
            bool paused = UIManager.Paused;
            bool block = ui != null && ui.BlocksGameplay;
            if (!paused) f.Move = GameInput.MoveAxis();
            if (block) return f;
            Vector3 aim = Vector3.zero;
            if (CameraRig.I != null && CameraRig.I.ScreenToGround(GameInput.MousePosition(), CombatSystem.ShotHeight, out aim))
            {
                f.AimPoint = aim;
                f.HasAim = true;
            }
            f.FireHeld = GameInput.MouseHeld(0);
            f.FirePressed = GameInput.MouseDown(0);
            f.Dodge = GameInput.MouseDown(1) || GameInput.GetKeyDown(GKey.Space);
            f.Interact = GameInput.GetKey(GKey.E);
            f.Reload = GameInput.GetKeyDown(GKey.R);
            f.Swap = GameInput.GetKeyDown(GKey.Q);
            if (GameInput.GetKeyDown(GKey.Alpha1)) f.Select = 1;
            else if (GameInput.GetKeyDown(GKey.Alpha2)) f.Select = 2;
            else if (GameInput.GetKeyDown(GKey.Alpha3)) f.Select = 3;
            return f;
        }

        void Simulate(float dt)
        {
            GameSession gs = GameSession.I;
            bool frozen = gs != null && gs.Phase == GamePhase.GameOver;
            PlayerInputFrame f = new PlayerInputFrame();
            if (!frozen)
            {
                if (Mode == AvatarMode.Local) f = ReadLocalInput();
                else if (Brain != null) f = Brain.Think(this, dt);
            }

            if (Dead)
            {
                Velocity = Vector3.zero;
                Dodging = false;
                InteractHeld = false;
                return;
            }

            // Aim
            if (f.HasAim)
            {
                Vector3 d = Util.Flat(f.AimPoint - transform.position);
                if (d.sqrMagnitude > 0.04f) targetYaw = Util.DirYaw(d);
                if (Mode == AvatarMode.Local && CameraRig.I != null)
                    CameraRig.I.LookAhead = Vector3.ClampMagnitude(d, 10f) * 0.25f;
            }
            Yaw = Mathf.MoveTowardsAngle(Yaw, targetYaw, (Downed ? 360f : 1800f) * dt);

            // Dodge roll (i-frames for the whole roll; charges recharge one at a time)
            if (DodgeCharges < DodgeMax) DodgeCharges = Mathf.Min(DodgeMax, DodgeCharges + dt / DodgeRecharge);
            Vector3 move = new Vector3(f.Move.x, 0f, f.Move.y);
            if (move.sqrMagnitude > 1f) move.Normalize();
            if (f.Dodge && !Downed && dodgeTimer <= 0f && DodgeCharges >= 1f)
            {
                dodgeDir = move.sqrMagnitude > 0.01f ? move.normalized : Util.YawDir(Yaw);
                dodgeTimer = DodgeTime;
                DodgeCharges -= 1f;
                if (Fx.I != null) Fx.I.Dust(transform.position);
                AudioManager au = AudioManager.I;
                if (au != null) au.PlayAt(au.Dodge, transform.position, Mode == AvatarMode.Local ? 0.8f : 0.4f, Random.Range(0.95f, 1.1f));
            }
            dodgeTimer = Mathf.Max(0f, dodgeTimer - dt);
            Dodging = dodgeTimer > 0f;

            // Movement
            float speed = Downed ? 1.3f : MoveSpeed * Stats.MoveMul;
            if (!Downed && reloadTimer <= 0f && f.FireHeld) speed *= 0.88f;
            Vector3 desired = move * speed;
            if (Dodging) desired = dodgeDir * Mathf.Lerp(17f, 8f, Dodge01);
            Velocity = Util.Damp(Velocity, desired, Dodging ? 30f : 14f, dt);
            knockVel = Util.Damp(knockVel, Vector3.zero, 5f, dt);
            Vector3 delta = (Velocity + knockVel) * dt;
            delta.y = -transform.position.y - 0.05f * dt;
            if (cc != null && cc.enabled) cc.Move(delta);
            else transform.position += delta;
            Vector3 pos = transform.position;
            Vector3 cp = ArenaBuilder.Clamp(pos);
            if (Mathf.Abs(cp.x - pos.x) > 1e-4f || Mathf.Abs(cp.z - pos.z) > 1e-4f || pos.y < -0.5f || pos.y > 0.5f)
            {
                cp.y = 0f;
                if (cc != null) cc.enabled = false;
                transform.position = cp;
                if (cc != null) cc.enabled = true;
            }

            InteractHeld = f.Interact;
            HandleWeapons(f, dt);
        }

        void HandleWeapons(PlayerInputFrame f, float dt)
        {
            fireCooldown -= dt;
            if (Downed && CurrentSlot != 0) SwitchTo(0);
            if (!Downed)
            {
                if (f.Select > 0) SwitchTo(f.Select - 1);
                if (f.Swap)
                {
                    for (int k = 1; k <= Slots.Length; k++)
                    {
                        int s = (CurrentSlot + k) % Slots.Length;
                        if (Slots[s].Has) { SwitchTo(s); break; }
                    }
                }
            }

            WeaponSlot slot = Current;
            WeaponDef d = WeaponDef.Get(slot.Type);
            bool inf = IsInfinite(slot);
            AudioManager au = AudioManager.I;

            if (reloadTimer > 0f)
            {
                reloadTimer -= dt;
                if (reloadTimer <= 0f)
                {
                    reloadTimer = 0f;
                    int need = d.MagSize - slot.Mag;
                    if (inf) slot.Mag = d.MagSize;
                    else
                    {
                        int take = Mathf.Min(need, slot.Reserve);
                        slot.Mag += take;
                        slot.Reserve -= take;
                    }
                    if (au != null && Mode == AvatarMode.Local) au.Play2D(au.ReloadDone, 0.6f, 1f);
                }
            }

            if (f.Reload && reloadTimer <= 0f && slot.Mag < d.MagSize && (inf || slot.Reserve > 0)) StartReload(d);

            bool want = d.Auto ? f.FireHeld : f.FirePressed;
            if (want && reloadTimer <= 0f && fireCooldown <= 0f && !Dodging)
            {
                if (slot.Mag > 0)
                {
                    slot.Mag--;
                    fireCooldown = d.FireInterval / Mathf.Max(0.1f, Stats.FireRateMul);
                    FireShot(d);
                    if (slot.Mag == 0 && (inf || slot.Reserve > 0)) StartReload(d);
                }
                else if (f.FirePressed)
                {
                    if (inf || slot.Reserve > 0) StartReload(d);
                    else
                    {
                        if (au != null && Mode == AvatarMode.Local) au.Play2D(au.Empty, 0.7f, 1f);
                        SwitchTo(0);
                    }
                }
            }
        }

        void StartReload(WeaponDef d)
        {
            reloadDuration = d.ReloadTime * Stats.ReloadMul;
            reloadTimer = reloadDuration;
            AudioManager au = AudioManager.I;
            if (au != null && Mode == AvatarMode.Local) au.Play2D(au.Reload, 0.6f, 1f);
        }

        void FireShot(WeaponDef d)
        {
            Vector3 dir = Util.YawDir(Yaw);
            Vector3 origin = new Vector3(transform.position.x, CombatSystem.ShotHeight, transform.position.z) + dir * 0.75f;
            int seed = Random.Range(1, int.MaxValue);
            if (Rig != null) Rig.Kick();
            NetManager nm = NetManager.I;
            if (nm == null || CombatSystem.I == null) return;
            if (Mode == AvatarMode.Local)
            {
                CombatSystem.I.LocalShot(Id, origin, dir, d.Type, seed);
                if (CameraRig.I != null) CameraRig.I.Shake(d.Shake);
                if (UIManager.I != null) UIManager.I.CrosshairKick(d.Shake);
                NetWriter w = nm.BeginReliable(MsgType.Fire);
                w.WriteVector3(origin);
                w.WriteVector3(dir);
                w.WriteByte((byte)d.Type);
                w.WriteInt(seed);
                nm.SendToHost(true);
            }
            else if (Mode == AvatarMode.Bot && nm.IsHost)
            {
                CombatSystem.I.HostFire(Id, origin, dir, d.Type, seed);
            }
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Rigidbody rb = hit.rigidbody;
            if (rb == null || rb.isKinematic || hit.gameObject.layer != Layers.Debris) return;
            Vector3 push = Util.Flat(hit.moveDirection);
            rb.AddForce(push * 3f, ForceMode.VelocityChange);
        }
    }
}
