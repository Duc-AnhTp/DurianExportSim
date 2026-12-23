using UnityEngine;
#if TMP_PRESENT || UNITY_EDITOR || UNITY_STANDALONE || UNITY_WEBGL
using TMPro;
#endif

namespace Game.UI
{
    // Bảng màu Executive Dark Emerald & Durian Gold + WCAG AA contrast helpers + Font đa ngôn ngữ
    public static class UITheme
    {
        // Tropical Export Ledger palette: deep forest-emerald depth + warm brass/cream accents (WCAG AA >= 4.5:1)
        public static readonly Color BgDeep       = Hex("#0A1512");
        public static readonly Color PanelBg      = Hex("#12241E");
        public static readonly Color CardBg       = Hex("#183028");
        public static readonly Color CardElevated = Hex("#203E34");
        public static readonly Color BorderSubtle = Hex("#4B6E5C"); // warm muted sage-brass edge >= 3:1
        public static readonly Color BorderBevel  = Hex("#6B7D58"); // warm brass bevel accent
        public static readonly Color BorderWarm   = Hex("#C99E4E"); // warm brass-gold rim for StartCard & ledger highlights
        public static readonly Color Gold         = Hex("#F2B830");
        public static readonly Color GoldDark     = Hex("#B88414");
        public static readonly Color Cream        = Hex("#F4ECD8");
        public static readonly Color Emerald      = Hex("#2BD980");
        public static readonly Color EmeraldDark  = Hex("#157A48");
        public static readonly Color PracticeTeal = Hex("#1F625E");
        public static readonly Color Cyan         = Hex("#38BDF8");
        public static readonly Color Amber        = Hex("#F59E0B");
        public static readonly Color Coral        = Hex("#F2734D");
        public static readonly Color Mint         = Hex("#33CCA6");
        public static readonly Color Crimson      = Hex("#EF4444");
        public static readonly Color CrimsonText  = Hex("#F87171"); // WCAG AA >= 4.5:1 trên CrimsonBg (#3B161A)
        public static readonly Color CrimsonBg    = Hex("#3B161A");
        public static readonly Color RowLossBg    = Hex("#80292E");
        public static readonly Color PracticeFieldBg      = Hex("#0C1B17");
        public static readonly Color ReplayFieldBorder    = Hex("#A9863D");
        public static readonly Color ReplayTextCream      = Hex("#F5EBD6");
        public static readonly Color GlossaryInactiveText = Hex("#BFD4CC");
        public static readonly Color StartGoalText        = Hex("#C6DDD3");
        public static readonly Color HelpLetterboxBg      = Hex("#0A1D19");
        public static readonly Color ScrimModal   = new Color(0.03f, 0.07f, 0.05f, 0.88f);
        public static readonly Color ScrimEnd     = new Color(0.03f, 0.07f, 0.05f, 0.92f);
        public static readonly Color ScrimStart   = new Color(0.03f, 0.08f, 0.06f, 0.62f);
        public static readonly Color ScrimSub     = new Color(0.01f, 0.03f, 0.02f, 0.86f);
        public static readonly Color TooltipBg    = new Color(0.05f, 0.11f, 0.08f, 0.96f);
        public static readonly Color PillDarkBg   = new Color(0.04f, 0.09f, 0.07f, 0.92f);
        public static readonly Color LaneBg       = new Color(0.05f, 0.10f, 0.09f, 0.90f);
        public static readonly Color SlotEmpty    = new Color(0.10f, 0.19f, 0.16f, 0.65f);
        public static readonly Color SlotActive   = new Color(0.14f, 0.28f, 0.23f, 0.92f);
        public static readonly Color SlotLocked   = new Color(0.06f, 0.10f, 0.09f, 0.45f);
        public static readonly Color SeaWater     = new Color(0.08f, 0.45f, 0.48f, 1f);
        public static readonly Color TextPrimary  = Hex("#F6F4EC"); // warm cream-white for ledger feel
        public static readonly Color TextMuted    = Hex("#A6C0B2");
        public static readonly Color TextDark     = Hex("#0A1512");
        public static readonly Color ToggleWell   = Hex("#1D3830");

        static Sprite _rounded;
        static Sprite _panelFrame;
        static Sprite _cardRecessed;
        static Sprite _cardElevated;
        static Sprite _stampFrame;
        static Sprite _square;
        static Sprite _ledgerPattern;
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

        // 9-slice Tropical Export Ledger: khung lớn có viền nổi + highlight mép trên 1px + mép dưới tối
        public static Sprite PanelFrameSprite()
        {
            if (_panelFrame != null) return _panelFrame;
            _panelFrame = CreateBevel9Slice(64, 14, 2f, topHi: 1.24f, botShade: 0.72f, borderBright: 1.38f, innerBase: 1.0f);
            return _panelFrame;
        }

        // 9-slice thẻ chìm (recessed well / chart / ledger box)
        public static Sprite CardRecessedSprite()
        {
            if (_cardRecessed != null) return _cardRecessed;
            _cardRecessed = CreateBevel9Slice(48, 12, 1.5f, topHi: 0.76f, botShade: 1.18f, borderBright: 1.25f, innerBase: 0.96f);
            return _cardRecessed;
        }

        // 9-slice thẻ nổi (elevated card / accordion header / interactive chip)
        public static Sprite CardElevatedSprite()
        {
            if (_cardElevated != null) return _cardElevated;
            _cardElevated = CreateBevel9Slice(48, 12, 1.5f, topHi: 1.20f, botShade: 0.80f, borderBright: 1.30f, innerBase: 1.02f);
            return _cardElevated;
        }

        // 9-slice viền kép dấu mộc hải quan (OutcomeStamp)
        public static Sprite StampFrameSprite()
        {
            if (_stampFrame != null) return _stampFrame;
            const int size = 48, r = 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, Mathf.Max(r - x, x - (size - 1 - r)));
                float dy = Mathf.Max(0, Mathf.Max(r - y, y - (size - 1 - r)));
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(r - dist + 0.5f);
                float edge = r - dist;
                float shade = (edge < 3.0f || (edge > 5.0f && edge < 6.8f)) ? 1.0f : 0.08f;
                tex.SetPixel(x, y, new Color(shade, shade, shade, alpha * (edge < 3.0f || (edge > 5.0f && edge < 6.8f) ? 1f : 0.85f)));
            }
            tex.Apply();
            _stampFrame = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r + 2, r + 2, r + 2, r + 2));
            return _stampFrame;
        }

        public static Sprite SquareSprite()
        {
            if (_square != null) return _square;
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var px = new Color[16];
            for (int i = 0; i < 16; i++) px[i] = Color.white;
            tex.SetPixels(px);
            tex.Apply();
            _square = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
            return _square;
        }

        // Họa tiết lưới sổ cái nhiệt đới siêu nhẹ (128x128 tileable, alpha 4–6%) phá nền phẳng
        public static Sprite LedgerPatternSprite()
        {
            if (_ledgerPattern != null) return _ledgerPattern;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat
            };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool grid = (x % 32 == 0) || (y % 32 == 0);
                bool diag = ((x + y) % 64 == 0);
                float a = grid ? 0.055f : (diag ? 0.03f : 0f);
                // Soft organic dot at intersections
                if (x % 32 == 0 && y % 32 == 0) a = 0.085f;
                tex.SetPixel(x, y, new Color(0.55f, 0.85f, 0.72f, a));
            }
            tex.Apply();
            _ledgerPattern = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return _ledgerPattern;
        }

        static Sprite CreateBevel9Slice(int size, int r, float borderW, float topHi, float botShade, float borderBright, float innerBase)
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
                float lum = innerBase;
                if (edge < borderW)
                {
                    lum = (y > size * 0.65f) ? borderBright * 1.05f : (y < size * 0.35f ? botShade : borderBright * 0.92f);
                }
                else if (y >= size - 4) lum = topHi;
                else if (y <= 3) lum = botShade;
                else lum = innerBase + ((y / (float)size) - 0.5f) * 0.06f;

                lum = Mathf.Clamp01(lum);
                tex.SetPixel(x, y, new Color(lum, lum, lum, alpha));
            }
            tex.Apply();
            int b = r + 1;
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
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
