#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    // Cấu hình AudioImporter cho SFX Kenney CC0 (WebGL-safe: ForceToMono + Vorbis/CompressedInMemory)
    public static class SfxImportUtility
    {
        public const string SfxFolder = "Assets/_Project/Resources/Audio/SFX";

        [MenuItem("Tools/Mua Vang/Configure SFX Audio Import Settings")]
        public static void ConfigureMenu() => ConfigureSfx();

        public static void RunCli()
        {
            try
            {
                ConfigureSfx();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.ToString());
                EditorApplication.Exit(1);
            }
        }

        public static int ConfigureSfx()
        {
            AssetDatabase.Refresh();
            if (!Directory.Exists(SfxFolder)) return 0;

            int count = 0;
            foreach (var raw in Directory.GetFiles(SfxFolder, "*.wav", SearchOption.AllDirectories))
            {
                string path = raw.Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(path) as AudioImporter;
                if (imp == null) continue;

                imp.forceToMono = true;
                imp.loadInBackground = false;
                var settings = imp.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.55f;
                settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                settings.sampleRateOverride = 22050;
                imp.defaultSampleSettings = settings;
                imp.SaveAndReimport();
                count++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"SFX_IMPORT_PASS: {count} clips configured under {SfxFolder}");
            return count;
        }
    }
}
#endif
