using System.Collections.Generic;
using UnityEngine;
using Overrun.Core;
using Overrun.Net;
using Overrun.Player;
using Overrun.Weapons;
using Overrun.Rendering;
using Overrun.Audio;

namespace Overrun.Enemies
{
    /// <summary>
    /// One enemy. On the host: dynamic Rigidbody driven by a small state machine + steering
    /// (seek, separation, spherecast obstacle avoidance). On clients: kinematic, interpolated from snapshots.
    /// Both sides run the same procedural limb animation from velocity + replicated state.
    /// </summary>
    public class Enemy : MonoBehaviour
    {
        public ushort Id;
        public EnemyType Type;
        public EnemyDef Def;
        public bool HostSim;
        public bool Dead;
        public float Hp;
        public float MaxHp;
        public float HpFrac = 1f;
        public EnemyState State;
        public float Yaw;
        public float LastSeen;

        public Rigidbody Body;
        public CapsuleCollider Col;
        public Transform Visual, Head, ArmL, ArmR, LegL, LegR, Telegraph;
        public Material TelegraphMat;
        public readonly List<Transform> Parts = new List<Transform>();
        public readonly List<Renderer> Renderers = new List<Renderer>();

        readonly PoseBuffer buffer = new PoseBuffer();
        MaterialPropertyBlock mpb;
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        float flash;
        bool flashDirty;
        float stateTimer;
        float attackCooldown;
        float stagger;
        float retarget;
        float strafeSign = 1f;
        float strafeTimer;
        bool chargeHit;
        bool attackDone;
        Vector3 chargeDir = Vector3.forward;
        Vector3 lastPos;
        float animSpeed;
        float walkPhase;
        PlayerAvatar target;
        EnemyState shownState;

        public Vector3 Position => transform.position;
        public Vector3 Forward => Util.YawDir(Yaw);

        public void Init(ushort id, EnemyType type, bool host, float hpMul, Vector3 pos, float yaw)
        {
            Id = id;
            Type = type;
            Def = EnemyDef.Get(type);
            HostSim = host;
            MaxHp = Def.Hp * hpMul;
            Hp = MaxHp;
            Yaw = yaw;
            gameObject.layer = Layers.Enemy;
            transform.position = pos;
            lastPos = pos;
            mpb = new MaterialPropertyBlock();
            EnemyBuilder.Build(this);
            Util.SetLayer(gameObject, Layers.Enemy);

            Col = gameObject.AddComponent<CapsuleCollider>();
            Col.radius = Def.Radius;
            Col.height = Def.Height;
            Col.center = new Vector3(0f, Def.Height * 0.5f + 0.03f, 0f);

            Body = gameObject.AddComponent<Rigidbody>();
            Body.mass = Def.Mass;
            Body.drag = 0f;
            Body.angularDrag = 0f;
            Body.useGravity = false;
            Body.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
            if (host)
            {
                Body.isKinematic = false;
                Body.interpolation = RigidbodyInterpolation.Interpolate;
                Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }
            else Body.isKinematic = true;

            attackCooldown = Random.Range(0.3f, 1.2f);
            strafeSign = Random.value < 0.5f ? -1f : 1f;
            retarget = 0f;
            ApplyVisualYaw();
        }

        public void ClientPush(float t, Vector3 pos, float yaw, float hpFrac, EnemyState st)
        {
            buffer.Add(t, pos, yaw);
            HpFrac = hpFrac;
            State = st;
            LastSeen = NetManager.I != null ? NetManager.I.Now : 0f;
        }

        public void Flash()
        {
            flash = 1f;
            flashDirty = true;
        }

        public void HostKnock(Vector3 knockVel)
        {
            if (Body == null || Body.isKinematic) return;
            Vector3 v = Util.Flat(knockVel) / Def.KnockResist;
            Body.AddForce(v, ForceMode.VelocityChange);
            stagger = Mathf.Max(stagger, Type == EnemyType.Brute ? 0.05f : 0.16f);
        }

        // ------------------------------------------------------------------ host AI

        void FixedUpdate()
        {
            if (!HostSim || Dead || Body == null) return;
            float dt = Time.fixedDeltaTime;
            Vector3 pos = Body.position;

            retarget -= dt;
            if (retarget <= 0f || target == null || !target.Alive)
            {
                retarget = 0.5f;
                target = PlayerManager.I != null ? PlayerManager.I.NearestStanding(pos, 999f) : null;
            }

            Vector3 toT = Vector3.zero;
            float dist = 999f;
            if (target != null)
            {
                toT = Util.Flat(target.transform.position - pos);
                dist = toT.magnitude;
            }
            Vector3 dirT = dist > 0.01f && dist < 998f ? toT / dist : Forward;

            attackCooldown -= dt;
            stagger -= dt;
            stateTimer -= dt;
            strafeTimer -= dt;
            if (strafeTimer <= 0f)
            {
                strafeTimer = Random.Range(1.5f, 3.5f);
                if (Random.value < 0.4f) strafeSign = -strafeSign;
            }

            Vector3 desired = Vector3.zero;
            Vector3 face = dirT;
            float speed = Def.Speed;

            switch (State)
            {
                case EnemyState.Chase:
                {
                    if (target == null) { desired = Vector3.zero; break; }
                    if (Type == EnemyType.Shooter)
                    {
                        Vector3 move;
                        if (dist > 12f) move = dirT;
                        else if (dist < 7.5f) move = -dirT;
                        else move = Vector3.Cross(Vector3.up, dirT) * strafeSign;
                        desired = Steer(pos, move) * speed * (dist < 7.5f ? 0.9f : 0.7f);
                        if (attackCooldown <= 0f && dist < 17f && HasLos(pos, target))
                            Enter(EnemyState.Telegraph, Def.Windup);
                    }
                    else if (Type == EnemyType.Brute)
                    {
                        if (attackCooldown <= 0f && dist < Def.AttackRange) Enter(EnemyState.Windup, Def.Windup);
                        else if (attackCooldown <= 0f && dist > 3.5f && dist < 11f && HasLos(pos, target))
                        {
                            chargeDir = dirT;
                            Enter(EnemyState.Telegraph, 0.95f);
                            AudioManager au = AudioManager.I;
                            if (au != null) au.PlayAt(au.Charge, pos, 0.9f, 1f);
                        }
                        else desired = Steer(pos, dirT) * speed;
                    }
                    else
                    {
                        if (attackCooldown <= 0f && dist < Def.AttackRange) Enter(EnemyState.Windup, Def.Windup);
                        else desired = Steer(pos, dirT) * speed * (dist < Def.AttackRange ? 0.2f : 1f);
                    }
                    break;
                }
                case EnemyState.Windup:
                    desired = Vector3.zero;
                    if (stateTimer <= 0f)
                    {
                        Enter(EnemyState.Attack, 0.2f);
                        attackDone = false;
                    }
                    break;
                case EnemyState.Attack:
                    face = Forward;
                    desired = Forward * speed * 1.3f;
                    if (!attackDone)
                    {
                        attackDone = true;
                        MeleeHit(pos, Type == EnemyType.Brute ? Def.Damage * 0.7f : Def.Damage, Def.AttackRange + 0.5f);
                    }
                    if (stateTimer <= 0f)
                    {
                        Enter(EnemyState.Recover, Def.Recover);
                        attackCooldown = Def.Cooldown;
                    }
                    break;
                case EnemyState.Recover:
                    desired = Steer(pos, dirT) * speed * 0.25f;
                    if (stateTimer <= 0f) Enter(EnemyState.Chase, 0f);
                    break;
                case EnemyState.Telegraph:
                    desired = Vector3.zero;
                    if (Type == EnemyType.Brute)
                    {
                        if (stateTimer > 0.35f && target != null) chargeDir = Vector3.Slerp(chargeDir, dirT, dt * 4f).normalized;
                        face = chargeDir;
                        if (stateTimer <= 0f)
                        {
                            Enter(EnemyState.Charge, 1.1f);
                            chargeHit = false;
                        }
                    }
                    else
                    {
                        if (stateTimer <= 0f)
                        {
                            Vector3 f = Forward;
                            Vector3 spawn = pos + Vector3.up * 1.15f + f * 0.8f;
                            if (CombatSystem.I != null) CombatSystem.I.HostSpawnProjectile(spawn, f * 10f, Def.Damage);
                            Enter(EnemyState.Recover, Def.Recover);
                            attackCooldown = Def.Cooldown + Random.Range(0f, 1.2f);
                        }
                    }
                    break;
                case EnemyState.Charge:
                {
                    face = chargeDir;
                    desired = chargeDir * 15f;
                    if (!chargeHit && PlayerManager.I != null)
                    {
                        for (int i = 0; i < PlayerManager.I.List.Count; i++)
                        {
                            PlayerAvatar av = PlayerManager.I.List[i];
                            if (av == null || !av.Alive) continue;
                            if (Util.Flat(av.transform.position - pos).magnitude < Def.Radius + 0.9f)
                            {
                                chargeHit = true;
                                PlayerManager.I.HostDamagePlayer(av, Def.Damage, chargeDir * 16f);
                            }
                        }
                    }
                    RaycastHit h;
                    bool bonk = Physics.SphereCast(pos + Vector3.up * 1f, Def.Radius * 0.8f, chargeDir, out h, 0.9f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
                    if (bonk || stateTimer <= 0f)
                    {
                        Enter(EnemyState.Recover, bonk ? 1.5f : 1.0f);
                        attackCooldown = 3.2f;
                        if (bonk) stagger = 0.6f;
                    }
                    break;
                }
            }

            Vector3 v = Body.velocity;
            v.y = 0f;
            float control = stagger > 0f ? 0.08f : 1f;
            float accel = State == EnemyState.Charge ? 14f : 9f;
            v = Vector3.Lerp(v, desired, 1f - Mathf.Exp(-accel * control * dt));
            Body.velocity = v;

            if (face.sqrMagnitude > 0.001f)
            {
                float turn = State == EnemyState.Charge ? 90f : (Type == EnemyType.Brute ? 240f : 540f);
                Yaw = Mathf.MoveTowardsAngle(Yaw, Util.DirYaw(face), turn * dt);
            }
        }

        void Enter(EnemyState s, float t)
        {
            State = s;
            stateTimer = t;
        }

        void MeleeHit(Vector3 pos, float dmg, float range)
        {
            PlayerManager pm = PlayerManager.I;
            if (pm == null) return;
            Vector3 f = Forward;
            for (int i = 0; i < pm.List.Count; i++)
            {
                PlayerAvatar av = pm.List[i];
                if (av == null || !av.Alive) continue;
                Vector3 to = Util.Flat(av.transform.position - pos);
                float d = to.magnitude;
                if (d > range) continue;
                if (d > 0.3f && Vector3.Dot(f, to / d) < 0.2f) continue;
                pm.HostDamagePlayer(av, dmg, f * (Type == EnemyType.Brute ? 12f : 6f));
            }
        }

        bool HasLos(Vector3 pos, PlayerAvatar t)
        {
            Vector3 a = pos + Vector3.up * 1.1f;
            Vector3 b = t.transform.position + Vector3.up * 1.1f;
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 0.01f) return true;
            return !Physics.Raycast(a, d / len, len, Layers.WorldMask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Seek direction + separation from other enemies + feeler-based obstacle avoidance.</summary>
        Vector3 Steer(Vector3 pos, Vector3 want)
        {
            Vector3 s = want;
            EnemyManager em = EnemyManager.I;
            if (em != null)
            {
                List<Enemy> list = em.List;
                for (int i = 0; i < list.Count; i++)
                {
                    Enemy o = list[i];
                    if (o == this || o == null || o.Dead) continue;
                    Vector3 d = Util.Flat(pos - o.transform.position);
                    float m = d.sqrMagnitude;
                    float r = Def.Radius + o.Def.Radius + 0.45f;
                    if (m < r * r && m > 1e-4f)
                    {
                        float dist = Mathf.Sqrt(m);
                        s += d / dist * (1f - dist / r) * 1.7f;
                    }
                }
            }

            if (want.sqrMagnitude > 0.01f)
            {
                Vector3 origin = pos + Vector3.up * 0.7f;
                for (int k = 0; k < 3; k++)
                {
                    float ang = k == 0 ? 0f : (k == 1 ? 35f : -35f);
                    Vector3 f = Quaternion.Euler(0f, ang, 0f) * want.normalized;
                    RaycastHit h;
                    if (Physics.SphereCast(origin, Def.Radius * 0.8f, f, out h, 2.4f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
                    {
                        float wgt = 1f - h.distance / 2.4f;
                        Vector3 away = Util.Flat(h.normal);
                        if (away.sqrMagnitude < 1e-4f) continue;
                        away.Normalize();
                        Vector3 tangent = Vector3.Cross(Vector3.up, away);
                        if (Vector3.Dot(tangent, want) < 0f) tangent = -tangent;
                        s += (away * 0.7f + tangent * 1.3f) * wgt * (k == 0 ? 1.6f : 0.8f);
                    }
                }
            }
            s.y = 0f;
            if (s.sqrMagnitude > 1f) s.Normalize();
            return s;
        }

        // ------------------------------------------------------------------ visuals (both sides)

        void Update()
        {
            float dt = Time.deltaTime;
            if (!HostSim && NetManager.I != null)
            {
                Vector3 p = transform.position;
                float y = Yaw;
                if (buffer.Sample(NetManager.I.RenderTime, out p, out y))
                {
                    transform.position = p;
                    Yaw = y;
                }
            }
            Animate(dt);
        }

        void ApplyVisualYaw()
        {
            if (Visual != null) Visual.localRotation = Quaternion.Euler(0f, Yaw, 0f);
        }

        void Animate(float dt)
        {
            if (Visual == null) return;
            Vector3 pos = transform.position;
            Vector3 vel = Util.Flat(pos - lastPos) / Mathf.Max(dt, 1e-4f);
            lastPos = pos;
            if (vel.sqrMagnitude > 900f) vel = Vector3.zero;
            animSpeed = Util.Damp(animSpeed, vel.magnitude, 10f, dt);
            walkPhase += dt * animSpeed * 2.6f / Def.Scale;
            float amt = Mathf.Clamp01(animSpeed / 3f);
            float sw = Mathf.Sin(walkPhase) * 38f * amt;
            float bob = Mathf.Abs(Mathf.Sin(walkPhase)) * 0.06f * amt;

            float lean = Type == EnemyType.Runner ? 14f * amt : 4f * amt;
            Quaternion armL = Quaternion.Euler(-sw * 0.8f, 0f, -8f);
            Quaternion armR = Quaternion.Euler(sw * 0.8f, 0f, 8f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 18f);

            switch (State)
            {
                case EnemyState.Windup:
                    armL = Quaternion.Euler(-150f, 0f, -15f);
                    armR = Quaternion.Euler(-150f, 0f, 15f);
                    lean = -12f;
                    break;
                case EnemyState.Attack:
                    armL = Quaternion.Euler(-80f, 0f, 10f);
                    armR = Quaternion.Euler(-80f, 0f, -10f);
                    lean = 20f;
                    break;
                case EnemyState.Telegraph:
                    if (Type == EnemyType.Brute)
                    {
                        lean = 18f;
                        armL = Quaternion.Euler(30f, 0f, -25f);
                        armR = Quaternion.Euler(30f, 0f, 25f);
                    }
                    else
                    {
                        armR = Quaternion.Euler(-90f, 0f, 0f);
                        lean = -4f;
                    }
                    break;
                case EnemyState.Charge:
                    lean = 26f;
                    armL = Quaternion.Euler(45f, 0f, -20f);
                    armR = Quaternion.Euler(45f, 0f, 20f);
                    sw = Mathf.Sin(Time.time * 20f) * 45f;
                    break;
                case EnemyState.Recover:
                    lean = -3f;
                    break;
            }

            if (ArmL != null) ArmL.localRotation = Quaternion.Slerp(ArmL.localRotation, armL, 1f - Mathf.Exp(-18f * dt));
            if (ArmR != null) ArmR.localRotation = Quaternion.Slerp(ArmR.localRotation, armR, 1f - Mathf.Exp(-18f * dt));
            if (LegL != null) LegL.localRotation = Quaternion.Euler(sw, 0f, 0f);
            if (LegR != null) LegR.localRotation = Quaternion.Euler(-sw, 0f, 0f);
            Visual.localRotation = Quaternion.Euler(lean, Yaw, 0f);
            Visual.localPosition = new Vector3(0f, bob, 0f);

            if (Telegraph != null)
            {
                bool on = State == EnemyState.Telegraph;
                if (Telegraph.gameObject.activeSelf != on) Telegraph.gameObject.SetActive(on);
                if (on)
                {
                    Vector3 f = Util.YawDir(Yaw);
                    Telegraph.position = pos + f * 5f + Vector3.up * 0.04f;
                    Telegraph.rotation = Quaternion.Euler(90f, Yaw, 0f);
                    if (TelegraphMat != null) TelegraphMat.SetColor(ColorId, new Color(1f, 0.15f, 0.1f, 0.25f + 0.45f * pulse));
                }
            }

            // Shooter telegraph: eyes / cannon pulse via flash.
            if (State == EnemyState.Telegraph && Type == EnemyType.Shooter)
            {
                flash = Mathf.Max(flash, 0.35f * pulse);
                flashDirty = true;
            }
            if (State != shownState)
            {
                shownState = State;
                if (State == EnemyState.Windup && Type != EnemyType.Brute) { flash = Mathf.Max(flash, 0.3f); flashDirty = true; }
            }

            if (flashDirty || flash > 0f)
            {
                flash = Mathf.MoveTowards(flash, 0f, dt * 7f);
                mpb.SetFloat(FlashId, flash);
                for (int i = 0; i < Renderers.Count; i++) if (Renderers[i] != null) Renderers[i].SetPropertyBlock(mpb);
                flashDirty = flash > 0f;
            }
        }

        void OnDestroy()
        {
            if (TelegraphMat != null) Destroy(TelegraphMat);
        }
    }
}
