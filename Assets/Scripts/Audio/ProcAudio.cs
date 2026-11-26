using UnityEngine;

namespace Overrun.Audio
{
    /// <summary>Procedural sound bank: every clip is synthesised at startup with AudioClip.Create.</summary>
    public static class ProcAudio
    {
        const int Rate = 22050;
        const float TwoPi = Mathf.PI * 2f;

        static AudioClip Make(string name, float seconds, System.Func<float, float, float> f)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds * Rate));
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                data[i] = Mathf.Clamp(f(t, t / seconds), -1f, 1f);
            }
            AudioClip clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Gunshot: low-passed noise burst + pitch-dropping thump + short crack.</summary>
        public static AudioClip Shot(string name, int seed, float len, float decay, float lp, float thumpHz, float thump, float crack)
        {
            System.Random rng = new System.Random(seed);
            float lpv = 0f;
            return Make(name, len, (t, u) =>
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                lpv += (white - lpv) * lp;
                float env = Mathf.Exp(-t * decay);
                float body = Mathf.Sin(t * TwoPi * thumpHz * (1f - u * 0.6f)) * Mathf.Exp(-t * decay * 0.7f) * thump;
                float c = white * Mathf.Exp(-t * 70f) * crack;
                return (lpv * 2.4f * env + body + c) * 0.85f;
            });
        }

        public static AudioClip Explosion()
        {
            System.Random rng = new System.Random(11);
            float lp = 0f, lp2 = 0f;
            return Make("explosion", 1.8f, (t, u) =>
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp += (white - lp) * 0.08f;
                lp2 += (lp - lp2) * 0.1f;
                float env = Mathf.Exp(-t * 2.6f);
                float rumble = Mathf.Sin(t * TwoPi * (55f - 25f * u)) * Mathf.Exp(-t * 3f);
                float crack = white * Mathf.Exp(-t * 30f);
                return (lp2 * 6f * env + rumble * 0.8f + crack * 0.6f);
            });
        }

        public static AudioClip Hit()
        {
            System.Random rng = new System.Random(12);
            return Make("hit", 0.12f, (t, u) =>
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                float env = Mathf.Exp(-t * 45f);
                return (Mathf.Sin(t * TwoPi * (420f - 250f * u)) * 0.7f + white * 0.35f) * env;
            });
        }

        public static AudioClip EnemyDie()
        {
            System.Random rng = new System.Random(13);
            float lp = 0f;
            return Make("enemydie", 0.45f, (t, u) =>
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp += (white - lp) * 0.2f;
                float f = 320f * Mathf.Pow(0.25f, u);
                float s = Mathf.Sin(t * TwoPi * f + Mathf.Sin(t * TwoPi * 30f) * 2f);
                return (s * 0.6f + lp * 0.8f) * Mathf.Exp(-t * 7f);
            });
        }

        public static AudioClip Coin()
        {
            return Make("coin", 0.35f, (t, u) =>
            {
                float f = t < 0.07f ? 1318.5f : 1975.5f;
                return Mathf.Sin(t * TwoPi * f) * Mathf.Exp(-t * 9f) * 0.45f;
            });
        }

        public static AudioClip Heal()
        {
            return Make("heal", 0.6f, (t, u) =>
            {
                float step = Mathf.Floor(u * 4f);
                float f = 523.25f * Mathf.Pow(1.26f, step);
                return (Mathf.Sin(t * TwoPi * f) * 0.5f + Mathf.Sin(t * TwoPi * f * 2f) * 0.15f) * Mathf.Exp(-(u * 4f - step) * 3f) * (1f - u) * 0.8f;
            });
        }

        public static AudioClip Click(float freq, float decay, string name)
        {
            return Make(name, 0.08f, (t, u) => Mathf.Sin(t * TwoPi * freq) * Mathf.Exp(-t * decay) * 0.6f);
        }

        public static AudioClip Reload()
        {
            System.Random rng = new System.Random(14);
            return Make("reload", 0.3f, (t, u) =>
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                float a = Mathf.Exp(-t * 90f);
                float b = t > 0.16f ? Mathf.Exp(-(t - 0.16f) * 90f) : 0f;
                return (white * 0.5f + Mathf.Sin(t * TwoPi * 1400f) * 0.4f) * (a + b);
            });
        }

        public static AudioClip Whoosh()
        {
            System.Random rng = new System.Random(15);
            float lp = 0f;
            return Make("whoosh", 0.4f, (t, u) =>
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                float k = Mathf.Lerp(0.03f, 0.3f, Mathf.Sin(u * Mathf.PI));
                lp += (white - lp) * k;
                return lp * Mathf.Sin(u * Mathf.PI) * 1.6f;
            });
        }

        public static AudioClip Hurt()
        {
            return Make("hurt", 0.25f, (t, u) =>
            {
                float f = 220f - 120f * u;
                float saw = ((t * f) % 1f) * 2f - 1f;
                return saw * Mathf.Exp(-t * 10f) * 0.5f;
            });
        }

        public static AudioClip Downed()
        {
            return Make("downed", 0.9f, (t, u) =>
            {
                float f = 440f * Mathf.Pow(0.5f, u * 1.3f);
                return (Mathf.Sin(t * TwoPi * f) * 0.5f + Mathf.Sin(t * TwoPi * f * 1.5f) * 0.2f) * (1f - u) * 0.7f;
            });
        }

        public static AudioClip Revive()
        {
            return Make("revive", 0.7f, (t, u) =>
            {
                float f = 392f * Mathf.Pow(2f, u * 1.0f);
                return (Mathf.Sin(t * TwoPi * f) * 0.45f + Mathf.Sin(t * TwoPi * f * 2f) * 0.15f) * Mathf.Sin(u * Mathf.PI) * 0.9f;
            });
        }

        public static AudioClip Horn()
        {
            return Make("horn", 1.3f, (t, u) =>
            {
                float vib = Mathf.Sin(t * TwoPi * 5f) * 1.5f;
                float f = 110f + vib;
                float saw = ((t * f) % 1f) * 2f - 1f;
                float saw2 = ((t * f * 1.5f) % 1f) * 2f - 1f;
                float env = Mathf.Clamp01(t * 8f) * Mathf.Clamp01((1f - u) * 3f);
                return (saw * 0.35f + saw2 * 0.2f) * env;
            });
        }

        public static AudioClip EnemyShoot()
        {
            return Make("enemyshoot", 0.3f, (t, u) =>
            {
                float f = 900f * Mathf.Pow(0.3f, u);
                return Mathf.Sin(t * TwoPi * f) * Mathf.Exp(-t * 9f) * 0.5f;
            });
        }

        public static AudioClip Charge()
        {
            System.Random rng = new System.Random(16);
            float lp = 0f;
            return Make("charge", 0.9f, (t, u) =>
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp += (white - lp) * 0.06f;
                float f = 70f + 90f * u;
                float saw = ((t * f) % 1f) * 2f - 1f;
                return (saw * 0.35f + lp * 2f) * Mathf.Clamp01(u * 4f) * Mathf.Clamp01((1f - u) * 6f);
            });
        }

        public static AudioClip Pickup()
        {
            return Make("pickup", 0.25f, (t, u) =>
            {
                float f = 660f + 660f * u;
                return Mathf.Sin(t * TwoPi * f) * (1f - u) * 0.45f;
            });
        }

        /// <summary>Evening ambience: soft wind + distant crickets. Roughly loop-safe.</summary>
        public static AudioClip Ambient()
        {
            System.Random rng = new System.Random(17);
            float lp = 0f, lp2 = 0f;
            return Make("ambient", 6f, (t, u) =>
            {
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp += (white - lp) * 0.03f;
                lp2 += (lp - lp2) * 0.05f;
                float swell = 0.7f + 0.3f * Mathf.Sin(u * TwoPi);
                float chirpGate = ((t * 14f) % 1f) < 0.3f ? 1f : 0f;
                float group = ((t * 0.5f) % 1f) < 0.35f ? 1f : 0f;
                float cricket = Mathf.Sin(t * TwoPi * 4300f) * chirpGate * group * 0.04f;
                return lp2 * 3.5f * swell + cricket;
            });
        }
    }
}
