using UnityEngine;
using UnityEngine.UI;

namespace BoxBoxBox
{
    /// <summary>Small helpers to build the HUD in code (rounded panels, rings, text).</summary>
    public static class UIKit
    {
        public static readonly Color Navy = new Color(0.055f, 0.086f, 0.16f, 0.80f);
        public static readonly Color NavySolid = new Color(0.07f, 0.11f, 0.2f, 0.94f);
        public static readonly Color Orange = new Color(0.95f, 0.42f, 0.11f, 1f);
        public static readonly Color Green = new Color(0.25f, 0.82f, 0.45f, 1f);
        public static readonly Color Amber = new Color(0.98f, 0.74f, 0.2f, 1f);
        public static readonly Color Slot = new Color(0.14f, 0.18f, 0.27f, 1f);
        public static readonly Color Grey = new Color(0.55f, 0.59f, 0.66f, 1f);
        public static readonly Color Dim = new Color(0.33f, 0.37f, 0.45f, 1f);
        public static readonly Color White = new Color(0.96f, 0.97f, 1f, 1f);
        public static readonly Color Red = new Color(0.93f, 0.27f, 0.22f, 1f);
        public static readonly Color Ink = new Color(0.02f, 0.04f, 0.08f, 0.9f);

        static Sprite _round, _ring, _dot, _softRing;

        // Domain reload is disabled in this project. A cached Unity object may
        // survive in managed code after Play Mode destroys its native texture.
        static bool Valid(Sprite s) => s && s.texture;
        public static Sprite Rounded => Valid(_round) ? _round : (_round = MakeRounded(64, 14));
        public static Sprite Ring => Valid(_ring) ? _ring : (_ring = MakeRing(256, 0.80f, 1f));
        public static Sprite ThinRing => Valid(_softRing) ? _softRing : (_softRing = MakeRing(256, 0.90f, 1f));
        public static Sprite Dot => Valid(_dot) ? _dot : (_dot = MakeRing(64, 0f, 1f));

        static Sprite _tire, _clock, _wing;
        public static Sprite TireIcon => Valid(_tire) ? _tire : (_tire = Icon((x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            return (r < .95f && r > .62f) || (r < .44f && r > .30f) || r < .13f;
        }));
        public static Sprite ClockIcon => Valid(_clock) ? _clock : (_clock = Icon((x, y) =>
        {
            float cy = y + .1f, r = Mathf.Sqrt(x * x + cy * cy);
            bool ring = r < .86f && r > .68f;
            bool stem = Mathf.Abs(x) < .09f && y > .7f && y < .92f;
            bool knob = Mathf.Abs(x) < .24f && y >= .86f && y < 1f;
            bool hand = Mathf.Abs(x) < .07f && cy > -.05f && cy < .5f;
            bool tick = Mathf.Abs(cy) < .07f && x > -.05f && x < .34f;
            return ring || stem || knob || hand || tick || r < .1f;
        }));
        public static Sprite WingIcon => Valid(_wing) ? _wing : (_wing = Icon((x, y) =>
        {
            bool plane = Mathf.Abs(x) < .86f && y > -.08f && y < .2f;
            bool flap = Mathf.Abs(x) < .78f && y > .28f && y < .42f;
            bool plates = Mathf.Abs(x) > .78f && Mathf.Abs(x) < .96f && Mathf.Abs(y) < .55f;
            bool pylon = Mathf.Abs(Mathf.Abs(x) - .22f) < .06f && y > -.6f && y < 0f;
            return plane || flap || plates || pylon;
        }));

        /// <summary>White icon from a shape test in [-1, 1], 3x3 supersampled.</summary>
        static Sprite Icon(System.Func<float, float, bool> inside, int size = 96)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                            if (inside((x + (sx + .5f) / 3f) / size * 2f - 1f, (y + (sy + .5f) / 3f) / size * 2f - 1f)) hit++;
                    tex.SetPixel(x, y, new Color(1, 1, 1, hit / 9f));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Thick dark edge so white HUD text reads over a bright scene.</summary>
        public static Text Outlined(Text t, float width = 2f)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = Ink;
            o.effectDistance = new Vector2(width, -width);
            var s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, .45f);
            s.effectDistance = new Vector2(1.5f, -3f);
            return t;
        }

        public static Image IconImage(string name, Transform parent, Sprite sprite, Vector2 anchor, Vector2 pivot, Vector2 pos, float size)
        {
            var img = Panel(name, parent, anchor, pivot, pos, new Vector2(size, size), White, sprite);
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            var o = img.gameObject.AddComponent<Outline>();
            o.effectColor = Ink;
            o.effectDistance = new Vector2(2f, -2f);
            return img;
        }

        static Sprite MakeRounded(int size, int radius)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(radius - x - 0.5f, x + 0.5f - (size - radius)));
                    float dy = Mathf.Max(0, Mathf.Max(radius - y - 0.5f, y + 0.5f - (size - radius)));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - d + 0.5f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
        }

        static Sprite MakeRing(int size, float inner, float outer)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                    float a = Mathf.Clamp01((outer - d) * r) * Mathf.Clamp01((d - inner) * r + (inner <= 0 ? 1 : 0));
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Panel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color, Sprite sprite = null)
        {
            var rt = Rect(name, parent, anchor, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite ? sprite : Rounded;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(string name, Transform parent, Font font, int size, Color color, TextAnchor align, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box)
        {
            var rt = Rect(name, parent, anchor, pivot, pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static string FormatTime(float t)
        {
            if (t < 0) t = 0;
            int m = (int)(t / 60f);
            float s = t - m * 60;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return m > 0 ? m + ":" + s.ToString("00.00", inv) : s.ToString("00.00", inv);
        }
    }
}
