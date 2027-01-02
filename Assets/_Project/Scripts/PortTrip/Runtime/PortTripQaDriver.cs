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
            AssertEq(0, CountActiveOccurrences("Nguyễn Trần Kim Ngân"), "Start.NoViNameInZH");
            AssertEq(1, CountActiveOccurrences("24249004"), "Start.StudentIdOnceZH");
            yield return Capture("01_start_auto_zh_1280x720.png");

            // Switch to VI in default UncertainPlay mode & verify FULL Vietnamese name Nguyễn Trần Kim Ngân ONCE!
            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(5);
            AssertEq(LangCode.VI, PortTripLoc.Current, "Start.SwitchedVI");
            AssertEq(1, CountActiveOccurrences("Nguyễn Trần Kim Ngân"), "Start.StudentNameOnceVI");
            AssertEq(0, CountActiveOccurrences("阮陈金银"), "Start.NoZhNameInVI");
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
            Assert(!hudTexts.Contains("阮陈金银") && !hudTexts.Contains("Nguyễn Trần Kim Ngân") && !hudTexts.Contains("24249004"), "Drive.NoIdentityInHud");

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

            // 8) Windows Multi-Touch press/hold/release/focus-loss SAFE AUTO-PAUSE test!
            var touch = app.Truck.TouchState;
            touch.Press(TouchAction.Gas, 101);
            touch.Press(TouchAction.Right, 102);
            yield return new WaitForFixedUpdate();
            Assert(touch.Throttle > 0.5f && touch.Steer > 0.5f, "Touch.SimultaneousMultiTouch");
            touch.ReleasePointerEverywhere(102);
            Assert(touch.Steer == 0f && touch.Throttle > 0.5f, "Touch.SlideOffReleasesOnlyThatFinger");
            app.SimulateFocusLossForQa();
            yield return WaitFrames(3);
            Assert(!touch.AnyPressed && touch.Throttle == 0f && touch.Steer == 0f, "Touch.FocusLossClearsAll");
            Assert(app.IsPauseOpen && Time.timeScale == 0f, "FocusLoss.SafelyAutoPaused");
            app.SetPaused(false);
            yield return WaitFrames(2);
            Assert(!app.IsPauseOpen && Time.timeScale == 1f, "FocusLoss.ResumedCleanly");

            // 8b) Verify animated cranes advance during play & FREEZE when paused, and workers >= 3!
            Assert(app.World.WorkerCount >= 3, "World.AtLeast3PortWorkers");
            float craneT0 = app.World.CraneAnimTime;
            Vector3 spreader0 = app.World.ActiveCraneSpreaderWorldPos;
            yield return new WaitForSecondsRealtime(0.45f);
            float craneT1 = app.World.CraneAnimTime;
            Vector3 spreader1 = app.World.ActiveCraneSpreaderWorldPos;
            Assert(craneT1 > craneT0 + 0.1f, "World.CraneAnimAdvancesWhilePlaying");
            Assert(Vector3.Distance(spreader0, spreader1) > 0.05f, "World.CraneSpreaderMovesWhilePlaying");
            app.SetPaused(true);
            float craneP0 = app.World.CraneAnimTime;
            yield return new WaitForSecondsRealtime(0.35f);
            Assert(Mathf.Approximately(app.World.CraneAnimTime, craneP0), "World.CraneAnimFrozenWhilePaused");
            app.SetPaused(false);
            yield return WaitFrames(2);

            // 8c) Verify Tab / Shift+Tab focus cycling!
            app.ShowStartScreen();
            yield return WaitFrames(3);
            var f0 = app.CurrentFocusedObject;
            app.CycleFocus(1);
            var f1 = app.CurrentFocusedObject;
            app.CycleFocus(-1);
            var f2 = app.CurrentFocusedObject;
            Assert(f0 != null && f1 != null && f1 != f0 && f2 == f0, "Keyboard.TabAndShiftTabCycleFocus");
            yield return Capture("01b_start_focus_ring_zh_1280x720.png");

            // 9) Complete ③ Port Delivery -> verify Panorama Celebration (~2.2s, skippable, locked score ONCE) -> Summary!
            app.SetLanguage(LangCode.ZH);
            app.SelectPaymentMode(PaymentMode.DemoDay30);
            app.SelectTripKind(TripKind.Standard);
            app.StartTrip(ContractId.A);
            app.Truck.Teleport(new Vector3(52f, 0f, -15f), Quaternion.Euler(0f, 0f, 0f));
            yield return DriveWithRealKey(Key.W, 1.0f);
            app.Truck.Teleport(new Vector3(-11f, 0f, 2f), Quaternion.Euler(0f, -90f, 0f));
            yield return DriveWithRealKey(Key.W, 1.0f);
            int savesBeforePort = app.HistorySaveCount;
            app.Truck.Teleport(new Vector3(26f, 0f, 28f), Quaternion.Euler(0f, 90f, 0f));
            app.CamCtrl.SnapToTarget();
            yield return DriveWithRealKey(Key.W, 1.0f);
            yield return WaitFrames(6);
            Assert(app.IsDeliveringBannerOpen, "Delivery.PanoramaBannerOpened");
            AssertEq(savesBeforePort + 1, app.HistorySaveCount, "Delivery.HistorySavedOnceImmediately");
            yield return new WaitForSecondsRealtime(0.95f);
            yield return Capture("10b_delivery_panorama_zh_1280x720.png");
            app.FinishDeliveryToSummary();
            yield return WaitFrames(5);
            Assert(app.IsSummaryOpen, "Summary.OpenedOnPortDelivery");
            AssertEq(savesBeforePort + 1, app.HistorySaveCount, "Delivery.SkipDoesNotDoubleSave");
            Assert(!string.IsNullOrEmpty(app.LastSessionCode), "History.SessionCodeGenerated");
            string realSavedSessionCode = app.LastSessionCode;
            AssertEq(1, CountActiveOccurrences("阮陈金银"), "Summary.StudentNameOnceZH");
            AssertEq(1, CountActiveOccurrences("24249004"), "Summary.StudentIdOnceZH");
            yield return Capture("11_summary_a30_zh_1280x720.png");

            // 9b) Verify Optional Rush Trip (45s) Start + Quarantine 2-Lane Modal (ZH/VI) + Priority vs Regular math!
            app.SetLanguage(LangCode.ZH);
            app.SelectPaymentMode(PaymentMode.DemoDay30);
            app.SelectTripKind(TripKind.Rush);
            app.ShowStartScreen();
            yield return WaitFrames(4);
            yield return Capture("19a_start_rush_zh_1280x720.png");
            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(3);
            yield return Capture("19b_start_rush_vi_1280x720.png");

            app.SetLanguage(LangCode.ZH);
            app.StartTripWithScenario(ContractId.A, PaymentMode.DemoDay30, PaymentScenario.OnTimeDay30, TripKind.Rush);
            app.TripState.Tick(26.0);
            app.Truck.Teleport(new Vector3(52f, 0f, -15f), Quaternion.Euler(0f, 0f, 0f));
            yield return DriveWithRealKey(Key.W, 1.0f);
            app.Truck.Teleport(new Vector3(-11f, 0f, 2f), Quaternion.Euler(0f, -90f, 0f));
            yield return DriveWithRealKey(Key.W, 1.0f);
            yield return WaitFrames(4);
            Assert(app.IsQuarantineChoiceOpen && Time.timeScale == 0f, "Rush.QuarantineModalOpenedAndFrozen");
            yield return Capture("20a_rush_qchoice_zh_1280x720.png");
            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(2);
            yield return Capture("20b_rush_qchoice_vi_1280x720.png");
            // Esc from QuarantineChoice opens Pause, closing Pause returns cleanly to QuarantineChoice!
            app.SetPaused(true);
            yield return WaitFrames(2);
            Assert(app.IsPauseOpen && !app.IsQuarantineChoiceOpen, "Rush.PauseFromQuarantineChoice");
            app.SetPaused(false);
            yield return WaitFrames(2);
            Assert(app.IsQuarantineChoiceOpen && Time.timeScale == 0f, "Rush.ResumeReturnsToQuarantineChoice");
            // Choose Priority (-2, +0s), verify single apply!
            app.ChooseQuarantineLane(QuarantineLane.Priority);
            app.ChooseQuarantineLane(QuarantineLane.Priority); // duplicate MUST be ignored!
            AssertEq(2, app.TripState.ExpressFee, "Rush.PriorityFeeAppliedExactlyOnce");
            AssertEq(QuarantineLane.Priority, app.TripState.SelectedLane, "Rush.PriorityLaneRecorded");
            app.CompleteTripInternal(saveHistory: false);
            yield return WaitFrames(5);
            AssertEq(103, app.LastComparison.Score, "Rush.PriorityOnTimeA30Score103");
            AssertEq(-902, app.LastComparison.A_Day30.NetCashAtDelivery, "Rush.PriorityDay0CashNeg902");
            app.SetLanguage(LangCode.ZH);
            yield return WaitFrames(3);
            yield return Capture("21a_rush_summary_priority_zh_1280x720.png");
            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(3);
            yield return Capture("21b_rush_summary_priority_vi_1280x720.png");
            // Restart keeps A scenario & resets Rush lane/fee!
            app.RestartTrip();
            AssertEq(0, app.TripState.ExpressFee, "Rush.RestartResetsExpressFee");
            AssertEq(QuarantineLane.None, app.TripState.SelectedLane, "Rush.RestartResetsLane");
            AssertEq(TripKind.Rush, app.TripState.Kind, "Rush.RestartKeepsRushKind");
            AssertEq(PaymentScenario.OnTimeDay30, app.TripState.Scenario, "Rush.RestartKeepsScenario");
            app.SelectTripKind(TripKind.Standard);
            app.CompleteTripInternal(saveHistory: false);
            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(2);
            app.RenderSummary(PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.OnTimeDay30, 60.0), "QA-A30", false);
            yield return WaitFrames(4);

            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(4);
            AssertEq(1, CountActiveOccurrences("Nguyễn Trần Kim Ngân"), "Summary.StudentNameOnceVI");
            AssertEq(0, CountActiveOccurrences("阮陈金银"), "Summary.NoZhNameInVI");
            AssertEq(1, CountActiveOccurrences("24249004"), "Summary.StudentIdOnceVI");
            yield return Capture("12_summary_a30_vi_1280x720.png");

            // Confirm NO student name (neither ZH nor VI) / MSSV ever leaks into saved history JSON!
            string rawHist = File.Exists(PortTripHistoryService.FilePath) ? File.ReadAllText(PortTripHistoryService.FilePath, Encoding.UTF8) : "";
            Assert(!rawHist.Contains("阮陈金银") && !rawHist.Contains("Nguyễn Trần Kim Ngân") && !rawHist.Contains("24249004"), "History.NoStudentPiiSaved");

            // Verify History file exists and contains THIS newly saved session code (not overwritten by QA-PREVIEW)!
            var hist = PortTripHistoryService.Load();
            Assert(hist.Count >= 1 && hist[0].SessionCode == realSavedSessionCode, "History.SavedToDisk");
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
            while (Time.unscaledTime - driveStart < maxWait && !app.IsSummaryOpen && !app.IsDeliveringBannerOpen)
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
                if (app.IsSummaryOpen || app.IsDeliveringBannerOpen) { reachedAll = true; break; }
            }
            tc.ClearAll();
            if (app.IsDeliveringBannerOpen) { reachedAll = true; app.FinishDeliveryToSummary(); }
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
                // NEVER hang on WaitForFixedUpdate if Pause or QuarantineChoice freezes Time.timeScale == 0!
                if (Time.timeScale == 0f) break;
                InputSystem.QueueStateEvent(kb, new KeyboardState(key));
                InputSystem.Update();
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
            }
            InputSystem.QueueStateEvent(kb, new KeyboardState());
            InputSystem.Update();
            InputSystem.settings.backgroundBehavior = origBg;
            if (Time.timeScale > 0f) yield return new WaitForFixedUpdate();
            else yield return null;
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

            // r5 Rush 45s math: arriving at 20s -> Regular (20+12+12=44s, fee 0) beats Priority (-2) by +2!
            // Arriving at 26s -> Priority (26+12=38s, fee 2) beats Regular (26+12+12=50s, late 5) by +3!
            var rushReg20 = PortTripCalculator.CompareTrip(ContractId.B, PaymentScenario.OnTimeDay30, 44.0, 45.0, 0, 0, 0, TripKind.Rush, QuarantineLane.Regular, 12.0, 0);
            var rushPri20 = PortTripCalculator.CompareTrip(ContractId.B, PaymentScenario.OnTimeDay30, 32.0, 45.0, 0, 0, 0, TripKind.Rush, QuarantineLane.Priority, 0.0, 2);
            AssertEq(100, rushReg20.Score, "Unit.Rush20s.RegularWins100");
            AssertEq(98, rushPri20.Score, "Unit.Rush20s.Priority98");
            Assert(rushReg20.Score - rushPri20.Score == 2, "Unit.Rush20s.RegBeatsPriBy2");

            var rushReg26 = PortTripCalculator.CompareTrip(ContractId.B, PaymentScenario.OnTimeDay30, 50.0, 45.0, 0, 0, 0, TripKind.Rush, QuarantineLane.Regular, 12.0, 0);
            var rushPri26 = PortTripCalculator.CompareTrip(ContractId.B, PaymentScenario.OnTimeDay30, 38.0, 45.0, 0, 0, 0, TripKind.Rush, QuarantineLane.Priority, 0.0, 2);
            AssertEq(95, rushReg26.Score, "Unit.Rush26s.RegularLate95");
            AssertEq(98, rushPri26.Score, "Unit.Rush26s.PriorityWins98");
            Assert(rushPri26.Score - rushReg26.Score == 3, "Unit.Rush26s.PriBeatsRegBy3");

            // Exact Rush 45s boundary checks requested: 33.0+12.0=45.0 NOT late; 33.01+12.0=45.01 LATE!
            var rushExact45 = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.OnTimeDay30, 33.0 + 12.0, 45.0, 0, 0, 0, TripKind.Rush, QuarantineLane.Regular, 12.0, 0);
            Assert(!rushExact45.DrivingLate, "Unit.RushExact45_NotLate");
            AssertEq(105, rushExact45.A_Day30.FinalProfit, "Unit.RushExact45_A30_105");
            AssertEq(95, rushExact45.A_Day60.FinalProfit, "Unit.RushExact45_A60_95");
            AssertEq(100, rushExact45.B_Day0.FinalProfit, "Unit.RushExact45_B_100");

            var rushOver45 = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.OnTimeDay30, 33.01 + 12.0, 45.0, 0, 0, 0, TripKind.Rush, QuarantineLane.Regular, 12.0, 0);
            Assert(rushOver45.DrivingLate, "Unit.RushOver45_01_Late");
            AssertEq(100, rushOver45.A_Day30.FinalProfit, "Unit.RushOver45_A30_100");
            AssertEq(90, rushOver45.A_Day60.FinalProfit, "Unit.RushOver45_A60_90");
            AssertEq(95, rushOver45.B_Day0.FinalProfit, "Unit.RushOver45_B_95");

            // Priority (ExpressFee=2): on-time A30/A60/B = 103/93/98; late = 98/88/93; Day 0 cash A late = -907!
            var rushPriOnTime = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.OnTimeDay30, 45.0, 45.0, 0, 0, 0, TripKind.Rush, QuarantineLane.Priority, 0.0, 2);
            Assert(!rushPriOnTime.DrivingLate, "Unit.RushPriOnTime_NotLate");
            AssertEq(103, rushPriOnTime.A_Day30.FinalProfit, "Unit.RushPriOnTime_A30_103");
            AssertEq(93, rushPriOnTime.A_Day60.FinalProfit, "Unit.RushPriOnTime_A60_93");
            AssertEq(98, rushPriOnTime.B_Day0.FinalProfit, "Unit.RushPriOnTime_B_98");

            // Rush Day 0 cash check: Priority + Late = -900 - 2 - 5 = -907 (A), +100 - 2 - 5 = +93 (B)
            var rushPriLate = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.OnTimeDay30, 46.0, 45.0, 0, 0, 0, TripKind.Rush, QuarantineLane.Priority, 0.0, 2);
            AssertEq(-907, rushPriLate.A_Day30.NetCashAtDelivery, "Unit.Rush.PriLateCash0_A_Neg907");
            AssertEq(93, rushPriLate.B_Day0.NetCashAtDelivery, "Unit.Rush.PriLateCash0_B_93");
            AssertEq(98, rushPriLate.A_Day30.FinalProfit, "Unit.RushPriLate_A30_98");
            AssertEq(88, rushPriLate.A_Day60.FinalProfit, "Unit.RushPriLate_A60_88");
            AssertEq(93, rushPriLate.B_Day0.FinalProfit, "Unit.RushPriLate_B_93");

            // Single-apply latch on TryChooseQuarantineLane + Restart resets lane/fee
            var rs = new PortTripState();
            rs.StartTrip(ContractId.A, PaymentMode.DemoDay30, PaymentScenario.OnTimeDay30, 45.0, TripKind.Rush);
            rs.TryEnterCheckpoint(CheckpointId.Warehouse, 1.0);
            rs.BeginQuarantineChoice();
            Assert(rs.TryChooseQuarantineLane(QuarantineLane.Priority), "Unit.Rush.LaneFirstApplyOk");
            Assert(!rs.TryChooseQuarantineLane(QuarantineLane.Regular), "Unit.Rush.LaneSecondApplyBlocked");
            AssertEq(2, rs.ExpressFee, "Unit.Rush.ExpressFeeExactly2");
            rs.RestartCurrentTrip();
            AssertEq(0, rs.ExpressFee, "Unit.Rush.RestartClearsFee");
            AssertEq(QuarantineLane.None, rs.SelectedLane, "Unit.Rush.RestartClearsLane");
            AssertEq(PaymentScenario.OnTimeDay30, rs.Scenario, "Unit.Rush.RestartKeepsScenario");

            // Backwards-compat: old r4 camelCase JSON without Rush/ExpressFee fields loads cleanly!
            string legacyJson = "{\"version\":1,\"records\":[{\"sessionCode\":\"MV-OLD-0001\",\"savedAtIso\":\"2026-12-28\",\"contract\":\"A\",\"paymentScenario\":\"D30\",\"drivingLate\":false,\"elapsedSeconds\":60,\"deadlineSeconds\":90,\"collisionCount\":0,\"wrongStationCount\":0,\"collisionTimeLostSeconds\":0,\"cashAtDelivery\":-900,\"receivableAtDelivery\":1015,\"capitalFee\":10,\"drivingLatePenalty\":0,\"finalProfit\":105,\"score\":105,\"lang\":\"ZH\"}]}";
            var legList = PortTripHistoryCodec.Deserialize(legacyJson);
            AssertEq(1, legList.Count, "Unit.LegacyR4JsonLoads");
            if (legList.Count > 0)
            {
                AssertEq(0, legList[0].ExpressFee, "Unit.LegacyR4ExpressFeeZero");
                AssertEq("STD", legList[0].TripKind, "Unit.LegacyR4TripKindStd");
                AssertEq(105, legList[0].FinalProfit, "Unit.LegacyR4Profit105");
            }

            // Cross-check against a COPY of the real Run8_r4/qa_history.json (never touches original!)
            string r4RealPath = Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "Artifacts/PortTripQA/Run8_r4/qa_history.json"));
            if (File.Exists(r4RealPath))
            {
                string copyPath = Path.Combine(_outDir, "r4_copy_verify.json");
                File.Copy(r4RealPath, copyPath, overwrite: true);
                string origOverride = PortTripHistoryService.CustomPathOverride;
                PortTripHistoryService.CustomPathOverride = copyPath;
                var loadedR4 = PortTripHistoryService.Load();
                AssertEq(2, loadedR4.Count, "Unit.RealR4CopyHas2Records");
                if (loadedR4.Count == 2)
                {
                    AssertEq("MV-20261228-YAWK", loadedR4[0].SessionCode, "Unit.RealR4CopyRec0IsB");
                    AssertEq(0, loadedR4[0].ExpressFee, "Unit.RealR4CopyRec0ExpressFee0");
                    AssertEq("MV-20261228-TGLD", loadedR4[1].SessionCode, "Unit.RealR4CopyRec1IsA");
                    AssertEq(105, loadedR4[1].FinalProfit, "Unit.RealR4CopyRec1Profit105");
                }
                var rushSave = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.OnTimeDay30, 38.0, 45.0, 0, 0, 0, TripKind.Rush, QuarantineLane.Priority, 0.0, 2);
                PortTripHistoryService.SaveNew(rushSave, LangCode.ZH);
                var afterSave = PortTripHistoryService.Load();
                AssertEq(3, afterSave.Count, "Unit.RealR4CopySavePreservesOldRecords");
                AssertEq(2, afterSave[0].ExpressFee, "Unit.RealR4CopyNewRecIsRushPri");
                AssertEq("MV-20261228-YAWK", afterSave[1].SessionCode, "Unit.RealR4CopyOldBPreserved");
                AssertEq("MV-20261228-TGLD", afterSave[2].SessionCode, "Unit.RealR4CopyOldAPreserved");
                PortTripHistoryService.CustomPathOverride = origOverride;
            }
            else
            {
                _logs.Add($"NOTE: Real r4 file not found at {r4RealPath}");
            }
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
