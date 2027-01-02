using System;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// Cung cấp font TMP hiển thị ĐẦY ĐỦ cả Giản thể ZH lẫn Tiếng Việt trên Windows mà
    /// KHÔNG sửa MuaVang-SDF.asset cũ và KHÔNG đóng gói font Windows bản quyền vào ZIP.
    /// </summary>
    public static class PortTripFontProvider
    {
        static TMP_FontAsset _combinedFont;
        static Font _osFallbackFont;

        public static TMP_FontAsset GetR7EmbeddedFont(TMP_FontAsset r7Sdf)
        {
            if (r7Sdf != null) return r7Sdf;
            return GetUiFont(null);
        }

        public static TMP_FontAsset GetUiFont(TMP_FontAsset optionalPrimary)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return optionalPrimary;
#else
            if (_combinedFont != null) return _combinedFont;

            TMP_FontAsset osDyn = TryCreateOsDynamicFontAsset();
            if (osDyn != null)
            {
                if (optionalPrimary != null)
                {
                    _combinedFont = UnityEngine.Object.Instantiate(optionalPrimary);
                    _combinedFont.name = "PortTrip-PrimaryWithOsFallback";
                    if (_combinedFont.fallbackFontAssetTable == null)
                        _combinedFont.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset>();
                    _combinedFont.fallbackFontAssetTable.Add(osDyn);
                    return _combinedFont;
                }
                _combinedFont = osDyn;
                return _combinedFont;
            }

            _combinedFont = optionalPrimary;
            return _combinedFont;
#endif
        }

        public static Font GetLegacyFallbackFont()
        {
            if (_osFallbackFont != null) return _osFallbackFont;
            string[] candidates = { "Microsoft YaHei", "DengXian", "SimHei", "Segoe UI", "Arial" };
            try { _osFallbackFont = Font.CreateDynamicFontFromOSFont(candidates, 24); }
            catch { _osFallbackFont = null; }
            if (_osFallbackFont == null)
                _osFallbackFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return _osFallbackFont;
        }

        static TMP_FontAsset TryCreateOsDynamicFontAsset()
        {
            // Method 1: Load Windows system Font via direct file path (Unity 2022.3 + TMP 3.0.9 API)
            string[] winPaths =
            {
                @"C:\Windows\Fonts\msyh.ttc",
                @"C:\Windows\Fonts\simhei.ttf",
                @"C:\Windows\Fonts\Deng.ttf",
                @"C:\Windows\Fonts\segoeui.ttf"
            };

            foreach (var p in winPaths)
            {
                if (!File.Exists(p)) continue;
                try
                {
                    var font = new Font(p);
                    var asset = TMP_FontAsset.CreateFontAsset(
                        font,
                        36,
                        6,
                        GlyphRenderMode.SDFAA,
                        1024,
                        1024,
                        AtlasPopulationMode.Dynamic,
                        true);
                    if (asset != null)
                    {
                        asset.name = "PortTrip-OsDynamicFallback";
                        if (p.IndexOf("msyh", StringComparison.OrdinalIgnoreCase) >= 0 && File.Exists(@"C:\Windows\Fonts\segoeui.ttf"))
                        {
                            try
                            {
                                var viFont = new Font(@"C:\Windows\Fonts\segoeui.ttf");
                                var vi = TMP_FontAsset.CreateFontAsset(viFont, 36, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                                if (vi != null)
                                {
                                    vi.name = "PortTrip-ViOsFallback";
                                    asset.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { vi };
                                }
                            }
                            catch { }
                        }
                        return asset;
                    }
                }
                catch { }
            }

            // Method 2: Unity CreateDynamicFontFromOSFont fallback
            try
            {
                var font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "Segoe UI", "SimHei", "Arial" }, 36);
                if (font != null)
                {
                    var asset = TMP_FontAsset.CreateFontAsset(font, 36, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                    if (asset != null)
                    {
                        asset.name = "PortTrip-OsFontFallback";
                        return asset;
                    }
                }
            }
            catch { }

            return null;
        }
    }
}
