using UnityEngine;
using Overrun.Core;

namespace Overrun.Rendering
{
    /// <summary>Angled top-down follow camera with aim look-ahead, trauma screen shake and hit-stop.</summary>
    public class CameraRig : MonoBehaviour
    {
        public static CameraRig I { get; private set; }

        public Transform Target;
        public Vector3 LookAhead;
        public float Pitch = 55f;
        public float Distance = 24f;

        Camera cam;
        Transform listener;
        Vector3 focus;
        float trauma;
        float orbit;
        static float hitStopUntil;

        public Camera Cam => cam;

        void Awake()
        {
            I = this;
            cam = GetComponent<Camera>();
            GameObject l = new GameObject("AudioListener");
            l.AddComponent<AudioListener>();
            listener = l.transform;
        }

        public void Shake(float amount) { trauma = Mathf.Min(1f, trauma + amount); }

        public static void HitStop(float seconds) { hitStopUntil = Mathf.Max(hitStopUntil, Time.unscaledTime + seconds); }
        public static void ClearHitStop() { hitStopUntil = 0f; }

        public void Snap()
        {
            if (Target != null) focus = Target.position;
        }

        void Update()
        {
            float ts = Time.unscaledTime < hitStopUntil ? 0.05f : 1f;
            if (Time.timeScale != ts) Time.timeScale = ts;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            Quaternion rot;
            Vector3 pos;
            if (Target != null)
            {
                Vector3 goal = Target.position + LookAhead;
                focus = Util.Damp(focus, goal, 7f, dt);
                rot = Quaternion.Euler(Pitch, 0f, 0f);
                pos = focus + Vector3.up * 0.8f - rot * Vector3.forward * Distance;
            }
            else
            {
                orbit += dt * 4f;
                focus = Util.Damp(focus, Vector3.zero, 2f, dt);
                rot = Quaternion.Euler(38f, orbit, 0f);
                pos = focus - rot * Vector3.forward * 42f;
            }

            float s = trauma * trauma;
            if (s > 0.0001f)
            {
                float t = Time.unscaledTime * 28f;
                Vector3 off = new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(1.7f, t) - 0.5f, Mathf.PerlinNoise(t, 5.1f) - 0.5f);
                pos += off * s * 1.4f;
                rot = rot * Quaternion.Euler((Mathf.PerlinNoise(t, 9.2f) - 0.5f) * s * 3f, 0f, (Mathf.PerlinNoise(3.3f, t) - 0.5f) * s * 4f);
            }
            trauma = Mathf.Max(0f, trauma - dt * 1.8f);
            transform.SetPositionAndRotation(pos, rot);

            if (listener != null)
            {
                listener.position = focus + Vector3.up * 6f;
                listener.rotation = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
            }
        }

        public bool ScreenToGround(Vector2 screen, float y, out Vector3 point)
        {
            point = Vector3.zero;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(new Vector3(screen.x, screen.y, 0f));
            Plane pl = new Plane(Vector3.up, new Vector3(0f, y, 0f));
            float enter = 0f;
            if (!pl.Raycast(ray, out enter)) return false;
            point = ray.GetPoint(enter);
            return true;
        }
    }
}
