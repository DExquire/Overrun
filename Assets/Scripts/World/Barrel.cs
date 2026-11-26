using UnityEngine;

namespace Overrun.World
{
    /// <summary>Explosive red barrel. HP lives on the host; explosion is a host event replayed by everyone.</summary>
    public class Barrel : MonoBehaviour
    {
        public const float MaxHp = 30f;

        public int Index;
        public float Hp = MaxHp;
        public bool Exploded;
        public GameObject Visual;
        public Collider Col;

        float wobble;

        public void HostDamage(float dmg, byte attacker)
        {
            if (Exploded) return;
            Hp -= dmg;
            wobble = 1f;
            if (Hp <= 0f && ArenaBuilder.I != null) ArenaBuilder.I.HostExplode(this, attacker);
        }

        public void SetExploded()
        {
            Exploded = true;
            if (Visual != null) Visual.SetActive(false);
            if (Col != null) Col.enabled = false;
        }

        public void Restore()
        {
            Exploded = false;
            Hp = MaxHp;
            if (Visual != null) Visual.SetActive(true);
            if (Col != null) Col.enabled = true;
        }

        void Update()
        {
            if (wobble <= 0f || Visual == null) return;
            wobble = Mathf.MoveTowards(wobble, 0f, Time.deltaTime * 4f);
            Visual.transform.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 50f) * 6f * wobble, 0f, 0f);
        }
    }
}
