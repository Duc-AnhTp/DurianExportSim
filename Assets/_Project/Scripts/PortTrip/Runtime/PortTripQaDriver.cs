#if PORT_TRIP_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game.PortTrip.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// QA Player automated harness (chỉ biên dịch khi bật scripting define PORT_TRIP_QA).
    /// KHÔNG có mặt trong bản phát hành sạch MuaVang.exe!
    /// Chạy full unit test Core + mô phỏng Input System + va chạm vật lý + checkpoint + pause/reset + chụp PNG thật.
    /// </summary>
    public sealed class PortTripQaDriver : MonoBehaviour
    {
        string _outDir;
        readonly List<string> _logs = new List<string>();
        int _pass;
        int _fail;
        int _fpsFrames;
        float _fpsAccum;
        float _avgFps;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttach()
        {
            var go = new GameObject("PortTripQaDriver");
            DontDestroyOnLoad(go);
            go.AddComponent<PortTripQaDriver>();
        }

        void Assert(bool cond, string name)
        {
            if (cond)
            {
                _pass++;
                _logs.Add($"PASS: {name}");
            }
            else
            {
                _fail++;
                _logs.Add($"FAIL: {name}");
                Debug.LogError("QA_FAIL: " + name);
            }
        }

        void AssertEq<T>(T expected, T actual, string name)
        {
            bool ok = EqualityComparer<T>.Default.Equals(expected, actual);
            if (!ok) _logs.Add($"FAIL_DETAIL: {name} expected={expected} actual={actual}");
            Assert(ok, name);
        }

        IEnumerator Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            _outDir = Path.Combine(Directory.GetCurrentDirectory(), "QA_Output");
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-qa-out")
                    _outDir = args[i + 1];
            }
            Directory.CreateDirectory(_outDir);
            // Isolate QA history completely away from owner/live AppData\LocalLow\DefaultCompany\MuaVang!
            PortTripHistoryService.CustomPathOverride = Path.Combine(_outDir, "qa_history.json");
            if (File.Exists(PortTripHistoryService.CustomPathOverride))
                File.Delete(PortTripHistoryService.CustomPathOverride);

            // Đợi scene PortTrip khởi tạo hoàn chỉnh
            yield return new WaitForSecondsRealtime(1.0f);
            var app = FindObjectOfType<PortTripApp>();
            Assert(app != null, "AppFound");
            if (app == null)
            {
                Finish();
                yield break;
            }

            // 1) Chạy toàn bộ pure C# unit tests bên trong signed Unity Mono runtime (an toàn WDAC!)
            RunCoreUnitTests();

            // 2) Screenshot Start Screen (ZH default — UncertainPlay mode!, 1280x720) + check Student Identity ONCE!
            Screen.SetResolution(1280, 720, false);
            yield return WaitFrames(8);
            AssertEq(LangCode.ZH, PortTripLoc.Current, "Start.DefaultLangZH");
            AssertEq(PaymentMode.UncertainPlay, app.SelectedMode, "Start.DefaultModeIsUncertain");
            Assert(app.IsStartOpen, "Start.OverlayVisible");
            Assert(app.SchoolLogoSprite != null, "Start.LogoLoaded");
            AssertEq(1, CountActiveOccurrences("阮陈金银"), "Start.StudentNameOnceZH");
            AssertEq(1, CountActiveOccurrences("24249004"), "Start.StudentIdOnceZH");
            yield return Capture("01_start_auto_zh_1280x720.png");

            // Switch to VI in default UncertainPlay mode & verify NO single revealed day/result + Identity ONCE!
            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(5);
            AssertEq(LangCode.VI, PortTripLoc.Current, "Start.SwitchedVI");
            AssertEq(1, CountActiveOccurrences("阮陈金银"), "Start.StudentNameOnceVI");
            AssertEq(1, CountActiveOccurrences("24249004"), "Start.StudentIdOnceVI");
            yield return Capture("02_start_auto_vi_1280x720.png");

            // Verify Demo 60 mode toggle on Start screen
            app.SelectPaymentMode(PaymentMode.DemoDay60);
            app.SetLanguage(LangCode.ZH);
            yield return WaitFrames(4);
            yield return Capture("03_start_demo60_zh_1280x720.png");

            // Verify UncertainPlay: signing A locks scenario, Restart preserves it, Pause/Lang/History never alter or leak it!
            app.SelectPaymentMode(PaymentMode.UncertainPlay);
            app.StartTripWithScenario(ContractId.A, PaymentMode.UncertainPlay, PaymentScenario.LateDay60);
            PaymentScenario lockedInitial = app.TripState.Scenario;
            app.SetLanguage(LangCode.VI);
            app.SetPaused(true);
            app.OpenHistory();
            app.CloseHistory();
            app.SetPaused(false);
            AssertEq(lockedInitial, app.TripState.Scenario, "Uncertain.PauseLangHistoryDoNotAlterScenario");
            app.RestartTrip();
            AssertEq(lockedInitial, app.TripState.Scenario, "Uncertain.RestartKeepsLockedScenario");
            AssertEq(PaymentMode.UncertainPlay, app.TripState.Mode, "Uncertain.RestartKeepsMode");
            app.SetLanguage(LangCode.ZH);
            // Check HUD does NOT leak resolved day OR student PII during driving!
            var hudTexts = string.Join(" ", System.Array.ConvertAll(FindObjectsOfType<TMPro.TextMeshProUGUI>(), t => t.gameObject.activeInHierarchy ? t.text : ""));
            Assert(!hudTexts.Contains("60天") && !hudTexts.Contains("Ngày 60") && !hudTexts.Contains("D60"), "Uncertain.HudDoesNotLeakResolvedDay");
            Assert(!hudTexts.Contains("阮陈金银") && !hudTexts.Contains("24249004"), "Drive.NoIdentityInHud");

            // 3) Double-click / double-Enter sign guard test on Start screen
            app.ShowStartScreen();
            yield return WaitFrames(4);
            int signBefore = app.SignClickCount;
            var btnSignA = GameObject.Find("BtnSignA")?.GetComponent<UnityEngine.UI.Button>();
            if (btnSignA != null)
            {
                btnSignA.onClick.Invoke();
                btnSignA.onClick.Invoke(); // second click in same frame MUST be ignored!
            }
            AssertEq(signBefore + 1, app.SignClickCount, "Debounce.DoubleSignIgnored");

            // Now run the Demo 30 driving sequence for screenshots 04..13!
            app.SelectPaymentMode(PaymentMode.DemoDay30);
            app.StartTrip(ContractId.A);
            yield return WaitFrames(8);
            Assert(app.TripState.IsDriving, "Drive.Started");
            AssertEq(CargoStage.Empty, app.TripState.Cargo, "Drive.StartsEmpty");
            yield return Capture("04_driving_start_zh_1280x720.png");

            // Start FPS measurement during real 3D driving
            _fpsFrames = 0;
            _fpsAccum = 0f;

            // Real InputSystem keyboard drive test: push forward W + wait
            Vector3 startPos = app.Truck.transform.position;
            yield return DriveWithRealKey(Key.W, 1.4f);
            float moved = Vector3.Distance(startPos, app.Truck.transform.position);
            _logs.Add($"METRIC: RealInputDriveDistance={moved:0.00}m");
            Assert(moved > 5.0f, "RealInput.TruckMovesForward");

            // Reverse test with S key
            Vector3 beforeRev = app.Truck.transform.position;
            yield return DriveWithRealKey(Key.S, 0.8f);
            Assert(app.Truck.ForwardSpeed < -0.1f || Vector3.Distance(beforeRev, app.Truck.transform.position) > 0.5f, "RealInput.TruckReverses");

            // 4) Strict 3D Wall Collision test: hit=1, hold 2.5s STILL=1, reverse away & re-hit=2, 0 extra money penalty!
            app.Truck.Teleport(new Vector3(0f, 0f, -38.5f), Quaternion.Euler(0f, 180f, 0f)); // Facing PerimeterWall_South at Z=-42.8
            yield return WaitFrames(2);
            int cBefore = app.TripState.CollisionCount;
            yield return DriveWithRealKey(Key.W, 1.0f);
            int cAfterHit = app.TripState.CollisionCount;
            // Hold W continuously pressed into the EXACT same wall for 2.5s (> 1.2s cooldown!) -> MUST STAY EXACTLY 1!
            yield return DriveWithRealKey(Key.W, 2.5f);
            int cAfterHold = app.TripState.CollisionCount;
            // Now genuinely reverse away (S for 1.0s -> >3m separation), then drive forward (W for 2.2s) to truly reach & hit the wall again -> MUST BECOME 2!
            yield return DriveWithRealKey(Key.S, 1.0f);
            float sepFromWall = Mathf.Abs(app.Truck.transform.position.z - (-42.2f));
            yield return DriveWithRealKey(Key.W, 2.2f);
            int cAfterReHit = app.TripState.CollisionCount;
            _logs.Add($"METRIC: CollisionCount before={cBefore} afterHit={cAfterHit} afterHold2.5s={cAfterHold} sepDist={sepFromWall:0.00}m endZ={app.Truck.transform.position.z:0.00} afterReHit={cAfterReHit}");
            AssertEq(1, cAfterHit, "Physics.WallCollisionFirstHitIs1");
            AssertEq(1, cAfterHold, "Physics.HoldAgainstSameWall2.5sStays1");
            AssertEq(2, cAfterReHit, "Physics.SeparateAndReHitCounts2");
            AssertEq(0, app.TripState.BuildComparison().A_Day30.CapitalFeeTotal - 10, "Physics.NoExtraMoneyPenalty");
            yield return Capture("05_collision_toast_zh_1280x720.png");

            // 5) Wrong-Station test (Port before Warehouse -> blocked + warning toast!)
            app.RestartTrip();
            AssertEq(0, app.TripState.CollisionCount, "Restart.ClearsCollisions");
            Assert(app.TripState.ElapsedSeconds < 1.0, "Restart.ClearsTimer");
            app.Truck.Teleport(new Vector3(26f, 0f, 28f), Quaternion.Euler(0f, 90f, 0f));
            yield return DriveWithRealKey(Key.W, 1.0f);
            yield return WaitFrames(4);
            Assert(!app.TripState.PortDone, "Checkpoint.BlocksSkipToPort");
            Assert(app.TripState.WrongStationCount >= 1, "Checkpoint.WrongStationCounted");
            AssertEq(CargoStage.Empty, app.TripState.Cargo, "Checkpoint.CargoStillEmpty");
            yield return Capture("06_wrong_station_zh_1280x720.png");

            // 6) Full legitimate route checkpoints via real driving!
            // ① Warehouse
            app.RestartTrip();
            app.Truck.Teleport(new Vector3(52f, 0f, -15f), Quaternion.Euler(0f, 0f, 0f));
            yield return DriveWithRealKey(Key.W, 1.1f);
            yield return WaitFrames(6);
            Assert(app.TripState.WarehouseDone, "Checkpoint.WarehouseReached");
            AssertEq(CargoStage.LoadedDurian, app.TripState.Cargo, "Cargo.SwappedToDurianCrates");
            yield return Capture("07_warehouse_loaded_zh_1280x720.png");

            // ② Quarantine (in ZH) -> verify live toast updates ZH->VI AND VI->ZH immediately!
            app.Truck.Teleport(new Vector3(-11f, 0f, 2f), Quaternion.Euler(0f, -90f, 0f));
            app.CamCtrl.SnapToTarget();
            yield return DriveWithRealKey(Key.W, 1.1f);
            yield return WaitFrames(8);
            Assert(app.TripState.QuarantineDone, "Checkpoint.QuarantineReached");
            AssertEq(CargoStage.QuarantineSealed, app.TripState.Cargo, "Cargo.SwappedToSealed");
            Assert(app.ActiveToastText.Contains("检疫通过"), "Toast.QuarantineShownInZH");
            yield return Capture("08_quarantine_sealed_zh_1280x720.png");

            // Switch ZH -> VI WHILE toast is still active! MUST immediately become Vietnamese!
            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(3);
            Assert(app.ActiveToastText.Contains("Kiểm dịch") || app.ActiveToastText.Contains("niêm phong"), "Toast.LiveUpdatedZhToVi");
            Assert(!app.ActiveToastText.Contains("检疫"), "Toast.NoLeftoverChineseInVi");
            app.Truck.Teleport(new Vector3(14f, 0f, 28f), Quaternion.Euler(0f, 90f, 0f));
            app.CamCtrl.SnapToTarget();
            yield return DriveWithRealKey(Key.W, 0.9f);
            yield return WaitFrames(4);
            yield return Capture("09_driving_port_vi_toast_updated_1280x720.png");

            // Also switch VI -> ZH WHILE toast is active! MUST immediately return to Chinese!
            app.SetLanguage(LangCode.ZH);
            yield return WaitFrames(2);
            Assert(app.ActiveToastText.Contains("检疫通过"), "Toast.LiveUpdatedViToZh");
            Assert(!app.ActiveToastText.Contains("niêm phong"), "Toast.NoLeftoverVietnameseInZh");
            yield return Capture("09b_toast_back_to_zh_1280x720.png");
            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(2);

            // 7) Pause freeze & Confirm Cancel-default test!
            double tPauseStart = app.TripState.ElapsedSeconds;
            app.SetPaused(true);
            yield return WaitFrames(15);
            Assert(Time.timeScale == 0f, "Pause.TimeScaleZero");
            Assert(Math.Abs(app.TripState.ElapsedSeconds - tPauseStart) < 0.001, "Pause.TimerFrozen");
            yield return Capture("10_pause_vi_1280x720.png");

            app.OpenConfirmQuit();
            yield return WaitFrames(4);
            var sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            Assert(sel != null && sel.name == "BtnConfirmCancel", "Confirm.CancelIsDefault");
            app.CloseConfirm();
            app.SetPaused(false);
            Assert(Time.timeScale == 1f, "Pause.Resumed");

            // 8) Windows Multi-Touch press/hold/release/focus-loss test!
            var touch = app.Truck.TouchState;
            touch.Press(TouchAction.Gas, 101);
            touch.Press(TouchAction.Right, 102);
            yield return new WaitForFixedUpdate();
            Assert(touch.Throttle > 0.5f && touch.Steer > 0.5f, "Touch.SimultaneousMultiTouch");
            touch.ReleasePointerEverywhere(102);
            Assert(touch.Steer == 0f && touch.Throttle > 0.5f, "Touch.SlideOffReleasesOnlyThatFinger");
            app.SendMessage("OnApplicationFocus", false, SendMessageOptions.DontRequireReceiver);
            yield return WaitFrames(2);
            Assert(!touch.AnyPressed && touch.Throttle == 0f && touch.Steer == 0f, "Touch.FocusLossClearsAll");

            // 9) Complete ③ Port Delivery (saves anonymous history record!)
            app.SetLanguage(LangCode.ZH);
            app.Truck.Teleport(new Vector3(26f, 0f, 28f), Quaternion.Euler(0f, 90f, 0f));
            app.CamCtrl.SnapToTarget();
            yield return DriveWithRealKey(Key.W, 1.0f);
            yield return WaitFrames(8);
            Assert(app.IsSummaryOpen, "Summary.OpenedOnPortDelivery");
            Assert(!string.IsNullOrEmpty(app.LastSessionCode), "History.SessionCodeGenerated");
            AssertEq(1, CountActiveOccurrences("阮陈金银"), "Summary.StudentNameOnceZH");
            AssertEq(1, CountActiveOccurrences("24249004"), "Summary.StudentIdOnceZH");
            yield return Capture("11_summary_a30_zh_1280x720.png");

            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(4);
            AssertEq(1, CountActiveOccurrences("阮陈金银"), "Summary.StudentNameOnceVI");
            AssertEq(1, CountActiveOccurrences("24249004"), "Summary.StudentIdOnceVI");
            yield return Capture("12_summary_a30_vi_1280x720.png");

            // Confirm NO student name / MSSV ever leaks into saved history JSON!
            string rawHist = File.Exists(PortTripHistoryService.FilePath) ? File.ReadAllText(PortTripHistoryService.FilePath, Encoding.UTF8) : "";
            Assert(!rawHist.Contains("阮陈金银") && !rawHist.Contains("24249004"), "History.NoStudentPiiSaved");

            // Verify History file exists and contains THIS newly saved session code!
            var hist = PortTripHistoryService.Load();
            Assert(hist.Count >= 1 && hist[0].SessionCode == app.LastSessionCode, "History.SavedToDisk");
            app.OpenHistory();
            yield return WaitFrames(5);
            Assert(app.IsHistoryOpen, "History.OverlayOpened");
            yield return Capture("13_history_vi_1280x720.png");
            app.CloseHistory();

            // 10) Also capture 1920x1080 projector resolution (Start ZH/VI + Driving + Summary A-Day60 ZH/VI)!
            Screen.SetResolution(1920, 1080, false);
            yield return WaitFrames(10);
            app.SetLanguage(LangCode.ZH);
            app.SelectPaymentMode(PaymentMode.UncertainPlay);
            app.ShowStartScreen();
            yield return WaitFrames(6);
            yield return Capture("14_start_auto_zh_1920x1080.png");
            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(4);
            yield return Capture("14b_start_auto_vi_1920x1080.png");
            app.SetLanguage(LangCode.ZH);

            app.StartTrip(ContractId.A);
            app.Truck.Teleport(new Vector3(10f, 0f, 28f), Quaternion.Euler(0f, 90f, 0f));
            app.Truck.SetCargoStage(CargoStage.QuarantineSealed);
            app.World.SetActiveDestination(CheckpointId.Port);
            app.CamCtrl.SnapToTarget();
            yield return WaitFrames(8);
            yield return Capture("15_driving_1920x1080.png");

            // Simulate late A60 summary (90) ZH & VI at 1920x1080
            app.StartTripWithScenario(ContractId.A, PaymentMode.UncertainPlay, PaymentScenario.LateDay60);
            app.TripState.Tick(92.5);
            app.CompleteTripInternal(saveHistory: false);
            yield return WaitFrames(6);
            yield return Capture("16_summary_a60_late_zh_1920x1080.png");
            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(4);
            yield return Capture("16b_summary_a60_late_vi_1920x1080.png");

            // 11) CONTINUOUS ZERO-TELEPORT FULL-ROUTE DRIVE TEST via TouchState (no OS polling clash, real 3D physics!)
            Screen.SetResolution(1280, 720, false);
            yield return WaitFrames(8);
            app.SetLanguage(LangCode.ZH);
            app.SelectScenario(PaymentScenario.OnTimeDay30);
            app.StartTrip(ContractId.B);
            yield return WaitFrames(4);
            var waypoints = new[]
            {
                new Vector3(48f, 0f, -26f),
                new Vector3(52f, 0f, -22f),
                new Vector3(52f, 0f, -8f),  // ① Warehouse
                new Vector3(52f, 0f, 0f),
                new Vector3(46f, 0f, 2f),
                new Vector3(-18f, 0f, 2f),  // ② Quarantine
                new Vector3(-38f, 0f, 2f),
                new Vector3(-42f, 0f, 6f),
                new Vector3(-42f, 0f, 24f),
                new Vector3(-38f, 0f, 28f),
                new Vector3(32f, 0f, 28f),  // ③ Port
            };
            float driveStart = Time.unscaledTime;
            var tc = app.Truck.TouchState;
            tc.ClearAll();
            bool reachedAll = false;
            int wpIdx = 0;
            float maxWait = 65f;
            while (Time.unscaledTime - driveStart < maxWait && !app.IsSummaryOpen)
            {
                if (wpIdx >= waypoints.Length) break;
                Vector3 to = waypoints[wpIdx] - app.Truck.transform.position;
                to.y = 0f;
                if (to.magnitude < 5.5f) { wpIdx++; continue; }
                float ang = Vector3.SignedAngle(app.Truck.transform.forward, to.normalized, Vector3.up);
                tc.ClearAll();
                tc.Press(TouchAction.Gas, 900);
                if (ang > 10f) tc.Press(TouchAction.Right, 901);
                else if (ang < -10f) tc.Press(TouchAction.Left, 902);
                yield return new WaitForFixedUpdate();
                if (app.IsSummaryOpen) { reachedAll = true; break; }
            }
            tc.ClearAll();
            yield return WaitFrames(4);
            if (app.IsSummaryOpen) reachedAll = true;
            _logs.Add($"METRIC: ContinuousNoTeleportDrive elapsed={app.TripState.ElapsedSeconds:0.0}s collisions={app.TripState.CollisionCount} wpReached={wpIdx}/{waypoints.Length} ok={reachedAll}");
            Assert(reachedAll && app.TripState.WarehouseDone && app.TripState.QuarantineDone && app.TripState.PortDone, "ContinuousDrive.CompletedAll3StationsWithoutTeleport");
            Assert(app.TripState.ElapsedSeconds <= 90.0, "ContinuousDrive.FinishedWithin90sDeadline");
            yield return Capture("17_continuous_drive_summary_b_zh_1280x720.png");

            // Self-play (UncertainPlay) resolved outcome screenshots (ZH + VI)
            app.SetLanguage(LangCode.ZH);
            app.StartTripWithScenario(ContractId.A, PaymentMode.UncertainPlay, PaymentScenario.LateDay60);
            app.TripState.Tick(64.5);
            app.CompleteTripInternal(saveHistory: false);
            yield return WaitFrames(5);
            AssertEq(95, app.LastComparison.Score, "Uncertain.ResolvedD60Score95");
            yield return Capture("18_summary_auto_d60_zh_1280x720.png");
            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(4);
            yield return Capture("19_summary_auto_d60_vi_1280x720.png");

            _avgFps = _fpsAccum > 0f ? _fpsFrames / _fpsAccum : 0f;
            _logs.Add($"METRIC: AvgDrivingFPS={_avgFps:0.0}");
            _logs.Add($"METRIC: HistoryPath={PortTripHistoryService.FilePath}");
            Finish();
        }

        void Update()
        {
            if (Time.timeScale > 0f)
            {
                _fpsFrames++;
                _fpsAccum += Time.unscaledDeltaTime;
            }
        }

        IEnumerator DriveWithRealKey(Key key, float seconds)
        {
            var origBg = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            var kb = Keyboard.current;
            if (kb == null)
            {
                kb = InputSystem.AddDevice<Keyboard>();
            }
            float elapsed = 0f;
            while (elapsed < seconds)
            {
                InputSystem.QueueStateEvent(kb, new KeyboardState(key));
                InputSystem.Update();
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            InputSystem.Update();
            InputSystem.settings.backgroundBehavior = origBg;
            yield return new WaitForFixedUpdate();
        }

        static int CountActiveOccurrences(string needle)
        {
            int count = 0;
            foreach (var tmp in FindObjectsOfType<TMPro.TextMeshProUGUI>())
            {
                if (!tmp.gameObject.activeInHierarchy || string.IsNullOrEmpty(tmp.text)) continue;
                int idx = 0;
                while ((idx = tmp.text.IndexOf(needle, idx, StringComparison.Ordinal)) >= 0)
                {
                    count++;
                    idx += needle.Length;
                }
            }
            return count;
        }

        static IEnumerator WaitFrames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        IEnumerator Capture(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_outDir, fileName);
            int w = Screen.width;
            int h = Screen.height;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            tex.Apply();
            byte[] png = tex.EncodeToPNG();
            Destroy(tex);
            File.WriteAllBytes(path, png);
            _logs.Add($"SHOT: {path} bytes={png.Length} res={w}x{h}");
        }

        void RunCoreUnitTests()
        {
            var c = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.OnTimeDay30, 60.0);
            AssertEq(-900, c.A_Day30.NetCashAtDelivery, "Unit.A30.Cash0");
            AssertEq(105, c.A_Day30.FinalProfit, "Unit.A30.Profit105");
            AssertEq(95, c.A_Day60.FinalProfit, "Unit.A60.Profit95");
            AssertEq(100, c.B_Day0.NetCashAtDelivery, "Unit.B.Cash0");
            AssertEq(100, c.B_Day0.FinalProfit, "Unit.B.Profit100");
            AssertEq(-900, c.A_Day60.Day30.CumulativeCash, "Unit.A60.Day30StillNeg900");
            AssertEq(10, c.A_Day60.Day30.AccruedCapFee, "Unit.A60.Day30Accrued10");
            AssertEq(20, c.A_Day60.Day60.AccruedCapFee, "Unit.A60.Day60Total20");

            var exact = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.OnTimeDay30, 90.0, 90.0);
            Assert(!exact.DrivingLate, "Unit.ExactDeadlineNotLate");
            AssertEq(105, exact.A_Day30.FinalProfit, "Unit.ExactDeadline105");

            var over = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.LateDay60, 90.001, 90.0);
            Assert(over.DrivingLate, "Unit.OverDeadlineLate");
            AssertEq(100, over.A_Day30.FinalProfit, "Unit.Late.A30_100");
            AssertEq(90, over.A_Day60.FinalProfit, "Unit.Late.A60_90");
            AssertEq(95, over.B_Day0.FinalProfit, "Unit.Late.B_95");

            var state = new PortTripState();
            state.StartTrip(ContractId.A, PaymentScenario.OnTimeDay30);
            AssertEq(CheckpointResult.WrongOrder, state.TryEnterCheckpoint(CheckpointId.Port, 1.0), "Unit.SkipPortBlocked");
            AssertEq(CheckpointResult.AdvancedWarehouse, state.TryEnterCheckpoint(CheckpointId.Warehouse, 2.0), "Unit.WH");
            AssertEq(CheckpointResult.AlreadyVisited, state.TryEnterCheckpoint(CheckpointId.Warehouse, 2.1), "Unit.WHDup");
            AssertEq(CheckpointResult.AdvancedQuarantine, state.TryEnterCheckpoint(CheckpointId.Quarantine, 3.0), "Unit.Q");
            AssertEq(CheckpointResult.CompletedPort, state.TryEnterCheckpoint(CheckpointId.Port, 4.0), "Unit.Port");
            AssertEq(CheckpointResult.Ignored, state.TryEnterCheckpoint(CheckpointId.Port, 4.1), "Unit.PortDup");

            AssertEq(0, PortTripHistoryCodec.Deserialize("{broken").Count, "Unit.CorruptJsonSafe");
            var rec = PortTripCalculator.ToSessionRecord("MV-TEST-0001", "2026-12-28", over, LangCode.ZH);
            var back = PortTripHistoryCodec.Deserialize(PortTripHistoryCodec.Serialize(new List<TripSessionRecord> { rec }));
            AssertEq(1, back.Count, "Unit.HistoryRoundtrip");
            AssertEq(90, back[0].Score, "Unit.HistoryScore");

            // Strict unit test for continuous wall contact anti-repeat & re-arm after separation
            var ws = new PortTripState();
            ws.StartTrip(ContractId.A, PaymentScenario.OnTimeDay30);
            Assert(ws.TryRegisterWallCollision(1.0, "WallA"), "Unit.WallHit1");
            Assert(!ws.TryRegisterWallCollision(1.5, "WallA"), "Unit.WallHold1.5sBlocked");
            Assert(!ws.TryRegisterWallCollision(5.0, "WallA"), "Unit.WallHold5.0sStillBlocked");
            ws.NotifyWallSeparated("WallA");
            Assert(ws.TryRegisterWallCollision(5.5, "WallA"), "Unit.WallReHitAfterSeparate");
            AssertEq(2, ws.CollisionCount, "Unit.WallCountExactly2");

            // Boundary checks for 70/30 UncertainPlay payment roll: 0, 69 -> D30; 70, 99 -> D60!
            AssertEq(PaymentScenario.OnTimeDay30, PortTripCalculator.ResolvePaymentRoll(0), "Unit.Roll0_D30");
            AssertEq(PaymentScenario.OnTimeDay30, PortTripCalculator.ResolvePaymentRoll(69), "Unit.Roll69_D30");
            AssertEq(PaymentScenario.LateDay60, PortTripCalculator.ResolvePaymentRoll(70), "Unit.Roll70_D60");
            AssertEq(PaymentScenario.LateDay60, PortTripCalculator.ResolvePaymentRoll(99), "Unit.Roll99_D60");
            AssertEq(PaymentScenario.OnTimeDay30, PortTripCalculator.ResolveScenarioForMode(PaymentMode.DemoDay30, 99), "Unit.Demo30Fixed");
            AssertEq(PaymentScenario.LateDay60, PortTripCalculator.ResolveScenarioForMode(PaymentMode.DemoDay60, 0), "Unit.Demo60Fixed");
        }

        void Finish()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"QA_SUMMARY: passed={_pass}, failed={_fail}, avgFps={_avgFps:0.0}");
            foreach (var l in _logs) sb.AppendLine(l);
            string reportPath = Path.Combine(_outDir, "qa_report.txt");
            File.WriteAllText(reportPath, sb.ToString(), Encoding.UTF8);
            Debug.Log($"QA_DONE: passed={_pass}, failed={_fail} -> {reportPath}");
            Application.Quit(_fail == 0 ? 0 : 1);
        }
    }
}
#endif
