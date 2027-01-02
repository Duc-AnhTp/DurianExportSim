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
                Debug.LogError(ex.Message);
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
            LocCharsetExporter.ExportCharset();

            string fontPath = FindSourceFontPath();
            if (string.IsNullOrEmpty(fontPath))
                throw new FileNotFoundException("TMP_SDF_FAIL: Missing static NotoSansSC-Regular (.ttf/.otf) under Assets/_Project/Fonts/.");

            var sourceFont = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (sourceFont == null)
                throw new InvalidOperationException($"TMP_SDF_FAIL: Unity failed to load Font at {fontPath}");

            string charsetFile = Path.Combine(Application.dataPath, "_Project/Editor/Charset.txt");
            string chars = File.ReadAllText(charsetFile, Encoding.UTF8).Normalize(NormalizationForm.FormC);

            if (File.Exists(OutputAssetPath))
                AssetDatabase.DeleteAsset(OutputAssetPath);

            var tmpFont = TMP_FontAsset.CreateFontAsset(
                sourceFont,
                samplingPointSize,
                padding,
                GlyphRenderMode.SDFAA,
                atlasWidth,
                atlasHeight,
                AtlasPopulationMode.Dynamic);
            if (tmpFont == null)
                throw new InvalidOperationException("TMP_SDF_FAIL: TMP_FontAsset.CreateFontAsset returned null.");

            tmpFont.TryAddCharacters(chars, out string missing);
            if (!string.IsNullOrEmpty(missing))
            {
                if (atlasWidth < 4096)
                {
                    Debug.LogWarning($"TMP_SDF_WARN: {missing.Length} chars missing in {atlasWidth}x{atlasHeight}; retrying 4096x2048.");
                    UnityEngine.Object.DestroyImmediate(tmpFont);
                    return BuildOrUpdateSdfAsset(4096, 2048, samplingPointSize, padding);
                }
                if (atlasHeight < 4096)
                {
                    Debug.LogWarning($"TMP_SDF_WARN: {missing.Length} chars missing in {atlasWidth}x{atlasHeight}; retrying 4096x4096.");
                    UnityEngine.Object.DestroyImmediate(tmpFont);
                    return BuildOrUpdateSdfAsset(4096, 4096, samplingPointSize, padding);
                }
                Debug.LogWarning($"TMP_SDF_WARN: {missing.Length} chars still missing at {atlasWidth}x{atlasHeight}; GlyphCheck will fail closed.");
            }

            // Khóa sang Static để Player/WebGL không phụ thuộc OS font lúc runtime
            tmpFont.atlasPopulationMode = AtlasPopulationMode.Static;
            tmpFont.name = "MuaVang-SDF";

            string dir = Path.GetDirectoryName(OutputAssetPath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            AssetDatabase.CreateAsset(tmpFont, OutputAssetPath);
            if (tmpFont.material != null)
            {
                tmpFont.material.name = "MuaVang-SDF Material";
                AssetDatabase.AddObjectToAsset(tmpFont.material, tmpFont);
            }
            if (tmpFont.atlasTextures != null)
            {
                for (int i = 0; i < tmpFont.atlasTextures.Length; i++)
                {
                    if (tmpFont.atlasTextures[i] == null) continue;
                    tmpFont.atlasTextures[i].name = $"MuaVang-SDF Atlas {i}";
                    AssetDatabase.AddObjectToAsset(tmpFont.atlasTextures[i], tmpFont);
                }
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            GlyphCheck.VerifyOrThrow();
            Debug.Log($"TMP_SDF_PASS: Built static {OutputAssetPath} from {fontPath} ({atlasWidth}x{atlasHeight})");
            return tmpFont;
        }
    }
}
#endif
