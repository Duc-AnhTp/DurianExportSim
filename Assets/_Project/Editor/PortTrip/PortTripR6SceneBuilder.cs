#if UNITY_EDITOR
using System;
using System.IO;
using Game.PortTrip.Runtime;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Game.EditorTools.PortTrip
{
    public static class PortTripR6SceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/PortTripR6.unity";

        public static void CreateOrUpdateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 95f, -155f);
            camGo.transform.LookAt(new Vector3(0f, 0f, 15f));

            var sunGo = new GameObject("SunLight", typeof(Light));
            var sun = sunGo.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 0.94f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(46f, -38f, 0f);

            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            var root = new GameObject("PortTripR6Root");
            var app = root.AddComponent<PortTripRegionApp>();
            app.PrimaryBundledFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/MuaVang-SDF.asset");
            app.StandardMaterialTemplate = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/PortTrip/PortTripStd.mat");
            app.TransparentMaterialTemplate = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/PortTrip/PortTripTrans.mat");
            app.SchoolLogoSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Project/Art/PortTrip/school_logo.png");

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
        }

        public static void BuildR6QaCli()
        {
            try
            {
                CreateOrUpdateScene();
                string outDir = "Builds/PortTrip/QA_R6/MuaVangR6QA";
                string origDefines = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
                var origFs = PlayerSettings.fullScreenMode;
                int origW = PlayerSettings.defaultScreenWidth;
                int origH = PlayerSettings.defaultScreenHeight;
                bool origRes = PlayerSettings.resizableWindow;

                try
                {
                    string clean = origDefines.Replace("PORT_TRIP_QA", "").Replace("PORT_TRIP_R6_QA", "").Trim(';');
                    string def = string.IsNullOrEmpty(clean) ? "PORT_TRIP_R6_QA" : clean + ";PORT_TRIP_R6_QA";
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, def);
                    PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
                    PlayerSettings.defaultScreenWidth = 1280;
                    PlayerSettings.defaultScreenHeight = 720;
                    PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                    PlayerSettings.resizableWindow = true;

                    if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                    Directory.CreateDirectory(outDir);

                    var opts = new BuildPlayerOptions
                    {
                        scenes = new[] { ScenePath },
                        locationPathName = Path.Combine(outDir, "MuaVangR6QA.exe"),
                        target = BuildTarget.StandaloneWindows64,
                        options = BuildOptions.Development
                    };
                    var report = BuildPipeline.BuildPlayer(opts);
                    if (report.summary.result != BuildResult.Succeeded)
                        throw new Exception("R6_QA_BUILD_FAIL: " + report.summary.result);
                    Debug.Log("R6_QA_BUILD_PASS: " + report.summary.totalSize);
                }
                finally
                {
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, origDefines);
                    PlayerSettings.fullScreenMode = origFs;
                    PlayerSettings.defaultScreenWidth = origW;
                    PlayerSettings.defaultScreenHeight = origH;
                    PlayerSettings.resizableWindow = origRes;
                }
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.ToString());
                EditorApplication.Exit(1);
            }
        }

        public static void BuildR6CleanCli()
        {
            try
            {
                CreateOrUpdateScene();
                string outDir = "Builds/PortTrip/Win64_R6/MuaVang";
                string origDefines = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
                string origProduct = PlayerSettings.productName;
                var origFs = PlayerSettings.fullScreenMode;
                int origW = PlayerSettings.defaultScreenWidth;
                int origH = PlayerSettings.defaultScreenHeight;
                bool origRes = PlayerSettings.resizableWindow;

                try
                {
                    string clean = origDefines.Replace("PORT_TRIP_QA", "").Replace("PORT_TRIP_R6_QA", "").Replace("PORT_TRIP_KEY_QA", "").Trim(';');
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, clean);
                    PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
                    PlayerSettings.productName = "MuaVang";
                    PlayerSettings.defaultScreenWidth = 1280;
                    PlayerSettings.defaultScreenHeight = 720;
                    PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
                    PlayerSettings.resizableWindow = true;

                    if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                    Directory.CreateDirectory(outDir);

                    var opts = new BuildPlayerOptions
                    {
                        scenes = new[] { ScenePath },
                        locationPathName = Path.Combine(outDir, "MuaVang.exe"),
                        target = BuildTarget.StandaloneWindows64,
                        options = BuildOptions.None
                    };
                    var report = BuildPipeline.BuildPlayer(opts);
                    if (report.summary.result != BuildResult.Succeeded)
                        throw new Exception("R6_CLEAN_BUILD_FAIL: " + report.summary.result);

                    foreach (var d in Directory.GetDirectories(outDir, "*_DoNotShip", SearchOption.TopDirectoryOnly))
                        Directory.Delete(d, true);

                    CopyIfExists("Assets/_Project/Fonts/OFL.txt", Path.Combine(outDir, "OFL.txt"));
                    CopyIfExists("Assets/_Project/Fonts/NOTO-CJK-LICENSE.txt", Path.Combine(outDir, "NOTO-CJK-LICENSE.txt"));
                    CopyIfExists("Assets/_Project/Resources/Audio/SFX/KENNEY-CC0-LICENSE.txt", Path.Combine(outDir, "KENNEY-CC0-LICENSE.txt"));
                    CopyIfExists("HUONG-DAN-PORT-TRIP-R6.txt", Path.Combine(outDir, "HUONG-DAN-PORT-TRIP.txt"));

                    Debug.Log("R6_CLEAN_BUILD_PASS: " + report.summary.totalSize + " -> " + outDir);
                }
                finally
                {
                    PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, origDefines);
                    PlayerSettings.productName = origProduct;
                    PlayerSettings.fullScreenMode = origFs;
                    PlayerSettings.defaultScreenWidth = origW;
                    PlayerSettings.defaultScreenHeight = origH;
                    PlayerSettings.resizableWindow = origRes;
                }
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.ToString());
                EditorApplication.Exit(1);
            }
        }

        static void CopyIfExists(string src, string dst)
        {
            if (File.Exists(src)) File.Copy(src, dst, true);
        }
    }
}
#endif
