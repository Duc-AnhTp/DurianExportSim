using System.Collections;
using System.Reflection;
using Game.Core;
using Game.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public class GoldenSeasonPlayModeTests
    {
        GameObject _root;
        GoldenSeasonView _view;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Localization.Current = Lang.VI;
            Localization.Reload();
            UIAssets.ReducedMotion = true; // Fast deterministic tests by default
            UIAssets.HelpSeenOnce = true;
            _root = new GameObject("GameRoot_Test");
            _view = _root.AddComponent<GoldenSeasonView>();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_root != null) Object.Destroy(_root);
            foreach (var es in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.Destroy(es.gameObject);
            yield return null;
        }

        T GetField<T>(string name) where T : class =>
            typeof(GoldenSeasonView).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(_view) as T;

        void Invoke(string name) =>
            typeof(GoldenSeasonView).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(_view, null);

        [UnityTest]
        public IEnumerator EventSystem_SingleInstanceWithInputModule_AndNoDebugView()
        {
            var all = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(1, all.Length);
            Assert.NotNull(all[0].GetComponent<BaseInputModule>());
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Assert.AreEqual(0, Object.FindObjectsByType<DebugGameView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
#endif
            yield return null;
        }

        [UnityTest]
        public IEnumerator TopLangBar_HeightAtLeast44_AndAboveAllOverlays_NoDuplicateStartLangs()
        {
            var bar = GetField<GameObject>("_langBarGlobal");
            Assert.NotNull(bar);
            Assert.GreaterOrEqual(bar.GetComponent<RectTransform>().rect.height, 44f);
            Assert.IsNull(GameObject.Find("StartLangs"));
            Assert.AreEqual(bar.transform.parent.childCount - 1, bar.transform.GetSiblingIndex());
            yield return null;
        }

        [UnityTest]
        public IEnumerator InvestCard_WcagContrastAA_SelectedAndReady()
        {
            Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.TextDark, UITheme.Gold), 4.5f);
            Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.TextPrimary, UITheme.EmeraldDark), 4.5f);
            Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.Cyan, UITheme.CardElevated), 4.5f);
            Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.TextMuted, UITheme.BgDeep), 4.5f);

            _view.StartSession("001", "23", gradedMode: false);
            yield return null;

            var btnCold = GetField<Button>("_btnCold");
            var titleCold = GetField<TextMeshProUGUI>("_txtCold");
            var statusCold = GetField<TextMeshProUGUI>("_txtColdStatus");
            btnCold.onClick.Invoke();
            yield return null;

            var bg = btnCold.GetComponent<Image>().color;
            Assert.GreaterOrEqual(UITheme.ContrastRatio(titleCold.color, bg), 4.5f);
            Assert.GreaterOrEqual(UITheme.ContrastRatio(statusCold.color, bg), 4.5f);

            // Kiểm live trạng thái isReady (EmeraldDark) sau khi UpdateInvestCard render
            typeof(GoldenSeasonView).GetMethod("UpdateInvestCard", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { btnCold, titleCold, statusCold, true, 1, false, false });
            var readyBg = btnCold.GetComponent<Image>().color;
            Assert.GreaterOrEqual(UITheme.ContrastRatio(titleCold.color, readyBg), 4.5f);
            Assert.GreaterOrEqual(UITheme.ContrastRatio(statusCold.color, readyBg), 4.5f);
        }

        [UnityTest]
        public IEnumerator TopHud_BadgesAndHelp_DoNotOverlapTopLangBar()
        {
            var langBar = GetField<GameObject>("_langBarGlobal").GetComponent<RectTransform>();
            var ovl = GetField<GameObject>("_badgeOverload").GetComponent<RectTransform>();
            var red = GetField<GameObject>("_badgeRedLane").GetComponent<RectTransform>();
            var hudMonth = GetField<TextMeshProUGUI>("_hudMonth").GetComponent<RectTransform>();
            var hud = langBar.parent.Find("Dashboard/TopHUD") as RectTransform;
            var help = hud.Find("BtnHudHelp") as RectTransform;
            var utils = hud.Find("BtnUtilities") as RectTransform;
            var pills = hud.Find("MonthPills") as RectTransform;
            ovl.gameObject.SetActive(true);
            red.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            yield return null;

            Rect WorldRect(RectTransform rt)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                return new Rect(c[0].x, c[0].y, c[2].x - c[0].x, c[2].y - c[0].y);
            }
            Assert.IsFalse(WorldRect(red).Overlaps(WorldRect(ovl)));
            Assert.IsFalse(WorldRect(ovl).Overlaps(WorldRect(utils)));
            Assert.IsFalse(WorldRect(utils).Overlaps(WorldRect(help)));
            Assert.IsFalse(WorldRect(help).Overlaps(WorldRect(langBar)));
            Assert.IsFalse(WorldRect(ovl).Overlaps(WorldRect(langBar)));
            Assert.IsFalse(WorldRect(hudMonth).Overlaps(WorldRect(red)));
            Assert.IsFalse(WorldRect(pills).Overlaps(WorldRect(red)));
        }

        [UnityTest]
        public IEnumerator CloseMonth_DoubleSubmitLocked_OpensMonthReportFirst()
        {
            _view.StartSession("001", "23", gradedMode: false);
            _view.SetContainersForTest(2);
            yield return null;

            _view.TryCloseMonth();
            _view.TryCloseMonth();
            yield return null;

            Assert.AreEqual(1, _view.CompletedMonthsCount);
            Assert.IsTrue(_view.IsMonthReportVisible);
            Assert.IsFalse(_view.IsEndGameVisible);
        }

        [UnityTest]
        public IEnumerator RiskConfirm_TriggersOnStress_CancelPreservesMonth()
        {
            _view.StartSession("FXB2", "1", gradedMode: false);
            var d = new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront, BuyColdStorage = true, ExpandPlant = true };
            typeof(GoldenSeasonView).GetField("_d", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_view, d);
            _view.TryCloseMonth();
            yield return null;

            Assert.IsTrue(_view.IsRiskConfirmVisible);
            Assert.AreEqual(0, _view.CompletedMonthsCount);

            var risk = GetField<RiskConfirmPopup>("_riskConfirm");
            risk.Cancel();
            yield return null;

            Assert.IsFalse(_view.IsRiskConfirmVisible);
            Assert.AreEqual(0, _view.CompletedMonthsCount);

            _view.TryCloseMonth();
            risk.Confirm();
            yield return null;

            Assert.AreEqual(1, _view.CompletedMonthsCount);
            Assert.IsTrue(_view.IsMonthReportVisible);
            var mr = GetField<MonthReportView>("_monthReport");
            Assert.IsTrue(mr.RenderedLedgerText.Contains(Localization.T("unsettled")));
        }

        [UnityTest]
        public IEnumerator EndGameView_NonScrolling_RichTextOff_LiveRelocalization()
        {
            _view.StartSession("FXB2", "1", gradedMode: true);
            var d = new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront, BuyColdStorage = true, ExpandPlant = true };
            typeof(GoldenSeasonView).GetField("_d", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_view, d);
            _view.TryCloseMonth();
            GetField<RiskConfirmPopup>("_riskConfirm").Confirm();
            yield return null;

            var mr = GetField<MonthReportView>("_monthReport");
            typeof(MonthReportView).GetMethod("CloseAndContinue", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(mr, null);
            yield return null;

            var end = GetField<EndGameView>("_endGame");
            Assert.IsTrue(end.IsOpen);
            Assert.IsFalse(end.HasVerticalScrollOnSubmissionCard);
            Assert.IsFalse(end.ReplayField.richText);
            Assert.IsTrue(end.SubmissionCardText.Contains("FXB2"));
            Assert.IsTrue(end.SubmissionCardText.Contains(Balance.RulesetVersion));
            Assert.IsTrue(end.SubmissionCardText.Contains(Balance.RulesetHash));

            var titleVi = end.TitleText;
            Localization.Current = Lang.EN;
            Invoke("RefreshLocalization");
            var titleEn = end.TitleText;
            Localization.Current = Lang.ZH;
            Invoke("RefreshLocalization");
            var titleZh = end.TitleText;

            Assert.AreNotEqual(titleVi, titleEn);
            Assert.AreNotEqual(titleEn, titleZh);
            Assert.AreEqual(Localization.T("copy_code"), end.CopyButtonText);
        }

        [UnityTest]
        public IEnumerator HelpPopup_FourCardsAndSkip_StartErrorRelocalizes()
        {
            var help = GetField<HelpPopup>("_helpPopup");
            bool done = false;
            help.ShowOnboarding(() => done = true);
            Assert.IsTrue(help.IsOpen);
            Assert.AreEqual(0, help.CurrentIndex);
            help.ClickSkipForTest();
            Assert.IsTrue(done);
            Assert.IsFalse(help.IsOpen);

            GetField<TMP_InputField>("_idInput").text = "";
            Invoke("OnStartGame");
            var errVi = GetField<TextMeshProUGUI>("_startErrorText").text;
            Assert.IsNotEmpty(errVi);
            Localization.Current = Lang.EN;
            Invoke("RefreshLocalization");
            Assert.AreNotEqual(errVi, GetField<TextMeshProUGUI>("_startErrorText").text);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ForecastOnly_ShowsOverloadSimultaneously_NoSparklineRebuild()
        {
            _view.StartSession("SV1", "23", gradedMode: false);
            _view.SetContainersForTest(5);
            yield return null;

            Assert.IsTrue(_view.ForecastWarningText.Contains(Localization.T("est_warn_load")));
            var estText = GetField<TextMeshProUGUI>("_estText").text;
            Assert.IsTrue(estText.Contains(Localization.T("debt")));
            var chart = GetField<SparklineChart>("_chart");
            int before = chart.RebuildVersion;
            _view.RefreshForecastOnly();
            Assert.AreEqual(before, chart.RebuildVersion);
        }

        [UnityTest]
        public IEnumerator ZeroLegacyUiTextOrInputField_InGameplayHierarchy()
        {
            yield return null;
            Assert.AreEqual(0, _root.GetComponentsInChildren<UnityEngine.UI.Text>(true).Length);
            Assert.AreEqual(0, _root.GetComponentsInChildren<UnityEngine.UI.InputField>(true).Length);
        }

        [UnityTest]
        public IEnumerator LanguageSwitch_PreservesDraftInputsAndContainers()
        {
            var idField = GetField<TMP_InputField>("_idInput");
            var seedField = GetField<TMP_InputField>("_seedInput");
            idField.text = "007TEST";
            seedField.text = "42";
            Localization.Current = Lang.EN;
            Invoke("RefreshLocalization");
            Localization.Current = Lang.ZH;
            Invoke("RefreshLocalization");
            Assert.AreEqual("007TEST", idField.text);
            Assert.AreEqual("42", seedField.text);

            _view.StartSession("007TEST", "42", gradedMode: false);
            _view.SetContainersForTest(5);
            yield return null;

            Localization.Current = Lang.VI;
            Invoke("RefreshLocalization");
            Assert.AreEqual("5", GetField<TextMeshProUGUI>("_contValText").text);
        }

        [UnityTest]
        public IEnumerator MonthReport_ZeroLots_ShowsDashForDelay()
        {
            _view.StartSession("001", "1", gradedMode: false);
            _view.SetContainersForTest(0);
            _view.TryCloseMonth();
            yield return null;

            var mr = GetField<MonthReportView>("_monthReport");
            Assert.IsTrue(mr.IsOpen);
            Assert.AreEqual(Localization.T("delay_empty_dash"), mr.DelayDisplayText);
        }

        [UnityTest]
        public IEnumerator EndGameView_CopyButtonFallback_DoesNotThrow()
        {
            _view.StartSession("FXB2", "1", gradedMode: true);
            var d = new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront, BuyColdStorage = true, ExpandPlant = true };
            typeof(GoldenSeasonView).GetField("_d", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_view, d);
            _view.TryCloseMonth();
            GetField<RiskConfirmPopup>("_riskConfirm").Confirm();
            yield return null;

            var mr = GetField<MonthReportView>("_monthReport");
            typeof(MonthReportView).GetMethod("CloseAndContinue", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(mr, null);
            yield return null;

            var end = GetField<EndGameView>("_endGame");
            Assert.DoesNotThrow(() => end.CopyReplayCode());
            var txt = end.CopyButtonText;
            Assert.IsTrue(txt == Localization.T("copied") || txt == Localization.T("copy_manual"));
        }

        [Test]
        public void FormatThreshold_Shows4DecimalsNearBoundary()
        {
            Assert.AreEqual("3.9990", GoldenSeasonView.FormatThresholdNumber(3.999, 4.0));
            Assert.AreEqual("4.0000", GoldenSeasonView.FormatThresholdNumber(4.0, 4.0));
            Assert.AreEqual("2.50", GoldenSeasonView.FormatThresholdNumber(2.5, 4.0));
        }

        [UnityTest]
        public IEnumerator EstBox_ThreeWarningsSimultaneous_NoOverlapAndConsistentRounding()
        {
            _view.StartSession("FXB2", "1", gradedMode: false);
            var d = new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront, BuyColdStorage = true, ExpandPlant = true };
            typeof(GoldenSeasonView).GetField("_d", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_view, d);
            _view.RefreshForecastOnly();
            Canvas.ForceUpdateCanvases();
            yield return null;

            var estText = GetField<TextMeshProUGUI>("_estText");
            var estWarn = GetField<TextMeshProUGUI>("_estWarnText");
            var closeBtn = GetField<Button>("_btnCloseMonth");
            var estBox = estText.transform.parent as RectTransform;
            Assert.NotNull(estBox.GetComponent<RectMask2D>());

            string warn = estWarn.text;
            Assert.IsTrue(warn.Contains(Localization.T("est_warn_load")));
            Assert.IsTrue(warn.Contains(" | "));
            Assert.IsFalse(warn.Contains(" ("));

            Rect WorldRect(RectTransform rt)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                return new Rect(c[0].x, c[0].y, c[2].x - c[0].x, c[2].y - c[0].y);
            }
            Assert.IsFalse(WorldRect(estBox).Overlaps(WorldRect(closeBtn.GetComponent<RectTransform>())));
            Assert.IsFalse(WorldRect(estText.GetComponent<RectTransform>()).Overlaps(WorldRect(estWarn.GetComponent<RectTransform>())));
        }

        [UnityTest]
        public IEnumerator PopupCancel_OnlyClosesTopMost_AndRespectsReviewMode()
        {
            _view.StartSession("001", "23", gradedMode: false);
            _view.SetContainersForTest(2);
            _view.TryCloseMonth();
            yield return null;

            var mr = GetField<MonthReportView>("_monthReport");
            var help = GetField<HelpPopup>("_helpPopup");
            var mrRoot = typeof(MonthReportView).GetField("_root", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(mr) as GameObject;
            var helpRoot = typeof(HelpPopup).GetField("_root", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(help) as GameObject;

            Assert.IsNull(_root.GetComponent<ICancelHandler>());
            Assert.NotNull(mrRoot.GetComponent<ICancelHandler>());
            Assert.NotNull(helpRoot.GetComponent<ICancelHandler>());

            // Non-review MonthReport must ignore Cancel
            var mrBtn = mrRoot.GetComponentInChildren<Button>().gameObject;
            ExecuteEvents.ExecuteHierarchy<ICancelHandler>(mrBtn, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
            Assert.IsTrue(mr.IsOpen);

            // Re-open in review mode, stack Help on top: Cancel closes ONLY Help first
            typeof(MonthReportView).GetMethod("CloseAndContinue", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(mr, null);
            var rep = typeof(GoldenSeasonView).GetField("_lastReport", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_view) as MonthReportSnapshot;
            mr.Show(rep, new Decision { Containers = 2 }, isReviewMode: true, onContinue: null);
            help.ShowOnboarding();
            yield return null;

            var helpBtn = helpRoot.GetComponentInChildren<Button>().gameObject;
            ExecuteEvents.ExecuteHierarchy<ICancelHandler>(helpBtn, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
            Assert.IsFalse(help.IsOpen);
            Assert.IsTrue(mr.IsOpen);

            // Next Cancel closes review MonthReport
            mrBtn = mrRoot.GetComponentInChildren<Button>().gameObject;
            ExecuteEvents.ExecuteHierarchy<ICancelHandler>(mrBtn, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
            Assert.IsFalse(mr.IsOpen);
        }

        [UnityTest]
        public IEnumerator EndGame_BtnRestart_DoesNotOverlap_MonthReport_BtnContinue()
        {
            var mr = GetField<MonthReportView>("_monthReport");
            var end = GetField<EndGameView>("_endGame");
            var mrRoot = typeof(MonthReportView).GetField("_root", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(mr) as GameObject;
            var endRoot = typeof(EndGameView).GetField("_root", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(end) as GameObject;
            mrRoot.SetActive(true);
            endRoot.SetActive(true);
            Canvas.ForceUpdateCanvases();
            yield return null;

            Rect WorldRect(RectTransform rt)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                return new Rect(c[0].x, c[0].y, c[2].x - c[0].x, c[2].y - c[0].y);
            }
            Assert.IsFalse(WorldRect(mr.ContinueButtonRect).Overlaps(WorldRect(end.RestartButtonRect)));
            mrRoot.SetActive(false);
            endRoot.SetActive(false);
        }

        [UnityTest]
        public IEnumerator HelpPopup_SixCards_AllStageSpritesLoaded()
        {
            var help = GetField<HelpPopup>("_helpPopup");
            Assert.AreEqual(6, help.CardCount);
            Assert.IsTrue(help.AllSpritesLoaded, "All 6 HelpPopup stage JPG sprites must load from Resources/Art/");
            help.ShowOnboarding();
            for (int i = 0; i < 6; i++)
            {
                help.SetCardForTest(i);
                Assert.NotNull(help.CurrentSprite, $"HelpPopup card {i} missing illustration sprite");
            }
            help.ClickSkipForTest();
            yield return null;
        }

        [UnityTest]
        public IEnumerator YardStripView_ExactTruckCounts_AndAllSpritesLoaded()
        {
            _view.StartSession("SVYARD", "23", gradedMode: false);
            yield return null;

            var yard = _view.YardStrip;
            Assert.NotNull(yard);
            Assert.AreEqual(9, yard.TotalTruckPoolSize);
            Assert.IsTrue(yard.AllSpritesLoaded, "All 15 YardStripView sprites must load from Resources/Art/");

            foreach (int c in new[] { 0, 3, 5 })
            {
                _view.SetContainersForTest(c);
                Assert.AreEqual(c, yard.ActiveTruckCount);
            }

            // Test expanded capacity (7 containers)
            var d = typeof(GoldenSeasonView).GetField("_d", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_view) as Decision;
            d.Containers = 2;
            d.ExpandPlant = true;
            _view.TryCloseMonth();
            var mr = GetField<MonthReportView>("_monthReport");
            typeof(MonthReportView).GetMethod("CloseAndContinue", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(mr, null);
            yield return null;

            _view.SetContainersForTest(7);
            Assert.AreEqual(7, yard.ActiveTruckCount);
        }

        [UnityTest]
        public IEnumerator Accordion_SingleOpen_AndHighlightsMatchingYardStage()
        {
            _view.StartSession("SVACC", "23", gradedMode: false);
            yield return null;

            _view.ToggleAccordion(1);
            Assert.AreEqual(1, _view.OpenAccordionIndex);
            Assert.AreEqual(1, _view.YardStrip.HighlightedStage);

            _view.ToggleAccordion(2);
            Assert.AreEqual(2, _view.OpenAccordionIndex);
            Assert.AreEqual(5, _view.YardStrip.HighlightedStage);

            _view.CloseAllAccordions();
            Assert.AreEqual(-1, _view.OpenAccordionIndex);
            Assert.IsNull(_view.YardStrip.HighlightedStage);
        }

        [UnityTest]
        public IEnumerator MonthReport_WaterfallAndFormulas_MatchBreakdown()
        {
            _view.StartSession("SVMR", "1", gradedMode: false);
            _view.SetContainersForTest(4);
            _view.TryCloseMonth();
            yield return null;

            var mr = GetField<MonthReportView>("_monthReport");
            Assert.IsTrue(mr.IsOpen);
            Assert.AreEqual(10, mr.WaterfallBarCount);
            Assert.AreEqual(8, mr.FormulaSectionCount);

            mr.SetTab(true);
            Assert.IsTrue(mr.IsFormulaTabOpen);

            var rep = typeof(GoldenSeasonView).GetField("_lastReport", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(_view) as MonthReportSnapshot;
            Assert.NotNull(rep.Breakdown);
            double sum = rep.Breakdown.GoodsCost + rep.Breakdown.TestCost + rep.Breakdown.TransportCost + rep.Breakdown.FixedCost + rep.Interest;
            Assert.AreEqual(rep.Costs, sum, 1e-9);
        }

        [UnityTest]
        public IEnumerator EndGame_RestartConfirm_AndReviewMonthBar()
        {
            _view.StartSession("FXB2", "1", gradedMode: true);
            var d = new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront, BuyColdStorage = true, ExpandPlant = true };
            typeof(GoldenSeasonView).GetField("_d", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_view, d);
            _view.TryCloseMonth();
            GetField<RiskConfirmPopup>("_riskConfirm").Confirm();
            yield return null;

            var mr = GetField<MonthReportView>("_monthReport");
            typeof(MonthReportView).GetMethod("CloseAndContinue", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(mr, null);
            yield return null;

            var end = GetField<EndGameView>("_endGame");
            Assert.IsTrue(end.IsOpen);
            Assert.AreEqual(1, end.ReviewMonthButtonCount);

            // Cooldown blocks immediate restart click
            end.ClickRestartForTest();
            Assert.IsFalse(end.IsConfirmRestartOpen);

            // Wait past 0.6s cooldown -> confirmation dialog opens
            yield return new WaitForSecondsRealtime(0.7f);
            end.ClickRestartForTest();
            Assert.IsTrue(end.IsConfirmRestartOpen);
            end.ConfirmRestartNow();
            Assert.IsFalse(end.IsOpen);
        }

        [UnityTest]
        public IEnumerator ReducedMotion_SkipsDispatchAnimationImmediately()
        {
            UIAssets.ReducedMotion = true;
            _view.StartSession("SVRM", "23", gradedMode: false);
            _view.SetContainersForTest(3);
            _view.TryCloseMonth();
            yield return null;

            Assert.IsFalse(_view.YardStrip.IsAnimating);
            Assert.IsTrue(_view.IsMonthReportVisible);
        }
    }
}
