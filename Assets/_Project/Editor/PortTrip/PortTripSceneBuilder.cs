#if UNITY_EDITOR
using System;
using System.IO;
using Game.PortTrip.Runtime;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Game.EditorTools.PortTrip
{
    public static class PortTripSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/PortTrip.unity";
        public const string MatDir = "Assets/_Project/Materials/PortTrip";
        public const string StdMatPath = MatDir + "/PortTripStd.mat";
        public const string TransMatPath = MatDir + "/PortTripTrans.mat";
        public const string LogoPath = "Assets/_Project/Art/PortTrip/school_logo.png";

        [MenuItem("Tools/Mua Vang Port Trip/Create or Update PortTrip Scene")]
        public static void CreateOrUpdateScene()
        {
            string sceneDir = Path.GetDirectoryName(ScenePath);
            if (!Directory.Exists(sceneDir)) Directory.CreateDirectory(sceneDir);
            if (!Directory.Exists(MatDir)) Directory.CreateDirectory(MatDir);

            // Tạo/lưu 2 Material thật để Unity BuildPipeline LUÔN đóng gói shader Standard & Unlit/Transparent (không bị strip hồng!)
            var stdMat = AssetDatabase.LoadAssetAtPath<Material>(StdMatPath);
            if (stdMat == null)
            {
                var sh = Shader.Find("Standard") ?? Shader.Find("Diffuse");
                stdMat = new Material(sh) { name = "PortTripStd" };
                AssetDatabase.CreateAsset(stdMat, StdMatPath);
            }

            var transMat = AssetDatabase.LoadAssetAtPath<Material>(TransMatPath);
            if (transMat == null)
            {
                var sh = Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default");
                transMat = new Material(sh) { name = "PortTripTrans" };
                AssetDatabase.CreateAsset(transMat, TransMatPath);
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Main Camera + AudioListener
            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.80f, 0.92f, 0.96f);
            cam.fieldOfView = 42f;
            cam.farClipPlane = 450f;
            camGo.transform.position = new Vector3(-40f, 38f, -40f);
            camGo.transform.LookAt(Vector3.zero);

            // Sun Light
            var lightGo = new GameObject("SunLight", typeof(Light));
            var light = lightGo.GetComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1.0f, 0.95f, 0.82f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(48f, -38f, 0f);

            // EventSystem with InputSystemUIInputModule (project activeInputHandler = 1)
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            // PortTripApp root
            var appGo = new GameObject("PortTripRoot");
            var app = appGo.AddComponent<PortTripApp>();
            app.StandardMaterialTemplate = stdMat;
            app.TransparentMaterialTemplate = transMat;

            var bundledFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/MuaVang-SDF.asset");
            if (bundledFont != null) app.PrimaryBundledFont = bundledFont;

            // Configure school logo as crisp Sprite (ONLY referenced by PortTrip.unity, NOT in Resources/)
            if (File.Exists(LogoPath))
            {
                AssetDatabase.ImportAsset(LogoPath, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(LogoPath) as TextureImporter;
                if (importer != null)
                {
                    bool dirty = false;
                    if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; dirty = true; }
                    if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                    if (importer.mipmapEnabled) { importer.mipmapEnabled = false; dirty = true; }
                    if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                    if (importer.maxTextureSize < 512) { importer.maxTextureSize = 512; dirty = true; }
                    if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                    if (dirty) importer.SaveAndReimport();
                }
                var logoSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath);
                app.SchoolLogoSprite = logoSprite;
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"PORT_TRIP_SCENE_PASS: Saved {ScenePath} (stdMat={(stdMat != null)}, transMat={(transMat != null)}, font={(bundledFont != null)}, logo={(app.SchoolLogoSprite != null)})");
        }

        public static void CreateSceneCli()
        {
            try
            {
                CreateOrUpdateScene();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.ToString());
                EditorApplication.Exit(1);
            }
        }
    }
}
#endif
