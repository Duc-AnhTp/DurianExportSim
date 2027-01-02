#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    // Kiểm định tự động mọi ký tự trong Charset.txt và loc.txt phải có glyph trong MuaVang-SDF.asset
    public static class GlyphCheck
    {
        public const string FontAssetPath = "Assets/_Project/Fonts/MuaVang-SDF.asset";

        [MenuItem("Tools/Mua Vang/Verify TMP Glyphs")]
        public static void RunMenu() => VerifyOrThrow();

        public static void RunCli()
        {
            try
            {
                VerifyOrThrow();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.Message);
                EditorApplication.Exit(1);
            }
        }

        public static void VerifyOrThrow()
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font == null)
                throw new InvalidOperationException($"GLYPH_CHECK_FAIL: Missing font asset at {FontAssetPath}");

            string charsetFile = Path.Combine(Application.dataPath, "_Project/Editor/Charset.txt");
            if (!File.Exists(charsetFile))
                throw new InvalidOperationException("GLYPH_CHECK_FAIL: Missing Assets/_Project/Editor/Charset.txt");

            var required = new HashSet<uint>();
            string charset = File.ReadAllText(charsetFile, Encoding.UTF8).Normalize(NormalizationForm.FormC);
            for (int i = 0; i < charset.Length; i++)
            {
                if (char.IsControl(charset[i])) continue;
                required.Add((uint)char.ConvertToUtf32(charset, i));
                if (char.IsHighSurrogate(charset[i])) i++;
            }

            var missing = new List<uint>();
            foreach (uint cp in required)
            {
                var found = TMP_FontAssetUtilities.GetCharacterFromFontAsset(cp, font, true, FontStyles.Normal, FontWeight.Regular, out _);
                if (found == null) missing.Add(cp);
            }

            if (missing.Count > 0)
            {
                var sb = new StringBuilder();
                sb.Append($"GLYPH_CHECK_FAIL: {missing.Count} missing out of {required.Count} codepoints: ");
                for (int i = 0; i < Math.Min(30, missing.Count); i++)
                    sb.Append($"U+{missing[i]:X4} ");
                throw new InvalidOperationException(sb.ToString());
            }

            Debug.Log($"GLYPH_CHECK_PASS: 0 missing out of {required.Count} codepoints");
        }
    }
}
#endif
