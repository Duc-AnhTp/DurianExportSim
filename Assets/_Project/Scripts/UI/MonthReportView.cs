using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Game.UI.Localization;

namespace Game.UI
{
    // Overlay báo cáo tháng nâng cấp: Mini-pipeline 7 chặng + Tab Tổng quan/Waterfall/Chẩn đoán + Tab Công thức xổ xuống 100% từ MonthBreakdownSnapshot
    public sealed class MonthReportView : MonoBehaviour
    {
        GameObject _root;
        CanvasGroup _rootGroup;
        RectTransform _cardRt;
        PopupAnimator _animator;

        TextMeshProUGUI _title, _eventText, _reviewBadge, _continueBtnTxt;
        Button _continueBtn;
        Button _tabOverviewBtn, _tabFormulaBtn;
        TextMeshProUGUI _tabOverviewTxt, _tabFormulaTxt;
        GameObject _overviewPanel, _formulaPanel;

        // 7-stage mini pipeline
        readonly TextMeshProUGUI[] _pipeLabels = new TextMeshProUGUI[7];
        readonly Image[] _pipeBorders = new Image[7];
        Image _pipe7Icon;

        // Overview tab
        TextMeshProUGUI _summaryText, _whyText, _estVsActText, _ledgerText, _lessonText;
        readonly List<WaterfallRow> _wfRows = new List<WaterfallRow>();
        LayoutElement _waterfallCardLayout;

        // Formula tab (click-to-expand nested breakdown)
        TextMeshProUGUI _formulaHintTxt, _kpiDeltaText;
        RectTransform _formulaContentRt;
        ScrollRect _formulaScroll;
        readonly List<FormulaSection> _formulaSections = new List<FormulaSection>();
        readonly string[] _formulaTitleKeys = new string[8];
        int _expandedFormulaIdx = -1;
        bool _showingFormulas;

        MonthReportSnapshot _report;
        Decision _decision;
        CostEstimate _preEstimate;
        bool _isReviewMode;
        bool _presenting;
        Action _onContinue;
        GameObject _previousSelected;

        // Diagonal outcome stamp (Potion Craft style) + staggered waterfall animation (Balatro style)
        GameObject _stampGo;
        Image _stampBorder, _stampBg;
        TextMeshProUGUI _stampTxt;
        float _stampTimer;
        bool _stampAnimating;

        float _wfAnimTimer;
        bool _wfAnimating;
        PrimeTween.Tween _pnlRollTween;
        const float WfStepSec = 0.12f;

        sealed class WaterfallRow
        {
            public GameObject RowGo;
            public TextMeshProUGUI Label;
            public LayoutElement Layout;
            public Image Fill;
            public RectTransform FillRt;
            public TextMeshProUGUI Value;
            public double TargetAmount;
            public float StartX;
            public float EndX;
            public bool Positive;
            public bool Revealed;
        }

        sealed class FormulaSection
        {
            public Button HeaderBtn;
            public TextMeshProUGUI Title;
            public TextMeshProUGUI Equation;
            public GameObject NoteBox;
            public TextMeshProUGUI Note;
        }

        public bool IsOpen => _root != null && _root.activeSelf;
        public bool Presenting
        {
            get => _presenting;
            set
            {
                if (_presenting == value) return;
                _presenting = value;
                ApplyPresentationSizing();
            }
        }
        public string TitleText => _title != null ? _title.text : "";
        public string RenderedLedgerText => _ledgerText != null ? _ledgerText.text : "";
        public string DelayDisplayText { get; private set; } = "";
        public bool IsFormulaTabOpen => _showingFormulas;
        public int WaterfallBarCount => _wfRows.Count;
        public int FormulaSectionCount => _formulaSections.Count;
        public RectTransform ContinueButtonRect => _continueBtn != null ? _continueBtn.GetComponent<RectTransform>() : null;

        public void Build(Transform parent)
        {
            if (_root != null) return;
            _root = UIFactory.Panel(parent, "MonthReportView", UITheme.ScrimModal, false, raycastTarget: true);
            UIFactory.Stretch(_root);
            _rootGroup = UIFactory.EnsureOverlayGroup(_root);

            var card = UIFactory.LedgerPanel(_root.transform, "ReportCard", UITheme.PanelBg, recessed: false, raycastTarget: false);
            _cardRt = card.GetComponent<RectTransform>();
            // Bottom edge at -350, BtnContinue bottom at -328, top at -276 (geometrically clear of EndGameView.BtnRestart)
            UIFactory.SetRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-500, -350), new Vector2(500, 380));

            _animator = _root.AddComponent<PopupAnimator>();
            _animator.Configure(_rootGroup, _cardRt, 0.2f);

            _title = UIFactory.Tmp(card.transform, "", 23, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_title.gameObject, new Vector2(0, 1), new Vector2(0.55f, 1), new Vector2(26, -52), new Vector2(0, -14));

            _reviewBadge = UIFactory.Tmp(card.transform, "", 12, FontStyles.Bold, UITheme.Cyan, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_reviewBadge.gameObject, new Vector2(0.55f, 1), new Vector2(0.77f, 1), new Vector2(0, -52), new Vector2(-6, -14));

            // Mini 7-stage pipeline bar with art icons
            string[] pipeArt = { "icon_durian", "crate_linked", "worker_carry", "truck_road", "border_gate", "icon_coin", "icon_warning" };
            var pipeRow = new GameObject("MiniPipeline", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            pipeRow.transform.SetParent(card.transform, false);
            UIFactory.SetRect(pipeRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -98), new Vector2(-26, -56));
            var phl = pipeRow.GetComponent<HorizontalLayoutGroup>();
            phl.spacing = 6;
            phl.childControlWidth = true;
            phl.childControlHeight = true;
            phl.childForceExpandWidth = true;
            phl.childForceExpandHeight = true;
            for (int i = 0; i < 7; i++)
            {
                var pBorder = UIFactory.Panel(pipeRow.transform, $"Pipe_{i + 1}", UITheme.BorderSubtle, true);
                _pipeBorders[i] = pBorder.GetComponent<Image>();
                var pIn = UIFactory.Panel(pBorder.transform, "In", UITheme.CardBg, true);
                UIFactory.SetRect(pIn, Vector2.zero, Vector2.one, new Vector2(1.5f, 1.5f), new Vector2(-1.5f, -1.5f));
                var ico = UIAssets.CreateArtImage(pIn.transform, "Icon", pipeArt[i], true);
                UIFactory.SetRect(ico.gameObject, new Vector2(0, 0.14f), new Vector2(0, 0.86f), new Vector2(6, 0), new Vector2(30, 0));
                if (i == 6) _pipe7Icon = ico;
                var txt = UIFactory.Tmp(pIn.transform, "", 11, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
                txt.enableAutoSizing = true;
                txt.fontSizeMin = 8.5f;
                txt.fontSizeMax = 11f;
                UIFactory.SetRect(txt.gameObject, new Vector2(0, 0), new Vector2(1, 1), new Vector2(34, 2), new Vector2(-4, -2));
                _pipeLabels[i] = txt;
            }

            // Event banner
            var evBox = UIFactory.Panel(card.transform, "EventBox", UITheme.CardBg, true);
            UIFactory.SetRect(evBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -138), new Vector2(-26, -104));
            _eventText = UIFactory.Tmp(evBox.transform, "", 13, FontStyles.Bold, UITheme.CrimsonText, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_eventText.gameObject, Vector2.zero, Vector2.one, new Vector2(12, 3), new Vector2(-12, -3));

            // Tab selector (Overview vs Formula Breakdown)
            var tabRow = new GameObject("TabRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabRow.transform.SetParent(card.transform, false);
            UIFactory.SetRect(tabRow, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -180), new Vector2(-26, -144));
            var thl = tabRow.GetComponent<HorizontalLayoutGroup>();
            thl.spacing = 10;
            thl.childControlWidth = true;
            thl.childControlHeight = true;
            thl.childForceExpandWidth = true;
            thl.childForceExpandHeight = true;
            _tabOverviewBtn = UIFactory.Button(tabRow.transform, "BtnTabOverview", "", UITheme.Gold, UITheme.TextDark, 14, () => SetTab(false));
            _tabOverviewTxt = _tabOverviewBtn.GetComponentInChildren<TextMeshProUGUI>();
            _tabFormulaBtn = UIFactory.Button(tabRow.transform, "BtnTabFormula", "", UITheme.CardElevated, UITheme.TextPrimary, 14, () => SetTab(true));
            _tabFormulaTxt = _tabFormulaBtn.GetComponentInChildren<TextMeshProUGUI>();

            // Overview scroll area
            var ovSr = UIFactory.ScrollArea(card.transform, "OverviewScroll", out var ovContent);
            _overviewPanel = ovSr.gameObject;
            UIFactory.SetRect(_overviewPanel, new Vector2(0, 0), new Vector2(1, 1), new Vector2(26, 86), new Vector2(-26, -186));

            // Top causes diagnosis card
            var whyCard = UIFactory.Panel(ovContent, "WhyCard", UITheme.CardElevated, true);
            whyCard.AddComponent<LayoutElement>().minHeight = 62f;
            _whyText = UIFactory.Tmp(whyCard.transform, "", 13, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            _whyText.lineSpacing = 6f;
            UIFactory.SetRect(_whyText.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 6), new Vector2(-14, -6));

            // Waterfall card (10 rows, click anywhere to fast-complete staggered animation)
            var wfCard = UIFactory.Panel(ovContent, "WaterfallCard", UITheme.CardBg, true, raycastTarget: true);
            var wfSkipBtn = wfCard.AddComponent<Button>();
            wfSkipBtn.transition = Selectable.Transition.None;
            wfSkipBtn.onClick.AddListener(CompleteWaterfallInstant);
            var wfVlg = wfCard.AddComponent<VerticalLayoutGroup>();
            wfVlg.spacing = 4;
            wfVlg.padding = new RectOffset(14, 14, 10, 10);
            wfVlg.childControlWidth = true;
            wfVlg.childControlHeight = true;
            wfVlg.childForceExpandWidth = true;
            wfVlg.childForceExpandHeight = false;
            _waterfallCardLayout = wfCard.AddComponent<LayoutElement>();
            _waterfallCardLayout.minHeight = 250f;
            for (int i = 0; i < 10; i++)
                _wfRows.Add(CreateWaterfallRow(wfCard.transform, $"Wf_{i}"));

            // Summary + forecast vs actual
            var sumCard = UIFactory.Panel(ovContent, "SummaryCard", UITheme.CardBg, true);
            _summaryText = UIFactory.Tmp(sumCard.transform, "", 13, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
            _summaryText.lineSpacing = 8f;
            UIFactory.SetRect(_summaryText.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 8), new Vector2(-14, -8));
            sumCard.AddComponent<LayoutElement>().minHeight = 76f;

            var evaCard = UIFactory.Panel(ovContent, "EstVsActCard", UITheme.CardBg, true);
            _estVsActText = UIFactory.Tmp(evaCard.transform, "", 13, FontStyles.Bold, UITheme.Cyan, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_estVsActText.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 6), new Vector2(-14, -6));
            evaCard.AddComponent<LayoutElement>().minHeight = 36f;

            // 4-step cash bridge ledger (kept for tests & clarity)
            var ledCard = UIFactory.Panel(ovContent, "LedgerCard", UITheme.CardBg, true);
            _ledgerText = UIFactory.Tmp(ledCard.transform, "", 13, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
            _ledgerText.lineSpacing = 8f;
            UIFactory.SetRect(_ledgerText.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 10), new Vector2(-14, -10));
            ledCard.AddComponent<LayoutElement>().minHeight = 148f;

            var lesCard = UIFactory.Panel(ovContent, "LessonCard", UITheme.CardElevated, true);
            _lessonText = UIFactory.Tmp(lesCard.transform, "", 13, FontStyles.Italic, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_lessonText.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 6), new Vector2(-14, -6));
            lesCard.AddComponent<LayoutElement>().minHeight = 46f;

            // Formula Breakdown scroll area (click-to-expand equations)
            var fmSr = UIFactory.ScrollArea(card.transform, "FormulaScroll", out var fmContent);
            _formulaScroll = fmSr;
            _formulaContentRt = fmContent;
            _formulaPanel = fmSr.gameObject;
            UIFactory.SetRect(_formulaPanel, new Vector2(0, 0), new Vector2(1, 1), new Vector2(26, 86), new Vector2(-26, -186));

            var hintCard = UIFactory.Panel(fmContent, "FormulaHint", UITheme.CardElevated, true);
            hintCard.AddComponent<LayoutElement>().minHeight = 32f;
            _formulaHintTxt = UIFactory.Tmp(hintCard.transform, "", 12, FontStyles.Italic, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_formulaHintTxt.gameObject, Vector2.zero, Vector2.one, new Vector2(12, 2), new Vector2(-12, -2));

            for (int i = 0; i < 8; i++)
            {
                int captured = i;
                _formulaSections.Add(CreateFormulaSection(fmContent, $"FSec_{i}", () =>
                {
                    _expandedFormulaIdx = _expandedFormulaIdx == captured ? -1 : captured;
                    RefreshFormulaExpandStates();
                }));
            }

            var kpiCard = UIFactory.Panel(fmContent, "KpiDeltaCard", UITheme.CardBg, true);
            kpiCard.AddComponent<LayoutElement>().minHeight = 96f;
            _kpiDeltaText = UIFactory.Tmp(kpiCard.transform, "", 13, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
            _kpiDeltaText.lineSpacing = 8f;
            UIFactory.SetRect(_kpiDeltaText.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 8), new Vector2(-14, -8));

            _formulaPanel.SetActive(false);

            _continueBtn = UIFactory.Button(card.transform, "BtnContinue", "", UITheme.Gold, UITheme.TextDark, 17, CloseAndContinue);
            _continueBtnTxt = _continueBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_continueBtn.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(28, 22), new Vector2(-28, 74));

            // Diagonal outcome stamp badge strictly above mini-pipeline (double-border StampFrameSprite)
            _stampGo = UIFactory.Panel(card.transform, "OutcomeStamp", UITheme.Emerald, true);
            _stampBorder = _stampGo.GetComponent<Image>();
            _stampBorder.sprite = UITheme.StampFrameSprite();
            _stampBorder.type = Image.Type.Sliced;
            _stampBorder.raycastTarget = false;
            var stampIn = UIFactory.Panel(_stampGo.transform, "In", UITheme.PanelBg, true);
            _stampBg = stampIn.GetComponent<Image>();
            _stampBg.raycastTarget = false;
            UIFactory.SetRect(stampIn, Vector2.zero, Vector2.one, new Vector2(4f, 4f), new Vector2(-4f, -4f));
            _stampTxt = UIFactory.Tmp(stampIn.transform, "", 11.5f, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.Center, false);
            _stampTxt.raycastTarget = false;
            UIFactory.Stretch(_stampTxt.gameObject);
            var stRt = _stampGo.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(1, 1);
            stRt.anchorMax = new Vector2(1, 1);
            stRt.offsetMin = new Vector2(-204, -48);
            stRt.offsetMax = new Vector2(-18, -14);
            stRt.localRotation = Quaternion.Euler(0, 0, -6f);
            _stampGo.SetActive(false);

            UIFactory.AttachCancelTarget(_root, CloseAndContinue, () => IsOpen && _isReviewMode);
            ApplyPresentationSizing();
            _root.SetActive(false);
        }

        static WaterfallRow CreateWaterfallRow(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rowLayout = go.AddComponent<LayoutElement>();
            rowLayout.minHeight = 20f;

            var lbl = UIFactory.Tmp(go.transform, "", 12, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(lbl.gameObject, new Vector2(0, 0), new Vector2(0.24f, 1), Vector2.zero, Vector2.zero);

            var track = UIFactory.Panel(go.transform, "Track", UITheme.BgDeep, true);
            UIFactory.SetRect(track, new Vector2(0.25f, 0.15f), new Vector2(0.77f, 0.85f), Vector2.zero, Vector2.zero);

            var fillGo = UIFactory.Panel(track.transform, "Fill", UITheme.Emerald, false);
            var fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = UITheme.SquareSprite(); // Crisp square bars for cumulative waterfall alignment
            var fillRt = fillGo.GetComponent<RectTransform>();
            UIFactory.Stretch(fillGo);

            var val = UIFactory.Tmp(go.transform, "", 12, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(val.gameObject, new Vector2(0.78f, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero);

            return new WaterfallRow
            {
                RowGo = go,
                Label = lbl,
                Layout = rowLayout,
                Fill = fillImg,
                FillRt = fillRt,
                Value = val
            };
        }

        static FormulaSection CreateFormulaSection(Transform parent, string name, Action onToggle)
        {
            var wrap = UIFactory.Panel(parent, name, UITheme.CardBg, true);
            var vlg = wrap.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 4;
            vlg.padding = new RectOffset(10, 10, 6, 6);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var hdrGo = UIFactory.Panel(wrap.transform, "Header", UITheme.CardElevated, true, raycastTarget: true);
            hdrGo.AddComponent<LayoutElement>().minHeight = 34f;
            var btn = hdrGo.AddComponent<Button>();
            btn.colors = UIFactory.DefaultColorBlock();
            btn.onClick.AddListener(() => { SoundManager.Play(SfxId.Click, 0.7f); onToggle?.Invoke(); });

            var title = UIFactory.Tmp(hdrGo.transform, "", 12.5f, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(title.gameObject, new Vector2(0, 0), new Vector2(0.36f, 1), new Vector2(10, 0), new Vector2(-4, 0));

            var eq = UIFactory.Tmp(hdrGo.transform, "", 12.5f, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.MidlineRight, false);
            eq.enableAutoSizing = true;
            eq.fontSizeMin = 9.5f;
            eq.fontSizeMax = 12.5f;
            UIFactory.SetRect(eq.gameObject, new Vector2(0.36f, 0), new Vector2(1, 1), new Vector2(4, 0), new Vector2(-10, 0));

            var noteBox = UIFactory.Panel(wrap.transform, "NoteBox", UITheme.BgDeep, true);
            var noteLe = noteBox.AddComponent<LayoutElement>();
            noteLe.minHeight = 54f;
            var noteVlg = noteBox.AddComponent<VerticalLayoutGroup>();
            noteVlg.padding = new RectOffset(10, 10, 8, 8);
            noteVlg.childControlWidth = true;
            noteVlg.childControlHeight = true;
            noteVlg.childForceExpandWidth = true;
            noteVlg.childForceExpandHeight = false;
            var noteCsf = noteBox.AddComponent<ContentSizeFitter>();
            noteCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var note = UIFactory.Tmp(noteBox.transform, "", 12, FontStyles.Italic, UITheme.Cyan, TextAlignmentOptions.MidlineLeft, false);
            note.enableWordWrapping = true;
            noteBox.SetActive(false);

            return new FormulaSection
            {
                HeaderBtn = btn,
                Title = title,
                Equation = eq,
                NoteBox = noteBox,
                Note = note
            };
        }

        public void SetTab(bool showFormulas)
        {
            _showingFormulas = showFormulas;
            if (IsOpen) PracticeTelemetry.EnterScreen(showFormulas ? "report_formula" : "report_overview");
            _overviewPanel.SetActive(!showFormulas);
            _formulaPanel.SetActive(showFormulas);
            _tabOverviewBtn.GetComponent<Image>().color = !showFormulas ? UITheme.Gold : UITheme.CardElevated;
            _tabOverviewTxt.color = !showFormulas ? UITheme.TextDark : UITheme.TextPrimary;
            _tabFormulaBtn.GetComponent<Image>().color = showFormulas ? UITheme.Gold : UITheme.CardElevated;
            _tabFormulaTxt.color = showFormulas ? UITheme.TextDark : UITheme.TextPrimary;
        }

        void ApplyPresentationSizing()
        {
            if (_waterfallCardLayout == null) return;

            foreach (var row in _wfRows)
            {
                row.Layout.minHeight = _presenting ? 32f : 20f;
                row.Value.enableAutoSizing = true;
                row.Value.fontSizeMin = _presenting ? 18f : 12f;
                row.Value.fontSizeMax = _presenting ? 20f : 12f;
                row.Value.fontSize = _presenting ? 20f : 12f;
            }
            _waterfallCardLayout.minHeight = _presenting ? 376f : 250f;

            var content = _waterfallCardLayout.transform.parent as RectTransform;
            if (content != null)
                LayoutRebuilder.MarkLayoutForRebuild(content);
        }

        void RefreshFormulaExpandStates()
        {
            for (int i = 0; i < _formulaSections.Count; i++)
            {
                bool open = i == _expandedFormulaIdx;
                _formulaSections[i].NoteBox.SetActive(open);
                if (!string.IsNullOrEmpty(_formulaTitleKeys[i]))
                    _formulaSections[i].Title.text = (open ? "▼ " : "▶ ") + T(_formulaTitleKeys[i]);
            }
            if (_formulaContentRt != null && _formulaPanel != null && _formulaPanel.activeInHierarchy)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_formulaContentRt);
                if (_formulaScroll != null && _expandedFormulaIdx >= 5)
                    _formulaScroll.verticalNormalizedPosition = 0f;
            }
        }

        public void Show(MonthReportSnapshot report, Decision decision, bool isReviewMode, Action onContinue) =>
            Show(report, decision, null, isReviewMode, onContinue);

        public void Show(MonthReportSnapshot report, Decision decision, CostEstimate preEstimate, bool isReviewMode, Action onContinue)
        {
            if (report == null) throw new ArgumentNullException(nameof(report));
            _report = report;
            _decision = decision != null ? decision.Clone() : new Decision();
            _preEstimate = preEstimate;
            _isReviewMode = isReviewMode;
            _onContinue = onContinue;
            _expandedFormulaIdx = -1;
            _previousSelected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _root.SetActive(true);
            _root.transform.SetAsLastSibling();
            SetTab(false);
            PracticeTelemetry.EnterScreen("report_overview");
            RefreshLocalization();
            _animator?.PlayOpen();
            StartStampAndWaterfallAnim();
            if (!_isReviewMode)
            {
                SoundManager.Play(SfxId.Stamp, 0.85f);
                SoundManager.Play((!_report.Unsettled && _report.Profit >= 0) ? SfxId.Gain : SfxId.Loss, 0.75f);
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_continueBtn.gameObject);
        }

        void StartStampAndWaterfallAnim()
        {
            if (_pnlRollTween.isAlive) _pnlRollTween.Stop();

            if (_stampGo != null)
            {
                _stampGo.SetActive(true);
                _stampAnimating = false;
                if (UIAssets.ReducedMotion || _isReviewMode)
                {
                    _stampGo.transform.localScale = Vector3.one;
                }
                else
                {
                    UIJuice.PopScale(_stampGo.transform, 1.75f, 0.24f);
                }
            }

            if (UIAssets.ReducedMotion || _isReviewMode)
            {
                CompleteWaterfallInstant();
            }
            else
            {
                _wfAnimating = true;
                _wfAnimTimer = 0f;
                for (int i = 0; i < _wfRows.Count; i++)
                {
                    _wfRows[i].Revealed = false;
                    ApplyWaterfallFill(_wfRows[i], 0f);
                    _wfRows[i].Value.text = "0.00";
                }
                if (_wfRows.Count >= 10)
                {
                    var totalRow = _wfRows[9];
                    float target = (float)totalRow.TargetAmount;
                    _pnlRollTween = UIJuice.CounterRoll(0f, target, 0.45f, v =>
                    {
                        if (totalRow.Value != null)
                            totalRow.Value.text = v.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
                    });
                }
            }
        }

        static void ApplyWaterfallFill(WaterfallRow row, float progress)
        {
            if (row.FillRt == null) return;
            row.FillRt.anchorMin = new Vector2(row.StartX, 0f);
            row.FillRt.anchorMax = new Vector2(Mathf.Lerp(row.StartX, row.EndX, Mathf.Clamp01(progress)), 1f);
        }

        public void CompleteWaterfallInstant()
        {
            if (_pnlRollTween.isAlive) _pnlRollTween.Stop();
            _wfAnimating = false;
            for (int i = 0; i < _wfRows.Count; i++)
            {
                var row = _wfRows[i];
                row.Revealed = true;
                ApplyWaterfallFill(row, 1f);
                string s = row.TargetAmount.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
                row.Value.text = s;
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_stampAnimating && _stampGo != null)
            {
                if (UIAssets.ReducedMotion)
                {
                    _stampAnimating = false;
                    _stampGo.transform.localScale = Vector3.one;
                }
                else
                {
                    _stampTimer += dt;
                    float t = Mathf.Clamp01(_stampTimer / 0.22f);
                    float s = t < 0.7f
                        ? Mathf.Lerp(1.85f, 0.94f, t / 0.7f)
                        : Mathf.Lerp(0.94f, 1f, (t - 0.7f) / 0.3f);
                    _stampGo.transform.localScale = new Vector3(s, s, 1f);
                    if (t >= 1f) _stampAnimating = false;
                }
            }

            if (_wfAnimating)
            {
                if (UIAssets.ReducedMotion) { CompleteWaterfallInstant(); return; }
                _wfAnimTimer += dt;
                int allDone = 0;
                for (int i = 0; i < _wfRows.Count; i++)
                {
                    float rowStart = i * WfStepSec;
                    if (_wfAnimTimer >= rowStart)
                    {
                        var row = _wfRows[i];
                        float rowT = Mathf.Clamp01((_wfAnimTimer - rowStart) / 0.22f);
                        ApplyWaterfallFill(row, rowT);
                        double shown = row.TargetAmount * rowT;
                        row.Value.text = shown.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
                        if (rowT >= 1f) allDone++;
                    }
                }
                if (allDone >= _wfRows.Count) _wfAnimating = false;
            }
        }

        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
            var prev = _previousSelected;
            _previousSelected = null;
            UIFactory.RestoreSelection(prev);
        }

        void CloseAndContinue()
        {
            var cb = _onContinue;
            _onContinue = null;
            Hide();
            cb?.Invoke();
        }

        public void RefreshLocalization()
        {
            if (_root == null || !_root.activeSelf || _report == null) return;
            var ic = CultureInfo.InvariantCulture;
            var r = _report;
            var b = r.Breakdown ?? new MonthBreakdownSnapshot(new MonthBreakdown());
            var u = T("unit_bil");
            string Fmt(double v) => v.ToString("0.00", ic);
            string FmtPeak(double v) => GoldenSeasonView.FormatThresholdNumber(v, Balance.DebtLimit);

            _title.text = F("report_title", r.Month);
            _reviewBadge.gameObject.SetActive(_isReviewMode);
            _reviewBadge.text = T("mr_review_badge");
            _tabOverviewTxt.text = T("mr_tab_overview");
            _tabFormulaTxt.text = T("mr_tab_formula");

            // Diagonal outcome stamp text & color (amber/neutral on cleared loss month)
            string stampKey = r.Unsettled ? "stamp_bankrupt"
                : r.Destroyed > 0 ? "stamp_destroyed"
                : b.WasRedLane ? "stamp_redlane"
                : r.Profit < 0 ? "stamp_cleared_loss"
                : "stamp_cleared";
            Color stampCol = r.Unsettled || r.Destroyed > 0 ? UITheme.Crimson
                : (b.WasRedLane || r.Profit < 0) ? UITheme.Amber
                : UITheme.Emerald;
            _stampTxt.text = T(stampKey);
            _stampTxt.color = stampCol == UITheme.Crimson ? UITheme.CrimsonText : stampCol;
            _stampBorder.color = stampCol;
            _stampGo.SetActive(true);

            // Mini 7-stage pipeline
            string testShort = b.TestingAtFarm ? T("ui_test_farm_short") : T("ui_test_pack_short");
            string payShort = b.PaymentConsignment ? T("ui_pay_consign_short") : T("ui_pay_now_short");
            int lnkPct = Mathf.RoundToInt((float)b.LinkedShareUsed * 100f);
            int rdPct = Mathf.RoundToInt((float)b.RoadShareUsed * 100f);
            string resShort = r.Unsettled ? T("mr_pipe_unset") : $"{r.Profit.ToString("+0.00;-0.00;0.00", ic)}";
            _pipeLabels[0].text = F("mr_pipe_s1", b.ContainersOrdered);
            _pipeLabels[1].text = F("mr_pipe_s2", lnkPct);
            _pipeLabels[2].text = F("mr_pipe_s3", testShort);
            _pipeLabels[3].text = F("mr_pipe_s4", rdPct);
            _pipeLabels[4].text = F("mr_pipe_s5", r.Accepted);
            _pipeLabels[5].text = F("mr_pipe_s6", payShort);
            _pipeLabels[6].text = F("mr_pipe_s7", resShort);
            _pipeBorders[4].color = r.Destroyed > 0 ? UITheme.Crimson : UITheme.EmeraldDark;
            _pipeBorders[6].color = (!r.Unsettled && r.Profit >= 0) ? UITheme.Emerald : UITheme.Crimson;
            if (_pipe7Icon != null)
                _pipe7Icon.sprite = UIAssets.GetArt((!r.Unsettled && r.Profit >= 0) ? "icon_coin" : "icon_warning");

            // Event banner
            bool hasEv = !string.IsNullOrEmpty(r.EventKey);
            string evDesc = hasEv ? $"{T(r.EventKey)} — {T("ev_desc_" + r.EventKey)}" : T("no_event");
            _eventText.color = hasEv ? UITheme.CrimsonText : UITheme.Emerald;
            _eventText.text = (hasEv ? "▲ " : "● ") + F("last_event", r.Month) + ": " + evDesc;

            // Diagnosis: 1-2 biggest quantitative reasons
            var causes = new List<string>(3);
            if (r.Unsettled)
            {
                causes.Add(T("mr_diag_unsettled"));
            }
            else
            {
                if (r.Accepted > 0) causes.Add(F("mr_diag_win", r.Accepted, r.ExportSales));
                double maxDrag = b.GoodsCost;
                string dragName = T("mr_wf_goods");
                if (b.TransportCost > maxDrag) { maxDrag = b.TransportCost; dragName = T("mr_wf_transport"); }
                if (0.5 * r.Capex > maxDrag) { maxDrag = 0.5 * r.Capex; dragName = T("mr_wf_capex"); }
                if (maxDrag > 0.001) causes.Add(F("mr_diag_loss", dragName, maxDrag));
            }
            if (r.Destroyed > 0 && causes.Count < 3) causes.Add(F("mr_diag_destroyed", r.Destroyed, 12 * r.Destroyed, r.SalvageRecovery));
            if (b.WasRedLane && causes.Count < 3) causes.Add(T("mr_diag_redlane"));
            if (b.WasOverload && causes.Count < 3) causes.Add(T("mr_diag_overload"));
            if (b.ColdStorageActive && causes.Count < 3) causes.Add(T("mr_diag_cold"));
            _whyText.text = T("mr_why_title") + "\n● " + string.Join("\n● ", causes);

            // Cumulative waterfall bars (100% from Breakdown values, anchorMin.x..anchorMax.x)
            double[] wfAmounts =
            {
                r.ExportSales, r.SalvageRecovery, r.OffGradeRevenue,
                -b.GoodsCost, -b.TestCost, -b.TransportCost,
                -b.FixedCost, -r.Interest, -0.5 * r.Capex,
                r.Profit
            };
            double run = 0, minRun = 0, maxRun = 0.5;
            var segStarts = new double[10];
            var segEnds = new double[10];
            for (int i = 0; i < 9; i++)
            {
                segStarts[i] = run;
                run += wfAmounts[i];
                segEnds[i] = run;
                if (run < minRun) minRun = run;
                if (run > maxRun) maxRun = run;
            }
            segStarts[9] = 0;
            segEnds[9] = r.Profit;
            if (r.Profit < minRun) minRun = r.Profit;
            if (r.Profit > maxRun) maxRun = r.Profit;
            double span = Math.Max(0.5, maxRun - minRun);
            float MapX(double v) => (float)Math.Max(0.0, Math.Min(1.0, (v - minRun) / span));

            SetWf(0, "mr_wf_export", wfAmounts[0], UITheme.Emerald, MapX(Math.Min(segStarts[0], segEnds[0])), MapX(Math.Max(segStarts[0], segEnds[0])), true);
            SetWf(1, "mr_wf_salvage", wfAmounts[1], UITheme.Cyan, MapX(Math.Min(segStarts[1], segEnds[1])), MapX(Math.Max(segStarts[1], segEnds[1])), true);
            SetWf(2, "mr_wf_offgrade", wfAmounts[2], UITheme.Mint, MapX(Math.Min(segStarts[2], segEnds[2])), MapX(Math.Max(segStarts[2], segEnds[2])), true);
            SetWf(3, "mr_wf_goods", wfAmounts[3], UITheme.Crimson, MapX(Math.Min(segStarts[3], segEnds[3])), MapX(Math.Max(segStarts[3], segEnds[3])), false);
            SetWf(4, "mr_wf_test", wfAmounts[4], UITheme.Amber, MapX(Math.Min(segStarts[4], segEnds[4])), MapX(Math.Max(segStarts[4], segEnds[4])), false);
            SetWf(5, "mr_wf_transport", wfAmounts[5], UITheme.Coral, MapX(Math.Min(segStarts[5], segEnds[5])), MapX(Math.Max(segStarts[5], segEnds[5])), false);
            SetWf(6, "mr_wf_fixed", wfAmounts[6], UITheme.TextMuted, MapX(Math.Min(segStarts[6], segEnds[6])), MapX(Math.Max(segStarts[6], segEnds[6])), false);
            SetWf(7, "mr_wf_interest", wfAmounts[7], UITheme.CrimsonText, MapX(Math.Min(segStarts[7], segEnds[7])), MapX(Math.Max(segStarts[7], segEnds[7])), false);
            SetWf(8, "mr_wf_capex", wfAmounts[8], UITheme.Amber, MapX(Math.Min(segStarts[8], segEnds[8])), MapX(Math.Max(segStarts[8], segEnds[8])), false);
            SetWf(9, "mr_wf_total", wfAmounts[9], r.Profit >= 0 ? UITheme.Gold : UITheme.Crimson, MapX(Math.Min(segStarts[9], segEnds[9])), MapX(Math.Max(segStarts[9], segEnds[9])), r.Profit >= 0);

            // Summary
            DelayDisplayText = r.Accepted > 0
                ? F("days_fmt", r.DelayDaysExact.ToString("0.0", ic))
                : T("delay_empty_dash");

            var sum = new StringBuilder();
            sum.AppendLine(string.Format(ic, T("mr_choice_fmt"), b.ContainersOrdered, lnkPct, rdPct, testShort, payShort));
            sum.AppendLine(string.Format(ic, T("mr_market_fmt"), r.Month, hasEv ? T(r.EventKey) : T("no_event")));
            sum.Append($"{T("accepted")}: {r.Accepted} | {T("rejected")}: {r.Rejected} | {T("destroyed")}: {r.Destroyed} | {T("days_wait")}: {DelayDisplayText}");
            if (r.Unsettled)
            {
                sum.AppendLine();
                sum.Append($"▲ {T("unsettled")} — {T("mr_unsettled_sold")}");
            }
            else
            {
                sum.Append($" | {F("export_t", r.Accepted * Balance.ExportKgPerContainer / 1000)} | {string.Format(ic, T("offgrade_t"), r.OffGradeKg / 1000.0)}");
            }
            _summaryText.text = sum.ToString();

            // Forecast vs Actual (color-coded with variance reason)
            if (_preEstimate != null)
            {
                double actualOutflow = r.Costs + r.Capex;
                double diff = actualOutflow - _preEstimate.EstimatedOutflow;
                string diffStr = diff.ToString("+0.00;-0.00;0.00", ic);
                string reason;
                Color evaCol;
                if (Math.Abs(diff) < 0.005)
                {
                    evaCol = UITheme.Emerald;
                    reason = T("mr_eva_match");
                }
                else if (diff > 0)
                {
                    evaCol = UITheme.CrimsonText;
                    string src = hasEv ? T(r.EventKey) : (r.Unsettled ? T("unsettled") : T("ledger_cost"));
                    reason = F("mr_eva_over", src);
                }
                else
                {
                    evaCol = UITheme.Emerald;
                    string src = r.Rejected > 0 ? $"{T("rejected")}: {r.Rejected}" : (r.Destroyed > 0 ? $"{T("destroyed")}: {r.Destroyed}" : T("accepted"));
                    reason = F("mr_eva_under", src);
                }
                _estVsActText.color = evaCol;
                _estVsActText.text = F("mr_est_vs_act", _preEstimate.EstimatedOutflow, actualOutflow, diffStr) + " — " + reason;
                _estVsActText.transform.parent.gameObject.SetActive(true);
            }
            else
            {
                _estVsActText.transform.parent.gameObject.SetActive(false);
            }

            // 4-step cash bridge + cost detail
            var led = new StringBuilder();
            led.AppendLine($"1) {T("opening")}: {Fmt(r.OpeningCash)} {u} | {T("collect")}: +{Fmt(r.PriorReceivablesCollected)} {u}");
            led.AppendLine($"2) {T("ledger_cost")}: -{Fmt(r.Costs)} {u} [{F("ledger_cost_detail", b.GoodsCost, b.TransportCost + b.TestCost, b.FixedCost + r.Interest)}] | {T("ledger_capex")}: -{Fmt(r.Capex)} {u}");
            led.AppendLine($"   {T("new_debt")}: +{Fmt(r.NewDebt)} {u} | {T("peak")}: {FmtPeak(r.PeakDebt)} {u}");
            if (r.Unsettled)
                led.AppendLine($"3) {T("ledger_rev")}: 0.00 {u} ({T("unsettled")})");
            else
                led.AppendLine($"3) {T("sales")}: +{Fmt(r.ExportSales)} | {T("salvage")}: +{Fmt(r.SalvageRecovery)} | {T("offgrade")}: +{Fmt(r.OffGradeRevenue)} | {T("ledger_rev")}: +{Fmt(r.Revenue)} {u} | {T("deferred")}: {Fmt(r.ReceivablesAfter)} | {T("received")}: {Fmt(r.CollectedThisMonth)}");
            led.Append($"   {T("depr")}: -{Fmt(0.5 * r.Capex)} | {T("ledger_profit")}: {r.Profit.ToString("+0.00;-0.00;0.00", ic)} {u} | 4) {T("repay")}: -{Fmt(r.Repaid)} | {T("closing")}: {Fmt(r.CashAfter)} | {T("debt")}: {FmtPeak(r.DebtAfter)}");
            _ledgerText.text = led.ToString();

            // Formula Breakdown Tab (100% from MonthBreakdownSnapshot)
            _formulaHintTxt.text = T("mr_expand_hint");
            SetFormula(0, "mr_formula_buy", F("fmt_formula_buy_val", b.BaseBuyPrice, b.EventBuyMult, b.LinkedFactor, b.BuyPrice), "note_buy");
            SetFormula(1, "mr_formula_sell", F("fmt_formula_sell_val", b.BaseSellPrice, b.EventSellMult, b.PayModifier, r.QualityAfter, b.SellPrice), "note_sell");
            SetFormula(2, "mr_formula_rev", F("fmt_formula_rev_val", r.ExportSales, r.SalvageRecovery, Math.Round(b.SalvageRate * 100.0), r.OffGradeRevenue, r.Revenue), "note_rev");
            SetFormula(3, "mr_formula_cost", F("fmt_formula_cost_val", b.GoodsCost, b.TestCost, b.TransportCost, b.FixedCost, r.Interest, r.Costs), "note_cost");
            SetFormula(4, "mr_formula_pnl", F("fmt_formula_pnl_val", r.Revenue, r.Costs, r.Capex, r.Profit), "note_pnl");
            SetFormula(5, "mr_formula_risk", F("fmt_formula_risk_val", b.CadmiumRisk * 100.0, b.YellowORisk * 100.0, b.EffectiveRisk * 100.0), "note_risk");
            string delayFormula = b.ContainersOrdered == 0
                ? F("mr_formula_delay_none", r.QualityAfter)
                : F("fmt_formula_delay_val", b.RoadDelayDays, b.RoadLoss, b.SeaDelayDays, b.SeaLoss, r.DelayDaysExact, r.QualityAfter);
            SetFormula(6, "mr_formula_delay", delayFormula, "note_delay");
            SetFormula(7, "mr_formula_bridge", F("fmt_formula_bridge_val", Fmt(r.OpeningCash), Fmt(r.PriorReceivablesCollected), Fmt(r.Costs), Fmt(r.Capex), Fmt(r.NewDebt), Fmt(r.CollectedThisMonth), Fmt(r.Repaid), Fmt(r.CashAfter)), "note_bridge");
            RefreshFormulaExpandStates();

            // KPI Before -> After
            int dPhc = b.ComplianceDelta;
            int dQ = r.QualityAfter - b.QualityBefore;
            int dF = b.FarmerTrustAfter - b.FarmerTrustBefore;
            int dB = b.BuyerTrustAfter - b.BuyerTrustBefore;
            _kpiDeltaText.text =
                $"{T("mr_kpi_delta_title")}\n" +
                $"● {T("compliance")}: {b.ComplianceBefore} → {r.ComplianceAfter} ({dPhc:+0;-0;0})\n" +
                $"● {T("quality")}: {b.QualityBefore}% → {r.QualityAfter}% ({dQ:+0;-0;0})\n" +
                $"● {T("farmer_trust")}: {b.FarmerTrustBefore} → {b.FarmerTrustAfter} ({dF:+0;-0;0})   |   {T("buyer_trust")}: {b.BuyerTrustBefore} → {b.BuyerTrustAfter} ({dB:+0;-0;0})\n" +
                $"● {T("load")}: {b.LoadAfter}% ({b.ContainersOrdered}/{b.Capacity})";

            string lessonKey = r.Month == 1 ? "predict_t1"
                : r.Month == 5 ? "predict_t5"
                : r.Month == 12 ? "predict_t12"
                : r.PeakDebt > Balance.DebtLimit * Balance.LiquidityWarnRatio ? "lesson_cash"
                : r.Destroyed > 0 ? "lesson_phc"
                : r.ReceivablesAfter > 0 ? "lesson_pay"
                : b.LinkedShareUsed < 0.4 ? "lesson_source"
                : "lesson_next";
            _lessonText.text = lessonKey == "lesson_cash" ? F(lessonKey, r.Month) : T(lessonKey);
            _continueBtnTxt.text = _isReviewMode ? T("btn_close_short") : T("next");
        }

        void SetWf(int idx, string labelKey, double amount, Color col, float startX, float endX, bool positive)
        {
            var row = _wfRows[idx];
            row.Label.text = T(labelKey);
            if (Math.Abs(amount) > 0.001 && endX - startX < 0.008f)
            {
                endX = Mathf.Min(1f, startX + 0.008f);
                if (endX - startX < 0.008f) startX = Mathf.Max(0f, endX - 0.008f);
            }
            row.TargetAmount = amount;
            row.StartX = startX;
            row.EndX = endX;
            row.Positive = positive;
            row.Fill.color = col;
            ApplyWaterfallFill(row, (UIAssets.ReducedMotion || !_wfAnimating) ? 1f : 0f);
            string s = amount.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture);
            row.Value.text = s;
            row.Value.color = Math.Abs(amount) < 0.005 ? UITheme.TextMuted : (positive ? UITheme.Emerald : UITheme.CrimsonText);
        }

        void SetFormula(int idx, string titleKey, string eqText, string noteKey)
        {
            _formulaTitleKeys[idx] = titleKey;
            var sec = _formulaSections[idx];
            sec.Title.text = (idx == _expandedFormulaIdx ? "▼ " : "▶ ") + T(titleKey);
            sec.Equation.text = eqText;
            sec.Note.text = T(noteKey);
        }
    }
}
