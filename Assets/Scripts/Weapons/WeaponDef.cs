using UnityEngine;

namespace Overrun.Weapons
{
    public enum WeaponType : byte { Pistol = 0, Shotgun = 1, Smg = 2, Rifle = 3 }

    /// <summary>Static weapon table. Pellet directions are derived from a seed so host and shooter agree.</summary>
    public class WeaponDef
    {
        public const int Count = 4;

        public WeaponType Type;
        public string Name;
        public float Damage;
        public float FireInterval;
        public int MagSize;
        public int StartReserve;
        public int MaxReserve;
        public float ReloadTime;
        public int Pellets = 1;
        public float Spread;
        public float Range;
        public bool Auto;
        public bool Infinite;
        public float Shake;
        public float Knock;
        public Color TracerColor;
        public float TracerWidth;

        static readonly WeaponDef[] all =
        {
            new WeaponDef
            {
                Type = WeaponType.Pistol, Name = "PISTOL", Damage = 18f, FireInterval = 0.2f, MagSize = 12, StartReserve = 0, MaxReserve = 0,
                ReloadTime = 0.95f, Spread = 1.5f, Range = 40f, Auto = false, Infinite = true, Shake = 0.07f, Knock = 2.5f,
                TracerColor = new Color(1f, 0.88f, 0.5f), TracerWidth = 0.07f
            },
            new WeaponDef
            {
                Type = WeaponType.Shotgun, Name = "SHOTGUN", Damage = 11f, FireInterval = 0.72f, MagSize = 6, StartReserve = 30, MaxReserve = 60,
                ReloadTime = 1.8f, Pellets = 8, Spread = 11f, Range = 17f, Auto = false, Shake = 0.32f, Knock = 2.2f,
                TracerColor = new Color(1f, 0.62f, 0.32f), TracerWidth = 0.06f
            },
            new WeaponDef
            {
                Type = WeaponType.Smg, Name = "SMG", Damage = 10f, FireInterval = 0.075f, MagSize = 32, StartReserve = 160, MaxReserve = 320,
                ReloadTime = 1.4f, Spread = 6f, Range = 32f, Auto = true, Shake = 0.05f, Knock = 1.1f,
                TracerColor = new Color(0.55f, 0.88f, 1f), TracerWidth = 0.05f
            },
            new WeaponDef
            {
                Type = WeaponType.Rifle, Name = "RIFLE", Damage = 60f, FireInterval = 0.32f, MagSize = 10, StartReserve = 50, MaxReserve = 100,
                ReloadTime = 1.7f, Spread = 0.4f, Range = 60f, Auto = false, Shake = 0.2f, Knock = 6f,
                TracerColor = new Color(0.85f, 0.6f, 1f), TracerWidth = 0.12f
            },
        };

        public static WeaponDef Get(WeaponType t)
        {
            int i = (int)t;
            if (i < 0 || i >= all.Length) i = 0;
            return all[i];
        }

        /// <summary>Fills outDirs with this shot's pellet directions (horizontal fan for multi-pellet weapons).</summary>
        public static int PelletDirs(Vector3 dir, WeaponDef d, int seed, Vector3[] outDirs)
        {
            System.Random rng = new System.Random(seed);
            int n = Mathf.Min(d.Pellets, outDirs.Length);
            for (int i = 0; i < n; i++)
            {
                float a = 0f;
                if (n > 1)
                {
                    float t = (i + 0.1f + (float)rng.NextDouble() * 0.8f) / n;
                    a = Mathf.Lerp(-d.Spread, d.Spread, t);
                }
                else a = ((float)rng.NextDouble() * 2f - 1f) * d.Spread;
                outDirs[i] = Quaternion.Euler(0f, a, 0f) * dir;
            }
            return n;
        }
    }

    public class WeaponSlot
    {
        public bool Has;
        public WeaponType Type;
        public int Mag;
        public int Reserve;

        public void Give(WeaponType t)
        {
            WeaponDef d = WeaponDef.Get(t);
            Has = true;
            Type = t;
            Mag = d.MagSize;
            Reserve = d.StartReserve;
        }

        public void Clear()
        {
            Has = false;
            Mag = 0;
            Reserve = 0;
        }
    }
}
