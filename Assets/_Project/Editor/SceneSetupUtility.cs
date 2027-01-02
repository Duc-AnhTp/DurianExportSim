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
            ArtImportUtility.ConfigureArtTextures();
            TmpFontSetupUtility.BuildOrUpdateSdfAsset();
            CreateOrUpdateGameplayScene();
            ProjectSetupValidator.ValidateBeforeBuild(allowOpenScene: true);
            GlyphCheck.VerifyOrThrow();
            FixtureVerifier.VerifyOrThrow();
            Debug.Log("FULL_EDITOR_SETUP_PASS: Art + SDF + Gameplay.unity + ProjectSetup + GlyphCheck + 10 Fixtures.");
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
                Debug.LogError(ex.ToString());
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
                Debug.LogError(ex.ToString());
                EditorApplication.Exit(1);
            }
        }

        public static void CreateOrUpdateGameplayScene()
        {
            string sceneDir = Path.GetDirectoryName(ScenePath);
            if (!Directory.Exists(sceneDir)) Directory.CreateDirectory(sceneDir);

            // Idempotent thật sự: mở lại Gameplay.unity nếu đã tồn tại để giữ nguyên các object tùy chỉnh khác
            UnityEngine.SceneManagement.Scene scene;
            if (File.Exists(ScenePath))
            {
                var active = EditorSceneManager.GetActiveScene();
                if (!Application.isBatchMode && active.path != ScenePath && active.isDirty)
                {
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                        throw new InvalidOperationException("SCENE_SETUP_ABORTED: Unsaved changes in current scene.");
                }
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            else
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            // Đảm bảo có Main Camera orthographic (và gắn UniversalAdditionalCameraData nếu dự án đang dùng URP)
            var existingCams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Camera cam;
            if (existingCams.Length == 0)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera));
                cam = camGo.GetComponent<Camera>();
                cam.transform.position = new Vector3(0f, 0f, -10f);
            }
            else
            {
                cam = existingCams[0];
            }
            cam.gameObject.tag = "MainCamera";
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = UITheme.BgDeep;

            var urpCamDataType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpCamDataType != null && cam.GetComponent(urpCamDataType) == null)
                cam.gameObject.AddComponent(urpCamDataType);

            // Đảm bảo EventSystem có đúng InputModule khớp Active Input Handling của project
            var existingEs = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var esGo = existingEs.Length > 0 ? existingEs[0].gameObject : new GameObject("EventSystem", typeof(EventSystem));
            EnsureMatchingInputModule(esGo);

            var existingViews = UnityEngine.Object.FindObjectsByType<GoldenSeasonView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            GoldenSeasonView view = existingViews.Length > 0
                ? existingViews[0]
                : new GameObject("GameRoot").AddComponent<GoldenSeasonView>();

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
            // Ghi chú: trò chơi dùng đúng 1 scene nên EditorBuildSettings chủ ý đặt Gameplay.unity duy nhất tại BuildIndex 0
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"SCENE_SETUP_PASS: Saved {ScenePath} at BuildIndex 0 (TMP={(tmpAsset != null ? "assigned" : "missing")})");
        }

        static void EnsureMatchingInputModule(GameObject esGo)
        {
            var modules = esGo.GetComponents<BaseInputModule>();
            var newInputType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            bool hasValid = false;
            for (int i = 0; i < modules.Length; i++)
            {
                if (newInputType != null && modules[i].GetType() == newInputType) hasValid = true;
                else UnityEngine.Object.DestroyImmediate(modules[i]);
            }
            if (!hasValid)
            {
                if (newInputType != null) esGo.AddComponent(newInputType);
                else throw new InvalidOperationException("SCENE_SETUP_FAIL: InputSystemUIInputModule not found under ENABLE_INPUT_SYSTEM-only mode.");
            }
#elif ENABLE_LEGACY_INPUT_MANAGER && !ENABLE_INPUT_SYSTEM
            bool hasValid = false;
            for (int i = 0; i < modules.Length; i++)
            {
                if (modules[i] is StandaloneInputModule) hasValid = true;
                else UnityEngine.Object.DestroyImmediate(modules[i]);
            }
            if (!hasValid) esGo.AddComponent<StandaloneInputModule>();
#else
            if (modules.Length == 0)
            {
                if (newInputType != null) esGo.AddComponent(newInputType);
                else esGo.AddComponent<StandaloneInputModule>();
            }
#endif
        }
    }
}
#endif
