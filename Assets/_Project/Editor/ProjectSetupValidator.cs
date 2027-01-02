#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Game.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Game.EditorTools
{
    // Kiểm định cấu hình project Unity 2D URP, packages, font/OFL, asmdef, scene Gameplay trước khi build
    public static class ProjectSetupValidator
    {
        [MenuItem("Tools/Mua Vang/Validate Unity 2D URP Project Setup")]
        public static void ValidateMenu()
        {
            var issues = CollectIssues(allowOpenScene: false);
            if (issues.Count == 0)
            {
                Debug.Log("PROJECT_SETUP_PASS: All Unity 2D URP / Font / Scene checks passed.");
                return;
            }
            throw new InvalidOperationException("PROJECT_SETUP_FAIL:\n- " + string.Join("\n- ", issues));
        }

        public static void RunCli()
        {
            try
            {
                ValidateBeforeBuild(allowOpenScene: true);
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.ToString());
                EditorApplication.Exit(1);
            }
        }

        public static void ValidateBeforeBuild(bool allowOpenScene = false)
        {
            var issues = CollectIssues(allowOpenScene);
            if (issues.Count > 0)
                throw new InvalidOperationException("PROJECT_SETUP_FAIL:\n- " + string.Join("\n- ", issues));
        }

        public static List<string> CollectIssues(bool allowOpenScene = false)
        {
            var issues = new List<string>();
            string repoRoot = Directory.GetParent(Application.dataPath).FullName;

            CheckFile(repoRoot, "ProjectSettings/ProjectVersion.txt", issues);
            CheckFile(repoRoot, "ProjectSettings/ProjectSettings.asset", issues);
            CheckFile(repoRoot, "ProjectSettings/GraphicsSettings.asset", issues);
            CheckFile(repoRoot, "ProjectSettings/EditorBuildSettings.asset", issues);
            CheckFile(repoRoot, "Packages/manifest.json", issues);
            CheckFile(repoRoot, "Packages/packages-lock.json", issues);
            CheckFile(repoRoot, "Assets/_Project/Resources/loc.txt", issues);
            CheckFile(repoRoot, "Assets/_Project/Editor/Charset.txt", issues);
            CheckFile(repoRoot, "Assets/_Project/Fonts/OFL.txt", issues);
            CheckFile(repoRoot, "Assets/_Project/Fonts/NOTO-CJK-LICENSE.txt", issues);
            CheckFile(repoRoot, TmpFontSetupUtility.OutputAssetPath, issues);
            CheckFile(repoRoot, SceneSetupUtility.ScenePath, issues);

            if (File.Exists(Path.Combine(repoRoot, "Assets/_Project/Resources/tmp_charset.txt")))
                issues.Add("Remove legacy Assets/_Project/Resources/tmp_charset.txt so charset is not shipped in Player");

            if (string.IsNullOrEmpty(TmpFontSetupUtility.FindSourceFontPath()))
                issues.Add("Missing static font Assets/_Project/Fonts/NotoSansSC-Regular.ttf or .otf");

            string manifestPath = Path.Combine(repoRoot, "Packages/manifest.json");
            if (File.Exists(manifestPath))
            {
                string manifest = File.ReadAllText(manifestPath);
                if (!manifest.Contains("com.unity.render-pipelines.universal"))
                    issues.Add("Packages/manifest.json missing com.unity.render-pipelines.universal (2D URP)");
                if (!manifest.Contains("com.unity.textmeshpro") && !manifest.Contains("com.unity.ugui"))
                    issues.Add("Packages/manifest.json missing TextMeshPro/uGUI package");
                if (!manifest.Contains("com.unity.test-framework"))
                    issues.Add("Packages/manifest.json missing com.unity.test-framework (required for PlayMode tests)");
            }

            string coreAsmdef = Path.Combine(repoRoot, "Assets/_Project/Scripts/Core/Game.Core.asmdef");
            if (!File.Exists(coreAsmdef) || !File.ReadAllText(coreAsmdef).Contains("\"noEngineReferences\": true"))
                issues.Add("Game.Core.asmdef must keep \"noEngineReferences\": true");

            string uiAsmdef = Path.Combine(repoRoot, "Assets/_Project/Scripts/UI/Game.UI.asmdef");
            if (!File.Exists(uiAsmdef))
            {
                issues.Add("Missing Assets/_Project/Scripts/UI/Game.UI.asmdef");
            }
            else
            {
                string uiText = File.ReadAllText(uiAsmdef);
                foreach (var dep in new[] { "Game.Core", "UnityEngine.UI", "Unity.TextMeshPro" })
                    if (!uiText.Contains($"\"{dep}\""))
                        issues.Add($"Game.UI.asmdef missing reference \"{dep}\"");
            }

            var scenes = EditorBuildSettings.scenes;
            if (scenes == null || scenes.Length == 0 || !scenes[0].enabled || scenes[0].path != SceneSetupUtility.ScenePath)
                issues.Add($"EditorBuildSettings index 0 must be enabled {SceneSetupUtility.ScenePath}");

            string sceneAbs = Path.Combine(repoRoot, SceneSetupUtility.ScenePath);
            if (File.Exists(sceneAbs))
            {
                var activeScene = EditorSceneManager.GetActiveScene();
                if (activeScene.path != SceneSetupUtility.ScenePath && allowOpenScene && (Application.isBatchMode || !activeScene.isDirty))
                    activeScene = EditorSceneManager.OpenScene(SceneSetupUtility.ScenePath, OpenSceneMode.Single);

                if (activeScene.path != SceneSetupUtility.ScenePath)
                {
                    string dirtyNote = activeScene.isDirty && !Application.isBatchMode ? " (save or discard unsaved changes first)" : "";
                    issues.Add($"Open {SceneSetupUtility.ScenePath} before validating scene objects (current: {activeScene.path}){dirtyNote}");
                }
                else
                {
                    if (UnityEngine.Object.FindObjectsByType<DebugGameView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length > 0)
                        issues.Add("DebugGameView must not be attached inside Gameplay.unity");

                    var cams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    if (cams.Length != 1 || !cams[0].CompareTag("MainCamera"))
                        issues.Add("Gameplay.unity must contain exactly 1 Camera tagged MainCamera");

                    var eventSystems = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    if (eventSystems.Length != 1)
                    {
                        issues.Add($"Gameplay.unity must contain exactly 1 EventSystem (found {eventSystems.Length})");
                    }
                    else
                    {
                        var modules = eventSystems[0].GetComponents<BaseInputModule>();
                        if (modules.Length != 1)
                            issues.Add($"Gameplay.unity EventSystem must contain exactly 1 BaseInputModule (found {modules.Length})");
                        else if (!IsExpectedInputModule(modules[0], out string expectedModule))
                            issues.Add($"Gameplay.unity EventSystem module mismatch: found '{modules[0].GetType().Name}', expected {expectedModule}");
                    }

                    var views = UnityEngine.Object.FindObjectsByType<GoldenSeasonView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    if (views.Length != 1)
                    {
                        issues.Add($"Gameplay.unity must contain exactly 1 GoldenSeasonView (found {views.Length})");
                    }
                    else
                    {
                        var so = new SerializedObject(views[0]);
                        var pTmp = so.FindProperty("bundledTmpFont");
                        string tmpPath = pTmp != null && pTmp.objectReferenceValue != null
                            ? AssetDatabase.GetAssetPath(pTmp.objectReferenceValue)
                            : "";
                        if (tmpPath != TmpFontSetupUtility.OutputAssetPath)
                            issues.Add($"GoldenSeasonView.bundledTmpFont must be assigned {TmpFontSetupUtility.OutputAssetPath} in Gameplay.unity (found: '{tmpPath}')");
                    }
                }
            }

            return issues;
        }

        static bool IsExpectedInputModule(BaseInputModule module, out string expectedName)
        {
            string actual = module.GetType().Name;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            expectedName = "InputSystemUIInputModule";
            return actual == expectedName;
#elif ENABLE_LEGACY_INPUT_MANAGER && !ENABLE_INPUT_SYSTEM
            expectedName = "StandaloneInputModule";
            return actual == expectedName;
#else
            expectedName = "InputSystemUIInputModule or StandaloneInputModule";
            return actual == "InputSystemUIInputModule" || actual == "StandaloneInputModule";
#endif
        }

        static void CheckFile(string root, string rel, List<string> issues)
        {
            if (!File.Exists(Path.Combine(root, rel)))
                issues.Add("Missing required file: " + rel);
        }
    }
}
#endif
