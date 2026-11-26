using UnityEngine;
using Overrun.Core;
using Overrun.Weapons;
using Overrun.Rendering;

namespace Overrun.World
{
    public enum PickupType : byte { Coin = 0, Health = 1, Ammo = 2, Weapon = 3 }

    /// <summary>Bobbing, spinning pickup visual. Collection is decided by the host (distance check).</summary>
    public class Pickup : MonoBehaviour
    {
        public ushort Id;
        public PickupType Type;
        public byte Sub;
        public int Value;
        public float SpawnTime;

        Transform spin;
        float phase;

        public float Radius => Type == PickupType.Coin ? 1.9f : 1.4f;
        public float Lifetime => Type == PickupType.Weapon ? 40f : 28f;

        public void Build()
        {
            phase = Random.value * 10f;
            spin = Util.Pivot(transform, "Spin", new Vector3(0f, 0.5f, 0f));
            Color glow = Color.white;
            switch (Type)
            {
                case PickupType.Coin:
                {
                    glow = new Color(1f, 0.8f, 0.25f, 0.5f);
                    Material gold = MatLib.ToonGlow(new Color(1f, 0.78f, 0.25f), new Color(0.45f, 0.3f, 0.05f));
                    float s = Value >= 5 ? 0.55f : 0.38f;
                    GameObject c = Util.Prim(PrimitiveType.Cylinder, spin, Vector3.zero, new Vector3(s, 0.05f, s), gold);
                    c.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    break;
                }
                case PickupType.Health:
                {
                    glow = new Color(0.4f, 1f, 0.5f, 0.45f);
                    Material white = MatLib.Toon(new Color(0.95f, 0.95f, 0.95f), 0.4f);
                    Material red = MatLib.ToonGlow(new Color(0.95f, 0.2f, 0.25f), new Color(0.4f, 0.05f, 0.05f));
                    Util.Prim(PrimitiveType.Cube, spin, Vector3.zero, new Vector3(0.6f, 0.45f, 0.45f), white);
                    Util.Prim(PrimitiveType.Cube, spin, new Vector3(0f, 0f, 0.23f), new Vector3(0.4f, 0.12f, 0.02f), red);
                    Util.Prim(PrimitiveType.Cube, spin, new Vector3(0f, 0f, 0.23f), new Vector3(0.12f, 0.4f, 0.02f), red);
                    Util.Prim(PrimitiveType.Cube, spin, new Vector3(0f, 0f, -0.23f), new Vector3(0.4f, 0.12f, 0.02f), red);
                    Util.Prim(PrimitiveType.Cube, spin, new Vector3(0f, 0f, -0.23f), new Vector3(0.12f, 0.4f, 0.02f), red);
                    break;
                }
                case PickupType.Ammo:
                {
                    glow = new Color(1f, 0.9f, 0.4f, 0.4f);
                    Material olive = MatLib.Toon(new Color(0.38f, 0.42f, 0.22f), 0.4f);
                    Material brass = MatLib.ToonGlow(new Color(1f, 0.75f, 0.3f), new Color(0.35f, 0.22f, 0.05f));
                    Util.Prim(PrimitiveType.Cube, spin, Vector3.zero, new Vector3(0.7f, 0.4f, 0.45f), olive);
                    for (int i = 0; i < 3; i++)
                        Util.Prim(PrimitiveType.Cylinder, spin, new Vector3(-0.18f + i * 0.18f, 0.3f, 0f), new Vector3(0.1f, 0.12f, 0.1f), brass);
                    break;
                }
                default:
                {
                    WeaponDef d = WeaponDef.Get((WeaponType)Sub);
                    glow = new Color(d.TracerColor.r, d.TracerColor.g, d.TracerColor.b, 0.55f);
                    Material dark = MatLib.Toon(new Color(0.16f, 0.16f, 0.2f), 0.5f);
                    Material acc = MatLib.ToonGlow(d.TracerColor, d.TracerColor * 0.6f);
                    Util.Prim(PrimitiveType.Cube, spin, Vector3.zero, new Vector3(0.18f, 0.2f, 0.9f), dark);
                    Util.Prim(PrimitiveType.Cube, spin, new Vector3(0f, -0.14f, -0.15f), new Vector3(0.12f, 0.25f, 0.14f), acc);
                    Util.Prim(PrimitiveType.Cube, spin, new Vector3(0f, 0.05f, 0.5f), new Vector3(0.08f, 0.08f, 0.25f), acc);
                    break;
                }
            }
            GameObject pool = Util.Prim(PrimitiveType.Quad, transform, new Vector3(0f, 0.03f, 0f), Vector3.one * 1.6f, MatLib.Additive(glow, 0f, 1f));
            pool.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Util.NoShadows(pool);
        }

        void Update()
        {
            if (spin == null) return;
            phase += Time.deltaTime;
            spin.localPosition = new Vector3(0f, 0.55f + Mathf.Sin(phase * 3f) * 0.12f, 0f);
            spin.localRotation = Quaternion.Euler(0f, phase * 120f, 0f);
            float life = Time.time - SpawnTime;
            float remaining = Lifetime - life;
            bool blink = remaining < 5f && Mathf.Repeat(life * 6f, 1f) < 0.35f;
            if (spin.gameObject.activeSelf == blink) spin.gameObject.SetActive(!blink);
        }
    }
}
