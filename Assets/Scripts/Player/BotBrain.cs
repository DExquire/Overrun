using UnityEngine;
using Overrun.Core;
using Overrun.Enemies;

namespace Overrun.Player
{
    /// <summary>
    /// AI buddy "input device" (host only): follows the squad, kites and shoots the nearest visible enemy,
    /// dodges when something gets too close and revives downed teammates.
    /// </summary>
    public class BotBrain
    {
        float thinkTimer;
        float dodgeCooldown;
        float tapTimer;
        float wanderTimer;
        Vector3 wanderOffset;
        float strafeSign = 1f;
        Enemy target;

        public PlayerInputFrame Think(PlayerAvatar self, float dt)
        {
            PlayerInputFrame f = new PlayerInputFrame();
            Vector3 pos = self.transform.position;
            PlayerManager pm = PlayerManager.I;
            if (pm == null) return f;

            thinkTimer -= dt;
            dodgeCooldown -= dt;
            tapTimer -= dt;
            wanderTimer -= dt;
            if (thinkTimer <= 0f)
            {
                thinkTimer = 0.2f;
                target = FindTarget(pos, 18f);
                if (Random.value < 0.08f) strafeSign = -strafeSign;
            }
            if (wanderTimer <= 0f)
            {
                wanderTimer = Random.Range(2f, 4f);
                Vector2 c = Random.insideUnitCircle * 3f;
                wanderOffset = new Vector3(c.x, 0f, c.y);
            }

            Vector3 want = Vector3.zero;
            PlayerAvatar downed = null;
            float downedDist = 999f;
            PlayerAvatar leader = null;
            float leaderDist = 999f;
            for (int i = 0; i < pm.List.Count; i++)
            {
                PlayerAvatar o = pm.List[i];
                if (o == null || o == self || o.Dead) continue;
                float d = Util.Flat(o.transform.position - pos).magnitude;
                if (o.Downed)
                {
                    if (d < downedDist) { downed = o; downedDist = d; }
                }
                else if (o.Mode != AvatarMode.Bot && d < leaderDist)
                {
                    leader = o;
                    leaderDist = d;
                }
            }
            if (leader == null)
            {
                for (int i = 0; i < pm.List.Count; i++)
                {
                    PlayerAvatar o = pm.List[i];
                    if (o == null || o == self || !o.Alive) continue;
                    float d = Util.Flat(o.transform.position - pos).magnitude;
                    if (d < leaderDist) { leader = o; leaderDist = d; }
                }
            }

            float enemyDist = target != null ? Util.Flat(target.transform.position - pos).magnitude : 999f;

            if (self.Downed)
            {
                if (leader != null) want = Util.Flat(leader.transform.position - pos).normalized;
            }
            else if (downed != null && downedDist < 22f && enemyDist > 3f)
            {
                if (downedDist > 1.5f) want = Util.Flat(downed.transform.position - pos).normalized;
                else f.Interact = true;
            }
            else
            {
                if (target != null)
                {
                    Vector3 to = Util.Flat(target.transform.position - pos).normalized;
                    Vector3 side = Vector3.Cross(Vector3.up, to) * strafeSign;
                    if (enemyDist < 5f) want = -to + side * 0.5f;
                    else if (enemyDist > 13f) want = to * 0.7f + side * 0.3f;
                    else want = side * 0.6f;
                }
                if (leader != null)
                {
                    Vector3 goal = leader.transform.position + wanderOffset;
                    Vector3 toLeader = Util.Flat(goal - pos);
                    if (toLeader.magnitude > 5f) want += toLeader.normalized * Mathf.Clamp01((toLeader.magnitude - 5f) / 4f) * 1.3f;
                }
            }

            want = AvoidWalls(pos, want);
            if (want.sqrMagnitude > 1f) want.Normalize();
            f.Move = new Vector2(want.x, want.z);

            if (!self.Downed && dodgeCooldown <= 0f && target != null && enemyDist < 2.4f && self.DodgeCharges >= 1f)
            {
                f.Dodge = true;
                dodgeCooldown = Random.Range(1.2f, 2.2f);
            }
            if (!self.Downed && dodgeCooldown <= 0f && self.DodgeCharges >= 1f && BruteChargingAt(pos))
            {
                f.Dodge = true;
                dodgeCooldown = 1.5f;
            }

            if (target != null && !f.Interact)
            {
                Vector3 lead = target.Body != null ? Util.Flat(target.Body.velocity) * 0.15f : Vector3.zero;
                Vector2 jit = Random.insideUnitCircle * 0.35f;
                f.AimPoint = target.transform.position + lead + new Vector3(jit.x, 0f, jit.y);
                f.HasAim = true;
                f.FireHeld = true;
                if (tapTimer <= 0f)
                {
                    tapTimer = Random.Range(0.18f, 0.32f);
                    f.FirePressed = true;
                }
            }
            else if (want.sqrMagnitude > 0.01f)
            {
                f.AimPoint = pos + want * 5f;
                f.HasAim = true;
            }
            return f;
        }

        static Enemy FindTarget(Vector3 pos, float range)
        {
            EnemyManager em = EnemyManager.I;
            if (em == null) return null;
            Enemy best = null;
            float bestD = range;
            for (int i = 0; i < em.List.Count; i++)
            {
                Enemy e = em.List[i];
                if (e == null || e.Dead) continue;
                float d = Util.Flat(e.transform.position - pos).magnitude;
                if (d >= bestD) continue;
                Vector3 a = pos + Vector3.up * 1.1f;
                Vector3 b = e.transform.position + Vector3.up * 1.1f;
                Vector3 dir = b - a;
                float len = dir.magnitude;
                if (len > 0.01f && Physics.Raycast(a, dir / len, len, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
                best = e;
                bestD = d;
            }
            return best;
        }

        static bool BruteChargingAt(Vector3 pos)
        {
            EnemyManager em = EnemyManager.I;
            if (em == null) return false;
            for (int i = 0; i < em.List.Count; i++)
            {
                Enemy e = em.List[i];
                if (e == null || e.Type != EnemyType.Brute || e.State != EnemyState.Charge) continue;
                Vector3 to = Util.Flat(pos - e.transform.position);
                float d = to.magnitude;
                if (d < 6f && d > 0.01f && Vector3.Dot(e.Forward, to / d) > 0.7f) return true;
            }
            return false;
        }

        static Vector3 AvoidWalls(Vector3 pos, Vector3 want)
        {
            if (want.sqrMagnitude < 0.01f) return want;
            Vector3 dir = want.normalized;
            RaycastHit h;
            if (Physics.SphereCast(pos + Vector3.up * 0.8f, 0.35f, dir, out h, 1.8f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 n = Util.Flat(h.normal);
                if (n.sqrMagnitude > 1e-4f)
                {
                    Vector3 tangent = Vector3.Cross(Vector3.up, n.normalized);
                    if (Vector3.Dot(tangent, dir) < 0f) tangent = -tangent;
                    return (tangent * 1.2f + n.normalized * 0.4f) * want.magnitude;
                }
            }
            return want;
        }
    }
}
