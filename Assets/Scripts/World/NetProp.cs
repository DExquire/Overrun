using UnityEngine;
using Overrun.Net;

namespace Overrun.World
{
    /// <summary>
    /// Host-authoritative dynamic prop (loose crate). The host simulates a normal Rigidbody and
    /// broadcasts its pose in PropSnapshot when it moved; clients keep the body kinematic and
    /// interpolate between server-timestamped snapshots at NetManager.RenderTime (no extrapolation,
    /// so a prop that went to sleep stays exactly where the host left it).
    /// </summary>
    public class NetProp : MonoBehaviour
    {
        struct Snap
        {
            public float T;
            public Vector3 P;
            public Quaternion R;
        }

        public int Index;
        public Rigidbody Body;

        // Host: last pose that went out in a snapshot.
        [System.NonSerialized] public Vector3 SentPos;
        [System.NonSerialized] public Quaternion SentRot = Quaternion.identity;

        readonly Snap[] s = new Snap[16];
        int count;

        public bool HasSnapshots => count > 0;

        /// <summary>Clients: kinematic, moved only by snapshots. Host / offline: real physics.</summary>
        public void SetAuthority(bool simulate)
        {
            if (Body == null) return;
            Body.isKinematic = !simulate;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            SentPos = transform.position;
            SentRot = transform.rotation;
            count = 0;
        }

        public Vector3 Pos => Body != null ? Body.position : transform.position;
        public Quaternion Rot => Body != null ? Body.rotation : transform.rotation;

        public bool HostMoved()
        {
            if ((Pos - SentPos).sqrMagnitude > 0.005f * 0.005f) return true;
            return Quaternion.Angle(Rot, SentRot) > 0.5f;
        }

        /// <summary>Client: hard-set the pose (join-time world state) if no snapshot has arrived yet.</summary>
        public void SnapTo(Vector3 p, Quaternion r)
        {
            if (count > 0) return;
            transform.SetPositionAndRotation(p, r);
            if (Body != null)
            {
                Body.position = p;
                Body.rotation = r;
            }
        }

        public void Push(float t, Vector3 p, Quaternion r)
        {
            if (count > 0 && t <= s[count - 1].T) return; // late / duplicate packet
            if (count > 0 && t - s[count - 1].T > 0.25f)
            {
                // Prop was idle (nothing sent): start the motion from rest instead of a long, slow lerp.
                Snap last = s[count - 1];
                last.T = t - 1f / NetManager.EnemyRate;
                Add(last);
            }
            Snap n = new Snap { T = t, P = p, R = r };
            Add(n);
        }

        void Add(Snap n)
        {
            if (count == s.Length)
            {
                System.Array.Copy(s, 1, s, 0, count - 1);
                count--;
            }
            s[count] = n;
            count++;
        }

        bool Sample(float t, out Vector3 p, out Quaternion r)
        {
            p = Vector3.zero;
            r = Quaternion.identity;
            if (count == 0) return false;
            if (count == 1 || t <= s[0].T)
            {
                p = s[0].P;
                r = s[0].R;
                return true;
            }
            if (t >= s[count - 1].T)
            {
                p = s[count - 1].P;
                r = s[count - 1].R;
                return true;
            }
            for (int i = count - 2; i >= 0; i--)
            {
                if (s[i].T <= t)
                {
                    Snap a = s[i];
                    Snap b = s[i + 1];
                    float k = Mathf.Clamp01((t - a.T) / Mathf.Max(1e-5f, b.T - a.T));
                    p = Vector3.Lerp(a.P, b.P, k);
                    r = Quaternion.Slerp(a.R, b.R, k);
                    return true;
                }
            }
            p = s[0].P;
            r = s[0].R;
            return true;
        }

        void FixedUpdate()
        {
            if (Body == null || !Body.isKinematic || count == 0) return;
            NetManager nm = NetManager.I;
            if (nm == null || !nm.IsClient) return;
            Vector3 p = Vector3.zero;
            Quaternion r = Quaternion.identity;
            if (!Sample(nm.RenderTime, out p, out r)) return;
            Body.MovePosition(p);
            Body.MoveRotation(r);
        }
    }
}
