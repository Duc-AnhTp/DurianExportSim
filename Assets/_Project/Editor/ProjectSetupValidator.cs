#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Game.UI;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    // Kiểm định cấu hình project Unity 2D URP, packages, font/OFL, asmdef, scene Gameplay trước khi build
    public static class ProjectSetupValidator
    {
        [MenuItem("Tools/Mua Vang/Validate Unity 2D URP Project Setup")]
        public static void ValidateMenu()
        {
            var issues = CollectIssues();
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
                ValidateBeforeBuild();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.Message);
                EditorApplication.Exit(1);
            }
        }

        public static void ValidateBeforeBuild()
        {
            var issues = CollectIssues();
            if (issues.Count > 0)
                throw new InvalidOperationException("PROJECT_SETUP_FAIL:\n- " + string.Join("\n- ", issues));
        }

        public static List<string> CollectIssues()
        {
            var issues = new List<string>();
            string repoRoot = Directory.GetParent(Application.dataPath).FullName;

            CheckFile(repoRoot, "ProjectSettings/ProjectVersion.txt", issues);
            CheckFile(repoRoot, "ProjectSettings/ProjectSettings.asset", issues);
            CheckFile(repoRoot, "ProjectSettings/EditorBuildSettings.asset", issues);
            CheckFile(repoRoot, "Packages/manifest.json", issues);
            CheckFile(repoRoot, "Packages/packages-lock.json", issues);
            CheckFile(repoRoot, "Assets/_Project/Resources/loc.txt", issues);
            CheckFile(repoRoot, "Assets/_Project/Editor/Charset.txt", issues);
            CheckFile(repoRoot, "Assets/_Project/Fonts/OFL.txt", issues);
            CheckFile(repoRoot, TmpFontSetupUtility.OutputAssetPath, issues);
            CheckFile(repoRoot, SceneSetupUtility.ScenePath, issues);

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
            }

            string coreAsmdef = Path.Combine(repoRoot, "Assets/_Project/Scripts/Core/Game.Core.asmdef");
            if (!File.Exists(coreAsmdef) || !File.ReadAllText(coreAsmdef).Contains("\"noEngineReferences\": true"))
                issues.Add("Game.Core.asmdef must keep \"noEngineReferences\": true");

            string uiAsmdef = Path.Combine(repoRoot, "Assets/_Project/Scripts/UI/Game.UI.asmdef");
            if (!File.Exists(uiAsmdef))
                issues.Add("Missing Assets/_Project/Scripts/UI/Game.UI.asmdef");

            var scenes = EditorBuildSettings.scenes;
            if (scenes == null || scenes.Length == 0 || !scenes[0].enabled || scenes[0].path != SceneSetupUtility.ScenePath)
                issues.Add($"EditorBuildSettings index 0 must be enabled {SceneSetupUtility.ScenePath}");

            if (UnityEngine.Object.FindObjectsByType<DebugGameView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length > 0)
                issues.Add("DebugGameView must not be attached inside Gameplay.unity");

            if (UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length != 1)
                issues.Add("Gameplay.unity must contain exactly 1 Main Camera");

            return issues;
        }

        static void CheckFile(string root, string rel, List<string> issues)
        {
            if (!File.Exists(Path.Combine(root, rel)))
                issues.Add("Missing required file: " + rel);
        }
    }
}
#endif
