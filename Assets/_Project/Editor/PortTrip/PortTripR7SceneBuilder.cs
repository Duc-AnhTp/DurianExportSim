#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using Game.PortTrip.Runtime;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TextCore.LowLevel;

namespace Game.EditorTools.PortTrip
{
    public static class PortTripR7SceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/PortTripR7.unity";
        public const string FontSrcPath = "Assets/_Project/Fonts/NotoSansSC-R7-Subset.otf";
        public const string FontAssetPath = "Assets/_Project/Fonts/PortTripR7-SDF.asset";
        public const string CharsetPath = "Assets/_Project/Editor/PortTrip/PortTripR7Charset.txt";

        public static TMP_FontAsset BuildOrUpdateR7SdfFont()
        {
            AssetDatabase.ImportAsset(FontSrcPath, ImportAssetOptions.ForceUpdate);
            var srcFont = AssetDatabase.LoadAssetAtPath<Font>(FontSrcPath);
            if (srcFont == null) throw new FileNotFoundException("Missing OFL subset font: " + FontSrcPath);

            string chars = File.ReadAllText(CharsetPath, Encoding.UTF8).Normalize(NormalizationForm.FormC);
            var attempts = new (int w, int h)[] { (2048, 2048), (4096, 2048), (4096, 4096) };
            TMP_FontAsset fontAsset = null;
            string missing = null;
            int usedW = 2048, usedH = 2048;

            foreach (var (w, h) in attempts)
            {
                usedW = w; usedH = h;
                var cand = TMP_FontAsset.CreateFontAsset(srcFont, 36, 5, GlyphRenderMode.SDFAA, w, h, AtlasPopulationMode.Dynamic);
                if (cand == null) throw new InvalidOperationException("Failed to create R7 TMP_FontAsset");
                cand.TryAddCharacters(chars, out missing);
                if (string.IsNullOrEmpty(missing))
                {
                    fontAsset = cand;
                    break;
                }
                Debug.LogWarning($"R7_SDF_WARN: {missing.Length} chars missing in {w}x{h}: {missing}");
                UnityEngine.Object.DestroyImmediate(cand);
            }

            if (fontAsset == null)
                throw new InvalidOperationException($"R7_SDF_FAIL: {missing?.Length ?? 0} chars missing even at {usedW}x{usedH}: {missing}");

            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;
            fontAsset.name = "PortTripR7-SDF";

            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (existing != null) AssetDatabase.DeleteAsset(FontAssetPath);

            AssetDatabase.CreateAsset(fontAsset, FontAssetPath);
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "PortTripR7-SDF Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }
            if (fontAsset.atlasTextures != null)
            {
                for (int i = 0; i < fontAsset.atlasTextures.Length; i++)
                {
                    var tex = fontAsset.atlasTextures[i];
                    if (tex == null) continue;
                    tex.name = $"PortTripR7-SDF Atlas {i}";
                    AssetDatabase.AddObjectToAsset(tex, fontAsset);
                }
            }
            fontAsset.ReadFontAssetDefinition();
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            fontAsset.ReadFontAssetDefinition();
            Debug.Log($"R7_SDF_BUILT: glyphs={fontAsset.characterTable.Count} atlas={usedW}x{usedH} missing=0");
            return fontAsset;
        }

        public static void CreateOrUpdateScene()
        {
            var r7Font = BuildOrUpdateR7SdfFont();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 110f, -185f);
            camGo.transform.LookAt(new Vector3(0f, 0f, 10f));

            var sunGo = new GameObject("SunLight", typeof(Light));
            var sun = sunGo.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.95f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(48f, -36f, 0f);

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var root = new GameObject("PortTripR7Root");
            var app = root.AddComponent<PortTripR7App>();
            app.R7BundledFont = r7Font;
            app.StandardMaterialTemplate = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/PortTrip/PortTripStd.mat");
            app.TransparentMaterialTemplate = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/PortTrip/PortTripTrans.mat");
            app.SchoolLogoSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/PortTrip/school_logo.png");
            app.ReeferCraneObjPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/PortTrip/porttrip_reefer_crane_hub.obj");

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        public static void BuildR7QaCli()
        {
            try
            {
                CreateOrUpdateScene();
                string outDir = "Builds/PortTrip/QA_R7/MuaVangR7QA";
                string origDef = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
                try
                {
                    string clean = origDef.Replace("PORT_TRIP_QA", "").Replace("PORT_TRIP_R6_QA", "").Replace("PORT_TRIP_R7_QA", "").Trim(';');
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, string.IsNullOrEmpty(clean) ? "PORT_TRIP_R7_QA" : clean + ";PORT_TRIP_R7_QA");
                    PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
                    PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720;
                    PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true;

                    if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                    Directory.CreateDirectory(outDir);

                    var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                    {
                        scenes = new[] { ScenePath },
                        locationPathName = Path.Combine(outDir, "MuaVangR7QA.exe"),
                        target = BuildTarget.StandaloneWindows64,
                        options = BuildOptions.Development
                    });
                    if (report.summary.result != BuildResult.Succeeded) throw new Exception("R7_QA_BUILD_FAIL: " + report.summary.result);
                    Debug.Log("R7_QA_BUILD_PASS: " + report.summary.totalSize);
                }
                finally { PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, origDef); }
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogError(ex.ToString()); EditorApplication.Exit(1); }
        }

        public static void BuildR7Win64CleanCli()
        {
            try
            {
                CreateOrUpdateScene();
                string outDir = "Builds/PortTrip/Win64_R7/MuaVang";
                string origDef = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
                string origProd = PlayerSettings.productName;
                try
                {
                    string clean = origDef.Replace("PORT_TRIP_QA", "").Replace("PORT_TRIP_R6_QA", "").Replace("PORT_TRIP_R7_QA", "").Replace("PORT_TRIP_KEY_QA", "").Trim(';');
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, clean);
                    PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
                    PlayerSettings.productName = "MuaVang";
                    PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720;
                    PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true;

                    if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                    Directory.CreateDirectory(outDir);

                    var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                    {
                        scenes = new[] { ScenePath },
                        locationPathName = Path.Combine(outDir, "MuaVang.exe"),
                        target = BuildTarget.StandaloneWindows64,
                        options = BuildOptions.None
                    });
                    if (report.summary.result != BuildResult.Succeeded) throw new Exception("R7_WIN64_FAIL: " + report.summary.result);

                    foreach (var d in Directory.GetDirectories(outDir, "*_DoNotShip", SearchOption.TopDirectoryOnly))
                        Directory.Delete(d, true);

                    CopyIfExists("Assets/_Project/Fonts/OFL.txt", Path.Combine(outDir, "OFL.txt"));
                    CopyIfExists("Assets/_Project/Fonts/NOTO-CJK-LICENSE.txt", Path.Combine(outDir, "NOTO-CJK-LICENSE.txt"));
                    CopyIfExists("Assets/_Project/Resources/Audio/SFX/KENNEY-CC0-LICENSE.txt", Path.Combine(outDir, "KENNEY-CC0-LICENSE.txt"));
                    CopyIfExists("README-PORTTRIP-R7-ZH-EN.txt", Path.Combine(outDir, "README-PORTTRIP-R7-ZH-EN.txt"));

                    Debug.Log("R7_WIN64_BUILD_PASS: " + report.summary.totalSize);
                }
                finally { PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, origDef); PlayerSettings.productName = origProd; }
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogError(ex.ToString()); EditorApplication.Exit(1); }
        }

        public static void BuildR7WebGLCleanCli()
        {
            try
            {
                CreateOrUpdateScene();
                string outDir = "Builds/PortTrip/WebGL_R7";
                string origDef = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL);
                string origTpl = PlayerSettings.WebGL.template;
                var origCmp = PlayerSettings.WebGL.compressionFormat;
                bool origDec = PlayerSettings.WebGL.decompressionFallback;
                try
                {
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL, "");
                    PlayerSettings.WebGL.template = "PROJECT:PortTripR7";
                    PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled; // Uncompressed: works on ANY static HTTP/HTTPS host!
                    PlayerSettings.WebGL.decompressionFallback = true;
                    PlayerSettings.WebGL.dataCaching = true;

                    if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                    Directory.CreateDirectory(outDir);

                    var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                    {
                        scenes = new[] { ScenePath },
                        locationPathName = outDir,
                        target = BuildTarget.WebGL,
                        options = BuildOptions.None
                    });
                    if (report.summary.result != BuildResult.Succeeded) throw new Exception("R7_WEBGL_FAIL: " + report.summary.result);

                    CopyIfExists("Assets/_Project/Fonts/OFL.txt", Path.Combine(outDir, "OFL.txt"));
                    CopyIfExists("Assets/_Project/Fonts/NOTO-CJK-LICENSE.txt", Path.Combine(outDir, "NOTO-CJK-LICENSE.txt"));
                    CopyIfExists("Assets/_Project/Resources/Audio/SFX/KENNEY-CC0-LICENSE.txt", Path.Combine(outDir, "KENNEY-CC0-LICENSE.txt"));
                    CopyIfExists("README-WEBGL-R7-ZH-EN.txt", Path.Combine(outDir, "README-WEBGL-R7-ZH-EN.txt"));

                    Debug.Log("R7_WEBGL_BUILD_PASS: " + report.summary.totalSize);
                }
                finally
                {
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL, origDef);
                    PlayerSettings.WebGL.template = origTpl;
                    PlayerSettings.WebGL.compressionFormat = origCmp;
                    PlayerSettings.WebGL.decompressionFallback = origDec;
                }
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogError(ex.ToString()); EditorApplication.Exit(1); }
        }

        static void CopyIfExists(string src, string dst) { if (File.Exists(src)) File.Copy(src, dst, true); }

        public static void BuildAutoDriveQaCli()
        {
            try
            {
                CreateOrUpdateScene();
                string outDir = "Builds/PortTrip/AutoDrive_QA/MuaVangAutoDriveQA";
                string origDef = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
                try
                {
                    string clean = origDef.Replace("PORT_TRIP_QA", "").Replace("PORT_TRIP_R6_QA", "").Replace("PORT_TRIP_R7_QA", "").Trim(';');
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, string.IsNullOrEmpty(clean) ? "PORT_TRIP_R7_QA" : clean + ";PORT_TRIP_R7_QA");
                    PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
                    PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720;
                    PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true;

                    if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                    Directory.CreateDirectory(outDir);

                    var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                    {
                        scenes = new[] { ScenePath },
                        locationPathName = Path.Combine(outDir, "MuaVangAutoDriveQA.exe"),
                        target = BuildTarget.StandaloneWindows64,
                        options = BuildOptions.Development
                    });
                    if (report.summary.result != BuildResult.Succeeded) throw new Exception("AUTODRIVE_QA_BUILD_FAIL: " + report.summary.result);
                    Debug.Log("AUTODRIVE_QA_BUILD_PASS: " + report.summary.totalSize);
                }
                finally { PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, origDef); }
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogError(ex.ToString()); EditorApplication.Exit(1); }
        }

        public static void BuildAutoDriveWin64Cli()
        {
            try
            {
                CreateOrUpdateScene();
                string outDir = "Builds/PortTrip/AutoDrive_Win64/MuaVangAutoDrive";
                string origDef = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
                string origProd = PlayerSettings.productName;
                try
                {
                    string clean = origDef.Replace("PORT_TRIP_QA", "").Replace("PORT_TRIP_R6_QA", "").Replace("PORT_TRIP_R7_QA", "").Replace("PORT_TRIP_KEY_QA", "").Trim(';');
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, clean);
                    PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
                    PlayerSettings.productName = "MuaVangAutoDrive";
                    PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720;
                    PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true;

                    if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                    Directory.CreateDirectory(outDir);

                    var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                    {
                        scenes = new[] { ScenePath },
                        locationPathName = Path.Combine(outDir, "MuaVangAutoDrive.exe"),
                        target = BuildTarget.StandaloneWindows64,
                        options = BuildOptions.None
                    });
                    if (report.summary.result != BuildResult.Succeeded) throw new Exception("AUTODRIVE_WIN64_FAIL: " + report.summary.result);

                    foreach (var d in Directory.GetDirectories(outDir, "*_DoNotShip", SearchOption.TopDirectoryOnly))
                        Directory.Delete(d, true);

                    CopyIfExists("Assets/_Project/Fonts/OFL.txt", Path.Combine(outDir, "OFL.txt"));
                    CopyIfExists("Assets/_Project/Fonts/NOTO-CJK-LICENSE.txt", Path.Combine(outDir, "NOTO-CJK-LICENSE.txt"));
                    CopyIfExists("Assets/_Project/Resources/Audio/SFX/KENNEY-CC0-LICENSE.txt", Path.Combine(outDir, "KENNEY-CC0-LICENSE.txt"));
                    CopyIfExists("README-PORTTRIP-R7-ZH-EN.txt", Path.Combine(outDir, "README-PORTTRIP-R7-ZH-EN.txt"));
                    CopyIfExists("Assets/_Project/Models/PortTrip/porttrip_reefer_crane_hub.obj", Path.Combine(outDir, "porttrip_reefer_crane_hub.obj"));
                    CopyIfExists("Assets/_Project/Models/PortTrip/porttrip_reefer_crane_hub.mtl", Path.Combine(outDir, "porttrip_reefer_crane_hub.mtl"));

                    Debug.Log("AUTODRIVE_WIN64_BUILD_PASS: " + report.summary.totalSize);
                }
                finally { PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, origDef); PlayerSettings.productName = origProd; }
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogError(ex.ToString()); EditorApplication.Exit(1); }
        }

        public static void BuildAutoDriveWebGLCli()
        {
            try
            {
                CreateOrUpdateScene();
                string outDir = "Builds/PortTrip/AutoDrive_WebGL";
                string origDef = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL);
                string origTpl = PlayerSettings.WebGL.template;
                var origCmp = PlayerSettings.WebGL.compressionFormat;
                bool origDec = PlayerSettings.WebGL.decompressionFallback;
                bool origStrip = PlayerSettings.stripEngineCode;
                var origMsl = PlayerSettings.GetManagedStrippingLevel(BuildTargetGroup.WebGL);
                var origExc = PlayerSettings.WebGL.exceptionSupport;
                var origDbg = PlayerSettings.WebGL.debugSymbolMode;
                try
                {
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL, "");
                    PlayerSettings.WebGL.template = "PROJECT:PortTripR7";
                    PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
                    PlayerSettings.WebGL.decompressionFallback = false;
                    PlayerSettings.WebGL.dataCaching = true;
                    PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
                    PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
                    PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
                    PlayerSettings.stripEngineCode = true;
                    PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, ManagedStrippingLevel.Medium);

                    if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                    Directory.CreateDirectory(outDir);

                    var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                    {
                        scenes = new[] { ScenePath },
                        locationPathName = outDir,
                        target = BuildTarget.WebGL,
                        options = BuildOptions.None
                    });
                    if (report.summary.result != BuildResult.Succeeded) throw new Exception("AUTODRIVE_WEBGL_FAIL: " + report.summary.result);

                    CopyIfExists("Assets/_Project/Fonts/OFL.txt", Path.Combine(outDir, "OFL.txt"));
                    CopyIfExists("Assets/_Project/Fonts/NOTO-CJK-LICENSE.txt", Path.Combine(outDir, "NOTO-CJK-LICENSE.txt"));
                    CopyIfExists("Assets/_Project/Resources/Audio/SFX/KENNEY-CC0-LICENSE.txt", Path.Combine(outDir, "KENNEY-CC0-LICENSE.txt"));
                    CopyIfExists("README-WEBGL-R7-ZH-EN.txt", Path.Combine(outDir, "README-WEBGL-R7-ZH-EN.txt"));

                    Debug.Log("AUTODRIVE_WEBGL_BUILD_PASS: " + report.summary.totalSize);
                }
                finally
                {
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL, origDef);
                    PlayerSettings.WebGL.template = origTpl;
                    PlayerSettings.WebGL.compressionFormat = origCmp;
                    PlayerSettings.WebGL.decompressionFallback = origDec;
                    PlayerSettings.stripEngineCode = origStrip;
                    PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, origMsl);
                    PlayerSettings.WebGL.exceptionSupport = origExc;
                    PlayerSettings.WebGL.debugSymbolMode = origDbg;
                }
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogError(ex.ToString()); EditorApplication.Exit(1); }
        }

        public static void BuildR7CloudWin64Cli()
        {
            try
            {
                CreateOrUpdateScene();
                string outDir = "Builds/PortTrip/Cloud_Win64/MuaVang";
                string origDef = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
                string origProd = PlayerSettings.productName;
                try
                {
                    string clean = origDef.Replace("PORT_TRIP_QA", "").Replace("PORT_TRIP_R6_QA", "").Replace("PORT_TRIP_R7_QA", "").Replace("PORT_TRIP_KEY_QA", "").Trim(';');
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, clean);
                    PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
                    PlayerSettings.productName = "MuaVang";
                    PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720;
                    PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true;

                    if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                    Directory.CreateDirectory(outDir);

                    var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                    {
                        scenes = new[] { ScenePath },
                        locationPathName = Path.Combine(outDir, "MuaVang.exe"),
                        target = BuildTarget.StandaloneWindows64,
                        options = BuildOptions.None
                    });
                    if (report.summary.result != BuildResult.Succeeded) throw new Exception("R7_CLOUD_WIN64_FAIL: " + report.summary.result);

                    foreach (var d in Directory.GetDirectories(outDir, "*_DoNotShip", SearchOption.TopDirectoryOnly))
                        Directory.Delete(d, true);

                    CopyIfExists("Assets/_Project/Fonts/OFL.txt", Path.Combine(outDir, "OFL.txt"));
                    CopyIfExists("Assets/_Project/Fonts/NOTO-CJK-LICENSE.txt", Path.Combine(outDir, "NOTO-CJK-LICENSE.txt"));
                    CopyIfExists("Assets/_Project/Resources/Audio/SFX/KENNEY-CC0-LICENSE.txt", Path.Combine(outDir, "KENNEY-CC0-LICENSE.txt"));
                    CopyIfExists("README-PORTTRIP-R7-ZH-EN.txt", Path.Combine(outDir, "README-PORTTRIP-R7-ZH-EN.txt"));
                    CopyIfExists("Assets/_Project/Models/PortTrip/porttrip_reefer_crane_hub.obj", Path.Combine(outDir, "porttrip_reefer_crane_hub.obj"));
                    CopyIfExists("Assets/_Project/Models/PortTrip/porttrip_reefer_crane_hub.mtl", Path.Combine(outDir, "porttrip_reefer_crane_hub.mtl"));

                    Debug.Log("R7_CLOUD_WIN64_BUILD_PASS: " + report.summary.totalSize);
                }
                finally { PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, origDef); PlayerSettings.productName = origProd; }
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogError(ex.ToString()); EditorApplication.Exit(1); }
        }

        public static void BuildR7CloudWebGLCli()
        {
            try
            {
                CreateOrUpdateScene();
                string outDir = "Builds/PortTrip/Cloud_WebGL";
                string origDef = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL);
                string origTpl = PlayerSettings.WebGL.template;
                var origCmp = PlayerSettings.WebGL.compressionFormat;
                bool origDec = PlayerSettings.WebGL.decompressionFallback;
                bool origStrip = PlayerSettings.stripEngineCode;
                var origMsl = PlayerSettings.GetManagedStrippingLevel(BuildTargetGroup.WebGL);
                var origExc = PlayerSettings.WebGL.exceptionSupport;
                var origDbg = PlayerSettings.WebGL.debugSymbolMode;
                try
                {
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL, "");
                    PlayerSettings.WebGL.template = "PROJECT:PortTripR7";
                    // optimize-web: stripping ON, exceptions minimal, geometric memory growth, debug symbols off.
                    // Compression Disabled here because Cloudflare Workers double-compresses pre-compressed static files;
                    // our Worker streams large .wasm from <25 MiB static chunks and Cloudflare edge serves automatic HTTPS Brotli!
                    PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
                    PlayerSettings.WebGL.decompressionFallback = false;
                    PlayerSettings.WebGL.dataCaching = true;
                    PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
                    PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
                    PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
                    PlayerSettings.stripEngineCode = true;
                    PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, ManagedStrippingLevel.Medium);

                    if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                    Directory.CreateDirectory(outDir);

                    var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                    {
                        scenes = new[] { ScenePath },
                        locationPathName = outDir,
                        target = BuildTarget.WebGL,
                        options = BuildOptions.None
                    });
                    if (report.summary.result != BuildResult.Succeeded) throw new Exception("R7_CLOUD_WEBGL_FAIL: " + report.summary.result);

                    CopyIfExists("Assets/_Project/Fonts/OFL.txt", Path.Combine(outDir, "OFL.txt"));
                    CopyIfExists("Assets/_Project/Fonts/NOTO-CJK-LICENSE.txt", Path.Combine(outDir, "NOTO-CJK-LICENSE.txt"));
                    CopyIfExists("Assets/_Project/Resources/Audio/SFX/KENNEY-CC0-LICENSE.txt", Path.Combine(outDir, "KENNEY-CC0-LICENSE.txt"));
                    CopyIfExists("README-WEBGL-R7-ZH-EN.txt", Path.Combine(outDir, "README-WEBGL-R7-ZH-EN.txt"));

                    Debug.Log("R7_CLOUD_WEBGL_BUILD_PASS: " + report.summary.totalSize);
                }
                finally
                {
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.WebGL, origDef);
                    PlayerSettings.WebGL.template = origTpl;
                    PlayerSettings.WebGL.compressionFormat = origCmp;
                    PlayerSettings.WebGL.decompressionFallback = origDec;
                    PlayerSettings.stripEngineCode = origStrip;
                    PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, origMsl);
                    PlayerSettings.WebGL.exceptionSupport = origExc;
                    PlayerSettings.WebGL.debugSymbolMode = origDbg;
                }
                EditorApplication.Exit(0);
            }
            catch (Exception ex) { Debug.LogError(ex.ToString()); EditorApplication.Exit(1); }
        }
    }
}
#endif
