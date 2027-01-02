#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.EditorTools
{
    public static class BuildScripts
    {
        const string GameplayScene = "Assets/_Project/Scenes/Gameplay.unity";

        static void ValidateSceneGate()
        {
            if (!File.Exists(GameplayScene))
                throw new FileNotFoundException($"BUILD_PRECHECK_FAIL: Missing {GameplayScene}. Run Tools/Mua Vang/Setup Gameplay Scene first.");
            var scenes = EditorBuildSettings.scenes;
            if (scenes == null || scenes.Length == 0 || !scenes[0].enabled || scenes[0].path != GameplayScene)
                throw new InvalidOperationException($"BUILD_PRECHECK_FAIL: {GameplayScene} must be enabled at BuildIndex 0.");
        }

        public static void BuildWin64Mono()
        {
            ValidateSceneGate();
            ProjectSetupValidator.ValidateBeforeBuild(allowOpenScene: true);
            GlyphCheck.VerifyOrThrow();
            FixtureVerifier.VerifyOrThrow();

            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            string outDir = "Builds/Win64/MuaVang";
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { GameplayScene },
                locationPathName = Path.Combine(outDir, "MuaVang.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception($"WIN64_BUILD_FAIL: {report.summary.result}");

            foreach (var dir in Directory.GetDirectories(outDir, "*_DoNotShip", SearchOption.TopDirectoryOnly))
                Directory.Delete(dir, true);

            CopyIfExists("HUONG-DAN.txt", Path.Combine(outDir, "HUONG-DAN.txt"));
            CopyIfExists("Assets/_Project/Fonts/OFL.txt", Path.Combine(outDir, "OFL.txt"));
            CopyIfExists("Assets/_Project/Fonts/NOTO-CJK-LICENSE.txt", Path.Combine(outDir, "NOTO-CJK-LICENSE.txt"));
            Debug.Log($"WIN64_BUILD_PASS: {report.summary.totalSize} bytes");
        }

        public static void BuildWin64MonoCli()
        {
            try { BuildWin64Mono(); EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError(ex.ToString()); EditorApplication.Exit(1); }
        }

        public static void BuildWebGLCli()
        {
            try { BuildWebGL(); EditorApplication.Exit(0); }
            catch (Exception ex) { Debug.LogError(ex.ToString()); EditorApplication.Exit(1); }
        }

        public static void BuildWebGL()
        {
            ValidateSceneGate();
            ProjectSetupValidator.ValidateBeforeBuild(allowOpenScene: true);
            GlyphCheck.VerifyOrThrow();
            FixtureVerifier.VerifyOrThrow();

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
            PlayerSettings.WebGL.decompressionFallback = true;

            string outDir = "Builds/WebGL/v2.3.0";
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

            var opts = new BuildPlayerOptions
            {
                scenes = new[] { GameplayScene },
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception($"WEBGL_BUILD_FAIL: {report.summary.result}");

            CopyIfExists("Assets/_Project/Fonts/OFL.txt", Path.Combine(outDir, "OFL.txt"));
            CopyIfExists("Assets/_Project/Fonts/NOTO-CJK-LICENSE.txt", Path.Combine(outDir, "NOTO-CJK-LICENSE.txt"));
            Debug.Log($"WEBGL_BUILD_PASS: {report.summary.totalSize} bytes");
        }

        static void CopyIfExists(string src, string dst)
        {
            if (File.Exists(src)) File.Copy(src, dst, true);
        }
    }
}
#endif
