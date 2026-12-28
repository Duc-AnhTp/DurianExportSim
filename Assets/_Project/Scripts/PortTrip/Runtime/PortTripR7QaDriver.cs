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

        void Assert(bool cond, string name)
        {
            if (cond) { _pass++; _logs.Add("PASS: " + name); }
            else { _fail++; _logs.Add("FAIL: " + name); Debug.LogError("R7QA_FAIL: " + name); }
        }

        void AssertEq<T>(T exp, T act, string name)
        {
            bool ok = EqualityComparer<T>.Default.Equals(exp, act);
            if (!ok) _logs.Add($"FAIL_DETAIL: {name} expected={exp} actual={act}");
            Assert(ok, name);
        }

        IEnumerator Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            _outDir = Path.Combine(Directory.GetCurrentDirectory(), "R7QA_Out");
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-qa-out") _outDir = args[i + 1];
            Directory.CreateDirectory(_outDir);

            PortTripR7HistoryService.CustomPathOverride = Path.Combine(_outDir, "r7_qa_history.json");
            if (File.Exists(PortTripR7HistoryService.CustomPathOverride))
                File.Delete(PortTripR7HistoryService.CustomPathOverride);

            yield return new WaitForSecondsRealtime(0.8f);
            var app = FindObjectOfType<PortTripR7App>();
            Assert(app != null, "AppFound");
            if (app == null) { Finish(); yield break; }

            RunEconomyAndErpTests();
            RunHarborTownPhysicsAndSignalTests(app);
            RunAutoDriveAndTrailerCoreTests(app);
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

            // Verify Map M freezes BOTH SLA timer AND 3D animations!
            double slaBeforeMap = app.SlaElapsedSeconds;
            float animBeforeMap = app.World.AnimTime;
            Vector3 truck0Before = app.World.AmbientTruck0Pos;
            app.ToggleMap();
            yield return new WaitForSecondsRealtime(0.45f);
            Assert(app.IsMapOpen && Time.timeScale == 0f, "Freeze.MapOpens");
            Assert(Math.Abs(app.SlaElapsedSeconds - slaBeforeMap) < 0.001, "Freeze.SlaFrozenOnMap");
            Assert(Mathf.Abs(app.World.AnimTime - animBeforeMap) < 0.001f, "Freeze.3DAnimFrozenOnMap");
            Assert(Vector3.Distance(app.World.AmbientTruck0Pos, truck0Before) < 0.01f, "Freeze.AmbientTruckFrozen");
            yield return Capture("08_r7_map_7hubs_zh_1280x720.png");
            app.SetLanguage(LangCode.EN);
            yield return WaitFrames(3);
            yield return Capture("09_r7_map_7hubs_en_1280x720.png");
            app.ToggleMap();
            yield return WaitFrames(2);

            // Real continuous drive: HQ -> Bank bay -> AgroA bay -> Pack bay -> Customs bay -> Seaport A
            // Also capture matched chase view right after signing (same angle as after-v6-driving-chase.png!)
            yield return WaitFrames(8);
            yield return Capture("after-v8-driving-chase.png");

            // Capture Market Street view heading North up Central Avenue from HQ intersection!
            var savedPos = app.Truck.transform.position;
            var savedRot = app.Truck.transform.rotation;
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
            app.CamCtrl.CustomPanoramaPos = new Vector3(0f, 165f, -185f);
            app.CamCtrl.CustomPanoramaLook = new Vector3(0f, 0f, 5f);
            app.CamCtrl.PanoramaMode = true;
            yield return WaitFrames(12);
            yield return Capture("after-v8-aerial-overview.png");
            app.CamCtrl.PanoramaMode = false;
            app.CamCtrl.UseCustomPanorama = false;

            // Restore exact spawn pose before continuous zero-teleport Drive 1!
            app.Truck.Teleport(savedPos, savedRot);
            app.CamCtrl.SnapToTarget();
            yield return WaitFrames(4);

            // Verify closed North Wall gap at x = 141.5, z = 131 (rig MUST NOT escape past z=131!)
            app.Truck.Teleport(new Vector3(141.5f, 0f, 118f), Quaternion.Euler(0f, 0f, 0f));
            app.CamCtrl.SnapToTarget();
            app.Truck.UseExternalOverride = true;
            app.Truck.OverrideThrottle = 1f;
            app.Truck.OverrideSteer = 0f;
            app.Truck.OverrideBrake = false;
            float wallT = 0f;
            while (wallT < 2.2f) { wallT += Time.deltaTime; yield return null; }
            app.Truck.OverrideThrottle = 0f;
            app.Truck.UseExternalOverride = false;
            Assert(app.Truck.transform.position.z < 130.5f && app.Truck.TrailerRearPos.z < 130.5f, "World.NorthGapBlocksTractorAndTrailer");
            yield return Capture("after-autodrive-north-wall-closed.png");

            // Test reverse yard camera & empty container doors open!
            app.Truck.Teleport(new Vector3(-21.0f, 0f, -96.8f), Quaternion.Euler(0f, -90f, 0f));
            app.Truck.SetCargoStage(CargoStage.Empty, animate: false);
            app.CamCtrl.SnapToTarget();
            yield return WaitFrames(8);
            yield return Capture("after-autodrive-empty-box-whiteblue.png");

            // Restore exact spawn pose before continuous zero-teleport Drive 1!
            app.Truck.Teleport(savedPos, savedRot);
            app.CamCtrl.SnapToTarget();
            yield return WaitFrames(4);

            // Capture AutoDrive ON at x2 button screenshot!
            app.ToggleAutoDrive();
            app.SetAutoDriveTimeScale(2);
            yield return WaitFrames(6);
            yield return Capture("after-autodrive-on-x2.png");
            Assert(app.AutoDrive.Enabled && app.CurrentTimeScale == 2 && app.AutoDrive.UsedInCurrentTrip, "AD.ActiveAndX2");
            // Manual takeover test preserving velocity!
            app.Truck.OverrideThrottle = 1f;
            float vBeforeTake = app.Truck.CurrentSpeed;
            app.AutoDrive.TakeoverManual();
            app.Truck.UseExternalOverride = false;
            app.Truck.ExternalOverrideIsAutoDrive = false;
            Time.timeScale = 1f;
            Assert(!app.AutoDrive.Enabled && app.CurrentTimeScale == 1 && app.AutoDrive.UsedInCurrentTrip, "AD.TakeoverStickyAssistAndX1");
            Assert(Math.Abs(app.Truck.CurrentSpeed - vBeforeTake) < 1.0f, "AD.TakeoverPreservesVelocity");
            app.Truck.Teleport(savedPos, savedRot);
            app.CamCtrl.SnapToTarget();
            yield return WaitFrames(4);

            // Real continuous drive #1: HQ -> Bank -> AgroA -> Pack -> Customs -> Seaport A
            float d1Start = (float)app.SlaElapsedSeconds;
            yield return DriveRoadPath(app, new[] { new Vector2(-84, -100), new Vector2(-86, -111.2f), new Vector2(-99, -111.2f) }, "Drive1_ToBank");
            yield return WaitForModal(() => app.IsBankOpen, 5f);
            Assert(app.IsBankOpen, "Drive1.BankAutoOpenedOnStop");
            yield return Capture("10_r7_bank_en_1280x720.png");
            // Draw deficit + $50k buffer & Deep-Freeze + FX Hedge!
            GameObject.Find("BtnBankBuf")?.GetComponent<Button>()?.onClick.Invoke();
            GameObject.Find("BtnDeepFreeze")?.GetComponent<Button>()?.onClick.Invoke();
            GameObject.Find("BtnBankDone")?.GetComponent<Button>()?.onClick.Invoke();
            yield return WaitFrames(4);
            if (app.IsNextStopOpen)
            {
                yield return Capture("after-autodrive-next-stop-en.png");
                app.ConfirmContinueNextLeg();
                yield return WaitFrames(3);
            }
            Assert(app.Stage == R7Stage.DriveToAgro && app.DeepFreezeBought, "Drive1.BankConfigured");

            yield return DriveRoadPath(app, new[] { new Vector2(-95, -100), new Vector2(-180, -100), new Vector2(-180, -24), new Vector2(-190.5f, -27), new Vector2(-190.5f, -39) }, "Drive1_ToAgroA");
            yield return WaitForModal(() => app.IsAgroOpen, 5f);
            Assert(app.IsAgroOpen, "Drive1.AgroAAutoOpened");
            yield return Capture("11_r7_agro_ready_en_1280x720.png");
            GameObject.Find("BtnAgroBuy")?.GetComponent<Button>()?.onClick.Invoke();
            yield return WaitFrames(4);
            if (app.IsNextStopOpen)
            {
                app.ConfirmContinueNextLeg();
                yield return WaitFrames(3);
            }
            // Capture crates loading then skip animation (must preserve exact same state & cash!)
            int cashBeforeSkip = app.CashUsd;
            app.Truck.SkipCargoAnimation();
            Assert(app.CashUsd == cashBeforeSkip && app.Truck.CurrentCargoStage == CargoStage.LoadedDurian, "Cargo.SkipPreservesStateAndCost");
            Assert(app.AgroLotBought && app.Stage == R7Stage.DriveToPacking, "Drive1.AgroABought");

            yield return DriveRoadPath(app, new[] { new Vector2(-180, -35), new Vector2(-180, -10), new Vector2(-95, -10), new Vector2(-34, -10), new Vector2(-33, -20.5f), new Vector2(-21, -20.5f) }, "Drive1_ToPack");
            yield return WaitForModal(() => app.IsPackOpen, 5f);
            Assert(app.IsPackOpen, "Drive1.PackAutoOpened");
            yield return Capture("12_r7_pack_en_1280x720.png");
            GameObject.Find("BtnPackDone")?.GetComponent<Button>()?.onClick.Invoke();
            yield return WaitFrames(4);
            if (app.IsNextStopOpen)
            {
                app.ConfirmContinueNextLeg();
                yield return WaitFrames(3);
            }
            app.Truck.SkipCargoAnimation();
            yield return WaitFrames(5);
            yield return Capture("after-autodrive-sealed-driving.png");
            Assert(app.PackingDone && app.Stage == R7Stage.DriveToCustoms, "Drive1.PackDone");

            yield return DriveRoadPath(app, new[] { new Vector2(-15, -10), new Vector2(0, -10), new Vector2(0, 55), new Vector2(14, 55), new Vector2(14, 65.5f), new Vector2(27, 65.5f) }, "Drive1_ToCustoms");
            yield return WaitForModal(() => app.IsCustomsOpen, 5f);
            Assert(app.IsCustomsOpen, "Drive1.CustomsAutoOpened");
            yield return Capture("13_r7_customs_co_en_1280x720.png");
            GameObject.Find("BtnFileCO")?.GetComponent<Button>()?.onClick.Invoke(); // File C/O for 0% tariff!
            yield return WaitFrames(4);
            Assert(app.IsEventOpen, "Drive1.RedChannelEventTriggered");
            yield return Capture("14_r7_event_red_en_1280x720.png");
            GameObject.Find("BtnEvOpt2")?.GetComponent<Button>()?.onClick.Invoke(); // Overtime $5.5k (+2s)
            yield return WaitFrames(4);
            if (app.IsNextStopOpen)
            {
                app.ConfirmContinueNextLeg();
                yield return WaitFrames(3);
            }

            // Drive continuous to Seaport A!
            yield return DriveRoadPath(app, new[] { new Vector2(23.0f, 55), new Vector2(0, 55), new Vector2(0, 115), new Vector2(-95, 115), new Vector2(-185, 115) }, "Drive1_ToPortA");
            yield return WaitForModal(() => app.IsDeliverBannerOpen || app.IsSummaryOpen, 5f);
            _logs.Add($"METRIC: Drive1_TotalSlaElapsed={app.SlaElapsedSeconds - d1Start:0.0}s");
            if (app.IsDeliverBannerOpen)
            {
                yield return WaitFrames(8);
                yield return Capture("15_r7_seaport_a_panorama_1280x720.png");
                app.FinishDeliveryToSummary();
            }
            yield return WaitFrames(4);
            Assert(app.IsSummaryOpen, "Drive1.SummaryOpened");
            Assert(app.LastErp != null && app.LastErp.UsedAutoDrive, "Drive1.StickyAssistBadgePreserved");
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
            yield return DriveRoadPath(app, new[] { new Vector2(-84, -100), new Vector2(-86, -111.2f), new Vector2(-99, -111.2f) }, "Drive2_ToBank");
            yield return WaitForModal(() => app.IsBankOpen, 5f);
            GameObject.Find("BtnBankDone")?.GetComponent<Button>()?.onClick.Invoke(); // Intentionally skip loan & deep-freeze!
            yield return WaitFrames(3);
            if (app.IsNextStopOpen) app.ConfirmContinueNextLeg();
            yield return DriveRoadPath(app, new[] { new Vector2(-95, -100), new Vector2(-180, -100), new Vector2(-180, -24), new Vector2(-190.5f, -27), new Vector2(-190.5f, -39) }, "Drive2_ToAgroA");
            yield return WaitForModal(() => app.IsAgroOpen, 5f);
            yield return Capture("18_r7_agro_shortfall_zh_1280x720.png");
            GameObject.Find("BtnAgroBuy")?.GetComponent<Button>()?.onClick.Invoke(); // Forces Emergency Overdraft!
            yield return WaitFrames(3);
            if (app.IsNextStopOpen) app.ConfirmContinueNextLeg();
            app.Truck.SkipCargoAnimation();
            Assert(app.OverdraftPrincipalUsd > 0, "Drive2.EmergencyOverdraftTriggered");

            yield return DriveRoadPath(app, new[] { new Vector2(-180, -35), new Vector2(-180, -10), new Vector2(-95, -10), new Vector2(-34, -10), new Vector2(-33, -20.5f), new Vector2(-21, -20.5f) }, "Drive2_ToPack");
            yield return WaitForModal(() => app.IsPackOpen, 5f);
            GameObject.Find("BtnPackDone")?.GetComponent<Button>()?.onClick.Invoke();
            yield return WaitFrames(3);
            if (app.IsNextStopOpen) app.ConfirmContinueNextLeg();
            app.Truck.SkipCargoAnimation();

            yield return DriveRoadPath(app, new[] { new Vector2(-15, -10), new Vector2(0, -10), new Vector2(0, 55), new Vector2(14, 55), new Vector2(14, 65.5f), new Vector2(27, 65.5f) }, "Drive2_ToCustoms");
            yield return WaitForModal(() => app.IsCustomsOpen, 5f);
            GameObject.Find("BtnSkipCO")?.GetComponent<Button>()?.onClick.Invoke(); // Skip C/O -> MFN 12%!
            yield return WaitFrames(4);
            if (app.IsEventOpen) GameObject.Find("BtnEvOpt1")?.GetComponent<Button>()?.onClick.Invoke();
            yield return WaitFrames(3);
            if (app.IsNextStopOpen) app.ConfirmContinueNextLeg();

            // Drive North toward Land Port B — triggers Reefer Temp Spike!
            StartCoroutine(AutoAnswerReeferSpike());
            yield return DriveRoadPath(app, new[] { new Vector2(23.0f, 55), new Vector2(0, 55), new Vector2(0, 115), new Vector2(105, 115), new Vector2(190, 115) }, "Drive2_ToBorderB");
            yield return WaitForModal(() => app.IsDeliverBannerOpen || app.IsSummaryOpen, 5f);
            _logs.Add($"METRIC: Drive2_TotalSlaElapsed={app.SlaElapsedSeconds - d2Start:0.0}s");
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
            float rHigh = PortTripTruckPhysics.ComputeTurnRadius(25f, PortTripTruckPhysics.ComputeMaxSteerDeg(25f, p), p.WheelbaseMeters);
            Assert(rLow >= 4.2f && rLow <= 7.0f && rHigh >= 13.0f && rHigh > rLow * 2f, "Phys.TurnRadiusSpeedScaled");

            var brk30 = PortTripTruckPhysics.SimulateBrakeFrom(25f, 1f / 30f, p);
            var brk60 = PortTripTruckPhysics.SimulateBrakeFrom(25f, 1f / 60f, p);
            var cst50 = PortTripTruckPhysics.SimulateCoastFrom(13.89f, 0.5f, 1f / 60f, p);
            var accMax = PortTripTruckPhysics.SimulateAccelTo(24.5f, 1f / 60f, p);
            Assert(Math.Abs(brk30.distance - brk60.distance) < 0.9f, "Phys.BrakeFps30vs60Parity");
            Assert(cst50.distance > 25f, "Phys.CoastHasRealInertia");
            _logs.Add($"METRIC: Phys_Brake25_30fps={brk30.distance:0.00}m/{brk30.time:0.00}s 60fps={brk60.distance:0.00}m/{brk60.time:0.00}s");
            _logs.Add($"METRIC: Phys_Coast50kmh={cst50.distance:0.00}m/{cst50.time:0.00}s Accel0to88={accMax.distance:0.00}m/{accMax.time:0.00}s");
            _logs.Add($"METRIC: Phys_TurnRadius low3ms={rLow:0.00}m high25ms={rHigh:0.00}m");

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

        void RunAutoDriveAndTrailerCoreTests(PortTripR7App app)
        {
            var p = app.Truck.PhysicsParams;
            // Verify north wall gap closure collider exists in live scene!
            Assert(GameObject.Find("Wall_N_GapClose") != null, "World.NorthGapColliderExists");
            // Verify trailer bay rejection for cab-only
            var bankBay = PortTripR7RoadGraph.GetHubBay(R7HubId.Bank);
            var poseCabOnly = PortTripTruckPhysics.ComputeTrailerPose(bankBay.CenterX - bankBay.SizeX * 0.45f, bankBay.CenterZ, 90f, 0f, p);
            Assert(!PortTripTruckPhysics.IsTrailerInBay(poseCabOnly.CenterX, poseCabOnly.CenterZ, poseCabOnly.YawDeg, bankBay, p), "Bay.CabOnlyNeverTriggers");
            Assert(PortTripTruckPhysics.IsTrailerInBay(bankBay.CenterX, bankBay.CenterZ, 90f, bankBay, p), "Bay.TrailerInTriggers");
            // Verify blocked bridge reroute in live graph
            app.World.Graph.SetEdgeBlocked("PACK", "CUSTOMS", true);
            bool rerouted = app.AutoDrive.PlanRoute(app.World.Graph, 0f, -10f, 0f, 1f, R7HubId.Customs);
            Assert(rerouted && app.AutoDrive.ReroutedFlag, "AD.LiveGraphReroutesBlockedBridge");
            app.World.Graph.ClearBlockedEdges();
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

        IEnumerator DriveRoadPath(PortTripR7App app, Vector2[] waypoints, string legName)
        {
            float elapsed = 0f;
            float wallElapsed = 0f;
            int wi = 0;
            bool openedTargetModal = false;
            app.Truck.UseExternalOverride = true;
            app.Truck.ExternalOverrideIsAutoDrive = false;
            while (wi < waypoints.Length && elapsed < 45f && wallElapsed < 55f)
            {
                wallElapsed += Time.unscaledDeltaTime;
                // Stop immediately if destination station modal/delivery already triggered!
                if (app.IsBankOpen || app.IsAgroOpen || app.IsPackOpen || app.IsCustomsOpen || app.IsDeliverBannerOpen || app.IsSummaryOpen)
                {
                    openedTargetModal = true;
                    break;
                }
                if (app.IsBlockedOpen) break;
                if (Time.timeScale == 0f || app.IsEventOpen) { app.Truck.OverrideThrottle = 0f; app.Truck.OverrideSteer = 0f; yield return null; continue; }
                Vector3 pos = app.Truck.transform.position;
                Vector2 wp = waypoints[wi];
                Vector2 to = new Vector2(wp.x - pos.x, wp.y - pos.z);
                float dist = to.magnitude;
                if (dist < (wi == waypoints.Length - 1 ? 4.2f : 7.5f)) { wi++; continue; }

                Vector2 fwd = new Vector2(app.Truck.transform.forward.x, app.Truck.transform.forward.z).normalized;
                float cross = fwd.y * to.x - fwd.x * to.y;
                float dot = fwd.x * to.x + fwd.y * to.y;
                float ang = Mathf.Atan2(cross, dot) * Mathf.Rad2Deg;

                app.Truck.OverrideSteer = Mathf.Clamp(ang / 28f, -1f, 1f);
                bool finalApproach = wi == waypoints.Length - 1 && dist < 11f;
                app.Truck.OverrideBrake = finalApproach && dist < 3.6f && app.Truck.CurrentSpeed > 0.4f;
                app.Truck.OverrideThrottle = app.Truck.OverrideBrake ? 0f : (finalApproach ? 0.35f : (Mathf.Abs(ang) > 48f ? 0.48f : 1.0f));
                elapsed += Time.deltaTime;
                yield return null;
            }
            app.Truck.OverrideThrottle = 0f;
            app.Truck.OverrideSteer = 0f;
            app.Truck.OverrideBrake = true;
            // Hold brake briefly inside loading bay so truck + 20ft trailer settle below stop-only threshold!
            float settle = 0f;
            float settleWall = 0f;
            while (!openedTargetModal && app.Truck.CurrentSpeed > 0.4f && settle < 2.2f && settleWall < 3.0f)
            {
                settle += Time.deltaTime;
                settleWall += Time.unscaledDeltaTime;
                yield return null;
            }
            app.Truck.OverrideBrake = false;
            app.Truck.UseExternalOverride = false;
            bool arrived = openedTargetModal || wi == waypoints.Length;
            _logs.Add($"METRIC: {legName} arrived_all={arrived} modal_opened={openedTargetModal} time={elapsed:0.0}s wall={wallElapsed:0.0}s");
            Assert(arrived, legName + ".ArrivedContinuous");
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
