using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.PortTrip.Runtime
{
    public static class PortTripUiTheme
    {
        // Tropical Export Ledger — warm sunlit cream palette, deep forest ink, high projector contrast
        public static readonly Color CreamPaper = Hex("#FFFBEB");
        public static readonly Color CreamCard = Hex("#F5EDD4");
        public static readonly Color CreamDeep = Hex("#E8DEC0");
        public static readonly Color EmeraldTint = Hex("#DFF2E2");
        public static readonly Color Ink = Hex("#0C3629");
        public static readonly Color InkMuted = Hex("#35564A");
        public static readonly Color Gold = Hex("#F8BB38");
        public static readonly Color GoldDark = Hex("#8A5B06");
        public static readonly Color Emerald = Hex("#096342");
        public static readonly Color Teal = Hex("#0E6B6B");
        public static readonly Color Crimson = Hex("#B43324");
        public static readonly Color CrimsonBg = Hex("#FFE2D1");
        public static readonly Color BorderWarm = Hex("#B89143");
        public static readonly Color BorderSoft = Hex("#7F9B89");
        public static readonly Color Scrim = new Color(0.06f, 0.14f, 0.11f, 0.70f);
        public static readonly Color ScrimSoft = new Color(0.06f, 0.14f, 0.11f, 0.44f);
        public static readonly Color HighlightA = Hex("#B95716");
        public static readonly Color HighlightA60 = Hex("#9E2E24");
        public static readonly Color HighlightB = Hex("#096342");

        static Sprite _cardSprite;
        static Sprite _panelSprite;

        public static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString(h, out var c);
            return c;
        }

        public static Sprite CardSprite()
        {
            if (_cardSprite == null) _cardSprite = Make9Slice(48, 12, 2f);
            return _cardSprite;
        }

        public static Sprite PanelSprite()
        {
            if (_panelSprite == null) _panelSprite = Make9Slice(64, 16, 3f);
            return _panelSprite;
        }

        static Sprite Make9Slice(int size, int r, float border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(r - x, x - (size - 1 - r)));
                float dy = Mathf.Max(0, Mathf.Max(r - y, y - (size - 1 - r)));
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(r - dist + 0.5f);
                float edge = r - dist;
                float shade = 1.0f;
                if (edge < border)
                    shade = y > size * 0.5f ? 1.0f : 0.78f;
                else if (y < 4)
                    shade = 0.88f;
                else if (y > size - 4)
                    shade = 1.0f;
                else
                    shade = 0.96f + (y / (float)size) * 0.04f;
                tex.SetPixel(x, y, new Color(shade, shade, shade, alpha));
            }
            tex.Apply();
            int b = r + 1;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        public static RectTransform Rect(GameObject go, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
            return rt;
        }

        public static void Stretch(GameObject go, float pad = 0f)
        {
            Rect(go, Vector2.zero, Vector2.one, new Vector2(pad, pad), new Vector2(-pad, -pad));
        }

        public static GameObject Panel(Transform parent, string name, Color col, bool bevel = true, bool raycast = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = col;
            img.raycastTarget = raycast;
            if (bevel)
            {
                img.sprite = PanelSprite();
                img.type = Image.Type.Sliced;
            }
            return go;
        }

        public static GameObject Card(Transform parent, string name, Color col, Color borderCol, float borderPx = 2f)
        {
            var outer = new GameObject(name, typeof(RectTransform), typeof(Image));
            outer.transform.SetParent(parent, false);
            var oImg = outer.GetComponent<Image>();
            oImg.color = borderCol;
            oImg.sprite = CardSprite();
            oImg.type = Image.Type.Sliced;
            oImg.raycastTarget = false;

            var inner = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(outer.transform, false);
            Stretch(inner, borderPx);
            var iImg = inner.GetComponent<Image>();
            iImg.color = col;
            iImg.sprite = CardSprite();
            iImg.type = Image.Type.Sliced;
            iImg.raycastTarget = false;
            return outer;
        }

        public static TextMeshProUGUI Label(Transform parent, TMP_FontAsset font, string text, float size, FontStyles style, Color col, TextAlignmentOptions align, bool wrap = true)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.raycastTarget = false;
            t.enableWordWrapping = wrap;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        public static Button MakeButton(Transform parent, TMP_FontAsset font, string name, string label, Color bg, Color fg, float fontSize, Action onClick, bool bold = true)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = bg;
            img.sprite = CardSprite();
            img.type = Image.Type.Sliced;
            img.raycastTarget = true;

            var btn = go.GetComponent<Button>();
            btn.colors = new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = new Color(1.06f, 1.06f, 1.04f, 1f),
                pressedColor = new Color(0.84f, 0.84f, 0.82f, 1f),
                selectedColor = new Color(1.04f, 1.02f, 0.96f, 1f),
                disabledColor = new Color(0.66f, 0.68f, 0.66f, 0.65f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f
            };
            btn.onClick.AddListener(() => onClick?.Invoke());

            var t = Label(go.transform, font, label, fontSize, bold ? FontStyles.Bold : FontStyles.Normal, fg, TextAlignmentOptions.Center, false);
            Stretch(t.gameObject, 6f);
            return btn;
        }

        public static void SetBtnText(Button b, string text)
        {
            if (b == null) return;
            var t = b.GetComponentInChildren<TextMeshProUGUI>(true);
            if (t != null) t.text = text;
        }
    }
}
