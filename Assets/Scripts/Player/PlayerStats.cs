using UnityEngine;

namespace Overrun.Player
{
    public enum UpgradeType : byte { Damage = 0, FireRate = 1, MaxHp = 2, MoveSpeed = 3, Reload = 4, ExtraDodge = 5 }

    /// <summary>Per-player upgrade multipliers. Applied locally by the owner and mirrored on the host.</summary>
    public class PlayerStats
    {
        public const int UpgradeCount = 6;

        public float DamageMul = 1f;
        public float FireRateMul = 1f;
        public float MaxHpBonus = 0f;
        public float MoveMul = 1f;
        public float ReloadMul = 1f;
        public int ExtraDodges = 0;
        public int Picks = 0;

        public void Reset()
        {
            DamageMul = 1f;
            FireRateMul = 1f;
            MaxHpBonus = 0f;
            MoveMul = 1f;
            ReloadMul = 1f;
            ExtraDodges = 0;
            Picks = 0;
        }

        public void Apply(UpgradeType u)
        {
            Picks++;
            switch (u)
            {
                case UpgradeType.Damage: DamageMul += 0.2f; break;
                case UpgradeType.FireRate: FireRateMul += 0.15f; break;
                case UpgradeType.MaxHp: MaxHpBonus += 25f; break;
                case UpgradeType.MoveSpeed: MoveMul += 0.1f; break;
                case UpgradeType.Reload: ReloadMul *= 0.75f; break;
                case UpgradeType.ExtraDodge: ExtraDodges = Mathf.Min(ExtraDodges + 1, 3); break;
            }
        }

        public static string Title(UpgradeType u)
        {
            switch (u)
            {
                case UpgradeType.Damage: return "HOLLOW POINTS";
                case UpgradeType.FireRate: return "HAIR TRIGGER";
                case UpgradeType.MaxHp: return "THICK SKIN";
                case UpgradeType.MoveSpeed: return "FAST FEET";
                case UpgradeType.Reload: return "SLEIGHT OF HAND";
                default: return "EXTRA ROLL";
            }
        }

        public static string Icon(UpgradeType u)
        {
            switch (u)
            {
                case UpgradeType.Damage: return "+DMG";
                case UpgradeType.FireRate: return "+RATE";
                case UpgradeType.MaxHp: return "+HP";
                case UpgradeType.MoveSpeed: return "+SPD";
                case UpgradeType.Reload: return "+RLD";
                default: return "+ROLL";
            }
        }

        public static string Desc(UpgradeType u)
        {
            switch (u)
            {
                case UpgradeType.Damage: return "+20% damage with every weapon.";
                case UpgradeType.FireRate: return "+15% fire rate.";
                case UpgradeType.MaxHp: return "+25 max HP (and heal 25).";
                case UpgradeType.MoveSpeed: return "+10% movement speed.";
                case UpgradeType.Reload: return "Reload 25% faster.";
                default: return "One more dodge-roll charge (max 4).";
            }
        }

        public static Color ColorOf(UpgradeType u)
        {
            switch (u)
            {
                case UpgradeType.Damage: return new Color(1f, 0.45f, 0.35f);
                case UpgradeType.FireRate: return new Color(1f, 0.75f, 0.3f);
                case UpgradeType.MaxHp: return new Color(0.45f, 1f, 0.55f);
                case UpgradeType.MoveSpeed: return new Color(0.45f, 0.85f, 1f);
                case UpgradeType.Reload: return new Color(0.8f, 0.6f, 1f);
                default: return new Color(1f, 0.6f, 0.85f);
            }
        }
    }
}
