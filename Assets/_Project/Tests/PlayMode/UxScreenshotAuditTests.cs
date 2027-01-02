using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using Game.Core;
using Game.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

namespace Game.Tests.PlayMode
{
    // Harness chụp hồi quy tự động 54 ảnh (+ bonus 05b & 10 cho ZH).
    // Chỉ chạy khi biến môi trường MUAVANG_RUN_SCREENSHOT_AUDIT=1 để không làm chậm PlayMode thường.
    public class UxScreenshotAuditTests
    {
        static readonly (int w, int h)[] Resolutions = { (1920, 1080), (1366, 768) };
        static readonly Lang[] Languages = { Lang.ZH, Lang.VI, Lang.EN };

        GameObject _root;
        GoldenSeasonView _view;
        Camera _cam;
        Canvas _canvas;

        [UnityTest]
        public IEnumerator CaptureMatrix54Shots()
        {
            if (Environment.GetEnvironmentVariable("MUAVANG_RUN_SCREENSHOT_AUDIT") != "1")
                Assert.Ignore("Set MUAVANG_RUN_SCREENSHOT_AUDIT=1 to run the 54-shot screenshot audit.");

            string repoRoot = Directory.GetParent(Application.dataPath).FullName;
            string shortSha = GetShortSha(repoRoot);
            string subDir = Environment.GetEnvironmentVariable("MUAVANG_AUDIT_SUBDIR");
            if (string.IsNullOrWhiteSpace(subDir)) subDir = shortSha;
            string outDir = Path.Combine(repoRoot, "Artifacts", "UIAudit", subDir);
            Directory.CreateDirectory(outDir);

            // Load static TMP SDF font so ZH/VI/EN render crisply with 0 fallback
#if UNITY_EDITOR
            var tmpFont = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/MuaVang-SDF.asset");
            if (tmpFont != null) UITheme.SetTmpFont(tmpFont);
#endif
            UIAssets.HelpSeenOnce = true;
            UIAssets.ReducedMotion = true;

            var camGo = new GameObject("AuditCamera", typeof(Camera));
            _cam = camGo.GetComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = UITheme.BgDeep;
            _cam.orthographic = true;
            _cam.orthographicSize = 540f;
            _cam.nearClipPlane = -100f;
            _cam.farClipPlane = 100f;
            _cam.transform.position = new Vector3(0f, 0f, -10f);

            int totalShots = 0;
            int minBytes = int.MaxValue;
            int maxBytes = 0;
            long sumBytes = 0;

            foreach (var (w, h) in Resolutions)
            {
                foreach (var lang in Languages)
                {
                    Localization.Current = lang;
                    Localization.Reload();

                    if (_root != null) UnityEngine.Object.Destroy(_root);
                    foreach (var es in UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        UnityEngine.Object.Destroy(es.gameObject);
                    yield return null;

                    _root = new GameObject("AuditRoot");
                    _view = _root.AddComponent<GoldenSeasonView>();
                    yield return null;

                    _canvas = _root.GetComponentInChildren<Canvas>(true);
                    Assert.NotNull(_canvas, "Main GoldenSeasonCanvas not found");
                    _canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    _canvas.worldCamera = _cam;
                    _canvas.planeDistance = 10f;
                    var scaler = _canvas.GetComponent<CanvasScaler>();
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920, 1080);
                    scaler.matchWidthOrHeight = 0.5f;

                    string prefix = $"{lang}_{w}x{h}";
                    string metaPath = Path.Combine(outDir, $"{shortSha}_{lang}_{w}x{h}.txt");
                    File.WriteAllText(metaPath,
                        $"Commit={shortSha}\nRulesetHash={Balance.RulesetHash}\nTimestamp={DateTime.UtcNow:O}\nUIEffect=5.15.2\nPrimeTween=1.5.3\nResolution={w}x{h}\nLang={lang}\n",
                        new UTF8Encoding(false));

                    // 1. Start screen
                    UIAssets.ReducedMotion = true;
                    yield return Capture(Path.Combine(outDir, $"01_start_screen_{prefix}.png"), w, h, stats => Record(stats));

                    // 2. Help card 1
                    var help = GetField<HelpPopup>("_helpPopup");
                    help.ShowOnboarding();
                    help.SetCardForTest(0);
                    yield return Capture(Path.Combine(outDir, $"02_help_card1_{prefix}.png"), w, h, stats => Record(stats));

                    // 3. Help card transport (index 3)
                    help.SetCardForTest(3);
                    yield return Capture(Path.Combine(outDir, $"03_help_card_transport_{prefix}.png"), w, h, stats => Record(stats));
                    help.ClickSkipForTest();

                    // 4. Gameplay T1, 0 trucks (empty orchard + empty ship + 0 workers)
                    _view.StartSession("SV001", "2026", gradedMode: false);
                    _view.SetContainersForTest(0);
                    yield return Capture(Path.Combine(outDir, $"04_gameplay_0_trucks_{prefix}.png"), w, h, stats => Record(stats));

                    // 4b. Gameplay T1, normal 3 trucks (Road + Sea balanced split)
                    _view.SetContainersForTest(3);
                    yield return Capture(Path.Combine(outDir, $"04b_gameplay_normal_3_{prefix}.png"), w, h, stats => Record(stats));

                    // 5. Gameplay T1, 5 trucks overload
                    _view.SetContainersForTest(5);
                    yield return Capture(Path.Combine(outDir, $"05_gameplay_overload_{prefix}.png"), w, h, stats => Record(stats));

                    // Bonus 05b: Est formula popover open (ZH both resolutions)
                    if (lang == Lang.ZH)
                    {
                        var setEst = typeof(GoldenSeasonView).GetMethod("SetEstFormulaOpen", BindingFlags.NonPublic | BindingFlags.Instance);
                        setEst.Invoke(_view, new object[] { true });
                        yield return Capture(Path.Combine(outDir, $"05b_est_formula_open_{prefix}.png"), w, h, stats => Record(stats));
                        setEst.Invoke(_view, new object[] { false });
                    }

                    // 6. Dispatch animation mid-flight (~0.65s)
                    UIAssets.ReducedMotion = false;
                    _view.SetContainersForTest(3);
                    _view.TryCloseMonth();
                    yield return null;
                    var yard = _view.YardStrip;
                    var dispTimer = typeof(YardStripView).GetField("_dispatchTimer", BindingFlags.NonPublic | BindingFlags.Instance);
                    dispTimer.SetValue(yard, 0.65f);
                    yield return Capture(Path.Combine(outDir, $"06_dispatch_anim_{prefix}.png"), w, h, stats => Record(stats));
                    yard.SkipAnimation();
                    UIAssets.ReducedMotion = true;
                    yield return null;

                    // 7. MonthReport loss waterfall (force a loss T1 session cleanly)
                    var mr = GetField<MonthReportView>("_monthReport");
                    typeof(MonthReportView).GetMethod("CloseAndContinue", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(mr, null);
                    _view.StartSession("FXB2", "1", gradedMode: false);
                    var dLoss = new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront, BuyColdStorage = true, ExpandPlant = true };
                    typeof(GoldenSeasonView).GetField("_d", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_view, dLoss);
                    _view.TryCloseMonth();
                    GetField<RiskConfirmPopup>("_riskConfirm").Confirm();
                    yield return null;
                    mr.CompleteWaterfallInstant();
                    yield return Capture(Path.Combine(outDir, $"07_report_loss_waterfall_{prefix}.png"), w, h, stats => Record(stats));

                    // 8. MonthReport formulas expanded (open note_bridge index 7 & scroll bottom so NoteBox is fully visible)
                    mr.SetTab(true);
                    typeof(MonthReportView).GetField("_expandedFormulaIdx", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(mr, 7);
                    typeof(MonthReportView).GetMethod("RefreshFormulaExpandStates", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(mr, null);
                    yield return null;
                    var fScroll = typeof(MonthReportView).GetField("_formulaScroll", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(mr) as ScrollRect;
                    if (fScroll != null) fScroll.verticalNormalizedPosition = 0f;
                    yield return Capture(Path.Combine(outDir, $"08_report_formulas_expanded_{prefix}.png"), w, h, stats => Record(stats));

                    // 9. EndGame bankrupt T1 (graded mode)
                    typeof(GoldenSeasonView).GetField("_isGradedMode", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_view, true);
                    typeof(MonthReportView).GetMethod("CloseAndContinue", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(mr, null);
                    yield return null;
                    yield return Capture(Path.Combine(outDir, $"09_end_game_bankrupt_t1_{prefix}.png"), w, h, stats => Record(stats));

                    // Bonus 10: EndGame completed 12/12 months practice mode (ZH both resolutions)
                    if (lang == Lang.ZH)
                    {
                        var end = GetField<EndGameView>("_endGame");
                        var ses12 = new GameSession("PRAC12", "23");
                        for (int m = 0; m < 12 && ses12.State.Outcome == Outcome.Playing; m++)
                            ses12.Play(new Decision { Containers = 3, LinkedShare = 0.8f, RoadShare = 0.5f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront });
                        end.Show(ses12, isGradedMode: false, onRestart: null, onReviewMonth: null);
                        yield return Capture(Path.Combine(outDir, $"10_end_game_12m_practice_{prefix}.png"), w, h, stats => Record(stats));
                    }
                }
            }

            if (_root != null) UnityEngine.Object.Destroy(_root);
            if (_cam != null) UnityEngine.Object.Destroy(_cam.gameObject);
            PlayerPrefs.DeleteKey(Localization.LangPrefKey);

            Debug.Log($"SCREENSHOT_AUDIT_PASS: {totalShots} PNGs in {outDir} | Total={sumBytes / 1024f:F1} KB | Min={minBytes / 1024f:F1} KB | Max={maxBytes / 1024f:F1} KB");
            Assert.GreaterOrEqual(totalShots, 54);

            void Record(int bytes)
            {
                totalShots++;
                sumBytes += bytes;
                if (bytes < minBytes) minBytes = bytes;
                if (bytes > maxBytes) maxBytes = bytes;
            }
        }

        IEnumerator Capture(string path, int w, int h, Action<int> onBytes)
        {
            Canvas.ForceUpdateCanvases();
            yield return null;
            Canvas.ForceUpdateCanvases();

            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prevTarget = _cam.targetTexture;
            var prevActive = RenderTexture.active;
            _cam.targetTexture = rt;
            _cam.aspect = (float)w / h;
            _cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();

            _cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);

            // Pixel variance check (catch blank/flat black renders)
            var px = tex.GetPixels32();
            int step = Math.Max(1, px.Length / 2000);
            int minLum = 255, maxLum = 0;
            for (int i = 0; i < px.Length; i += step)
            {
                int lum = (px[i].r * 3 + px[i].g * 6 + px[i].b) / 10;
                if (lum < minLum) minLum = lum;
                if (lum > maxLum) maxLum = lum;
            }

            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.Destroy(tex);
            File.WriteAllBytes(path, png);

            Assert.Greater(png.Length, 20480, $"PNG too small ({png.Length} B): {path}");
            Assert.Greater(maxLum - minLum, 40, $"PNG looks flat/blank (lum {minLum}..{maxLum}): {path}");
            onBytes?.Invoke(png.Length);
        }

        T GetField<T>(string name) where T : class =>
            typeof(GoldenSeasonView).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(_view) as T;

        static string GetShortSha(string repoRoot)
        {
            try
            {
                var psi = new ProcessStartInfo("git", "rev-parse --short HEAD")
                {
                    WorkingDirectory = repoRoot,
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    string s = p.StandardOutput.ReadToEnd().Trim();
                    p.WaitForExit(3000);
                    return string.IsNullOrEmpty(s) ? "unknown" : s;
                }
            }
            catch { return "unknown"; }
        }
    }
}
