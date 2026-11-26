using UnityEngine;

namespace Overrun.Enemies
{
    public enum EnemyType : byte { Grunt = 0, Runner = 1, Brute = 2, Shooter = 3 }

    public enum EnemyState : byte { Chase = 0, Windup = 1, Attack = 2, Recover = 3, Telegraph = 4, Charge = 5 }

    public class EnemyDef
    {
        public const int Count = 4;

        public EnemyType Type;
        public string Name;
        public float Hp;
        public float Speed;
        public float Damage;
        public float AttackRange;
        public float Windup;
        public float Recover;
        public float Cooldown;
        public float Mass;
        public float Scale;
        public float Width = 1f;
        public float KnockResist = 1f;
        public int Coins;
        public Color Body;
        public Color Accent;
        public Color Eye;

        public float Radius => 0.42f * Scale * Width;
        public float Height => 1.95f * Scale;

        static readonly EnemyDef[] all =
        {
            new EnemyDef
            {
                Type = EnemyType.Grunt, Name = "Grunt", Hp = 50f, Speed = 4.2f, Damage = 10f, AttackRange = 1.6f, Windup = 0.4f, Recover = 0.55f,
                Cooldown = 0.8f, Mass = 3f, Scale = 1f, Coins = 1,
                Body = new Color(0.66f, 0.13f, 0.2f), Accent = new Color(0.4f, 0.14f, 0.52f), Eye = new Color(1f, 0.8f, 0.25f)
            },
            new EnemyDef
            {
                Type = EnemyType.Runner, Name = "Runner", Hp = 22f, Speed = 7.4f, Damage = 6f, AttackRange = 1.35f, Windup = 0.22f, Recover = 0.4f,
                Cooldown = 0.6f, Mass = 1.5f, Scale = 0.78f, Width = 0.85f, Coins = 1,
                Body = new Color(0.82f, 0.22f, 0.5f), Accent = new Color(0.5f, 0.1f, 0.35f), Eye = new Color(1f, 0.45f, 0.95f)
            },
            new EnemyDef
            {
                Type = EnemyType.Brute, Name = "Brute", Hp = 260f, Speed = 2.6f, Damage = 25f, AttackRange = 2.3f, Windup = 0.65f, Recover = 0.9f,
                Cooldown = 1.4f, Mass = 14f, Scale = 1.55f, Width = 1.2f, KnockResist = 4f, Coins = 5,
                Body = new Color(0.3f, 0.1f, 0.4f), Accent = new Color(0.78f, 0.16f, 0.16f), Eye = new Color(1f, 0.25f, 0.12f)
            },
            new EnemyDef
            {
                Type = EnemyType.Shooter, Name = "Shooter", Hp = 45f, Speed = 3.6f, Damage = 12f, AttackRange = 14f, Windup = 0.55f, Recover = 0.6f,
                Cooldown = 2.4f, Mass = 2.5f, Scale = 0.95f, Coins = 2,
                Body = new Color(0.5f, 0.24f, 0.72f), Accent = new Color(0.25f, 0.1f, 0.38f), Eye = new Color(1f, 0.35f, 0.85f)
            },
        };

        public static EnemyDef Get(EnemyType t)
        {
            int i = (int)t;
            if (i < 0 || i >= all.Length) i = 0;
            return all[i];
        }
    }
}
