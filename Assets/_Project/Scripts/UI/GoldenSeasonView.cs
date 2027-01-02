using System;
using System.Collections.Generic;
using Game.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Game.UI.Localization;

namespace Game.UI
{
    // Giao diện bàn giao uGUI 4-Panel hiện đại (1-click: gắn vào GameObject rỗng trong scene Gameplay và nhấn Play)
    public sealed class GoldenSeasonView : MonoBehaviour
    {
        [Tooltip("Tùy chọn: kéo thả Font đa ngôn ngữ (.ttf/.otf hỗ trợ VI-EN-ZH) để đảm bảo hiển thị trên WebGL và mọi hệ điều hành.")]
        [SerializeField] Font bundledFont;

        GameSession _game;
        Decision _d = new Decision();
        MonthReportSnapshot _lastReport;
        readonly List<float> _cashHistory = new List<float>();
        readonly List<float> _profitHistory = new List<float>();

        GameObject _startOverlay;
        GameObject _dashboardRoot;
        GameObject _endModal;
        GameObject _langBarGlobal;
        bool _isSubmitting;
        string _startErrorKey;
        Text _startErrorText;

        // Start screen inputs
        InputField _idInput;
        InputField _seedInput;
        Text _startTitle, _startSub, _idLabel, _seedLabel, _seedHint, _startBtnText, _randBtnText;

        // Top HUD
        Text _hudTitle, _hudMonth, _kpiCashVal, _kpiDebtVal, _kpiRecVal, _kpiProfitVal;
        Text _kpiCashLbl, _kpiDebtLbl, _kpiRecLbl, _kpiProfitLbl;
        Image _barCompliance, _barQuality, _barFarmer, _barBuyer, _barLoad;
        Text _lblCompliance, _lblQuality, _lblFarmer, _lblBuyer, _lblLoad;
        GameObject _badgeRedLane, _badgeOverload;
        Text _badgeRedLaneTxt, _badgeOverloadTxt;
        readonly List<Image> _monthPills = new List<Image>();
        readonly List<Button> _langButtons = new List<Button>();

        // Left Panel (Market & Sparkline)
        Text _mktHeader, _mktNews, _mktPrice, _mktBorder, _mktRisk, _chartTitle, _chartEmpty;
        SparklineChart _chart;
        GameObject _eventCard;
        Text _eventTitle, _eventDesc;

        // Center Panel (Decisions)
        Text _decHeader, _contLabel, _contValText, _contCapText;
        Text _linkedLabel, _linkedLeft, _linkedRight;
        Text _roadLabel, _roadLeft, _roadRight;
        Slider _linkedSlider, _roadSlider;
        Text _testLabel, _payLabel, _investLabel, _forcedConsignTxt;
        Button _btnTestFarm, _btnTestPack, _btnPayNow, _btnPayConsign;
        Button _btnCold, _btnExpand, _btnCloseMonth;
        Text _txtTestFarm, _txtTestPack, _txtPayNow, _txtPayConsign;
        Text _txtCold, _txtExpand, _txtColdStatus, _txtExpandStatus;
        Text _estText, _estWarnText, _closeBtnText;

        // Right Panel (Ledger)
        Text _ldgHeader, _ldgEmpty, _ldgSummary, _ldgHistoryTitle, _ldgHistoryBody;

        // End Modal
        Text _endTitle, _endOutcome, _endRankBadge, _endRankComment, _endStats;
        Text _endReplayTitle, _endReplayCode, _endCopyBtnTxt, _endRestartBtnTxt;
        Image _endRankCircle;
        float _copiedTimer;

        void Start()
        {
            if (bundledFont != null) UITheme.SetCustomFont(bundledFont);
            EnsureEventSystem();
            BuildUI();
            ShowStartScreen();
            RefreshLocalization();
        }

        void Update()
        {
            if (_copiedTimer > 0f)
            {
                _copiedTimer -= Time.unscaledDeltaTime;
                if (_copiedTimer <= 0f && _endCopyBtnTxt != null)
                    _endCopyBtnTxt.text = T("copy_code");
            }
        }

        // Kiểm tra cả EventSystem lẫn InputModule để tránh liệt nút trên New Input System (tương thích Unity 2022.2+ / Unity 6)
        void EnsureEventSystem()
        {
            var es = FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                var go = new GameObject("EventSystem", typeof(EventSystem));
                es = go.GetComponent<EventSystem>();
            }

            var newInputType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (newInputType != null)
            {
                if (es.GetComponent(newInputType) == null)
                {
                    var oldModule = es.GetComponent<StandaloneInputModule>();
                    if (oldModule != null) Destroy(oldModule);
                    es.gameObject.AddComponent(newInputType);
                }
            }
            else if (es.GetComponent<BaseInputModule>() == null)
            {
                es.gameObject.AddComponent<StandaloneInputModule>();
            }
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

            var bg = CreatePanel(canvasGo.transform, "Background", UITheme.BgDeep, false);
            Stretch(bg);

            BuildDashboard(bg.transform);
            BuildStartOverlay(bg.transform);
            BuildEndModal(bg.transform);
            BuildTopLanguageBar(bg.transform);
        }

        void BuildTopLanguageBar(Transform root)
        {
            _langBarGlobal = new GameObject("TopLangBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            _langBarGlobal.transform.SetParent(root, false);
            SetRect(_langBarGlobal, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-264, -62), new Vector2(-24, -18));
            var lrl = _langBarGlobal.GetComponent<HorizontalLayoutGroup>();
            lrl.spacing = 6; lrl.childForceExpandWidth = true; lrl.childForceExpandHeight = true;
            _langButtons.Clear();
            foreach (Lang l in Enum.GetValues(typeof(Lang)))
            {
                Lang captured = l;
                var btn = CreateButton(_langBarGlobal.transform, l.ToString(), UITheme.CardBg, UITheme.TextPrimary, 14, () =>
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
            Stretch(_dashboardRoot);

            // 1. TOP HUD
            var top = CreatePanel(_dashboardRoot.transform, "TopHUD", UITheme.PanelBg, true);
            SetRect(top, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -210), new Vector2(-20, -16));

            _hudTitle = CreateText(top.transform, "", 24, FontStyle.Bold, UITheme.Gold, TextAnchor.MiddleLeft);
            SetRect(_hudTitle.gameObject, new Vector2(0, 1), new Vector2(0.35f, 1), new Vector2(20, -48), new Vector2(0, -10));

            _hudMonth = CreateText(top.transform, "", 16, FontStyle.Bold, UITheme.TextMuted, TextAnchor.MiddleCenter);
            SetRect(_hudMonth.gameObject, new Vector2(0.35f, 1), new Vector2(0.65f, 1), new Vector2(0, -34), new Vector2(0, -10));

            var pillRow = new GameObject("MonthPills", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            pillRow.transform.SetParent(top.transform, false);
            SetRect(pillRow, new Vector2(0.35f, 1), new Vector2(0.65f, 1), new Vector2(10, -50), new Vector2(-10, -36));
            var prl = pillRow.GetComponent<HorizontalLayoutGroup>();
            prl.spacing = 6; prl.childForceExpandWidth = true; prl.childForceExpandHeight = true;
            for (int i = 0; i < 12; i++)
            {
                var pill = CreatePanel(pillRow.transform, "P" + i, UITheme.BorderSubtle, true);
                _monthPills.Add(pill.GetComponent<Image>());
            }

            // TopLangBar được dựng ở lớp cao nhất của Background để Start/End không che nút ngôn ngữ

            var kpiRow = new GameObject("KPIRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            kpiRow.transform.SetParent(top.transform, false);
            SetRect(kpiRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -134), new Vector2(-20, -60));
            var krl = kpiRow.GetComponent<HorizontalLayoutGroup>();
            krl.spacing = 14; krl.childForceExpandWidth = true; krl.childForceExpandHeight = true;

            CreateKpiCard(kpiRow.transform, UITheme.Emerald, out _kpiCashLbl, out _kpiCashVal);
            CreateKpiCard(kpiRow.transform, UITheme.Crimson, out _kpiDebtLbl, out _kpiDebtVal);
            CreateKpiCard(kpiRow.transform, UITheme.Cyan, out _kpiRecLbl, out _kpiRecVal);
            CreateKpiCard(kpiRow.transform, UITheme.Gold, out _kpiProfitLbl, out _kpiProfitVal);

            var barRow = new GameObject("BarRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            barRow.transform.SetParent(top.transform, false);
            SetRect(barRow, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 12), new Vector2(-20, 52));
            var brl = barRow.GetComponent<HorizontalLayoutGroup>();
            brl.spacing = 14; brl.childForceExpandWidth = true; brl.childForceExpandHeight = true;

            CreateMeter(barRow.transform, out _lblCompliance, out _barCompliance);
            CreateMeter(barRow.transform, out _lblQuality, out _barQuality);
            CreateMeter(barRow.transform, out _lblFarmer, out _barFarmer);
            CreateMeter(barRow.transform, out _lblBuyer, out _barBuyer);
            CreateMeter(barRow.transform, out _lblLoad, out _barLoad);

            _badgeRedLane = CreateBadge(top.transform, UITheme.Crimson, out _badgeRedLaneTxt);
            SetRect(_badgeRedLane, new Vector2(0.67f, 1), new Vector2(0.77f, 1), new Vector2(0, -44), new Vector2(0, -14));
            _badgeOverload = CreateBadge(top.transform, UITheme.Amber, out _badgeOverloadTxt);
            SetRect(_badgeOverload, new Vector2(0.78f, 1), new Vector2(0.87f, 1), new Vector2(0, -44), new Vector2(0, -14));

            var body = new GameObject("Body", typeof(RectTransform));
            body.transform.SetParent(_dashboardRoot.transform, false);
            SetRect(body, new Vector2(0, 0), new Vector2(1, 1), new Vector2(20, 20), new Vector2(-20, -224));

            BuildMarketPanel(body.transform);
            BuildDecisionPanel(body.transform);
            BuildLedgerPanel(body.transform);
        }

        void BuildMarketPanel(Transform parent)
        {
            var p = CreatePanel(parent, "MarketPanel", UITheme.PanelBg, true);
            SetRect(p, new Vector2(0, 0), new Vector2(0.295f, 1), Vector2.zero, new Vector2(-8, 0));

            _mktHeader = CreateText(p.transform, "", 16, FontStyle.Bold, UITheme.Gold, TextAnchor.MiddleLeft);
            SetRect(_mktHeader.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -42), new Vector2(-18, -12));

            var newsBox = CreatePanel(p.transform, "NewsBox", UITheme.CardBg, true);
            SetRect(newsBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -150), new Vector2(-18, -50));
            _mktNews = CreateText(newsBox.transform, "", 15, FontStyle.Normal, UITheme.TextPrimary, TextAnchor.UpperLeft);
            SetRect(_mktNews.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 12), new Vector2(-14, -12));

            var statBox = CreatePanel(p.transform, "StatBox", UITheme.CardBg, true);
            SetRect(statBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -280), new Vector2(-18, -162));
            _mktPrice = CreateText(statBox.transform, "", 16, FontStyle.Bold, UITheme.Gold, TextAnchor.MiddleLeft);
            SetRect(_mktPrice.gameObject, new Vector2(0, 0.66f), new Vector2(1, 1), new Vector2(14, 0), new Vector2(-14, 0));
            _mktBorder = CreateText(statBox.transform, "", 15, FontStyle.Normal, UITheme.TextPrimary, TextAnchor.MiddleLeft);
            SetRect(_mktBorder.gameObject, new Vector2(0, 0.33f), new Vector2(1, 0.66f), new Vector2(14, 0), new Vector2(-14, 0));
            _mktRisk = CreateText(statBox.transform, "", 15, FontStyle.Normal, UITheme.Amber, TextAnchor.MiddleLeft);
            SetRect(_mktRisk.gameObject, new Vector2(0, 0), new Vector2(1, 0.33f), new Vector2(14, 0), new Vector2(-14, 0));

            _eventCard = CreatePanel(p.transform, "EventCard", UITheme.CrimsonBg, true);
            SetRect(_eventCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -400), new Vector2(-18, -292));
            _eventTitle = CreateText(_eventCard.transform, "", 16, FontStyle.Bold, UITheme.CrimsonText, TextAnchor.UpperLeft);
            SetRect(_eventTitle.gameObject, new Vector2(0, 0.52f), new Vector2(1, 1), new Vector2(14, 0), new Vector2(-14, -10));
            _eventDesc = CreateText(_eventCard.transform, "", 14, FontStyle.Normal, UITheme.TextPrimary, TextAnchor.UpperLeft);
            SetRect(_eventDesc.gameObject, new Vector2(0, 0), new Vector2(1, 0.56f), new Vector2(14, 8), new Vector2(-14, 0));

            var chartBox = CreatePanel(p.transform, "ChartBox", UITheme.CardBg, true);
            SetRect(chartBox, new Vector2(0, 0), new Vector2(1, 1), new Vector2(18, 18), new Vector2(-18, -412));
            _chartTitle = CreateText(chartBox.transform, "", 13, FontStyle.Bold, UITheme.TextMuted, TextAnchor.MiddleLeft);
            SetRect(_chartTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(14, -32), new Vector2(-14, -6));

            var chartGo = new GameObject("Sparkline", typeof(RectTransform), typeof(CanvasRenderer), typeof(SparklineChart));
            chartGo.transform.SetParent(chartBox.transform, false);
            SetRect(chartGo, Vector2.zero, Vector2.one, new Vector2(8, 10), new Vector2(-8, -36));
            _chart = chartGo.GetComponent<SparklineChart>();

            _chartEmpty = CreateText(chartBox.transform, "", 14, FontStyle.Italic, UITheme.TextMuted, TextAnchor.MiddleCenter);
            SetRect(_chartEmpty.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 14), new Vector2(-14, -36));
        }

        void BuildDecisionPanel(Transform parent)
        {
            var p = CreatePanel(parent, "DecisionPanel", UITheme.PanelBg, true);
            SetRect(p, new Vector2(0.295f, 0), new Vector2(0.715f, 1), new Vector2(8, 0), new Vector2(-8, 0));

            _decHeader = CreateText(p.transform, "", 16, FontStyle.Bold, UITheme.Gold, TextAnchor.MiddleLeft);
            SetRect(_decHeader.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -42), new Vector2(-20, -12));

            var cCard = CreatePanel(p.transform, "ContCard", UITheme.CardBg, true);
            SetRect(cCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -138), new Vector2(-20, -50));
            _contLabel = CreateText(cCard.transform, "", 16, FontStyle.Bold, UITheme.TextPrimary, TextAnchor.MiddleLeft);
            SetRect(_contLabel.gameObject, new Vector2(0, 0.5f), new Vector2(0.6f, 1), new Vector2(16, 0), new Vector2(0, -6));
            _contCapText = CreateText(cCard.transform, "", 13, FontStyle.Normal, UITheme.TextMuted, TextAnchor.MiddleLeft);
            SetRect(_contCapText.gameObject, new Vector2(0, 0), new Vector2(0.6f, 0.5f), new Vector2(16, 6), Vector2.zero);

            var minus = CreateButton(cCard.transform, "−", UITheme.CardElevated, UITheme.TextPrimary, 24, () => { _d.Containers = Mathf.Max(0, _d.Containers - 1); RefreshForecastOnly(); });
            SetRect(minus.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-190, -24), new Vector2(-136, 24));
            _contValText = CreateText(cCard.transform, "4", 26, FontStyle.Bold, UITheme.Gold, TextAnchor.MiddleCenter);
            SetRect(_contValText.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-136, -24), new Vector2(-70, 24));
            var plus = CreateButton(cCard.transform, "+", UITheme.CardElevated, UITheme.TextPrimary, 24, () => { if (_game != null) _d.Containers = Mathf.Min(_game.State.MaxContainers, _d.Containers + 1); RefreshForecastOnly(); });
            SetRect(plus.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-70, -24), new Vector2(-16, 24));

            var lCard = CreatePanel(p.transform, "LinkedCard", UITheme.CardBg, true);
            SetRect(lCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -238), new Vector2(-20, -150));
            _linkedLabel = CreateText(lCard.transform, "", 15, FontStyle.Bold, UITheme.TextPrimary, TextAnchor.MiddleLeft);
            SetRect(_linkedLabel.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -32), new Vector2(-16, -6));
            _linkedLeft = CreateText(lCard.transform, "", 13, FontStyle.Bold, UITheme.Emerald, TextAnchor.MiddleLeft);
            SetRect(_linkedLeft.gameObject, new Vector2(0, 0), new Vector2(0.5f, 0.4f), new Vector2(16, 6), Vector2.zero);
            _linkedRight = CreateText(lCard.transform, "", 13, FontStyle.Normal, UITheme.TextMuted, TextAnchor.MiddleRight);
            SetRect(_linkedRight.gameObject, new Vector2(0.5f, 0), new Vector2(1, 0.4f), Vector2.zero, new Vector2(-16, 6));
            _linkedSlider = CreateSteppedSlider(lCard.transform, UITheme.Emerald, v => { _d.LinkedShare = v / 10f; RefreshForecastOnly(); });
            SetRect(_linkedSlider.gameObject, new Vector2(0, 0.4f), new Vector2(1, 0.68f), new Vector2(16, 0), new Vector2(-16, 0));

            var rCard = CreatePanel(p.transform, "RoadCard", UITheme.CardBg, true);
            SetRect(rCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -338), new Vector2(-20, -250));
            _roadLabel = CreateText(rCard.transform, "", 15, FontStyle.Bold, UITheme.TextPrimary, TextAnchor.MiddleLeft);
            SetRect(_roadLabel.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -32), new Vector2(-16, -6));
            _roadLeft = CreateText(rCard.transform, "", 13, FontStyle.Bold, UITheme.Cyan, TextAnchor.MiddleLeft);
            SetRect(_roadLeft.gameObject, new Vector2(0, 0), new Vector2(0.5f, 0.4f), new Vector2(16, 6), Vector2.zero);
            _roadRight = CreateText(rCard.transform, "", 13, FontStyle.Normal, UITheme.TextMuted, TextAnchor.MiddleRight);
            SetRect(_roadRight.gameObject, new Vector2(0.5f, 0), new Vector2(1, 0.4f), Vector2.zero, new Vector2(-16, 6));
            _roadSlider = CreateSteppedSlider(rCard.transform, UITheme.Cyan, v => { _d.RoadShare = v / 10f; RefreshForecastOnly(); });
            SetRect(_roadSlider.gameObject, new Vector2(0, 0.4f), new Vector2(1, 0.68f), new Vector2(16, 0), new Vector2(-16, 0));

            _testLabel = CreateText(p.transform, "", 14, FontStyle.Bold, UITheme.TextMuted, TextAnchor.MiddleLeft);
            SetRect(_testLabel.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -374), new Vector2(-20, -348));
            _btnTestFarm = CreateButton(p.transform, "", UITheme.CardBg, UITheme.TextPrimary, 14, () => { _d.Testing = TestTiming.AtFarm; RefreshForecastOnly(); });
            _txtTestFarm = _btnTestFarm.GetComponentInChildren<Text>();
            SetRect(_btnTestFarm.gameObject, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(20, -424), new Vector2(-6, -376));
            _btnTestPack = CreateButton(p.transform, "", UITheme.CardBg, UITheme.TextPrimary, 14, () => { _d.Testing = TestTiming.AfterPacking; RefreshForecastOnly(); });
            _txtTestPack = _btnTestPack.GetComponentInChildren<Text>();
            SetRect(_btnTestPack.gameObject, new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(6, -424), new Vector2(-20, -376));

            _payLabel = CreateText(p.transform, "", 14, FontStyle.Bold, UITheme.TextMuted, TextAnchor.MiddleLeft);
            SetRect(_payLabel.gameObject, new Vector2(0, 1), new Vector2(0.55f, 1), new Vector2(20, -460), new Vector2(0, -434));
            _forcedConsignTxt = CreateText(p.transform, "", 13, FontStyle.Bold, UITheme.CrimsonText, TextAnchor.MiddleRight);
            SetRect(_forcedConsignTxt.gameObject, new Vector2(0.45f, 1), new Vector2(1, 1), new Vector2(0, -460), new Vector2(-20, -434));
            _btnPayNow = CreateButton(p.transform, "", UITheme.CardBg, UITheme.TextPrimary, 14, () => { _d.Payment = Payment.Upfront; RefreshForecastOnly(); });
            _txtPayNow = _btnPayNow.GetComponentInChildren<Text>();
            SetRect(_btnPayNow.gameObject, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(20, -510), new Vector2(-6, -462));
            _btnPayConsign = CreateButton(p.transform, "", UITheme.CardBg, UITheme.TextPrimary, 14, () => { _d.Payment = Payment.Consignment; RefreshForecastOnly(); });
            _txtPayConsign = _btnPayConsign.GetComponentInChildren<Text>();
            SetRect(_btnPayConsign.gameObject, new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(6, -510), new Vector2(-20, -462));

            _investLabel = CreateText(p.transform, "", 14, FontStyle.Bold, UITheme.TextMuted, TextAnchor.MiddleLeft);
            SetRect(_investLabel.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -546), new Vector2(-20, -520));
            _btnCold = CreateInvestButton(p.transform, out _txtCold, out _txtColdStatus, () => { _d.BuyColdStorage = !_d.BuyColdStorage; RefreshForecastOnly(); });
            SetRect(_btnCold.gameObject, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(20, -616), new Vector2(-6, -548));
            _btnExpand = CreateInvestButton(p.transform, out _txtExpand, out _txtExpandStatus, () => { _d.ExpandPlant = !_d.ExpandPlant; RefreshForecastOnly(); });
            SetRect(_btnExpand.gameObject, new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(6, -616), new Vector2(-20, -548));

            var estBox = CreatePanel(p.transform, "EstBox", UITheme.CardBg, true);
            SetRect(estBox, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 88), new Vector2(-20, 166));
            _estText = CreateText(estBox.transform, "", 14, FontStyle.Bold, UITheme.TextPrimary, TextAnchor.MiddleLeft);
            SetRect(_estText.gameObject, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(14, 0), new Vector2(-14, -4));
            _estWarnText = CreateText(estBox.transform, "", 13, FontStyle.Bold, UITheme.Amber, TextAnchor.MiddleLeft);
            SetRect(_estWarnText.gameObject, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(14, 4), new Vector2(-14, 0));

            _btnCloseMonth = CreateButton(p.transform, "", UITheme.Gold, UITheme.TextDark, 20, OnCloseMonth);
            _closeBtnText = _btnCloseMonth.GetComponentInChildren<Text>();
            _closeBtnText.fontStyle = FontStyle.Bold;
            SetRect(_btnCloseMonth.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 18), new Vector2(-20, 76));
        }

        void BuildLedgerPanel(Transform parent)
        {
            var p = CreatePanel(parent, "LedgerPanel", UITheme.PanelBg, true);
            SetRect(p, new Vector2(0.715f, 0), new Vector2(1, 1), new Vector2(8, 0), Vector2.zero);

            _ldgHeader = CreateText(p.transform, "", 16, FontStyle.Bold, UITheme.Gold, TextAnchor.MiddleLeft);
            SetRect(_ldgHeader.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -42), new Vector2(-18, -12));

            var repBox = CreatePanel(p.transform, "ReportBox", UITheme.CardBg, true);
            SetRect(repBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -320), new Vector2(-18, -50));

            _ldgEmpty = CreateText(repBox.transform, "", 15, FontStyle.Italic, UITheme.TextMuted, TextAnchor.MiddleCenter);
            SetRect(_ldgEmpty.gameObject, Vector2.zero, Vector2.one, new Vector2(18, 18), new Vector2(-18, -18));

            _ldgSummary = CreateText(repBox.transform, "", 15, FontStyle.Normal, UITheme.TextPrimary, TextAnchor.UpperLeft);
            _ldgSummary.lineSpacing = 1.25f;
            SetRect(_ldgSummary.gameObject, Vector2.zero, Vector2.one, new Vector2(16, 14), new Vector2(-16, -14));

            _ldgHistoryTitle = CreateText(p.transform, "", 14, FontStyle.Bold, UITheme.TextMuted, TextAnchor.MiddleLeft);
            SetRect(_ldgHistoryTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -356), new Vector2(-18, -330));

            var histBox = CreatePanel(p.transform, "HistBox", UITheme.CardBg, true);
            SetRect(histBox, new Vector2(0, 0), new Vector2(1, 1), new Vector2(18, 18), new Vector2(-18, -360));
            _ldgHistoryBody = CreateText(histBox.transform, "", 13, FontStyle.Normal, UITheme.TextPrimary, TextAnchor.UpperLeft);
            _ldgHistoryBody.lineSpacing = 1.28f;
            SetRect(_ldgHistoryBody.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 12), new Vector2(-14, -12));
        }

        void BuildStartOverlay(Transform parent)
        {
            _startOverlay = CreatePanel(parent, "StartOverlay", new Color(0.03f, 0.08f, 0.06f, 0.94f), false);
            Stretch(_startOverlay);

            var card = CreatePanel(_startOverlay.transform, "StartCard", UITheme.PanelBg, true);
            SetRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-340, -270), new Vector2(340, 270));

            _startTitle = CreateText(card.transform, "", 32, FontStyle.Bold, UITheme.Gold, TextAnchor.MiddleCenter);
            SetRect(_startTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -124), new Vector2(-24, -68));
            _startSub = CreateText(card.transform, "", 16, FontStyle.Normal, UITheme.TextMuted, TextAnchor.MiddleCenter);
            SetRect(_startSub.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -158), new Vector2(-24, -126));

            _idLabel = CreateText(card.transform, "", 15, FontStyle.Bold, UITheme.TextPrimary, TextAnchor.MiddleLeft);
            SetRect(_idLabel.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -206), new Vector2(-40, -178));
            _idInput = CreateInput(card.transform, "SV001");
            SetRect(_idInput.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -256), new Vector2(-40, -210));

            _seedLabel = CreateText(card.transform, "", 15, FontStyle.Bold, UITheme.TextPrimary, TextAnchor.MiddleLeft);
            SetRect(_seedLabel.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -304), new Vector2(-40, -276));
            _seedInput = CreateInput(card.transform, "2026");
            SetRect(_seedInput.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -354), new Vector2(-170, -308));
            var randBtn = CreateButton(card.transform, "", UITheme.CardElevated, UITheme.Gold, 14, () =>
            {
                _seedInput.text = UnityEngine.Random.Range(1000, 99999).ToString();
            });
            _randBtnText = randBtn.GetComponentInChildren<Text>();
            SetRect(randBtn.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-160, -354), new Vector2(-40, -308));

            _seedHint = CreateText(card.transform, "", 13, FontStyle.Italic, UITheme.TextMuted, TextAnchor.MiddleLeft);
            SetRect(_seedHint.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -386), new Vector2(-40, -360));
            _startErrorText = CreateText(card.transform, "", 13, FontStyle.Bold, UITheme.CrimsonText, TextAnchor.MiddleLeft);
            SetRect(_startErrorText.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -418), new Vector2(-40, -388));

            var startBtn = CreateButton(card.transform, "", UITheme.Gold, UITheme.TextDark, 20, OnStartGame);
            _startBtnText = startBtn.GetComponentInChildren<Text>();
            _startBtnText.fontStyle = FontStyle.Bold;
            SetRect(startBtn.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(40, 36), new Vector2(-40, 96));
        }

        void BuildEndModal(Transform parent)
        {
            _endModal = CreatePanel(parent, "EndModal", new Color(0.02f, 0.06f, 0.05f, 0.92f), false);
            Stretch(_endModal);

            var card = CreatePanel(_endModal.transform, "EndCard", UITheme.PanelBg, true);
            SetRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-400, -320), new Vector2(400, 320));

            _endTitle = CreateText(card.transform, "", 24, FontStyle.Bold, UITheme.Gold, TextAnchor.MiddleCenter);
            SetRect(_endTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -64), new Vector2(-24, -22));
            _endOutcome = CreateText(card.transform, "", 18, FontStyle.Bold, UITheme.Emerald, TextAnchor.MiddleCenter);
            SetRect(_endOutcome.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -98), new Vector2(-24, -66));

            var circleGo = new GameObject("RankCircle", typeof(RectTransform), typeof(Image));
            circleGo.transform.SetParent(card.transform, false);
            _endRankCircle = circleGo.GetComponent<Image>();
            _endRankCircle.sprite = UITheme.CircleSprite();
            _endRankCircle.color = UITheme.Gold;
            SetRect(circleGo, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-56, -220), new Vector2(56, -108));
            _endRankBadge = CreateText(circleGo.transform, "S", 52, FontStyle.Bold, UITheme.TextDark, TextAnchor.MiddleCenter);
            Stretch(_endRankBadge.gameObject);

            _endRankComment = CreateText(card.transform, "", 16, FontStyle.Normal, UITheme.TextPrimary, TextAnchor.MiddleCenter);
            SetRect(_endRankComment.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -296), new Vector2(-40, -230));

            var statCard = CreatePanel(card.transform, "EndStats", UITheme.CardBg, true);
            SetRect(statCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -396), new Vector2(-40, -308));
            _endStats = CreateText(statCard.transform, "", 16, FontStyle.Bold, UITheme.TextPrimary, TextAnchor.MiddleCenter);
            _endStats.lineSpacing = 1.3f;
            Stretch(_endStats.gameObject);

            _endReplayTitle = CreateText(card.transform, "", 14, FontStyle.Bold, UITheme.TextMuted, TextAnchor.MiddleLeft);
            SetRect(_endReplayTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -434), new Vector2(-40, -408));

            var codeBox = CreatePanel(card.transform, "CodeBox", UITheme.BgDeep, true);
            SetRect(codeBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -504), new Vector2(-40, -438));
            _endReplayCode = CreateText(codeBox.transform, "", 13, FontStyle.Normal, UITheme.Cyan, TextAnchor.MiddleLeft);
            _endReplayCode.supportRichText = false;
            SetRect(_endReplayCode.gameObject, Vector2.zero, Vector2.one, new Vector2(12, 6), new Vector2(-12, -6));

            var copyBtn = CreateButton(card.transform, "", UITheme.Emerald, UITheme.TextDark, 16, () =>
            {
                if (_game == null) return;
                try
                {
                    GUIUtility.systemCopyBuffer = _game.ReplayCode();
                    _endCopyBtnTxt.text = T("copied");
                }
                catch
                {
                    _endCopyBtnTxt.text = T("copy_manual");
                }
                _copiedTimer = 2.0f;
            });
            _endCopyBtnTxt = copyBtn.GetComponentInChildren<Text>();
            _endCopyBtnTxt.fontStyle = FontStyle.Bold;
            SetRect(copyBtn.gameObject, new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(40, 30), new Vector2(-10, 88));

            var restartBtn = CreateButton(card.transform, "", UITheme.Gold, UITheme.TextDark, 16, ShowStartScreen);
            _endRestartBtnTxt = restartBtn.GetComponentInChildren<Text>();
            _endRestartBtnTxt.fontStyle = FontStyle.Bold;
            SetRect(restartBtn.gameObject, new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(10, 30), new Vector2(-40, 88));
        }

        void ShowStartScreen()
        {
            _game = null;
            _lastReport = null;
            _d = new Decision();
            _cashHistory.Clear();
            _profitHistory.Clear();
            _startOverlay.SetActive(true);
            _dashboardRoot.SetActive(false);
            _endModal.SetActive(false);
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
            _isSubmitting = false;
            _game = new GameSession(_idInput.text, _seedInput.text);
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
            _endModal.SetActive(false);
            RefreshLocalization();
            RefreshDashboard();
        }

        void OnCloseMonth()
        {
            if (_isSubmitting || _game == null || _game.State.Outcome != Outcome.Playing) return;
            _isSubmitting = true;
            _btnCloseMonth.interactable = false;
            try
            {
                _lastReport = _game.Play(_d);
                _d.BuyColdStorage = false;
                _d.ExpandPlant = false;

                _cashHistory.Add((float)_lastReport.CashAfter);
                _profitHistory.Add((float)_lastReport.TotalProfitAfter);
                _d.Containers = Mathf.Min(_d.Containers, _game.State.MaxContainers);

                RefreshDashboard();
                if (_game.State.Outcome != Outcome.Playing) ShowEndModal();
            }
            finally
            {
                _isSubmitting = false;
                if (_game != null && _game.State.Outcome == Outcome.Playing)
                    _btnCloseMonth.interactable = true;
            }
        }

        public static string FormatThresholdNumber(double val, double threshold)
        {
            string fmt = Math.Abs(val - threshold) < 0.01 ? "0.0000" : "0.00";
            return val.ToString(fmt, System.Globalization.CultureInfo.InvariantCulture);
        }

        void ShowEndModal()
        {
            _endModal.SetActive(true);
            RefreshEndModalText();
        }

        void RefreshEndModalText()
        {
            if (_game == null || _endModal == null || !_endModal.activeSelf) return;
            var ic = System.Globalization.CultureInfo.InvariantCulture;
            var s = _game.State;
            string rank = _game.Rank();
            double peakDebt = 0;
            for (int i = 0; i < _game.Reports.Count; i++)
                if (_game.Reports[i].PeakDebt > peakDebt) peakDebt = _game.Reports[i].PeakDebt;

            _endTitle.text = T("end_title");
            _endOutcome.text = T(s.Outcome.ToString());
            _endOutcome.color = s.Outcome == Outcome.Completed ? UITheme.Emerald : UITheme.CrimsonText;
            _endRankBadge.text = rank;
            _endRankCircle.color = rank == "S" ? UITheme.Gold : rank == "A" ? UITheme.Emerald : rank == "B" ? UITheme.Cyan : rank == "C" ? UITheme.Amber : UITheme.Crimson;
            _endRankComment.text = T("rank_" + rank);
            _endStats.supportRichText = false;
            _endStats.text = $"{T("student_id")}: {_game.StudentId}   |   {T("seed_badge_label")}: {_game.Seed}   |   {Balance.RulesetVersion} ({Balance.RulesetHash})\n" +
                             $"{T("profit")}: {FormatThresholdNumber(s.Profit, Balance.WinProfitThreshold)} {T("unit_bil")}   |   {T("cash")}: {s.Cash.ToString("0.00", ic)} {T("unit_bil")}   |   {T("receivable")}: {s.Receivables.ToString("0.00", ic)} {T("unit_bil")}\n" +
                             $"{T("debt")}: {s.Debt.ToString("0.00", ic)}   |   {T("peak")}: {FormatThresholdNumber(peakDebt, Balance.DebtLimit)} {T("unit_bil")}   |   {T("compliance")}: {s.Compliance}/100";
            _endReplayTitle.text = T("replay_title");
            _endReplayCode.text = _game.ReplayCode();
            if (_copiedTimer <= 0f) _endCopyBtnTxt.text = T("copy_code");
            _endRestartBtnTxt.text = T("restart");
        }

        void RefreshLocalization()
        {
            _startTitle.text = T("game_title");
            _startSub.text = T("game_subtitle");
            _idLabel.text = T("student_id");
            _seedLabel.text = T("seed_label");
            _seedHint.text = T("seed_hint");
            _startBtnText.text = T("start");
            _randBtnText.text = T("random_seed");
            if (_startErrorText != null)
                _startErrorText.text = string.IsNullOrEmpty(_startErrorKey) ? "" : T(_startErrorKey);

            _hudTitle.text = T("game_title");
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
                _langButtons[i].GetComponentInChildren<Text>().color = active ? UITheme.TextDark : UITheme.TextPrimary;
            }

            if (_game != null) RefreshDashboard();
            RefreshEndModalText();
        }

        void RefreshDashboard()
        {
            if (_game == null) return;
            var s = _game.State;

            _hudMonth.text = F("month_progress", s.Month);
            for (int i = 0; i < _monthPills.Count; i++)
            {
                if (i + 1 < s.Month || (s.Outcome == Outcome.Completed)) _monthPills[i].color = UITheme.Emerald;
                else if (i + 1 == s.Month) _monthPills[i].color = UITheme.Gold;
                else _monthPills[i].color = UITheme.BorderSubtle;
            }

            var ic = System.Globalization.CultureInfo.InvariantCulture;
            _kpiCashVal.text = $"{s.Cash.ToString("0.00", ic)} {T("unit_bil")}";
            _kpiDebtVal.text = string.Format(ic, T("debt_limit_fmt"), s.Debt);
            _kpiDebtVal.color = s.Debt > 2.8 ? UITheme.CrimsonText : s.Debt > 1.5 ? UITheme.Amber : UITheme.TextPrimary;
            _kpiRecVal.text = $"{s.Receivables.ToString("0.00", ic)} {T("unit_bil")}";
            _kpiProfitVal.text = $"{s.Profit.ToString("+0.00;-0.00;0.00", ic)} {T("unit_bil")}";
            _kpiProfitVal.color = s.Profit >= Balance.WinProfitThreshold ? UITheme.Emerald : s.Profit >= 0 ? UITheme.Gold : UITheme.CrimsonText;

            SetMeter(_lblCompliance, _barCompliance, T("compliance"), s.Compliance, s.Compliance < 50 ? UITheme.Crimson : s.Compliance < 75 ? UITheme.Amber : UITheme.Emerald);
            SetMeter(_lblQuality, _barQuality, T("quality"), s.Quality, s.Quality < 70 ? UITheme.Crimson : s.Quality < 82 ? UITheme.Amber : UITheme.Cyan);
            SetMeter(_lblFarmer, _barFarmer, T("farmer_trust"), s.FarmerTrust, s.FarmerTrust < 75 ? UITheme.Amber : UITheme.Emerald);
            SetMeter(_lblBuyer, _barBuyer, T("buyer_trust"), s.BuyerTrust, s.BuyerTrust < 40 ? UITheme.Crimson : s.BuyerTrust < 60 ? UITheme.Amber : UITheme.Emerald);
            SetMeter(_lblLoad, _barLoad, T("load"), Mathf.Min(130, s.Load), s.Load > 100 ? UITheme.Amber : UITheme.Cyan, 130f);

            _badgeRedLane.SetActive(s.Compliance < 50);

            var m = Balance.Calendar[Mathf.Clamp(s.Month - 1, 0, Balance.Months - 1)];
            _mktNews.text = T("news_m" + s.Month);
            _mktPrice.text = $"{T("price")}:  {m.Buy.ToString("0.00", ic)} → {m.Sell.ToString("0.00", ic)} {T("unit_bil")}";
            _mktBorder.text = $"{T("border")}:  {F("days_fmt", m.BorderDays)}";
            _mktRisk.text = $"{T("risk")}:  {m.Risk.ToString("P0", ic)}";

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

            _chartEmpty.gameObject.SetActive(_cashHistory.Count < 2);
            _chart.SetData(_cashHistory, _profitHistory);

            RefreshForecastOnly();

            _ldgEmpty.gameObject.SetActive(_lastReport == null);
            _ldgSummary.gameObject.SetActive(_lastReport != null);
            if (_lastReport != null)
            {
                string sign = _lastReport.Profit >= 0 ? "+" : "";
                string delayTxt = _lastReport.Accepted > 0
                    ? F("days_fmt", _lastReport.DelayDaysExact.ToString("0.0", ic))
                    : T("delay_empty_dash");
                _ldgSummary.text =
                    $"<b>{F("report_title", _lastReport.Month)}</b>\n" +
                    $"{T("accepted")}: <b>{_lastReport.Accepted}</b> | {T("rejected")}: {_lastReport.Rejected} | {T("destroyed")}: {_lastReport.Destroyed} | {delayTxt}\n" +
                    (_lastReport.Unsettled ? $"{T("unsettled")}\n" : "") +
                    $"{T("ledger_rev")}:  +{_lastReport.Revenue.ToString("0.00", ic)} {T("unit_bil")}\n" +
                    $"{T("ledger_cost")}:  -{_lastReport.Costs.ToString("0.00", ic)} {T("unit_bil")}\n" +
                    (_lastReport.Capex > 0 ? $"{T("ledger_capex")}:  -{_lastReport.Capex.ToString("0.00", ic)} {T("unit_bil")}\n" : "") +
                    $"{T("ledger_profit")}:  <b>{sign}{FormatThresholdNumber(_lastReport.Profit, 0)} {T("unit_bil")}</b>\n" +
                    $"{T("quality")}: {_lastReport.QualityAfter}%   |   {T("compliance")}: {_lastReport.ComplianceAfter}";
            }

            var lines = new List<string>();
            var reps = _game.Reports;
            for (int i = reps.Count - 1; i >= 0; i--)
            {
                var rep = reps[i];
                string ev = string.IsNullOrEmpty(rep.EventKey) ? "" : " · " + T(rep.EventKey);
                lines.Add($"{F("month_short", rep.Month)}: {T("history_ok_short")} {rep.Accepted} | {T("history_pnl_short")} {rep.Profit.ToString("+0.00;-0.00;0.00", ic)} | {T("cash")} {rep.CashAfter.ToString("0.00", ic)}{ev}");
            }
            _ldgHistoryBody.text = string.Join("\n", lines);
        }

        // Chỉ cập nhật ô điều khiển, badge tải dự kiến và dự toán chi phí (tránh dựng lại lịch sử/Sparkline khi kéo slider)
        void RefreshForecastOnly()
        {
            if (_game == null) return;
            var s = _game.State;
            var est = _game.EstimateCosts(_d);

            _badgeOverload.SetActive(est.OverloadWarning);
            _contValText.text = _d.Containers.ToString();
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

            _estText.text = F("est_outflow", est.EstimatedOutflow, est.AvailableCash) + " · " + F("quality_est", est.ProjectedQuality);
            var warns = new List<string>();
            if (est.LiquidityWarning || est.StressLiquidityWarning)
                warns.Add(F("stress", est.StressPeakDebt));
            if (est.OverloadWarning)
                warns.Add(T("est_warn_load"));
            _estWarnText.color = (est.StressLiquidityWarning || est.LiquidityWarning) ? UITheme.CrimsonText : UITheme.Amber;
            _estWarnText.text = string.Join(" | ", warns);

            _closeBtnText.text = F("close_month", s.Month);
            _btnCloseMonth.interactable = !_isSubmitting && s.Outcome == Outcome.Playing;
        }

        // WCAG AA: TextPrimary trên EmeraldDark = 4.95:1, TextDark trên Gold = 10.34:1
        void UpdateInvestCard(Button btn, Text title, Text status, bool isReady, int readyMonth, bool canInvest, bool selected)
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

        void StyleToggle(Button btn, bool active)
        {
            btn.GetComponent<Image>().color = active ? UITheme.EmeraldDark : UITheme.CardBg;
            btn.GetComponentInChildren<Text>().color = active ? Color.white : UITheme.TextMuted;
        }

        void SetMeter(Text lbl, Image fill, string title, int val, Color col, float maxVal = 100f)
        {
            lbl.text = $"{title}: {val}";
            fill.color = col;
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(val / maxVal), 1f);
        }

        GameObject CreatePanel(Transform parent, string name, Color col, bool rounded)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = col;
            if (rounded) { img.sprite = UITheme.RoundedSprite(); img.type = Image.Type.Sliced; }
            return go;
        }

        Text CreateText(Transform parent, string text, int size, FontStyle style, Color col, TextAnchor align)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = UITheme.GetFont();
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        Button CreateButton(Transform parent, string label, Color bg, Color txtCol, int size, Action onClick)
        {
            var go = CreatePanel(parent, "Btn_" + label, bg, true);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = CreateText(go.transform, label, size, FontStyle.Bold, txtCol, TextAnchor.MiddleCenter);
            Stretch(txt.gameObject);
            return btn;
        }

        Button CreateInvestButton(Transform parent, out Text title, out Text status, Action onClick)
        {
            var go = CreatePanel(parent, "InvestBtn", UITheme.CardBg, true);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            title = CreateText(go.transform, "", 13, FontStyle.Bold, UITheme.TextPrimary, TextAnchor.UpperLeft);
            SetRect(title.gameObject, new Vector2(0, 0.42f), new Vector2(1, 1), new Vector2(12, 0), new Vector2(-12, -8));
            status = CreateText(go.transform, "", 12, FontStyle.Bold, UITheme.Emerald, TextAnchor.LowerLeft);
            SetRect(status.gameObject, new Vector2(0, 0), new Vector2(1, 0.45f), new Vector2(12, 8), new Vector2(-12, 0));
            return btn;
        }

        void CreateKpiCard(Transform parent, Color accent, out Text lbl, out Text val)
        {
            var card = CreatePanel(parent, "KPI", UITheme.CardBg, true);
            var strip = CreatePanel(card.transform, "Accent", accent, false);
            SetRect(strip, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 8), new Vector2(5, -8));
            lbl = CreateText(card.transform, "", 13, FontStyle.Bold, UITheme.TextMuted, TextAnchor.MiddleLeft);
            SetRect(lbl.gameObject, new Vector2(0, 0.56f), new Vector2(1, 1), new Vector2(16, 0), new Vector2(-12, -4));
            val = CreateText(card.transform, "0.00", 24, FontStyle.Bold, UITheme.TextPrimary, TextAnchor.MiddleLeft);
            SetRect(val.gameObject, new Vector2(0, 0), new Vector2(1, 0.6f), new Vector2(16, 4), new Vector2(-12, 0));
        }

        void CreateMeter(Transform parent, out Text lbl, out Image fill)
        {
            var box = CreatePanel(parent, "Meter", UITheme.CardBg, true);
            lbl = CreateText(box.transform, "", 13, FontStyle.Bold, UITheme.TextPrimary, TextAnchor.MiddleLeft);
            SetRect(lbl.gameObject, new Vector2(0, 0.45f), new Vector2(1, 1), new Vector2(10, 0), new Vector2(-10, -2));
            var track = CreatePanel(box.transform, "Track", UITheme.BgDeep, true);
            SetRect(track, new Vector2(0, 0), new Vector2(1, 0), new Vector2(10, 6), new Vector2(-10, 14));
            var fillGo = CreatePanel(track.transform, "Fill", UITheme.Emerald, true);
            fill = fillGo.GetComponent<Image>();
            SetRect(fillGo, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        GameObject CreateBadge(Transform parent, Color col, out Text txt)
        {
            var b = CreatePanel(parent, "Badge", col, true);
            txt = CreateText(b.transform, "", 12, FontStyle.Bold, UITheme.TextDark, TextAnchor.MiddleCenter);
            Stretch(txt.gameObject);
            b.SetActive(false);
            return b;
        }

        Slider CreateSteppedSlider(Transform parent, Color fillCol, Action<int> onChanged)
        {
            var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            var s = go.GetComponent<Slider>();
            s.minValue = 0; s.maxValue = 10; s.wholeNumbers = true;

            var bg = CreatePanel(go.transform, "Bg", UITheme.BgDeep, true);
            SetRect(bg, new Vector2(0, 0.35f), new Vector2(1, 0.65f), Vector2.zero, Vector2.zero);

            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            SetRect(fillArea, new Vector2(0, 0.35f), new Vector2(1, 0.65f), Vector2.zero, Vector2.zero);
            var fill = CreatePanel(fillArea.transform, "Fill", fillCol, true);
            Stretch(fill);

            var handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            Stretch(handleArea);
            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(handleArea.transform, false);
            var hImg = handle.GetComponent<Image>();
            hImg.sprite = UITheme.CircleSprite();
            hImg.color = Color.white;
            SetRect(handle, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(-11, -11), new Vector2(11, 11));

            s.fillRect = fill.GetComponent<RectTransform>();
            s.handleRect = handle.GetComponent<RectTransform>();
            s.targetGraphic = hImg;
            s.onValueChanged.AddListener(v => onChanged?.Invoke(Mathf.RoundToInt(v)));
            return s;
        }

        InputField CreateInput(Transform parent, string initial)
        {
            var go = CreatePanel(parent, "Input", UITheme.BgDeep, true);
            var input = go.AddComponent<InputField>();
            var txt = CreateText(go.transform, initial, 18, FontStyle.Normal, UITheme.TextPrimary, TextAnchor.MiddleLeft);
            txt.supportRichText = false;
            SetRect(txt.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 4), new Vector2(-14, -4));
            input.textComponent = txt;
            input.text = initial;
            return input;
        }

        static void Stretch(GameObject go) => SetRect(go, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        static void SetRect(GameObject go, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
        }
    }
}
