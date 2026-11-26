using UnityEngine;

namespace Overrun.Net
{
    public struct PoseSnap
    {
        public float T;
        public Vector3 P;
        public float Yaw;
    }

    /// <summary>
    /// Snapshot interpolation buffer keyed by SERVER time. Renderers sample it at
    /// NetManager.RenderTime (= estimated server time - InterpDelay), so two snapshots
    /// normally bracket the sample point even with jitter / a lost packet.
    /// </summary>
    public class PoseBuffer
    {
        readonly PoseSnap[] s = new PoseSnap[32];
        int count;

        public int Count => count;

        public void Clear() { count = 0; }

        public void Add(float t, Vector3 p, float yaw)
        {
            if (count > 0 && t <= s[count - 1].T) return; // late / duplicate packet
            if (count == s.Length)
            {
                System.Array.Copy(s, 1, s, 0, count - 1);
                count--;
            }
            s[count].T = t;
            s[count].P = p;
            s[count].Yaw = yaw;
            count++;
        }

        public bool Sample(float t, out Vector3 p, out float yaw)
        {
            p = Vector3.zero;
            yaw = 0f;
            if (count == 0) return false;
            if (count == 1 || t <= s[0].T)
            {
                p = s[0].P;
                yaw = s[0].Yaw;
                return true;
            }
            if (t >= s[count - 1].T)
            {
                // Short, capped extrapolation when the next snapshot is late.
                PoseSnap a = s[count - 2];
                PoseSnap b = s[count - 1];
                float span = b.T - a.T;
                float ex = Mathf.Min(t - b.T, 0.12f);
                Vector3 vel = span > 1e-4f ? (b.P - a.P) / span : Vector3.zero;
                if (vel.sqrMagnitude > 400f) vel = Vector3.zero;
                p = b.P + vel * ex;
                yaw = b.Yaw;
                return true;
            }
            for (int i = count - 2; i >= 0; i--)
            {
                if (s[i].T <= t)
                {
                    PoseSnap a = s[i];
                    PoseSnap b = s[i + 1];
                    float k = Mathf.Clamp01((t - a.T) / Mathf.Max(1e-5f, b.T - a.T));
                    p = Vector3.LerpUnclamped(a.P, b.P, k);
                    yaw = Mathf.LerpAngle(a.Yaw, b.Yaw, k);
                    return true;
                }
            }
            p = s[0].P;
            yaw = s[0].Yaw;
            return true;
        }
    }
}
