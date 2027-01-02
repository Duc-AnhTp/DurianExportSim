#if UNITY_EDITOR
using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.EditorTools.PortTrip
{
    public static class PortTripBuildScripts
    {
        public static void BuildWin64CleanCli()
        {
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            Build(BuildTarget.StandaloneWindows64, "Builds/Win64/PortTrip.exe");
        }

        public static void BuildWebGLCleanCli()
        {
            PlayerSettings.WebGL.template = "PROJECT:PortTripR7";
            // 本地发布包使用完整文件。部署时再分块，由服务器按需压缩。
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, ManagedStrippingLevel.Medium);
            Build(BuildTarget.WebGL, "Builds/PortTrip_WebGL");
        }

        static void Build(BuildTarget target, string output)
        {
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PortTripR7SceneBuilder.FontAssetPath);
            font.ReadFontAssetDefinition();
            foreach (char c in File.ReadAllText(PortTripR7SceneBuilder.CharsetPath))
                if (!char.IsControl(c) && !font.HasCharacter(c))
                    throw new InvalidOperationException($"缺少字形 U+{(int)c:X4}");
            Debug.Log($"R7_SDF glyphs={font.characterTable.Count} missing=0");
            PlayerSettings.companyName = PlayerSettings.productName = "PortTrip";
            PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildPipeline.GetBuildTargetGroup(target), "");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { PortTripR7SceneBuilder.ScenePath },
                locationPathName = output,
                target = target,
                options = BuildOptions.None
            });
            Debug.Log($"PortTrip {target} result={report.summary.result} options={report.summary.options} errors={report.summary.totalErrors} bytes={report.summary.totalSize}");
            if (report.summary.result != BuildResult.Succeeded || report.summary.totalErrors != 0)
                throw new InvalidOperationException("构建失败");
        }
    }
}
#endif
