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

            var required = new Dictionary<uint, string>();
            void AddChars(string source, string text)
            {
                string norm = text.Normalize(NormalizationForm.FormC);
                for (int i = 0; i < norm.Length; i++)
                {
                    if (char.IsControl(norm[i])) continue;
                    uint cp = (uint)char.ConvertToUtf32(norm, i);
                    if (!required.ContainsKey(cp)) required[cp] = source;
                    if (char.IsHighSurrogate(norm[i])) i++;
                }
            }

            AddChars("Charset.txt", File.ReadAllText(charsetFile, Encoding.UTF8));

            // Quét thêm trực tiếp loc.txt (3 cột VI/EN/ZH) để chống trượt nếu Charset.txt chưa được xuất lại
            string locFile = Path.Combine(Application.dataPath, "_Project/Resources/loc.txt");
            if (!File.Exists(locFile))
                throw new InvalidOperationException("GLYPH_CHECK_FAIL: Missing Assets/_Project/Resources/loc.txt");
            string locText = File.ReadAllText(locFile, Encoding.UTF8).TrimStart('\uFEFF').Replace("\r\n", "\n");
            foreach (var rawLine in locText.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var cols = line.Split('|');
                if (cols.Length != 4) continue;
                for (int c = 1; c < 4; c++)
                    AddChars($"loc:{cols[0].Trim()}[{c}]", cols[c].Replace("\\n", "\n"));
            }

            var missing = new List<KeyValuePair<uint, string>>();
            foreach (var kv in required)
            {
                var found = TMP_FontAssetUtilities.GetCharacterFromFontAsset(kv.Key, font, true, FontStyles.Normal, FontWeight.Regular, out _);
                if (found == null) missing.Add(kv);
            }

            if (missing.Count > 0)
            {
                var sb = new StringBuilder();
                sb.Append($"GLYPH_CHECK_FAIL: {missing.Count} missing out of {required.Count} codepoints: ");
                for (int i = 0; i < Math.Min(30, missing.Count); i++)
                    sb.Append($"U+{missing[i].Key:X4}({missing[i].Value}) ");
                throw new InvalidOperationException(sb.ToString());
            }

            Debug.Log($"GLYPH_CHECK_PASS: 0 missing out of {required.Count} codepoints (Charset.txt + loc.txt)");
        }
    }
}
#endif
