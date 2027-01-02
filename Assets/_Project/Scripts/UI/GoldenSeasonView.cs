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
    // Giao diện nâng cấp uGUI + TextMeshPro:
    // TopHUD gọn + Sân bãi 6 chặng nhiều hoạt họa (YardStripView) + 6 nút xổ xuống Accordion (chỉ mở 1 mục) + Tooltip + Tiện ích
    public sealed partial class GoldenSeasonView : MonoBehaviour
    {
        [Tooltip("Khuyến nghị: gán MuaVang-SDF.asset (static SDF từ NotoSansSC + Charset.txt).")]
        [SerializeField] TMP_FontAsset bundledTmpFont;
        [Tooltip("Tùy chọn fallback legacy Font (.ttf/.otf).")]
        [SerializeField] Font bundledFont;

        GameSession _game;
        Decision _d = new Decision();
        MonthReportSnapshot _lastReport;
        CostEstimate _lastPreEstimate;
        readonly List<float> _cashHistory = new List<float>();
        readonly List<float> _profitHistory = new List<float>();
        readonly List<GameObject> _historyRows = new List<GameObject>();

        bool _isGradedMode;
        bool _isSubmitting;
        string _startErrorKey;

        GameObject _startOverlay;
        GameObject _dashboardRoot;
        GameObject _langBarGlobal;
        YardStripView _yardStrip;
        MonthReportView _monthReport;
        EndGameView _endGame;
        HelpPopup _helpPopup;
        RiskConfirmPopup _riskConfirm;

        // Shared click-to-close tooltip popover
        GameObject _tooltipPopup;
        TextMeshProUGUI _tooltipText;
        string _activeTipKey;

        // Utilities popover in TopHUD
        GameObject _utilitiesPopup;
        Button _btnUtilities;
        TextMeshProUGUI _utilitiesBtnTxt;
        TextMeshProUGUI _reducedMotionBtnTxt;
        TextMeshProUGUI _muteBtnTxt;
        TextMeshProUGUI _utilHelpBtnTxt;

        // Start screen
        TMP_InputField _idInput, _seedInput;
        TextMeshProUGUI _startTitle, _startSub, _startGoal, _modeDescText, _idLabel, _idRuleHint, _seedLabel, _seedHint, _startErrorText;
        TextMeshProUGUI _practiceTxt, _gradedTxt, _startHelpTxt, _startBtnText, _randBtnText;
        Button _btnPractice, _btnGraded, _btnStart;
        Image _gradedBorder;
        float _blockedCharFlashTimer;

        // Top HUD
        TextMeshProUGUI _hudTitle, _hudMonth, _hudModeBadge, _hudHelpTxt;
        TextMeshProUGUI _kpiCashVal, _kpiDebtVal, _kpiRecVal, _kpiProfitVal;
        TextMeshProUGUI _kpiCashLbl, _kpiDebtLbl, _kpiRecLbl, _kpiProfitLbl;
        ValuePulse _pulseCash, _pulseDebt, _pulseRec, _pulseProfit;
        double _prevCash = double.NaN, _prevDebt = double.NaN, _prevRec = double.NaN, _prevProfit = double.NaN;
        Image _barCompliance, _barQuality, _barFarmer, _barBuyer, _barLoad;
        SmoothBar _smoothCompliance, _smoothQuality, _smoothFarmer, _smoothBuyer, _smoothLoad;
        TextMeshProUGUI _lblCompliance, _lblQuality, _lblFarmer, _lblBuyer, _lblLoad;
        GameObject _badgeRedLane, _badgeOverload;
        TextMeshProUGUI _badgeRedLaneTxt, _badgeOverloadTxt;
        readonly List<Image> _monthPills = new List<Image>();
        readonly List<Button> _langButtons = new List<Button>();

        // T1 3-step onboarding checklist (Timberborn style, non-blocking)
        GameObject _t1ChecklistBar;
        TextMeshProUGUI _t1ChkTitle, _t1Chk1, _t1Chk2, _t1Chk3;
        bool _t1Dismissed, _t1DidCont, _t1DidSourceRoute;

        // Left Panel (Market & Sparkline)
        TextMeshProUGUI _mktHeader, _mktNews, _mktPrice, _mktPriceDelta, _mktPriceBasis, _mktBorder, _mktRisk, _chartTitle, _chartEmpty;
        TextMeshProUGUI _chartMinLbl, _chartMaxLbl, _chartCashEndLbl, _chartProfitEndLbl;
        SparklineChart _chart;
        GameObject _eventCard;
        TextMeshProUGUI _eventTitle, _eventDesc;

        // Center Panel (6-row Accordion Menu)
        TextMeshProUGUI _decHeader;
        GameObject _accordionBackdrop;
        RectTransform _decisionScrollRt;
        readonly AccordionGroup[] _accordions = new AccordionGroup[6];
        int _openAccordionIdx = -1;

        sealed class AccordionGroup
        {
            public Button HeaderBtn;
            public Image BorderImg;
            public TextMeshProUGUI SummaryLabel;
            public TextMeshProUGUI SummaryValue;
            public TextMeshProUGUI Chevron;
            public GameObject BodyGo;
            public LayoutElement BodyLayout;
            public float TargetHeight;
            public float CurrentHeight;
            public int StageHighlight;
        }

        // Accordion contents
        TextMeshProUGUI _contValText, _contCapText, _contLockTxt;
        readonly Button[] _quickContBtns = new Button[8]; // 0..7
        TextMeshProUGUI _linkedLeft, _linkedRight, _linkedHint;
        Slider _linkedSlider;
        TextMeshProUGUI _roadLeft, _roadRight, _roadHint;
        Slider _roadSlider;
        Button _btnTestFarm, _btnTestPack, _btnPayNow, _btnPayConsign;
        Image _payNowLockIcon;
        Button _btnCold, _btnExpand, _btnCloseMonth;
        bool _prevWarnDebt, _prevWarnLoad, _prevRedLane;
        TextMeshProUGUI _txtTestFarm, _txtTestPack, _txtPayNow, _txtPayConsign, _forcedConsignTxt;
        TextMeshProUGUI _txtTestHint, _txtPayHint;
        TextMeshProUGUI _txtCold, _txtExpand, _txtColdStatus, _txtExpandStatus, _capexLockTxt;
        GameObject _predictBox;
        TextMeshProUGUI _predictText;
        TextMeshProUGUI _estText, _estWarnText, _closeBtnText;
        Button _btnEstFormula;
        TextMeshProUGUI _estFormulaBtnTxt;
        GameObject _estFormulaPopover;
        TextMeshProUGUI _estFormulaDetailTxt;
        bool _estFormulaOpen;

        // Right Panel (Ledger)
        TextMeshProUGUI _ldgHeader, _ldgSummary, _ldgHistoryTitle;
        RectTransform _historyContent;

        // Test/inspection read-only properties
        public int CompletedMonthsCount => _game != null ? _game.Reports.Count : 0;
        public bool IsMonthReportVisible => _monthReport != null && _monthReport.IsOpen;
        public bool IsEndGameVisible => _endGame != null && _endGame.IsOpen;
        public bool IsRiskConfirmVisible => _riskConfirm != null && _riskConfirm.IsOpen;
        public bool IsHelpVisible => _helpPopup != null && _helpPopup.IsOpen;
        public string ForecastWarningText => _estWarnText != null ? _estWarnText.text : "";
        public YardStripView YardStrip => _yardStrip;
        public int OpenAccordionIndex => _openAccordionIdx;
        public bool IsUtilitiesMenuOpen => _utilitiesPopup != null && _utilitiesPopup.activeSelf;
        public bool IsTooltipOpen => _tooltipPopup != null && _tooltipPopup.activeSelf;

        void Start()
        {
            if (bundledTmpFont != null) UITheme.SetTmpFont(bundledTmpFont);
            if (bundledFont != null) UITheme.SetCustomFont(bundledFont);
            SoundManager.EnsureAttached(gameObject);
            EnsureEventSystem();
            BuildUI();
            ShowStartScreen();
        }

        void Update()
        {
            // Smooth accordion height transitions (~180ms)
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _accordions.Length; i++)
            {
                var g = _accordions[i];
                if (g == null || g.BodyLayout == null) continue;
                float target = i == _openAccordionIdx ? g.TargetHeight : 0f;
                if (UIAssets.ReducedMotion)
                {
                    if (!Mathf.Approximately(g.CurrentHeight, target))
                    {
                        g.CurrentHeight = target;
                        g.BodyLayout.preferredHeight = target;
                        g.BodyLayout.minHeight = target;
                        g.BodyGo.SetActive(target > 0.5f);
                    }
                    continue;
                }
                if (Mathf.Abs(g.CurrentHeight - target) > 0.5f)
                {
                    g.CurrentHeight = Mathf.Lerp(g.CurrentHeight, target, Mathf.Clamp01(dt * 14f));
                    if (target > 0.5f && !g.BodyGo.activeSelf) g.BodyGo.SetActive(true);
                    g.BodyLayout.preferredHeight = g.CurrentHeight;
                    g.BodyLayout.minHeight = g.CurrentHeight;
                }
                else if (!Mathf.Approximately(g.CurrentHeight, target))
                {
                    g.CurrentHeight = target;
                    g.BodyLayout.preferredHeight = target;
                    g.BodyLayout.minHeight = target;
                    if (target <= 0.5f && g.BodyGo.activeSelf) g.BodyGo.SetActive(false);
                }
            }

            // 2s flash warning when ValidateAsciiAlnum blocks an invalid character
            if (_blockedCharFlashTimer > 0f)
            {
                _blockedCharFlashTimer -= dt;
                if (_blockedCharFlashTimer <= 0f && _startErrorText != null && _startErrorKey == "id_char_blocked")
                {
                    _startErrorKey = null;
                    _startErrorText.text = "";
                }
            }

        }

        bool IsAnyModalOpen() =>
            (_helpPopup != null && _helpPopup.IsOpen) ||
            (_monthReport != null && _monthReport.IsOpen) ||
            (_endGame != null && _endGame.IsOpen) ||
            (_riskConfirm != null && _riskConfirm.IsOpen);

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
                if (newInputType != null && existingModules[i].GetType() == newInputType) hasValid = true;
                else Destroy(existingModules[i]);
            }
            if (!hasValid && newInputType != null) es.gameObject.AddComponent(newInputType);
#elif ENABLE_LEGACY_INPUT_MANAGER && !ENABLE_INPUT_SYSTEM
            bool hasValid = false;
            for (int i = 0; i < existingModules.Length; i++)
            {
                if (existingModules[i] is StandaloneInputModule) hasValid = true;
                else Destroy(existingModules[i]);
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

            // Subtle tiled tropical export ledger background pattern (alpha 4-6%, 0 raycast)
            var patGo = new GameObject("LedgerPattern", typeof(RectTransform), typeof(Image));
            patGo.transform.SetParent(bg.transform, false);
            var patImg = patGo.GetComponent<Image>();
            patImg.sprite = UITheme.LedgerPatternSprite();
            patImg.type = Image.Type.Tiled;
            patImg.raycastTarget = false;
            patImg.color = Color.white;
            UIFactory.Stretch(patGo);

            BuildDashboard(bg.transform);
            BuildUtilitiesAndTooltipOverlays(bg.transform);
            BuildStartOverlay(bg.transform);

            _monthReport = gameObject.GetComponent<MonthReportView>() ?? gameObject.AddComponent<MonthReportView>();
            _monthReport.Build(bg.transform);

            _endGame = gameObject.GetComponent<EndGameView>() ?? gameObject.AddComponent<EndGameView>();
            _endGame.Build(bg.transform);
            #if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            _endQuit = QuitButton(_endGame.Card, "BtnEndQuit");
            if (_endQuit != null)
                UIFactory.SetRect(_endQuit.gameObject, new Vector2(1, 1), Vector2.one, new Vector2(-201, -61), new Vector2(-24, -13));
            #endif

            _helpPopup = gameObject.GetComponent<HelpPopup>() ?? gameObject.AddComponent<HelpPopup>();
            _helpPopup.Build(bg.transform);

            _riskConfirm = gameObject.GetComponent<RiskConfirmPopup>() ?? gameObject.AddComponent<RiskConfirmPopup>();
            _riskConfirm.Build(bg.transform);

            BuildMenu(bg.transform);
            BuildTopLanguageBar(bg.transform);
        }

        void BuildTopLanguageBar(Transform root)
        {
            _langBarGlobal = new GameObject("TopLangBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            _langBarGlobal.transform.SetParent(root, false);
            UIFactory.SetRect(_langBarGlobal, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-234, -47), new Vector2(-24, -3));
            var lrl = _langBarGlobal.GetComponent<HorizontalLayoutGroup>();
            lrl.spacing = 6; lrl.childForceExpandWidth = true; lrl.childForceExpandHeight = true;
            _langButtons.Clear();
            foreach (Lang l in Enum.GetValues(typeof(Lang)))
            {
                Lang captured = l;
                var btn = UIFactory.Button(_langBarGlobal.transform, "Lang_" + l, l.ToString(), UITheme.CardBg, UITheme.TextPrimary, 14, () =>
                {
                    var prev = Current;
                    Current = captured;
                    PracticeTelemetry.RecordLangSwitch(_game != null ? _game.State.Month : 0, prev, captured);
                    RefreshLocalization();
                });
                _langButtons.Add(btn);
            }
            _langBarGlobal.transform.SetAsLastSibling();
        }

        void BuildUtilitiesAndTooltipOverlays(Transform root)
        {
            // Utilities popover anchored top-right below TopHUD utilities button
            _utilitiesPopup = UIFactory.LedgerPanel(root, "UtilitiesPopup", UITheme.PanelBg, recessed: false, raycastTarget: false);
            UIFactory.SetRect(_utilitiesPopup, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-615, -338), new Vector2(-270, -64));
            var vlg = _utilitiesPopup.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6;
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var rmBtn = UIFactory.Button(_utilitiesPopup.transform, "BtnReducedMotion", "", UITheme.CardElevated, UITheme.TextPrimary, 13, () =>
            {
                UIAssets.ReducedMotion = !UIAssets.ReducedMotion;
                UIJuice.ApplyCtaShiny(_btnStart != null ? _btnStart.gameObject : null, !UIAssets.ReducedMotion, addShadow: true);
                UIJuice.ApplyCtaShiny(_btnCloseMonth != null ? _btnCloseMonth.gameObject : null, !UIAssets.ReducedMotion && _btnCloseMonth != null && _btnCloseMonth.interactable, addShadow: true);
                RefreshUtilitiesText();
            });
            _reducedMotionBtnTxt = rmBtn.GetComponentInChildren<TextMeshProUGUI>();
            rmBtn.GetComponent<LayoutElement>().minHeight = 36f;

            var muteBtn = UIFactory.Button(_utilitiesPopup.transform, "BtnMute", "", UITheme.CardElevated, UITheme.TextPrimary, 13, () =>
            {
                SoundManager.ToggleMute();
                RefreshUtilitiesText();
                SoundManager.Play(SfxId.Click, 0.8f);
            });
            _muteBtnTxt = muteBtn.GetComponentInChildren<TextMeshProUGUI>();
            muteBtn.GetComponent<LayoutElement>().minHeight = 36f;

            var helpItemBtn = UIFactory.Button(_utilitiesPopup.transform, "BtnUtilHelp", "?", UITheme.CardBg, UITheme.GoldDark, 13, () =>
            {
                _utilitiesPopup.SetActive(false);
                _helpPopup.ShowOnboarding();
            });
            helpItemBtn.GetComponent<LayoutElement>().minHeight = 36f;
            _utilHelpBtnTxt = helpItemBtn.GetComponentInChildren<TextMeshProUGUI>();
            _utilHelpBtnTxt.text = T("help");
            _utilitiesPopup.SetActive(false);

            // Click-to-dismiss tooltip popover
            _tooltipPopup = UIFactory.Panel(root, "TooltipPopover", UITheme.TooltipBg, true, raycastTarget: true);
            UIFactory.SetRect(_tooltipPopup, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-270, -214), new Vector2(270, -148));
            var tBtn = _tooltipPopup.AddComponent<Button>();
            tBtn.transition = Selectable.Transition.None;
            tBtn.onClick.AddListener(HideTooltip);
            _tooltipText = UIFactory.Tmp(_tooltipPopup.transform, "", 13, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_tooltipText.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 6), new Vector2(-14, -6));
            _tooltipPopup.SetActive(false);
        }

        void ShowTooltip(string locKey)
        {
            PracticeTelemetry.RecordHelpClick(locKey);
            if (_activeTipKey == locKey && IsTooltipOpen) { HideTooltip(); return; }
            _activeTipKey = locKey;
            _tooltipText.text = T(locKey);
            _tooltipPopup.SetActive(true);
            _tooltipPopup.transform.SetAsLastSibling();
            if (_langBarGlobal != null) _langBarGlobal.transform.SetAsLastSibling();
        }

        void HideTooltip()
        {
            _activeTipKey = null;
            if (_tooltipPopup != null) _tooltipPopup.SetActive(false);
        }

        void RefreshUtilitiesText()
        {
            if (_utilitiesBtnTxt != null) _utilitiesBtnTxt.text = T("acc_utilities") + " ▼";
            if (_reducedMotionBtnTxt != null)
                _reducedMotionBtnTxt.text = $"{T("reduced_motion")}: {T(UIAssets.ReducedMotion ? "reduced_motion_on" : "reduced_motion_off")}";
            if (_muteBtnTxt != null)
                _muteBtnTxt.text = $"{T("sfx_mute")}: {T(SoundManager.Muted ? "sfx_off" : "sfx_on")}";
            if (_utilHelpBtnTxt != null)
                _utilHelpBtnTxt.text = T("help");
        }

        void BuildDashboard(Transform root)
        {
            _dashboardRoot = new GameObject("Dashboard", typeof(RectTransform));
            _dashboardRoot.transform.SetParent(root, false);
            UIFactory.Stretch(_dashboardRoot);

            // TopHUD (124px tall: y = -134..-10) with 9-slice ledger frame
            var top = UIFactory.LedgerPanel(_dashboardRoot.transform, "TopHUD", UITheme.PanelBg, recessed: false, raycastTarget: false);
            UIFactory.SetRect(top, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -134), new Vector2(-20, -10));

            _hudTitle = UIFactory.Tmp(top.transform, "", 22, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_hudTitle.gameObject, new Vector2(0, 1), new Vector2(0.24f, 1), new Vector2(18, -36), new Vector2(0, -4));

            _hudModeBadge = UIFactory.Tmp(top.transform, "", 11.5f, FontStyles.Bold, UITheme.Cyan, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_hudModeBadge.gameObject, new Vector2(0.24f, 1), new Vector2(0.32f, 1), new Vector2(0, -36), new Vector2(0, -4));

            _hudMonth = UIFactory.Tmp(top.transform, "", 15, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_hudMonth.gameObject, new Vector2(0.32f, 1), new Vector2(0.51f, 1), new Vector2(0, -21), new Vector2(0, -3));

            var pillRow = new GameObject("MonthPills", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            pillRow.transform.SetParent(top.transform, false);
            UIFactory.SetRect(pillRow, new Vector2(0.32f, 1), new Vector2(0.51f, 1), new Vector2(8, -34), new Vector2(-8, -22));
            var prl = pillRow.GetComponent<HorizontalLayoutGroup>();
            prl.spacing = 5; prl.childForceExpandWidth = true; prl.childForceExpandHeight = true;
            for (int i = 0; i < 12; i++)
                _monthPills.Add(UIFactory.Panel(pillRow.transform, "P" + i, UITheme.BorderSubtle, true).GetComponent<Image>());

            // Right-anchored badges + Utilities + Help; leave 20 reference units before TopLangBar.
            _badgeRedLane = CreateBadge(top.transform, UITheme.Crimson, out _badgeRedLaneTxt, () => _helpPopup.OpenAtCard(4, "redlane"));
            UIFactory.SetRect(_badgeRedLane, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-728, -36), new Vector2(-608, -4));
            _badgeOverload = CreateBadge(top.transform, UITheme.Amber, out _badgeOverloadTxt, () => _helpPopup.OpenAtCard(2, "overload"));
            UIFactory.SetRect(_badgeOverload, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-598, -36), new Vector2(-478, -4));

            _btnUtilities = UIFactory.Button(top.transform, "BtnUtilities", "", UITheme.CardElevated, UITheme.Cyan, 12, () =>
            {
                _utilitiesPopup.SetActive(!_utilitiesPopup.activeSelf);
                _utilitiesPopup.transform.SetAsLastSibling();
                if (_langBarGlobal != null) _langBarGlobal.transform.SetAsLastSibling();
                RefreshUtilitiesText();
            });
            _utilitiesBtnTxt = _btnUtilities.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_btnUtilities.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-468, -36), new Vector2(-362, -4));

            var hudHelp = UIFactory.Button(top.transform, "BtnHudHelp", "", UITheme.CardElevated, UITheme.TextPrimary, 12, () => _helpPopup.ShowOnboarding());
            _hudHelpTxt = hudHelp.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(hudHelp.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-352, -36), new Vector2(-254, -4));

            // KPI Row (44px tall) with clickable ? tooltips & ValuePulse
            var kpiRow = new GameObject("KPIRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            kpiRow.transform.SetParent(top.transform, false);
            UIFactory.SetRect(kpiRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -85), new Vector2(-18, -43));
            var krl = kpiRow.GetComponent<HorizontalLayoutGroup>();
            krl.spacing = 12; krl.childForceExpandWidth = true; krl.childForceExpandHeight = true;

            CreateKpiCard(kpiRow.transform, UITheme.Emerald, "tip_cash", 5, "capex", out _kpiCashLbl, out _kpiCashVal, out _pulseCash);
            CreateKpiCard(kpiRow.transform, UITheme.Crimson, "tip_debt", 5, "consign", out _kpiDebtLbl, out _kpiDebtVal, out _pulseDebt);
            CreateKpiCard(kpiRow.transform, UITheme.Cyan, "tip_rec", 5, "consign", out _kpiRecLbl, out _kpiRecVal, out _pulseRec);
            CreateKpiCard(kpiRow.transform, UITheme.Gold, "tip_profit", 0, "replay", out _kpiProfitLbl, out _kpiProfitVal, out _pulseProfit);

            // Meter Bar Row (34px tall) with clickable ? tooltips & SmoothBar
            var barRow = new GameObject("BarRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            barRow.transform.SetParent(top.transform, false);
            UIFactory.SetRect(barRow, new Vector2(0, 0), new Vector2(1, 0), new Vector2(18, 5), new Vector2(-18, 38));
            var brl = barRow.GetComponent<HorizontalLayoutGroup>();
            brl.spacing = 12; brl.childForceExpandWidth = true; brl.childForceExpandHeight = true;

            CreateMeter(barRow.transform, "tip_compliance", 4, "phc", new[] { 20, 50, 80 }, 100f, out _lblCompliance, out _barCompliance, out _smoothCompliance);
            CreateMeter(barRow.transform, "tip_quality", 3, "offgrade", new[] { 75, 90 }, 100f, out _lblQuality, out _barQuality, out _smoothQuality);
            CreateMeter(barRow.transform, "tip_farmer", 1, "phc", new[] { 75 }, 100f, out _lblFarmer, out _barFarmer, out _smoothFarmer);
            CreateMeter(barRow.transform, "tip_buyer", 5, "consign", new[] { 40, 60 }, 100f, out _lblBuyer, out _barBuyer, out _smoothBuyer);
            CreateMeter(barRow.transform, "tip_load", 2, "overload", new[] { 100 }, 130f, out _lblLoad, out _barLoad, out _smoothLoad);

            // Full-width seamless 6-stage YardStripView Diorama (290px tall: y = -432..-142)
            _yardStrip = gameObject.GetComponent<YardStripView>() ?? gameObject.AddComponent<YardStripView>();
            _yardStrip.Build(_dashboardRoot.transform);
            UIFactory.SetRect(_yardStrip.transform.parent == _dashboardRoot.transform ? _yardStrip.gameObject : _dashboardRoot.transform.Find("YardStripView").gameObject,
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -432), new Vector2(-20, -142));

            // Body (626px tall on 1080p: y = 14..-440)
            var body = new GameObject("Body", typeof(RectTransform));
            body.transform.SetParent(_dashboardRoot.transform, false);
            UIFactory.SetRect(body, new Vector2(0, 0), new Vector2(1, 1), new Vector2(20, 14), new Vector2(-20, -440));

            BuildMarketPanel(body.transform);
            BuildDecisionPanel(body.transform);
            BuildLedgerPanel(body.transform);
        }

        void BuildMarketPanel(Transform parent)
        {
            var p = UIFactory.LedgerPanel(parent, "MarketPanel", UITheme.PanelBg, recessed: false, raycastTarget: false);
            UIFactory.SetRect(p, new Vector2(0, 0), new Vector2(0.295f, 1), Vector2.zero, new Vector2(-8, 0));

            _mktHeader = UIFactory.Tmp(p.transform, "", 18, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_mktHeader.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -38), new Vector2(-16, -10));

            var newsBox = UIFactory.Panel(p.transform, "NewsBox", UITheme.CardBg, true);
            UIFactory.SetRect(newsBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -110), new Vector2(-16, -40));
            _mktNews = UIFactory.Tmp(newsBox.transform, "", 13f, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
            _mktNews.enableAutoSizing = true; _mktNews.fontSizeMin = 10f; _mktNews.fontSizeMax = 17f;
            UIFactory.SetRect(_mktNews.gameObject, Vector2.zero, Vector2.one, new Vector2(12, 6), new Vector2(-12, -6));

            var statBox = UIFactory.Panel(p.transform, "StatBox", UITheme.CardBg, true);
            UIFactory.SetRect(statBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -218), new Vector2(-16, -118));
            _mktPrice = UIFactory.Tmp(statBox.transform, "", 16, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_mktPrice.gameObject, new Vector2(0, 0.72f), new Vector2(0.74f, 1), new Vector2(12, 0), Vector2.zero);
            _mktPriceDelta = UIFactory.Tmp(statBox.transform, "—", 11, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_mktPriceDelta.gameObject, new Vector2(0.72f, 0.72f), new Vector2(1, 1), Vector2.zero, new Vector2(-12, 0));
            _mktPriceBasis = UIFactory.Tmp(statBox.transform, "", 11, FontStyles.Italic, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_mktPriceBasis.gameObject, new Vector2(0, 0.50f), new Vector2(1, 0.74f), new Vector2(12, 0), new Vector2(-12, 0));
            _mktBorder = UIFactory.Tmp(statBox.transform, "", 12.5f, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            _mktBorder.enableAutoSizing = true; _mktBorder.fontSizeMin = 9.5f; _mktBorder.fontSizeMax = 15f;
            UIFactory.SetRect(_mktBorder.gameObject, new Vector2(0, 0.25f), new Vector2(1, 0.50f), new Vector2(12, 0), new Vector2(-12, 0));
            _mktRisk = UIFactory.Tmp(statBox.transform, "", 12.5f, FontStyles.Normal, UITheme.Amber, TextAlignmentOptions.MidlineLeft, false);
            _mktRisk.enableAutoSizing = true; _mktRisk.fontSizeMin = 9.5f; _mktRisk.fontSizeMax = 16f;
            UIFactory.SetRect(_mktRisk.gameObject, new Vector2(0, 0), new Vector2(1, 0.25f), new Vector2(12, 2), new Vector2(-12, 0));

            _eventCard = UIFactory.Panel(p.transform, "EventCard", UITheme.CrimsonBg, true);
            UIFactory.SetRect(_eventCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -322), new Vector2(-16, -226));
            _eventTitle = UIFactory.Tmp(_eventCard.transform, "", 16, FontStyles.Bold, UITheme.CrimsonText, TextAlignmentOptions.TopLeft, false);
            _eventTitle.enableAutoSizing = true;
            _eventTitle.fontSizeMin = 13f;
            _eventTitle.fontSizeMax = 16f;
            UIFactory.SetRect(_eventTitle.gameObject, new Vector2(0, 0.55f), new Vector2(1, 1), new Vector2(12, 0), new Vector2(-12, -6));
            _eventDesc = UIFactory.Tmp(_eventCard.transform, "", 12f, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
            _eventDesc.enableAutoSizing = true;
            _eventDesc.fontSizeMin = 11f;
            _eventDesc.fontSizeMax = 12f;
            _eventDesc.enableWordWrapping = true;
            UIFactory.SetRect(_eventDesc.gameObject, new Vector2(0, 0), new Vector2(1, 0.50f), new Vector2(12, 4), new Vector2(-12, 0));

            var chartBox = UIFactory.Panel(p.transform, "ChartBox", UITheme.CardBg, true);
            UIFactory.SetRect(chartBox, new Vector2(0, 0), new Vector2(1, 1), new Vector2(16, 12), new Vector2(-16, -330));
            _chartTitle = UIFactory.Tmp(chartBox.transform, "", 15, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_chartTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(12, -28), new Vector2(-12, -4));

            var chartGo = new GameObject("Sparkline", typeof(RectTransform), typeof(CanvasRenderer), typeof(SparklineChart));
            chartGo.transform.SetParent(chartBox.transform, false);
            UIFactory.SetRect(chartGo, Vector2.zero, Vector2.one, new Vector2(44, 12), new Vector2(-10, -32));
            _chart = chartGo.GetComponent<SparklineChart>();

            // Sparkline Y-axis min/max labels
            _chartMaxLbl = UIFactory.Tmp(chartBox.transform, "7.0", 10.5f, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.TopRight, false);
            UIFactory.SetRect(_chartMaxLbl.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(4, -50), new Vector2(42, -32));
            _chartMinLbl = UIFactory.Tmp(chartBox.transform, "-1.0", 10.5f, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.BottomRight, false);
            UIFactory.SetRect(_chartMinLbl.gameObject, new Vector2(0, 0), new Vector2(0, 0), new Vector2(4, 12), new Vector2(42, 30));
            _chart.OnRangeChanged = (mn, mx) =>
            {
                _chartMinLbl.text = mn.ToString("0.0", CultureInfo.InvariantCulture);
                _chartMaxLbl.text = mx.ToString("0.0", CultureInfo.InvariantCulture);
            };
            _chartCashEndLbl = UIFactory.Tmp(chartBox.transform, "", 9.5f, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_chartCashEndLbl.gameObject, new Vector2(0.55f, 1), new Vector2(1, 1), new Vector2(0, -26), new Vector2(-10, -8));
            _chartProfitEndLbl = UIFactory.Tmp(chartBox.transform, "", 9.5f, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_chartProfitEndLbl.gameObject, new Vector2(0.75f, 1), new Vector2(1, 1), new Vector2(0, -44), new Vector2(-10, -26));
            _chart.OnEndPointsUpdated = (cNorm, pNorm, cnt) =>
            {
                bool show = cnt >= 2;
                _chartCashEndLbl.gameObject.SetActive(show);
                _chartProfitEndLbl.gameObject.SetActive(show);
                if (show)
                {
                    _chartCashEndLbl.text = "● " + T("chart_cash_short");
                    _chartProfitEndLbl.text = "▲ " + T("chart_profit_short");
                }
            };

            _chartEmpty = UIFactory.Tmp(chartBox.transform, "", 13, FontStyles.Italic, UITheme.TextMuted, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_chartEmpty.gameObject, Vector2.zero, Vector2.one, new Vector2(44, 14), new Vector2(-12, -32));
        }

        void BuildDecisionPanel(Transform parent)
        {
            var p = UIFactory.LedgerPanel(parent, "DecisionPanel", UITheme.PanelBg, recessed: false, raycastTarget: false);
            UIFactory.SetRect(p, new Vector2(0.295f, 0), new Vector2(0.715f, 1), new Vector2(8, 0), new Vector2(-8, 0));

            // Invisible full-screen backdrop inside DecisionPanel (child 0, DecisionPanel raised to last sibling of Body)
            _accordionBackdrop = new GameObject("AccordionBackdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            _accordionBackdrop.transform.SetParent(p.transform, false);
            _accordionBackdrop.GetComponent<Image>().color = new Color(0, 0, 0, 0);
            _accordionBackdrop.GetComponent<Button>().onClick.AddListener(CloseAllAccordions);
            UIFactory.SetRect(_accordionBackdrop, Vector2.zero, Vector2.one, new Vector2(-2400, -1600), new Vector2(2400, 1600));
            _accordionBackdrop.SetActive(false);
            p.transform.SetAsLastSibling();

            _decHeader = UIFactory.Tmp(p.transform, "", 18, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_decHeader.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -38), new Vector2(-18, -10));

            // Compact non-blocking 3-step T1 checklist bar (Timberborn style)
            _t1ChecklistBar = UIFactory.Panel(p.transform, "T1Checklist", UITheme.CardElevated, true);
            UIFactory.SetRect(_t1ChecklistBar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(18, -76), new Vector2(-18, -42));
            _t1ChkTitle = UIFactory.Tmp(_t1ChecklistBar.transform, "", 13, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_t1ChkTitle.gameObject, new Vector2(0, 0), new Vector2(0.24f, 1), new Vector2(8, 0), Vector2.zero);
            _t1Chk1 = UIFactory.Tmp(_t1ChecklistBar.transform, "", 13, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_t1Chk1.gameObject, new Vector2(0.24f, 0), new Vector2(0.50f, 1), Vector2.zero, Vector2.zero);
            _t1Chk2 = UIFactory.Tmp(_t1ChecklistBar.transform, "", 13, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_t1Chk2.gameObject, new Vector2(0.50f, 0), new Vector2(0.76f, 1), Vector2.zero, Vector2.zero);
            _t1Chk3 = UIFactory.Tmp(_t1ChecklistBar.transform, "", 13, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_t1Chk3.gameObject, new Vector2(0.76f, 0), new Vector2(0.94f, 1), Vector2.zero, Vector2.zero);
            var dismissChk = UIFactory.Button(_t1ChecklistBar.transform, "BtnHideChk", "X", UITheme.CardBg, UITheme.TextMuted, 12, () => { _t1Dismissed = true; RefreshChecklist(); });
            UIFactory.SetRect(dismissChk.gameObject, new Vector2(0.94f, 0.14f), new Vector2(0.99f, 0.86f), Vector2.zero, Vector2.zero);
            UIFactory.ExpandHitArea(dismissChk.GetComponent<Image>(), 6f);

            // ScrollRect houses the 6 compact collapsible accordion rows + _predictBox
            var sr = UIFactory.ScrollArea(p.transform, "DecisionScroll", out var content);
            _decisionScrollRt = sr.GetComponent<RectTransform>();
            sr.gameObject.AddComponent<CanvasGroup>();
            content.GetComponent<VerticalLayoutGroup>().spacing = 4f;
            UIFactory.SetRect(sr.gameObject, new Vector2(0, 0), new Vector2(1, 1), new Vector2(18, 162), new Vector2(-18, -78));

            // 1. Containers (Stage 2: Packing & Capacity)
            _accordions[0] = CreateAccordion(content, 0, "icon_durian", 2, 2, "overload", 138f, out var b0);
            var cTop = new GameObject("ContTop", typeof(RectTransform));
            cTop.transform.SetParent(b0.transform, false);
            UIFactory.SetRect(cTop, new Vector2(0, 1), new Vector2(1, 1), new Vector2(12, -56), new Vector2(-12, -8));
            _contCapText = UIFactory.Tmp(cTop.transform, "", 12, FontStyles.Normal, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_contCapText.gameObject, new Vector2(0, 0), new Vector2(0.58f, 1), Vector2.zero, Vector2.zero);
            var minus = UIFactory.Button(cTop.transform, "BtnMinus", "−", UITheme.CardElevated, UITheme.TextPrimary, 22, () =>
            {
                int prev = _d.Containers;
                _d.Containers = Mathf.Max(0, _d.Containers - 1);
                if (_d.Containers != prev)
                {
                    _t1DidCont = true;
                    PracticeTelemetry.RecordDecisionRevision(_game != null ? _game.State.Month : 1);
                    _yardStrip?.SpawnFloatingTag(2, F("tag_truck_minus", prev - _d.Containers), UITheme.CardElevated, UITheme.Amber);
                    UIJuice.PunchScale(_contValText.transform, 0.10f, 0.12f);
                    SoundManager.Play(SfxId.Click, 0.8f);
                }
                RefreshForecastOnly();
            });
            UIFactory.SetRect(minus.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-168, -22), new Vector2(-120, 22));
            _contValText = UIFactory.Tmp(cTop.transform, "3", 24, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_contValText.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-120, -22), new Vector2(-56, 22));
            var plus = UIFactory.Button(cTop.transform, "BtnPlus", "+", UITheme.CardElevated, UITheme.TextPrimary, 22, () =>
            {
                if (_game == null) return;
                int prev = _d.Containers;
                _d.Containers = Mathf.Min(_game.State.MaxContainers, _d.Containers + 1);
                if (_d.Containers != prev)
                {
                    _t1DidCont = true;
                    PracticeTelemetry.RecordDecisionRevision(_game.State.Month);
                    _yardStrip?.SpawnFloatingTag(2, F("tag_truck_plus", _d.Containers - prev), UITheme.EmeraldDark, UITheme.TextPrimary);
                    UIJuice.PunchScale(_contValText.transform, 0.10f, 0.12f);
                    SoundManager.Play(SfxId.Click, 0.8f);
                }
                RefreshForecastOnly();
            });
            UIFactory.SetRect(plus.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-56, -22), new Vector2(-8, 22));

            var quickRow = new GameObject("QuickContRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            quickRow.transform.SetParent(b0.transform, false);
            UIFactory.SetRect(quickRow, new Vector2(0, 0), new Vector2(1, 0), new Vector2(12, 28), new Vector2(-12, 72));
            var qhl = quickRow.GetComponent<HorizontalLayoutGroup>();
            qhl.spacing = 6; qhl.childControlWidth = true; qhl.childControlHeight = true; qhl.childForceExpandWidth = true; qhl.childForceExpandHeight = true;
            for (int q = 0; q <= 7; q++)
            {
                int captured = q;
                _quickContBtns[q] = UIFactory.Button(quickRow.transform, $"BtnQuick_{q}", q.ToString(), UITheme.CardElevated, UITheme.TextPrimary, 13, () =>
                {
                    if (_game == null) return;
                    int prev = _d.Containers;
                    _d.Containers = Mathf.Clamp(captured, 0, _game.State.MaxContainers);
                    if (_d.Containers != prev)
                    {
                        _t1DidCont = true;
                        int diff = _d.Containers - prev;
                        _yardStrip?.SpawnFloatingTag(2, diff > 0 ? F("tag_truck_plus", diff) : F("tag_truck_minus", -diff),
                            diff > 0 ? UITheme.EmeraldDark : UITheme.CardElevated, diff > 0 ? UITheme.TextPrimary : UITheme.Amber);
                    }
                    RefreshForecastOnly();
                });
            }
            _contLockTxt = UIFactory.Tmp(b0.transform, "", 11, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_contLockTxt.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 4), new Vector2(-14, 24));
            _contLockTxt.gameObject.SetActive(false);

            // 2. Sourcing (Stage 1: Orchard)
            _accordions[1] = CreateAccordion(content, 1, "crate_linked", 1, 1, "phc", 118f, out var b1);
            var icoLink = UIAssets.CreateArtImage(b1.transform, "MiniLinked", "crate_linked", true);
            UIFactory.SetRect(icoLink.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -38), new Vector2(40, -10));
            _linkedLeft = UIFactory.Tmp(b1.transform, "", 12.5f, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_linkedLeft.gameObject, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(46, -38), new Vector2(0, -10));
            _linkedRight = UIFactory.Tmp(b1.transform, "", 12.5f, FontStyles.Normal, UITheme.Amber, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_linkedRight.gameObject, new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -38), new Vector2(-46, -10));
            var icoSpot = UIAssets.CreateArtImage(b1.transform, "MiniSpot", "crate_spot", true);
            UIFactory.SetRect(icoSpot.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -38), new Vector2(-12, -10));
            _linkedSlider = CreateSteppedSlider(b1.transform, UITheme.Emerald, v =>
            {
                _d.LinkedShare = v / 10f;
                _t1DidSourceRoute = true;
                PracticeTelemetry.RecordDecisionRevision(_game != null ? _game.State.Month : 1);
                SoundManager.Play(SfxId.Tick, 0.5f);
                _yardStrip?.SpawnFloatingTag(1, F("tag_linked", v * 10), UITheme.EmeraldDark, UITheme.TextPrimary);
                RefreshForecastOnly();
            });
            UIFactory.SetRect(_linkedSlider.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -74), new Vector2(-16, -42));
            _linkedHint = UIFactory.Tmp(b1.transform, "", 11.5f, FontStyles.Italic, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_linkedHint.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 8), new Vector2(-14, 38));

            // 3. Transport split (Stage 4: Bridge & Sea)
            _accordions[2] = CreateAccordion(content, 2, "cargo_ship", 4, 3, "offgrade", 112f, out var b2);
            var icoRoad = UIAssets.CreateArtImage(b2.transform, "MiniRoad", "truck_road", true);
            UIFactory.SetRect(icoRoad.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -38), new Vector2(54, -10));
            _roadLeft = UIFactory.Tmp(b2.transform, "", 12.5f, FontStyles.Bold, UITheme.Cyan, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_roadLeft.gameObject, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(58, -38), new Vector2(0, -10));
            _roadRight = UIFactory.Tmp(b2.transform, "", 12.5f, FontStyles.Normal, UITheme.Emerald, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_roadRight.gameObject, new Vector2(0.5f, 1), new Vector2(1, 1), new Vector2(0, -38), new Vector2(-58, -10));
            var icoSea = UIAssets.CreateArtImage(b2.transform, "MiniSea", "cargo_ship", true);
            UIFactory.SetRect(icoSea.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-54, -38), new Vector2(-12, -10));
            _roadSlider = CreateSteppedSlider(b2.transform, UITheme.Cyan, v =>
            {
                _d.RoadShare = v / 10f;
                _t1DidSourceRoute = true;
                PracticeTelemetry.RecordDecisionRevision(_game != null ? _game.State.Month : 1);
                SoundManager.Play(SfxId.Tick, 0.5f);
                _yardStrip?.SpawnFloatingTag(4, F("tag_route", v * 10), UITheme.CardElevated, UITheme.Cyan);
                RefreshForecastOnly();
            });
            UIFactory.SetRect(_roadSlider.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -74), new Vector2(-16, -42));
            _roadHint = UIFactory.Tmp(b2.transform, "", 11.5f, FontStyles.Italic, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_roadHint.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 8), new Vector2(-14, 38));

            // 4. Testing timing (Stage 3: Scanner Arch)
            _accordions[3] = CreateAccordion(content, 3, "scanner_arch", 3, 4, "phc", 98f, out var b3);
            var tRow = new GameObject("TestRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tRow.transform.SetParent(b3.transform, false);
            UIFactory.SetRect(tRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(12, -58), new Vector2(-12, -8));
            var thl = tRow.GetComponent<HorizontalLayoutGroup>();
            thl.spacing = 8; thl.childControlWidth = true; thl.childControlHeight = true; thl.childForceExpandWidth = true; thl.childForceExpandHeight = true;
            _btnTestFarm = UIFactory.Button(tRow.transform, "BtnTestFarm", "", UITheme.CardBg, UITheme.TextPrimary, 13, () =>
            {
                _d.Testing = TestTiming.AtFarm;
                _yardStrip?.SpawnFloatingTag(3, T("tag_test_farm"), UITheme.EmeraldDark, UITheme.TextPrimary);
                RefreshForecastOnly();
            });
            _txtTestFarm = _btnTestFarm.GetComponentInChildren<TextMeshProUGUI>();
            _btnTestPack = UIFactory.Button(tRow.transform, "BtnTestPack", "", UITheme.CardBg, UITheme.TextPrimary, 13, () =>
            {
                _d.Testing = TestTiming.AfterPacking;
                _yardStrip?.SpawnFloatingTag(3, T("tag_test_pack"), UITheme.Amber, Color.white);
                RefreshForecastOnly();
            });
            _txtTestPack = _btnTestPack.GetComponentInChildren<TextMeshProUGUI>();
            _txtTestHint = UIFactory.Tmp(b3.transform, "", 11.5f, FontStyles.Italic, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_txtTestHint.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 6), new Vector2(-14, 36));

            // 5. Payment terms (Stage 6: Cash Flow)
            _accordions[4] = CreateAccordion(content, 4, "icon_coin", 6, 5, "consign", 112f, out var b4);
            var pRow = new GameObject("PayRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            pRow.transform.SetParent(b4.transform, false);
            UIFactory.SetRect(pRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(12, -64), new Vector2(-12, -8));
            var phl = pRow.GetComponent<HorizontalLayoutGroup>();
            phl.spacing = 8; phl.childControlWidth = true; phl.childControlHeight = true; phl.childForceExpandWidth = true; phl.childForceExpandHeight = true;
            _btnPayNow = UIFactory.Button(pRow.transform, "BtnPayNow", "", UITheme.CardBg, UITheme.TextPrimary, 12, () =>
            {
                _d.Payment = Payment.Upfront;
                _yardStrip?.SpawnFloatingTag(6, T("tag_pay_now"), UITheme.EmeraldDark, UITheme.TextPrimary);
                SoundManager.Play(SfxId.Click, 0.75f);
                RefreshForecastOnly();
            });
            _payNowLockIcon = UIAssets.CreateArtImage(_btnPayNow.transform, "PayNowLockIcon", "icon_lock", true);
            UIFactory.SetRect(_payNowLockIcon.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -22), new Vector2(-4, -4));
            _payNowLockIcon.gameObject.SetActive(false);
            _txtPayNow = _btnPayNow.GetComponentInChildren<TextMeshProUGUI>();
            _btnPayConsign = UIFactory.Button(pRow.transform, "BtnPayConsign", "", UITheme.CardBg, UITheme.TextPrimary, 12, () =>
            {
                _d.Payment = Payment.Consignment;
                _yardStrip?.SpawnFloatingTag(6, T("tag_pay_consign"), UITheme.Amber, Color.white);
                RefreshForecastOnly();
            });
            _txtPayConsign = _btnPayConsign.GetComponentInChildren<TextMeshProUGUI>();
            _forcedConsignTxt = UIFactory.Tmp(b4.transform, "", 11.5f, FontStyles.Bold, UITheme.CrimsonText, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_forcedConsignTxt.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 30), new Vector2(-14, 52));
            _forcedConsignTxt.gameObject.SetActive(false);
            _txtPayHint = UIFactory.Tmp(b4.transform, "", 11.5f, FontStyles.Italic, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_txtPayHint.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 4), new Vector2(-14, 30));

            // 6. CAPEX investments (Stage 2: Packing & Cold Storage)
            _accordions[5] = CreateAccordion(content, 5, "cold_storage", 2, 2, "capex", 108f, out var b5);
            var invRow = new GameObject("InvRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            invRow.transform.SetParent(b5.transform, false);
            UIFactory.SetRect(invRow, new Vector2(0, 0), new Vector2(1, 1), new Vector2(12, 26), new Vector2(-12, -8));
            var ihl = invRow.GetComponent<HorizontalLayoutGroup>();
            ihl.spacing = 8; ihl.childControlWidth = true; ihl.childControlHeight = true; ihl.childForceExpandWidth = true; ihl.childForceExpandHeight = true;
            _btnCold = CreateInvestButton(invRow.transform, "BtnCold", out _txtCold, out _txtColdStatus, () =>
            {
                _d.BuyColdStorage = !_d.BuyColdStorage;
                _yardStrip?.SpawnFloatingTag(2, T(_d.BuyColdStorage ? "tag_cold_on" : "tag_cold_off"), UITheme.Gold, UITheme.TextDark);
                RefreshForecastOnly();
            });
            _btnExpand = CreateInvestButton(invRow.transform, "BtnExpand", out _txtExpand, out _txtExpandStatus, () =>
            {
                _d.ExpandPlant = !_d.ExpandPlant;
                _yardStrip?.SpawnFloatingTag(2, T(_d.ExpandPlant ? "tag_exp_on" : "tag_exp_off"), UITheme.Gold, UITheme.TextDark);
                RefreshForecastOnly();
            });
            _capexLockTxt = UIFactory.Tmp(b5.transform, "", 11, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_capexLockTxt.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 4), new Vector2(-14, 22));
            _capexLockTxt.gameObject.SetActive(false);

            // Predict hint neatly placed inside DecisionScroll with ample height (never clipped!)
            _predictBox = UIFactory.Panel(content, "PredictHint", UITheme.CardElevated, true);
            _predictBox.AddComponent<LayoutElement>().minHeight = 52f;
            _predictText = UIFactory.Tmp(_predictBox.transform, "", 15, FontStyles.Italic, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_predictText.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 6), new Vector2(-14, -6));
            _predictBox.SetActive(false);

            // Compact pinned Forecast Footer + clickable formula details popover
            var estBox = UIFactory.Panel(p.transform, "EstBox", UITheme.CardBg, true);
            estBox.AddComponent<RectMask2D>();
            UIFactory.SetRect(estBox, new Vector2(0, 0), new Vector2(1, 0), new Vector2(18, 68), new Vector2(-18, 154));
            _estText = UIFactory.Tmp(estBox.transform, "", 12, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            _estText.enableAutoSizing = true; _estText.fontSizeMin = 9f; _estText.fontSizeMax = 15f;
            _estText.overflowMode = TextOverflowModes.Ellipsis;
            UIFactory.SetRect(_estText.gameObject, new Vector2(0, 0.56f), new Vector2(0.76f, 1), new Vector2(12, 2), new Vector2(-4, -4));

            _btnEstFormula = UIFactory.Button(estBox.transform, "BtnEstFormula", "", UITheme.CardElevated, UITheme.Cyan, 10.5f, () => SetEstFormulaOpen(!_estFormulaOpen));
            _estFormulaBtnTxt = _btnEstFormula.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_btnEstFormula.gameObject, new Vector2(0.76f, 0.56f), new Vector2(1, 1), new Vector2(2, 4), new Vector2(-8, -4));

            _estWarnText = UIFactory.Tmp(estBox.transform, "", 11.5f, FontStyles.Bold, UITheme.Amber, TextAlignmentOptions.MidlineLeft, false);
            _estWarnText.enableAutoSizing = true; _estWarnText.fontSizeMin = 9f; _estWarnText.fontSizeMax = 15f;
            _estWarnText.overflowMode = TextOverflowModes.Ellipsis;
            UIFactory.SetRect(_estWarnText.gameObject, new Vector2(0, 0), new Vector2(1, 0.54f), new Vector2(12, 4), new Vector2(-12, -2));

            // Expandable forecast details popover floating cleanly above EstBox
            _estFormulaPopover = UIFactory.Panel(p.transform, "EstFormulaPopover", UITheme.PanelBg, true);
            UIFactory.SetRect(_estFormulaPopover, new Vector2(0, 0), new Vector2(1, 0), new Vector2(18, 160), new Vector2(-18, 258));
            _estFormulaDetailTxt = UIFactory.Tmp(_estFormulaPopover.transform, "", 12, FontStyles.Normal, UITheme.Cyan, TextAlignmentOptions.MidlineLeft, false);
            _estFormulaDetailTxt.enableAutoSizing = true;
            _estFormulaDetailTxt.fontSizeMin = 9.5f;
            _estFormulaDetailTxt.fontSizeMax = 12f;
            _estFormulaDetailTxt.lineSpacing = 6f;
            UIFactory.SetRect(_estFormulaDetailTxt.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 6), new Vector2(-14, -6));
            _estFormulaPopover.SetActive(false);

            _btnCloseMonth = UIFactory.Button(p.transform, "BtnCloseMonth", "", UITheme.Gold, UITheme.TextDark, 18, TryCloseMonth);
            _closeBtnText = _btnCloseMonth.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_btnCloseMonth.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(18, 12), new Vector2(-18, 60));
            UIJuice.ApplyCtaShiny(_btnCloseMonth.gameObject, active: true, addShadow: true);
        }

        AccordionGroup CreateAccordion(Transform content, int idx, string iconArt, int stageHighlight, int helpCardIdx, string glossaryKey, float bodyHeight, out GameObject bodyGo)
        {
            var border = UIFactory.Panel(content, $"Acc_{idx}", UITheme.BorderSubtle, true);
            var vlg = border.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 0;
            vlg.padding = new RectOffset(2, 2, 2, 2);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var hdr = UIFactory.Panel(border.transform, "Header", UITheme.CardElevated, true, raycastTarget: true);
            hdr.AddComponent<LayoutElement>().minHeight = 42f;
            var btn = hdr.AddComponent<Button>();
            btn.onClick.AddListener(() => ToggleAccordion(idx));

            var icon = UIAssets.CreateArtImage(hdr.transform, "Icon", iconArt, true);
            UIFactory.SetRect(icon.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, -15), new Vector2(40, 15));

            var lbl = UIFactory.Tmp(hdr.transform, "", 17f, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(lbl.gameObject, new Vector2(0, 0), new Vector2(0.36f, 1), new Vector2(48, 0), Vector2.zero);

            var val = UIFactory.Tmp(hdr.transform, "", 13.5f, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineRight, false);
            val.enableAutoSizing = true; val.fontSizeMin = 10f; val.fontSizeMax = 17f;
            UIFactory.SetRect(val.gameObject, new Vector2(0.36f, 0), new Vector2(1, 1), Vector2.zero, new Vector2(-60, 0));

            var helpMini = UIFactory.Button(hdr.transform, "BtnAccHelp", "?", UITheme.CardBg, UITheme.Cyan, 11, () => { PracticeTelemetry.RecordHelpClick($"acc_{idx}"); _helpPopup.OpenAtCard(helpCardIdx, glossaryKey); });
            UIFactory.SetRect(helpMini.gameObject, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-56, -12), new Vector2(-34, 12));
            UIFactory.ExpandHitArea(helpMini.GetComponent<Image>(), 5f);

            var chev = UIFactory.Tmp(hdr.transform, "▼", 13, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(chev.gameObject, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-32, 0), new Vector2(-6, 0));

            bodyGo = UIFactory.Panel(border.transform, "Body", UITheme.CardBg, true);
            bodyGo.AddComponent<RectMask2D>();
            var le = bodyGo.AddComponent<LayoutElement>();
            le.preferredHeight = 0f;
            le.minHeight = 0f;
            bodyGo.SetActive(false);

            return new AccordionGroup
            {
                HeaderBtn = btn,
                BorderImg = border.GetComponent<Image>(),
                SummaryLabel = lbl,
                SummaryValue = val,
                Chevron = chev,
                BodyGo = bodyGo,
                BodyLayout = le,
                TargetHeight = bodyHeight,
                CurrentHeight = 0f,
                StageHighlight = stageHighlight
            };
        }

        public void ToggleAccordion(int idx)
        {
            if (_openAccordionIdx == idx) CloseAllAccordions();
            else
            {
                _openAccordionIdx = idx;
                _accordionBackdrop.SetActive(true);
                PracticeTelemetry.EnterScreen($"acc_{idx}");
                SoundManager.Play(SfxId.Switch, 0.65f);
                RefreshAccordionChrome();
                if (_yardStrip != null && idx >= 0 && idx < _accordions.Length)
                    _yardStrip.SetHighlightedStage(_accordions[idx].StageHighlight);
            }
        }

        public void CloseAllAccordions()
        {
            _openAccordionIdx = -1;
            if (_accordionBackdrop != null) _accordionBackdrop.SetActive(false);
            if (_game != null && _game.State.Outcome == Outcome.Playing && !IsAnyModalOpen())
                PracticeTelemetry.EnterScreen($"planning_m{_game.State.Month}");
            RefreshAccordionChrome();
            _yardStrip?.SetHighlightedStage(null);
        }

        void RefreshAccordionChrome()
        {
            for (int i = 0; i < _accordions.Length; i++)
            {
                var g = _accordions[i];
                if (g == null) continue;
                bool open = i == _openAccordionIdx;
                g.BorderImg.color = open ? UITheme.Gold : UITheme.BorderSubtle;
                g.Chevron.text = open ? "▲" : "▼";
            }
        }

        void SetEstFormulaOpen(bool open)
        {
            _estFormulaOpen = open;
            if (_estFormulaPopover != null) _estFormulaPopover.SetActive(open);
            if (_estFormulaBtnTxt != null) _estFormulaBtnTxt.text = T(open ? "acc_formula_est_hide" : "acc_formula_est");
        }

        GameObject _plan;
        readonly TextMeshProUGUI[] _planKeys = new TextMeshProUGUI[7];
        readonly TextMeshProUGUI[] _planValues = new TextMeshProUGUI[7];

        public static string DebtWarning(double debt)
        {
            string key = debt > Balance.DebtLimit ? "limit_over" : debt == Balance.DebtLimit ? "limit_equal" : "est_warn_debt";
            return F(key, FormatThresholdNumber(debt, Balance.DebtLimit));
        }

        public static string StressDebtWarning(double debt)
        {
            string key = debt > Balance.DebtLimit ? "stress_over"
                : Math.Abs(debt - Balance.DebtLimit) < 0.0001 ? "stress_equal"
                : "stress_near";
            return F(key, FormatThresholdNumber(debt, Balance.DebtLimit));
        }

        void BuildPlan(Transform parent)
        {
            _plan = UIFactory.Panel(parent, "CashPlan", UITheme.PanelBg, false);
            UIFactory.SetRect(_plan, Vector2.zero, Vector2.one, new Vector2(16, 14), new Vector2(-16, -48));
            for (int i = 0; i < _planValues.Length; i++)
            {
                var row = UIFactory.Panel(_plan.transform, "PlanRow", i == 4 ? UITheme.CardElevated : UITheme.CardBg, true);
                UIFactory.SetRect(row, new Vector2(0, 1 - (i + 1) / 7f), new Vector2(1, 1 - i / 7f), Vector2.zero, new Vector2(0, -7));
                var label = _planKeys[i] = UIFactory.Tmp(row.transform, "", 18, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
                var value = _planValues[i] = UIFactory.Tmp(row.transform, "", 24, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineRight, false);
                UIFactory.SetRect(label.gameObject, Vector2.zero, new Vector2(.55f, 1), new Vector2(16, 0), Vector2.zero);
                UIFactory.SetRect(value.gameObject, new Vector2(.55f, 0), Vector2.one, Vector2.zero, new Vector2(-16, 0));
                value.enableAutoSizing = label.enableAutoSizing = true;
                value.fontSizeMin = label.fontSizeMin = 15;
                value.fontSizeMax = 25;
                label.fontSizeMax = 19;
            }
        }

        void UpdatePlan(CostEstimate est, string debt, string stress)
        {
            bool show = _presenting || _lastReport == null;
            _plan.SetActive(show);
            _ldgHeader.text = show ? T("cash_plan") + " · " + T("unit_bil") : T("panel_ledger");
            _ldgSummary.transform.parent.gameObject.SetActive(!show);
            _ldgHistoryTitle.gameObject.SetActive(!show);
            _historyContent.parent.parent.gameObject.SetActive(!show);
            if (!show) return;
            void Row(int i, string key, string number, bool alert = false)
            {
                _planKeys[i].text = T(key);
                _planValues[i].text = number;
                _planValues[i].color = alert ? UITheme.CrimsonText : UITheme.TextPrimary;
                _planValues[i].transform.parent.GetComponent<Image>().color = alert ? UITheme.CrimsonBg :
                    i == 4 ? UITheme.EmeraldDark : UITheme.CardBg;
            }
            bool over = est.ProjectedDebt > Balance.DebtLimit;
            Row(0, "plan_cost", est.EstimatedOutflow.ToString("0.00", CultureInfo.InvariantCulture));
            Row(1, "cash", est.AvailableCash.ToString("0.00", CultureInfo.InvariantCulture));
            Row(2, "plan_debt", debt + " / 4.00", over);
            Row(3, "plan_stress", stress, est.StressLiquidityWarning);
            Row(4, over ? "plan_gap" : "plan_free", FormatThresholdNumber(Math.Abs(est.ProjectedDebt - Balance.DebtLimit), 0), over);
            Row(5, "plan_fresh", est.ProjectedQuality + "%");
            Row(6, "plan_risk", (est.EstimatedRisk * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%");
        }

        public void SetPresentation(bool enabled)
        {
            _presenting = enabled;
            _monthReport.Presenting = enabled;
            _mktPriceBasis.gameObject.SetActive(!enabled);
            _mktBorder.gameObject.SetActive(!enabled);
            _chartTitle.fontSize = enabled ? 19 : 15;
            _mktNews.fontSizeMax = enabled ? 22 : 17;
            _mktRisk.fontSizeMax = enabled ? 21 : 16;
            _mktPrice.fontSize = enabled ? 21 : 17;
            _mktPriceDelta.gameObject.SetActive(!enabled);
            _eventDesc.gameObject.SetActive(!enabled || _lastReport == null);
            _eventTitle.fontSize = enabled ? 19 : 15;
            _eventTitle.fontSizeMin = enabled ? 13f : 12f;
            _eventTitle.fontSizeMax = enabled ? 19f : 15f;
            _eventDesc.fontSizeMin = enabled ? 12f : 11f;
            _eventDesc.fontSizeMax = enabled ? 16f : 12f;
            UIFactory.SetRect(_eventTitle.gameObject, new Vector2(0, 0.55f), Vector2.one, new Vector2(12, 0), new Vector2(-12, -6));
            UIFactory.SetRect(_eventDesc.gameObject, Vector2.zero, new Vector2(1, 0.50f), new Vector2(12, 4), new Vector2(-12, 0));
            foreach (var group in _accordions)
            {
                group.SummaryLabel.fontSize = enabled ? 21 : 17;
                group.SummaryValue.fontSizeMax = enabled ? 22 : 17;
            }
            float planLabelSplit = enabled ? 0.35f : 0.55f;
            for (int i = 0; i < _planValues.Length; i++)
            {
                var label = _planKeys[i];
                var value = _planValues[i];
                UIFactory.SetRect(label.gameObject, Vector2.zero, new Vector2(planLabelSplit, 1), new Vector2(16, 0), Vector2.zero);
                UIFactory.SetRect(value.gameObject, new Vector2(planLabelSplit, 0), Vector2.one, Vector2.zero, new Vector2(-16, 0));
                label.fontSizeMin = enabled ? 13 : 15;
                label.fontSizeMax = enabled ? 18 : 19;
                value.fontSizeMin = enabled ? 25 : 15;
                value.fontSizeMax = enabled ? 32 : 25;
            }
            _closeBtnText.fontSize = enabled ? 24 : 20;
            _estText.fontSizeMax = enabled ? 20 : 15;
            _estWarnText.fontSizeMax = enabled ? 18 : 15;
            _btnEstFormula.gameObject.SetActive(!enabled);
            UIFactory.SetRect(_estText.gameObject, new Vector2(0, .56f), new Vector2(enabled ? 1 : .76f, 1), new Vector2(12, 2), new Vector2(-4, -4));
            UIFactory.SetRect(_decisionScrollRt.gameObject, Vector2.zero, Vector2.one, new Vector2(18, 162), new Vector2(-18, enabled ? -42 : -78));
            SetEstFormulaOpen(false);
            RefreshLocalization();
        }

        void BuildLedgerPanel(Transform parent)
        {
            var p = UIFactory.LedgerPanel(parent, "LedgerPanel", UITheme.PanelBg, recessed: false, raycastTarget: false);
            UIFactory.SetRect(p, new Vector2(0.715f, 0), new Vector2(1, 1), new Vector2(8, 0), Vector2.zero);

            _ldgHeader = UIFactory.Tmp(p.transform, "", 18, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_ldgHeader.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -38), new Vector2(-16, -10));

            BuildPlan(p.transform);
            var repBox = UIFactory.Panel(p.transform, "ReportBox", UITheme.CardBg, true);
            UIFactory.SetRect(repBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -246), new Vector2(-16, -40));

            _ldgSummary = UIFactory.Tmp(repBox.transform, "", 13, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
            _ldgSummary.lineSpacing = 3f;
            _ldgSummary.enableAutoSizing = true; _ldgSummary.fontSizeMin = 12; _ldgSummary.fontSizeMax = 17;
            UIFactory.SetRect(_ldgSummary.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 10), new Vector2(-14, -10));

            _ldgHistoryTitle = UIFactory.Tmp(p.transform, "", 13.5f, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_ldgHistoryTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(16, -278), new Vector2(-16, -252));

            var histCard = UIFactory.Panel(p.transform, "HistBox", UITheme.CardBg, true);
            UIFactory.SetRect(histCard, new Vector2(0, 0), new Vector2(1, 1), new Vector2(16, 12), new Vector2(-16, -284));
            var sr = UIFactory.ScrollArea(histCard.transform, "HistoryScroll", out _historyContent);
            UIFactory.SetRect(sr.gameObject, Vector2.zero, Vector2.one, new Vector2(10, 10), new Vector2(-10, -10));
        }

        void BuildStartOverlay(Transform parent)
        {
            _startOverlay = UIFactory.Panel(parent, "StartOverlay", new Color(0.03f, 0.08f, 0.07f, 1f), false, raycastTarget: true);
            UIFactory.Stretch(_startOverlay);
            UIFactory.EnsureOverlayGroup(_startOverlay);

            // Full-bleed Mekong orchard hero backdrop (non-interactive)
            var heroBg = UIAssets.CreateArtImage(_startOverlay.transform, "StartHeroBg", "start_hero_bg", false);
            heroBg.raycastTarget = false;
            UIFactory.Stretch(heroBg.gameObject);

            // Soft forest-emerald scrim so StartCard pops crisply while flanks reveal the painting
            var scrim = UIFactory.Panel(_startOverlay.transform, "HeroScrim", new Color(0.03f, 0.09f, 0.07f, 0.42f), false, raycastTarget: false);
            UIFactory.Stretch(scrim);

            // Subtle warm brass outer frame rim around StartCard (Tropical Export Ledger)
            var cardFrame = UIFactory.Panel(_startOverlay.transform, "StartCardRim", new Color(UITheme.BorderWarm.r, UITheme.BorderWarm.g, UITheme.BorderWarm.b, 0.85f), true, raycastTarget: false);
            UIFactory.SetRect(cardFrame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-423, -373), new Vector2(423, 373));

            var card = UIFactory.LedgerPanel(cardFrame.transform, "StartCard", UITheme.PanelBg, recessed: false, raycastTarget: false);
            UIFactory.SetRect(card, Vector2.zero, Vector2.one, new Vector2(3, 3), new Vector2(-3, -3));

            _startTitle = UIFactory.Tmp(card.transform, "", 31, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_startTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -64), new Vector2(-24, -18));
            _startSub = UIFactory.Tmp(card.transform, "", 17, FontStyles.Normal, UITheme.StartGoalText, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_startSub.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -92), new Vector2(-24, -66));

            // Illustrated strip of 6 stage thumbnails on Start Screen
            string[] stageArt = { "stage_1_orchard", "stage_2_packing", "stage_3_transport", "stage_4_customs", "stage_5_payment", "stage_6_results" };
            var thumbRow = new GameObject("StartThumbStrip", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            thumbRow.transform.SetParent(card.transform, false);
            UIFactory.SetRect(thumbRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -166), new Vector2(-36, -98));
            var thl = thumbRow.GetComponent<HorizontalLayoutGroup>();
            thl.spacing = 6; thl.childControlWidth = true; thl.childControlHeight = true; thl.childForceExpandWidth = true; thl.childForceExpandHeight = true;
            for (int i = 0; i < stageArt.Length; i++)
            {
                var fr = UIFactory.Panel(thumbRow.transform, $"Thumb_{i + 1}", UITheme.BorderSubtle, true);
                var img = UIAssets.CreateArtImage(fr.transform, "Img", stageArt[i], true);
                UIFactory.SetRect(img.gameObject, Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
            }

            var goalBox = UIFactory.Panel(card.transform, "GoalBox", UITheme.CardElevated, true);
            UIFactory.SetRect(goalBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -220), new Vector2(-36, -174));
            _startGoal = UIFactory.Tmp(goalBox.transform, "", 16, FontStyles.Normal, UITheme.StartGoalText, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_startGoal.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 4), new Vector2(-14, -4));

            var modeRow = new GameObject("ModeRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            modeRow.transform.SetParent(card.transform, false);
            UIFactory.SetRect(modeRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -272), new Vector2(-36, -228));
            var mhl = modeRow.GetComponent<HorizontalLayoutGroup>();
            mhl.spacing = 10; mhl.childControlWidth = true; mhl.childControlHeight = true;
            mhl.childForceExpandWidth = true; mhl.childForceExpandHeight = true;
            _btnPractice = UIFactory.Button(modeRow.transform, "BtnPractice", "", UITheme.PracticeTeal, UITheme.TextPrimary, 14, () => { _isGradedMode = false; RefreshModeButtons(); });
            _practiceTxt = _btnPractice.GetComponentInChildren<TextMeshProUGUI>();
            var gradedWrap = UIFactory.Panel(modeRow.transform, "GradedWrap", UITheme.BorderSubtle, true);
            _gradedBorder = gradedWrap.GetComponent<Image>();
            _btnGraded = UIFactory.Button(gradedWrap.transform, "BtnGraded", "", UITheme.CardBg, UITheme.TextMuted, 14, () => { _isGradedMode = true; RefreshModeButtons(); });
            UIFactory.SetRect(_btnGraded.gameObject, Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
            _gradedTxt = _btnGraded.GetComponentInChildren<TextMeshProUGUI>();

            _modeDescText = UIFactory.Tmp(card.transform, "", 15, FontStyles.Italic, UITheme.Cyan, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_modeDescText.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -298), new Vector2(-36, -276));

            _idLabel = UIFactory.Tmp(card.transform, "", 17, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_idLabel.gameObject, new Vector2(0, 1), new Vector2(0.55f, 1), new Vector2(36, -330), new Vector2(0, -304));
            _idRuleHint = UIFactory.Tmp(card.transform, "", 14, FontStyles.Italic, UITheme.TextMuted, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_idRuleHint.gameObject, new Vector2(0.55f, 1), new Vector2(1, 1), new Vector2(0, -330), new Vector2(-36, -304));
            _idInput = UIFactory.Input(card.transform, "IdInput", "SV001");
            _idInput.characterLimit = TokenValidation.MaxStudentIdLength;
            _idInput.onValidateInput += ValidateAsciiAlnum;
            UIFactory.SetRect(_idInput.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -378), new Vector2(-36, -332));

            _seedLabel = UIFactory.Tmp(card.transform, "", 17, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_seedLabel.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -412), new Vector2(-36, -386));
            _seedInput = UIFactory.Input(card.transform, "SeedInput", "2026");
            _seedInput.characterLimit = TokenValidation.MaxSeedLength;
            _seedInput.onValidateInput += ValidateAsciiAlnum;
            UIFactory.SetRect(_seedInput.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -460), new Vector2(-170, -414));
            var randBtn = UIFactory.Button(card.transform, "BtnRandomSeed", "", UITheme.CardElevated, UITheme.GoldDark, 14, () =>
            {
                _seedInput.text = UnityEngine.Random.Range(1000, 99999).ToString(CultureInfo.InvariantCulture);
            });
            _randBtnText = randBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(randBtn.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-160, -460), new Vector2(-36, -414));

            _seedHint = UIFactory.Tmp(card.transform, "", 15, FontStyles.Italic, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_seedHint.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -498), new Vector2(-36, -466));
            _startErrorText = UIFactory.Tmp(card.transform, "", 13, FontStyles.Bold, UITheme.CrimsonText, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_startErrorText.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -534), new Vector2(-36, -500));

            var helpBtn = UIFactory.Button(card.transform, "BtnStartHelp", "", UITheme.CardElevated, UITheme.TextPrimary, 16, () => _helpPopup.ShowOnboarding());
            _startHelpTxt = helpBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(helpBtn.gameObject, new Vector2(0, 0), new Vector2(0.30f, 0), new Vector2(36, 26), new Vector2(-6, 80));

            #if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            _startQuit = QuitButton(card.transform, "BtnStartQuit");
            if (_startQuit != null)
                UIFactory.SetRect(_startQuit.gameObject, Vector2.zero, new Vector2(1, 0), new Vector2(36, 96), new Vector2(-36, 146));
            #endif
            _btnStart = UIFactory.Button(card.transform, "BtnStart", "", UITheme.Gold, UITheme.TextDark, 20, OnStartGame);
            _startBtnText = _btnStart.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_btnStart.gameObject, new Vector2(0.30f, 0), new Vector2(1, 0), new Vector2(6, 26), new Vector2(-36, 80));
            UIJuice.ApplyCtaShiny(_btnStart.gameObject, active: true, addShadow: true);
        }

        char ValidateAsciiAlnum(string text, int charIndex, char addedChar)
        {
            bool ok = (addedChar >= '0' && addedChar <= '9') || (addedChar >= 'A' && addedChar <= 'Z') || (addedChar >= 'a' && addedChar <= 'z');
            if (!ok)
            {
                _startErrorKey = "id_char_blocked";
                _blockedCharFlashTimer = 2f;
                if (_startErrorText != null) _startErrorText.text = T("id_char_blocked");
                SoundManager.Play(SfxId.Warn, 0.55f);
            }
            return ok ? addedChar : '\0';
        }

        void RefreshModeButtons()
        {
            if (_btnPractice == null || _btnGraded == null) return;
            _btnPractice.GetComponent<Image>().color = !_isGradedMode ? UITheme.PracticeTeal : UITheme.CardBg;
            _practiceTxt.color = !_isGradedMode ? Color.white : UITheme.TextMuted;
            _btnGraded.GetComponent<Image>().color = _isGradedMode ? UITheme.EmeraldDark : UITheme.CardBg;
            _gradedTxt.color = _isGradedMode ? UITheme.TextPrimary : UITheme.TextMuted;
            if (_gradedBorder != null) _gradedBorder.color = _isGradedMode ? UITheme.Gold : UITheme.BorderSubtle;
            if (_modeDescText != null)
                _modeDescText.text = T(_isGradedMode ? "start_mode_desc_graded" : "start_mode_desc_practice");
        }

        void ShowStartScreen()
        {
            PracticeTelemetry.Flush();
            _game = null;
            _lastReport = null;
            _lastPreEstimate = null;
            _isSubmitting = false;
            _d = new Decision();
            _cashHistory.Clear();
            _profitHistory.Clear();
            _prevCash = _prevDebt = _prevRec = _prevProfit = double.NaN;
            ClearHistoryRows();
            CloseAllAccordions();
            SetEstFormulaOpen(false);
            HideTooltip();
            if (_utilitiesPopup != null) _utilitiesPopup.SetActive(false);
            _monthReport?.Hide();
            _endGame?.Hide();
            _riskConfirm?.Cancel();
            _startOverlay.SetActive(true);
            Focus(_btnStart);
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

            // Tự mở HelpPopup đúng 1 lần sau khi bấm Bắt đầu lần đầu (có checkbox Không tự hiện lại)
            if (!UIAssets.HelpSeenOnce && !UIAssets.HelpDontShowAgain)
            {
                UIAssets.HelpSeenOnce = true;
                _helpPopup.ShowOnboarding();
            }
        }

        public void StartSession(string studentId, string seed, bool gradedMode)
        {
            _isGradedMode = gradedMode;
            _isSubmitting = false;
            _game = new GameSession(studentId, seed);
            PracticeTelemetry.BeginSession(gradedMode, Current);
            _lastReport = null;
            _lastPreEstimate = null;
            _d = new Decision { Containers = 3, LinkedShare = 0.5f, RoadShare = 0.5f };
            _cashHistory.Clear();
            _profitHistory.Clear();
            _cashHistory.Add((float)_game.State.Cash);
            _profitHistory.Add(0f);
            _prevCash = _prevDebt = _prevRec = _prevProfit = double.NaN;
            _t1Dismissed = false;
            _t1DidCont = false;
            _t1DidSourceRoute = false;

            _linkedSlider.SetValueWithoutNotify(5);
            _roadSlider.SetValueWithoutNotify(5);
            CloseAllAccordions();
            SetEstFormulaOpen(false);
            HideTooltip();

            _startOverlay.SetActive(false);
            _dashboardRoot.SetActive(true);
            Focus(_accordions[0].HeaderBtn);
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

            CloseAllAccordions();
            HideTooltip();
            if (_utilitiesPopup != null) _utilitiesPopup.SetActive(false);
            _isSubmitting = true;
            _btnCloseMonth.interactable = false;

            var est = _game.EstimateCosts(_d);
            if (est.StressLiquidityWarning)
            {
                _riskConfirm.Show(
                    est.ProjectedDebt, est.StressPeakDebt,
                    onConfirm: ExecuteCloseMonth,
                    onCancel: () =>
                    {
                        _isSubmitting = false;
                        if (_game != null && _game.State.Outcome == Outcome.Playing)
                        {
                        _btnCloseMonth.interactable = true;
                        Focus(_btnCloseMonth);
                    }
                    });
                return;
            }

            ExecuteCloseMonth();
        }

        void ExecuteCloseMonth()
        {
            if (_game == null || _game.State.Outcome != Outcome.Playing) { _isSubmitting = false; return; }
            var closedDecision = _d.Clone();
            _lastPreEstimate = _game.EstimateCosts(_d);

            // Call _game.Play(_d) EXACTLY ONCE BEFORE animation while double-submit lock is held
            PracticeTelemetry.RecordMonthClosed(_game.State.Month);
            _lastReport = _game.Play(_d);
            _d.BuyColdStorage = false;
            _d.ExpandPlant = false;

            _cashHistory.Add((float)_lastReport.CashAfter);
            _profitHistory.Add((float)_lastReport.TotalProfitAfter);
            _d.Containers = Mathf.Min(_d.Containers, _game.State.MaxContainers);

            if (_yardStrip != null && !UIAssets.ReducedMotion)
            {
                // Hoãn RefreshHistoryAndChart sang sau dispatch để không lộ HUD Tháng 2 giữa hoạt cảnh xuất bãi Tháng 1
                _decisionScrollRt.GetComponent<CanvasGroup>().interactable = false;
                _yardStrip.PlayDispatchAnimation(_lastReport, closedDecision, () =>
                {
                    _decisionScrollRt.GetComponent<CanvasGroup>().interactable = true;
                    RefreshHistoryAndChart();
                    _monthReport.Show(_lastReport, closedDecision, _lastPreEstimate, isReviewMode: false, onContinue: OnAfterMonthReport);
                });
            }
            else
            {
                RefreshHistoryAndChart();
                _monthReport.Show(_lastReport, closedDecision, _lastPreEstimate, isReviewMode: false, onContinue: OnAfterMonthReport);
            }
        }

        void OnAfterMonthReport()
        {
            _isSubmitting = false;
            if (_game == null) return;
            if (_game.State.Outcome != Outcome.Playing)
            {
                PracticeTelemetry.RecordSessionEnd(_game);
                _endGame.Show(_game, _isGradedMode, ShowStartScreen, OpenMonthReviewFromEnd);
                return;
            }
            PracticeTelemetry.EnterScreen($"planning_m{_game.State.Month}");
            RefreshDashboard();
        }

        void OpenMonthReviewFromEnd(int monthIndex)
        {
            if (_game == null) return;
            var reps = _game.Reports;
            var hist = _game.GetHistoryCopy();
            if (monthIndex < 0 || monthIndex >= reps.Count) return;
            var dec = monthIndex < hist.Count ? hist[monthIndex] : new Decision();
            _monthReport.Show(reps[monthIndex], dec, null, isReviewMode: true, onContinue: null);
        }

        public static string FormatThresholdNumber(double val, double threshold)
        {
            string fmt = Math.Abs(val - threshold) < 0.01 ? "0.0000" : "0.00";
            return val.ToString(fmt, CultureInfo.InvariantCulture);
        }

        void RefreshLocalization()
        {
            RefreshMenu();
            _startTitle.text = T("game_title");
            _startSub.text = T("game_subtitle");
            _startGoal.text = T("goal");
            _practiceTxt.text = T("practice");
            _gradedTxt.text = T("graded");
            _startHelpTxt.text = T("help");
            _idLabel.text = T("student_id");
            if (_idRuleHint != null) _idRuleHint.text = T("id_rule_hint");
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
            RefreshUtilitiesText();

            _mktHeader.text = T("panel_market");
            _mktPriceBasis.text = T("price_basis");
            _chartTitle.text = T("chart_title");
            _chartEmpty.text = T("chart_empty");

            _decHeader.text = T("panel_decisions");
            _accordions[0].SummaryLabel.text = T("acc_cont");
            _accordions[1].SummaryLabel.text = T("acc_source");
            _accordions[2].SummaryLabel.text = T("acc_route");
            _accordions[3].SummaryLabel.text = T("acc_test");
            _accordions[4].SummaryLabel.text = T("acc_pay");
            _accordions[5].SummaryLabel.text = T("acc_capex");

            _linkedHint.text = T("lesson_source");
            _roadHint.text = T("lesson_route");
            _txtTestFarm.text = T("test_farm");
            _txtTestPack.text = T("test_pack");
            _txtTestHint.text = T("lesson_test");
            _txtPayNow.text = T("pay_now");
            _txtPayConsign.text = T("pay_consign");
            _forcedConsignTxt.text = T("forced_consign");
            _txtPayHint.text = T("lesson_pay");
            _txtCold.text = T("cold");
            _txtExpand.text = T("expand");
            _estFormulaBtnTxt.text = T(_estFormulaOpen ? "acc_formula_est_hide" : "acc_formula_est");

            _ldgHeader.text = T("panel_ledger");
            _ldgHistoryTitle.text = T("history_title");

            for (int i = 0; i < _langButtons.Count; i++)
            {
                bool active = (int)Current == i;
                _langButtons[i].GetComponent<Image>().color = active ? UITheme.EmeraldDark : UITheme.CardBg;
                _langButtons[i].GetComponentInChildren<TextMeshProUGUI>().color = active ? UITheme.TextDark : UITheme.TextPrimary;
            }

            if (IsTooltipOpen && !string.IsNullOrEmpty(_activeTipKey))
                _tooltipText.text = T(_activeTipKey);

            _yardStrip?.RefreshLocalization();
            RefreshChecklist();
            if (_game != null && (_yardStrip == null || !_yardStrip.IsAnimating)) RefreshHistoryAndChart();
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
            _kpiDebtVal.text = F("debt_limit_fmt", s.Debt);
            if (Math.Abs(s.Debt - Balance.DebtLimit) < 0.01)
                _kpiDebtVal.text = $"{debtFmt} / {Balance.DebtLimit.ToString("0.00", ic)} {T("unit_bil")}";
            _kpiDebtVal.color = s.Debt > Balance.DebtLimit * 0.70 ? UITheme.CrimsonText : s.Debt > Balance.DebtLimit * 0.375 ? UITheme.Amber : UITheme.TextPrimary;
            _kpiRecVal.text = $"{s.Receivables.ToString("0.00", ic)} {T("unit_bil")}";
            double profitThreshold = Math.Abs(s.Profit - Balance.RankSProfit) < 0.01 ? Balance.RankSProfit
                : Math.Abs(s.Profit - Balance.RankAProfit) < 0.01 ? Balance.RankAProfit
                : Balance.WinProfitThreshold;
            string profitRaw = FormatThresholdNumber(s.Profit, profitThreshold);
            _kpiProfitVal.text = $"{(s.Profit > 0 ? "+" : "")}{profitRaw} {T("unit_bil")}";
            _kpiProfitVal.color = s.Profit >= Balance.WinProfitThreshold ? UITheme.Emerald : s.Profit >= 0 ? UITheme.GoldDark : UITheme.CrimsonText;

            if (!double.IsNaN(_prevCash) && Math.Abs(s.Cash - _prevCash) > 0.001) _pulseCash?.Pulse();
            if (!double.IsNaN(_prevDebt) && Math.Abs(s.Debt - _prevDebt) > 0.001) _pulseDebt?.Pulse();
            if (!double.IsNaN(_prevRec) && Math.Abs(s.Receivables - _prevRec) > 0.001) _pulseRec?.Pulse();
            if (!double.IsNaN(_prevProfit) && Math.Abs(s.Profit - _prevProfit) > 0.001) _pulseProfit?.Pulse();
            _prevCash = s.Cash; _prevDebt = s.Debt; _prevRec = s.Receivables; _prevProfit = s.Profit;

            SetMeter(_lblCompliance, _barCompliance, _smoothCompliance, T("compliance"), s.Compliance, s.Compliance < Balance.RedLaneCompliance ? UITheme.Crimson : s.Compliance < Balance.RankSCompliance ? UITheme.Amber : UITheme.Emerald);
            SetMeter(_lblQuality, _barQuality, _smoothQuality, T("quality"), s.Quality, s.Quality < Balance.FreshnessTrustThreshold ? UITheme.Crimson : s.Quality < Balance.ReferenceFreshness ? UITheme.Amber : UITheme.Cyan, suffix: "%");
            SetMeter(_lblFarmer, _barFarmer, _smoothFarmer, T("farmer_trust"), s.FarmerTrust, s.FarmerTrust < Balance.FarmerTrustLowThreshold ? UITheme.Amber : UITheme.Emerald);
            SetMeter(_lblBuyer, _barBuyer, _smoothBuyer, T("buyer_trust"), s.BuyerTrust, s.BuyerTrust < Balance.BuyerTrustForcedConsign ? UITheme.Crimson : s.BuyerTrust < Balance.BuyerTrustConsignPenalty ? UITheme.Amber : UITheme.Emerald);

            _badgeRedLane.SetActive(s.Compliance < Balance.RedLaneCompliance);

            var m = Balance.Calendar[Mathf.Clamp(s.Month - 1, 0, Balance.Months - 1)];
            _mktNews.text = T("news_m" + s.Month);
            _mktPrice.text = $"{T("price")}: {m.Buy.ToString("0.00", ic)} → {m.Sell.ToString("0.00", ic)} {T("unit_bil")}";
            if (_mktPriceDelta != null)
            {
                if (s.Month <= 1)
                {
                    _mktPriceDelta.text = T("price_delta_na");
                    _mktPriceDelta.color = UITheme.TextMuted;
                }
                else
                {
                    var prevM = Balance.Calendar[s.Month - 2];
                    double sellPct = (m.Sell - prevM.Sell) / prevM.Sell;
                    _mktPriceDelta.text = sellPct.ToString("+0%;-0%;0%", ic);
                    _mktPriceDelta.color = sellPct >= 0 ? UITheme.Emerald : UITheme.CrimsonText;
                }
            }
            int borderWait = m.BorderDays + (s.Compliance < Balance.RedLaneCompliance ? 4 : 0);
            _mktBorder.text = F("border_est_detail", borderWait);

            if (_lastReport != null && !string.IsNullOrEmpty(_lastReport.EventKey))
            {
                _eventCard.GetComponent<Image>().color = UITheme.CardElevated;
                _eventTitle.color = UITheme.Amber;
                _eventTitle.text = "● " + F("prev_event_title", _lastReport.Month) + ": " + T(_lastReport.EventKey);
                _eventDesc.text = T("ev_desc_" + _lastReport.EventKey);
            }
            else if (_lastReport != null)
            {
                _eventCard.GetComponent<Image>().color = UITheme.CardBg;
                _eventTitle.color = UITheme.Emerald;
                _eventTitle.text = "● " + F("prev_event_title", _lastReport.Month) + ": " + T("no_event");
                _eventDesc.text = "";
            }
            else
            {
                _eventCard.GetComponent<Image>().color = UITheme.CardBg;
                _eventTitle.color = UITheme.TextMuted;
                _eventTitle.text = T("goal_short_title");
                _eventDesc.text = T("goal_compact");
            }
            _eventDesc.gameObject.SetActive(!_presenting || _lastReport == null);

            string predictKey = s.Month == 1 ? "predict_t1" : s.Month == 5 ? "predict_t5" : s.Month == 12 ? "predict_t12" : null;
            _predictBox.SetActive(!_presenting && predictKey != null);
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
            if (_lastReport != null)
            {
                var b = _lastReport.Breakdown ?? new MonthBreakdownSnapshot(new MonthBreakdown());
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
                    $"{F("ledger_cost_detail", b.GoodsCost, b.TransportCost + b.TestCost, b.FixedCost + _lastReport.Interest)}\n" +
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
                row.AddComponent<LayoutElement>().minHeight = 46f;

                string ev = string.IsNullOrEmpty(rep.EventKey) ? "" : " · " + T(rep.EventKey);
                var lbl = UIFactory.Tmp(row.transform,
                    F("history_row", rep.Month, rep.Accepted, rep.Profit, rep.CashAfter) + ev,
                    11.5f, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
                lbl.enableAutoSizing = true; lbl.fontSizeMin = 9f; lbl.fontSizeMax = 11.5f;
                UIFactory.SetRect(lbl.gameObject, new Vector2(0, 0), new Vector2(0.71f, 1), new Vector2(10, 4), new Vector2(-4, -4));

                var reviewBtn = UIFactory.Button(row.transform, "BtnReview_M" + rep.Month, F("report_history", rep.Month), UITheme.CardBg, UITheme.GoldDark, 10.5f,
                    () => _monthReport.Show(rep, dec, null, isReviewMode: true, onContinue: null));
                UIFactory.SetRect(reviewBtn.gameObject, new Vector2(0.71f, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -20), new Vector2(-6, 20));
                _historyRows.Add(row);
            }
        }

        void ClearHistoryRows()
        {
            for (int i = 0; i < _historyRows.Count; i++)
                if (_historyRows[i] != null) Destroy(_historyRows[i]);
            _historyRows.Clear();
        }

        // Cập nhật dự toán, nhãn tóm tắt 6 accordion & đồng bộ trực tiếp sang YardStripView (0 đụng Sparkline/History)
        void OnDestroy()
        {
            PracticeTelemetry.Flush();
        }

        public void RefreshForecastOnly()
        {
            if (_game == null) return;
            var s = _game.State;
            var est = _game.EstimateCosts(_d);

            SetMeter(_lblLoad, _barLoad, _smoothLoad, T("load_plan"), est.PlannedLoadPercent,
                est.OverloadWarning ? UITheme.CrimsonText : UITheme.Cyan, 130f, "%");
            int previousLoad = _lastReport != null ? _lastReport.Breakdown.LoadAfter : 0;
            _lblLoad.text += $" · {T("load_prev")} " + (_lastReport != null ? previousLoad.ToString(CultureInfo.InvariantCulture) + "%" : "—");
            _badgeOverload.SetActive(est.OverloadWarning);
            _contValText.text = _d.Containers.ToString(CultureInfo.InvariantCulture);
            _contCapText.text = F("containers_cap", s.Capacity, s.MaxContainers) + " · " + F("planned_load", est.PlannedLoadPercent);

            for (int q = 0; q < _quickContBtns.Length; q++)
            {
                bool allowed = q <= s.MaxContainers;
                _quickContBtns[q].interactable = allowed;
                bool active = q == _d.Containers;
                _quickContBtns[q].GetComponent<Image>().color = !allowed ? UITheme.BgDeep : (active ? UITheme.EmeraldDark : UITheme.CardElevated);
                _quickContBtns[q].GetComponentInChildren<TextMeshProUGUI>().color = !allowed ? UITheme.TextMuted : (active ? UITheme.TextDark : UITheme.TextPrimary);
            }

            int lnkPct = Mathf.RoundToInt(ReplayCodec.Snap(_d.LinkedShare) * 100f);
            _linkedLeft.text = F("linked_share", lnkPct);
            _linkedRight.text = F("spot_share", 100 - lnkPct);

            int rdPct = Mathf.RoundToInt(ReplayCodec.Snap(_d.RoadShare) * 100f);
            _roadLeft.text = F("road_share", rdPct);
            _roadRight.text = F("sea_share", 100 - rdPct);

            StyleToggle(_btnTestFarm, _d.Testing == TestTiming.AtFarm);
            StyleToggle(_btnTestPack, _d.Testing == TestTiming.AfterPacking);

            bool forcedConsign = s.BuyerTrust < Balance.BuyerTrustForcedConsign;
            _forcedConsignTxt.text = T("lock_forced_pay");
            _forcedConsignTxt.gameObject.SetActive(forcedConsign);
            _btnPayNow.interactable = !forcedConsign;
            if (_payNowLockIcon != null) _payNowLockIcon.gameObject.SetActive(forcedConsign);
            UIJuice.ApplyLockedTone(_btnPayNow.gameObject, forcedConsign);
            var effectivePay = forcedConsign ? Payment.Consignment : _d.Payment;
            StyleToggle(_btnPayNow, effectivePay == Payment.Upfront);
            StyleToggle(_btnPayConsign, effectivePay == Payment.Consignment);

            // Democracy 4 visual lock reasons inside dropdowns
            if (_contLockTxt != null)
            {
                bool atMax = _d.Containers >= s.MaxContainers;
                _contLockTxt.gameObject.SetActive(atMax);
                if (atMax) _contLockTxt.text = F("lock_max_cont", s.MaxContainers);
            }
            if (_capexLockTxt != null)
            {
                string lockReason = (!s.CanInvestColdStorage && !s.CanInvestExpandPlant)
                    ? (s.IsColdStorageReady && s.Capacity > Balance.BaseCapacity ? T("lock_capex_ready")
                        : (s.ColdStorageReadyMonth > 0 || s.ExpandReadyMonth > 0) ? F("lock_capex_building", Mathf.Max(s.ColdStorageReadyMonth, s.ExpandReadyMonth))
                        : T("lock_capex_late"))
                    : null;
                _capexLockTxt.gameObject.SetActive(!string.IsNullOrEmpty(lockReason));
                if (!string.IsNullOrEmpty(lockReason)) _capexLockTxt.text = lockReason;
            }
            RefreshChecklist();

            UpdateInvestCard(_btnCold, _txtCold, _txtColdStatus, s.IsColdStorageReady, s.ColdStorageReadyMonth, s.CanInvestColdStorage, _d.BuyColdStorage);
            UpdateInvestCard(_btnExpand, _txtExpand, _txtExpandStatus, s.Capacity > Balance.BaseCapacity, s.ExpandReadyMonth, s.CanInvestExpandPlant, _d.ExpandPlant);

            // Sync 6 Accordion summary values
            _accordions[0].SummaryValue.text = $"{_d.Containers} / {s.MaxContainers} · {est.PlannedLoadPercent}%";
            _accordions[1].SummaryValue.text = F("linked_share", lnkPct);
            _accordions[2].SummaryValue.text = F("ui_route_summary_fmt", rdPct, 100 - rdPct);
            _accordions[3].SummaryValue.text = T(_d.Testing == TestTiming.AtFarm ? "ui_test_farm_short" : "ui_test_pack_short");
            _accordions[4].SummaryValue.text = forcedConsign
                ? T("forced_lock_short")
                : T(effectivePay == Payment.Upfront ? "ui_pay_now_short" : "ui_pay_consign_short");
            bool pickCold = _d.BuyColdStorage && s.CanInvestColdStorage;
            bool pickExp = _d.ExpandPlant && s.CanInvestExpandPlant;
            _accordions[5].SummaryValue.text = pickCold && pickExp ? T("acc_capex_both")
                : pickCold ? T("acc_capex_cold")
                : pickExp ? T("acc_capex_expand")
                : T("acc_capex_none");

            // Market effective risk uses est.EstimatedRisk!
            _mktRisk.text = F("effective_risk", est.EstimatedRisk * 100.0);

            string beText = est.BreakEvenLots >= 0 ? F("break_even_lots", est.BreakEvenLots) : T("est_break_even_none");
            string projDebtFmt = FormatThresholdNumber(est.ProjectedDebt, Balance.DebtLimit);
            string stressDebtFmt = FormatThresholdNumber(est.StressPeakDebt, Balance.DebtLimit);
            _estText.text = F("est_outflow", est.EstimatedOutflow, est.AvailableCash)
                + $" · {T("debt")}: {projDebtFmt} {T("unit_bil")}"
                + " · " + F("quality_est", est.ProjectedQuality)
                + " · " + beText;

            var m = Balance.Calendar[Mathf.Clamp(s.Month - 1, 0, Balance.Months - 1)];
            int nPlan = Mathf.Clamp(_d.Containers, 0, s.MaxContainers);
            double lnkFrac = ReplayCodec.Snap(_d.LinkedShare);
            double rdFrac = ReplayCodec.Snap(_d.RoadShare);
            double unitBuyEst = m.Buy * (0.98 + 0.04 * lnkFrac);
            double unitFrtEst = rdFrac * Balance.RoadCost + (1.0 - rdFrac) * Balance.SeaCost;
            double unitTestEst = _d.Testing == TestTiming.AtFarm ? Balance.FarmTest : Balance.PackTest;
            double fixedEst = s.Capacity > Balance.BaseCapacity ? Balance.FixedCostExpanded : Balance.FixedCost;
            double intEst = s.Debt * Balance.Interest;
            double capexEst = (pickCold ? Balance.ColdCost : 0.0) + (pickExp ? Balance.ExpandCost : 0.0);
            _estFormulaDetailTxt.text =
                F("mr_est_formula_fmt", nPlan, unitBuyEst, unitFrtEst, unitTestEst, fixedEst, intEst, capexEst, est.EstimatedOutflow, T("unit_bil")) + "\n" +
                $"{F("effective_risk", est.EstimatedRisk * 100.0)} · {F("border_est_detail", m.BorderDays + (s.Compliance < Balance.RedLaneCompliance ? 4 : 0))}\n" +
                $"{T("debt")}: {F("debt_limit_fmt", est.ProjectedDebt)} · {F("quality_est", est.ProjectedQuality)}";

            var warns = new List<string>();
            if (est.LiquidityWarning)
                warns.Add(DebtWarning(est.ProjectedDebt));
            if (est.StressLiquidityWarning)
                warns.Add(StressDebtWarning(est.StressPeakDebt));
            if (est.OverloadWarning)
                warns.Add(T("est_warn_load"));
            if (_presenting)
            {
                _estText.text = $"{T("plan_cost")} {est.EstimatedOutflow.ToString("0.00", CultureInfo.InvariantCulture)} · {T("plan_debt")} {projDebtFmt} / 4.00 {T("unit_bil")}";
                if (est.OverloadWarning) warns[warns.Count - 1] = T("overload_badge");
            }
            _estWarnText.color = (est.StressLiquidityWarning || est.LiquidityWarning) ? UITheme.CrimsonText : UITheme.Amber;
            _estWarnText.text = string.Join(" | ", warns);
            UpdatePlan(est, projDebtFmt, stressDebtFmt);

            bool canClose = !_isSubmitting && s.Outcome == Outcome.Playing;
            _closeBtnText.text = F("close_month", s.Month);
            _btnCloseMonth.interactable = canClose;
            UIJuice.ApplyCtaShiny(_btnCloseMonth.gameObject, canClose, addShadow: true);

            // Shake debt KPI & play warn sound once when transitioning into danger thresholds
            bool nowRed = s.Compliance < Balance.RedLaneCompliance;
            if ((est.LiquidityWarning && !_prevWarnDebt) || (est.OverloadWarning && !_prevWarnLoad) || (nowRed && !_prevRedLane))
            {
                UIJuice.ShakeHorizontal(_kpiDebtVal.transform, 4f, 0.25f);
                SoundManager.Play(SfxId.Warn, 0.65f);
            }
            _prevWarnDebt = est.LiquidityWarning;
            _prevWarnLoad = est.OverloadWarning;
            _prevRedLane = nowRed;

            // Synchronize to the 7-stage illustrated yard WITHOUT leaking last month's weather/event alerts during planning
            _yardStrip?.SyncState(s, _d, est, null);
        }

        // WCAG AA: TextPrimary trên EmeraldDark = 4.95:1, TextDark trên Gold = 10.34:1
        static void UpdateInvestCard(Button btn, TextMeshProUGUI title, TextMeshProUGUI status, bool isReady, int readyMonth, bool canInvest, bool selected)
        {
            btn.interactable = canInvest;
            UIJuice.ApplyLockedTone(btn.gameObject, !canInvest && !isReady && readyMonth == 0);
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
            btn.GetComponentInChildren<TextMeshProUGUI>().color = active ? UITheme.TextPrimary : UITheme.TextMuted;
        }

        static void SetMeter(TextMeshProUGUI lbl, Image fill, SmoothBar smooth, string title, int val, Color col, float maxVal = 100f, string suffix = "")
        {
            lbl.text = $"{title}: {val}{suffix}";
            fill.color = col;
            smooth.SetTarget(Mathf.Clamp01(val / maxVal));
        }

        static Button CreateInvestButton(Transform parent, string name, out TextMeshProUGUI title, out TextMeshProUGUI status, Action onClick)
        {
            var go = UIFactory.Panel(parent, name, UITheme.CardBg, true, raycastTarget: true);
            var btn = go.AddComponent<Button>();
            btn.colors = UIFactory.DefaultColorBlock();
            btn.onClick.AddListener(() => { SoundManager.Play(SfxId.Click, 0.75f); onClick?.Invoke(); });
            title = UIFactory.Tmp(go.transform, "", 12, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
            UIFactory.SetRect(title.gameObject, new Vector2(0, 0.42f), new Vector2(1, 1), new Vector2(10, 0), new Vector2(-10, -6));
            status = UIFactory.Tmp(go.transform, "", 11.5f, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.BottomLeft, false);
            UIFactory.SetRect(status.gameObject, new Vector2(0, 0), new Vector2(1, 0.45f), new Vector2(10, 6), new Vector2(-10, 0));
            return btn;
        }

        void RefreshChecklist()
        {
            if (_t1ChecklistBar == null) return;
            bool show = !_presenting && _game != null && _game.State.Month == 1 && !_t1Dismissed;
            _t1ChecklistBar.SetActive(show);
            if (_decisionScrollRt != null)
                _decisionScrollRt.offsetMax = new Vector2(-18, show ? -78 : -40);
            if (!show) return;
            _t1ChkTitle.text = T("t1_chk_title");
            _t1Chk1.text = (_t1DidCont ? "✓ " : "· ") + T("t1_chk_1");
            _t1Chk1.color = _t1DidCont ? UITheme.Emerald : UITheme.TextPrimary;
            _t1Chk2.text = (_t1DidSourceRoute ? "✓ " : "· ") + T("t1_chk_2");
            _t1Chk2.color = _t1DidSourceRoute ? UITheme.Emerald : UITheme.TextPrimary;
            bool readyToClose = _t1DidCont && _t1DidSourceRoute;
            _t1Chk3.text = (readyToClose ? "→ " : "· ") + T("t1_chk_3");
            _t1Chk3.color = readyToClose ? UITheme.GoldDark : UITheme.TextMuted;
        }

        void CreateKpiCard(Transform parent, Color accent, string tipKey, int helpCardIdx, string glossaryKey, out TextMeshProUGUI lbl, out TextMeshProUGUI val, out ValuePulse pulse)
        {
            var card = UIFactory.Panel(parent, "KPI", UITheme.CardBg, true);
            var strip = UIFactory.Panel(card.transform, "Accent", accent, false);
            UIFactory.SetRect(strip, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 4), new Vector2(5, -4));
            lbl = UIFactory.Tmp(card.transform, "", 13f, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(lbl.gameObject, new Vector2(0, 0.56f), new Vector2(0.86f, 1), new Vector2(12, 0), Vector2.zero);
            val = UIFactory.Tmp(card.transform, "0.00", 17.5f, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            val.enableAutoSizing = true;
            val.fontSizeMin = 11f;
            val.fontSizeMax = 20f;
            UIFactory.SetRect(val.gameObject, new Vector2(0, 0), new Vector2(1, 0.58f), new Vector2(12, 1), new Vector2(-10, 0));
            pulse = val.gameObject.AddComponent<ValuePulse>();

            var tipBtn = UIFactory.Button(card.transform, "BtnTip", "?", UITheme.CardElevated, UITheme.Cyan, 10f, () => ShowTooltip(tipKey));
            UIFactory.SetRect(tipBtn.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -20), new Vector2(-4, -2));
            UIFactory.ExpandHitArea(tipBtn.GetComponent<Image>(), 5f);
        }

        void CreateMeter(Transform parent, string tipKey, int helpCardIdx, string glossaryKey, int[] ticks, float maxVal, out TextMeshProUGUI lbl, out Image fill, out SmoothBar smooth)
        {
            var box = UIFactory.Panel(parent, "Meter", UITheme.CardBg, true);
            lbl = UIFactory.Tmp(box.transform, "", 10.5f, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            lbl.enableAutoSizing = true; lbl.fontSizeMin = 11f; lbl.fontSizeMax = 13.5f;
            UIFactory.SetRect(lbl.gameObject, new Vector2(0, 0.54f), new Vector2(0.88f, 1), new Vector2(8, 0), Vector2.zero);
            var tipBtn = UIFactory.Button(box.transform, "BtnTip", "?", UITheme.CardElevated, UITheme.Cyan, 9f, () => { PracticeTelemetry.RecordHelpClick(tipKey); _helpPopup.OpenAtCard(helpCardIdx, glossaryKey); });
            UIFactory.SetRect(tipBtn.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -17), new Vector2(-3, -2));
            UIFactory.ExpandHitArea(tipBtn.GetComponent<Image>(), 6f);

            var track = UIFactory.Panel(box.transform, "Track", UITheme.BgDeep, true);
            UIFactory.SetRect(track, new Vector2(0, 0), new Vector2(1, 0), new Vector2(8, 3), new Vector2(-8, 8));
            var fillGo = UIFactory.Panel(track.transform, "Fill", UITheme.Emerald, true);
            fill = fillGo.GetComponent<Image>();
            smooth = fillGo.AddComponent<SmoothBar>();
            UIFactory.Stretch(fillGo);

            if (ticks != null)
            {
                for (int i = 0; i < ticks.Length; i++)
                {
                    float nx = Mathf.Clamp01(ticks[i] / maxVal);
                    var tk = UIFactory.Panel(track.transform, $"Tick_{ticks[i]}", new Color(1f, 1f, 1f, 0.72f), false);
                    tk.GetComponent<Image>().sprite = UITheme.SquareSprite();
                    UIFactory.SetRect(tk, new Vector2(nx, 0f), new Vector2(nx, 1f), new Vector2(-0.75f, -1f), new Vector2(0.75f, 1f));
                    var tlbl = UIFactory.Tmp(track.transform, ticks[i].ToString(CultureInfo.InvariantCulture), 7.5f, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.Bottom, false);
                    UIFactory.SetRect(tlbl.gameObject, new Vector2(nx, 1f), new Vector2(nx, 1f), new Vector2(-14f, 0.5f), new Vector2(14f, 9.5f));
                }
            }
        }

        static GameObject CreateBadge(Transform parent, Color col, out TextMeshProUGUI txt, Action onClick)
        {
            var b = UIFactory.Panel(parent, "Badge", col, true, raycastTarget: true);
            var btn = b.AddComponent<Button>();
            btn.colors = UIFactory.DefaultColorBlock();
            btn.onClick.AddListener(() => onClick?.Invoke());
            txt = UIFactory.Tmp(b.transform, "", 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, false);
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
