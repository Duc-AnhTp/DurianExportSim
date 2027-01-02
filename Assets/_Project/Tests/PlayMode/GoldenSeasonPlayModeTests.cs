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
            PlayerPrefs.DeleteKey(Localization.LangPrefKey);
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
        public IEnumerator SessionMenu_ConfirmationStartsWithCancelFocused_PreservesRunOnCancel()
        {
            _view.StartSession("001", "23", gradedMode: false);
            yield return null;

            var showMenu = typeof(GoldenSeasonView).GetMethod("ShowMenu", BindingFlags.NonPublic | BindingFlags.Instance);
            showMenu.Invoke(_view, new object[] { true, false });
            yield return null;

            var resume = GetField<Button>("_resume");
            Assert.NotNull(resume);
            Assert.AreEqual(resume.gameObject, EventSystem.current.currentSelectedGameObject);
            Assert.AreEqual(Localization.T("cancel"), resume.GetComponentInChildren<TextMeshProUGUI>().text);

            var closeMenu = typeof(GoldenSeasonView).GetMethod("CloseMenu", BindingFlags.NonPublic | BindingFlags.Instance);
            closeMenu.Invoke(_view, null);
            yield return null;

            Assert.AreEqual(0, _view.CompletedMonthsCount);
            Assert.IsNotNull(GetField<GameObject>("_dashboardRoot"));
        }

        [UnityTest]
        public IEnumerator ForecastWarning_DistinguishesNearEqualOverAndKeepsStressSeparate()
        {
            Assert.IsTrue(GoldenSeasonView.DebtWarning(4.0).Contains("4.00"));
            Assert.IsTrue(GoldenSeasonView.DebtWarning(4.0001).Contains("vượt"));
            Assert.IsTrue(GoldenSeasonView.DebtWarning(3.4).Contains("gần"));

            string stressNear = GoldenSeasonView.StressDebtWarning(3.41);
            string stressEqual = GoldenSeasonView.StressDebtWarning(4.0);
            string stressOver = GoldenSeasonView.StressDebtWarning(4.70);
            Assert.IsTrue(stressNear.Contains("4.00"));
            Assert.IsTrue(stressEqual.Contains("chạm"));
            Assert.IsTrue(stressOver.Contains("vượt"));
            yield return null;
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
            Assert.AreEqual(6, YardStripView.StageCount);
            Assert.AreEqual(9, yard.TotalTruckPoolSize);
            Assert.IsTrue(yard.AllSpritesLoaded, "All 20 CP1 diorama sprites must load from Resources/Art/");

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
            Assert.AreEqual(4, _view.YardStrip.HighlightedStage);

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

        [UnityTest]
        public IEnumerator Localization_DefaultsToZH_WhenPlayerPrefsEmpty()
        {
            PlayerPrefs.DeleteKey(Localization.LangPrefKey);
            Localization.LoadSavedLang();
            Assert.AreEqual(Lang.ZH, Localization.Current);
            Assert.AreEqual("十亿盾", Localization.T("unit_bil"));
            Assert.AreEqual("术语表：", Localization.T("glossary_title"));
            Assert.AreEqual("减少动效", Localization.T("reduced_motion"));
            Assert.AreEqual("点击跳过", Localization.T("yard_skip_hint"));
            Assert.AreEqual("已锁定", Localization.T("forced_lock_short"));
            Assert.AreEqual("已锁定", Localization.T("yard_locked_slot"));
            Assert.AreEqual("总览与收支图", Localization.T("mr_tab_overview"));

            Localization.Current = Lang.EN;
            Localization.LoadSavedLang();
            Assert.AreEqual(Lang.EN, Localization.Current);
            Assert.AreEqual((int)Lang.EN, PlayerPrefs.GetInt(Localization.LangPrefKey));
            PlayerPrefs.DeleteKey(Localization.LangPrefKey);
            yield return null;
        }

        [UnityTest]
        public IEnumerator YardStrip_SkipPillClearOfBadge_ZeroWorkersAtZero_AndNoHardcodedCap()
        {
            _view.StartSession("SVYARD2", "23", gradedMode: false);
            _view.SetContainersForTest(0);
            Canvas.ForceUpdateCanvases();
            yield return null;

            var yard = _view.YardStrip;
            Assert.AreEqual(0, yard.ActiveWorkerCount);

            var factoryBadge = typeof(YardStripView).GetField("_factoryBadgeTxt", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(yard) as TextMeshProUGUI;
            Assert.AreEqual(Localization.F("yard_cap_fmt", 4), factoryBadge.text);
            Assert.IsFalse(factoryBadge.text.Contains("Cap 4"));

            // Ensure SkipHintPill does not overlap "0 / 5" count badge
            var skipOverlay = typeof(YardStripView).GetField("_skipOverlay", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(yard) as GameObject;
            skipOverlay.SetActive(true);
            Canvas.ForceUpdateCanvases();
            Rect WorldRect(RectTransform rt)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                return new Rect(c[0].x, c[0].y, c[2].x - c[0].x, c[2].y - c[0].y);
            }
            Assert.IsFalse(WorldRect(yard.SkipHintPillRect).Overlaps(WorldRect(yard.YardCountBadgeRect)));
            skipOverlay.SetActive(false);

            // Verify 0 crates & empty ship deck at 0 containers
            var crates = typeof(YardStripView).GetField("_orchardCrates", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(yard) as Image[];
            for (int i = 0; i < crates.Length; i++)
                Assert.IsFalse(crates[i].gameObject.activeSelf);
            var shipBoxes = typeof(YardStripView).GetField("_shipBoxes", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(yard) as Image[];
            for (int i = 0; i < shipBoxes.Length; i++)
                Assert.IsFalse(shipBoxes[i].gameObject.activeSelf);

            // Verify height is 290 px seamless diorama
            var rootRt = typeof(YardStripView).GetField("_rootRt", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(yard) as RectTransform;
            Assert.AreEqual(290f, rootRt.rect.height, 2f);
        }

        [UnityTest]
        public IEnumerator EstFormulaPopover_ShowsSubstitutedFormulaWithEquals_AndOpeningAccordionDoesNotTickT1()
        {
            _view.StartSession("SVEST", "23", gradedMode: false);
            yield return null;

            var detail = GetField<TextMeshProUGUI>("_estFormulaDetailTxt");
            Assert.IsTrue(detail.text.Contains("="));
            Assert.IsTrue(detail.text.Contains("×"));

            // Opening accordion 1 alone must NOT tick T1 sourcing checklist
            _view.ToggleAccordion(1);
            yield return null;
            var chk2 = GetField<TextMeshProUGUI>("_t1Chk2");
            Assert.IsFalse(chk2.text.StartsWith("✓ "));
        }

        [UnityTest]
        public IEnumerator DispatchAnimation_DefersHistoryAndHudRefresh_UntilComplete()
        {
            UIAssets.ReducedMotion = false;
            _view.StartSession("SVDISP", "23", gradedMode: false);
            _view.SetContainersForTest(2);
            yield return null;

            var hudMonth = GetField<TextMeshProUGUI>("_hudMonth");
            string month1Text = hudMonth.text;

            _view.TryCloseMonth();
            yield return null;

            Assert.AreEqual(1, _view.CompletedMonthsCount);
            Assert.IsTrue(_view.YardStrip.IsAnimating);
            Assert.IsFalse(_view.IsMonthReportVisible);
            Assert.AreEqual(month1Text, hudMonth.text, "HUD must stay on Month 1 during Month 1 dispatch animation");

            _view.YardStrip.SkipAnimation();
            yield return null;

            Assert.IsTrue(_view.IsMonthReportVisible);
            Assert.AreNotEqual(month1Text, hudMonth.text, "HUD advances only after dispatch completes");
            UIAssets.ReducedMotion = true;
        }

        [UnityTest]
        public IEnumerator EndGame_DecouplesProfitCheck_SkipsInactiveColdLesson_AndPracticeModeNotice()
        {
            // Run a session where player buys cold storage in M1, goes bankrupt in M1 or checks EndGame logic
            var session = new GameSession("PRAC1", "42");
            // Construct a run: play M1 with cold+expand+5 -> bankrupt unsettled in M1
            session.Play(new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront, BuyColdStorage = true, ExpandPlant = true });

            var end = GetField<EndGameView>("_endGame");
            end.Show(session, isGradedMode: false, onRestart: null, onReviewMonth: null);
            yield return null;

            // Practice mode shows notice, hides legacy submission prompt
            var submitPrompt = typeof(EndGameView).GetField("_submitPrompt", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(end) as TextMeshProUGUI;
            Assert.AreEqual(Localization.T("end_practice_notice"), submitPrompt.text);

            // Cold storage never activated (active months == 0) -> must NOT recommend lesson_cold
            var lessons = typeof(EndGameView).GetField("_lessons", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(end) as TextMeshProUGUI;
            Assert.IsFalse(lessons.text.Contains(Localization.T("lesson_cold")));

            // MonthReviewBar buttons are 44px high and have prefix marker
            var btns = typeof(EndGameView).GetField("_monthButtons", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(end) as System.Collections.Generic.List<GameObject>;
            Assert.AreEqual(1, btns.Count);
            Assert.GreaterOrEqual(btns[0].GetComponent<RectTransform>().sizeDelta.y, 44f);
            Assert.IsTrue(btns[0].GetComponentInChildren<TextMeshProUGUI>().text.StartsWith("!"));

            // Verify MonthReport has NO hardcoded "UNSET"
            var mr = GetField<MonthReportView>("_monthReport");
            mr.Show(session.Reports[0], new Decision { Containers = 5 }, isReviewMode: true, onContinue: null);
            yield return null;
            var pipeLabels = typeof(MonthReportView).GetField("_pipeLabels", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(mr) as TextMeshProUGUI[];
            Assert.IsFalse(pipeLabels[6].text.Contains("UNSET"));
            Assert.IsTrue(pipeLabels[6].text.Contains(Localization.T("mr_pipe_unset")));

            // Verify _chkProfit decouples from won when a bankrupt state has Profit >= 4.0
            var fakeSession = new GameSession("PROF", "7");
            fakeSession.Play(new Decision { Containers = 0 });
            var stateField = typeof(GameSession).GetField("_state", BindingFlags.NonPublic | BindingFlags.Instance);
            var gs = stateField.GetValue(fakeSession) as GameState;
            gs.Outcome = Outcome.Bankrupt;
            gs.Profit = 4.50;
            end.Show(fakeSession, isGradedMode: true, onRestart: null, onReviewMonth: null);
            yield return null;
            var chk12 = typeof(EndGameView).GetField("_chk12m", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(end) as TextMeshProUGUI;
            var chkProfit = typeof(EndGameView).GetField("_chkProfit", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(end) as TextMeshProUGUI;
            Assert.IsTrue(chk12.text.StartsWith("X "));
            Assert.IsTrue(chkProfit.text.StartsWith("✓ "));
        }

        [UnityTest]
        public IEnumerator MonthReport_NoteBoxExpands_AndFormulaArrowsToggle()
        {
            _view.StartSession("SVNB", "1", gradedMode: false);
            _view.SetContainersForTest(3);
            _view.TryCloseMonth();
            yield return null;

            var mr = GetField<MonthReportView>("_monthReport");
            mr.SetTab(true);
            var expandField = typeof(MonthReportView).GetField("_expandedFormulaIdx", BindingFlags.NonPublic | BindingFlags.Instance);
            var refreshExpand = typeof(MonthReportView).GetMethod("RefreshFormulaExpandStates", BindingFlags.NonPublic | BindingFlags.Instance);
            var sections = typeof(MonthReportView).GetField("_formulaSections", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(mr) as IList;
            var sec7 = sections[7];
            var sec7Type = sec7.GetType();
            var titleTxt = sec7Type.GetField("Title").GetValue(sec7) as TextMeshProUGUI;
            var noteBox = sec7Type.GetField("NoteBox").GetValue(sec7) as GameObject;
            Assert.IsTrue(titleTxt.text.StartsWith("▶ "));

            expandField.SetValue(mr, 7);
            refreshExpand.Invoke(mr, null);
            Canvas.ForceUpdateCanvases();
            yield return null;

            Assert.IsTrue(noteBox.activeSelf);
            Assert.IsTrue(titleTxt.text.StartsWith("▼ "));
            Assert.IsNotNull(noteBox.GetComponent<ContentSizeFitter>());
            Assert.GreaterOrEqual(noteBox.GetComponent<LayoutElement>().minHeight, 54f);
            Assert.GreaterOrEqual(noteBox.GetComponent<RectTransform>().rect.height, 54f);

            // Also verify HelpPopup dots are clickable Buttons
            var help = GetField<HelpPopup>("_helpPopup");
            var dots = typeof(HelpPopup).GetField("_dots", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(help) as Image[];
            for (int i = 0; i < dots.Length; i++)
                Assert.NotNull(dots[i].GetComponent<Button>(), $"HelpPopup dot {i} missing Button");
        }

        [UnityTest]
        public IEnumerator YardStripView_HasOwnSubCanvas_AndIconLockLoaded()
        {
            _view.StartSession("SVCANV", "23", gradedMode: false);
            yield return null;

            var yard = _view.YardStrip;
            var rootRt = typeof(YardStripView).GetField("_rootRt", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(yard) as RectTransform;
            Assert.NotNull(rootRt);
            var subCanvas = rootRt.GetComponent<Canvas>();
            Assert.NotNull(subCanvas, "YardStripView must live on its own child Canvas for WebGL perf");
            Assert.IsFalse(subCanvas.overrideSorting);
            Assert.NotNull(subCanvas.GetComponent<GraphicRaycaster>());
            Assert.NotNull(UIAssets.GetArt("icon_lock"), "icon_lock.png must load from Resources/Art/");
            Assert.NotNull(UITheme.PanelFrameSprite());
            Assert.NotNull(UITheme.CardRecessedSprite());
            Assert.NotNull(UITheme.CardElevatedSprite());
            Assert.NotNull(UITheme.StampFrameSprite());
            Assert.NotNull(UITheme.LedgerPatternSprite());
        }

        [UnityTest]
        public IEnumerator UIFactory_DecorativePanelsAndTmp_DefaultRaycastTargetFalse()
        {
            var p = UIFactory.Panel(_root.transform, "DecoPanel", UITheme.CardBg, true);
            Assert.IsFalse(p.GetComponent<Image>().raycastTarget);
            var t = UIFactory.Tmp(p.transform, "DecoText", 14, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.Center);
            Assert.IsFalse(t.raycastTarget);
            var btn = UIFactory.Button(_root.transform, "ClickBtn", "OK", UITheme.Gold, UITheme.TextDark, 14, null);
            Assert.IsTrue(btn.GetComponent<Image>().raycastTarget);
            Assert.IsFalse(btn.GetComponentInChildren<TextMeshProUGUI>().raycastTarget);
            yield return null;
        }

        [UnityTest]
        public IEnumerator TopHud_FiveMetersHaveThresholdTickMarks()
        {
            _view.StartSession("SVTICK", "23", gradedMode: false);
            yield return null;

            var barRow = GameObject.Find("BarRow").transform;
            Assert.AreEqual(5, barRow.childCount);
            Assert.NotNull(barRow.GetChild(0).Find("Track/Tick_20"));
            Assert.NotNull(barRow.GetChild(0).Find("Track/Tick_50"));
            Assert.NotNull(barRow.GetChild(0).Find("Track/Tick_80"));
            Assert.NotNull(barRow.GetChild(1).Find("Track/Tick_75"));
            Assert.NotNull(barRow.GetChild(1).Find("Track/Tick_90"));
            Assert.NotNull(barRow.GetChild(2).Find("Track/Tick_75"));
            Assert.NotNull(barRow.GetChild(3).Find("Track/Tick_40"));
            Assert.NotNull(barRow.GetChild(3).Find("Track/Tick_60"));
            Assert.NotNull(barRow.GetChild(4).Find("Track/Tick_100"));
        }

        [UnityTest]
        public IEnumerator SoundManager_MutePersists_AndLoadsAll8ClipsUnder300KB()
        {
            PlayerPrefs.DeleteKey(SoundManager.MutePrefKey);
            SoundManager.LoadSavedMute();
            Assert.IsFalse(SoundManager.Muted);
            Assert.IsTrue(SoundManager.ToggleMute());
            SoundManager.LoadSavedMute();
            Assert.IsTrue(SoundManager.Muted);
            Assert.DoesNotThrow(() => SoundManager.Play(SfxId.Click));
            PlayerPrefs.DeleteKey(SoundManager.MutePrefKey);
            SoundManager.LoadSavedMute();

            Assert.NotNull(SoundManager.Instance);
            Assert.AreEqual(8, SoundManager.Instance.LoadedClipCount);

            string sfxDir = System.IO.Path.Combine(Application.dataPath, "_Project/Resources/Audio/SFX");
            long total = 0;
            foreach (var f in System.IO.Directory.GetFiles(sfxDir, "*.*"))
            {
                if (f.EndsWith(".meta")) continue;
                total += new System.IO.FileInfo(f).Length;
            }
            Assert.LessOrEqual(total, 307200L, $"SFX dir must be <= 300 KB, got {total} bytes");
            yield return null;
        }

        [UnityTest]
        public IEnumerator UIEffect_AttachedOnlyToMainCtas_AndReducedMotionDisablesShiny()
        {
            var btnStart = GetField<Button>("_btnStart");
            var btnClose = GetField<Button>("_btnCloseMonth");
            var fxStart = btnStart.GetComponent<Coffee.UIEffects.UIEffect>();
            var fxClose = btnClose.GetComponent<Coffee.UIEffects.UIEffect>();
            Assert.NotNull(fxStart);
            Assert.NotNull(fxClose);

            // Under ReducedMotion = true (SetUp default), shiny transition must be None
            Assert.AreEqual(Coffee.UIEffects.TransitionFilter.None, fxStart.transitionFilter);
            Assert.AreEqual(Coffee.UIEffects.TransitionFilter.None, fxClose.transitionFilter);

            // PrimeTween helper must snap cleanly when ReducedMotion is enabled
            UIJuice.PopScale(btnStart.transform, 0.5f, 0.25f);
            Assert.AreEqual(Vector3.one, btnStart.transform.localScale);
            UIJuice.PunchScale(btnStart.transform, 0.1f, 0.15f);
            Assert.AreEqual(Vector3.one, btnStart.transform.localScale);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PracticeTelemetry_PracticeMode_WritesValidJsonWithRequiredKeys()
        {
            PracticeTelemetry.CancelAndReset();
            _view.StartSession("PRACTELEM", "23", gradedMode: false);
            Assert.IsTrue(PracticeTelemetry.IsActive);

            PracticeTelemetry.RecordHelpClick("tip_debt");
            PracticeTelemetry.RecordDecisionRevision(1);
            PracticeTelemetry.RecordDispatchAnimShown();
            PracticeTelemetry.RecordDispatchAnimSkipped(1);
            _view.SetContainersForTest(2);
            _view.TryCloseMonth();
            yield return null;

            PracticeTelemetry.Flush();
            string path = PracticeTelemetry.LastWrittenPath;
            string json = PracticeTelemetry.LastJson;
            Assert.IsNotNull(path);
            Assert.IsTrue(System.IO.File.Exists(path));
            Assert.IsTrue(json.Contains("\"schema\": \"muavang-telemetry-v1\""));
            Assert.IsTrue(json.Contains("\"mode\": \"practice\""));
            Assert.IsTrue(json.Contains($"\"ruleset_hash\": \"{Balance.RulesetHash}\""));
            Assert.IsTrue(json.Contains("\"screen_dwell_ms\":"));
            Assert.IsTrue(json.Contains("\"help_clicks\":"));
            Assert.IsTrue(json.Contains("\"tip_debt\": 1"));
            Assert.IsTrue(json.Contains("\"dispatch_anim\":"));
            Assert.IsTrue(json.Contains("\"decision_revisions_per_month\":"));
            Assert.IsTrue(json.Contains("\"outcome\":"));

            System.IO.File.Delete(path);
            PracticeTelemetry.CancelAndReset();
        }

        [UnityTest]
        public IEnumerator PracticeTelemetry_GradedMode_DisabledAndWritesNothing()
        {
            PracticeTelemetry.CancelAndReset();
            string dir = Application.persistentDataPath;
            int before = System.IO.Directory.Exists(dir)
                ? System.IO.Directory.GetFiles(dir, "playtest_telemetry_*.json").Length
                : 0;

            _view.StartSession("GRADTELEM", "23", gradedMode: true);
            Assert.IsFalse(PracticeTelemetry.IsActive);
            PracticeTelemetry.RecordHelpClick("tip_cash");
            PracticeTelemetry.RecordDispatchAnimShown();
            PracticeTelemetry.Flush();

            Assert.IsNull(PracticeTelemetry.LastWrittenPath);
            int after = System.IO.Directory.Exists(dir)
                ? System.IO.Directory.GetFiles(dir, "playtest_telemetry_*.json").Length
                : 0;
            Assert.AreEqual(before, after);
            yield return null;
        }
    }
}
