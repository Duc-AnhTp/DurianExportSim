using UnityEngine;
#if TMP_PRESENT || UNITY_EDITOR || UNITY_STANDALONE || UNITY_WEBGL
using TMPro;
#endif

namespace Game.UI
{
    // Bảng màu Executive Dark Emerald & Durian Gold + WCAG AA contrast helpers + Font đa ngôn ngữ
    public static class UITheme
    {
        public static readonly Color BgDeep       = Hex("#091411");
        public static readonly Color PanelBg      = Hex("#10211C");
        public static readonly Color CardBg       = Hex("#162C25");
        public static readonly Color CardElevated = Hex("#1D3830");
        public static readonly Color BorderSubtle = Hex("#264A3F");
        public static readonly Color Gold         = Hex("#F2B830");
        public static readonly Color GoldDark     = Hex("#B88414");
        public static readonly Color Emerald      = Hex("#2BD980");
        public static readonly Color EmeraldDark  = Hex("#157A48");
        public static readonly Color Cyan         = Hex("#38BDF8");
        public static readonly Color Amber        = Hex("#F59E0B");
        public static readonly Color Crimson      = Hex("#EF4444");
        public static readonly Color CrimsonText  = Hex("#F87171"); // WCAG AA >= 4.5:1 trên CrimsonBg (#3B161A)
        public static readonly Color CrimsonBg    = Hex("#3B161A");
        public static readonly Color TextPrimary  = Hex("#F1F7F4");
        public static readonly Color TextMuted    = Hex("#8FAEA3");
        public static readonly Color TextDark     = Hex("#0A1512");

        static Sprite _rounded;
        static Sprite _circle;
        static Font _font;
        static Font _customFont;
#if TMP_PRESENT || UNITY_EDITOR || UNITY_STANDALONE || UNITY_WEBGL
        static TMP_FontAsset _tmpFont;
        public static void SetTmpFont(TMP_FontAsset font) => _tmpFont = font;
        public static TMP_FontAsset GetTmpFont() => _tmpFont;
#endif

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        // Tỷ lệ tương phản WCAG 2.1 (relative luminance)
        public static float ContrastRatio(Color fg, Color bg)
        {
            float l1 = RelativeLuminance(fg);
            float l2 = RelativeLuminance(bg);
            float light = Mathf.Max(l1, l2);
            float dark = Mathf.Min(l1, l2);
            return (light + 0.05f) / (dark + 0.05f);
        }

        static float RelativeLuminance(Color c)
        {
            float r = Linearize(c.r);
            float g = Linearize(c.g);
            float b = Linearize(c.b);
            return 0.2126f * r + 0.7152f * g + 0.0722f * b;
        }

        static float Linearize(float srgb) =>
            srgb <= 0.04045f ? srgb / 12.92f : Mathf.Pow((srgb + 0.055f) / 1.055f, 2.4f);

        // Cho phép gắn Font đóng gói sẵn (ví dụ NotoSans + CJK) để bảo đảm hiển thị ổn định trên WebGL và mọi OS
        public static void SetCustomFont(Font font)
        {
            _customFont = font;
            if (font != null) _font = font;
        }

        public static Font GetFont()
        {
            if (_customFont != null) return _customFont;
            if (_font != null) return _font;
            string[] candidates =
            {
                "Segoe UI", "Microsoft YaHei", "PingFang SC",
                "Noto Sans CJK SC", "Noto Sans", "Arial Unicode MS", "Arial"
            };
            try { _font = Font.CreateDynamicFontFromOSFont(candidates, 18); }
            catch { _font = null; }
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return _font;
        }

        public static Sprite RoundedSprite()
        {
            if (_rounded != null) return _rounded;
            const int size = 48, r = 14;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(r - x, x - (size - 1 - r)));
                float dy = Mathf.Max(0, Mathf.Max(r - y, y - (size - 1 - r)));
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(r - dist + 0.5f);
                tex.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
            tex.Apply();
            _rounded = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            return _rounded;
        }

        public static Sprite CircleSprite()
        {
            if (_circle != null) return _circle;
            const int size = 32;
            float half = (size - 1) * 0.5f;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(half, half));
                float alpha = Mathf.Clamp01(half - dist + 0.5f);
                tex.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
            tex.Apply();
            _circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _circle;
        }
    }
}
