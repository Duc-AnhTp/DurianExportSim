using System;
using System.Collections.Generic;
using System.Globalization;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Game.UI.Localization;

namespace Game.UI
{
    // Giao diện bàn giao uGUI + TextMeshPro 4-Panel (tách MonthReportView, EndGameView, HelpPopup, RiskConfirmPopup)
    public sealed class GoldenSeasonView : MonoBehaviour
    {
        [Tooltip("Khuyến nghị: gán MuaVang-SDF.asset (static SDF từ NotoSansSC + Charset.txt).")]
        [SerializeField] TMP_FontAsset bundledTmpFont;
        [Tooltip("Tùy chọn fallback legacy Font (.ttf/.otf).")]
        [SerializeField] Font bundledFont;

        GameSession _game;
        Decision _d = new Decision();
        MonthReportSnapshot _lastReport;
        readonly List<float> _cashHistory = new List<float>();
        readonly List<float> _profitHistory = new List<float>();
        readonly List<GameObject> _historyRows = new List<GameObject>();

        bool _isGradedMode;
        bool _isSubmitting;
        string _startErrorKey;

        GameObject _startOverlay;
        GameObject _dashboardRoot;
        GameObject _langBarGlobal;
        MonthReportView _monthReport;
        EndGameView _endGame;
        HelpPopup _helpPopup;
        RiskConfirmPopup _riskConfirm;

        // Start screen
        TMP_InputField _idInput, _seedInput;
        TextMeshProUGUI _startTitle, _startSub, _startGoal, _idLabel, _seedLabel, _seedHint, _startErrorText;
        TextMeshProUGUI _practiceTxt, _gradedTxt, _startHelpTxt, _startBtnText, _randBtnText;
        Button _btnPractice, _btnGraded;

        // Top HUD
        TextMeshProUGUI _hudTitle, _hudMonth, _hudModeBadge, _hudHelpTxt;
        TextMeshProUGUI _kpiCashVal, _kpiDebtVal, _kpiRecVal, _kpiProfitVal;
        TextMeshProUGUI _kpiCashLbl, _kpiDebtLbl, _kpiRecLbl, _kpiProfitLbl;
        Image _barCompliance, _barQuality, _barFarmer, _barBuyer, _barLoad;
        TextMeshProUGUI _lblCompliance, _lblQuality, _lblFarmer, _lblBuyer, _lblLoad;
        GameObject _badgeRedLane, _badgeOverload;
        TextMeshProUGUI _badgeRedLaneTxt, _badgeOverloadTxt;
        readonly List<Image> _monthPills = new List<Image>();
        readonly List<Button> _langButtons = new List<Button>();

        // Left Panel (Market & Sparkline)
        TextMeshProUGUI _mktHeader, _mktNews, _mktPrice, _mktBorder, _mktRisk, _chartTitle, _chartEmpty;
        SparklineChart _chart;
        GameObject _eventCard;
        TextMeshProUGUI _eventTitle, _eventDesc;

        // Center Panel (Decisions)
        TextMeshProUGUI _decHeader, _contLabel, _contValText, _contCapText;
        TextMeshProUGUI _linkedLabel, _linkedLeft, _linkedRight;
        TextMeshProUGUI _roadLabel, _roadLeft, _roadRight;
        Slider _linkedSlider, _roadSlider;
        TextMeshProUGUI _testLabel, _payLabel, _investLabel, _forcedConsignTxt;
        Button _btnTestFarm, _btnTestPack, _btnPayNow, _btnPayConsign;
        Button _btnCold, _btnExpand, _btnCloseMonth;
        TextMeshProUGUI _txtTestFarm, _txtTestPack, _txtPayNow, _txtPayConsign;
        TextMeshProUGUI _txtCold, _txtExpand, _txtColdStatus, _txtExpandStatus;
        GameObject _predictBox;
        TextMeshProUGUI _predictText;
        TextMeshProUGUI _estText, _estWarnText, _closeBtnText;

        // Right Panel (Ledger)
        TextMeshProUGUI _ldgHeader, _ldgEmpty, _ldgSummary, _ldgHistoryTitle;
        RectTransform _historyContent;

        // Test/inspection read-only properties
        public int CompletedMonthsCount => _game != null ? _game.Reports.Count : 0;
        public bool IsMonthReportVisible => _monthReport != null && _monthReport.IsOpen;
        public bool IsEndGameVisible => _endGame != null && _endGame.IsOpen;
        public bool IsRiskConfirmVisible => _riskConfirm != null && _riskConfirm.IsOpen;
        public bool IsHelpVisible => _helpPopup != null && _helpPopup.IsOpen;
        public string ForecastWarningText => _estWarnText != null ? _estWarnText.text : "";

        void Start()
        {
            if (bundledTmpFont != null) UITheme.SetTmpFont(bundledTmpFont);
            if (bundledFont != null) UITheme.SetCustomFont(bundledFont);
            EnsureEventSystem();
            BuildUI();
            ShowStartScreen();
        }

        // Kiểm tra EventSystem & InputModule tương thích Unity 2022.2+ và Unity 6; cảnh báo nếu có >1 EventSystem hoặc module sai backend
        void EnsureEventSystem()
        {
            var all = FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (all.Length > 1)
                Debug.LogWarning($"[GoldenSeasonView] Found {all.Length} EventSystems in scene; expected 1.");

            var es = all.Length > 0
                ? all[0]
                : new GameObject("EventSystem", typeof(EventSystem)).GetComponent<EventSystem>();

            var existingModules = es.GetComponents<BaseInputModule>();
            var newInputType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");

#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            bool hasValid = false;
            for (int i = 0; i < existingModules.Length; i++)
            {
                if (newInputType != null && existingModules[i].GetType() == newInputType)
                {
                    hasValid = true;
                }
                else
                {
                    Debug.LogWarning($"[GoldenSeasonView] Removing mismatched InputModule '{existingModules[i].GetType().Name}' under New Input System.");
                    Destroy(existingModules[i]);
                }
            }
            if (!hasValid)
            {
                if (newInputType != null) es.gameObject.AddComponent(newInputType);
                else Debug.LogError("[GoldenSeasonView] InputSystemUIInputModule type not found while ENABLE_INPUT_SYSTEM is active without Legacy Input Manager.");
            }
#elif ENABLE_LEGACY_INPUT_MANAGER && !ENABLE_INPUT_SYSTEM
            bool hasValid = false;
            for (int i = 0; i < existingModules.Length; i++)
            {
                if (existingModules[i] is StandaloneInputModule)
                {
                    hasValid = true;
                }
                else
                {
                    Debug.LogWarning($"[GoldenSeasonView] Removing mismatched InputModule '{existingModules[i].GetType().Name}' under Legacy Input Manager.");
                    Destroy(existingModules[i]);
                }
            }
            if (!hasValid) es.gameObject.AddComponent<StandaloneInputModule>();
#else
            if (existingModules.Length == 0)
            {
                if (newInputType != null) es.gameObject.AddComponent(newInputType);
                else es.gameObject.AddComponent<StandaloneInputModule>();
            }
#endif
        }

        void BuildUI()
        {
            var canvasGo = new GameObject("GoldenSeasonCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var bg = UIFactory.Panel(canvasGo.transform, "Background", UITheme.BgDeep, false);
            UIFactory.Stretch(bg);

            BuildDashboard(bg.transform);
            BuildStartOverlay(bg.transform);

            _monthReport = gameObject.GetComponent<MonthReportView>() ?? gameObject.AddComponent<MonthReportView>();
            _monthReport.Build(bg.transform);

            _endGame = gameObject.GetComponent<EndGameView>() ?? gameObject.AddComponent<EndGameView>();
            _endGame.Build(bg.transform);

            _helpPopup = gameObject.GetComponent<HelpPopup>() ?? gameObject.AddComponent<HelpPopup>();
            _helpPopup.Build(bg.transform);

            _riskConfirm = gameObject.GetComponent<RiskConfirmPopup>() ?? gameObject.AddComponent<RiskConfirmPopup>();
            _riskConfirm.Build(bg.transform);

            BuildTopLanguageBar(bg.transform);
        }

        void BuildTopLanguageBar(Transform root)
        {
            _langBarGlobal = new GameObject("TopLangBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            _langBarGlobal.transform.SetParent(root, false);
            UIFactory.SetRect(_langBarGlobal, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-264, -62), new Vector2(-24, -18));
            var lrl = _langBarGlobal.GetComponent<HorizontalLayoutGroup>();
            lrl.spacing = 6; lrl.childForceExpandWidth = true; lrl.childForceExpandHeight = true;
            _langButtons.Clear();
            foreach (Lang l in Enum.GetValues(typeof(Lang)))
            {
                Lang captured = l;
                var btn = UIFactory.Button(_langBarGlobal.transform, "Lang_" + l, l.ToString(), UITheme.CardBg, UITheme.TextPrimary, 14, () =>
                {
                    Current = captured;
                    RefreshLocalization();
                });
                _langButtons.Add(btn);
            }
            _langBarGlobal.transform.SetAsLastSibling();
        }

        void BuildDashboard(Transform root)
        {
            _dashboardRoot = new GameObject("Dashboard", typeof(RectTransform));
            _dashboardRoot.transform.SetParent(root, false);
            UIFactory.Stretch(_dashboardRoot);

            var top = UIFactory.Panel(_dashboardRoot.transform, "TopHUD", UITheme.PanelBg, true);
            UIFactory.SetRect(top, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -214), new Vector2(-20, -16));

            _hudTitle = UIFactory.Tmp(top.transform, "", 22, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_hudTitle.gameObject, new Vector2(0, 1), new Vector2(0.26f, 1), new Vector2(20, -52), new Vector2(0, -10));

            _hudModeBadge = UIFactory.Tmp(top.transform, "", 13, FontStyles.Bold, UITheme.Cyan, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_hudModeBadge.gameObject, new Vector2(0.26f, 1), new Vector2(0.34f, 1), new Vector2(0, -52), new Vector2(0, -10));

            _hudMonth = UIFactory.Tmp(top.transform, "", 15, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_hudMonth.gameObject, new Vector2(0.35f, 1), new Vector2(0.56f, 1), new Vector2(0, -34), new Vector2(0, -10));

            var pillRow = new GameObject("MonthPills", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            pillRow.transform.SetParent(top.transform, false);
            UIFactory.SetRect(pillRow, new Vector2(0.35f, 1), new Vector2(0.56f, 1), new Vector2(10, -50), new Vector2(-10, -36));
            var prl = pillRow.GetComponent<HorizontalLayoutGroup>();
            prl.spacing = 6; prl.childForceExpandWidth = true; prl.childForceExpandHeight = true;
            for (int i = 0; i < 12; i++)
                _monthPills.Add(UIFactory.Panel(pillRow.transform, "P" + i, UITheme.BorderSubtle, true).GetComponent<Image>());

            // Neo theo cạnh phải cố định cách TopLangBar (-244 từ cạnh phải TopHUD) để không bao giờ chồng lấp trên 16:9 / 16:10 / 21:9 / 5:4
            _badgeRedLane = CreateBadge(top.transform, UITheme.Crimson, out _badgeRedLaneTxt);
            UIFactory.SetRect(_badgeRedLane, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-622, -52), new Vector2(-500, -8));
            _badgeOverload = CreateBadge(top.transform, UITheme.Amber, out _badgeOverloadTxt);
            UIFactory.SetRect(_badgeOverload, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-488, -52), new Vector2(-366, -8));

            var hudHelp = UIFactory.Button(top.transform, "BtnHudHelp", "", UITheme.CardElevated, UITheme.TextPrimary, 13, () => _helpPopup.ShowOnboarding());
            _hudHelpTxt = hudHelp.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(hudHelp.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-354, -52), new Vector2(-256, -8));

            var kpiRow = new GameObject("KPIRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            kpiRow.transform.SetParent(top.transform, false);
            UIFactory.SetRect(kpiRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -138), new Vector2(-20, -64));
            var krl = kpiRow.GetComponent<HorizontalLayoutGroup>();
            krl.spacing = 14; krl.childForceExpandWidth = true; krl.childForceExpandHeight = true;

            CreateKpiCard(kpiRow.transform, UITheme.Emerald, out _kpiCashLbl, out _kpiCashVal);
            CreateKpiCard(kpiRow.transform, UITheme.Crimson, out _kpiDebtLbl, out _kpiDebtVal);
            CreateKpiCard(kpiRow.transform, UITheme.Cyan, out _kpiRecLbl, out _kpiRecVal);
            CreateKpiCard(kpiRow.transform, UITheme.Gold, out _kpiProfitLbl, out _kpiProfitVal);

            var barRow = new GameObject("BarRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            barRow.transform.SetParent(top.transform, false);
            UIFactory.SetRect(barRow, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 12), new Vector2(-20, 52));
            var brl = barRow.GetComponent<HorizontalLayoutGroup>();
            brl.spacing = 14; brl.childForceExpandWidth = true; brl.childForceExpandHeight = true;

            CreateMeter(barRow.transform, out _lblCompliance, out _barCompliance);
            CreateMeter(barRow.transform, out _lblQuality, out _barQuality);
            CreateMeter(barRow.transform, out _lblFarmer, out _barFarmer);
            CreateMeter(barRow.transform, out _lblBuyer, out _barBuyer);
            CreateMeter(barRow.transform, out _lblLoad, out _barLoad);

            var body = new GameObject("Body", typeof(RectTransform));
            body.transform.SetParent(_dashboardRoot.transform, false);
            UIFactory.SetRect(body, new Vector2(0, 0), new Vector2(1, 1), new Vector2(20, 20), new Vector2(-20, -228));

            BuildMarketPanel(body.transform);
            BuildDecisionPanel(body.transform);
            BuildLedgerPanel(body.transform);
        }

        void BuildMarketPanel(Transform parent)
        {
            var p = UIFactory.Panel(parent, "MarketPanel", UITheme.PanelBg, true);
            UIFactory.SetRect(p, new Vector2(0, 0), new Vector2(0.295f, 1), Vector2.zero, new Vector2(-8, 0));

            _mktHeader = UIFactory.Tmp(p.transform, "", 16, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_mktHeader.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -42), new Vector2(-18, -12));

            var newsBox = UIFactory.Panel(p.transform, "NewsBox", UITheme.CardBg, true);
            UIFactory.SetRect(newsBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -150), new Vector2(-18, -50));
            _mktNews = UIFactory.Tmp(newsBox.transform, "", 15, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
            UIFactory.SetRect(_mktNews.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 12), new Vector2(-14, -12));

            var statBox = UIFactory.Panel(p.transform, "StatBox", UITheme.CardBg, true);
            UIFactory.SetRect(statBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -280), new Vector2(-18, -162));
            _mktPrice = UIFactory.Tmp(statBox.transform, "", 15, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_mktPrice.gameObject, new Vector2(0, 0.66f), new Vector2(1, 1), new Vector2(14, 0), new Vector2(-14, 0));
            _mktBorder = UIFactory.Tmp(statBox.transform, "", 15, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_mktBorder.gameObject, new Vector2(0, 0.33f), new Vector2(1, 0.66f), new Vector2(14, 0), new Vector2(-14, 0));
            _mktRisk = UIFactory.Tmp(statBox.transform, "", 15, FontStyles.Normal, UITheme.Amber, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_mktRisk.gameObject, new Vector2(0, 0), new Vector2(1, 0.33f), new Vector2(14, 0), new Vector2(-14, 0));

            _eventCard = UIFactory.Panel(p.transform, "EventCard", UITheme.CrimsonBg, true);
            UIFactory.SetRect(_eventCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -400), new Vector2(-18, -292));
            _eventTitle = UIFactory.Tmp(_eventCard.transform, "", 15, FontStyles.Bold, UITheme.CrimsonText, TextAlignmentOptions.TopLeft, false);
            UIFactory.SetRect(_eventTitle.gameObject, new Vector2(0, 0.52f), new Vector2(1, 1), new Vector2(14, 0), new Vector2(-14, -10));
            _eventDesc = UIFactory.Tmp(_eventCard.transform, "", 14, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
            UIFactory.SetRect(_eventDesc.gameObject, new Vector2(0, 0), new Vector2(1, 0.56f), new Vector2(14, 8), new Vector2(-14, 0));

            var chartBox = UIFactory.Panel(p.transform, "ChartBox", UITheme.CardBg, true);
            UIFactory.SetRect(chartBox, new Vector2(0, 0), new Vector2(1, 1), new Vector2(18, 18), new Vector2(-18, -412));
            _chartTitle = UIFactory.Tmp(chartBox.transform, "", 13, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_chartTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(14, -32), new Vector2(-14, -6));

            var chartGo = new GameObject("Sparkline", typeof(RectTransform), typeof(CanvasRenderer), typeof(SparklineChart));
            chartGo.transform.SetParent(chartBox.transform, false);
            UIFactory.SetRect(chartGo, Vector2.zero, Vector2.one, new Vector2(8, 10), new Vector2(-8, -36));
            _chart = chartGo.GetComponent<SparklineChart>();

            _chartEmpty = UIFactory.Tmp(chartBox.transform, "", 14, FontStyles.Italic, UITheme.TextMuted, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_chartEmpty.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 14), new Vector2(-14, -36));
        }

        void BuildDecisionPanel(Transform parent)
        {
            var p = UIFactory.Panel(parent, "DecisionPanel", UITheme.PanelBg, true);
            UIFactory.SetRect(p, new Vector2(0.295f, 0), new Vector2(0.715f, 1), new Vector2(8, 0), new Vector2(-8, 0));

            _decHeader = UIFactory.Tmp(p.transform, "", 16, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_decHeader.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -42), new Vector2(-20, -12));

            // ScrollRect giữa màn hình (chống tràn ở 1280x720 và 21:9); Footer Forecast + Close ghim đáy cố định
            var sr = UIFactory.ScrollArea(p.transform, "DecisionScroll", out var content);
            UIFactory.SetRect(sr.gameObject, new Vector2(0, 0), new Vector2(1, 1), new Vector2(20, 218), new Vector2(-20, -48));

            var cCard = UIFactory.Panel(content, "ContCard", UITheme.CardBg, true);
            cCard.AddComponent<LayoutElement>().minHeight = 86f;
            _contLabel = UIFactory.Tmp(cCard.transform, "", 16, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_contLabel.gameObject, new Vector2(0, 0.5f), new Vector2(0.62f, 1), new Vector2(16, 0), new Vector2(0, -6));
            _contCapText = UIFactory.Tmp(cCard.transform, "", 13, FontStyles.Normal, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_contCapText.gameObject, new Vector2(0, 0), new Vector2(0.62f, 0.5f), new Vector2(16, 6), Vector2.zero);

            var minus = UIFactory.Button(cCard.transform, "BtnMinus", "−", UITheme.CardElevated, UITheme.TextPrimary, 24, () => { _d.Containers = Mathf.Max(0, _d.Containers - 1); RefreshForecastOnly(); });
            UIFactory.SetRect(minus.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-190, -24), new Vector2(-138, 24));
            _contValText = UIFactory.Tmp(cCard.transform, "3", 26, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_contValText.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-138, -24), new Vector2(-68, 24));
            var plus = UIFactory.Button(cCard.transform, "BtnPlus", "+", UITheme.CardElevated, UITheme.TextPrimary, 24, () => { if (_game != null) _d.Containers = Mathf.Min(_game.State.MaxContainers, _d.Containers + 1); RefreshForecastOnly(); });
            UIFactory.SetRect(plus.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-68, -24), new Vector2(-16, 24));

            var lCard = UIFactory.Panel(content, "LinkedCard", UITheme.CardBg, true);
            lCard.AddComponent<LayoutElement>().minHeight = 86f;
            _linkedLabel = UIFactory.Tmp(lCard.transform, "", 15, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_linkedLabel.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -32), new Vector2(-16, -6));
            _linkedLeft = UIFactory.Tmp(lCard.transform, "", 13, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_linkedLeft.gameObject, new Vector2(0, 0), new Vector2(0.5f, 0.4f), new Vector2(16, 6), Vector2.zero);
            _linkedRight = UIFactory.Tmp(lCard.transform, "", 13, FontStyles.Normal, UITheme.TextMuted, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_linkedRight.gameObject, new Vector2(0.5f, 0), new Vector2(1, 0.4f), Vector2.zero, new Vector2(-16, 6));
            _linkedSlider = CreateSteppedSlider(lCard.transform, UITheme.Emerald, v => { _d.LinkedShare = v / 10f; RefreshForecastOnly(); });
            UIFactory.SetRect(_linkedSlider.gameObject, new Vector2(0, 0.4f), new Vector2(1, 0.68f), new Vector2(16, 0), new Vector2(-16, 0));

            var rCard = UIFactory.Panel(content, "RoadCard", UITheme.CardBg, true);
            rCard.AddComponent<LayoutElement>().minHeight = 86f;
            _roadLabel = UIFactory.Tmp(rCard.transform, "", 15, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_roadLabel.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -32), new Vector2(-16, -6));
            _roadLeft = UIFactory.Tmp(rCard.transform, "", 13, FontStyles.Bold, UITheme.Cyan, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_roadLeft.gameObject, new Vector2(0, 0), new Vector2(0.5f, 0.4f), new Vector2(16, 6), Vector2.zero);
            _roadRight = UIFactory.Tmp(rCard.transform, "", 13, FontStyles.Normal, UITheme.TextMuted, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_roadRight.gameObject, new Vector2(0.5f, 0), new Vector2(1, 0.4f), Vector2.zero, new Vector2(-16, 6));
            _roadSlider = CreateSteppedSlider(rCard.transform, UITheme.Cyan, v => { _d.RoadShare = v / 10f; RefreshForecastOnly(); });
            UIFactory.SetRect(_roadSlider.gameObject, new Vector2(0, 0.4f), new Vector2(1, 0.68f), new Vector2(16, 0), new Vector2(-16, 0));

            MakePairSection(content, out _testLabel, false, out _, 48f, out var testRowGo);
            _btnTestFarm = UIFactory.Button(testRowGo.transform, "BtnTestFarm", "", UITheme.CardBg, UITheme.TextPrimary, 14, () => { _d.Testing = TestTiming.AtFarm; RefreshForecastOnly(); });
            _txtTestFarm = _btnTestFarm.GetComponentInChildren<TextMeshProUGUI>();
            _btnTestPack = UIFactory.Button(testRowGo.transform, "BtnTestPack", "", UITheme.CardBg, UITheme.TextPrimary, 14, () => { _d.Testing = TestTiming.AfterPacking; RefreshForecastOnly(); });
            _txtTestPack = _btnTestPack.GetComponentInChildren<TextMeshProUGUI>();

            MakePairSection(content, out _payLabel, true, out _forcedConsignTxt, 52f, out var payRowGo);
            _btnPayNow = UIFactory.Button(payRowGo.transform, "BtnPayNow", "", UITheme.CardBg, UITheme.TextPrimary, 13, () => { _d.Payment = Payment.Upfront; RefreshForecastOnly(); });
            _txtPayNow = _btnPayNow.GetComponentInChildren<TextMeshProUGUI>();
            _btnPayConsign = UIFactory.Button(payRowGo.transform, "BtnPayConsign", "", UITheme.CardBg, UITheme.TextPrimary, 13, () => { _d.Payment = Payment.Consignment; RefreshForecastOnly(); });
            _txtPayConsign = _btnPayConsign.GetComponentInChildren<TextMeshProUGUI>();

            MakePairSection(content, out _investLabel, false, out _, 68f, out var invRowGo);
            _btnCold = CreateInvestButton(invRowGo.transform, "BtnCold", out _txtCold, out _txtColdStatus, () => { _d.BuyColdStorage = !_d.BuyColdStorage; RefreshForecastOnly(); });
            _btnExpand = CreateInvestButton(invRowGo.transform, "BtnExpand", out _txtExpand, out _txtExpandStatus, () => { _d.ExpandPlant = !_d.ExpandPlant; RefreshForecastOnly(); });

            _predictBox = UIFactory.Panel(content, "PredictHint", UITheme.CardElevated, true);
            _predictBox.AddComponent<LayoutElement>().minHeight = 46f;
            _predictText = UIFactory.Tmp(_predictBox.transform, "", 13, FontStyles.Italic, UITheme.Gold, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_predictText.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 6), new Vector2(-14, -6));
            _predictBox.SetActive(false);

            // Footer ghim đáy: Forecast đồng thời (tăng chiều cao + auto-size + RectMask2D chống tràn đè BtnCloseMonth) + CTA Chốt tháng
            var estBox = UIFactory.Panel(p.transform, "EstBox", UITheme.CardBg, true);
            estBox.AddComponent<RectMask2D>();
            UIFactory.SetRect(estBox, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 84), new Vector2(-20, 208));
            _estText = UIFactory.Tmp(estBox.transform, "", 13, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            _estText.enableAutoSizing = true;
            _estText.fontSizeMin = 9.5f;
            _estText.fontSizeMax = 13f;
            _estText.overflowMode = TextOverflowModes.Ellipsis;
            UIFactory.SetRect(_estText.gameObject, new Vector2(0, 0.56f), new Vector2(1, 1), new Vector2(14, 2), new Vector2(-14, -4));
            _estWarnText = UIFactory.Tmp(estBox.transform, "", 13, FontStyles.Bold, UITheme.Amber, TextAlignmentOptions.MidlineLeft, false);
            _estWarnText.enableAutoSizing = true;
            _estWarnText.fontSizeMin = 9.5f;
            _estWarnText.fontSizeMax = 12.5f;
            _estWarnText.overflowMode = TextOverflowModes.Ellipsis;
            UIFactory.SetRect(_estWarnText.gameObject, new Vector2(0, 0), new Vector2(1, 0.56f), new Vector2(14, 4), new Vector2(-14, -2));

            _btnCloseMonth = UIFactory.Button(p.transform, "BtnCloseMonth", "", UITheme.Gold, UITheme.TextDark, 20, TryCloseMonth);
            _closeBtnText = _btnCloseMonth.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_btnCloseMonth.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 18), new Vector2(-20, 74));
        }

        GameObject MakePairSection(Transform content, out TextMeshProUGUI label, bool hasAlert, out TextMeshProUGUI alertText, float btnHeight, out GameObject rowGo)
        {
            var wrap = new GameObject("PairSection", typeof(RectTransform), typeof(VerticalLayoutGroup));
            wrap.transform.SetParent(content, false);
            var vlg = wrap.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 4; vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;

            var hdr = new GameObject("Header", typeof(RectTransform));
            hdr.transform.SetParent(wrap.transform, false);
            hdr.AddComponent<LayoutElement>().minHeight = 24f;
            label = UIFactory.Tmp(hdr.transform, "", 14, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(label.gameObject, new Vector2(0, 0), new Vector2(hasAlert ? 0.52f : 1f, 1), Vector2.zero, Vector2.zero);
            alertText = null;
            if (hasAlert)
            {
                // Rect dương cùng neo trên với label (sửa lỗi chiều cao âm v2.2.1)
                var a = UIFactory.Tmp(hdr.transform, "", 13, FontStyles.Bold, UITheme.CrimsonText, TextAlignmentOptions.MidlineRight, false);
                UIFactory.SetRect(a.gameObject, new Vector2(0.45f, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero);
                a.gameObject.SetActive(false);
                alertText = a;
            }

            rowGo = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(wrap.transform, false);
            var hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10; hlg.childControlWidth = true; hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;
            rowGo.AddComponent<LayoutElement>().minHeight = btnHeight;
            return wrap;
        }

        void BuildLedgerPanel(Transform parent)
        {
            var p = UIFactory.Panel(parent, "LedgerPanel", UITheme.PanelBg, true);
            UIFactory.SetRect(p, new Vector2(0.715f, 0), new Vector2(1, 1), new Vector2(8, 0), Vector2.zero);

            _ldgHeader = UIFactory.Tmp(p.transform, "", 16, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_ldgHeader.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -42), new Vector2(-18, -12));

            var repBox = UIFactory.Panel(p.transform, "ReportBox", UITheme.CardBg, true);
            UIFactory.SetRect(repBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -292), new Vector2(-18, -50));

            _ldgEmpty = UIFactory.Tmp(repBox.transform, "", 15, FontStyles.Italic, UITheme.TextMuted, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_ldgEmpty.gameObject, Vector2.zero, Vector2.one, new Vector2(18, 18), new Vector2(-18, -18));

            _ldgSummary = UIFactory.Tmp(repBox.transform, "", 14, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
            _ldgSummary.lineSpacing = 10f;
            UIFactory.SetRect(_ldgSummary.gameObject, Vector2.zero, Vector2.one, new Vector2(16, 14), new Vector2(-16, -14));

            _ldgHistoryTitle = UIFactory.Tmp(p.transform, "", 14, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_ldgHistoryTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -326), new Vector2(-18, -300));

            var histCard = UIFactory.Panel(p.transform, "HistBox", UITheme.CardBg, true);
            UIFactory.SetRect(histCard, new Vector2(0, 0), new Vector2(1, 1), new Vector2(18, 18), new Vector2(-18, -332));
            var sr = UIFactory.ScrollArea(histCard.transform, "HistoryScroll", out _historyContent);
            UIFactory.SetRect(sr.gameObject, Vector2.zero, Vector2.one, new Vector2(10, 10), new Vector2(-10, -10));
        }

        void BuildStartOverlay(Transform parent)
        {
            _startOverlay = UIFactory.Panel(parent, "StartOverlay", new Color(0.03f, 0.08f, 0.06f, 0.94f), false);
            UIFactory.Stretch(_startOverlay);
            UIFactory.EnsureOverlayGroup(_startOverlay);

            var card = UIFactory.Panel(_startOverlay.transform, "StartCard", UITheme.PanelBg, true);
            UIFactory.SetRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-360, -320), new Vector2(360, 320));

            _startTitle = UIFactory.Tmp(card.transform, "", 30, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_startTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -76), new Vector2(-24, -22));
            _startSub = UIFactory.Tmp(card.transform, "", 15, FontStyles.Normal, UITheme.TextMuted, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_startSub.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -108), new Vector2(-24, -78));

            var goalBox = UIFactory.Panel(card.transform, "GoalBox", UITheme.CardElevated, true);
            UIFactory.SetRect(goalBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -162), new Vector2(-40, -114));
            _startGoal = UIFactory.Tmp(goalBox.transform, "", 13, FontStyles.Normal, UITheme.Emerald, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_startGoal.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 4), new Vector2(-14, -4));

            var modeRow = new GameObject("ModeRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            modeRow.transform.SetParent(card.transform, false);
            UIFactory.SetRect(modeRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -216), new Vector2(-40, -172));
            var mhl = modeRow.GetComponent<HorizontalLayoutGroup>();
            mhl.spacing = 10; mhl.childControlWidth = true; mhl.childControlHeight = true;
            mhl.childForceExpandWidth = true; mhl.childForceExpandHeight = true;
            _btnPractice = UIFactory.Button(modeRow.transform, "BtnPractice", "", UITheme.EmeraldDark, UITheme.TextPrimary, 14, () => { _isGradedMode = false; RefreshModeButtons(); });
            _practiceTxt = _btnPractice.GetComponentInChildren<TextMeshProUGUI>();
            _btnGraded = UIFactory.Button(modeRow.transform, "BtnGraded", "", UITheme.CardBg, UITheme.TextMuted, 14, () => { _isGradedMode = true; RefreshModeButtons(); });
            _gradedTxt = _btnGraded.GetComponentInChildren<TextMeshProUGUI>();

            _idLabel = UIFactory.Tmp(card.transform, "", 15, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_idLabel.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -256), new Vector2(-40, -228));
            _idInput = UIFactory.Input(card.transform, "IdInput", "SV001");
            _idInput.characterLimit = TokenValidation.MaxStudentIdLength;
            _idInput.onValidateInput += ValidateAsciiAlnum;
            UIFactory.SetRect(_idInput.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -304), new Vector2(-40, -258));

            _seedLabel = UIFactory.Tmp(card.transform, "", 15, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_seedLabel.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -342), new Vector2(-40, -314));
            _seedInput = UIFactory.Input(card.transform, "SeedInput", "2026");
            _seedInput.characterLimit = TokenValidation.MaxSeedLength;
            _seedInput.onValidateInput += ValidateAsciiAlnum;
            UIFactory.SetRect(_seedInput.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -390), new Vector2(-174, -344));
            var randBtn = UIFactory.Button(card.transform, "BtnRandomSeed", "", UITheme.CardElevated, UITheme.Gold, 14, () =>
            {
                _seedInput.text = UnityEngine.Random.Range(1000, 99999).ToString(CultureInfo.InvariantCulture);
            });
            _randBtnText = randBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(randBtn.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-164, -390), new Vector2(-40, -344));

            _seedHint = UIFactory.Tmp(card.transform, "", 13, FontStyles.Italic, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_seedHint.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -430), new Vector2(-40, -396));
            _startErrorText = UIFactory.Tmp(card.transform, "", 13, FontStyles.Bold, UITheme.CrimsonText, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_startErrorText.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -468), new Vector2(-40, -432));

            var helpBtn = UIFactory.Button(card.transform, "BtnStartHelp", "", UITheme.CardElevated, UITheme.TextPrimary, 16, () => _helpPopup.ShowOnboarding());
            _startHelpTxt = helpBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(helpBtn.gameObject, new Vector2(0, 0), new Vector2(0.30f, 0), new Vector2(40, 32), new Vector2(-6, 86));

            var startBtn = UIFactory.Button(card.transform, "BtnStart", "", UITheme.Gold, UITheme.TextDark, 20, OnStartGame);
            _startBtnText = startBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(startBtn.gameObject, new Vector2(0.30f, 0), new Vector2(1, 0), new Vector2(6, 32), new Vector2(-40, 86));
        }

        static char ValidateAsciiAlnum(string text, int charIndex, char addedChar)
        {
            bool ok = (addedChar >= '0' && addedChar <= '9') || (addedChar >= 'A' && addedChar <= 'Z') || (addedChar >= 'a' && addedChar <= 'z');
            return ok ? addedChar : '\0';
        }

        void RefreshModeButtons()
        {
            if (_btnPractice == null || _btnGraded == null) return;
            _btnPractice.GetComponent<Image>().color = !_isGradedMode ? UITheme.EmeraldDark : UITheme.CardBg;
            _practiceTxt.color = !_isGradedMode ? UITheme.TextPrimary : UITheme.TextMuted;
            _btnGraded.GetComponent<Image>().color = _isGradedMode ? UITheme.EmeraldDark : UITheme.CardBg;
            _gradedTxt.color = _isGradedMode ? UITheme.TextPrimary : UITheme.TextMuted;
        }

        void ShowStartScreen()
        {
            _game = null;
            _lastReport = null;
            _isSubmitting = false;
            _d = new Decision();
            _cashHistory.Clear();
            _profitHistory.Clear();
            ClearHistoryRows();
            _monthReport?.Hide();
            _endGame?.Hide();
            _riskConfirm?.Cancel();
            _startOverlay.SetActive(true);
            _dashboardRoot.SetActive(false);
            RefreshLocalization();
        }

        void OnStartGame()
        {
            var idErr = TokenValidation.ValidateStudentId(_idInput.text);
            if (idErr != TokenError.None)
            {
                _startErrorKey = idErr == TokenError.Empty ? "input_error_empty" : idErr == TokenError.TooLong ? "input_error_too_long" : "id_invalid";
                _startErrorText.text = T(_startErrorKey);
                return;
            }
            var seedErr = TokenValidation.ValidateSeed(_seedInput.text);
            if (seedErr != TokenError.None)
            {
                _startErrorKey = seedErr == TokenError.Empty ? "input_error_empty" : seedErr == TokenError.TooLong ? "input_error_too_long" : "seed_invalid";
                _startErrorText.text = T(_startErrorKey);
                return;
            }
            _startErrorKey = null;
            _startErrorText.text = "";
            StartSession(_idInput.text, _seedInput.text, _isGradedMode);
        }

        public void StartSession(string studentId, string seed, bool gradedMode)
        {
            _isGradedMode = gradedMode;
            _isSubmitting = false;
            _game = new GameSession(studentId, seed);
            _lastReport = null;
            _d = new Decision { Containers = 3, LinkedShare = 0.5f, RoadShare = 0.5f };
            _cashHistory.Clear();
            _profitHistory.Clear();
            _cashHistory.Add((float)_game.State.Cash);
            _profitHistory.Add(0f);

            _linkedSlider.SetValueWithoutNotify(5);
            _roadSlider.SetValueWithoutNotify(5);

            _startOverlay.SetActive(false);
            _dashboardRoot.SetActive(true);
            _monthReport.Hide();
            _endGame.Hide();
            RefreshLocalization();
        }

        public void SetContainersForTest(int containers)
        {
            if (_game == null) return;
            _d.Containers = Mathf.Clamp(containers, 0, _game.State.MaxContainers);
            RefreshForecastOnly();
        }

        public void TryCloseMonth()
        {
            if (_isSubmitting || _game == null || _game.State.Outcome != Outcome.Playing) return;
            if (_monthReport.IsOpen || _riskConfirm.IsOpen || _helpPopup.IsOpen) return;

            _isSubmitting = true;
            _btnCloseMonth.interactable = false;

            var est = _game.EstimateCosts(_d);
            if (est.StressLiquidityWarning)
            {
                _riskConfirm.Show(
                    est.StressPeakDebt,
                    onConfirm: ExecuteCloseMonth,
                    onCancel: () =>
                    {
                        _isSubmitting = false;
                        if (_game != null && _game.State.Outcome == Outcome.Playing)
                            _btnCloseMonth.interactable = true;
                    });
                return;
            }

            ExecuteCloseMonth();
        }

        void ExecuteCloseMonth()
        {
            if (_game == null || _game.State.Outcome != Outcome.Playing) { _isSubmitting = false; return; }
            var closedDecision = _d.Clone();
            _lastReport = _game.Play(_d);
            _d.BuyColdStorage = false;
            _d.ExpandPlant = false;

            _cashHistory.Add((float)_lastReport.CashAfter);
            _profitHistory.Add((float)_lastReport.TotalProfitAfter);
            _d.Containers = Mathf.Min(_d.Containers, _game.State.MaxContainers);

            RefreshHistoryAndChart();
            _monthReport.Show(_lastReport, closedDecision, isReviewMode: false, onContinue: OnAfterMonthReport);
        }

        void OnAfterMonthReport()
        {
            _isSubmitting = false;
            if (_game == null) return;
            if (_game.State.Outcome != Outcome.Playing)
            {
                _endGame.Show(_game, _isGradedMode, ShowStartScreen);
                return;
            }
            RefreshDashboard();
        }

        public static string FormatThresholdNumber(double val, double threshold)
        {
            string fmt = Math.Abs(val - threshold) < 0.01 ? "0.0000" : "0.00";
            return val.ToString(fmt, CultureInfo.InvariantCulture);
        }

        void RefreshLocalization()
        {
            _startTitle.text = T("game_title");
            _startSub.text = T("game_subtitle");
            _startGoal.text = T("goal");
            _practiceTxt.text = T("practice");
            _gradedTxt.text = T("graded");
            _startHelpTxt.text = T("help");
            _idLabel.text = T("student_id");
            _seedLabel.text = T("seed_label");
            _seedHint.text = T("seed_hint");
            _startBtnText.text = T("start");
            _randBtnText.text = T("random_seed");
            RefreshModeButtons();
            if (_startErrorText != null)
                _startErrorText.text = string.IsNullOrEmpty(_startErrorKey) ? "" : T(_startErrorKey);

            _hudTitle.text = T("game_title");
            _hudModeBadge.text = T(_isGradedMode ? "graded" : "practice");
            _hudHelpTxt.text = T("help");
            _kpiCashLbl.text = T("cash");
            _kpiDebtLbl.text = T("debt");
            _kpiRecLbl.text = T("receivable");
            _kpiProfitLbl.text = T("profit");
            _badgeRedLaneTxt.text = T("red_lane_badge");
            _badgeOverloadTxt.text = T("overload_badge");

            _mktHeader.text = T("panel_market");
            _chartTitle.text = T("chart_title");
            _chartEmpty.text = T("chart_empty");

            _decHeader.text = T("panel_decisions");
            _contLabel.text = T("containers");
            _linkedLabel.text = T("linked");
            _roadLabel.text = T("road");
            _testLabel.text = T("testing_label");
            _txtTestFarm.text = T("test_farm");
            _txtTestPack.text = T("test_pack");
            _payLabel.text = T("payment_label");
            _txtPayNow.text = T("pay_now");
            _txtPayConsign.text = T("pay_consign");
            _forcedConsignTxt.text = T("forced_consign");
            _investLabel.text = T("invest_label");
            _txtCold.text = T("cold");
            _txtExpand.text = T("expand");

            _ldgHeader.text = T("panel_ledger");
            _ldgEmpty.text = T("no_report");
            _ldgHistoryTitle.text = T("history_title");

            for (int i = 0; i < _langButtons.Count; i++)
            {
                bool active = (int)Current == i;
                _langButtons[i].GetComponent<Image>().color = active ? UITheme.Gold : UITheme.CardBg;
                _langButtons[i].GetComponentInChildren<TextMeshProUGUI>().color = active ? UITheme.TextDark : UITheme.TextPrimary;
            }

            if (_game != null) RefreshHistoryAndChart();
            _monthReport?.RefreshLocalization();
            _endGame?.RefreshLocalization();
            _helpPopup?.RefreshLocalization();
            _riskConfirm?.RefreshLocalization();
        }

        void RefreshDashboard()
        {
            if (_game == null) return;
            var ic = CultureInfo.InvariantCulture;
            var s = _game.State;

            _hudMonth.text = F("month_progress", s.Month);
            for (int i = 0; i < _monthPills.Count; i++)
            {
                if (i + 1 < s.Month || s.Outcome == Outcome.Completed) _monthPills[i].color = UITheme.Emerald;
                else if (i + 1 == s.Month) _monthPills[i].color = UITheme.Gold;
                else _monthPills[i].color = UITheme.BorderSubtle;
            }

            _kpiCashVal.text = $"{s.Cash.ToString("0.00", ic)} {T("unit_bil")}";
            string debtFmt = FormatThresholdNumber(s.Debt, Balance.DebtLimit);
            _kpiDebtVal.text = $"{debtFmt} / {Balance.DebtLimit.ToString("0.00", ic)} {T("unit_bil")}";
            _kpiDebtVal.color = s.Debt > Balance.DebtLimit * 0.70 ? UITheme.CrimsonText : s.Debt > Balance.DebtLimit * 0.375 ? UITheme.Amber : UITheme.TextPrimary;
            _kpiRecVal.text = $"{s.Receivables.ToString("0.00", ic)} {T("unit_bil")}";
            double profitThreshold = Math.Abs(s.Profit - Balance.RankSProfit) < 0.01 ? Balance.RankSProfit
                : Math.Abs(s.Profit - Balance.RankAProfit) < 0.01 ? Balance.RankAProfit
                : Balance.WinProfitThreshold;
            string profitRaw = FormatThresholdNumber(s.Profit, profitThreshold);
            _kpiProfitVal.text = $"{(s.Profit > 0 ? "+" : "")}{profitRaw} {T("unit_bil")}";
            _kpiProfitVal.color = s.Profit >= Balance.WinProfitThreshold ? UITheme.Emerald : s.Profit >= 0 ? UITheme.Gold : UITheme.CrimsonText;

            SetMeter(_lblCompliance, _barCompliance, T("compliance"), s.Compliance, s.Compliance < 50 ? UITheme.Crimson : s.Compliance < 75 ? UITheme.Amber : UITheme.Emerald);
            SetMeter(_lblQuality, _barQuality, T("quality"), s.Quality, s.Quality < 70 ? UITheme.Crimson : s.Quality < 82 ? UITheme.Amber : UITheme.Cyan);
            SetMeter(_lblFarmer, _barFarmer, T("farmer_trust"), s.FarmerTrust, s.FarmerTrust < 75 ? UITheme.Amber : UITheme.Emerald);
            SetMeter(_lblBuyer, _barBuyer, T("buyer_trust"), s.BuyerTrust, s.BuyerTrust < 40 ? UITheme.Crimson : s.BuyerTrust < 60 ? UITheme.Amber : UITheme.Emerald);
            SetMeter(_lblLoad, _barLoad, T("load"), Mathf.Min(130, s.Load), s.Load > 100 ? UITheme.Amber : UITheme.Cyan, 130f);

            _badgeRedLane.SetActive(s.Compliance < Balance.RedLaneCompliance);

            var m = Balance.Calendar[Mathf.Clamp(s.Month - 1, 0, Balance.Months - 1)];
            _mktNews.text = T("news_m" + s.Month);
            _mktPrice.text = $"{T("price")}: {m.Buy.ToString("0.00", ic)} → {m.Sell.ToString("0.00", ic)} {T("unit_bil")}";
            _mktBorder.text = $"{T("border")}: {F("days_fmt", m.BorderDays)}";
            _mktRisk.text = $"{T("risk")}: {m.Risk.ToString("P0", ic)}";

            if (_lastReport != null && !string.IsNullOrEmpty(_lastReport.EventKey))
            {
                _eventCard.GetComponent<Image>().color = UITheme.CrimsonBg;
                _eventTitle.color = UITheme.CrimsonText;
                _eventTitle.text = "▲ " + F("last_event", _lastReport.Month) + ": " + T(_lastReport.EventKey);
                _eventDesc.text = T("ev_desc_" + _lastReport.EventKey);
            }
            else if (_lastReport != null)
            {
                _eventCard.GetComponent<Image>().color = UITheme.CardBg;
                _eventTitle.color = UITheme.Emerald;
                _eventTitle.text = "● " + F("last_event", _lastReport.Month) + ": " + T("no_event");
                _eventDesc.text = "";
            }
            else
            {
                _eventCard.GetComponent<Image>().color = UITheme.CardBg;
                _eventTitle.color = UITheme.TextMuted;
                _eventTitle.text = "● " + T("no_report");
                _eventDesc.text = "";
            }

            string predictKey = s.Month == 1 ? "predict_t1" : s.Month == 5 ? "predict_t5" : s.Month == 12 ? "predict_t12" : null;
            _predictBox.SetActive(predictKey != null);
            if (predictKey != null) _predictText.text = T(predictKey);

            RefreshForecastOnly();
        }

        public void RefreshHistoryAndChart()
        {
            if (_game == null) return;
            RefreshDashboard();

            _chartEmpty.gameObject.SetActive(_cashHistory.Count < 2);
            _chart.SetData(_cashHistory, _profitHistory);

            var ic = CultureInfo.InvariantCulture;
            _ldgEmpty.gameObject.SetActive(_lastReport == null);
            _ldgSummary.gameObject.SetActive(_lastReport != null);
            if (_lastReport != null)
            {
                string sign = _lastReport.Profit >= 0 ? "+" : "";
                string delayTxt = _lastReport.Accepted > 0
                    ? F("days_fmt", _lastReport.DelayDaysExact.ToString("0.0", ic))
                    : T("delay_empty_dash");
                _ldgSummary.text =
                    $"{F("report_title", _lastReport.Month)}\n" +
                    $"{T("accepted")}: {_lastReport.Accepted} | {T("rejected")}: {_lastReport.Rejected} | {T("destroyed")}: {_lastReport.Destroyed} | {delayTxt}\n" +
                    (_lastReport.Unsettled ? $"{T("unsettled")}\n" : "") +
                    $"{T("ledger_rev")}: +{_lastReport.Revenue.ToString("0.00", ic)} {T("unit_bil")}\n" +
                    $"{T("ledger_cost")}: -{_lastReport.Costs.ToString("0.00", ic)} {T("unit_bil")}\n" +
                    (_lastReport.Capex > 0 ? $"{T("ledger_capex")}: -{_lastReport.Capex.ToString("0.00", ic)} {T("unit_bil")}\n" : "") +
                    $"{T("ledger_profit")}: {sign}{FormatThresholdNumber(_lastReport.Profit, 0)} {T("unit_bil")}\n" +
                    $"{T("quality")}: {_lastReport.QualityAfter}% | {T("compliance")}: {_lastReport.ComplianceAfter}";
            }

            ClearHistoryRows();
            var reps = _game.Reports;
            var hist = _game.GetHistoryCopy();
            for (int i = reps.Count - 1; i >= 0; i--)
            {
                var rep = reps[i];
                var dec = i < hist.Count ? hist[i] : new Decision();
                var row = UIFactory.Panel(_historyContent, "HistRow_M" + rep.Month, UITheme.CardElevated, true);
                row.AddComponent<LayoutElement>().minHeight = 48f;

                string ev = string.IsNullOrEmpty(rep.EventKey) ? "" : " · " + T(rep.EventKey);
                var lbl = UIFactory.Tmp(row.transform,
                    $"{F("month_short", rep.Month)}: {T("history_ok_short")} {rep.Accepted} | {T("history_pnl_short")} {rep.Profit.ToString("+0.00;-0.00;0.00", ic)} | {T("cash")} {rep.CashAfter.ToString("0.00", ic)}{ev}",
                    12, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
                UIFactory.SetRect(lbl.gameObject, new Vector2(0, 0), new Vector2(0.73f, 1), new Vector2(10, 4), new Vector2(-4, -4));

                var reviewBtn = UIFactory.Button(row.transform, "BtnReview_M" + rep.Month, T("btn_review_short"), UITheme.CardBg, UITheme.Gold, 12,
                    () => _monthReport.Show(rep, dec, isReviewMode: true, onContinue: null));
                UIFactory.SetRect(reviewBtn.gameObject, new Vector2(0.73f, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -22), new Vector2(-6, 22));
                _historyRows.Add(row);
            }
        }

        void ClearHistoryRows()
        {
            for (int i = 0; i < _historyRows.Count; i++)
                if (_historyRows[i] != null) Destroy(_historyRows[i]);
            _historyRows.Clear();
        }

        // Chỉ cập nhật điều khiển, badge tải dự kiến và dự toán chi phí (không đụng Sparkline hay danh sách lịch sử)
        public void RefreshForecastOnly()
        {
            if (_game == null) return;
            var s = _game.State;
            var est = _game.EstimateCosts(_d);

            _badgeOverload.SetActive(est.OverloadWarning);
            _contValText.text = _d.Containers.ToString(CultureInfo.InvariantCulture);
            _contCapText.text = F("containers_cap", s.Capacity, s.MaxContainers) + " · " + F("planned_load", est.PlannedLoadPercent);

            int lnkPct = Mathf.RoundToInt(ReplayCodec.Snap(_d.LinkedShare) * 100f);
            _linkedLeft.text = F("linked_share", lnkPct);
            _linkedRight.text = F("spot_share", 100 - lnkPct);

            int rdPct = Mathf.RoundToInt(ReplayCodec.Snap(_d.RoadShare) * 100f);
            _roadLeft.text = F("road_share", rdPct);
            _roadRight.text = F("sea_share", 100 - rdPct);

            StyleToggle(_btnTestFarm, _d.Testing == TestTiming.AtFarm);
            StyleToggle(_btnTestPack, _d.Testing == TestTiming.AfterPacking);

            bool forcedConsign = s.BuyerTrust < Balance.BuyerTrustForcedConsign;
            _forcedConsignTxt.gameObject.SetActive(forcedConsign);
            _btnPayNow.interactable = !forcedConsign;
            var effectivePay = forcedConsign ? Payment.Consignment : _d.Payment;
            StyleToggle(_btnPayNow, effectivePay == Payment.Upfront);
            StyleToggle(_btnPayConsign, effectivePay == Payment.Consignment);

            UpdateInvestCard(_btnCold, _txtCold, _txtColdStatus, s.IsColdStorageReady, s.ColdStorageReadyMonth, s.CanInvestColdStorage, _d.BuyColdStorage);
            UpdateInvestCard(_btnExpand, _txtExpand, _txtExpandStatus, s.Capacity > Balance.BaseCapacity, s.ExpandReadyMonth, s.CanInvestExpandPlant, _d.ExpandPlant);

            string beText = est.BreakEvenLots >= 0 ? F("break_even_lots", est.BreakEvenLots) : T("est_break_even_none");
            string projDebtFmt = FormatThresholdNumber(est.ProjectedDebt, Balance.DebtLimit);
            string stressDebtFmt = FormatThresholdNumber(est.StressPeakDebt, Balance.DebtLimit);
            _estText.text = F("est_outflow", est.EstimatedOutflow, est.AvailableCash)
                + $" · {T("debt")}: {projDebtFmt} {T("unit_bil")}"
                + " · " + F("quality_est", est.ProjectedQuality)
                + " · " + beText;

            var warns = new List<string>();
            if (est.LiquidityWarning)
                warns.Add(F("est_warn_debt", projDebtFmt));
            if (est.StressLiquidityWarning || est.LiquidityWarning)
                warns.Add(F("stress", stressDebtFmt));
            if (est.OverloadWarning)
                warns.Add(T("est_warn_load"));
            _estWarnText.color = (est.StressLiquidityWarning || est.LiquidityWarning) ? UITheme.CrimsonText : UITheme.Amber;
            _estWarnText.text = string.Join(" | ", warns);

            _closeBtnText.text = F("close_month", s.Month);
            _btnCloseMonth.interactable = !_isSubmitting && s.Outcome == Outcome.Playing;
        }

        // WCAG AA: TextPrimary trên EmeraldDark = 4.95:1, TextDark trên Gold = 10.34:1
        static void UpdateInvestCard(Button btn, TextMeshProUGUI title, TextMeshProUGUI status, bool isReady, int readyMonth, bool canInvest, bool selected)
        {
            btn.interactable = canInvest;
            if (isReady)
            {
                status.text = "✓ " + T("status_ready");
                title.color = UITheme.TextPrimary;
                status.color = UITheme.TextPrimary;
                btn.GetComponent<Image>().color = UITheme.EmeraldDark;
            }
            else if (readyMonth > 0)
            {
                status.text = F("status_building", readyMonth);
                title.color = UITheme.TextPrimary;
                status.color = UITheme.Cyan;
                btn.GetComponent<Image>().color = UITheme.CardElevated;
            }
            else if (!canInvest)
            {
                status.text = T("status_too_late");
                title.color = UITheme.TextMuted;
                status.color = UITheme.TextMuted;
                btn.GetComponent<Image>().color = UITheme.BgDeep;
            }
            else
            {
                status.text = selected ? "✓ " + T("selected") : "";
                title.color = selected ? UITheme.TextDark : UITheme.TextPrimary;
                status.color = UITheme.TextDark;
                btn.GetComponent<Image>().color = selected ? UITheme.Gold : UITheme.CardBg;
            }
        }

        static void StyleToggle(Button btn, bool active)
        {
            btn.GetComponent<Image>().color = active ? UITheme.EmeraldDark : UITheme.CardBg;
            btn.GetComponentInChildren<TextMeshProUGUI>().color = active ? Color.white : UITheme.TextMuted;
        }

        static void SetMeter(TextMeshProUGUI lbl, Image fill, string title, int val, Color col, float maxVal = 100f)
        {
            lbl.text = $"{title}: {val}";
            fill.color = col;
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(val / maxVal), 1f);
        }

        static Button CreateInvestButton(Transform parent, string name, out TextMeshProUGUI title, out TextMeshProUGUI status, Action onClick)
        {
            var go = UIFactory.Panel(parent, name, UITheme.CardBg, true);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            title = UIFactory.Tmp(go.transform, "", 13, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
            UIFactory.SetRect(title.gameObject, new Vector2(0, 0.42f), new Vector2(1, 1), new Vector2(12, 0), new Vector2(-12, -8));
            status = UIFactory.Tmp(go.transform, "", 12, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.BottomLeft, false);
            UIFactory.SetRect(status.gameObject, new Vector2(0, 0), new Vector2(1, 0.45f), new Vector2(12, 8), new Vector2(-12, 0));
            return btn;
        }

        static void CreateKpiCard(Transform parent, Color accent, out TextMeshProUGUI lbl, out TextMeshProUGUI val)
        {
            var card = UIFactory.Panel(parent, "KPI", UITheme.CardBg, true);
            var strip = UIFactory.Panel(card.transform, "Accent", accent, false);
            UIFactory.SetRect(strip, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 8), new Vector2(5, -8));
            lbl = UIFactory.Tmp(card.transform, "", 13, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(lbl.gameObject, new Vector2(0, 0.56f), new Vector2(1, 1), new Vector2(16, 0), new Vector2(-12, -4));
            val = UIFactory.Tmp(card.transform, "0.00", 22, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(val.gameObject, new Vector2(0, 0), new Vector2(1, 0.6f), new Vector2(16, 4), new Vector2(-12, 0));
        }

        static void CreateMeter(Transform parent, out TextMeshProUGUI lbl, out Image fill)
        {
            var box = UIFactory.Panel(parent, "Meter", UITheme.CardBg, true);
            lbl = UIFactory.Tmp(box.transform, "", 13, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(lbl.gameObject, new Vector2(0, 0.45f), new Vector2(1, 1), new Vector2(10, 0), new Vector2(-10, -2));
            var track = UIFactory.Panel(box.transform, "Track", UITheme.BgDeep, true);
            UIFactory.SetRect(track, new Vector2(0, 0), new Vector2(1, 0), new Vector2(10, 6), new Vector2(-10, 14));
            var fillGo = UIFactory.Panel(track.transform, "Fill", UITheme.Emerald, true);
            fill = fillGo.GetComponent<Image>();
            UIFactory.Stretch(fillGo);
        }

        static GameObject CreateBadge(Transform parent, Color col, out TextMeshProUGUI txt)
        {
            var b = UIFactory.Panel(parent, "Badge", col, true);
            txt = UIFactory.Tmp(b.transform, "", 12, FontStyles.Bold, UITheme.TextDark, TextAlignmentOptions.Center, false);
            UIFactory.Stretch(txt.gameObject);
            b.SetActive(false);
            return b;
        }

        static Slider CreateSteppedSlider(Transform parent, Color fillCol, Action<int> onChanged)
        {
            var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            var s = go.GetComponent<Slider>();
            s.minValue = 0; s.maxValue = 10; s.wholeNumbers = true;

            var bg = UIFactory.Panel(go.transform, "Bg", UITheme.BgDeep, true);
            UIFactory.SetRect(bg, new Vector2(0, 0.35f), new Vector2(1, 0.65f), Vector2.zero, Vector2.zero);

            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            UIFactory.SetRect(fillArea, new Vector2(0, 0.35f), new Vector2(1, 0.65f), Vector2.zero, Vector2.zero);
            var fill = UIFactory.Panel(fillArea.transform, "Fill", fillCol, true);
            UIFactory.Stretch(fill);

            var handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            UIFactory.Stretch(handleArea);
            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(handleArea.transform, false);
            var hImg = handle.GetComponent<Image>();
            hImg.sprite = UITheme.CircleSprite();
            hImg.color = Color.white;
            UIFactory.SetRect(handle, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(-12, -12), new Vector2(12, 12));

            s.fillRect = fill.GetComponent<RectTransform>();
            s.handleRect = handle.GetComponent<RectTransform>();
            s.targetGraphic = hImg;
            s.onValueChanged.AddListener(v => onChanged?.Invoke(Mathf.RoundToInt(v)));
            return s;
        }
    }
}
