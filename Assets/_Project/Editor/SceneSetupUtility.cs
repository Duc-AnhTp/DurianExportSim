#if UNITY_EDITOR
using System;
using System.IO;
using Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.EditorTools
{
    // Tạo nhanh scene Gameplay.unity chuẩn bị cho build Win64 Mono / WebGL (EventSystem + GameRoot + BuildIndex 0)
    public static class SceneSetupUtility
    {
        public const string ScenePath = "Assets/_Project/Scenes/Gameplay.unity";
        public const string BundledTtfPath = "Assets/_Project/Fonts/NotoSansSC-Regular.ttf";

        [MenuItem("Tools/Mua Vang/Setup Gameplay Scene (BuildIndex 0)")]
        public static void SetupMenu() => CreateOrUpdateGameplayScene();

        public static void RunCli()
        {
            try
            {
                CreateOrUpdateGameplayScene();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.Message);
                EditorApplication.Exit(1);
            }
        }

        public static void CreateOrUpdateGameplayScene()
        {
            string sceneDir = Path.GetDirectoryName(ScenePath);
            if (!Directory.Exists(sceneDir)) Directory.CreateDirectory(sceneDir);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var esGo = new GameObject("EventSystem", typeof(EventSystem));
            var newInputType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (newInputType != null) esGo.AddComponent(newInputType);
            else esGo.AddComponent<StandaloneInputModule>();

            var rootGo = new GameObject("GameRoot");
            var view = rootGo.AddComponent<GoldenSeasonView>();

            var font = AssetDatabase.LoadAssetAtPath<Font>(BundledTtfPath);
            if (font != null)
            {
                var so = new SerializedObject(view);
                var prop = so.FindProperty("bundledFont");
                if (prop != null)
                {
                    prop.objectReferenceValue = font;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            else
            {
                Debug.LogWarning($"SCENE_SETUP_WARN: Chưa tìm thấy {BundledTtfPath}. Cần thêm font tĩnh + OFL.txt trước khi phát hành.");
            }

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"SCENE_SETUP_PASS: Saved {ScenePath} at BuildIndex 0");
        }
    }
}
#endif
