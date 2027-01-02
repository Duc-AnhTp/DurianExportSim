#if PORT_TRIP_R6_QA
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game.PortTrip.Core;
using UnityEngine;

namespace Game.PortTrip.Runtime
{
    public sealed class PortTripR6QaDriver : MonoBehaviour
    {
        string _outDir;
        readonly List<string> _logs = new List<string>();
        int _pass;
        int _fail;
        int _fpsFrames;
        float _fpsAccum;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttach()
        {
            var go = new GameObject("PortTripR6QaDriver");
            DontDestroyOnLoad(go);
            go.AddComponent<PortTripR6QaDriver>();
        }

        void Assert(bool cond, string name)
        {
            if (cond) { _pass++; _logs.Add($"PASS: {name}"); }
            else { _fail++; _logs.Add($"FAIL: {name}"); Debug.LogError("R6QA_FAIL: " + name); }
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
            _outDir = Path.Combine(Directory.GetCurrentDirectory(), "R6QA_Out");
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-qa-out") _outDir = args[i + 1];
            Directory.CreateDirectory(_outDir);

            PortTripHistoryService.CustomPathOverride = Path.Combine(_outDir, "r6_qa_history.json");
            if (File.Exists(PortTripHistoryService.CustomPathOverride))
                File.Delete(PortTripHistoryService.CustomPathOverride);

            yield return new WaitForSecondsRealtime(1.0f);
            var app = FindObjectOfType<PortTripRegionApp>();
            Assert(app != null, "AppFound");
            if (app == null) { Finish(); yield break; }

            RunEconomyMatrixTests();
            Assert(app.World.Graph.ComputeShortestRoadDistance("PORT", "BORDER") >= 300f, "Graph.PortToBorder320m");
            Assert(app.World.Graph.ComputeGuidance(40f, -70f, 1f, 0f, "ORCH1").NextTurn == TurnDirection.UTurn, "GPS.UTurnWhenWrongWay");

            var showcaseMkt = new MarketDemandSnapshot(BuyerDemand.Both, BuyerDemand.Both, PaymentScenario.OnTimeDay30);
            app.SetMarketForQa(showcaseMkt);

            Screen.SetResolution(1280, 720, false);
            yield return WaitFrames(6);
            AssertEq(1, CountActive("阮陈金银"), "Start.NameOnceZH");
            AssertEq(1, CountActive("黄金季跨境 · 从果园到口岸"), "Start.NewTitleZH");
            yield return Capture("01_r6_start_zh_1280x720.png");

            app.SetLanguage(LangCode.VI);
            yield return WaitFrames(4);
            AssertEq(1, CountActive("Nguyễn Trần Kim Ngân"), "Start.NameOnceVI");
            AssertEq(1, CountActive("Mùa Vàng Xuyên Biên Giới · Từ vườn đến biên giới"), "Start.NewTitleVI");
            yield return Capture("02_r6_start_vi_1280x720.png");

            // Verify Decision (7): Both buyers PremiumOnly -> Standard Orchard Buy LOCKED & live GPS redirect!
            app.SetMarketForQa(new MarketDemandSnapshot(BuyerDemand.PremiumOnly, BuyerDemand.PremiumOnly, PaymentScenario.LateDay60));
            app.StartRegionTrip(DurianGrade.Standard);
            yield return WaitFrames(4);
            app.Truck.Teleport(new Vector3(-145f, 0f, -20f), Quaternion.Euler(0f, 0f, 0f));
            app.CamCtrl.SnapToTarget();
            app.OpenActiveZoneModalNow(MapLandmark.Orchard1);
            yield return WaitFrames(4);
            var btnBuy = GameObject.Find("BtnBuyConfirm")?.GetComponent<UnityEngine.UI.Button>();
            Assert(app.IsBuyModalOpen && btnBuy != null && !btnBuy.interactable, "NoBuyer.BuyStrictlyLocked");
            yield return Capture("02b_r6_nobuyer_locked_vi_1280x720.png");
            app.SwitchToOtherOrchardFromBuy();
            yield return WaitFrames(3);
            Assert(app.SelectedGrade == DurianGrade.Premium && app.ActiveTargetLandmark == MapLandmark.Orchard2, "NoBuyer.SwitchRedirectsGpsToOrch2");
            Assert(!app.IsBuyModalOpen && Time.timeScale == 1f, "NoBuyer.SwitchResumesDriving");

            // Test Decision (8): Replay same market keeps BOTH demands & hidden A day!
            var savedMkt = app.CurrentMarket;
            app.ShowStartScreen(keepMarket: true);
            Assert(app.CurrentMarket.DemandA == savedMkt.DemandA && app.CurrentMarket.DemandB == savedMkt.DemandB && app.CurrentMarket.ADeferredScenario == savedMkt.ADeferredScenario, "Replay.SameMarketPreservesDemandsAndHiddenADay");

            // Switch to Both/Both showcase market for landmarks + BOTH full zero-teleport drives!
            app.SetMarketForQa(showcaseMkt);
            app.StartRegionTrip(DurianGrade.Standard);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            app.UpdateGpsNow();
            yield return WaitFrames(4);
            var sp = app.Truck.transform.position;
            _logs.Add($"METRIC: SpawnXYZ=({sp.x:0.0},{sp.y:0.0},{sp.z:0.0}) fwd=({app.Truck.transform.forward.x:0.00},{app.Truck.transform.forward.z:0.00}) gpsDist={app.CurrentGps.TotalRoadDistanceMeters:0.0}m");
            Assert(Mathf.Abs(sp.x) < 2f && Mathf.Abs(sp.z - (-70f)) < 2f, "Bounds.SpawnNotClampedAtHQ");
            // Verify spawn faces West directly toward Orchard 1 (NO U-Turn at start!)
            Assert(app.CurrentGps.NextTurn != TurnDirection.UTurn, "GPS.NoUTurnAtSpawnWest");
            yield return Capture("03_r6_spawn_facing_orch1_vi_1280x720.png");

            app.ToggleMap();
            yield return WaitFrames(4);
            Assert(app.IsMapOpen && Time.timeScale == 0f, "Map.OpensAndFreezes");
            yield return Capture("04_r6_overview_map_vi_1280x720.png");
            app.ToggleMap();

            // Capture crisp landmark shots (with Teleport interpolation fix!)
            app.Truck.Teleport(new Vector3(-145f, 0f, -38f), Quaternion.Euler(0f, 0f, 0f));
            app.CamCtrl.SnapToTarget(); app.UpdateGpsNow();
            yield return WaitFrames(5);
            yield return Capture("05_r6_orchard1_plain_1280x720.png");

            app.Truck.Teleport(new Vector3(140f, 0f, -42f), Quaternion.Euler(0f, 0f, 0f));
            app.CamCtrl.SnapToTarget(); app.UpdateGpsNow();
            yield return WaitFrames(5);
            yield return Capture("06_r6_orchard2_highland_1280x720.png");

            app.Truck.Teleport(new Vector3(0f, 0f, 40f), Quaternion.Euler(0f, 0f, 0f));
            app.CamCtrl.SnapToTarget(); app.UpdateGpsNow();
            yield return WaitFrames(5);
            yield return Capture("07_r6_central_bridge_anchored_1280x720.png");

            app.CamCtrl.PanoramaTarget = MapLandmark.SeaportA; app.CamCtrl.PanoramaMode = true;
            yield return new WaitForSecondsRealtime(0.75f);
            yield return Capture("08_r6_seaport_a_panorama_1280x720.png");

            app.CamCtrl.PanoramaTarget = MapLandmark.LandBorderB;
            yield return new WaitForSecondsRealtime(0.75f);
            yield return Capture("09_r6_land_border_b_peaks_1280x720.png");
            app.CamCtrl.PanoramaMode = false;

            // FULL ZERO-TELEPORT DRIVE 1: HQ -> Orchard 1 (stop & buy 820) -> Packing (B Express 22s!) -> Land Border B!
            app.StartRegionTrip(DurianGrade.Standard);
            yield return DriveAndStopAt(app, "DriveB_ToOrch1", new[] { new Vector3(-145f, 0f, -70f), new Vector3(-145f, 0f, -20f) }, 28f);
            Assert(app.IsBuyModalOpen, "DriveB.StoppedAndOpenedBuyModal");
            if (app.IsBuyModalOpen)
            {
                app.DismissActiveZoneModal();
                yield return WaitFrames(15);
                Assert(!app.IsBuyModalOpen, "StopZone.DismissDoesNotSpamReopen");
                app.TryReopenZoneModal();
                yield return WaitFrames(3);
                Assert(app.IsBuyModalOpen, "StopZone.ReopenButtonOrEWorks");
                app.ConfirmBuyLot();
            }

            yield return DriveAndStopAt(app, "DriveB_ToPack", new[] { new Vector3(-145f, 0f, 15f), new Vector3(0f, 0f, 15f) }, 28f);
            Assert(app.IsPackModalOpen, "DriveB.StoppedAndOpenedPackModal");
            Assert(app.DeliveryElapsedSeconds == 0.0, "DriveB.TimerStillZeroBeforeSign");
            if (app.IsPackModalOpen)
            {
                app.ToggleNegotiate(ContractId.B); // Express 22s (+4)
                yield return WaitFrames(4);
                yield return Capture("10_r6_pack_neg_b_express_vi_1280x720.png");
                app.SignCustomer(ContractId.B);
            }

            yield return DriveAndStopAt(app, "DriveB_ToBorder", new[] { new Vector3(0f, 0f, 95f), new Vector3(165f, 0f, 95f) }, 32f);
            _logs.Add($"METRIC: FullDriveB_Border elapsed={app.DeliveryElapsedSeconds:0.00}s limit={app.ActiveDeadlineSeconds:0}s collisions={app.CollisionCount} profit={app.LastBreakdown.FinalProfit}");
            Assert(app.IsDeliverBannerOpen || app.IsSummaryOpen, "DriveB.DeliveredToBorderB");
            if (app.IsDeliverBannerOpen) app.FinishDeliveryToSummary();
            yield return WaitFrames(5);
            AssertEq(104, app.LastBreakdown.FinalProfit, "DriveB.StdExpressProfit104");
            yield return Capture("11_r6_summary_b_express_vi_1280x720.png");

            // FULL ZERO-TELEPORT DRIVE 2: HQ -> Orchard 2 (stop & buy 850) -> Packing (A Cash-Now -15!) -> Seaport A!
            app.StartRegionTrip(DurianGrade.Premium);
            yield return DriveAndStopAt(app, "DriveA_ToOrch2", new[] { new Vector3(140f, 0f, -70f), new Vector3(140f, 0f, -25f) }, 28f);
            Assert(app.IsBuyModalOpen, "DriveA.StoppedAndOpenedBuyModal");
            if (app.IsBuyModalOpen) app.ConfirmBuyLot();

            yield return DriveAndStopAt(app, "DriveA_ToPack", new[] { new Vector3(140f, 0f, 15f), new Vector3(0f, 0f, 15f) }, 28f);
            Assert(app.IsPackModalOpen, "DriveA.StoppedAndOpenedPackModal");
            if (app.IsPackModalOpen)
            {
                app.ToggleNegotiate(ContractId.A); // Cash-Now -15 (0 cap fee)
                app.SignCustomer(ContractId.A);
            }

            yield return DriveAndStopAt(app, "DriveA_ToPort", new[] { new Vector3(0f, 0f, 95f), new Vector3(-155f, 0f, 95f) }, 32f);
            _logs.Add($"METRIC: FullDriveA_Port elapsed={app.DeliveryElapsedSeconds:0.00}s limit={app.ActiveDeadlineSeconds:0}s collisions={app.CollisionCount} profit={app.LastBreakdown.FinalProfit}");
            Assert(app.IsDeliverBannerOpen || app.IsSummaryOpen, "DriveA.DeliveredToSeaportA");
            if (app.IsDeliverBannerOpen) app.FinishDeliveryToSummary();
            yield return WaitFrames(5);
            AssertEq(100, app.LastBreakdown.FinalProfit, "DriveA.PremCashNowProfit100");
            app.SetLanguage(LangCode.ZH);
            yield return WaitFrames(4);
            yield return Capture("12_r6_summary_a_cashnow_zh_1280x720.png");

            // Check no PII leaks into saved history JSON!
            string raw = File.Exists(PortTripHistoryService.FilePath) ? File.ReadAllText(PortTripHistoryService.FilePath, Encoding.UTF8) : "";
            Assert(!raw.Contains("阮陈金银") && !raw.Contains("Nguyễn Trần Kim Ngân") && !raw.Contains("24249004"), "History.NoPiiSaved");

            // Capture 1366x768 & 1920x1080 Start screens!
            Screen.SetResolution(1366, 768, false);
            yield return WaitFrames(6);
            app.SetLanguage(LangCode.VI);
            app.ShowStartScreen(keepMarket: true);
            yield return WaitFrames(4);
            yield return Capture("12b_r6_start_vi_1366x768.png");

            Screen.SetResolution(1920, 1080, false);
            yield return WaitFrames(8);
            app.SetLanguage(LangCode.VI);
            app.ShowStartScreen(keepMarket: true);
            yield return WaitFrames(5);
            yield return Capture("13_r6_start_vi_1920x1080.png");

            float avgFps = _fpsAccum > 0f ? _fpsFrames / _fpsAccum : 0f;
            _logs.Add($"METRIC: AvgFPS={avgFps:0.0}");
            Finish();
        }

        IEnumerator DriveAndStopAt(PortTripRegionApp app, string label, Vector3[] wps, float maxSec)
        {
            var tc = app.Truck.TouchState;
            tc.ClearAll();
            int i = 0;
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < maxSec && Time.timeScale > 0f && !app.IsBuyModalOpen && !app.IsPackModalOpen && !app.IsDeliverBannerOpen && !app.IsSummaryOpen)
            {
                if (i >= wps.Length)
                {
                    tc.ClearAll();
                    if (app.Truck.ForwardSpeed > 1.2f) tc.Press(TouchAction.Reverse, 902);
                    // ALWAYS yield null (never WaitForFixedUpdate!) so Time.timeScale == 0 from Stop-To-Open NEVER deadlocks!
                    yield return null;
                    continue;
                }
                Vector3 to = wps[i] - app.Truck.transform.position;
                to.y = 0f;
                bool isLast = (i == wps.Length - 1);
                if (!isLast && to.magnitude < 5.5f) { i++; continue; }
                if (isLast && to.magnitude < 5.2f) { i++; continue; }

                float ang = Vector3.SignedAngle(app.Truck.transform.forward, to.normalized, Vector3.up);
                tc.ClearAll();
                if (isLast && to.magnitude < 14f && app.Truck.CurrentSpeed > 4.5f)
                    tc.Press(TouchAction.Reverse, 903);
                else
                    tc.Press(TouchAction.Gas, 900);
                if (ang > 10f) tc.Press(TouchAction.Right, 901);
                else if (ang < -10f) tc.Press(TouchAction.Left, 902);
                yield return null;
            }
            tc.ClearAll();
            var p = app.Truck.transform.position;
            _logs.Add($"STEP: {label} dt={Time.unscaledTime - t0:0.0}s wp={i}/{wps.Length} pos=({p.x:0.0},{p.z:0.0}) speed={app.Truck.CurrentSpeed:0.0} ts={Time.timeScale:0.0} buy={app.IsBuyModalOpen} pack={app.IsPackModalOpen} del={app.IsDeliverBannerOpen}");
            yield return WaitFrames(3);
        }

        void RunEconomyMatrixTests()
        {
            int tested = 0;
            for (int dA = 0; dA < 3; dA++)
            for (int dB = 0; dB < 3; dB++)
            {
                var mkt = new MarketDemandSnapshot((BuyerDemand)dA, (BuyerDemand)dB, PaymentScenario.OnTimeDay30);
                foreach (DurianGrade g in Enum.GetValues(typeof(DurianGrade)))
                {
                    var a30 = PortTripR6Economy.EvaluateOffer(mkt, ContractId.A, g, DealTerms.Base, false, PaymentScenario.OnTimeDay30);
                    var a60 = PortTripR6Economy.EvaluateOffer(mkt, ContractId.A, g, DealTerms.Base, false, PaymentScenario.LateDay60);
                    var aCash = PortTripR6Economy.EvaluateOffer(mkt, ContractId.A, g, DealTerms.A_CashNowMinus15, false);
                    bool expA = mkt.Accepts(ContractId.A, g);
                    if (a30.Accepted != expA || aCash.Accepted != expA) Assert(false, $"Matrix.A_{dA}_{dB}_{g}");
                    if (expA)
                    {
                        if (a30.FinalProfit != (g == DurianGrade.Standard ? 100 : 105) ||
                            a60.FinalProfit != (g == DurianGrade.Standard ? 90 : 95) ||
                            aCash.FinalProfit != (g == DurianGrade.Standard ? 95 : 100))
                            Assert(false, $"Matrix.AProfit_{dA}_{dB}_{g}");
                    }
                    var bOk = PortTripR6Economy.EvaluateOffer(mkt, ContractId.B, g, DealTerms.Base, false);
                    var bExpOk = PortTripR6Economy.EvaluateOffer(mkt, ContractId.B, g, DealTerms.B_ExpressPlus4, false);
                    var bExpLate = PortTripR6Economy.EvaluateOffer(mkt, ContractId.B, g, DealTerms.B_ExpressPlus4, true);
                    bool expB = mkt.Accepts(ContractId.B, g);
                    if (bOk.Accepted != expB) Assert(false, $"Matrix.B_{dA}_{dB}_{g}");
                    if (expB)
                    {
                        if (bOk.FinalProfit != (g == DurianGrade.Standard ? 100 : 95) ||
                            bExpOk.FinalProfit != (g == DurianGrade.Standard ? 104 : 99) ||
                            bExpLate.FinalProfit != (g == DurianGrade.Standard ? 95 : 90))
                            Assert(false, $"Matrix.BProfit_{dA}_{dB}_{g}");
                    }
                    tested++;
                }
            }
            AssertEq(18, tested, "Matrix.All3x3x2CombinationsVerified");
        }

        static int CountActive(string needle)
        {
            int c = 0;
            foreach (var t in FindObjectsOfType<TMPro.TextMeshProUGUI>())
                if (t.gameObject.activeInHierarchy && !string.IsNullOrEmpty(t.text) && t.text.Contains(needle)) c++;
            return c;
        }

        void Update() { if (Time.timeScale > 0f) { _fpsFrames++; _fpsAccum += Time.unscaledDeltaTime; } }
        static IEnumerator WaitFrames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Capture(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_outDir, fileName);
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0, false);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Destroy(tex);
            _logs.Add($"SHOT: {path}");
        }

        void Finish()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"R6QA_SUMMARY: passed={_pass}, failed={_fail}");
            foreach (var l in _logs) sb.AppendLine(l);
            string p = Path.Combine(_outDir, "r6qa_report.txt");
            File.WriteAllText(p, sb.ToString(), Encoding.UTF8);
            Debug.Log($"R6QA_DONE: passed={_pass}, failed={_fail} -> {p}");
            Application.Quit(_fail == 0 ? 0 : 1);
        }
    }
}
#endif
