using UnityEngine;
using Overrun.Weapons;

namespace Overrun.Audio
{
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager I { get; private set; }

        public AudioClip ShotPistol, ShotSmg, ShotShotgun, ShotRifle;
        public AudioClip Explosion, Hit, EnemyDie, Coin, Heal, Reload, ReloadDone, Dodge, Hurt, Downed, Revive, Horn;
        public AudioClip Click, EnemyShoot, Charge, Empty, Pickup, Ambient;

        readonly AudioSource[] pool2D = new AudioSource[8];
        readonly AudioSource[] pool3D = new AudioSource[24];
        int i2, i3;
        AudioSource ambientSrc;

        void Awake()
        {
            I = this;
            ShotPistol = ProcAudio.Shot("pistol", 1, 0.25f, 22f, 0.35f, 160f, 0.6f, 0.5f);
            ShotSmg = ProcAudio.Shot("smg", 2, 0.16f, 32f, 0.45f, 200f, 0.45f, 0.45f);
            ShotShotgun = ProcAudio.Shot("shotgun", 3, 0.5f, 9f, 0.2f, 90f, 0.9f, 0.6f);
            ShotRifle = ProcAudio.Shot("rifle", 4, 0.45f, 12f, 0.3f, 120f, 0.8f, 0.9f);
            Explosion = ProcAudio.Explosion();
            Hit = ProcAudio.Hit();
            EnemyDie = ProcAudio.EnemyDie();
            Coin = ProcAudio.Coin();
            Heal = ProcAudio.Heal();
            Reload = ProcAudio.Reload();
            ReloadDone = ProcAudio.Click(900f, 60f, "reloaddone");
            Dodge = ProcAudio.Whoosh();
            Hurt = ProcAudio.Hurt();
            Downed = ProcAudio.Downed();
            Revive = ProcAudio.Revive();
            Horn = ProcAudio.Horn();
            Click = ProcAudio.Click(1800f, 80f, "click");
            EnemyShoot = ProcAudio.EnemyShoot();
            Charge = ProcAudio.Charge();
            Empty = ProcAudio.Click(2600f, 140f, "empty");
            Pickup = ProcAudio.Pickup();
            Ambient = ProcAudio.Ambient();

            ambientSrc = gameObject.AddComponent<AudioSource>();
            ambientSrc.clip = Ambient;
            ambientSrc.loop = true;
            ambientSrc.volume = 0.35f;
            ambientSrc.spatialBlend = 0f;
            ambientSrc.Play();

            for (int i = 0; i < pool2D.Length; i++)
            {
                pool2D[i] = gameObject.AddComponent<AudioSource>();
                pool2D[i].playOnAwake = false;
                pool2D[i].spatialBlend = 0f;
            }
            for (int i = 0; i < pool3D.Length; i++)
            {
                GameObject g = new GameObject("Sfx3D_" + i);
                g.transform.SetParent(transform, false);
                AudioSource s = g.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0.75f;
                s.minDistance = 8f;
                s.maxDistance = 60f;
                s.rolloffMode = AudioRolloffMode.Linear;
                pool3D[i] = s;
            }
        }

        public AudioClip ShotClip(WeaponType t)
        {
            switch (t)
            {
                case WeaponType.Smg: return ShotSmg;
                case WeaponType.Shotgun: return ShotShotgun;
                case WeaponType.Rifle: return ShotRifle;
                default: return ShotPistol;
            }
        }

        public void Play2D(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;
            AudioSource s = pool2D[i2];
            i2 = (i2 + 1) % pool2D.Length;
            s.pitch = pitch;
            s.PlayOneShot(clip, volume);
        }

        public void PlayAt(AudioClip clip, Vector3 pos, float volume = 1f, float pitch = 1f)
        {
            if (clip == null) return;
            AudioSource s = pool3D[i3];
            i3 = (i3 + 1) % pool3D.Length;
            s.transform.position = pos;
            s.pitch = pitch;
            s.clip = clip;
            s.volume = volume;
            s.Play();
        }
    }
}
