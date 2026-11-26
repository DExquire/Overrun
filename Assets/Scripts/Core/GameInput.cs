using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Overrun.Core
{
    public enum GKey
    {
        W, A, S, D, Space, E, Q, R, Escape, F8, Alpha1, Alpha2, Alpha3, Tab, Return
    }

    /// <summary>
    /// The only place in the project that touches an input backend. Works with the legacy
    /// Input Manager, the Input System package, or "Both" (legacy branch wins).
    /// </summary>
    public static class GameInput
    {
        /// <summary>True while a text field has focus: gameplay keys are suppressed.</summary>
        public static bool UIFocused
        {
            get
            {
                EventSystem es = EventSystem.current;
                if (es == null) return false;
                GameObject sel = es.currentSelectedGameObject;
                if (sel == null) return false;
                InputField f = sel.GetComponent<InputField>();
                return f != null && f.isFocused;
            }
        }

        public static float Axis(GKey neg, GKey pos)
        {
            float v = 0f;
            if (GetKey(neg)) v -= 1f;
            if (GetKey(pos)) v += 1f;
            return v;
        }

        public static Vector2 MoveAxis()
        {
            Vector2 v = new Vector2(Axis(GKey.A, GKey.D), Axis(GKey.S, GKey.W));
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        static bool Blocked(GKey k) => k != GKey.Escape && UIFocused;

#if ENABLE_LEGACY_INPUT_MANAGER
        static KeyCode Map(GKey k)
        {
            switch (k)
            {
                case GKey.W: return KeyCode.W;
                case GKey.A: return KeyCode.A;
                case GKey.S: return KeyCode.S;
                case GKey.D: return KeyCode.D;
                case GKey.Space: return KeyCode.Space;
                case GKey.E: return KeyCode.E;
                case GKey.Q: return KeyCode.Q;
                case GKey.R: return KeyCode.R;
                case GKey.Escape: return KeyCode.Escape;
                case GKey.F8: return KeyCode.F8;
                case GKey.Alpha1: return KeyCode.Alpha1;
                case GKey.Alpha2: return KeyCode.Alpha2;
                case GKey.Alpha3: return KeyCode.Alpha3;
                case GKey.Tab: return KeyCode.Tab;
                case GKey.Return: return KeyCode.Return;
            }
            return KeyCode.None;
        }

        public static bool GetKey(GKey k) => !Blocked(k) && Input.GetKey(Map(k));
        public static bool GetKeyDown(GKey k) => !Blocked(k) && Input.GetKeyDown(Map(k));
        public static bool GetKeyUp(GKey k) => Input.GetKeyUp(Map(k));
        public static bool MouseHeld(int b) => Input.GetMouseButton(b);
        public static bool MouseDown(int b) => Input.GetMouseButtonDown(b);
        public static bool MouseUp(int b) => Input.GetMouseButtonUp(b);
        public static Vector2 MousePosition() { Vector3 m = Input.mousePosition; return new Vector2(m.x, m.y); }
        public static float Scroll() => Input.mouseScrollDelta.y;

#elif ENABLE_INPUT_SYSTEM
        static UnityEngine.InputSystem.Key Map(GKey k)
        {
            switch (k)
            {
                case GKey.W: return UnityEngine.InputSystem.Key.W;
                case GKey.A: return UnityEngine.InputSystem.Key.A;
                case GKey.S: return UnityEngine.InputSystem.Key.S;
                case GKey.D: return UnityEngine.InputSystem.Key.D;
                case GKey.Space: return UnityEngine.InputSystem.Key.Space;
                case GKey.E: return UnityEngine.InputSystem.Key.E;
                case GKey.Q: return UnityEngine.InputSystem.Key.Q;
                case GKey.R: return UnityEngine.InputSystem.Key.R;
                case GKey.Escape: return UnityEngine.InputSystem.Key.Escape;
                case GKey.F8: return UnityEngine.InputSystem.Key.F8;
                case GKey.Alpha1: return UnityEngine.InputSystem.Key.Digit1;
                case GKey.Alpha2: return UnityEngine.InputSystem.Key.Digit2;
                case GKey.Alpha3: return UnityEngine.InputSystem.Key.Digit3;
                case GKey.Tab: return UnityEngine.InputSystem.Key.Tab;
                case GKey.Return: return UnityEngine.InputSystem.Key.Enter;
            }
            return UnityEngine.InputSystem.Key.None;
        }

        static UnityEngine.InputSystem.Controls.KeyControl Ctl(GKey k)
        {
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return null;
            return kb[Map(k)];
        }

        static UnityEngine.InputSystem.Controls.ButtonControl Btn(int b)
        {
            UnityEngine.InputSystem.Mouse m = UnityEngine.InputSystem.Mouse.current;
            if (m == null) return null;
            if (b == 1) return m.rightButton;
            if (b == 2) return m.middleButton;
            return m.leftButton;
        }

        public static bool GetKey(GKey k) { var c = Ctl(k); return c != null && !Blocked(k) && c.isPressed; }
        public static bool GetKeyDown(GKey k) { var c = Ctl(k); return c != null && !Blocked(k) && c.wasPressedThisFrame; }
        public static bool GetKeyUp(GKey k) { var c = Ctl(k); return c != null && c.wasReleasedThisFrame; }
        public static bool MouseHeld(int b) { var c = Btn(b); return c != null && c.isPressed; }
        public static bool MouseDown(int b) { var c = Btn(b); return c != null && c.wasPressedThisFrame; }
        public static bool MouseUp(int b) { var c = Btn(b); return c != null && c.wasReleasedThisFrame; }

        public static Vector2 MousePosition()
        {
            UnityEngine.InputSystem.Mouse m = UnityEngine.InputSystem.Mouse.current;
            return m != null ? m.position.ReadValue() : Vector2.zero;
        }

        public static float Scroll()
        {
            UnityEngine.InputSystem.Mouse m = UnityEngine.InputSystem.Mouse.current;
            return m != null ? Mathf.Clamp(m.scroll.ReadValue().y, -1f, 1f) : 0f;
        }
#else
        public static bool GetKey(GKey k) => false;
        public static bool GetKeyDown(GKey k) => false;
        public static bool GetKeyUp(GKey k) => false;
        public static bool MouseHeld(int b) => false;
        public static bool MouseDown(int b) => false;
        public static bool MouseUp(int b) => false;
        public static Vector2 MousePosition() => Vector2.zero;
        public static float Scroll() => 0f;
#endif
    }
}
