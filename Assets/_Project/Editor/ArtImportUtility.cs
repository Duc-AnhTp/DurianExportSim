#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    // Cấu hình import toàn bộ Assets/_Project/Resources/Art/* thành Sprite (2D and UI), alphaIsTransparency cho PNG, nén hợp lý cho WebGL
    public static class ArtImportUtility
    {
        public const string ArtFolder = "Assets/_Project/Resources/Art";

        [MenuItem("Tools/Mua Vang/Configure Art Sprite Import Settings")]
        public static void ConfigureMenu() => ConfigureArtTextures();

        public static void RunCli()
        {
            try
            {
                ConfigureArtTextures();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.ToString());
                EditorApplication.Exit(1);
            }
        }

        public static int ConfigureArtTextures()
        {
            AssetDatabase.Refresh();
            if (!Directory.Exists(ArtFolder))
            {
                Debug.LogWarning($"ART_IMPORT_WARN: Missing folder {ArtFolder}");
                return 0;
            }

            string[] files = Directory.GetFiles(ArtFolder, "*.*", SearchOption.AllDirectories);
            int configured = 0;
            int total = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
                for (int i = 0; i < files.Length; i++)
                {
                    string file = files[i].Replace('\\', '/');
                    if (file.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)) continue;
                    bool isPng = file.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
                    bool isJpg = file.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase);
                    if (!isPng && !isJpg) continue;

                    total++;
                    var importer = AssetImporter.GetAtPath(file) as TextureImporter;
                    if (importer == null) continue;

                    bool dirty = false;
                    if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; dirty = true; }
                    if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                    if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }
                    if (importer.filterMode != FilterMode.Bilinear) { importer.filterMode = FilterMode.Bilinear; dirty = true; }
                    if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                    if (importer.maxTextureSize != 1024) { importer.maxTextureSize = 1024; dirty = true; }
                    if (importer.textureCompression != TextureImporterCompression.Compressed) { importer.textureCompression = TextureImporterCompression.Compressed; dirty = true; }

                    bool wantAlpha = isPng;
                    if (importer.alphaIsTransparency != wantAlpha) { importer.alphaIsTransparency = wantAlpha; dirty = true; }

                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    if (settings.spriteMeshType != SpriteMeshType.FullRect)
                    {
                        settings.spriteMeshType = SpriteMeshType.FullRect;
                        importer.SetTextureSettings(settings);
                        dirty = true;
                    }

                    if (dirty)
                    {
                        importer.SaveAndReimport();
                        configured++;
                    }
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"ART_IMPORT_PASS: {total} textures verified ({configured} reimported) under {ArtFolder}");
            return total;
        }
    }
}
#endif
