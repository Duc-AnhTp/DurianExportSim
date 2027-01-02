#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.EditorTools.PortTrip
{
    public static class PortTripBuildScripts
    {
        const string ScenePath = PortTripSceneBuilder.ScenePath;
        const string CleanOutDir = "Builds/PortTrip/Win64/MuaVang";
        const string QaOutDir = "Builds/PortTrip/QA/MuaVangQA";

        static void EnsureCleanDefines()
        {
            string defines = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
            defines = RemoveDefine(defines, "PORT_TRIP_QA");
            defines = RemoveDefine(defines, "PORT_TRIP_EXIT_QA");
            PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, defines);
        }

        static string RemoveDefine(string defines, string target)
        {
            if (string.IsNullOrEmpty(defines)) return "";
            var parts = defines.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            var keep = new System.Collections.Generic.List<string>();
            foreach (var p in parts)
                if (p.Trim() != target) keep.Add(p.Trim());
            return string.Join(";", keep);
        }

        public static void BuildWin64Clean()
        {
            PortTripSceneBuilder.CreateOrUpdateScene();

            string origDefines = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
            string origProduct = PlayerSettings.productName;
            int origW = PlayerSettings.defaultScreenWidth;
            int origH = PlayerSettings.defaultScreenHeight;
            var origFs = PlayerSettings.fullScreenMode;
            bool origResizable = PlayerSettings.resizableWindow;

            try
            {
                EnsureCleanDefines();
                PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
                PlayerSettings.productName = "MuaVang";
                PlayerSettings.defaultScreenWidth = 1280;
                PlayerSettings.defaultScreenHeight = 720;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.resizableWindow = true;

                if (Directory.Exists(CleanOutDir)) Directory.Delete(CleanOutDir, true);
                Directory.CreateDirectory(CleanOutDir);

                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = Path.Combine(CleanOutDir, "MuaVang.exe"),
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                };
                var report = BuildPipeline.BuildPlayer(opts);
                if (report.summary.result != BuildResult.Succeeded)
                    throw new Exception($"PORT_TRIP_CLEAN_BUILD_FAIL: {report.summary.result}");

                // Remove any *_DoNotShip directories
                foreach (var dir in Directory.GetDirectories(CleanOutDir, "*_DoNotShip", SearchOption.TopDirectoryOnly))
                    Directory.Delete(dir, true);

                CopyIfExists("Assets/_Project/Fonts/OFL.txt", Path.Combine(CleanOutDir, "OFL.txt"));
                CopyIfExists("Assets/_Project/Fonts/NOTO-CJK-LICENSE.txt", Path.Combine(CleanOutDir, "NOTO-CJK-LICENSE.txt"));
                CopyIfExists("Assets/_Project/Resources/Audio/SFX/KENNEY-CC0-LICENSE.txt", Path.Combine(CleanOutDir, "KENNEY-CC0-LICENSE.txt"));
                CopyIfExists("HUONG-DAN-PORT-TRIP.txt", Path.Combine(CleanOutDir, "HUONG-DAN-PORT-TRIP.txt"));

                Debug.Log($"PORT_TRIP_CLEAN_BUILD_PASS: {report.summary.totalSize} bytes -> {CleanOutDir}");
            }
            finally
            {
                PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, origDefines);
                PlayerSettings.productName = origProduct;
                PlayerSettings.defaultScreenWidth = origW;
                PlayerSettings.defaultScreenHeight = origH;
                PlayerSettings.fullScreenMode = origFs;
                PlayerSettings.resizableWindow = origResizable;
            }
        }

        public static void BuildWin64Qa()
        {
            PortTripSceneBuilder.CreateOrUpdateScene();

            string origDefines = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
            bool origResizable = PlayerSettings.resizableWindow;
            var origFs = PlayerSettings.fullScreenMode;
            int origW = PlayerSettings.defaultScreenWidth;
            int origH = PlayerSettings.defaultScreenHeight;

            try
            {
                string qaDefines = RemoveDefine(origDefines, "PORT_TRIP_QA");
                qaDefines = string.IsNullOrEmpty(qaDefines) ? "PORT_TRIP_QA" : qaDefines + ";PORT_TRIP_QA";
                PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, qaDefines);
                PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
                PlayerSettings.defaultScreenWidth = 1280;
                PlayerSettings.defaultScreenHeight = 720;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                PlayerSettings.resizableWindow = true;

                if (Directory.Exists(QaOutDir)) Directory.Delete(QaOutDir, true);
                Directory.CreateDirectory(QaOutDir);

                var opts = new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = Path.Combine(QaOutDir, "MuaVangQA.exe"),
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.Development
                };
                var report = BuildPipeline.BuildPlayer(opts);
                if (report.summary.result != BuildResult.Succeeded)
                    throw new Exception($"PORT_TRIP_QA_BUILD_FAIL: {report.summary.result}");

                Debug.Log($"PORT_TRIP_QA_BUILD_PASS: {report.summary.totalSize} bytes -> {QaOutDir}");
            }
            finally
            {
                PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, origDefines);
                PlayerSettings.defaultScreenWidth = origW;
                PlayerSettings.defaultScreenHeight = origH;
                PlayerSettings.fullScreenMode = origFs;
                PlayerSettings.resizableWindow = origResizable;
            }
        }

        public static void BuildWin64CleanCli()
        {
            try { BuildWin64Clean(); EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError(ex.ToString()); EditorApplication.Exit(1); }
        }

        public static void BuildWin64QaCli()
        {
            try { BuildWin64Qa(); EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError(ex.ToString()); EditorApplication.Exit(1); }
        }

        static void CopyIfExists(string src, string dst)
        {
            if (File.Exists(src)) File.Copy(src, dst, true);
        }
    }
}
#endif
