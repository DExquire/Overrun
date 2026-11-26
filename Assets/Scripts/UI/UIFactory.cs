using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Overrun.UI
{
    /// <summary>uGUI construction helpers: generated rounded-rect 9-slice sprite, ring, vignette, legacy Text, buttons, fields.</summary>
    public static class UIFactory
    {
        static Font font;
        static Sprite rounded, circle, ring, vignette;

        public static readonly Color PanelColor = new Color(0.07f, 0.06f, 0.11f, 0.8f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.38f);
        public static readonly Color Cream = new Color(1f, 0.95f, 0.88f);
        public static readonly Color Red = new Color(1f, 0.38f, 0.32f);

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        public static Sprite Rounded { get { if (rounded == null) rounded = MakeRounded(64, 18); return rounded; } }
        public static Sprite Circle { get { if (circle == null) circle = MakeRounded(64, 32); return circle; } }
        public static Sprite Ring { get { if (ring == null) ring = MakeRing(128, 0.78f); return ring; } }
        public static Sprite Vignette { get { if (vignette == null) vignette = MakeVignette(128); return vignette; } }

        static Sprite MakeRounded(int size, int radius)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] px = new Color32[size * size];
            float half = size * 0.5f;
            float inner = half - radius;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - inner, 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - inner, 0f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            float b = Mathf.Min(radius, size / 2 - 1);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        static Sprite MakeRing(int size, float innerFrac)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] px = new Color32[size * size];
            float half = size * 0.5f;
            float rIn = half * innerFrac;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float dy = y + 0.5f - half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(half - 1f - d) * Mathf.Clamp01(d - rIn);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static Sprite MakeVignette(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] px = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    float a = Mathf.Pow(Mathf.Clamp01((d - 0.35f) / 0.65f), 1.6f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent, false);
            return (RectTransform)g.transform;
        }

        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        public static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        public static Image Panel(Transform parent, string name, Color c, bool roundedCorners = true)
        {
            RectTransform rt = Rect(parent, name);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            if (roundedCorners)
            {
                img.sprite = Rounded;
                img.type = Image.Type.Sliced;
            }
            return img;
        }

        public static Image SpriteImage(Transform parent, string name, Sprite s, Color c)
        {
            RectTransform rt = Rect(parent, name);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = s;
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        public static Image RadialFill(Transform parent, string name, Color c)
        {
            Image img = SpriteImage(parent, name, Ring, c);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            img.fillAmount = 1f;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, TextAnchor anchor, Color c, FontStyle style = FontStyle.Normal)
        {
            RectTransform rt = Rect(parent, "Text");
            Text t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = c;
            t.fontStyle = style;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            Shadow sh = rt.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.6f);
            sh.effectDistance = new Vector2(2f, -2f);
            return t;
        }

        public static Button Btn(Transform parent, string label, Color c, UnityAction onClick, int fontSize = 30)
        {
            Image img = Panel(parent, "Button_" + label, c);
            img.raycastTarget = true;
            Button b = img.gameObject.AddComponent<Button>();
            ColorBlock cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.selectedColor = Color.white;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            b.colors = cb;
            b.targetGraphic = img;
            if (onClick != null) b.onClick.AddListener(onClick);
            b.onClick.AddListener(ClickSound);
            Text t = Label(img.transform, label, fontSize, TextAnchor.MiddleCenter, Cream, FontStyle.Bold);
            Stretch(t.rectTransform);
            img.gameObject.AddComponent<ButtonHover>();
            return b;
        }

        static void ClickSound()
        {
            Overrun.Audio.AudioManager au = Overrun.Audio.AudioManager.I;
            if (au != null) au.Play2D(au.Click, 0.6f, 1f);
        }

        public static InputField Field(Transform parent, string value, string placeholder)
        {
            Image bg = Panel(parent, "InputField", new Color(1f, 1f, 1f, 0.12f));
            bg.raycastTarget = true;
            InputField f = bg.gameObject.AddComponent<InputField>();
            Text ph = Label(bg.transform, placeholder, 28, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.35f), FontStyle.Italic);
            Stretch(ph.rectTransform, 14f);
            Text txt = Label(bg.transform, "", 28, TextAnchor.MiddleLeft, Color.white);
            Stretch(txt.rectTransform, 14f);
            txt.supportRichText = false;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            f.targetGraphic = bg;
            f.textComponent = txt;
            f.placeholder = ph;
            f.characterLimit = 24;
            f.text = value;
            return f;
        }
    }

    /// <summary>Horizontal bar with optional lagging "damage trail".</summary>
    public class UIBar
    {
        public RectTransform Root;
        public Image Bg, Trail, Fill;
        float trail = 1f;

        public UIBar(Transform parent, string name, Color bg, Color fill, bool withTrail)
        {
            Bg = UIFactory.Panel(parent, name, bg);
            Root = Bg.rectTransform;
            if (withTrail)
            {
                Trail = UIFactory.Panel(Root, "Trail", new Color(1f, 0.85f, 0.5f, 0.9f));
                Anchor(Trail.rectTransform, 1f);
            }
            Fill = UIFactory.Panel(Root, "Fill", fill);
            Anchor(Fill.rectTransform, 1f);
        }

        static void Anchor(RectTransform r, float f)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = new Vector2(Mathf.Clamp01(f), 1f);
            r.pivot = new Vector2(0f, 0.5f);
            r.offsetMin = new Vector2(2f, 2f);
            r.offsetMax = new Vector2(-2f, -2f);
        }

        public void Set(float v, float dt)
        {
            float value = Mathf.Clamp01(v);
            Anchor(Fill.rectTransform, value);
            Fill.enabled = value > 0.01f;
            if (Trail != null)
            {
                trail = trail < value ? value : Mathf.MoveTowards(trail, value, dt * 0.5f);
                Anchor(Trail.rectTransform, trail);
                Trail.enabled = trail > 0.01f;
            }
        }

        public void SetColor(Color c) { Fill.color = c; }
    }
}
