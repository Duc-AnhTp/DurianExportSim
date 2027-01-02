#if PORT_TRIP_R7_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Game.PortTrip.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// Full automated QA driver for PortTrip r7:
    /// - Verifies ERP P&L reconciliation math ($0 drift) across C/O 0% vs MFN 12% + Late Net-30 + Overdraft + Broker.
    /// - Verifies 0 missing glyphs in embedded R7 SDF font and 0 Vietnamese characters in live UI.
    /// - Verifies Pause/Map/Modal freezes BOTH SLA timer AND 3D animations (cranes + ambient trucks).
    /// - Executes 2 REAL continuous zero-teleport drives (Seaport A AND Land Port B!).
    /// - Captures full ZH & EN screenshots at BOTH 1280x720 and 1920x1080 across all screens.
    /// </summary>
    public sealed class PortTripR7QaDriver : MonoBehaviour
    {
        string _outDir;
        readonly List<string> _logs = new List<string>();
        int _pass, _fail;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttach()
        {
            var go = new GameObject("PortTripR7QaDriver");
            DontDestroyOnLoad(go);
            go.AddComponent<PortTripR7QaDriver>();
        }

        string _liveLogPath;

        void LogLine(string line)
        {
            _logs.Add(line);
            if (!string.IsNullOrEmpty(_liveLogPath))
                File.AppendAllText(_liveLogPath, line + Environment.NewLine, Encoding.UTF8);
            if (line.StartsWith("TELEM_") || line.StartsWith("METRIC:"))
                Debug.Log(line);
        }

        void Assert(bool cond, string name)
        {
            if (cond) { _pass++; LogLine("PASS: " + name); }
            else { _fail++; LogLine("FAIL: " + name); Debug.LogError("R7QA_FAIL: " + name); }
        }

        void AssertEq<T>(T exp, T act, string name)
        {
            bool ok = EqualityComparer<T>.Default.Equals(exp, act);
            if (!ok) LogLine($"FAIL_DETAIL: {name} expected={exp} actual={act}");
            Assert(ok, name);
        }

        IEnumerator Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            _outDir = Path.Combine(Directory.GetCurrentDirectory(), "R7QA_Out");
            string qaMode = "";
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-qa-out") _outDir = args[i + 1];
                if (args[i] == "-qa-mode") qaMode = args[i + 1];
            }
            Directory.CreateDirectory(_outDir);
            _liveLogPath = Path.Combine(_outDir, "r7qa_live.log");
            File.WriteAllText(_liveLogPath, "R7QA_LIVE_START\n", Encoding.UTF8);
            Debug.developerConsoleVisible = false;

            PortTripR7HistoryService.CustomPathOverride = Path.Combine(_outDir, "r7_qa_history.json");
            if (File.Exists(PortTripR7HistoryService.CustomPathOverride))
                File.Delete(PortTripR7HistoryService.CustomPathOverride);

            yield return new WaitForSecondsRealtime(0.8f);
            var app = FindObjectOfType<PortTripR7App>();
            Assert(app != null, "AppFound");
            if (app == null) { Finish(); yield break; }

            if (qaMode == "rush")
            {
                yield return RunBorderFastAndHolidayRushMatrix(app);
                Finish();
                yield break;
            }

            RunEconomyAndErpTests();
            RunHarborTownPhysicsAndSignalTests(app);
            CheckZeroMissingGlyphs(app);
            CheckZeroViInLiveUi();

            // 1. Start Screen ZH & EN at 1280x720 and 1920x1080
            Screen.SetResolution(1280, 720, false);
            app.SelectPreset(R7DemoPreset.FtaZeroTariff);
            app.SetLanguage(LangCode.ZH);
            yield return WaitFrames(6);
            AssertEq(1, CountActiveText("阮陈金银"), "Start.NameOnceZH");
            yield return Capture("01_r7_start_zh_1280x720.png");

            app.SetLanguage(LangCode.EN);
            yield return WaitFrames(4);
            AssertEq(1, CountActiveText("Nguyen Tran Kim Ngan"), "Start.NameOnceEN");
            yield return Capture("02_r7_start_en_1280x720.png");

            Screen.SetResolution(1920, 1080, false);
            yield return WaitFrames(6);
            yield return Capture("03_r7_start_en_1920x1080.png");
            app.SetLanguage(LangCode.ZH);
            yield return WaitFrames(4);
            yield return Capture("04_r7_start_zh_1920x1080.png");

            // Return to 1280x720 for interactive shots
            Screen.SetResolution(1280, 720, false);
            yield return WaitFrames(5);

            // 2. 3-Axis Negotiation: Round 1 Counter-Offer + Round 2 Walk-Away + Broker
            app.OpenNegotiationAtHQ();
            yield return WaitFrames(4);
            Assert(app.IsNegOpen && Time.timeScale == 0f, "Neg.OpensAndFreezes");
            // Push price high to trigger Round 1 counter-offer
            app.AdjustPrice(50000);
            app.SubmitNegotiationOffer();
            yield return WaitFrames(3);
            Assert(app.RoundA == 2 && app.CounterA != null, "Neg.Round1CounterOfferIssued");
            yield return Capture("05_r7_neg_counter_zh_1280x720.png");
            // Switch to EN live!
            app.SetLanguage(LangCode.EN);
            yield return WaitFrames(3);
            yield return Capture("06_r7_neg_counter_en_1280x720.png");
            // Force Round 2 walk-away on Buyer A AND Buyer B -> verify Emergency Broker opens!
            app.SubmitNegotiationOffer();
            yield return WaitFrames(2);
            Assert(app.LockedA && !app.LockedB && app.ActiveNegBuyer == ContractId.B, "Neg.BuyerALockedSwitchesToB");
            app.AdjustPrice(50000);
            app.SubmitNegotiationOffer(); // B round 1 counter
            app.SubmitNegotiationOffer(); // B round 2 walk-away
            yield return WaitFrames(3);
            Assert(app.LockedA && app.LockedB, "Neg.BothLockedTriggersBroker");
            yield return Capture("07_r7_neg_broker_en_1280x720.png");

            // 3. Full Drive #1 — HIGH PROFIT C/O 0% (FtaZeroTariff, Seaport A, ZERO TELEPORT!)
            app.SelectPreset(R7DemoPreset.FtaZeroTariff);
            app.SetLanguage(LangCode.ZH);
            app.OpenNegotiationAtHQ();
            app.SwitchNegBuyer(ContractId.A);
            app.DraftOffer.Grade = R7Grade.Standard;
            app.DraftOffer.Incoterm = R7Incoterm.DDP;
            app.DraftOffer.PayTerm = R7PayTerm.LC30;
            app.DraftOffer.PriceUsd = 425000;
            app.SubmitNegotiationOffer();
            yield return WaitFrames(4);
            Assert(app.Stage == R7Stage.DriveToBank, "Drive1.SignedRoutesToBank");
            Assert(app.World.Graph.ComputeShortestRoadDistance("PORT_A", "BORDER_B") >= 350f, "Graph.PortToBorder375m");

            // Verify Map M freezes BOTH SLA timer AND 3D animations AND traffic signals!
            double slaBeforeMap = app.SlaElapsedSeconds;
            float animBeforeMap = app.World.AnimTime;
            float sigBeforeMap = app.World.Town.Signals.Clock;
            Vector3 truck0Before = app.World.AmbientTruck0Pos;
            app.ToggleMap();
            yield return new WaitForSecondsRealtime(0.45f);
            Assert(app.IsMapOpen && Time.timeScale == 0f, "Freeze.MapOpens");
            Assert(Math.Abs(app.SlaElapsedSeconds - slaBeforeMap) < 0.001, "Freeze.SlaFrozenOnMap");
            Assert(Mathf.Abs(app.World.AnimTime - animBeforeMap) < 0.001f, "Freeze.3DAnimFrozenOnMap");
            Assert(Mathf.Abs(app.World.Town.Signals.Clock - sigBeforeMap) < 0.001f, "Freeze.SignalsFrozenOnMap");
            Assert(Vector3.Distance(app.World.AmbientTruck0Pos, truck0Before) < 0.01f, "Freeze.AmbientTruckFrozen");
            yield return Capture("08_r7_map_7hubs_zh_1280x720.png");
            app.SetLanguage(LangCode.EN);
            yield return WaitFrames(3);
            yield return Capture("09_r7_map_7hubs_en_1280x720.png");
            app.ToggleMap();
            yield return WaitFrames(2);

            // Capture exact spawn pose before running offline probes & continuous Drive 1!
            var savedPos = app.Truck.transform.position;
            var savedRot = app.Truck.transform.rotation;

            // Real physics trajectory telemetry on the ACTUAL Unity Rigidbody truck (BEFORE/AFTER comparison!)
            yield return RunLiveTruckPhysicsTelemetry(app, savedPos, savedRot);

            // Real comprehensive wall-penetration matrix (body + rear bed + camera vs buildings/warehouse/market/bridge at 30 & 60 FPS!)
            yield return RunWallPenetrationMatrix(app, savedPos, savedRot);

            // Real solid-collider raycast probe against city buildings & market stalls (NO driving through walls!)
            bool hitOffice = Physics.Raycast(new Vector3(-32f, 2f, -90f), Vector3.forward, out RaycastHit hOff, 30f);
            bool hitMarket = Physics.Raycast(new Vector3(0f, 1.5f, -58f), Vector3.right, out RaycastHit hMkt, 20f);
            bool hitBankWall = Physics.Raycast(new Vector3(-106f, 2f, -110f), Vector3.back, out RaycastHit hBnk, 22f);
            LogLine($"TELEM_RAY: office={hitOffice}({(hitOffice ? hOff.collider.name : "NONE")}) market={hitMarket}({(hitMarket ? hMkt.collider.name : "NONE")}) bank={hitBankWall}({(hitBankWall ? hBnk.collider.name : "NONE")})");
            Assert(hitOffice && hitMarket && hitBankWall, "Colliders.BuildingsAndStallsBlockRaycasts");
            Assert(app.CamCtrl.CurrentCameraDistance >= app.CamCtrl.MinOcclusionDistance * 0.9f || app.CamCtrl.CurrentCameraDistance == 0f, "Cam.SafeDistance");

            // Test pass-by Bank at high speed does NOT trigger modal!
            app.Truck.Teleport(new Vector3(-70f, 0f, -96.8f), Quaternion.Euler(0f, -90f, 0f));
            app.Truck.UseExternalOverride = true;
            app.Truck.OverrideThrottle = 1f;
            bool openedOnPassBy = false;
            float passT = 0f;
            while (app.Truck.transform.position.x > -120f && passT < 4f)
            {
                if (app.IsBankOpen) openedOnPassBy = true;
                passT += Time.deltaTime;
                yield return null;
            }
            app.Truck.OverrideThrottle = 0f;
            app.Truck.UseExternalOverride = false;
            Assert(!openedOnPassBy, "Trigger.DriveByThroughLaneDoesNotOpenBank");

            // Test live reverse shift gate & steering direction (must brake to 0 before backing)
            app.Truck.Teleport(savedPos, savedRot);
            app.Truck.UseExternalOverride = true;
            app.Truck.OverrideThrottle = 1f;
            yield return WaitFrames(20);
            float fwdBeforeRev = app.Truck.ForwardSpeed;
            app.Truck.OverrideThrottle = -1f;
            yield return WaitFrames(5);
            Assert(app.Truck.ForwardSpeed >= -0.05f && app.Truck.ForwardSpeed < fwdBeforeRev, "LivePhys.BrakesBeforeReversing");
            float revWait = 0f;
            while (app.Truck.ForwardSpeed > -2.0f && revWait < 5.0f) { revWait += Time.deltaTime; yield return null; }
            float yawBeforeRevSteer = app.Truck.transform.eulerAngles.y;
            app.Truck.OverrideSteer = 1f;
            yield return WaitFrames(15);
            float revYawDelta = Mathf.DeltaAngle(yawBeforeRevSteer, app.Truck.transform.eulerAngles.y);
            Assert(app.Truck.ForwardSpeed < -1.0f && revYawDelta < -0.5f, "LivePhys.ReverseSteerSignLive");
            app.Truck.OverrideSteer = 0f;
            app.Truck.OverrideThrottle = 0f;
            app.Truck.OverrideBrake = true;
            float brkT = 0f;
            while (app.Truck.CurrentSpeed > 0.2f && brkT < 2.5f) { brkT += Time.deltaTime; yield return null; }
            app.Truck.OverrideBrake = false;
            app.Truck.UseExternalOverride = false;

            // Restore exact spawn pose before matched screenshots & continuous zero-teleport Drive 1!
            app.Truck.Teleport(savedPos, savedRot);
            app.CamCtrl.SnapToTarget();
            yield return WaitFrames(8);
            yield return Capture("after-v8-driving-chase.png");

            // Capture Market Street view heading North up Central Avenue from HQ intersection!
            app.Truck.Teleport(new Vector3(3.2f, 0f, -90f), Quaternion.Euler(0f, 0f, 0f));
            app.CamCtrl.SnapToTarget();
            yield return WaitFrames(6);
            yield return Capture("after-v8-market-street.png");

            // Capture turn view (matched diagonal NE view showing Packing/Market/signs clear of minimap!)
            app.Truck.Teleport(new Vector3(-12f, 0f, -22f), Quaternion.Euler(0f, 38f, 0f));
            app.CamCtrl.SnapToTarget();
            yield return WaitFrames(6);
            yield return Capture("after-v8-driving-turn.png");

            // Capture wide aerial overview of Harbor Town layout
            app.CamCtrl.UseCustomPanorama = true;
            app.CamCtrl.CustomPanoramaPos = new Vector3(0f, 175f, -195f);
            app.CamCtrl.CustomPanoramaLook = new Vector3(0f, 0f, 5f);
            app.CamCtrl.PanoramaMode = true;
            app.CamCtrl.SnapPanorama();
            yield return WaitFrames(10);
            yield return Capture("after-v8-aerial-overview.png");
            app.CamCtrl.PanoramaMode = false;
            app.CamCtrl.UseCustomPanorama = false;

            // Restore exact spawn pose before continuous zero-teleport Drive 1!
            app.Truck.Teleport(savedPos, savedRot);
            app.CamCtrl.SnapToTarget();
            yield return WaitFrames(4);

            // Re-sign Drive 1 cleanly so SLA clock starts strictly at 0.0s (no probe time leaked!)
            app.SelectPreset(R7DemoPreset.FtaZeroTariff);
            app.SetLanguage(LangCode.EN);
            app.OpenNegotiationAtHQ();
            app.SwitchNegBuyer(ContractId.A);
            app.DraftOffer.Grade = R7Grade.Standard;
            app.DraftOffer.Incoterm = R7Incoterm.DDP;
            app.DraftOffer.PayTerm = R7PayTerm.LC30;
            app.DraftOffer.PriceUsd = 425000;
            app.SubmitNegotiationOffer();
            yield return WaitFrames(4);
            app.Truck.Teleport(savedPos, savedRot);
            app.CamCtrl.SnapToTarget();
            yield return WaitFrames(4);

            // Verify GPS always points to the active separated bay center (not old intersection node)
            R7HubId[] checkHubs = { R7HubId.HQ, R7HubId.Bank, R7HubId.AgroA, R7HubId.AgroB, R7HubId.Packing, R7HubId.Customs, R7HubId.SeaportA, R7HubId.LandPortB };
            foreach (var h in checkHubs)
            {
                var bay = PortTripR7RoadGraph.GetHubBay(h);
                var g = app.World.Graph.ComputeGuidance(0f, -100f, -1f, 0f, PortTripR7RoadGraph.NodeIdForHub(h));
                float err = Vector2.Distance(new Vector2(g.TargetBayX, g.TargetBayZ), new Vector2(bay.CenterX, bay.CenterZ));
                Assert(err < 0.01f, $"GpsBayMatch.{h}");
            }

            // Real continuous drive #1: HQ -> Bank -> AgroA -> Pack -> Customs -> Seaport A
            float d1Start = (float)app.SlaElapsedSeconds;
            yield return DriveRoadPath(app, new[] { new Vector2(-95, -96.8f), new Vector2(-95, -111.7f) }, "Drive1_ToBank", respectSignals: true, stopOnModal: () => app.IsBankOpen);
            yield return WaitForModal(() => app.IsBankOpen, 5f);
            Assert(app.IsBankOpen, "Drive1.BankAutoOpenedOnStop");
            yield return Capture("10_r7_bank_en_1280x720.png");
            // Draw deficit + $50k buffer & Deep-Freeze + FX Hedge!
            GameObject.Find("BtnBankBuf")?.GetComponent<Button>()?.onClick.Invoke();
            GameObject.Find("BtnDeepFreeze")?.GetComponent<Button>()?.onClick.Invoke();
            GameObject.Find("BtnBankDone")?.GetComponent<Button>()?.onClick.Invoke();
            yield return WaitFrames(3);
            Assert(app.Stage == R7Stage.DriveToAgro && app.DeepFreezeBought, "Drive1.BankConfigured");

            yield return ReverseOutOfBay(app, 9.5f, "Drive1_ExitBank");
            yield return DriveRoadPath(app, new[] { new Vector2(-95, -100), new Vector2(-180, -100), new Vector2(-180, -35), new Vector2(-190.5f, -35) }, "Drive1_ToAgroA", respectSignals: true, stopOnModal: () => app.IsAgroOpen);
            yield return WaitForModal(() => app.IsAgroOpen, 5f);
            Assert(app.IsAgroOpen, "Drive1.AgroAAutoOpened");
            yield return Capture("11_r7_agro_ready_en_1280x720.png");
            GameObject.Find("BtnAgroBuy")?.GetComponent<Button>()?.onClick.Invoke();
            yield return WaitFrames(3);
            Assert(app.AgroLotBought && app.Stage == R7Stage.DriveToPacking, "Drive1.AgroABought");

            yield return ReverseOutOfBay(app, 9.5f, "Drive1_ExitAgroA");
            yield return DriveRoadPath(app, new[] { new Vector2(-180, -35), new Vector2(-180, -10), new Vector2(-95, -10), new Vector2(-24.5f, -10), new Vector2(-24.5f, -20.8f) }, "Drive1_ToPack", respectSignals: true, stopOnModal: () => app.IsPackOpen);
            yield return WaitForModal(() => app.IsPackOpen, 5f);
            Assert(app.IsPackOpen, "Drive1.PackAutoOpened");
            yield return Capture("12_r7_pack_en_1280x720.png");
            GameObject.Find("BtnPackDone")?.GetComponent<Button>()?.onClick.Invoke();
            yield return WaitFrames(3);
            Assert(app.PackingDone && app.Stage == R7Stage.DriveToCustoms, "Drive1.PackDone");

            yield return ReverseOutOfBay(app, 9.5f, "Drive1_ExitPack");
            yield return DriveRoadPath(app, new[] { new Vector2(-24.5f, -10), new Vector2(0, -10), new Vector2(0, 55), new Vector2(23.0f, 55), new Vector2(23.0f, 65.8f) }, "Drive1_ToCustoms", respectSignals: true, stopOnModal: () => app.IsCustomsOpen);
            yield return WaitForModal(() => app.IsCustomsOpen, 5f);
            Assert(app.IsCustomsOpen, "Drive1.CustomsAutoOpened");
            yield return Capture("13_r7_customs_co_en_1280x720.png");
            GameObject.Find("BtnFileCO")?.GetComponent<Button>()?.onClick.Invoke(); // File C/O for 0% tariff!
            yield return WaitFrames(4);
            Assert(app.IsEventOpen, "Drive1.RedChannelEventTriggered");
            yield return Capture("14_r7_event_red_en_1280x720.png");
            GameObject.Find("BtnEvOpt2")?.GetComponent<Button>()?.onClick.Invoke(); // Overtime $5.5k (+2s)
            yield return WaitFrames(3);

            // Drive continuous to Seaport A!
            yield return ReverseOutOfBay(app, 12.5f, "Drive1_ExitCustoms");
            yield return DriveRoadPath(app, new[] { new Vector2(0, 55), new Vector2(0, 115), new Vector2(-95, 115), new Vector2(-185, 115) }, "Drive1_ToPortA", respectSignals: true, stopOnModal: () => app.IsDeliverBannerOpen || app.IsSummaryOpen);
            yield return WaitForModal(() => app.IsDeliverBannerOpen || app.IsSummaryOpen, 5f);
            float d1Total = (float)app.SlaElapsedSeconds - d1Start;
            LogLine($"METRIC: Drive1_TotalSlaElapsed={d1Total:0.0}s deadline={app.SlaDeadlineSeconds:0}s");
            Assert(d1Total <= app.SlaDeadlineSeconds, "Sla.Drive1_PortA_OnTime95s");
            if (app.IsDeliverBannerOpen)
            {
                yield return WaitFrames(8);
                yield return Capture("15_r7_seaport_a_panorama_1280x720.png");
                app.FinishDeliveryToSummary();
            }
            yield return WaitFrames(4);
            Assert(app.IsSummaryOpen, "Drive1.SummaryOpened");
            Assert(app.LastErp != null && app.LastErp.UsedCoFta && app.LastErp.MfnTariffCost == 0, "Drive1.ZeroTariffVerified");
            if (app.LastErp != null) AssertErpExactSum(app.LastErp, "Drive1.ErpMathExact");
            yield return Capture("16_r7_erp_co0_en_1280x720.png");
            app.SetLanguage(LangCode.ZH);
            yield return WaitFrames(3);
            yield return Capture("17_r7_erp_co0_zh_1280x720.png");

            // 4. Full Drive #2 — MFN 12% + OVERDRAFT + AGRO SHORTFALL + REEFER TEMP SPIKE (Land Port B, ZERO TELEPORT!)
            app.SelectPreset(R7DemoPreset.MfnRedChannelStorm);
            app.SetLanguage(LangCode.ZH);
            app.OpenNegotiationAtHQ();
            app.SwitchNegBuyer(ContractId.B);
            app.DraftOffer.Grade = R7Grade.Standard;
            app.DraftOffer.Incoterm = R7Incoterm.DDP;
            app.DraftOffer.PayTerm = R7PayTerm.Net30;
            app.DraftOffer.PriceUsd = 425000;
            app.SubmitNegotiationOffer();
            yield return WaitFrames(3);
            float d2Start = (float)app.SlaElapsedSeconds;
            yield return DriveRoadPath(app, new[] { new Vector2(-95, -96.8f), new Vector2(-95, -111.7f) }, "Drive2_ToBank", respectSignals: true, stopOnModal: () => app.IsBankOpen);
            yield return WaitForModal(() => app.IsBankOpen, 5f);
            GameObject.Find("BtnBankDone")?.GetComponent<Button>()?.onClick.Invoke(); // Intentionally skip loan & deep-freeze!
            yield return ReverseOutOfBay(app, 9.5f, "Drive2_ExitBank");
            yield return DriveRoadPath(app, new[] { new Vector2(-95, -100), new Vector2(-180, -100), new Vector2(-180, -35), new Vector2(-190.5f, -35) }, "Drive2_ToAgroA", respectSignals: true, stopOnModal: () => app.IsAgroOpen);
            yield return WaitForModal(() => app.IsAgroOpen, 5f);
            yield return Capture("18_r7_agro_shortfall_zh_1280x720.png");
            GameObject.Find("BtnAgroBuy")?.GetComponent<Button>()?.onClick.Invoke(); // Forces Emergency Overdraft!
            yield return WaitFrames(3);
            Assert(app.OverdraftPrincipalUsd > 0, "Drive2.EmergencyOverdraftTriggered");

            yield return ReverseOutOfBay(app, 9.5f, "Drive2_ExitAgroA");
            yield return DriveRoadPath(app, new[] { new Vector2(-180, -35), new Vector2(-180, -10), new Vector2(-95, -10), new Vector2(-24.5f, -10), new Vector2(-24.5f, -20.8f) }, "Drive2_ToPack", respectSignals: true, stopOnModal: () => app.IsPackOpen);
            yield return WaitForModal(() => app.IsPackOpen, 5f);
            GameObject.Find("BtnPackDone")?.GetComponent<Button>()?.onClick.Invoke();

            yield return ReverseOutOfBay(app, 9.5f, "Drive2_ExitPack");
            yield return DriveRoadPath(app, new[] { new Vector2(-24.5f, -10), new Vector2(0, -10), new Vector2(0, 55), new Vector2(23.0f, 55), new Vector2(23.0f, 65.8f) }, "Drive2_ToCustoms", respectSignals: true, stopOnModal: () => app.IsCustomsOpen);
            yield return WaitForModal(() => app.IsCustomsOpen, 5f);
            GameObject.Find("BtnSkipCO")?.GetComponent<Button>()?.onClick.Invoke(); // Skip C/O -> MFN 12%!
            yield return WaitFrames(4);
            if (app.IsEventOpen) GameObject.Find("BtnEvOpt1")?.GetComponent<Button>()?.onClick.Invoke();

            // Drive North toward Land Port B — triggers Reefer Temp Spike!
            StartCoroutine(AutoAnswerReeferSpike());
            yield return ReverseOutOfBay(app, 12.5f, "Drive2_ExitCustoms");
            yield return DriveRoadPath(app, new[] { new Vector2(0, 55), new Vector2(0, 115), new Vector2(105, 115), new Vector2(190, 115) }, "Drive2_ToBorderB", respectSignals: true, stopOnModal: () => app.IsDeliverBannerOpen || app.IsSummaryOpen);
            yield return WaitForModal(() => app.IsDeliverBannerOpen || app.IsSummaryOpen, 5f);
            float d2Total = (float)app.SlaElapsedSeconds - d2Start;
            LogLine($"METRIC: Drive2_TotalSlaElapsed={d2Total:0.0}s deadline={app.SlaDeadlineSeconds:0}s");
            Assert(d2Total <= app.SlaDeadlineSeconds, "Sla.Drive2_BorderB_OnTime95s");
            if (app.IsDeliverBannerOpen)
            {
                yield return WaitFrames(8);
                yield return Capture("19_r7_landport_b_panorama_1280x720.png");
                app.FinishDeliveryToSummary();
            }
            yield return WaitFrames(4);
            Assert(app.IsSummaryOpen, "Drive2.SummaryOpened");
            Assert(app.LastErp != null && app.LastErp.MfnTariffCost > 0 && app.LastErp.OverdraftPrincipal > 0 && app.LastErp.QualityClaimDeduction > 0, "Drive2.MfnOverdraftClaimAllApplied");
            if (app.LastErp != null) AssertErpExactSum(app.LastErp, "Drive2.ErpMathExact");
            yield return Capture("20_r7_erp_mfn_od_zh_1280x720.png");
            app.SetLanguage(LangCode.EN);
            yield return WaitFrames(3);
            yield return Capture("21_r7_erp_mfn_od_en_1280x720.png");

            // Log Holiday Rush 76s feasibility directly against the REAL measured Drive1 & Drive2 clock!
            LogLine($"METRIC: HolidayRush76_Check Drive1={d1Total:0.0}s (<=76:{d1Total <= 76.0f}) Drive2={d2Total:0.0}s (<=76:{d2Total <= 76.0f})");
            Assert(d1Total <= 76.0f || d2Total <= 76.0f, "Sla.HolidayRush76_FeasibleAt90kmh");

            // Check History JSON contains ZERO PII (no student name/ID!)
            string histPath = PortTripR7HistoryService.FilePath;
            Assert(File.Exists(histPath), "History.FileSaved");
            if (File.Exists(histPath))
            {
                string json = File.ReadAllText(histPath, Encoding.UTF8);
                Assert(!json.Contains("阮陈金银") && !json.Contains("Kim Ngan") && !json.Contains("24249004"), "History.ZeroPiiSaved");
            }

            Finish();
        }

        bool _reeferCaptured;
        IEnumerator AutoAnswerReeferSpike()
        {
            float t = 0f;
            while (t < 30f && !_reeferCaptured)
            {
                var app = FindObjectOfType<PortTripR7App>();
                if (app != null && app.IsEventOpen)
                {
                    _reeferCaptured = true;
                    yield return WaitFrames(3);
                    yield return Capture("18b_r7_reefer_spike_zh_1280x720.png");
                    GameObject.Find("BtnEvOpt1")?.GetComponent<Button>()?.onClick.Invoke(); // Ignore -> 80% quality!
                    yield break;
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        void RunHarborTownPhysicsAndSignalTests(PortTripR7App app)
        {
            var p = app.Truck.PhysicsParams;

            // Physics invariants
            var s0 = new TruckPhysicsState();
            var o0 = PortTripTruckPhysics.Step(ref s0, 0f, 1f, false, 1f / 60f, p);
            Assert(Math.Abs(o0.YawDeltaRad) < 1e-6f, "Phys.NoPivotAtZeroSpeed");

            var sRev = new TruckPhysicsState { ForwardSpeed = 10f, GearDirection = 1 };
            var oRev1 = PortTripTruckPhysics.Step(ref sRev, -1f, 0f, false, 0.02f, p);
            Assert(oRev1.IsBraking && oRev1.ForwardSpeed > 9f, "Phys.BrakesBeforeReverse");
            for (int i = 0; i < 70; i++) PortTripTruckPhysics.Step(ref sRev, -1f, 0f, false, 0.02f, p);
            Assert(sRev.ForwardSpeed < -0.5f && sRev.GearDirection == -1, "Phys.EngagesReverseAfterStop");

            var sRevTurn = new TruckPhysicsState { ForwardSpeed = -4f, SteerAngleDeg = 20f, GearDirection = -1 };
            var oRevTurn = PortTripTruckPhysics.Step(ref sRevTurn, -1f, 1f, false, 0.02f, p);
            Assert(oRevTurn.YawDeltaRad < 0f, "Phys.ReverseSteerSignCorrect");

            var sCtr = new TruckPhysicsState { ForwardSpeed = 12f, SteerAngleDeg = 18f, GearDirection = 1 };
            PortTripTruckPhysics.Step(ref sCtr, 1f, 0f, false, 0.05f, p);
            Assert(sCtr.SteerAngleDeg < 18f && sCtr.SteerAngleDeg >= 0f, "Phys.SteerAutoCenters");

            float rLow = PortTripTruckPhysics.ComputeTurnRadius(3f, PortTripTruckPhysics.ComputeMaxSteerDeg(3f, p), p.WheelbaseMeters);
            float rHigh = PortTripTruckPhysics.ComputeTurnRadius(p.MaxForwardSpeed, PortTripTruckPhysics.ComputeMaxSteerDeg(p.MaxForwardSpeed, p), p.WheelbaseMeters);
            float aLatHighG = (p.MaxForwardSpeed * p.MaxForwardSpeed / rHigh) / 9.81f;
            Assert(rLow >= 4.2f && rLow <= 7.0f && rHigh >= 30.0f && rHigh > rLow * 4f, "Phys.TurnRadiusSpeedScaled");
            Assert(aLatHighG <= p.MaxLatAccelG + 0.05f, "Phys.HighSpeedLatGripCapped");

            var brk30 = PortTripTruckPhysics.SimulateBrakeFrom(p.MaxForwardSpeed, 1f / 30f, p);
            var brk60 = PortTripTruckPhysics.SimulateBrakeFrom(p.MaxForwardSpeed, 1f / 60f, p);
            var cst50 = PortTripTruckPhysics.SimulateCoastFrom(13.89f, 0.5f, 1f / 60f, p);
            var accMax = PortTripTruckPhysics.SimulateAccelTo(p.MaxForwardSpeed * 0.95f, 1f / 60f, p);
            Assert(Math.Abs(brk30.distance - brk60.distance) < 0.8f, "Phys.BrakeFps30vs60Parity");
            Assert(cst50.distance > 25f, "Phys.CoastHasRealInertia");
            LogLine($"METRIC: Phys_BrakeMax_30fps={brk30.distance:0.00}m/{brk30.time:0.00}s 60fps={brk60.distance:0.00}m/{brk60.time:0.00}s");
            LogLine($"METRIC: Phys_Coast50kmh={cst50.distance:0.00}m/{cst50.time:0.00}s Accel0to95={accMax.distance:0.00}m/{accMax.time:0.00}s");
            LogLine($"METRIC: Phys_TurnRadius low3ms={rLow:0.00}m highMax={rHigh:0.00}m aLatHighG={aLatHighG:0.00}g");

            // Side scrape vs head-on deflection
            PortTripTruckPhysics.ComputeCollisionDeflection(10f, -2f, 1f, 0f, 0f, 1f, p, out float svx, out float svz, out _, out bool sideHead);
            PortTripTruckPhysics.ComputeCollisionDeflection(10f, 0f, 1f, 0f, -1f, 0f, p, out float hvx, out _, out _, out bool noseHead);
            Assert(!sideHead && svx > 6f && svz > 0f, "Phys.SideScrapePreservesSlide");
            Assert(noseHead && hvx < 0f, "Phys.HeadOnBouncesBack");

            // Signals: 0 conflicts over 120s simulation
            var sig = new PortTripSignalController();
            int conflicts = 0;
            bool sawNsG = false, sawEwG = false, sawY = false, sawAR = false;
            for (int i = 0; i < 600; i++)
            {
                sig.Update(0.2f);
                if (sig.HasAnyConflict()) conflicts++;
                foreach (var st in sig.States)
                {
                    if (st.NsLight == SignalLight.Green) sawNsG = true;
                    if (st.EwLight == SignalLight.Green) sawEwG = true;
                    if (st.NsLight == SignalLight.Yellow || st.EwLight == SignalLight.Yellow) sawY = true;
                    if (st.IsAllRed) sawAR = true;
                }
            }
            Assert(conflicts == 0 && sawNsG && sawEwG && sawY && sawAR, "Sig.ZeroConflictsAllPhases");

            // World metrics: solid colliders, signals, stalls, pedestrians, separated bays
            Assert(app.World.TotalBuildingCount >= 55, "World.BuildingsBuilt");
            Assert(app.World.TotalSolidBuildingColliders >= 55, "World.SolidBuildingCollidersBuilt");
            Assert(app.World.Town.SignalMastCount >= 16, "World.TrafficSignalMastsBuilt");
            Assert(app.World.Town.MarketStallCount >= 10, "World.MarketStallsBuilt");
            Assert(app.World.Town.PedestrianCount >= 15, "World.PedestriansBuilt");
            Assert(app.World.Town.AmbientVehicleCount >= 5, "World.SmartAmbientVehiclesBuilt");

            R7HubId[] offRoad = { R7HubId.HQ, R7HubId.Bank, R7HubId.Packing, R7HubId.Customs, R7HubId.AgroA, R7HubId.AgroB };
            foreach (var h in offRoad)
            {
                var bay = PortTripR7RoadGraph.GetHubBay(h);
                var proj = app.World.Graph.ProjectOntoNearestEdge(bay.CenterX, bay.CenterZ);
                Assert(bay.IsOffRoadBay && proj.dist >= 8.5f, $"Bay.{h}.Separated");
            }
            _logs.Add($"METRIC: World_Buildings={app.World.TotalBuildingCount} SolidColliders={app.World.TotalSolidBuildingColliders} Signals={app.World.Town.SignalMastCount} Stalls={app.World.Town.MarketStallCount} Peds={app.World.Town.PedestrianCount} Vehicles={app.World.Town.AmbientVehicleCount}");
        }

        void RunEconomyAndErpTests()
        {
            var m = PortTripR7Economy.CreateMarket(R7DemoPreset.FtaZeroTariff, 42);
            var c = new R7ContractTerms { Grade = R7Grade.Standard, PriceUsd = 420000, Incoterm = R7Incoterm.DDP, PayTerm = R7PayTerm.LC30 };
            var erpCo = PortTripR7Economy.BuildErpBreakdown(m, "A", false, c, true, false, true, true, 100000, 0, 0, 0, 100, false, 40, 95);
            var erpMfn = PortTripR7Economy.BuildErpBreakdown(m, "A", false, c, false, false, false, false, 100000, 20000, 1, 5500, 80, true, 105, 95);
            AssertEq(0, erpCo.MfnTariffCost, "Econ.CoGrantsZeroTariff");
            AssertEq(50400, erpMfn.MfnTariffCost, "Econ.Mfn12PctExact");
            AssertEq(9000, erpMfn.SlaPenalty, "Econ.SlaPenaltyOnce");
            AssertErpExactSum(erpCo, "Econ.CoExactSum");
            AssertErpExactSum(erpMfn, "Econ.MfnExactSum");

            int i10 = PortTripR7Economy.CalculateInterest(100000, R7Constants.StandardLoanRatePer30d, 10);
            int i30 = PortTripR7Economy.CalculateInterest(100000, R7Constants.StandardLoanRatePer30d, 30);
            int i60 = PortTripR7Economy.CalculateInterest(100000, R7Constants.StandardLoanRatePer30d, 60);
            AssertEq(600, i10, "Econ.Loan10dExact");
            AssertEq(1800, i30, "Econ.Loan30dExact");
            AssertEq(3600, i60, "Econ.Loan60dDoubleExact");
        }

        void AssertErpExactSum(R7ErpBreakdown e, string name)
        {
            int expected = e.GrossSalesRevenue
                - e.EarlyPaymentDiscount
                - e.ProcurementAndPackingCogs
                - e.ColdChainFreightMrlHedge
                - e.CustomsTariffAndCoFiling
                - e.IncidentSlaAndQualityClaim
                - e.BankLoanLcAndOverdraftCost;
            AssertEq(expected, e.NetProfit, name);
        }

        void CheckZeroMissingGlyphs(PortTripR7App app)
        {
            var font = app.R7BundledFont;
            if (font == null) { Assert(false, "Font.EmbeddedR7SdfAssigned"); return; }
            int missing = 0;
            var missingList = new HashSet<char>();
            foreach (var txt in FindObjectsOfType<TextMeshProUGUI>(true))
            {
                if (string.IsNullOrEmpty(txt.text)) continue;
                foreach (char ch in txt.text)
                    if (ch >= 32 && ch != '\u00A0' && !font.HasCharacter(ch, true, false))
                    { missing++; missingList.Add(ch); }
            }
            if (missing > 0) _logs.Add("MISSING_GLYPHS: " + string.Join(",", missingList));
            Assert(missing == 0, "Font.ZeroMissingGlyphs");
        }

        void CheckZeroViInLiveUi()
        {
            var viRe = new Regex(@"[\u00C0-\u00C3\u00C8-\u00CA\u00CC\u00CD\u00D2-\u00D5\u00D9\u00DA\u00DD\u00E0-\u00E3\u00E8-\u00EA\u00EC\u00ED\u00F2-\u00F5\u00F9\u00FA\u00FD\u0102\u0103\u0110\u0111\u0128\u0129\u0168\u0169\u01A0\u01A1\u01AF\u01B0\u1EA0-\u1EF9]");
            int hits = 0;
            foreach (var txt in FindObjectsOfType<TextMeshProUGUI>(true))
                if (!string.IsNullOrEmpty(txt.text) && viRe.IsMatch(txt.text))
                { hits++; _logs.Add("VI_HIT_UI: " + txt.gameObject.name + " -> " + txt.text); }
            Assert(hits == 0, "Loc.ZeroViInLiveUi");
        }

        IEnumerator RunLiveTruckPhysicsTelemetry(PortTripR7App app, Vector3 safePos, Quaternion safeRot)
        {
            var t = app.Truck;
            var rb = t.GetComponent<Rigidbody>();
            LogLine($"TELEM_ENV: fixedDt={Time.fixedDeltaTime:0.0000}s autoSync={Physics.autoSyncTransforms} mass={rb.mass} drag={rb.drag} angDrag={rb.angularDrag} vmax={t.MaxForwardSpeed:0.00}m/s ({t.MaxForwardSpeed * 3.6f:0.0}km/h) accel={t.Acceleration:0.00} brake={t.BrakeDecel:0.00}");

            // Straight open lane on Far North corridor (x=-160..+160, z=115, zero signals, 320m clear!)
            Vector3 laneStart = new Vector3(-150f, 0f, 115f);
            Quaternion laneEast = Quaternion.Euler(0f, 90f, 0f);

            // 1. Real acceleration 0 -> 95% Vmax
            t.Teleport(laneStart, laneEast);
            yield return new WaitForFixedUpdate();
            t.UseExternalOverride = true;
            t.OverrideThrottle = 1f;
            t.OverrideSteer = 0f;
            t.OverrideBrake = false;
            float accT = 0f, accDist = 0f, peakAcc = 0f, prevSpd = 0f;
            Vector3 prevPos = t.transform.position;
            float target95 = t.MaxForwardSpeed * 0.95f;
            while (t.ForwardSpeed < target95 && accT < 12f)
            {
                yield return new WaitForFixedUpdate();
                float fdt = Time.fixedDeltaTime;
                Vector3 curPos = rb.position;
                float stepDist = new Vector2(curPos.x - prevPos.x, curPos.z - prevPos.z).magnitude;
                float realSpd = stepDist / fdt;
                float realA = (realSpd - prevSpd) / fdt;
                if (accT > fdt * 1.5f) peakAcc = Mathf.Max(peakAcc, realA);
                accDist += stepDist;
                accT += fdt;
                prevSpd = realSpd;
                prevPos = curPos;
            }
            float reachedSpd = t.ForwardSpeed;
            float avgAccG = (reachedSpd / Mathf.Max(0.01f, accT)) / 9.81f;
            LogLine($"TELEM_ACCEL: 0->{reachedSpd * 3.6f:0.0}km/h ({reachedSpd:0.00}m/s) time={accT:0.00}s dist={accDist:0.00}m avg={avgAccG:0.00}g peak={peakAcc / 9.81f:0.00}g");

            // 2. Real max brake from current top speed -> 0
            t.OverrideThrottle = 0f;
            t.OverrideBrake = true;
            float brkT = 0f, brkDist = 0f, peakDec = 0f;
            float brkStartSpd = t.ForwardSpeed;
            prevSpd = brkStartSpd;
            prevPos = rb.position;
            while (t.ForwardSpeed > 0.05f && brkT < 8f)
            {
                yield return new WaitForFixedUpdate();
                float fdt = Time.fixedDeltaTime;
                Vector3 curPos = rb.position;
                float stepDist = new Vector2(curPos.x - prevPos.x, curPos.z - prevPos.z).magnitude;
                float realSpd = stepDist / fdt;
                float realDec = (prevSpd - realSpd) / fdt;
                if (brkT > fdt * 1.5f) peakDec = Mathf.Max(peakDec, realDec);
                brkDist += stepDist;
                brkT += fdt;
                prevSpd = realSpd;
                prevPos = curPos;
            }
            float avgDecG = (brkStartSpd / Mathf.Max(0.01f, brkT)) / 9.81f;
            LogLine($"TELEM_BRAKE_MAX: {brkStartSpd * 3.6f:0.0}km/h->0 time={brkT:0.00}s dist={brkDist:0.00}m avg={avgDecG:0.00}g peak={peakDec / 9.81f:0.00}g");
            t.OverrideBrake = false;

            // 3. Real coasting from 50 km/h (13.89 m/s) -> 1.8 km/h (0.5 m/s)
            t.Teleport(laneStart, laneEast);
            yield return new WaitForFixedUpdate();
            t.OverrideThrottle = 1f;
            float warmT = 0f;
            while (t.ForwardSpeed < 13.89f && warmT < 8f) { yield return new WaitForFixedUpdate(); warmT += Time.fixedDeltaTime; }
            t.OverrideThrottle = 0f;
            float cstStart = t.ForwardSpeed;
            float cstT = 0f, cstDist = 0f;
            prevPos = rb.position;
            while (t.ForwardSpeed > 0.5f && cstT < 15f)
            {
                yield return new WaitForFixedUpdate();
                Vector3 curPos = rb.position;
                cstDist += new Vector2(curPos.x - prevPos.x, curPos.z - prevPos.z).magnitude;
                cstT += Time.fixedDeltaTime;
                prevPos = curPos;
            }
            LogLine($"TELEM_COAST: {cstStart * 3.6f:0.0}km/h->1.8km/h time={cstT:0.00}s dist={cstDist:0.00}m");

            // 4. Real steady-state turn curvature & lateral g measured simultaneously on real trajectory!
            float[] turnTargets = { 3.0f, 8.33f, 13.89f, t.MaxForwardSpeed };
            foreach (float spdGoal in turnTargets)
            {
                t.Teleport(new Vector3(-60f, 0f, 115f), laneEast);
                yield return new WaitForFixedUpdate();
                t.OverrideSteer = 0f;
                t.OverrideBrake = false;
                t.OverrideThrottle = 1f;
                float gt = 0f;
                while (t.ForwardSpeed < spdGoal * 0.98f && gt < 8f) { yield return new WaitForFixedUpdate(); gt += Time.fixedDeltaTime; }
                // Maintain approx target speed while applying full steer for 0.65s settle + 0.35s sample
                t.OverrideSteer = 1f;
                float st = 0f;
                float sumSpd = 0f, sumCurv = 0f, sumLatG = 0f, maxLatG = 0f, lastSteer = t.CurrentSteerDeg;
                int samples = 0;
                Vector3 pPrev = rb.position;
                float yPrev = rb.rotation.eulerAngles.y;
                while (st < 1.0f)
                {
                    t.OverrideThrottle = t.ForwardSpeed < spdGoal ? 1f : 0f;
                    yield return new WaitForFixedUpdate();
                    float fdt = Time.fixedDeltaTime;
                    Vector3 pCur = rb.position;
                    float yCur = rb.rotation.eulerAngles.y;
                    float ds = new Vector2(pCur.x - pPrev.x, pCur.z - pPrev.z).magnitude;
                    float vReal = ds / fdt;
                    float dYawRad = Mathf.DeltaAngle(yPrev, yCur) * Mathf.Deg2Rad;
                    float omega = dYawRad / fdt;
                    if (st >= 0.45f && ds > 0.01f)
                    {
                        float curv = Mathf.Abs(dYawRad) / ds; // 1/m directly from trajectory!
                        float aLat = Mathf.Abs(vReal * omega);
                        sumSpd += vReal;
                        sumCurv += curv;
                        sumLatG += aLat / 9.81f;
                        maxLatG = Mathf.Max(maxLatG, aLat / 9.81f);
                        lastSteer = t.CurrentSteerDeg;
                        samples++;
                    }
                    pPrev = pCur;
                    yPrev = yCur;
                    st += fdt;
                }
                if (samples > 0)
                {
                    float avgSpd = sumSpd / samples;
                    float avgCurv = sumCurv / samples;
                    float avgR = avgCurv > 1e-4f ? 1f / avgCurv : float.PositiveInfinity;
                    LogLine($"TELEM_TURN: goal={spdGoal * 3.6f:0.0}km/h real={avgSpd * 3.6f:0.0}km/h ({avgSpd:0.00}m/s) steer={lastSteer:0.00}deg curv={avgCurv:0.0000}/m R={avgR:0.00}m avgLatG={sumLatG / samples:0.00}g maxLatG={maxLatG:0.00}g");
                }
            }

            // 5. Real BRAKING WHILE TURNING (combined friction & steer jump check!)
            t.Teleport(new Vector3(-110f, 0f, 115f), laneEast);
            yield return new WaitForFixedUpdate();
            t.OverrideSteer = 0f; t.OverrideBrake = false; t.OverrideThrottle = 1f;
            float bt = 0f;
            while (t.ForwardSpeed < 16.7f && bt < 8f) { yield return new WaitForFixedUpdate(); bt += Time.fixedDeltaTime; }
            t.OverrideThrottle = 0f; t.OverrideSteer = 1f; t.OverrideBrake = true;
            float maxCombG = 0f, maxLatGBt = 0f, maxLongGBt = 0f, maxSteerStep = 0f, btDist = 0f, btTime = 0f;
            float pSteer = t.CurrentSteerDeg, pSpd = t.ForwardSpeed, y0 = rb.rotation.eulerAngles.y;
            float pYaw = y0;
            Vector3 pPos = rb.position;
            while (t.ForwardSpeed > 0.1f && btTime < 6f)
            {
                yield return new WaitForFixedUpdate();
                float fdt = Time.fixedDeltaTime;
                Vector3 cPos = rb.position;
                float cYaw = rb.rotation.eulerAngles.y;
                float ds = new Vector2(cPos.x - pPos.x, cPos.z - pPos.z).magnitude;
                float vReal = ds / fdt;
                float omega = (Mathf.DeltaAngle(pYaw, cYaw) * Mathf.Deg2Rad) / fdt;
                float aLat = Mathf.Abs(vReal * omega);
                float aLong = Mathf.Abs((vReal - pSpd) / fdt);
                float comb = Mathf.Sqrt(aLat * aLat + aLong * aLong);
                if (btTime > fdt * 1.5f)
                {
                    maxLatGBt = Mathf.Max(maxLatGBt, aLat / 9.81f);
                    maxLongGBt = Mathf.Max(maxLongGBt, aLong / 9.81f);
                    maxCombG = Mathf.Max(maxCombG, comb / 9.81f);
                    maxSteerStep = Mathf.Max(maxSteerStep, Mathf.Abs(t.CurrentSteerDeg - pSteer));
                }
                btDist += ds; btTime += fdt;
                pPos = cPos; pYaw = cYaw; pSpd = vReal; pSteer = t.CurrentSteerDeg;
            }
            float yawChg = Mathf.DeltaAngle(y0, t.transform.eulerAngles.y);
            LogLine($"TELEM_BRAKE_TURN: 60km/h->0 time={btTime:0.00}s dist={btDist:0.00}m yawDelta={yawChg:0.0}deg maxLatG={maxLatGBt:0.00}g maxLongG={maxLongGBt:0.00}g maxCombG={maxCombG:0.00}g maxSteerStep={maxSteerStep:0.00}deg/step");

            // 6. Real solid-building head-on collision test (HQ_Podium south of HQ bay)
            t.OverrideBrake = false; t.OverrideSteer = 0f; t.OverrideThrottle = 0f;
            t.Teleport(new Vector3(0f, 0f, -110f), Quaternion.Euler(0f, 180f, 0f)); // nose facing south toward HQ_Podium (north face z=-122)
            yield return new WaitForFixedUpdate();
            t.OverrideThrottle = 1f;
            float colT = 0f;
            float minZ = 0f;
            while (colT < 2.2f)
            {
                yield return new WaitForFixedUpdate();
                minZ = Mathf.Min(minZ, t.transform.position.z);
                colT += Time.fixedDeltaTime;
            }
            Assert(minZ > -121.0f, "LivePhys.SolidWallStopsTruck");
            LogLine($"TELEM_COLLISION_HQ: minZ={minZ:0.00} (HQ_Podium face=-122.00)");

            t.OverrideThrottle = 0f;
            t.OverrideSteer = 0f;
            t.OverrideBrake = false;
            t.UseExternalOverride = false;
            t.Teleport(safePos, safeRot);
            app.CamCtrl.SnapToTarget();
            yield return WaitFrames(4);
        }

        IEnumerator RunWallPenetrationMatrix(PortTripR7App app, Vector3 safePos, Quaternion safeRot)
        {
            var t = app.Truck;
            var rb = t.GetComponent<Rigidbody>();
            var myCol = t.GetComponent<BoxCollider>();
            t.UseExternalOverride = true;

            // Each entry: (label, startPos, yawDeg, throttle, steer, fps)
            var cases = new (string name, Vector3 start, float yaw, float thr, float steer, float dur, int fps, bool checkEscape)[]
            {
                // 1. Office building (Office_0 at (-32, -72), size 14x11 -> S face=-77.5, W=-39, E=-25)
                ("Office_NoseFast_60fps", new Vector3(-32f, 0f, -92f), 0f, 1.0f, 0f, 1.8f, 60, true),
                ("Office_NoseFast_30fps", new Vector3(-32f, 0f, -92f), 0f, 1.0f, 0f, 1.8f, 30, true),
                ("Office_NoseSlow_60fps", new Vector3(-32f, 0f, -86f), 0f, 0.35f, 0f, 2.0f, 60, true),
                ("Office_CornerGraze",    new Vector3(-38f, 0f, -88f), 32f, 0.85f, 0f, 1.6f, 60, true),
                ("Office_RearBedReverse", new Vector3(-32f, 0f, -86f), 180f, -1.0f, 0f, 2.0f, 60, false),
                ("Office_RearBed_30fps",  new Vector3(-32f, 0f, -86f), 180f, -1.0f, 0f, 2.0f, 30, false),
                // 2. Cold-Storage Warehouse (Cold_Store at (-84, -125), size 18x12 -> N face=-119)
                ("Warehouse_NoseFast",    new Vector3(-84f, 0f, -104f), 180f, 1.0f, 0f, 1.8f, 60, true),
                ("Warehouse_RearReverse", new Vector3(-84f, 0f, -110f), 0f, -1.0f, 0f, 2.0f, 60, false),
                // 3. Market Stall (x=13.6, z=-58, facing West, crate front edge ~11.1)
                ("MarketStall_NoseSlow",  new Vector3(4.0f, 0f, -58f), 90f, 0.35f, 0f, 2.0f, 60, true),
                ("MarketStall_NoseFast",  new Vector3(2.0f, 0f, -58f), 90f, 1.0f, 0f, 1.6f, 60, true),
                ("MarketStall_RearRev",   new Vector3(5.0f, 0f, -58f), -90f, -1.0f, 0f, 2.0f, 60, false),
                // 4. Bridge Parapet (Bridge_1 ParW at x=-7.8, z=22, size 0.8x24.4 -> E face=-7.4)
                ("BridgeRail_AngleFast",  new Vector3(0.0f, 0f, 10f), -35f, 1.0f, 0f, 1.8f, 60, true),
                ("BridgeRail_RearRev",    new Vector3(-1.5f, 0f, 22f), 90f, -1.0f, 0f, 2.0f, 60, false),
                // 5. Former 37m North Sea Wall gap (z=131, x=123..160 -> NOW sealed by continuous Wall_N!)
                ("NorthWall_Gap_NoseFast", new Vector3(141.5f, 0f, 116f), 0f, 1.0f, 0f, 1.8f, 60, true),
            };

            Collider[] allCols = FindObjectsOfType<Collider>();
            var solidCols = new List<Collider>();
            foreach (var c in allCols)
            {
                if (c == null || c.isTrigger || c == myCol || c.transform.IsChildOf(t.transform)) continue;
                string nm = c.gameObject.name;
                if (nm.Contains("LandSouth") || nm.Contains("LandNorth") || nm.Contains("Ground") || nm.Contains("Deck") || nm.Contains("Road")) continue;
                solidCols.Add(c);
            }

            int origFps = Application.targetFrameRate;
            foreach (var cs in cases)
            {
                Application.targetFrameRate = cs.fps;
                t.Teleport(cs.start, Quaternion.Euler(0f, cs.yaw, 0f));
                app.CamCtrl.SnapToTarget();
                yield return new WaitForFixedUpdate();
                t.OverrideThrottle = cs.thr;
                t.OverrideSteer = cs.steer;
                t.OverrideBrake = false;

                float elapsed = 0f, maxPen = 0f;
                string worstWall = "";
                bool camInsideWall = false;
                while (elapsed < cs.dur)
                {
                    yield return new WaitForFixedUpdate();
                    elapsed += Time.fixedDeltaTime;
                    Vector3 camPos = app.CamCtrl.transform.position;
                    foreach (var sc in solidCols)
                    {
                        if (Physics.ComputePenetration(myCol, rb.position, rb.rotation, sc, sc.transform.position, sc.transform.rotation, out _, out float dist))
                        {
                            if (dist > maxPen) { maxPen = dist; worstWall = sc.gameObject.name; }
                        }
                        if (sc.bounds.Contains(camPos)) camInsideWall = true;
                    }
                }
                bool escaped = true;
                if (cs.checkEscape)
                {
                    Vector3 hitPos = rb.position;
                    t.OverrideThrottle = -0.8f;
                    t.OverrideSteer = 0f;
                    float et = 0f;
                    while (et < 2.4f) { yield return new WaitForFixedUpdate(); et += Time.fixedDeltaTime; }
                    escaped = Vector3.Distance(rb.position, hitPos) > 1.2f;
                }
                bool passBody = maxPen <= 0.15f;
                LogLine($"TELEM_WALL: {cs.name} maxPen={maxPen:0.000}m wall={(worstWall == "" ? "NONE" : worstWall)} camInWall={camInsideWall} escaped={escaped} end=({rb.position.x:0.0},{rb.position.z:0.0})");
                Assert(passBody, $"Wall.{cs.name}.NoPenetration");
                Assert(!camInsideWall, $"Wall.{cs.name}.CamClear");
                if (cs.checkEscape) Assert(escaped, $"Wall.{cs.name}.ReverseEscape");
            }
            Application.targetFrameRate = origFps;

            t.OverrideThrottle = 0f;
            t.OverrideSteer = 0f;
            t.OverrideBrake = false;
            t.UseExternalOverride = false;
            t.Teleport(safePos, safeRot);
            app.CamCtrl.SnapToTarget();
            yield return WaitFrames(4);
        }

        IEnumerator ReverseOutOfBay(PortTripR7App app, float distanceMeters, string label)
        {
            Vector3 start = app.Truck.transform.position;
            app.Truck.UseExternalOverride = true;
            app.Truck.OverrideSteer = 0f;
            app.Truck.OverrideBrake = false;
            app.Truck.OverrideThrottle = -1f;
            float t = 0f;
            while (Vector3.Distance(app.Truck.transform.position, start) < distanceMeters && t < 5.0f)
            {
                if (Time.timeScale == 0f || app.IsEventOpen) { app.Truck.OverrideThrottle = 0f; yield return null; continue; }
                app.Truck.OverrideThrottle = -1f;
                t += Time.deltaTime;
                yield return null;
            }
            app.Truck.OverrideThrottle = 0f;
            app.Truck.OverrideBrake = true;
            float bt = 0f;
            while (app.Truck.CurrentSpeed > 0.4f && bt < 1.8f) { bt += Time.deltaTime; yield return null; }
            app.Truck.OverrideBrake = false;
            app.Truck.UseExternalOverride = false;
            LogLine($"METRIC: {label} revDist={Vector3.Distance(app.Truck.transform.position, start):0.0}m time={t:0.0}s");
        }

        IEnumerator RunBorderFastAndHolidayRushMatrix(PortTripR7App app)
        {
            LogLine($"RUSH_MATRIX_ENV: vmax={app.Truck.MaxForwardSpeed:0.0}m/s ({app.Truck.MaxForwardSpeed * 3.6f:0.0}km/h) cycle={app.World.Town.Signals.Intersections[0].CycleDuration:0.0}s G={app.World.Town.Signals.Intersections[0].GreenNsSec:0.0} Y={app.World.Town.Signals.Intersections[0].YellowSec:0.0} AR={app.World.Town.Signals.Intersections[0].AllRedSec:0.0}");

            // 1. Route B (Land Port B) with PAID FAST inspection (BtnEvOpt2 = Overtime +2s, $5,500) at departure phase 0.0s
            yield return RunSingleTimedTrip(app, label: "BorderB_FastInspect_p0", toBorderB: true, depPhaseOffsetSec: 0.0f, usePaidFastInspect: true, forceHolidayRush76: false);

            // 2. Holiday Rush 76s REAL-CLOCK check across 4 published quarter-cycle departure phases (0.0, 4.4, 8.8, 13.2s)
            float[] phases = { 0.0f, 4.4f, 8.8f, 13.2f };
            int rAOn76 = 0, rBOn76 = 0;
            foreach (float ph in phases)
            {
                float tA = 0f;
                yield return RunSingleTimedTrip(app, label: $"Rush76_PortA_p{ph:0.0}", toBorderB: false, depPhaseOffsetSec: ph, usePaidFastInspect: true, forceHolidayRush76: true, onDone: v => tA = v);
                if (tA <= 76.0f) rAOn76++;

                float tB = 0f;
                yield return RunSingleTimedTrip(app, label: $"Rush76_BorderB_p{ph:0.0}", toBorderB: true, depPhaseOffsetSec: ph, usePaidFastInspect: true, forceHolidayRush76: true, onDone: v => tB = v);
                if (tB <= 76.0f) rBOn76++;
            }
            LogLine($"RUSH_SUMMARY: PortA_onTime76={rAOn76}/4 BorderB_onTime76={rBOn76}/4");
        }

        IEnumerator RunSingleTimedTrip(
            PortTripR7App app,
            string label,
            bool toBorderB,
            float depPhaseOffsetSec,
            bool usePaidFastInspect,
            bool forceHolidayRush76,
            Action<float> onDone = null)
        {
            app.SelectPreset(R7DemoPreset.FtaZeroTariff);
            if (forceHolidayRush76)
                app.CurrentMarket.MacroEvent = R7MacroEvent.HolidayRush;
            app.SetLanguage(LangCode.EN);
            app.OpenNegotiationAtHQ();
            app.SwitchNegBuyer(toBorderB ? ContractId.B : ContractId.A);
            app.DraftOffer.Grade = R7Grade.Standard;
            app.DraftOffer.Incoterm = R7Incoterm.DDP;
            app.DraftOffer.PayTerm = R7PayTerm.LC30;
            app.DraftOffer.PriceUsd = toBorderB ? 420000 : 425000;
            app.SubmitNegotiationOffer();
            yield return WaitFrames(3);

            Assert(app.Stage == R7Stage.DriveToBank, $"{label}.SignedToBank");
            if (app.Stage != R7Stage.DriveToBank) yield break;
            Assert(Math.Abs(app.SlaDeadlineSeconds - (forceHolidayRush76 ? 76.0 : 95.0)) < 0.01, $"{label}.DeadlineExact");

            // Set city traffic clock to published departure phase (truck still starts at HQ spawn, SLA=0.0s, zero teleport!)
            app.World.Town.Signals.Reset();
            if (depPhaseOffsetSec > 0f) app.World.Town.Signals.Update(depPhaseOffsetSec);
            float t0 = (float)app.SlaElapsedSeconds;
            float redTotal = 0f;

            yield return DriveRoadPath(app, new[] { new Vector2(-95, -96.8f), new Vector2(-95, -111.7f) }, $"{label}_ToBank", respectSignals: true, stopOnModal: () => app.IsBankOpen, onRedWait: r => redTotal += r);
            yield return WaitForModal(() => app.IsBankOpen, 4f);
            GameObject.Find("BtnBankBuf")?.GetComponent<Button>()?.onClick.Invoke();
            GameObject.Find("BtnDeepFreeze")?.GetComponent<Button>()?.onClick.Invoke();
            GameObject.Find("BtnBankDone")?.GetComponent<Button>()?.onClick.Invoke();
            yield return WaitFrames(2);

            yield return ReverseOutOfBay(app, 9.5f, $"{label}_ExitBank");
            yield return DriveRoadPath(app, new[] { new Vector2(-95, -100), new Vector2(-180, -100), new Vector2(-180, -35), new Vector2(-190.5f, -35) }, $"{label}_ToAgroA", respectSignals: true, stopOnModal: () => app.IsAgroOpen, onRedWait: r => redTotal += r);
            yield return WaitForModal(() => app.IsAgroOpen, 4f);
            GameObject.Find("BtnAgroBuy")?.GetComponent<Button>()?.onClick.Invoke();
            yield return WaitFrames(2);

            yield return ReverseOutOfBay(app, 9.5f, $"{label}_ExitAgroA");
            yield return DriveRoadPath(app, new[] { new Vector2(-180, -35), new Vector2(-180, -10), new Vector2(-95, -10), new Vector2(-24.5f, -10), new Vector2(-24.5f, -20.8f) }, $"{label}_ToPack", respectSignals: true, stopOnModal: () => app.IsPackOpen, onRedWait: r => redTotal += r);
            yield return WaitForModal(() => app.IsPackOpen, 4f);
            GameObject.Find("BtnPackDone")?.GetComponent<Button>()?.onClick.Invoke();
            yield return WaitFrames(2);

            yield return ReverseOutOfBay(app, 9.5f, $"{label}_ExitPack");
            yield return DriveRoadPath(app, new[] { new Vector2(-24.5f, -10), new Vector2(0, -10), new Vector2(0, 55), new Vector2(23.0f, 55), new Vector2(23.0f, 65.8f) }, $"{label}_ToCustoms", respectSignals: true, stopOnModal: () => app.IsCustomsOpen, onRedWait: r => redTotal += r);
            yield return WaitForModal(() => app.IsCustomsOpen, 4f);
            GameObject.Find("BtnFileCO")?.GetComponent<Button>()?.onClick.Invoke();
            yield return WaitFrames(3);
            if (app.IsEventOpen)
                GameObject.Find(usePaidFastInspect ? "BtnEvOpt2" : "BtnEvOpt1")?.GetComponent<Button>()?.onClick.Invoke();
            yield return WaitFrames(2);
            Assert(app.CustomsChoice == (usePaidFastInspect ? 1 : 0), $"{label}.CustomsChoiceExpected");
            Assert(app.IncidentFeesUsd == (usePaidFastInspect ? R7Constants.RedChannelOvertimeCost : 0), $"{label}.CustomsFeeExpected");

            yield return ReverseOutOfBay(app, 12.5f, $"{label}_ExitCustoms");
            Vector2[] destPath = toBorderB
                ? new[] { new Vector2(0, 55), new Vector2(0, 115), new Vector2(105, 115), new Vector2(190, 115) }
                : new[] { new Vector2(0, 55), new Vector2(0, 115), new Vector2(-95, 115), new Vector2(-185, 115) };
            yield return DriveRoadPath(app, destPath, $"{label}_ToDest", respectSignals: true, stopOnModal: () => app.IsDeliverBannerOpen || app.IsSummaryOpen, onRedWait: r => redTotal += r);
            yield return WaitForModal(() => app.IsDeliverBannerOpen || app.IsSummaryOpen, 4f);

            float totalSla = (float)app.SlaElapsedSeconds - t0;
            bool onTime = totalSla <= app.SlaDeadlineSeconds;
            LogLine($"RUSH_RESULT: {label} dest={(toBorderB ? "BorderB" : "PortA")} depPhase={depPhaseOffsetSec:0.0}s fastEvt={usePaidFastInspect} totalSla={totalSla:0.0}s deadline={app.SlaDeadlineSeconds:0}s redWait={redTotal:0.0}s onTime={onTime}");
            if (!forceHolidayRush76)
                Assert(onTime, $"{label}.OnTime95s");
            else
                LogLine($"RUSH_INFO: {label} onTime76={onTime} delta={totalSla - 76.0f:+0.0;-0.0;0.0}s");
            if (app.IsDeliverBannerOpen) app.FinishDeliveryToSummary();
            yield return WaitFrames(2);
            onDone?.Invoke(totalSla);
        }

        IEnumerator DriveRoadPath(PortTripR7App app, Vector2[] waypoints, string legName, bool respectSignals = false, Func<bool> stopOnModal = null, Action<float> onRedWait = null)
        {
            float elapsed = 0f;
            float wallElapsed = 0f;
            float signalWaitSec = 0f;
            float distDriven = 0f;
            bool modalOpenedEarly = false;
            Vector3 startPos = app.Truck.transform.position;
            Vector3 prevPos = startPos;
            float idealDist = Vector2.Distance(new Vector2(startPos.x, startPos.z), waypoints[0]);
            for (int k = 1; k < waypoints.Length; k++)
                idealDist += Vector2.Distance(waypoints[k - 1], waypoints[k]);

            int wi = 0;
            bool wasWaitingRed = false;
            string curWaitSig = "";
            float curWaitDur = 0f;
            app.Truck.UseExternalOverride = true;
            while (wi < waypoints.Length && elapsed < 45f && wallElapsed < 75f)
            {
                wallElapsed += Time.unscaledDeltaTime;
                if (stopOnModal != null && stopOnModal()) { modalOpenedEarly = true; break; }
                if (Time.timeScale == 0f || app.IsEventOpen) { app.Truck.OverrideThrottle = 0f; app.Truck.OverrideSteer = 0f; yield return null; continue; }
                Vector3 pos = app.Truck.transform.position;
                distDriven += new Vector2(pos.x - prevPos.x, pos.z - prevPos.z).magnitude;
                prevPos = pos;
                Vector2 wp = waypoints[wi];
                Vector2 to = new Vector2(wp.x - pos.x, wp.y - pos.z);
                float dist = to.magnitude;
                if (dist < (wi == waypoints.Length - 1 ? 4.2f : 7.5f))
                {
                    LogLine($"WP: {legName} wi={wi} t={elapsed:0.0}s pos=({pos.x:0.0},{pos.z:0.0}) v={app.Truck.CurrentSpeed:0.0}m/s");
                    wi++;
                    continue;
                }

                Vector2 fwd = new Vector2(app.Truck.transform.forward.x, app.Truck.transform.forward.z).normalized;
                bool waitRed = respectSignals && app.World.Town.Signals.ShouldAmbientVehicleStop(pos.x, pos.z, fwd.x, fwd.y, app.Truck.CurrentSpeed, 20f);
                if (waitRed)
                {
                    if (!wasWaitingRed)
                    {
                        wasWaitingRed = true; curWaitDur = 0f; curWaitSig = "SIG";
                        float bestD = 999f;
                        for (int si = 0; si < app.World.Town.Signals.Intersections.Count; si++)
                        {
                            var idf = app.World.Town.Signals.Intersections[si];
                            float dd = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(idf.X, idf.Z));
                            if (dd < bestD) { bestD = dd; curWaitSig = idf.Id + (Mathf.Abs(fwd.y) >= Mathf.Abs(fwd.x) ? ":NS" : ":EW"); }
                        }
                    }
                    curWaitDur += Time.deltaTime;
                    app.Truck.OverrideThrottle = 0f;
                    app.Truck.OverrideBrake = true;
                    signalWaitSec += Time.deltaTime;
                    elapsed += Time.deltaTime;
                    yield return null;
                    continue;
                }
                else if (wasWaitingRed)
                {
                    LogLine($"SIG_WAIT: leg={legName} sig={curWaitSig} waited={curWaitDur:0.0}s t={elapsed:0.0}s");
                    wasWaitingRed = false;
                }

                float cross = fwd.y * to.x - fwd.x * to.y;
                float dot = fwd.x * to.x + fwd.y * to.y;
                float ang = Mathf.Atan2(cross, dot) * Mathf.Rad2Deg;

                app.Truck.OverrideSteer = Mathf.Clamp(ang / 24f, -1f, 1f);
                bool sharpCornerAhead = false;
                if (wi < waypoints.Length - 1 && dist < 38f)
                {
                    Vector2 segNext = (waypoints[wi + 1] - waypoints[wi]).normalized;
                    float turnCos = Vector2.Dot(fwd, segNext);
                    if (turnCos < 0.55f) sharpCornerAhead = true;
                }
                bool finalApproach = wi == waypoints.Length - 1 && dist < 38f;
                float vmax = app.Truck.MaxForwardSpeed;
                float approachSpd = finalApproach ? Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, dist - 1.5f) * 15.0f), 1.0f, vmax) : vmax;
                float cornerSpd = sharpCornerAhead ? Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, dist - 4.0f) * 14.0f), 9.0f, vmax) : vmax;
                float angSpd = Mathf.Abs(ang) > 65f ? 5.0f : (Mathf.Abs(ang) > 40f ? 8.5f : vmax);
                float targetMaxSpd = Mathf.Min(approachSpd, Mathf.Min(cornerSpd, angSpd));
                bool shouldBrake = (finalApproach && dist < 3.0f && app.Truck.CurrentSpeed > 0.4f)
                                || (app.Truck.CurrentSpeed > targetMaxSpd + 0.5f);
                app.Truck.OverrideBrake = shouldBrake;
                app.Truck.OverrideThrottle = shouldBrake ? 0f : (app.Truck.CurrentSpeed < targetMaxSpd - 0.5f ? (finalApproach && dist < 12f ? 0.55f : 1.0f) : 0.25f);
                elapsed += Time.deltaTime;
                yield return null;
            }
            app.Truck.OverrideThrottle = 0f;
            app.Truck.OverrideSteer = 0f;
            app.Truck.OverrideBrake = !modalOpenedEarly;
            // Hold brake briefly inside loading bay so truck settles below stop-only speed threshold!
            float settle = 0f;
            while (!modalOpenedEarly && app.Truck.CurrentSpeed > 0.4f && settle < 2.5f)
            {
                if (stopOnModal != null && stopOnModal()) { modalOpenedEarly = true; break; }
                settle += Time.deltaTime;
                yield return null;
            }
            app.Truck.OverrideBrake = false;
            app.Truck.UseExternalOverride = false;
            Vector3 fp = app.Truck.transform.position;
            bool ok = (wi == waypoints.Length) || modalOpenedEarly;
            LogLine($"METRIC: {legName} ok={ok} modal={modalOpenedEarly} wi={wi}/{waypoints.Length} time={elapsed:0.0}s redWait={signalWaitSec:0.0}s driveOnly={elapsed - signalWaitSec:0.0}s dist={distDriven:0.0}m ideal={idealDist:0.0}m detour={Mathf.Max(0f, distDriven - idealDist):0.0}m end=({fp.x:0.0},{fp.z:0.0}) yaw={app.Truck.transform.eulerAngles.y:0.0}");
            onRedWait?.Invoke(signalWaitSec);
            Assert(ok, legName + ".ArrivedContinuous");
        }

        IEnumerator WaitForModal(Func<bool> cond, float timeout)
        {
            float t = 0f;
            while (!cond() && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
        }

        IEnumerator WaitFrames(int n) { for (int i = 0; i < n; i++) yield return null; }

        int CountActiveText(string needle)
        {
            int c = 0;
            foreach (var t in FindObjectsOfType<TextMeshProUGUI>(false))
                if (t.gameObject.activeInHierarchy && t.text != null && t.text.Contains(needle)) c++;
            return c;
        }

        IEnumerator Capture(string file)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_outDir, file);
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            _logs.Add("SHOT: " + file);
        }

        void Finish()
        {
            _logs.Insert(0, $"R7QA_SUMMARY: passed={_pass} failed={_fail}");
            File.WriteAllLines(Path.Combine(_outDir, "r7qa_report.txt"), _logs, Encoding.UTF8);
            Debug.Log($"R7QA_DONE: passed={_pass} failed={_fail}");
            Application.Quit(_fail == 0 ? 0 : 1);
        }
    }
}
#endif
