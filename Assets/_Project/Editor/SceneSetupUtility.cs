#if UNITY_EDITOR
using System;
using System.IO;
using Game.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.EditorTools
{
    // Tạo/cập nhật lặp được scene Gameplay.unity: EventSystem + GameRoot (gán MuaVang-SDF.asset + font fallback) + BuildIndex 0
    public static class SceneSetupUtility
    {
        public const string ScenePath = "Assets/_Project/Scenes/Gameplay.unity";

        [MenuItem("Tools/Mua Vang/Setup Gameplay Scene (SDF + EventSystem + BuildIndex 0)")]
        public static void SetupMenu() => CreateOrUpdateGameplayScene();

        [MenuItem("Tools/Mua Vang/Run Full Editor Setup (SDF + Scene + Verify)")]
        public static void FullSetupMenu()
        {
            TmpFontSetupUtility.BuildOrUpdateSdfAsset();
            CreateOrUpdateGameplayScene();
            ProjectSetupValidator.ValidateBeforeBuild(allowOpenScene: true);
            GlyphCheck.VerifyOrThrow();
            FixtureVerifier.VerifyOrThrow();
            Debug.Log("FULL_EDITOR_SETUP_PASS: SDF + Gameplay.unity + ProjectSetup + GlyphCheck + 10 Fixtures.");
        }

        public static void FullSetupCli()
        {
            try
            {
                FullSetupMenu();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.Message);
                EditorApplication.Exit(1);
            }
        }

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

            var existingCams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (existingCams.Length == 0)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera));
                camGo.tag = "MainCamera";
                var cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = UITheme.BgDeep;
                cam.transform.position = new Vector3(0f, 0f, -10f);
            }

            var esGo = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            var newInputType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (newInputType != null) esGo.AddComponent(newInputType);
            else esGo.AddComponent<StandaloneInputModule>();
#elif ENABLE_LEGACY_INPUT_MANAGER && !ENABLE_INPUT_SYSTEM
            esGo.AddComponent<StandaloneInputModule>();
#else
            var newInputType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (newInputType != null) esGo.AddComponent(newInputType);
            else esGo.AddComponent<StandaloneInputModule>();
#endif

            var rootGo = new GameObject("GameRoot");
            var view = rootGo.AddComponent<GoldenSeasonView>();

            var so = new SerializedObject(view);
            var tmpAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontSetupUtility.OutputAssetPath);
            if (tmpAsset != null)
            {
                var pTmp = so.FindProperty("bundledTmpFont");
                if (pTmp != null) pTmp.objectReferenceValue = tmpAsset;
            }
            else
            {
                Debug.LogWarning($"SCENE_SETUP_WARN: Missing {TmpFontSetupUtility.OutputAssetPath}. Run Tools/Mua Vang/Build Static TMP SDF Asset first.");
            }

            string fontPath = TmpFontSetupUtility.FindSourceFontPath();
            var font = !string.IsNullOrEmpty(fontPath) ? AssetDatabase.LoadAssetAtPath<Font>(fontPath) : null;
            if (font != null)
            {
                var pFont = so.FindProperty("bundledFont");
                if (pFont != null) pFont.objectReferenceValue = font;
            }
            else
            {
                Debug.LogWarning("SCENE_SETUP_WARN: Chưa tìm thấy NotoSansSC-Regular (.ttf/.otf) trong Assets/_Project/Fonts/.");
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"SCENE_SETUP_PASS: Saved {ScenePath} at BuildIndex 0 (TMP={(tmpAsset != null ? "assigned" : "missing")})");
        }
    }
}
#endif
