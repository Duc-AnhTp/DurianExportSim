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
    }
}
#endif
