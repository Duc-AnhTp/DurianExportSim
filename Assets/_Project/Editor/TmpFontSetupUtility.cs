#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Game.EditorTools
{
    // Tạo/cập nhật lặp được Assets/_Project/Fonts/MuaVang-SDF.asset từ font tĩnh NotoSansSC + Editor/Charset.txt
    public static class TmpFontSetupUtility
    {
        public const string OutputAssetPath = "Assets/_Project/Fonts/MuaVang-SDF.asset";
        public static readonly string[] SourceFontCandidates =
        {
            "Assets/_Project/Fonts/NotoSansSC-Regular.ttf",
            "Assets/_Project/Fonts/NotoSansSC-Regular.otf"
        };

        [MenuItem("Tools/Mua Vang/Build Static TMP SDF Asset (from Charset.txt)")]
        public static void BuildMenu() => BuildOrUpdateSdfAsset();

        public static void RunCli()
        {
            try
            {
                BuildOrUpdateSdfAsset();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.ToString());
                EditorApplication.Exit(1);
            }
        }

        public static string FindSourceFontPath()
        {
            for (int i = 0; i < SourceFontCandidates.Length; i++)
                if (File.Exists(SourceFontCandidates[i])) return SourceFontCandidates[i];
            return null;
        }

        public static TMP_FontAsset BuildOrUpdateSdfAsset(int atlasWidth = 2048, int atlasHeight = 2048, int samplingPointSize = 36, int padding = 6)
        {
            // Chạy xuất charset và đọc file 1 lần duy nhất bên ngoài vòng retry kích thước atlas
            LocCharsetExporter.ExportCharset();

            string fontPath = FindSourceFontPath();
            if (string.IsNullOrEmpty(fontPath))
                throw new FileNotFoundException("TMP_SDF_FAIL: Missing static NotoSansSC-Regular (.ttf/.otf) under Assets/_Project/Fonts/.");

            var sourceFont = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (sourceFont == null)
                throw new InvalidOperationException($"TMP_SDF_FAIL: Unity failed to load Font at {fontPath}");

            string charsetFile = Path.Combine(Application.dataPath, "_Project/Editor/Charset.txt");
            string chars = File.ReadAllText(charsetFile, Encoding.UTF8).Normalize(NormalizationForm.FormC);

            var attempts = new (int width, int height)[]
            {
                (atlasWidth, atlasHeight),
                (Math.Max(atlasWidth, 4096), Math.Max(atlasHeight, 2048)),
                (Math.Max(atlasWidth, 4096), Math.Max(atlasHeight, 4096))
            };

            TMP_FontAsset tmpFont = null;
            string missing = null;
            int usedW = atlasWidth, usedH = atlasHeight;
            for (int i = 0; i < attempts.Length; i++)
            {
                if (i > 0 && attempts[i].width == attempts[i - 1].width && attempts[i].height == attempts[i - 1].height)
                    continue;

                usedW = attempts[i].width;
                usedH = attempts[i].height;
                var candidate = TMP_FontAsset.CreateFontAsset(
                    sourceFont,
                    samplingPointSize,
                    padding,
                    GlyphRenderMode.SDFAA,
                    usedW,
                    usedH,
                    AtlasPopulationMode.Dynamic);
                if (candidate == null)
                    throw new InvalidOperationException("TMP_SDF_FAIL: TMP_FontAsset.CreateFontAsset returned null.");

                candidate.TryAddCharacters(chars, out missing);
                if (string.IsNullOrEmpty(missing))
                {
                    tmpFont = candidate;
                    break;
                }

                Debug.LogWarning($"TMP_SDF_WARN: {missing.Length} chars missing in {usedW}x{usedH}; retrying larger atlas if available.");
                UnityEngine.Object.DestroyImmediate(candidate);
            }

            // Fail-closed trước khi chạm hoặc ghi đè asset trên đĩa để không làm hỏng MuaVang-SDF.asset đang có
            if (tmpFont == null)
                throw new InvalidOperationException($"TMP_SDF_FAIL: {missing?.Length ?? 0} chars still missing even at {usedW}x{usedH}. Existing asset left untouched.");

            // Khóa sang Static để Player/WebGL không phụ thuộc OS font lúc runtime
            tmpFont.atlasPopulationMode = AtlasPopulationMode.Static;
            tmpFont.name = "MuaVang-SDF";

            string dir = Path.GetDirectoryName(OutputAssetPath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            // Giữ nguyên GUID .meta khi asset đã tồn tại bằng cách cập nhật tại chỗ thay vì DeleteAsset
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(OutputAssetPath);
            TMP_FontAsset savedAsset;
            if (existing != null)
            {
                var oldSubAssets = AssetDatabase.LoadAllAssetsAtPath(OutputAssetPath);
                for (int i = 0; i < oldSubAssets.Length; i++)
                {
                    var sub = oldSubAssets[i];
                    if (sub == null || sub == existing) continue;
                    AssetDatabase.RemoveObjectFromAsset(sub);
                    UnityEngine.Object.DestroyImmediate(sub, allowDestroyingAssets: true);
                }

                EditorUtility.CopySerialized(tmpFont, existing);
                existing.name = "MuaVang-SDF";
                AttachSubAssets(existing);
                existing.ReadFontAssetDefinition();
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(tmpFont);
                savedAsset = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(tmpFont, OutputAssetPath);
                AttachSubAssets(tmpFont);
                tmpFont.ReadFontAssetDefinition();
                savedAsset = tmpFont;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            savedAsset.ReadFontAssetDefinition();

            GlyphCheck.VerifyOrThrow();
            Debug.Log($"TMP_SDF_PASS: Built static {OutputAssetPath} from {fontPath} ({usedW}x{usedH})");
            return savedAsset;
        }

        static void AttachSubAssets(TMP_FontAsset fontAsset)
        {
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "MuaVang-SDF Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }
            if (fontAsset.atlasTextures != null)
            {
                for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
                {
                    var tex = fontAsset.atlasTextures[i];
                    if (tex == null) continue;
                    tex.name = $"MuaVang-SDF Atlas {i}";
                    AssetDatabase.AddObjectToAsset(tex, fontAsset);
                }
            }
        }
    }
}
#endif
