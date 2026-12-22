using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MultiArena.UI
{
    /// <summary>Tiny code-only uGUI toolkit so the whole game UI is built at runtime (no scenes/prefabs to author).</summary>
    public static class Ui
    {
        public static readonly Color Bg = new Color(0.05f, 0.06f, 0.12f, 1f);
        public static readonly Color Panel = new Color(0.11f, 0.13f, 0.25f, 1f);
        public static readonly Color PanelLight = new Color(0.18f, 0.21f, 0.38f, 1f);
        public static readonly Color Text = new Color(0.91f, 0.92f, 0.96f, 1f);
        public static readonly Color Muted = new Color(0.55f, 0.58f, 0.72f, 1f);
        public static readonly Color Accent = new Color(1f, 0.70f, 0.28f, 1f);
        public static readonly Color Good = new Color(0.30f, 0.78f, 0.45f, 1f);
        public static readonly Color Bad = new Color(0.90f, 0.30f, 0.32f, 1f);
        public static readonly Color[] Seat =
        {
            new Color(0.90f, 0.28f, 0.28f, 1f), // red
            new Color(0.28f, 0.75f, 0.40f, 1f), // green
            new Color(0.96f, 0.78f, 0.20f, 1f), // yellow
            new Color(0.30f, 0.52f, 0.95f, 1f), // blue
        };

        private static Font _font;
        private static Sprite _circle;
        private static Sprite _triangle, _round, _pill, _heart, _smile, _gradient, _star;

        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (_circle == null) _circle = MakeCircle(64);
                return _circle;
            }
        }

        /// <summary>Triangle with its base on the top edge and its apex at the bottom centre.</summary>
        public static Sprite TriangleDown
        {
            get
            {
                if (_triangle == null) _triangle = MakeTriangle(64);
                return _triangle;
            }
        }

        private static Sprite MakeTriangle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var c = (size - 1) / 2f;
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                var half = c * y / (size - 1f); // y = 0 is the bottom row (apex), y = size-1 the top row (full width)
                for (var x = 0; x < size; x++)
                {
                    var a = Mathf.Clamp01(half - Mathf.Abs(x - c) + 0.5f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        public static Sprite Round => _round != null ? _round : (_round = MakeRounded(64, 16f, 16));
        public static Sprite PillSprite => _pill != null ? _pill : (_pill = MakeRounded(64, 32f, 31));
        public static Sprite Heart => _heart != null ? _heart : (_heart = MakeHeart(64));
        public static Sprite Smile => _smile != null ? _smile : (_smile = MakeSmile());
        public static Sprite Gradient => _gradient != null ? _gradient : (_gradient = MakeGradient());
        public static Sprite Star => _star != null ? _star : (_star = MakeStar(64));

        /// <summary>Rounded rectangle for 9-slice use: corners stay crisp at any size (pixelsPerUnit 100 = 1:1 with the canvas).</summary>
        private static Sprite MakeRounded(int size, float radius, int border)
        {
            var tex = NewTex(size, size);
            var c = (size - 1) / 2f;
            var px = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = Mathf.Max(Mathf.Abs(x - c) - (c - radius), 0f);
                    var dy = Mathf.Max(Mathf.Abs(y - c) - (c - radius), 0f);
                    var d = Mathf.Sqrt(dx * dx + dy * dy) - radius;
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d));
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Texture2D NewTex(int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };

        private static Sprite MakeHeart(int size)
        {
            var tex = NewTex(size, size);
            var px = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var inside = 0;
                    for (var sy = 0; sy < 3; sy++)
                    {
                        for (var sx = 0; sx < 3; sx++)
                        {
                            var u = ((x + (sx + 0.5f) / 3f) / size * 2f - 1f) * 1.25f;
                            var v = ((y + (sy + 0.5f) / 3f) / size * 2f - 1f) * 1.25f + 0.12f;
                            var f = Mathf.Pow(u * u + v * v - 1f, 3f) - u * u * v * v * v;
                            if (f <= 0f) inside++;
                        }
                    }
                    px[y * size + x] = new Color(1f, 1f, 1f, inside / 9f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        private static Sprite MakeStar(int size)
        {
            var tex = NewTex(size, size);
            var px = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var inside = 0;
                    for (var sy = 0; sy < 3; sy++)
                    {
                        for (var sx = 0; sx < 3; sx++)
                        {
                            var u = (x + (sx + 0.5f) / 3f) / size * 2f - 1f;
                            var v = (y + (sy + 0.5f) / 3f) / size * 2f - 1f;
                            var ang = Mathf.Atan2(v, u);
                            var r = Mathf.Sqrt(u * u + v * v);
                            var k = Mathf.Abs(Mathf.Cos(ang * 2.5f - 0.628f)); // 5-point star radius profile
                            if (r <= 0.38f + 0.55f * Mathf.Pow(k, 3f)) inside++;
                        }
                    }
                    px[y * size + x] = new Color(1f, 1f, 1f, inside / 9f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        /// <summary>Lower half of a ring, used as a smile (flip its Y scale for a frown).</summary>
        private static Sprite MakeSmile()
        {
            const int w = 64, h = 32;
            var tex = NewTex(w, h);
            var px = new Color[w * h];
            const float cx = 31.5f, cy = 31.5f, rad = 28f, half = 3f;
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++)
                {
                    var d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                    var a = y <= cy ? Mathf.Clamp01(half - Mathf.Abs(d - rad) + 0.5f) : 0f;
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 64f);
        }

        private static Sprite MakeGradient()
        {
            const int h = 128;
            var tex = NewTex(1, h);
            var px = new Color[h];
            var top = new Color(0.12f, 0.14f, 0.32f, 1f);
            var bottom = new Color(0.03f, 0.04f, 0.09f, 1f);
            for (var y = 0; y < h; y++) px[y] = Color.Lerp(bottom, top, y / (h - 1f));
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 1, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite MakeCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var c = (size - 1) / 2f;
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    var a = Mathf.Clamp01(c + 0.5f - d);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        public static RectTransform Rt(this Component c) => (RectTransform)c.transform;

        public static RectTransform NewRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt, float pad = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(pad, pad);
            rt.offsetMax = new Vector2(-pad, -pad);
        }

        /// <summary>Centre-anchored placement: pos is relative to the parent's centre.</summary>
        public static void At(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        public static void Anchored(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        public static Image Box(Transform parent, string name, Color color)
        {
            var rt = NewRect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Image Dot(Transform parent, Color color, float diameter)
        {
            var img = Box(parent, "Dot", color);
            img.sprite = Circle;
            img.rectTransform.sizeDelta = new Vector2(diameter, diameter);
            img.raycastTarget = false;
            return img;
        }

        public static Image Tri(Transform parent, Color color, float w, float h)
        {
            var img = Box(parent, "Tri", color);
            img.sprite = TriangleDown;
            img.rectTransform.sizeDelta = new Vector2(w, h);
            img.raycastTarget = false;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Normal)
        {
            var rt = NewRect(parent, "Label");
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>Rounded card (9-sliced) with an optional soft drop shadow.</summary>
        public static Image Card(Transform parent, string name, Color color, bool shadow = true)
        {
            var img = Box(parent, name, color);
            img.sprite = Round;
            img.type = Image.Type.Sliced;
            if (shadow) Elevate(img, 0.35f, 6f);
            return img;
        }

        public static Image Pill(Transform parent, string name, Color color)
        {
            var img = Box(parent, name, color);
            img.sprite = PillSprite;
            img.type = Image.Type.Sliced;
            return img;
        }

        public static void Elevate(Graphic g, float alpha = 0.35f, float dist = 5f)
        {
            var sh = g.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, alpha);
            sh.effectDistance = new Vector2(0f, -dist);
        }

        public static Image HeartIcon(Transform parent, Color color, float size)
        {
            var img = Box(parent, "Heart", color);
            img.sprite = Heart;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.raycastTarget = false;
            return img;
        }

        public static void SetAlpha(Graphic g, float a)
        {
            var c = g.color;
            c.a = a;
            g.color = c;
        }

        /// <summary>Top-left anchored placement (x right, y down from the parent's top-left corner).</summary>
        public static void TopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void ApplyButtonColors(Button b)
        {
            var cb = ColorBlock.defaultColorBlock;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(0.90f, 0.90f, 0.90f, 1f);
            cb.pressedColor = new Color(0.74f, 0.74f, 0.74f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.75f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            b.colors = cb;
        }

        public static Button Btn(Transform parent, string text, Color color, Action onClick, int fontSize = 24)
        {
            var img = Box(parent, "Button:" + text, color);
            img.sprite = Round;
            img.type = Image.Type.Sliced;
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            ApplyButtonColors(b);
            var label = Label(img.transform, text, fontSize, Color.white);
            Stretch(label.Rt(), 4);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        public static void SetButtonText(Button b, string text)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.text = text;
        }

        public static InputField Input(Transform parent, string initial, string placeholder, int fontSize = 24)
        {
            var bg = Box(parent, "Input", new Color(1f, 1f, 1f, 0.09f));
            bg.sprite = Round;
            bg.type = Image.Type.Sliced;
            var field = bg.gameObject.AddComponent<InputField>();
            field.targetGraphic = bg;
            var text = Label(bg.transform, "", fontSize, Color.white, TextAnchor.MiddleLeft);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = true;
            Stretch(text.Rt(), 10);
            var ph = Label(bg.transform, placeholder, fontSize, new Color(1f, 1f, 1f, 0.35f), TextAnchor.MiddleLeft, FontStyle.Italic);
            Stretch(ph.Rt(), 10);
            field.textComponent = text;
            field.placeholder = ph;
            field.text = initial ?? "";
            return field;
        }

        /// <summary>Adds EventTrigger callbacks for hold-to-press controls.</summary>
        public static void Hold(GameObject go, Action down, Action up)
        {
            var trigger = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
            Add(trigger, EventTriggerType.PointerDown, _ => down());
            Add(trigger, EventTriggerType.PointerUp, _ => up());
            Add(trigger, EventTriggerType.PointerExit, _ => up());
        }

        public static void Pointer(GameObject go, Action<PointerEventData> onDownOrDrag)
        {
            var trigger = go.GetComponent<EventTrigger>() ?? go.AddComponent<EventTrigger>();
            Add(trigger, EventTriggerType.PointerDown, e => onDownOrDrag((PointerEventData)e));
            Add(trigger, EventTriggerType.Drag, e => onDownOrDrag((PointerEventData)e));
        }

        private static void Add(EventTrigger trigger, EventTriggerType type, Action<BaseEventData> cb)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(e => cb(e));
            trigger.triggers.Add(entry);
        }

        public static VerticalLayoutGroup VBox(Transform parent, float spacing, int padding)
        {
            var v = parent.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static void Height(GameObject go, float h)
        {
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            le.minHeight = h;
        }

        public static void Clear(Transform t)
        {
            for (var i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.Destroy(t.GetChild(i).gameObject);
        }

        public static Color Dim(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
    }
}
