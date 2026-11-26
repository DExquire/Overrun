using System.Collections.Generic;
using UnityEngine;
using Overrun.Core;
using Overrun.Weapons;
using Overrun.Rendering;

namespace Overrun.Player
{
    /// <summary>Stylized primitive human (hat + backpack in player colour) with procedural walk / crawl / roll animation.</summary>
    public class HumanRig : MonoBehaviour
    {
        public Transform Spin, Head, ArmL, ArmR, LegL, LegR, Gun, Muzzle, Grave;

        readonly List<Renderer> renderers = new List<Renderer>();
        MaterialPropertyBlock mpb;
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        Quaternion aimL, aimR;
        Vector3 gunBase;
        GameObject gunBody, gunBarrel, gunMag;
        float flash, phase, kick;

        public void Build(Color color)
        {
            mpb = new MaterialPropertyBlock();
            Color skin = new Color(0.98f, 0.8f, 0.66f);
            Material mShirt = MatLib.Toon(color, 0.35f);
            Material mSkin = MatLib.Toon(skin, 0.3f);
            Material mPants = MatLib.Toon(new Color(0.22f, 0.24f, 0.34f), 0.3f);
            Material mDark = MatLib.Toon(new Color(0.12f, 0.12f, 0.16f), 0.25f);
            Material mHat = MatLib.Toon(Color.Lerp(color, Color.white, 0.3f), 0.4f);
            Material mPack = MatLib.Toon(Color.Lerp(color, Color.black, 0.4f), 0.3f);
            Material mGun = MatLib.Toon(new Color(0.2f, 0.2f, 0.24f), 0.5f);

            Spin = Util.Pivot(transform, "Spin", new Vector3(0f, 0.9f, 0f));
            float o = -0.9f;
            Add(Util.Prim(PrimitiveType.Capsule, Spin, new Vector3(0f, 1.08f + o, 0f), new Vector3(0.56f, 0.4f, 0.4f), mShirt));
            Add(Util.Prim(PrimitiveType.Cylinder, Spin, new Vector3(0f, 0.8f + o, 0f), new Vector3(0.5f, 0.05f, 0.38f), mDark));
            Head = Util.Pivot(Spin, "Head", new Vector3(0f, 1.66f + o, 0.02f));
            Add(Util.Prim(PrimitiveType.Sphere, Head, Vector3.zero, Vector3.one * 0.44f, mSkin));
            Add(Util.Prim(PrimitiveType.Sphere, Head, new Vector3(-0.09f, 0.04f, 0.19f), Vector3.one * 0.07f, mDark));
            Add(Util.Prim(PrimitiveType.Sphere, Head, new Vector3(0.09f, 0.04f, 0.19f), Vector3.one * 0.07f, mDark));
            Add(Util.Prim(PrimitiveType.Cylinder, Head, new Vector3(0f, 0.2f, 0f), new Vector3(0.54f, 0.025f, 0.54f), mHat));
            Add(Util.Prim(PrimitiveType.Cylinder, Head, new Vector3(0f, 0.29f, -0.01f), new Vector3(0.37f, 0.09f, 0.37f), mHat));
            Add(Util.Prim(PrimitiveType.Cylinder, Head, new Vector3(0f, 0.24f, -0.01f), new Vector3(0.38f, 0.025f, 0.38f), mDark));
            Add(Util.Prim(PrimitiveType.Cube, Spin, new Vector3(0f, 1.1f + o, -0.27f), new Vector3(0.42f, 0.46f, 0.2f), mPack));
            Add(Util.Prim(PrimitiveType.Cube, Spin, new Vector3(0f, 1.3f + o, -0.3f), new Vector3(0.44f, 0.12f, 0.22f), mHat));

            Vector3 shL = new Vector3(-0.36f, 1.36f + o, 0f);
            Vector3 shR = new Vector3(0.36f, 1.36f + o, 0f);
            ArmL = Util.Pivot(Spin, "ArmL", shL);
            ArmR = Util.Pivot(Spin, "ArmR", shR);
            Add(Util.Prim(PrimitiveType.Capsule, ArmL, new Vector3(0f, -0.27f, 0f), new Vector3(0.16f, 0.27f, 0.16f), mShirt));
            Add(Util.Prim(PrimitiveType.Sphere, ArmL, new Vector3(0f, -0.55f, 0f), Vector3.one * 0.14f, mSkin));
            Add(Util.Prim(PrimitiveType.Capsule, ArmR, new Vector3(0f, -0.27f, 0f), new Vector3(0.16f, 0.27f, 0.16f), mShirt));
            Add(Util.Prim(PrimitiveType.Sphere, ArmR, new Vector3(0f, -0.55f, 0f), Vector3.one * 0.14f, mSkin));

            LegL = Util.Pivot(Spin, "LegL", new Vector3(-0.14f, 0.7f + o, 0f));
            LegR = Util.Pivot(Spin, "LegR", new Vector3(0.14f, 0.7f + o, 0f));
            Add(Util.Prim(PrimitiveType.Capsule, LegL, new Vector3(0f, -0.33f, 0f), new Vector3(0.2f, 0.33f, 0.2f), mPants));
            Add(Util.Prim(PrimitiveType.Cube, LegL, new Vector3(0f, -0.66f, 0.06f), new Vector3(0.18f, 0.09f, 0.28f), mDark));
            Add(Util.Prim(PrimitiveType.Capsule, LegR, new Vector3(0f, -0.33f, 0f), new Vector3(0.2f, 0.33f, 0.2f), mPants));
            Add(Util.Prim(PrimitiveType.Cube, LegR, new Vector3(0f, -0.66f, 0.06f), new Vector3(0.18f, 0.09f, 0.28f), mDark));

            gunBase = new Vector3(0.08f, 1.12f + o, 0.42f);
            Gun = Util.Pivot(Spin, "Gun", gunBase);
            gunBody = Add(Util.Prim(PrimitiveType.Cube, Gun, new Vector3(0f, 0f, 0.1f), new Vector3(0.1f, 0.13f, 0.32f), mGun));
            gunBarrel = Add(Util.Prim(PrimitiveType.Cube, Gun, new Vector3(0f, 0.02f, 0.3f), new Vector3(0.06f, 0.06f, 0.2f), mDark));
            gunMag = Add(Util.Prim(PrimitiveType.Cube, Gun, new Vector3(0f, -0.12f, 0.04f), new Vector3(0.07f, 0.14f, 0.08f), mDark));
            Muzzle = Util.Pivot(Gun, "Muzzle", new Vector3(0f, 0.02f, 0.42f));

            Vector3 gripR = gunBase + new Vector3(0f, -0.02f, 0f);
            Vector3 gripL = gunBase + new Vector3(0f, 0f, 0.22f);
            aimR = Quaternion.FromToRotation(Vector3.down, (gripR - shR).normalized);
            aimL = Quaternion.FromToRotation(Vector3.down, (gripL - shL).normalized);

            Material stone = MatLib.Toon(new Color(0.55f, 0.55f, 0.6f), 0.3f);
            Grave = Util.Pivot(transform, "Grave", Vector3.zero);
            Util.Prim(PrimitiveType.Cube, Grave, new Vector3(0f, 0.4f, 0f), new Vector3(0.14f, 0.8f, 0.14f), stone);
            Util.Prim(PrimitiveType.Cube, Grave, new Vector3(0f, 0.58f, 0f), new Vector3(0.5f, 0.13f, 0.14f), stone);
            Util.Prim(PrimitiveType.Cylinder, Grave, new Vector3(0f, 0.85f, 0f), new Vector3(0.5f, 0.02f, 0.5f), MatLib.Toon(color, 0.4f));
            Grave.gameObject.SetActive(false);

            SetWeapon(WeaponType.Pistol);
        }

        GameObject Add(GameObject g)
        {
            Renderer r = g.GetComponent<Renderer>();
            if (r != null) renderers.Add(r);
            return g;
        }

        public void SetWeapon(WeaponType t)
        {
            if (gunBody == null) return;
            float len = 0.3f, barrel = 0.12f, h = 0.13f;
            bool mag = true;
            switch (t)
            {
                case WeaponType.Pistol: len = 0.22f; barrel = 0.08f; h = 0.12f; break;
                case WeaponType.Smg: len = 0.34f; barrel = 0.14f; h = 0.14f; break;
                case WeaponType.Shotgun: len = 0.5f; barrel = 0.3f; h = 0.12f; mag = false; break;
                case WeaponType.Rifle: len = 0.55f; barrel = 0.35f; h = 0.11f; break;
            }
            gunBody.transform.localPosition = new Vector3(0f, 0f, len * 0.5f - 0.05f);
            gunBody.transform.localScale = new Vector3(0.1f, h, len);
            gunBarrel.transform.localPosition = new Vector3(0f, 0.02f, len - 0.05f + barrel * 0.5f);
            gunBarrel.transform.localScale = new Vector3(0.06f, 0.06f, barrel);
            gunMag.SetActive(mag);
            Muzzle.localPosition = new Vector3(0f, 0.02f, len - 0.05f + barrel);
        }

        public void Kick() { kick = 1f; }
        public void Flash() { flash = 1f; }

        public void Animate(Vector3 vel, float yaw, bool downed, bool dead, bool dodging, float dodge01, float dt)
        {
            transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (Grave.gameObject.activeSelf != dead) Grave.gameObject.SetActive(dead);
            if (Spin.gameObject.activeSelf == dead) Spin.gameObject.SetActive(!dead);
            if (dead) return;

            Vector3 flat = Util.Flat(vel);
            float speed = flat.magnitude;
            float amt = Mathf.Clamp01(speed / 5.5f);
            phase += dt * (downed ? 3f + speed * 4f : speed * 2.1f);
            float sw = Mathf.Sin(phase) * 38f * amt;
            kick = Mathf.MoveTowards(kick, 0f, dt * 9f);
            float k = 1f - Mathf.Exp(-20f * dt);

            if (dodging)
            {
                Spin.localPosition = new Vector3(0f, 0.55f + Mathf.Sin(dodge01 * Mathf.PI) * 0.2f, 0f);
                Spin.localRotation = Quaternion.Euler(dodge01 * 360f, 0f, 0f);
                LegL.localRotation = Quaternion.Euler(-70f, 0f, 0f);
                LegR.localRotation = Quaternion.Euler(-70f, 0f, 0f);
                ArmL.localRotation = Quaternion.Euler(-40f, 0f, 0f);
                ArmR.localRotation = Quaternion.Euler(-40f, 0f, 0f);
                Gun.localPosition = gunBase;
            }
            else if (downed)
            {
                float crawl = Mathf.Sin(phase) * 35f;
                Spin.localPosition = Vector3.Lerp(Spin.localPosition, new Vector3(0f, 0.3f, 0f), k);
                Spin.localRotation = Quaternion.Slerp(Spin.localRotation, Quaternion.Euler(78f, 0f, 0f), k);
                ArmL.localRotation = Quaternion.Euler(-160f + crawl, 0f, 0f);
                ArmR.localRotation = Quaternion.Euler(-160f - crawl, 0f, 0f);
                LegL.localRotation = Quaternion.Euler(crawl * 0.4f, 0f, 0f);
                LegR.localRotation = Quaternion.Euler(-crawl * 0.4f, 0f, 0f);
                Gun.localPosition = gunBase;
            }
            else
            {
                Vector3 local = Quaternion.Inverse(transform.rotation) * flat;
                float bob = Mathf.Abs(Mathf.Sin(phase)) * 0.06f * amt;
                Spin.localPosition = new Vector3(0f, 0.9f + bob, 0f);
                Quaternion lean = Quaternion.Euler(local.z * 1.4f - kick * 3f, 0f, -local.x * 1.4f);
                Spin.localRotation = Quaternion.Slerp(Spin.localRotation, lean, k);
                LegL.localRotation = Quaternion.Euler(sw, 0f, 0f);
                LegR.localRotation = Quaternion.Euler(-sw, 0f, 0f);
                ArmR.localRotation = aimR * Quaternion.Euler(-kick * 10f, 0f, 0f);
                ArmL.localRotation = aimL;
                Gun.localPosition = gunBase - new Vector3(0f, 0f, kick * 0.08f);
            }

            if (flash > 0f)
            {
                flash = Mathf.MoveTowards(flash, 0f, dt * 6f);
                mpb.SetFloat(FlashId, flash * 0.8f);
                for (int i = 0; i < renderers.Count; i++) if (renderers[i] != null) renderers[i].SetPropertyBlock(mpb);
            }
        }
    }
}
