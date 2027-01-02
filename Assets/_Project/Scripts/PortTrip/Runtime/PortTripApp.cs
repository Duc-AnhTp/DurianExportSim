using System.Collections.Generic;
using Game.PortTrip.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.PortTrip.Runtime
{
    public sealed class PortTripApp : MonoBehaviour
    {
        [Header("Serialized Shader & Font Refs (assigned by PortTripSceneBuilder)")]
        public TMP_FontAsset PrimaryBundledFont;
        public Material StandardMaterialTemplate;
        public Material TransparentMaterialTemplate;
        public Sprite SchoolLogoSprite;

        public PortTripState TripState { get; } = new PortTripState();
        public PortTripWorldBuilder World { get; private set; }
        public PortTripTruckController Truck { get; private set; }
        public PortTripCameraController CamCtrl { get; private set; }
        public PortTripAudio Audio { get; private set; }
        public string LastSessionCode { get; private set; } = "";
        public TripComparison LastComparison { get; private set; }
        public bool IsTouchControlsVisible { get; private set; } = true;
        public bool IsSummaryOpen => _summaryOverlay != null && _summaryOverlay.activeSelf;
        public bool IsPauseOpen => _pauseOverlay != null && _pauseOverlay.activeSelf;
        public bool IsConfirmOpen => _confirmOverlay != null && _confirmOverlay.activeSelf;
        public bool IsHistoryOpen => _historyOverlay != null && _historyOverlay.activeSelf;
        public bool IsStartOpen => _startOverlay != null && _startOverlay.activeSelf;
        public bool IsQuarantineChoiceOpen => _qChoiceOverlay != null && _qChoiceOverlay.activeSelf;
        public bool IsDeliveringBannerOpen => _deliverBanner != null && _deliverBanner.activeSelf;
        public string LastToastText { get; private set; } = "";
        public TripKind SelectedTripKind => _selectedKind;
        public int HistorySaveCount { get; private set; }
        public GameObject CurrentFocusedObject => EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;

        TMP_FontAsset _font;
        Canvas _canvas;

        // Overlays
        GameObject _startOverlay;
        GameObject _hudOverlay;
        GameObject _touchGroup;
        GameObject _pauseOverlay;
        GameObject _confirmOverlay;
        GameObject _summaryOverlay;
        GameObject _historyOverlay;
        GameObject _qChoiceOverlay;
        GameObject _deliverBanner;
        GameObject _focusRing;
        RectTransform _focusRingRt;
        GameObject _focusBeforeConfirm;
        GameObject _toastObj;
        TextMeshProUGUI _toastText;
        float _toastTimer;
        string _toastKey;
        object[] _toastArgs;
        float _deliverTimer;
        bool _deliverySaved;
        bool _noFocusPauseFlag;
        int _lastLaneFrame = -10;
        int _lastDeliverSkipFrame = -10;
        int _lastPauseToggleFrame = -10;
        string _pauseCustomTitle;
        int _deliverStartFrame = -10;

        // Start screen refs
        TextMeshProUGUI _startTitle, _startSub, _startUnit, _startRoute, _startCtrlHint, _scenarioLabel;
        TextMeshProUGUI _startStudentName, _startStudentId;
        TextMeshProUGUI _sumStudentLine;
        TextMeshProUGUI _cardATitle, _cardABadge, _cardAMetrics, _cardAHistNote;
        TextMeshProUGUI _cardBTitle, _cardBBadge, _cardBMetrics, _cardBHistNote;
        Button _btnModeAuto, _btnD30, _btnD60, _btnTripStd, _btnTripRush, _btnSignA, _btnSignB, _btnStartHist, _btnStartExit, _btnFullscreenGlobal, _btnZhGlobal, _btnViGlobal;

        // Quarantine Rush 2-lane choice refs
        TextMeshProUGUI _qChoiceTitle, _qChoiceInfo, _qChoiceHint;
        Button _btnLaneReg, _btnLanePri;
        TextMeshProUGUI _deliverBannerText;

        // HUD refs
        TextMeshProUGUI _hudContract, _hudTimer, _hudNext, _hudStats, _hudSpeed;
        Button _btnHudPause, _btnHudRestart, _btnHudUnstuck, _btnHudTouch, _btnHudMute;

        // Pause refs
        TextMeshProUGUI _pauseTitle;
        Button _btnResume, _btnPauseRestart, _btnPauseSelect, _btnPauseExit;

        // Confirm refs
        TextMeshProUGUI _confirmTitle;
        Button _btnConfirmCancel, _btnConfirmYes;
        System.Action _confirmAction;

        // Summary refs
        TextMeshProUGUI _sumTitle, _sumSession, _sumScore, _sumDriveBadge, _sumCollisionStat;
        TextMeshProUGUI _sumHeaderMetric, _sumHeaderA30, _sumHeaderA60, _sumHeaderB;
        TextMeshProUGUI _sumBadgeA30, _sumBadgeA60, _sumBadgeB;
        TextMeshProUGUI _sumBodyMetric, _sumBodyA30, _sumBodyA60, _sumBodyB;
        TextMeshProUGUI _sumChartTitle, _sumReasonTitle, _sumReasonBody, _sumAcctNote;
        PortTripCashChart _cashChart;
        Button _btnSumAgain, _btnSumChange, _btnSumHist, _btnSumExit;

        // History refs
        TextMeshProUGUI _histTitle, _histEmpty;
        RectTransform _histContent;
        Button _btnHistBack, _btnHistClear;

        PaymentMode _selectedMode = PaymentMode.UncertainPlay; // Mặc định: tự chơi chưa rõ ngày thu!
        TripKind _selectedKind = TripKind.Standard;            // Mặc định: Chuyến thường 90s; Gấp 45s là tùy chọn!
        PaymentScenario _selectedScenario = PaymentScenario.OnTimeDay30;
        readonly System.Random _paymentRng = new System.Random();
        bool _fromHistoryPreview;
        bool _truckPausedFlag;
        int _lastSignFrame = -10;
        public PaymentMode SelectedMode => _selectedMode;
        public string ActiveToastText => (_toastObj != null && _toastObj.activeSelf && _toastText != null) ? _toastText.text : "";
        public int SignClickCount { get; private set; }

        void Awake()
        {
            PortTripWindowManager.ApplyDefaultWindowedIfNoScreenArg();
            foreach (var arg in System.Environment.GetCommandLineArgs())
            {
                if (arg == "-qa-no-focus-pause") _noFocusPauseFlag = true;
            }
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            PortTripLoc.Current = LangCode.ZH; // Mặc định ZH theo đặc tả!
            _font = PortTripFontProvider.GetUiFont(PrimaryBundledFont);
            Audio = gameObject.AddComponent<PortTripAudio>();

            // Build 3D World
            var worldGo = new GameObject("PortTripWorld");
            World = worldGo.AddComponent<PortTripWorldBuilder>();
            World.StandardMaterialTemplate = StandardMaterialTemplate;
            World.TransparentMaterialTemplate = TransparentMaterialTemplate;
            World.BuildWorld(_font);
            World.OnCheckpointTriggered = HandleCheckpoint;

            // Build 3D Truck
            var truckGo = new GameObject("DurianTruck");
            Truck = truckGo.AddComponent<PortTripTruckController>();
            Truck.Initialize(World.TruckSpawnPos, World.TruckSpawnRot, World.RoadRecoveryPoints, StandardMaterialTemplate);
            Truck.OnPhysicalCollision += HandlePhysicalCollision;
            Truck.OnWallSeparated += wallName => TripState.NotifyWallSeparated(wallName);
            Truck.OnUnstuckUsed += () =>
            {
                Audio.Play(PortSfx.Unstuck, 0.7f);
                ShowToastKey("toast_unstuck", PortTripUiTheme.Teal, 2.2f);
            };

            // Setup Camera
            var cam = Camera.main;
            if (cam == null)
            {
                var cg = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                cg.tag = "MainCamera";
                cam = cg.GetComponent<Camera>();
            }
            if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            CamCtrl = cam.gameObject.GetComponent<PortTripCameraController>() ?? cam.gameObject.AddComponent<PortTripCameraController>();
            CamCtrl.Target = Truck.transform;
            CamCtrl.Truck = Truck;
            CamCtrl.OrbitMode = true;

            BuildCanvasAndScreens();
            RefreshAllStrings();
            ShowStartScreen();
        }

        void BuildCanvasAndScreens()
        {
            var canvasGo = new GameObject("PortTripCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 10;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var root = canvasGo.transform;
            BuildStartOverlay(root);
            BuildHudOverlay(root);
            BuildDeliveryBanner(root);
            BuildSummaryOverlay(root);
            BuildHistoryOverlay(root);
            BuildQuarantineChoiceOverlay(root);
            BuildPauseOverlay(root);
            BuildConfirmOverlay(root);
            BuildGlobalLangBar(root);
            BuildToast(root);
            BuildFocusRing(root);
        }

        void BuildGlobalLangBar(Transform root)
        {
            var bar = PortTripUiTheme.Panel(root, "LangBarGlobal", PortTripUiTheme.CreamPaper, true, false);
            PortTripUiTheme.Rect(bar, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-282f, -52f), new Vector2(-14f, -10f));
            var h = bar.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(5, 5, 4, 4);
            h.spacing = 5;
            h.childControlHeight = h.childControlWidth = true;
            h.childForceExpandWidth = h.childForceExpandHeight = true;

            _btnFullscreenGlobal = PortTripUiTheme.MakeButton(bar.transform, _font, "BtnFullscreen", "", PortTripUiTheme.CreamCard, PortTripUiTheme.Ink, 13.5f, ToggleFullscreen);
            _btnZhGlobal = PortTripUiTheme.MakeButton(bar.transform, _font, "BtnLangZH", "中文", PortTripUiTheme.Emerald, Color.white, 15.5f, () => SetLanguage(LangCode.ZH));
            _btnViGlobal = PortTripUiTheme.MakeButton(bar.transform, _font, "BtnLangVI", "VI", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 15.5f, () => SetLanguage(LangCode.VI));
        }

        void BuildFocusRing(Transform root)
        {
            _focusRing = new GameObject("FocusRing", typeof(RectTransform));
            _focusRing.transform.SetParent(root, false);
            _focusRingRt = _focusRing.GetComponent<RectTransform>();
            _focusRingRt.anchorMin = new Vector2(0.5f, 0.5f);
            _focusRingRt.anchorMax = new Vector2(0.5f, 0.5f);
            _focusRingRt.pivot = new Vector2(0.5f, 0.5f);

            Color ringCol = new Color(0.04f, 0.42f, 0.68f, 0.95f);
            float t = 3.2f;
            MakeEdge(_focusRing.transform, "Top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(-t, -t), new Vector2(t, t), ringCol);
            MakeEdge(_focusRing.transform, "Bottom", new Vector2(0, 0), new Vector2(1, 0), new Vector2(-t, -t), new Vector2(t, t), ringCol);
            MakeEdge(_focusRing.transform, "Left", new Vector2(0, 0), new Vector2(0, 1), new Vector2(-t, 0), new Vector2(t, 0), ringCol);
            MakeEdge(_focusRing.transform, "Right", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-t, 0), new Vector2(t, 0), ringCol);
            _focusRing.SetActive(false);
        }

        static void MakeEdge(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            PortTripUiTheme.Rect(go, aMin, aMax, oMin, oMax);
            var img = go.GetComponent<Image>();
            img.color = col;
            img.raycastTarget = false;
        }

        void BuildQuarantineChoiceOverlay(Transform root)
        {
            _qChoiceOverlay = PortTripUiTheme.Panel(root, "QuarantineChoiceOverlay", PortTripUiTheme.Scrim, false, true);
            PortTripUiTheme.Stretch(_qChoiceOverlay);

            var card = PortTripUiTheme.Card(_qChoiceOverlay.transform, "QChoiceCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Teal, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-430f, -150f), new Vector2(430f, 150f));

            _qChoiceTitle = PortTripUiTheme.Label(card.transform, _font, "", 22f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_qChoiceTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -64), new Vector2(-24, -18));

            _qChoiceInfo = PortTripUiTheme.Label(card.transform, _font, "", 16.5f, FontStyles.Bold, PortTripUiTheme.GoldDark, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_qChoiceInfo.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -116), new Vector2(-24, -66));

            _btnLaneReg = PortTripUiTheme.MakeButton(card.transform, _font, "BtnLaneRegular", "", PortTripUiTheme.Emerald, Color.white, 17f, () => ChooseQuarantineLane(QuarantineLane.Regular));
            PortTripUiTheme.Rect(_btnLaneReg.gameObject, new Vector2(0.04f, 0.24f), new Vector2(0.485f, 0.56f), Vector2.zero, Vector2.zero);

            _btnLanePri = PortTripUiTheme.MakeButton(card.transform, _font, "BtnLanePriority", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 17f, () => ChooseQuarantineLane(QuarantineLane.Priority));
            PortTripUiTheme.Rect(_btnLanePri.gameObject, new Vector2(0.515f, 0.24f), new Vector2(0.96f, 0.56f), Vector2.zero, Vector2.zero);

            _qChoiceHint = PortTripUiTheme.Label(card.transform, _font, "", 13.5f, FontStyles.Italic, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_qChoiceHint.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 16), new Vector2(-24, 54));

            _qChoiceOverlay.SetActive(false);
        }

        void BuildDeliveryBanner(Transform root)
        {
            _deliverBanner = PortTripUiTheme.Card(root, "DeliveryBanner", PortTripUiTheme.CreamPaper, PortTripUiTheme.Gold, 3f);
            PortTripUiTheme.Rect(_deliverBanner, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-420f, 34f), new Vector2(420f, 96f));
            var btn = _deliverBanner.AddComponent<Button>();
            btn.onClick.AddListener(() => { if (IsDeliveringBannerOpen && Time.frameCount != _deliverStartFrame) FinishDeliveryToSummary(); });

            _deliverBannerText = PortTripUiTheme.Label(_deliverBanner.transform, _font, "", 19f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Stretch(_deliverBannerText.gameObject, 12f);
            _deliverBanner.SetActive(false);
        }

        void BuildStartOverlay(Transform root)
        {
            _startOverlay = PortTripUiTheme.Panel(root, "StartOverlay", PortTripUiTheme.ScrimSoft, false, true);
            PortTripUiTheme.Stretch(_startOverlay);

            var card = PortTripUiTheme.Card(_startOverlay.transform, "StartLedger", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-565f, -315f), new Vector2(565f, 305f));

            // School / Student Identity Badge (top-left inside StartLedger, royal blue matching logo!)
            Color logoBlue = PortTripUiTheme.Hex("#0A4F8A");
            Color logoNavy = PortTripUiTheme.Hex("#0B355C");
            Color logoIvory = PortTripUiTheme.Hex("#FCFCFA");
            var idBadge = PortTripUiTheme.Card(card.transform, "StartIdentityBadge", logoIvory, logoBlue, 2.2f);
            PortTripUiTheme.Rect(idBadge, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -110), new Vector2(340, -10));

            var logoGo = new GameObject("StartSchoolLogo", typeof(RectTransform), typeof(Image));
            logoGo.transform.SetParent(idBadge.transform, false);
            PortTripUiTheme.Rect(logoGo, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, -42), new Vector2(92, 42));
            var logoImg = logoGo.GetComponent<Image>();
            logoImg.sprite = SchoolLogoSprite;
            logoImg.preserveAspect = true;
            logoImg.raycastTarget = false;
            logoImg.color = Color.white;

            _startStudentName = PortTripUiTheme.Label(idBadge.transform, _font, "", 16.5f, FontStyles.Bold, logoNavy, TextAlignmentOptions.MidlineLeft, false);
            _startStudentName.enableAutoSizing = true;
            _startStudentName.fontSizeMin = 12.5f;
            _startStudentName.fontSizeMax = 16.5f;
            PortTripUiTheme.Rect(_startStudentName.gameObject, new Vector2(0, 0.48f), new Vector2(1, 1), new Vector2(98, 0), new Vector2(-10, -10));
            _startStudentId = PortTripUiTheme.Label(idBadge.transform, _font, "", 15.5f, FontStyles.Bold, logoBlue, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_startStudentId.gameObject, new Vector2(0, 0), new Vector2(1, 0.52f), new Vector2(98, 10), new Vector2(-10, 0));

            // Header (shifted right to balance cleanly beside Identity Badge!)
            _startTitle = PortTripUiTheme.Label(card.transform, _font, "", 27f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_startTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(350, -54), new Vector2(-24, -10));

            _startSub = PortTripUiTheme.Label(card.transform, _font, "", 15.5f, FontStyles.Normal, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_startSub.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(350, -82), new Vector2(-24, -52));

            _startUnit = PortTripUiTheme.Label(card.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.GoldDark, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_startUnit.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(350, -110), new Vector2(-24, -84));

            // Payment Mode + Optional Rush Trip Bar
            var scenBar = PortTripUiTheme.Card(card.transform, "ScenarioBar", PortTripUiTheme.CreamCard, PortTripUiTheme.BorderSoft, 1.5f);
            PortTripUiTheme.Rect(scenBar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -162), new Vector2(-28, -118));
            _scenarioLabel = PortTripUiTheme.Label(scenBar.transform, _font, "", 13f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_scenarioLabel.gameObject, new Vector2(0, 0), new Vector2(0.145f, 1), new Vector2(12, 0), new Vector2(-2, 0));

            _btnModeAuto = PortTripUiTheme.MakeButton(scenBar.transform, _font, "BtnModeAuto", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 12.8f, () => SelectPaymentMode(PaymentMode.UncertainPlay));
            PortTripUiTheme.Rect(_btnModeAuto.gameObject, new Vector2(0.145f, 0.14f), new Vector2(0.395f, 0.86f), new Vector2(2, 0), new Vector2(-3, 0));

            _btnD30 = PortTripUiTheme.MakeButton(scenBar.transform, _font, "BtnScenarioD30", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 12.8f, () => SelectPaymentMode(PaymentMode.DemoDay30));
            PortTripUiTheme.Rect(_btnD30.gameObject, new Vector2(0.395f, 0.14f), new Vector2(0.555f, 0.86f), new Vector2(2, 0), new Vector2(-3, 0));

            _btnD60 = PortTripUiTheme.MakeButton(scenBar.transform, _font, "BtnScenarioD60", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 12.8f, () => SelectPaymentMode(PaymentMode.DemoDay60));
            PortTripUiTheme.Rect(_btnD60.gameObject, new Vector2(0.555f, 0.14f), new Vector2(0.715f, 0.86f), new Vector2(2, 0), new Vector2(-4, 0));

            var divGo = PortTripUiTheme.Panel(scenBar.transform, "ModeDivider", PortTripUiTheme.BorderSoft, false, false);
            PortTripUiTheme.Rect(divGo, new Vector2(0.722f, 0.22f), new Vector2(0.724f, 0.78f), Vector2.zero, Vector2.zero);

            _btnTripStd = PortTripUiTheme.MakeButton(scenBar.transform, _font, "BtnTripStandard", "", PortTripUiTheme.Teal, Color.white, 12.5f, () => SelectTripKind(TripKind.Standard));
            PortTripUiTheme.Rect(_btnTripStd.gameObject, new Vector2(0.732f, 0.14f), new Vector2(0.858f, 0.86f), new Vector2(2, 0), new Vector2(-3, 0));

            _btnTripRush = PortTripUiTheme.MakeButton(scenBar.transform, _font, "BtnTripRush", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 12.5f, () => SelectTripKind(TripKind.Rush));
            PortTripUiTheme.Rect(_btnTripRush.gameObject, new Vector2(0.858f, 0.14f), new Vector2(0.99f, 0.86f), new Vector2(2, 0), new Vector2(-2, 0));

            // Side-by-side Contract Cards A & B
            var cardA = PortTripUiTheme.Card(card.transform, "ContractCardA", PortTripUiTheme.CreamCard, PortTripUiTheme.HighlightA, 2.5f);
            PortTripUiTheme.Rect(cardA, new Vector2(0, 0), new Vector2(0.49f, 1), new Vector2(28, 114), new Vector2(-8, -174));
            _cardATitle = PortTripUiTheme.Label(cardA.transform, _font, "", 22f, FontStyles.Bold, PortTripUiTheme.HighlightA, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_cardATitle.gameObject, new Vector2(0, 1), new Vector2(0.68f, 1), new Vector2(18, -46), new Vector2(-4, -8));
            _cardABadge = PortTripUiTheme.Label(cardA.transform, _font, "", 12.5f, FontStyles.Bold, PortTripUiTheme.GoldDark, TextAlignmentOptions.MidlineRight, false);
            PortTripUiTheme.Rect(_cardABadge.gameObject, new Vector2(0.55f, 1), new Vector2(1, 1), new Vector2(0, -44), new Vector2(-16, -10));
            _cardAMetrics = PortTripUiTheme.Label(cardA.transform, _font, "", 15f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.TopLeft, true);
            PortTripUiTheme.Rect(_cardAMetrics.gameObject, new Vector2(0, 0), new Vector2(1, 1), new Vector2(18, 92), new Vector2(-18, -48));
            _cardAHistNote = PortTripUiTheme.Label(cardA.transform, _font, "", 12.5f, FontStyles.Italic, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_cardAHistNote.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(18, 66), new Vector2(-18, 90));
            _btnSignA = PortTripUiTheme.MakeButton(cardA.transform, _font, "BtnSignA", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 19f, () => OnSignButtonClicked(ContractId.A));
            PortTripUiTheme.Rect(_btnSignA.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(18, 14), new Vector2(-18, 62));

            var cardB = PortTripUiTheme.Card(card.transform, "ContractCardB", PortTripUiTheme.EmeraldTint, PortTripUiTheme.HighlightB, 2.5f);
            PortTripUiTheme.Rect(cardB, new Vector2(0.51f, 0), new Vector2(1, 1), new Vector2(8, 114), new Vector2(-28, -174));
            _cardBTitle = PortTripUiTheme.Label(cardB.transform, _font, "", 22f, FontStyles.Bold, PortTripUiTheme.HighlightB, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_cardBTitle.gameObject, new Vector2(0, 1), new Vector2(0.68f, 1), new Vector2(18, -46), new Vector2(-4, -8));
            _cardBBadge = PortTripUiTheme.Label(cardB.transform, _font, "", 12.5f, FontStyles.Bold, PortTripUiTheme.Emerald, TextAlignmentOptions.MidlineRight, false);
            PortTripUiTheme.Rect(_cardBBadge.gameObject, new Vector2(0.55f, 1), new Vector2(1, 1), new Vector2(0, -44), new Vector2(-16, -10));
            _cardBMetrics = PortTripUiTheme.Label(cardB.transform, _font, "", 15f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.TopLeft, true);
            PortTripUiTheme.Rect(_cardBMetrics.gameObject, new Vector2(0, 0), new Vector2(1, 1), new Vector2(18, 92), new Vector2(-18, -48));
            _cardBHistNote = PortTripUiTheme.Label(cardB.transform, _font, "", 12.5f, FontStyles.Italic, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_cardBHistNote.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(18, 66), new Vector2(-18, 90));
            _btnSignB = PortTripUiTheme.MakeButton(cardB.transform, _font, "BtnSignB", "", PortTripUiTheme.Emerald, Color.white, 19f, () => OnSignButtonClicked(ContractId.B));
            PortTripUiTheme.Rect(_btnSignB.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(18, 14), new Vector2(-18, 62));

            // Footer: route preview, controls hint, History + Exit buttons
            _startRoute = PortTripUiTheme.Label(card.transform, _font, "", 14.5f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_startRoute.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(28, 76), new Vector2(-28, 104));

            _startCtrlHint = PortTripUiTheme.Label(card.transform, _font, "", 13f, FontStyles.Normal, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_startCtrlHint.gameObject, new Vector2(0, 0), new Vector2(0.70f, 0), new Vector2(28, 22), new Vector2(-10, 62));

            _btnStartHist = PortTripUiTheme.MakeButton(card.transform, _font, "BtnStartHistory", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 15.5f, OpenHistory);
            PortTripUiTheme.Rect(_btnStartHist.gameObject, new Vector2(0.71f, 0), new Vector2(0.845f, 0), new Vector2(0, 18), new Vector2(-6, 62));

            _btnStartExit = PortTripUiTheme.MakeButton(card.transform, _font, "BtnStartExit", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 15.5f, () => OpenConfirmQuit());
            PortTripUiTheme.Rect(_btnStartExit.gameObject, new Vector2(0.855f, 0), new Vector2(1, 0), new Vector2(0, 18), new Vector2(-28, 62));
        }

        void BuildHudOverlay(Transform root)
        {
            _hudOverlay = new GameObject("HudOverlay", typeof(RectTransform));
            _hudOverlay.transform.SetParent(root, false);
            PortTripUiTheme.Stretch(_hudOverlay);

            // Top left info bar (leaves top-right clear for global Fullscreen + LangBar!)
            var topBar = PortTripUiTheme.Card(_hudOverlay.transform, "HudTopBar", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 2f);
            PortTripUiTheme.Rect(topBar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(14, -74), new Vector2(-296, -10));

            _hudContract = PortTripUiTheme.Label(topBar.transform, _font, "", 15.5f, FontStyles.Bold, PortTripUiTheme.HighlightA, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_hudContract.gameObject, new Vector2(0, 0.48f), new Vector2(0.14f, 1), new Vector2(14, -2), new Vector2(-2, -2));

            _hudTimer = PortTripUiTheme.Label(topBar.transform, _font, "", 16.5f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_hudTimer.gameObject, new Vector2(0.14f, 0.48f), new Vector2(0.47f, 1), new Vector2(2, -2), new Vector2(-2, -2));

            _hudNext = PortTripUiTheme.Label(topBar.transform, _font, "", 15.5f, FontStyles.Bold, PortTripUiTheme.Emerald, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_hudNext.gameObject, new Vector2(0, 0), new Vector2(0.47f, 0.52f), new Vector2(14, 2), new Vector2(-2, 2));

            _hudStats = PortTripUiTheme.Label(topBar.transform, _font, "", 13f, FontStyles.Normal, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_hudStats.gameObject, new Vector2(0.47f, 0), new Vector2(0.61f, 0.52f), new Vector2(2, 2), new Vector2(-2, 2));

            _hudSpeed = PortTripUiTheme.Label(topBar.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_hudSpeed.gameObject, new Vector2(0.47f, 0.48f), new Vector2(0.61f, 1), new Vector2(2, -2), new Vector2(-2, -2));

            // Compact action buttons right side of HUD bar (generous width for VI labels!)
            var actions = new GameObject("HudButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            actions.transform.SetParent(topBar.transform, false);
            PortTripUiTheme.Rect(actions, new Vector2(0.60f, 0.14f), new Vector2(1, 0.86f), new Vector2(0, 0), new Vector2(-10, 0));
            var hl = actions.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 5;
            hl.childControlHeight = hl.childControlWidth = true;
            hl.childForceExpandWidth = hl.childForceExpandHeight = true;

            _btnHudUnstuck = PortTripUiTheme.MakeButton(actions.transform, _font, "BtnUnstuck", "", PortTripUiTheme.CreamCard, PortTripUiTheme.Ink, 12f, () => Truck.UnstuckToNearestRoad());
            _btnHudRestart = PortTripUiTheme.MakeButton(actions.transform, _font, "BtnHudRestart", "", PortTripUiTheme.CreamCard, PortTripUiTheme.Ink, 12f, RestartTrip);
            _btnHudTouch = PortTripUiTheme.MakeButton(actions.transform, _font, "BtnHudTouch", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 12f, ToggleTouchControls);
            _btnHudMute = PortTripUiTheme.MakeButton(actions.transform, _font, "BtnHudMute", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 12f, ToggleMute);
            _btnHudPause = PortTripUiTheme.MakeButton(actions.transform, _font, "BtnHudPause", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 12.5f, () => SetPaused(true));

            // Large Windows Multi-Touch On-Screen Controls (Left/Right bottom-left; Rev/Gas bottom-right)
            _touchGroup = new GameObject("TouchControls", typeof(RectTransform));
            _touchGroup.transform.SetParent(_hudOverlay.transform, false);
            PortTripUiTheme.Stretch(_touchGroup);

            AddTouchPad(_touchGroup.transform, "TouchLeft", TouchAction.Left, new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 24), new Vector2(128, 120), "touch_left");
            AddTouchPad(_touchGroup.transform, "TouchRight", TouchAction.Right, new Vector2(0, 0), new Vector2(0, 0), new Vector2(146, 24), new Vector2(250, 120), "touch_right");
            AddTouchPad(_touchGroup.transform, "TouchRev", TouchAction.Reverse, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-264, 24), new Vector2(-152, 120), "touch_rev");
            AddTouchPad(_touchGroup.transform, "TouchGas", TouchAction.Gas, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-136, 24), new Vector2(-24, 136), "touch_gas");
        }

        void AddTouchPad(Transform parent, string name, TouchAction action, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, string labelKey)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(PortTripTouchControl));
            go.transform.SetParent(parent, false);
            PortTripUiTheme.Rect(go, aMin, aMax, oMin, oMax);
            var img = go.GetComponent<Image>();
            img.sprite = PortTripUiTheme.CardSprite();
            img.type = Image.Type.Sliced;
            img.color = new Color(1f, 0.98f, 0.90f, 0.86f);
            img.raycastTarget = true;

            var ctrl = go.GetComponent<PortTripTouchControl>();
            ctrl.Action = action;
            ctrl.State = Truck.TouchState;
            ctrl.Visual = img;

            var lbl = PortTripUiTheme.Label(go.transform, _font, PortTripLoc.T(labelKey), 24f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            lbl.name = labelKey;
            PortTripUiTheme.Stretch(lbl.gameObject);
        }

        void BuildPauseOverlay(Transform root)
        {
            _pauseOverlay = PortTripUiTheme.Panel(root, "PauseOverlay", PortTripUiTheme.Scrim, false, true);
            PortTripUiTheme.Stretch(_pauseOverlay);

            var card = PortTripUiTheme.Card(_pauseOverlay.transform, "PauseCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-260f, -195f), new Vector2(260f, 195f));

            var body = new GameObject("PauseBody", typeof(RectTransform), typeof(VerticalLayoutGroup));
            body.transform.SetParent(card.transform, false);
            PortTripUiTheme.Stretch(body, 0f);
            var v = body.GetComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(30, 30, 26, 26);
            v.spacing = 14;
            v.childControlHeight = v.childControlWidth = true;
            v.childForceExpandWidth = v.childForceExpandHeight = true;

            _pauseTitle = PortTripUiTheme.Label(body.transform, _font, "", 20f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            _btnResume = PortTripUiTheme.MakeButton(body.transform, _font, "BtnResume", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 19f, () => SetPaused(false));
            _btnPauseRestart = PortTripUiTheme.MakeButton(body.transform, _font, "BtnPauseRestart", "", PortTripUiTheme.CreamCard, PortTripUiTheme.Ink, 18f, () => { SetPaused(false); RestartTrip(); });
            _btnPauseSelect = PortTripUiTheme.MakeButton(body.transform, _font, "BtnPauseSelect", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 18f, () => OpenConfirm(PortTripLoc.T("confirm_leave_title"), ReturnToSelect));
            _btnPauseExit = PortTripUiTheme.MakeButton(body.transform, _font, "BtnPauseExit", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 18f, OpenConfirmQuit);

            _pauseOverlay.SetActive(false);
        }

        void BuildConfirmOverlay(Transform root)
        {
            _confirmOverlay = PortTripUiTheme.Panel(root, "ConfirmOverlay", PortTripUiTheme.Scrim, false, true);
            PortTripUiTheme.Stretch(_confirmOverlay);

            var card = PortTripUiTheme.Card(_confirmOverlay.transform, "ConfirmCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Crimson, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-280f, -110f), new Vector2(280f, 110f));

            _confirmTitle = PortTripUiTheme.Label(card.transform, _font, "", 20f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_confirmTitle.gameObject, new Vector2(0, 0.45f), new Vector2(1, 1), new Vector2(24, 6), new Vector2(-24, -18));

            _btnConfirmCancel = PortTripUiTheme.MakeButton(card.transform, _font, "BtnConfirmCancel", "", PortTripUiTheme.Emerald, Color.white, 19f, CloseConfirm);
            PortTripUiTheme.Rect(_btnConfirmCancel.gameObject, new Vector2(0.06f, 0.14f), new Vector2(0.48f, 0.44f), Vector2.zero, Vector2.zero);

            _btnConfirmYes = PortTripUiTheme.MakeButton(card.transform, _font, "BtnConfirmYes", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 18f, () =>
            {
                var act = _confirmAction;
                CloseConfirm();
                act?.Invoke();
            });
            PortTripUiTheme.Rect(_btnConfirmYes.gameObject, new Vector2(0.52f, 0.14f), new Vector2(0.94f, 0.44f), Vector2.zero, Vector2.zero);

            _confirmOverlay.SetActive(false);
        }

        void BuildSummaryOverlay(Transform root)
        {
            _summaryOverlay = PortTripUiTheme.Panel(root, "SummaryOverlay", PortTripUiTheme.Scrim, false, true);
            PortTripUiTheme.Stretch(_summaryOverlay);

            var card = PortTripUiTheme.Card(_summaryOverlay.transform, "SummaryLedger", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-590f, -330f), new Vector2(590f, 325f));

            _sumTitle = PortTripUiTheme.Label(card.transform, _font, "", 24f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_sumTitle.gameObject, new Vector2(0, 1), new Vector2(0.68f, 1), new Vector2(24, -48), new Vector2(0, -10));

            _sumSession = PortTripUiTheme.Label(card.transform, _font, "", 13f, FontStyles.Normal, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineRight, false);
            PortTripUiTheme.Rect(_sumSession.gameObject, new Vector2(0.56f, 1), new Vector2(1, 1), new Vector2(0, -44), new Vector2(-24, -12));

            // Highlight banner: Score & Driving status
            var scoreBox = PortTripUiTheme.Card(card.transform, "ScoreBanner", PortTripUiTheme.EmeraldTint, PortTripUiTheme.Emerald, 2f);
            PortTripUiTheme.Rect(scoreBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -102), new Vector2(-24, -54));
            _sumScore = PortTripUiTheme.Label(scoreBox.transform, _font, "", 17f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            _sumScore.enableAutoSizing = true;
            _sumScore.fontSizeMin = 12.5f;
            _sumScore.fontSizeMax = 17.5f;
            PortTripUiTheme.Rect(_sumScore.gameObject, new Vector2(0, 0), new Vector2(0.56f, 1), new Vector2(16, 0), new Vector2(-8, 0));
            _sumDriveBadge = PortTripUiTheme.Label(scoreBox.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.Emerald, TextAlignmentOptions.MidlineRight, false);
            _sumDriveBadge.enableAutoSizing = true;
            _sumDriveBadge.fontSizeMin = 11.5f;
            _sumDriveBadge.fontSizeMax = 14f;
            PortTripUiTheme.Rect(_sumDriveBadge.gameObject, new Vector2(0.56f, 0), new Vector2(1, 1), new Vector2(8, 0), new Vector2(-16, 0));

            // Left Half: Side-by-side comparison table (Metric | A Day 30 | A Day 60 | B Day 0)
            var table = PortTripUiTheme.Card(card.transform, "CompareTable", PortTripUiTheme.CreamCard, PortTripUiTheme.BorderSoft, 1.5f);
            PortTripUiTheme.Rect(table, new Vector2(0, 0), new Vector2(0.56f, 1), new Vector2(24, 162), new Vector2(-8, -112));

            _sumHeaderMetric = PortTripUiTheme.Label(table.transform, _font, "", 13f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_sumHeaderMetric.gameObject, new Vector2(0, 1), new Vector2(0.38f, 1), new Vector2(12, -46), new Vector2(-2, -6));
            _sumHeaderA30 = PortTripUiTheme.Label(table.transform, _font, "", 12.5f, FontStyles.Bold, PortTripUiTheme.HighlightA, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_sumHeaderA30.gameObject, new Vector2(0.38f, 1), new Vector2(0.59f, 1), new Vector2(2, -28), new Vector2(-2, -6));
            _sumBadgeA30 = PortTripUiTheme.Label(table.transform, _font, "", 11f, FontStyles.Bold, PortTripUiTheme.GoldDark, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_sumBadgeA30.gameObject, new Vector2(0.38f, 1), new Vector2(0.59f, 1), new Vector2(0, -48), new Vector2(0, -26));

            _sumHeaderA60 = PortTripUiTheme.Label(table.transform, _font, "", 12.5f, FontStyles.Bold, PortTripUiTheme.HighlightA60, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_sumHeaderA60.gameObject, new Vector2(0.59f, 1), new Vector2(0.80f, 1), new Vector2(2, -28), new Vector2(-2, -6));
            _sumBadgeA60 = PortTripUiTheme.Label(table.transform, _font, "", 11f, FontStyles.Bold, PortTripUiTheme.Crimson, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_sumBadgeA60.gameObject, new Vector2(0.59f, 1), new Vector2(0.80f, 1), new Vector2(0, -48), new Vector2(0, -26));

            _sumHeaderB = PortTripUiTheme.Label(table.transform, _font, "", 12.5f, FontStyles.Bold, PortTripUiTheme.HighlightB, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_sumHeaderB.gameObject, new Vector2(0.80f, 1), new Vector2(1.00f, 1), new Vector2(2, -28), new Vector2(-6, -6));
            _sumBadgeB = PortTripUiTheme.Label(table.transform, _font, "", 11f, FontStyles.Bold, PortTripUiTheme.Emerald, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_sumBadgeB.gameObject, new Vector2(0.80f, 1), new Vector2(1.00f, 1), new Vector2(0, -48), new Vector2(-6, -26));

            _sumBodyMetric = PortTripUiTheme.Label(table.transform, _font, "", 13f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.TopLeft, false);
            _sumBodyMetric.lineSpacing = 14f;
            PortTripUiTheme.Rect(_sumBodyMetric.gameObject, new Vector2(0, 0), new Vector2(0.41f, 1), new Vector2(12, 118), new Vector2(-2, -52));
            _sumBodyA30 = PortTripUiTheme.Label(table.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.HighlightA, TextAlignmentOptions.Top, false);
            _sumBodyA30.lineSpacing = 14f;
            PortTripUiTheme.Rect(_sumBodyA30.gameObject, new Vector2(0.38f, 0), new Vector2(0.59f, 1), new Vector2(0, 118), new Vector2(0, -52));
            _sumBodyA60 = PortTripUiTheme.Label(table.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.HighlightA60, TextAlignmentOptions.Top, false);
            _sumBodyA60.lineSpacing = 14f;
            PortTripUiTheme.Rect(_sumBodyA60.gameObject, new Vector2(0.59f, 0), new Vector2(0.80f, 1), new Vector2(0, 118), new Vector2(0, -52));
            _sumBodyB = PortTripUiTheme.Label(table.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.HighlightB, TextAlignmentOptions.Top, false);
            _sumBodyB.lineSpacing = 14f;
            PortTripUiTheme.Rect(_sumBodyB.gameObject, new Vector2(0.80f, 0), new Vector2(1.00f, 1), new Vector2(0, 118), new Vector2(-6, -52));

            // Compact Student Identity Strip inside open space below Final Profit & above Accounting Footnote!
            Color sLogoBlue = PortTripUiTheme.Hex("#0A4F8A");
            Color sLogoNavy = PortTripUiTheme.Hex("#0B355C");
            Color sLogoIvory = PortTripUiTheme.Hex("#FCFCFA");
            var sumIdStrip = PortTripUiTheme.Card(table.transform, "SummaryIdentityStrip", sLogoIvory, sLogoBlue, 1.8f);
            PortTripUiTheme.Rect(sumIdStrip, new Vector2(0, 0), new Vector2(1, 0), new Vector2(12, 46), new Vector2(-12, 116));

            var sLogoGo = new GameObject("SummarySchoolLogo", typeof(RectTransform), typeof(Image));
            sLogoGo.transform.SetParent(sumIdStrip.transform, false);
            PortTripUiTheme.Rect(sLogoGo, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, -29), new Vector2(68, 29));
            var sLogoImg = sLogoGo.GetComponent<Image>();
            sLogoImg.sprite = SchoolLogoSprite;
            sLogoImg.preserveAspect = true;
            sLogoImg.raycastTarget = false;
            sLogoImg.color = Color.white;

            _sumStudentLine = PortTripUiTheme.Label(sumIdStrip.transform, _font, "", 16.5f, FontStyles.Bold, sLogoNavy, TextAlignmentOptions.MidlineLeft, false);
            _sumStudentLine.enableAutoSizing = true;
            _sumStudentLine.fontSizeMin = 12.5f;
            _sumStudentLine.fontSizeMax = 16.5f;
            PortTripUiTheme.Rect(_sumStudentLine.gameObject, new Vector2(0, 0), new Vector2(1, 1), new Vector2(80, 0), new Vector2(-12, 0));

            _sumAcctNote = PortTripUiTheme.Label(table.transform, _font, "", 12f, FontStyles.Italic, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineLeft, true);
            PortTripUiTheme.Rect(_sumAcctNote.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(12, 4), new Vector2(-12, 42));

            // Right Half: Cash Flow Day 0 / 30 / 60 Chart
            var chartCard = PortTripUiTheme.Card(card.transform, "ChartCard", PortTripUiTheme.CreamCard, PortTripUiTheme.BorderSoft, 1.5f);
            PortTripUiTheme.Rect(chartCard, new Vector2(0.56f, 0), new Vector2(1, 1), new Vector2(8, 162), new Vector2(-24, -112));
            _sumChartTitle = PortTripUiTheme.Label(chartCard.transform, _font, "", 14f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_sumChartTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, -32), new Vector2(-10, -6));

            var chartGo = new GameObject("CashChart", typeof(RectTransform), typeof(CanvasRenderer), typeof(PortTripCashChart));
            chartGo.transform.SetParent(chartCard.transform, false);
            PortTripUiTheme.Rect(chartGo, new Vector2(0, 0), new Vector2(1, 1), new Vector2(10, 12), new Vector2(-12, -34));
            _cashChart = chartGo.GetComponent<PortTripCashChart>();
            _cashChart.color = Color.white;

            // Explanation Card (why ranking reverses + late drive vs capital fee)
            var reasonCard = PortTripUiTheme.Card(card.transform, "ReasonCard", PortTripUiTheme.CreamCard, PortTripUiTheme.Gold, 1.8f);
            PortTripUiTheme.Rect(reasonCard, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 66), new Vector2(-24, 154));
            _sumReasonTitle = PortTripUiTheme.Label(reasonCard.transform, _font, "", 14.5f, FontStyles.Bold, PortTripUiTheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_sumReasonTitle.gameObject, new Vector2(0, 1), new Vector2(0.45f, 1), new Vector2(14, -24), new Vector2(0, -4));
            _sumCollisionStat = PortTripUiTheme.Label(reasonCard.transform, _font, "", 12.5f, FontStyles.Normal, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineRight, false);
            PortTripUiTheme.Rect(_sumCollisionStat.gameObject, new Vector2(0.42f, 1), new Vector2(1, 1), new Vector2(0, -24), new Vector2(-14, -4));
            _sumReasonBody = PortTripUiTheme.Label(reasonCard.transform, _font, "", 13f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.TopLeft, true);
            PortTripUiTheme.Rect(_sumReasonBody.gameObject, new Vector2(0, 0), new Vector2(1, 1), new Vector2(14, 4), new Vector2(-14, -24));

            // Footer action buttons
            var btnBar = new GameObject("SummaryButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            btnBar.transform.SetParent(card.transform, false);
            PortTripUiTheme.Rect(btnBar, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 14), new Vector2(-24, 58));
            var bl = btnBar.GetComponent<HorizontalLayoutGroup>();
            bl.spacing = 14;
            bl.childControlHeight = bl.childControlWidth = true;
            bl.childForceExpandWidth = bl.childForceExpandHeight = true;

            _btnSumAgain = PortTripUiTheme.MakeButton(btnBar.transform, _font, "BtnSumAgain", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 17f, () => { Audio.Play(PortSfx.Click); RestartTrip(); });
            _btnSumChange = PortTripUiTheme.MakeButton(btnBar.transform, _font, "BtnSumChange", "", PortTripUiTheme.Emerald, Color.white, 17f, () => { Audio.Play(PortSfx.Click); ReturnToSelect(); });
            _btnSumHist = PortTripUiTheme.MakeButton(btnBar.transform, _font, "BtnSumHist", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 16.5f, OpenHistory);
            _btnSumExit = PortTripUiTheme.MakeButton(btnBar.transform, _font, "BtnSumExit", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 16.5f, OpenConfirmQuit);

            _summaryOverlay.SetActive(false);
        }

        void BuildHistoryOverlay(Transform root)
        {
            _historyOverlay = PortTripUiTheme.Panel(root, "HistoryOverlay", PortTripUiTheme.Scrim, false, true);
            PortTripUiTheme.Stretch(_historyOverlay);

            var card = PortTripUiTheme.Card(_historyOverlay.transform, "HistoryCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460f, -260f), new Vector2(460f, 260f));

            _histTitle = PortTripUiTheme.Label(card.transform, _font, "", 22f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_histTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -52), new Vector2(-24, -12));

            var scrollGo = new GameObject("ScrollArea", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            scrollGo.transform.SetParent(card.transform, false);
            PortTripUiTheme.Rect(scrollGo, new Vector2(0, 0), new Vector2(1, 1), new Vector2(24, 70), new Vector2(-24, -60));
            scrollGo.GetComponent<Image>().color = PortTripUiTheme.CreamCard;

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            _histContent = contentGo.GetComponent<RectTransform>();
            _histContent.anchorMin = new Vector2(0, 1);
            _histContent.anchorMax = new Vector2(1, 1);
            _histContent.pivot = new Vector2(0.5f, 1);
            _histContent.offsetMin = Vector2.zero;
            _histContent.offsetMax = Vector2.zero;
            var vl = contentGo.GetComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(10, 10, 10, 10);
            vl.spacing = 8;
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.viewport = scrollGo.GetComponent<RectTransform>();
            sr.content = _histContent;
            sr.horizontal = false;
            sr.vertical = true;

            _histEmpty = PortTripUiTheme.Label(scrollGo.transform, _font, "", 16f, FontStyles.Italic, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Stretch(_histEmpty.gameObject, 24f);

            _btnHistClear = PortTripUiTheme.MakeButton(card.transform, _font, "BtnHistClear", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 16f, () =>
            {
                OpenConfirm(PortTripLoc.T("confirm_clear_history"), () => { PortTripHistoryService.Clear(); PopulateHistory(); });
            });
            PortTripUiTheme.Rect(_btnHistClear.gameObject, new Vector2(0, 0), new Vector2(0.28f, 0), new Vector2(24, 16), new Vector2(0, 58));

            _btnHistBack = PortTripUiTheme.MakeButton(card.transform, _font, "BtnHistBack", "", PortTripUiTheme.Emerald, Color.white, 17f, CloseHistory);
            PortTripUiTheme.Rect(_btnHistBack.gameObject, new Vector2(0.72f, 0), new Vector2(1, 0), new Vector2(0, 16), new Vector2(-24, 58));

            _historyOverlay.SetActive(false);
        }

        void BuildToast(Transform root)
        {
            _toastObj = PortTripUiTheme.Card(root, "ToastBanner", PortTripUiTheme.CreamPaper, PortTripUiTheme.Gold, 2.5f);
            PortTripUiTheme.Rect(_toastObj, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-340f, -138f), new Vector2(340f, -86f));
            _toastText = PortTripUiTheme.Label(_toastObj.transform, _font, "", 17f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Stretch(_toastText.gameObject, 10f);
            _toastObj.SetActive(false);
        }

        // ============ PUBLIC FLOW ACTIONS ============

        public void SetLanguage(LangCode lang)
        {
            PortTripLoc.Current = lang;
            Audio?.Play(PortSfx.Switch, 0.7f);
            RefreshAllStrings();
            World?.RefreshSignLabels();
            // Re-translate any active toast banner immediately (fixes ZH->VI and VI->ZH stale toast bug!)
            if (_toastObj != null && _toastObj.activeSelf && !string.IsNullOrEmpty(_toastKey))
            {
                string refreshed = _toastArgs != null ? PortTripLoc.F(_toastKey, _toastArgs) : PortTripLoc.T(_toastKey);
                _toastText.text = refreshed;
                LastToastText = refreshed;
            }
            if (IsSummaryOpen) RenderSummary(LastComparison, LastSessionCode, _fromHistoryPreview);
            if (IsHistoryOpen) PopulateHistory();
            if (IsQuarantineChoiceOpen) RefreshQuarantineChoiceTexts();
            if (IsDeliveringBannerOpen && _deliverBannerText != null) _deliverBannerText.text = PortTripLoc.T("deliver_banner");
        }

        public void ToggleFullscreen()
        {
            PortTripWindowManager.ToggleFullscreen();
            Audio?.Play(PortSfx.Switch, 0.6f);
            RefreshFullscreenButton();
        }

        void RefreshFullscreenButton()
        {
            if (_btnFullscreenGlobal == null) return;
            PortTripUiTheme.SetBtnText(_btnFullscreenGlobal, PortTripLoc.T(PortTripWindowManager.IsFullscreen ? "btn_windowed" : "btn_fullscreen"));
        }

        public void SelectTripKind(TripKind kind)
        {
            _selectedKind = kind;
            TripState.SetKind(kind);
            Audio?.Play(PortSfx.Switch, 0.7f);
            RefreshStartCards();
        }

        public void SelectPaymentMode(PaymentMode mode)
        {
            _selectedMode = mode;
            if (mode == PaymentMode.DemoDay30) _selectedScenario = PaymentScenario.OnTimeDay30;
            else if (mode == PaymentMode.DemoDay60) _selectedScenario = PaymentScenario.LateDay60;
            TripState.SetMode(mode);
            Audio?.Play(PortSfx.Switch, 0.7f);
            RefreshStartCards();
        }

        public void SelectScenario(PaymentScenario scen)
        {
            SelectPaymentMode(scen == PaymentScenario.LateDay60 ? PaymentMode.DemoDay60 : PaymentMode.DemoDay30);
        }

        public void ShowStartScreen()
        {
            Time.timeScale = 1f;
            _truckPausedFlag = false;
            TripState.ResetToSelect();
            Truck.IsPaused = true;
            Truck.ResetTruck();
            World.SetQuarantineOpen(false);
            World.SetActiveDestination(CheckpointId.Warehouse);
            CamCtrl.OrbitMode = true;
            CamCtrl.PanoramaMode = false;
            _deliverTimer = 0f;
            _deliverySaved = false;
            _pauseCustomTitle = null;

            _startOverlay.SetActive(true);
            _hudOverlay.SetActive(false);
            _summaryOverlay.SetActive(false);
            _pauseOverlay.SetActive(false);
            _confirmOverlay.SetActive(false);
            _historyOverlay.SetActive(false);
            if (_qChoiceOverlay != null) _qChoiceOverlay.SetActive(false);
            if (_deliverBanner != null) _deliverBanner.SetActive(false);
            HideToast();

            RefreshStartCards();
            RefreshFullscreenButton();
            SelectControl(_btnSignA);
        }

        void OnSignButtonClicked(ContractId contract)
        {
            // Debounce double-click / double-Enter so signing never fires twice or re-rolls!
            if (!IsStartOpen || IsConfirmOpen || IsHistoryOpen || Time.frameCount == _lastSignFrame) return;
            _lastSignFrame = Time.frameCount;
            SignClickCount++;
            StartTrip(contract);
        }

        public void StartTrip(ContractId contract)
        {
            // Resolve payment scenario ONCE at signing for Contract A (B always settles Day 0, no roll).
            PaymentScenario resolved = contract == ContractId.B
                ? PaymentScenario.OnTimeDay30
                : PortTripCalculator.ResolveScenarioForMode(_selectedMode, _paymentRng.Next(0, 100));
            _selectedScenario = resolved;
            BeginTripWithScenario(contract, _selectedMode, resolved);
        }

        public void StartTripWithScenario(ContractId contract, PaymentMode mode, PaymentScenario resolvedScenario)
        {
            StartTripWithScenario(contract, mode, resolvedScenario, _selectedKind);
        }

        public void StartTripWithScenario(ContractId contract, PaymentMode mode, PaymentScenario resolvedScenario, TripKind kind)
        {
            _selectedMode = mode;
            _selectedScenario = resolvedScenario;
            _selectedKind = kind;
            BeginTripWithScenario(contract, mode, resolvedScenario, kind);
        }

        void BeginTripWithScenario(ContractId contract, PaymentMode mode, PaymentScenario resolvedScenario)
        {
            BeginTripWithScenario(contract, mode, resolvedScenario, _selectedKind);
        }

        void BeginTripWithScenario(ContractId contract, PaymentMode mode, PaymentScenario resolvedScenario, TripKind kind)
        {
            Audio?.Play(PortSfx.Click, 0.9f);
            Time.timeScale = 1f;
            _truckPausedFlag = false;
            _deliverySaved = false;
            _deliverTimer = 0f;
            _pauseCustomTitle = null;
            double deadline = kind == TripKind.Rush ? PortTripConstants.RushDeadlineSeconds : PortTripConstants.DeadlineSeconds;
            TripState.StartTrip(contract, mode, resolvedScenario, deadline, kind);

            Truck.ResetTruck();
            Truck.IsPaused = false;
            Truck.SetCargoStage(CargoStage.Empty);
            World.SetQuarantineOpen(false);
            World.SetActiveDestination(CheckpointId.Warehouse);
            CamCtrl.OrbitMode = false;
            CamCtrl.PanoramaMode = false;
            CamCtrl.SnapToTarget();

            _startOverlay.SetActive(false);
            _hudOverlay.SetActive(true);
            _summaryOverlay.SetActive(false);
            _pauseOverlay.SetActive(false);
            _confirmOverlay.SetActive(false);
            _historyOverlay.SetActive(false);
            if (_qChoiceOverlay != null) _qChoiceOverlay.SetActive(false);
            if (_deliverBanner != null) _deliverBanner.SetActive(false);
            _touchGroup.SetActive(IsTouchControlsVisible);
            RefreshHud();
            ShowToastKey("step_warehouse", PortTripUiTheme.Emerald, 2.8f);
        }

        /// <summary>
        /// Chạy lại cùng chuyến: GIỮ NGUYÊN ngày thanh toán đã ấn định lúc ký và loại chuyến (không rút lại RNG);
        /// đặt lại làn kiểm dịch & phí làn ưu tiên!
        /// </summary>
        public void RestartTrip()
        {
            BeginTripWithScenario(TripState.ChosenContract, TripState.Mode, TripState.Scenario, TripState.Kind);
        }

        public void ReturnToSelect()
        {
            ShowStartScreen();
        }

        public void SetPaused(bool paused)
        {
            SetPaused(paused, null);
        }

        public void SetPaused(bool paused, string customTitle)
        {
            if (paused && !(TripState.IsDriving || TripState.Phase == TripPhase.QuarantineChoice)) return;
            if (!paused && !TripState.IsPaused) return;
            if (paused == IsPauseOpen) return;

            TripState.SetPaused(paused);
            bool backToQChoice = !paused && TripState.Phase == TripPhase.QuarantineChoice;
            _truckPausedFlag = paused || backToQChoice;
            Truck.IsPaused = paused || backToQChoice;
            Truck.TouchState.ClearAll();
            Time.timeScale = (paused || backToQChoice) ? 0f : 1f;

            _pauseCustomTitle = paused ? customTitle : null;
            _pauseTitle.text = !string.IsNullOrEmpty(_pauseCustomTitle) ? _pauseCustomTitle : PortTripLoc.T("pause_title");
            _pauseOverlay.SetActive(paused);
            if (_qChoiceOverlay != null) _qChoiceOverlay.SetActive(backToQChoice);

            if (paused)
            {
                HideToast();
                Audio?.Play(PortSfx.Switch, 0.7f);
                SelectControl(_btnResume); // Mặc định Tiếp tục!
            }
            else if (backToQChoice)
            {
                RefreshQuarantineChoiceTexts();
                SelectControl(_btnLaneReg);
                Audio?.Play(PortSfx.Click, 0.7f);
            }
            else
            {
                Audio?.Play(PortSfx.Click, 0.7f);
            }
        }

        public void ToggleTouchControls()
        {
            IsTouchControlsVisible = !IsTouchControlsVisible;
            if (_touchGroup != null) _touchGroup.SetActive(IsTouchControlsVisible);
            if (!IsTouchControlsVisible) Truck.TouchState.ClearAll();
            Audio?.Play(PortSfx.Switch, 0.6f);
        }

        public void ToggleMute()
        {
            Audio.ToggleMute();
            RefreshAllStrings();
        }

        public void OpenHistory()
        {
            HideToast();
            Audio?.Play(PortSfx.Click, 0.7f);
            _historyOverlay.SetActive(true);
            PopulateHistory();
            SelectControl(_btnHistBack);
        }

        public void CloseHistory()
        {
            Audio?.Play(PortSfx.Click, 0.7f);
            _historyOverlay.SetActive(false);
        }

        public void OpenConfirm(string title, System.Action onYes)
        {
            _focusBeforeConfirm = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _confirmTitle.text = title;
            _confirmAction = onYes;
            _confirmOverlay.SetActive(true);
            SelectControl(_btnConfirmCancel); // Hủy mặc định!
        }

        public void CloseConfirm()
        {
            _confirmAction = null;
            _confirmOverlay.SetActive(false);
            var restore = _focusBeforeConfirm;
            _focusBeforeConfirm = null;
            if (restore != null && restore.activeInHierarchy)
            {
                var btn = restore.GetComponent<Button>();
                if (btn != null && btn.interactable)
                {
                    SelectControl(btn);
                    return;
                }
            }
            if (IsPauseOpen) SelectControl(_btnResume);
            else if (IsQuarantineChoiceOpen) SelectControl(_btnLaneReg);
            else if (IsHistoryOpen) SelectControl(_btnHistBack);
            else if (IsSummaryOpen) SelectControl(_btnSumAgain);
            else if (IsStartOpen) SelectControl(_btnSignA);
        }

        public void OpenConfirmQuit()
        {
            OpenConfirm(PortTripLoc.T("confirm_quit_title"), () =>
            {
                PlayerPrefs.Save();
#if !UNITY_EDITOR
                Application.Quit();
#else
                CloseConfirm();
#endif
            });
        }

        void HandleCheckpoint(CheckpointId id)
        {
            // Rush Trip: intercept Quarantine arrival BEFORE marking done so player chooses Regular (+12s, 0) vs Priority (+0s, -2)!
            if (id == CheckpointId.Quarantine && TripState.Kind == TripKind.Rush && TripState.WarehouseDone && !TripState.QuarantineDone && !TripState.RushLaneDecided && TripState.IsDriving)
            {
                OpenQuarantineChoice();
                return;
            }

            var res = TripState.TryEnterCheckpoint(id, Time.unscaledTime);
            switch (res)
            {
                case CheckpointResult.AdvancedWarehouse:
                    Truck.SetCargoStage(CargoStage.LoadedDurian);
                    World.SetActiveDestination(CheckpointId.Quarantine);
                    Audio?.Play(PortSfx.Checkpoint, 0.9f);
                    ShowToastKey("toast_loaded", PortTripUiTheme.Gold, 3.2f);
                    RefreshHud();
                    break;

                case CheckpointResult.AdvancedQuarantine:
                    Truck.SetCargoStage(CargoStage.QuarantineSealed);
                    World.SetQuarantineOpen(true);
                    World.SetActiveDestination(CheckpointId.Port);
                    Audio?.Play(PortSfx.Checkpoint, 0.95f);
                    ShowToastKey("toast_sealed", PortTripUiTheme.Teal, 3.2f);
                    RefreshHud();
                    break;

                case CheckpointResult.CompletedPort:
                    StartDeliveryCelebration();
                    break;

                case CheckpointResult.WrongOrder:
                    Audio?.Play(PortSfx.Warn, 0.85f);
                    string msgKey = !TripState.WarehouseDone ? "toast_need_warehouse" : "toast_need_quarantine";
                    ShowToastKey(msgKey, PortTripUiTheme.Crimson, 3.0f);
                    RefreshHud();
                    break;
            }
        }

        public void OpenQuarantineChoice()
        {
            TripState.BeginQuarantineChoice();
            _truckPausedFlag = true;
            Truck.IsPaused = true;
            Truck.TouchState.ClearAll();
            Time.timeScale = 0f;
            HideToast();
            Audio?.Play(PortSfx.Warn, 0.8f);
            RefreshQuarantineChoiceTexts();
            _qChoiceOverlay.SetActive(true);
            SelectControl(_btnLaneReg);
        }

        void RefreshQuarantineChoiceTexts()
        {
            if (_qChoiceOverlay == null) return;
            _qChoiceTitle.text = PortTripLoc.T("qchoice_title");
            double rem = TripState.RemainingSeconds;
            _qChoiceInfo.text = PortTripLoc.F("qchoice_info", rem, TripState.DeadlineSeconds, 12.0);
            PortTripUiTheme.SetBtnText(_btnLaneReg, PortTripLoc.T("qchoice_reg_btn"));
            PortTripUiTheme.SetBtnText(_btnLanePri, PortTripLoc.T("qchoice_pri_btn"));
            _qChoiceHint.text = PortTripLoc.T("qchoice_hint");
        }

        public void ChooseQuarantineLane(QuarantineLane lane)
        {
            if (!IsQuarantineChoiceOpen || Time.frameCount == _lastLaneFrame) return;
            _lastLaneFrame = Time.frameCount;

            if (!TripState.TryChooseQuarantineLane(lane)) return;

            _qChoiceOverlay.SetActive(false);
            _truckPausedFlag = false;
            Truck.IsPaused = false;
            Truck.SetCargoStage(CargoStage.QuarantineSealed);
            World.SetQuarantineOpen(true);
            World.SetActiveDestination(CheckpointId.Port);
            Time.timeScale = 1f;
            Audio?.Play(PortSfx.Checkpoint, 0.95f);
            ShowToastKey(lane == QuarantineLane.Regular ? "toast_lane_reg" : "toast_lane_pri",
                lane == QuarantineLane.Regular ? PortTripUiTheme.Emerald : PortTripUiTheme.Gold, 3.2f);
            RefreshHud();
        }

        void StartDeliveryCelebration()
        {
            // Lock comparison & persist history EXACTLY ONCE immediately upon arrival!
            Truck.SetCargoStage(CargoStage.Delivered);
            Truck.IsPaused = true;
            Truck.TouchState.ClearAll();
            World.SetActiveDestination(CheckpointId.None);
            Audio?.Play(PortSfx.Deliver, 0.95f);

            var comp = TripState.BuildComparison();
            LastComparison = comp;
            if (!_deliverySaved)
            {
                _deliverySaved = true;
                LastSessionCode = PortTripHistoryService.SaveNew(comp, PortTripLoc.Current);
                HistorySaveCount++;
            }

            TripState.EnterDeliveringPhase();
            Time.timeScale = 1f;
            CamCtrl.PanoramaMode = true;
            _hudOverlay.SetActive(false);
            _pauseOverlay.SetActive(false);
            if (_qChoiceOverlay != null) _qChoiceOverlay.SetActive(false);
            HideToast();

            _deliverBannerText.text = PortTripLoc.T("deliver_banner");
            _deliverBanner.SetActive(true);
            _deliverTimer = 2.2f;
            _deliverStartFrame = Time.frameCount;
        }

        public void FinishDeliveryToSummary()
        {
            if (Time.frameCount == _lastDeliverSkipFrame) return;
            _lastDeliverSkipFrame = Time.frameCount;
            _deliverTimer = 0f;
            if (_deliverBanner != null) _deliverBanner.SetActive(false);
            CamCtrl.PanoramaMode = false;
            TripState.FinalizeCompletedPhase();

            _hudOverlay.SetActive(false);
            _pauseOverlay.SetActive(false);
            if (_qChoiceOverlay != null) _qChoiceOverlay.SetActive(false);
            HideToast();
            _summaryOverlay.SetActive(true);
            RenderSummary(LastComparison, LastSessionCode, false);
            SelectControl(_btnSumAgain);
        }

        void HandlePhysicalCollision(string hitName)
        {
            if (TripState.TryRegisterWallCollision(Time.unscaledTime, hitName))
            {
                Truck.FlashCollision();
                CamCtrl.TriggerShake(0.45f, 0.24f);
                Audio?.Play(PortSfx.Collision, 0.75f);
                ShowToastKey("toast_collision", PortTripUiTheme.Crimson, 2.0f, PortTripConstants.CollisionTimePenaltySeconds);
                RefreshHud();
            }
        }

        public void CompleteTrip()
        {
            CompleteTripInternal(saveHistory: true);
        }

        public void CompleteTripInternal(bool saveHistory)
        {
            if (_deliverBanner != null) _deliverBanner.SetActive(false);
            if (_qChoiceOverlay != null) _qChoiceOverlay.SetActive(false);
            CamCtrl.PanoramaMode = false;
            _deliverTimer = 0f;

            Truck.SetCargoStage(CargoStage.Delivered);
            Truck.IsPaused = true;
            Truck.TouchState.ClearAll();
            World.SetActiveDestination(CheckpointId.None);
            Audio?.Play(PortSfx.Deliver, 0.95f);

            var comp = TripState.BuildComparison();
            LastComparison = comp;
            if (saveHistory && !_deliverySaved)
            {
                _deliverySaved = true;
                LastSessionCode = PortTripHistoryService.SaveNew(comp, PortTripLoc.Current);
                HistorySaveCount++;
            }
            else if (!saveHistory)
            {
                LastSessionCode = "QA-PREVIEW";
            }
            _fromHistoryPreview = false;

            _hudOverlay.SetActive(false);
            _pauseOverlay.SetActive(false);
            HideToast();
            _summaryOverlay.SetActive(true);
            RenderSummary(comp, LastSessionCode, false);
            SelectControl(_btnSumAgain);
        }

        void HideToast()
        {
            _toastTimer = 0f;
            _toastKey = null;
            _toastArgs = null;
            if (_toastObj != null) _toastObj.SetActive(false);
        }

        void ShowToastKey(string key, Color borderCol, float duration, params object[] args)
        {
            _toastKey = key;
            _toastArgs = (args != null && args.Length > 0) ? args : null;
            string msg = _toastArgs != null ? PortTripLoc.F(key, _toastArgs) : PortTripLoc.T(key);
            LastToastText = msg;
            _toastText.text = msg;
            var img = _toastObj.GetComponent<Image>();
            if (img != null) img.color = borderCol;
            _toastObj.SetActive(true);
            _toastTimer = duration;
        }

        void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f) _toastObj.SetActive(false);
            }

            if (IsDeliveringBannerOpen && _deliverTimer > 0f)
            {
                _deliverTimer -= Time.unscaledDeltaTime;
                if (_deliverTimer <= 0f) FinishDeliveryToSummary();
            }

            if (TripState.IsDriving && !_truckPausedFlag)
            {
                TripState.Tick(Time.deltaTime);
                RefreshHud();
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f11Key.wasPressedThisFrame)
                {
                    ToggleFullscreen();
                }
                else if (kb.tabKey.wasPressedThisFrame)
                {
                    bool reverse = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                    CycleFocus(reverse ? -1 : 1);
                }

                if (IsDeliveringBannerOpen && Time.frameCount != _deliverStartFrame &&
                    (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                {
                    FinishDeliveryToSummary();
                }
                else if (IsQuarantineChoiceOpen && !IsPauseOpen && !IsConfirmOpen)
                {
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame)
                        ChooseQuarantineLane(QuarantineLane.Regular);
                    else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame)
                        ChooseQuarantineLane(QuarantineLane.Priority);
                    else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
                        SelectControl(_btnLaneReg);
                    else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
                        SelectControl(_btnLanePri);
                    else if (kb.escapeKey.wasPressedThisFrame && Time.frameCount != _lastPauseToggleFrame)
                    {
                        _lastPauseToggleFrame = Time.frameCount;
                        SetPaused(true);
                    }
                }
                else if (kb.escapeKey.wasPressedThisFrame && Time.frameCount != _lastPauseToggleFrame)
                {
                    _lastPauseToggleFrame = Time.frameCount;
                    if (IsConfirmOpen) CloseConfirm();
                    else if (IsHistoryOpen) CloseHistory();
                    else if (IsPauseOpen) SetPaused(false);
                    else if (TripState.IsDriving) SetPaused(true);
                    else if (IsStartOpen) OpenConfirmQuit();
                }
                else if (kb.gKey.wasPressedThisFrame && IsStartOpen && !IsConfirmOpen && !IsHistoryOpen)
                {
                    SelectTripKind(_selectedKind == TripKind.Standard ? TripKind.Rush : TripKind.Standard);
                }
                else if (kb.rKey.wasPressedThisFrame && TripState.IsDriving && !IsPauseOpen && !IsConfirmOpen)
                {
                    Truck.UnstuckToNearestRoad();
                }
            }

            UpdateFocusRing();
        }

        public void CycleFocus(int direction)
        {
            Transform scope = null;
            if (IsConfirmOpen) scope = _confirmOverlay.transform;
            else if (IsHistoryOpen) scope = _historyOverlay.transform;
            else if (IsPauseOpen) scope = _pauseOverlay.transform;
            else if (IsQuarantineChoiceOpen) scope = _qChoiceOverlay.transform;
            else if (IsSummaryOpen) scope = _summaryOverlay.transform;
            else if (IsStartOpen) scope = _startOverlay.transform;
            else scope = _hudOverlay.transform;

            var list = new List<Button>();
            foreach (var b in scope.GetComponentsInChildren<Button>(false))
            {
                if (b.interactable && b.gameObject.activeInHierarchy)
                    list.Add(b);
            }
            if (scope == _startOverlay.transform || scope == _summaryOverlay.transform || scope == _hudOverlay.transform)
            {
                foreach (var b in new[] { _btnFullscreenGlobal, _btnZhGlobal, _btnViGlobal })
                    if (b != null && b.interactable && b.gameObject.activeInHierarchy) list.Add(b);
            }
            if (list.Count == 0) return;

            var cur = EventSystem.current?.currentSelectedGameObject;
            int idx = list.FindIndex(b => b.gameObject == cur);
            int next = idx < 0 ? 0 : (idx + direction + list.Count) % list.Count;
            SelectControl(list[next]);
        }

        void UpdateFocusRing()
        {
            if (_focusRing == null) return;
            var cur = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (cur == null || !cur.activeInHierarchy || IsDeliveringBannerOpen)
            {
                _focusRing.SetActive(false);
                return;
            }
            var btn = cur.GetComponent<Button>();
            if (btn == null || !btn.interactable)
            {
                _focusRing.SetActive(false);
                return;
            }
            var targetRt = cur.GetComponent<RectTransform>();
            if (targetRt == null)
            {
                _focusRing.SetActive(false);
                return;
            }
            var canvasRt = _canvas.GetComponent<RectTransform>();
            Vector3[] corners = new Vector3[4];
            targetRt.GetWorldCorners(corners);
            Vector2 min = canvasRt.InverseTransformPoint(corners[0]);
            Vector2 max = canvasRt.InverseTransformPoint(corners[2]);
            _focusRingRt.anchoredPosition = (min + max) * 0.5f;
            _focusRingRt.sizeDelta = new Vector2(Mathf.Abs(max.x - min.x) + 6f, Mathf.Abs(max.y - min.y) + 6f);
            _focusRing.SetActive(true);
            _focusRing.transform.SetAsLastSibling();
        }

        // ============ UI RENDERING ============

        void RefreshAllStrings()
        {
            bool isZh = PortTripLoc.Current == LangCode.ZH;
            _btnZhGlobal.GetComponent<Image>().color = isZh ? PortTripUiTheme.Emerald : PortTripUiTheme.CreamDeep;
            _btnZhGlobal.GetComponentInChildren<TextMeshProUGUI>().color = isZh ? Color.white : PortTripUiTheme.Ink;
            _btnViGlobal.GetComponent<Image>().color = !isZh ? PortTripUiTheme.Emerald : PortTripUiTheme.CreamDeep;
            _btnViGlobal.GetComponentInChildren<TextMeshProUGUI>().color = !isZh ? Color.white : PortTripUiTheme.Ink;

            _startTitle.text = PortTripLoc.T("title");
            _startSub.text = PortTripLoc.T("subtitle");
            _startUnit.text = PortTripLoc.T("unit_note");
            if (_startStudentName != null) _startStudentName.text = PortTripLoc.T("student_name_line");
            if (_startStudentId != null) _startStudentId.text = PortTripLoc.T("student_id_line");
            if (_sumStudentLine != null) _sumStudentLine.text = PortTripLoc.T("student_summary_line");
            _startRoute.text = PortTripLoc.T("route_preview");
            _startCtrlHint.text = PortTripLoc.T("controls_hint");
            _scenarioLabel.text = PortTripLoc.T("scenario_label");
            PortTripUiTheme.SetBtnText(_btnModeAuto, PortTripLoc.T("mode_auto"));
            PortTripUiTheme.SetBtnText(_btnD30, PortTripLoc.T("scenario_d30"));
            PortTripUiTheme.SetBtnText(_btnD60, PortTripLoc.T("scenario_d60"));
            PortTripUiTheme.SetBtnText(_btnTripStd, PortTripLoc.T("trip_standard"));
            PortTripUiTheme.SetBtnText(_btnTripRush, PortTripLoc.T("trip_rush"));
            PortTripUiTheme.SetBtnText(_btnSignA, PortTripLoc.T("btn_sign_a"));
            PortTripUiTheme.SetBtnText(_btnSignB, PortTripLoc.T("btn_sign_b"));
            PortTripUiTheme.SetBtnText(_btnStartHist, PortTripLoc.T("btn_history"));
            PortTripUiTheme.SetBtnText(_btnStartExit, PortTripLoc.T("btn_exit"));
            RefreshFullscreenButton();

            PortTripUiTheme.SetBtnText(_btnHudUnstuck, PortTripLoc.T("btn_unstuck"));
            PortTripUiTheme.SetBtnText(_btnHudRestart, PortTripLoc.T("btn_restart"));
            PortTripUiTheme.SetBtnText(_btnHudTouch, PortTripLoc.T("btn_touch"));
            PortTripUiTheme.SetBtnText(_btnHudMute, Audio != null && Audio.Muted ? PortTripLoc.T("btn_unmute") : PortTripLoc.T("btn_mute"));
            PortTripUiTheme.SetBtnText(_btnHudPause, PortTripLoc.T("btn_pause"));

            if (_touchGroup != null)
            {
                foreach (var tmp in _touchGroup.GetComponentsInChildren<TextMeshProUGUI>(true))
                    tmp.text = PortTripLoc.T(tmp.gameObject.name);
            }

            _pauseTitle.text = !string.IsNullOrEmpty(_pauseCustomTitle) ? _pauseCustomTitle : PortTripLoc.T("pause_title");
            PortTripUiTheme.SetBtnText(_btnResume, PortTripLoc.T("btn_resume"));
            PortTripUiTheme.SetBtnText(_btnPauseRestart, PortTripLoc.T("btn_restart_now"));
            PortTripUiTheme.SetBtnText(_btnPauseSelect, PortTripLoc.T("btn_to_select"));
            PortTripUiTheme.SetBtnText(_btnPauseExit, PortTripLoc.T("btn_exit"));

            PortTripUiTheme.SetBtnText(_btnConfirmCancel, PortTripLoc.T("btn_cancel"));
            PortTripUiTheme.SetBtnText(_btnConfirmYes, PortTripLoc.T("btn_confirm"));

            _histTitle.text = PortTripLoc.T("hist_title");
            _histEmpty.text = PortTripLoc.T("hist_empty");
            PortTripUiTheme.SetBtnText(_btnHistClear, PortTripLoc.T("hist_clear"));
            PortTripUiTheme.SetBtnText(_btnHistBack, PortTripLoc.T("btn_back"));

            PortTripUiTheme.SetBtnText(_btnSumAgain, PortTripLoc.T("btn_drive_again"));
            PortTripUiTheme.SetBtnText(_btnSumChange, PortTripLoc.T("btn_change_contract"));
            PortTripUiTheme.SetBtnText(_btnSumHist, PortTripLoc.T("btn_history"));
            PortTripUiTheme.SetBtnText(_btnSumExit, PortTripLoc.T("btn_exit"));

            RefreshStartCards();
            RefreshHud();
        }

        void RefreshStartCards()
        {
            bool isAuto = _selectedMode == PaymentMode.UncertainPlay;
            bool isD30 = _selectedMode == PaymentMode.DemoDay30;
            bool isD60 = _selectedMode == PaymentMode.DemoDay60;

            _btnModeAuto.GetComponent<Image>().color = isAuto ? PortTripUiTheme.Gold : PortTripUiTheme.CreamDeep;
            _btnModeAuto.GetComponentInChildren<TextMeshProUGUI>().color = PortTripUiTheme.Ink;
            _btnD30.GetComponent<Image>().color = isD30 ? PortTripUiTheme.Emerald : PortTripUiTheme.CreamDeep;
            _btnD30.GetComponentInChildren<TextMeshProUGUI>().color = isD30 ? Color.white : PortTripUiTheme.Ink;
            _btnD60.GetComponent<Image>().color = isD60 ? PortTripUiTheme.Crimson : PortTripUiTheme.CreamDeep;
            _btnD60.GetComponentInChildren<TextMeshProUGUI>().color = isD60 ? Color.white : PortTripUiTheme.Ink;

            bool isRush = _selectedKind == TripKind.Rush;
            if (_btnTripStd != null)
            {
                _btnTripStd.GetComponent<Image>().color = !isRush ? PortTripUiTheme.Teal : PortTripUiTheme.CreamDeep;
                _btnTripStd.GetComponentInChildren<TextMeshProUGUI>().color = !isRush ? Color.white : PortTripUiTheme.Ink;
            }
            if (_btnTripRush != null)
            {
                _btnTripRush.GetComponent<Image>().color = isRush ? PortTripUiTheme.Crimson : PortTripUiTheme.CreamDeep;
                _btnTripRush.GetComponentInChildren<TextMeshProUGUI>().color = isRush ? Color.white : PortTripUiTheme.Ink;
            }
            if (_startRoute != null)
            {
                _startRoute.text = isRush ? PortTripLoc.T("route_preview_rush") : PortTripLoc.T("route_preview");
                _startRoute.color = isRush ? PortTripUiTheme.Crimson : PortTripUiTheme.Ink;
            }

            string termA = isAuto ? PortTripLoc.T("term_a_auto") : PortTripLoc.T(isD30 ? "term_a_d30" : "term_a_d60");
            string profitA = isAuto ? PortTripLoc.T("profit_a_auto") : (isD30 ? "105" : "95");
            string discA = isAuto ? PortTripLoc.T("hist_auto_disclaimer") : PortTripLoc.T("history_disclaimer");

            _cardATitle.text = PortTripLoc.T("contract_a_title");
            _cardABadge.text = PortTripLoc.T("contract_a_badge");
            _cardAMetrics.text =
                $"{PortTripLoc.T("row_price")}: <b>1015</b>\n" +
                $"{PortTripLoc.T("row_term")}: <b>{termA}</b>\n" +
                $"{PortTripLoc.T("row_cost")}: <b>900</b>\n" +
                $"{PortTripLoc.T("row_cash_day0")}: <b>−900</b>\n" +
                $"{PortTripLoc.T("row_cap_fee")}: <b>{PortTripLoc.T("cap_a_rule")}</b>\n" +
                $"{PortTripLoc.T("row_est_profit")}: <b>{profitA}</b>\n" +
                $"{PortTripLoc.T("row_history")}: {PortTripLoc.T("hist_a_val")}";
            _cardAHistNote.text = $"※ {discA}";

            _cardBTitle.text = PortTripLoc.T("contract_b_title");
            _cardBBadge.text = PortTripLoc.T("contract_b_badge");
            _cardBMetrics.text =
                $"{PortTripLoc.T("row_price")}: <b>1000</b>\n" +
                $"{PortTripLoc.T("row_term")}: <b>{PortTripLoc.T("term_b_d0")}</b>\n" +
                $"{PortTripLoc.T("row_cost")}: <b>900</b>\n" +
                $"{PortTripLoc.T("row_cash_day0")}: <b>+100</b>\n" +
                $"{PortTripLoc.T("row_cap_fee")}: <b>{PortTripLoc.T("cap_b_rule")}</b>\n" +
                $"{PortTripLoc.T("row_est_profit")}: <b>100</b>\n" +
                $"{PortTripLoc.T("row_history")}: {PortTripLoc.T("hist_b_val")}";
            _cardBHistNote.text = $"※ {PortTripLoc.T("history_disclaimer")}";
        }

        void RefreshHud()
        {
            if (_hudOverlay == null || !_hudOverlay.activeSelf) return;
            _hudContract.text = TripState.ChosenContract == ContractId.A ? PortTripLoc.T("hud_contract_a") : PortTripLoc.T("hud_contract_b");
            _hudContract.color = TripState.ChosenContract == ContractId.A ? PortTripUiTheme.HighlightA : PortTripUiTheme.HighlightB;

            double rem = TripState.RemainingSeconds;
            if (rem >= 0.0)
            {
                _hudTimer.color = rem < 15.0 ? PortTripUiTheme.Crimson : PortTripUiTheme.Ink;
                _hudTimer.text = $"{PortTripLoc.T("hud_elapsed")} {TripState.ElapsedSeconds:0.0}s / {TripState.DeadlineSeconds:0}s ({PortTripLoc.T("hud_remaining")} {rem:0.0}s)";
            }
            else
            {
                _hudTimer.color = PortTripUiTheme.Crimson;
                _hudTimer.text = $"{PortTripLoc.T("hud_elapsed")} {TripState.ElapsedSeconds:0.0}s / {TripState.DeadlineSeconds:0}s  <b>[{PortTripLoc.T("hud_late")}]</b>";
            }

            string stepKey = TripState.NextCheckpoint switch
            {
                CheckpointId.Warehouse => "step_warehouse",
                CheckpointId.Quarantine => "step_quarantine",
                _ => "step_port"
            };
            _hudNext.text = $"{PortTripLoc.T("hud_next")}: {PortTripLoc.T(stepKey)}";
            _hudSpeed.text = $"{PortTripLoc.T("hud_speed")}: {Truck.CurrentSpeed * 3.6f:0} km/h";
            _hudStats.text = $"{PortTripLoc.T("hud_collisions")}: {TripState.CollisionCount} (−{TripState.CollisionTimeLostSeconds:0}s)";
        }

        public void RenderSummary(TripComparison comp, string sessionCode, bool fromHistory)
        {
            _sumTitle.fontSize = 21f;
            _sumTitle.text = PortTripLoc.T("sum_title");
            string modeTag = "";
            if (!fromHistory && comp.ChosenContract == ContractId.A)
            {
                string shortD = comp.ActiveScenario == PaymentScenario.LateDay60
                    ? (PortTripLoc.Current == LangCode.VI ? "A·60n" : "A·60天")
                    : (PortTripLoc.Current == LangCode.VI ? "A·30n" : "A·30天");
                string prefix = TripState.Mode == PaymentMode.UncertainPlay
                    ? (PortTripLoc.Current == LangCode.VI ? "Tự chơi" : "自玩")
                    : "Demo";
                modeTag = $" · {prefix} {shortD}";
            }
            else if (!fromHistory && comp.ChosenContract == ContractId.B)
            {
                modeTag = PortTripLoc.Current == LangCode.VI ? " · B·N0" : " · B·即付";
            }
            if (comp.TripKind == TripKind.Rush && comp.QuarantineLane != QuarantineLane.None)
            {
                string laneTag = comp.QuarantineLane == QuarantineLane.Priority
                    ? PortTripLoc.T("rush_tag_pri")
                    : PortTripLoc.T("rush_tag_reg");
                modeTag += $" · {laneTag}";
            }
            _sumSession.text = PortTripLoc.F("sum_session", string.IsNullOrEmpty(sessionCode) ? "-" : sessionCode);
            string scoreWord = PortTripLoc.Current == LangCode.VI ? "Điểm" : "得分";
            _sumScore.text = $"{scoreWord}: <b>{comp.Score}</b>{modeTag}";

            if (comp.DrivingLate)
            {
                _sumDriveBadge.color = PortTripUiTheme.Crimson;
                _sumDriveBadge.text = PortTripLoc.F("sum_drive_late", comp.ElapsedSeconds, comp.DeadlineSeconds);
            }
            else
            {
                _sumDriveBadge.color = PortTripUiTheme.Emerald;
                _sumDriveBadge.text = PortTripLoc.F("sum_drive_ok", comp.ElapsedSeconds, comp.DeadlineSeconds);
            }

            _sumHeaderMetric.text = PortTripLoc.T("sum_col_metric");
            _sumHeaderA30.text = PortTripLoc.T("sum_col_a30");
            _sumHeaderA60.text = PortTripLoc.T("sum_col_a60");
            _sumHeaderB.text = PortTripLoc.T("sum_col_b");

            bool actualA30 = comp.ChosenContract == ContractId.A && comp.ActiveScenario == PaymentScenario.OnTimeDay30;
            bool actualA60 = comp.ChosenContract == ContractId.A && comp.ActiveScenario == PaymentScenario.LateDay60;
            bool actualB = comp.ChosenContract == ContractId.B;

            _sumBadgeA30.text = $"[{PortTripLoc.T(actualA30 ? "sum_actual_badge" : "sum_hyp_badge")}]";
            _sumBadgeA60.text = $"[{PortTripLoc.T(actualA60 ? "sum_actual_badge" : "sum_hyp_badge")}]";
            _sumBadgeB.text = $"[{PortTripLoc.T(actualB ? "sum_actual_badge" : "sum_hyp_badge")}]";

            _sumBodyMetric.text =
                $"{PortTripLoc.T("sum_m_price")}\n" +
                $"{PortTripLoc.T("sum_m_cost")}\n" +
                $"{PortTripLoc.T("sum_m_cash0")}\n" +
                $"{PortTripLoc.T("sum_m_rec0")}\n" +
                $"{PortTripLoc.T("sum_m_cap")}\n" +
                $"{PortTripLoc.T("sum_m_express")}\n" +
                $"{PortTripLoc.T("sum_m_late")}\n" +
                $"<b>{PortTripLoc.T("sum_m_profit")}</b>";

            _sumBodyA30.text = FormatOutcomeCol(comp.A_Day30);
            _sumBodyA60.text = FormatOutcomeCol(comp.A_Day60);
            _sumBodyB.text = FormatOutcomeCol(comp.B_Day0);

            string c0A = comp.A_Day30.NetCashAtDelivery >= 0 ? $"+{comp.A_Day30.NetCashAtDelivery}" : $"−{System.Math.Abs(comp.A_Day30.NetCashAtDelivery)}";
            string c0B = comp.B_Day0.NetCashAtDelivery >= 0 ? $"+{comp.B_Day0.NetCashAtDelivery}" : $"−{System.Math.Abs(comp.B_Day0.NetCashAtDelivery)}";
            string feeItemsVi = (comp.ExpressFee > 0 && comp.DrivingLate) ? "phí ưu tiên −2 và phạt trễ −5"
                : (comp.ExpressFee > 0 ? $"phí ưu tiên −{comp.ExpressFee}"
                : (comp.DrivingLate ? "phạt trễ −5" : "không phí/phạt"));
            string feeItemsZh = (comp.ExpressFee > 0 && comp.DrivingLate) ? "加急费−2及超时罚−5"
                : (comp.ExpressFee > 0 ? $"加急费−{comp.ExpressFee}"
                : (comp.DrivingLate ? "超时罚−5" : "无罚无加急费"));
            _sumAcctNote.text = PortTripLoc.Current == LangCode.VI
                ? $"Hạch toán N0 ({feeItemsVi}): Tiền ròng khi giao là A: {c0A} / B: {c0B}. HĐ A treo phải thu 1015, trừ phí vốn ngày thu (30 hoặc 60)."
                : $"第0天口径（{feeItemsZh}）：交付净现金 A: {c0A} / B: {c0B}。合同A记应收1015，资金费于第30/60天回款时扣除。";
            _sumChartTitle.text = PortTripLoc.T("sum_chart_title");
            _sumReasonTitle.text = PortTripLoc.T("sum_reason_title");
            int pA30 = comp.A_Day30.FinalProfit;
            int pA60 = comp.A_Day60.FinalProfit;
            int pB = comp.B_Day0.FinalProfit;
            string deductVi = (comp.ExpressFee > 0 || comp.DrivingLate)
                ? $" (đã trừ chung {feeItemsVi} tại N0)"
                : "";
            string deductZh = (comp.ExpressFee > 0 || comp.DrivingLate)
                ? $"（第0天均已扣{feeItemsZh}）"
                : "";
            _sumReasonBody.text = PortTripLoc.Current == LangCode.VI
                ? $"• Nếu A thu đúng Ngày 30: chịu 1 kỳ phí vốn (10){deductVi} → A {pA30} > B {pB}.\n" +
                  $"• Nếu A thu trễ Ngày 60: chịu 2 kỳ phí vốn (20){deductVi} → B {pB} > A {pA60}, thứ tự đảo ngược!\n" +
                  "• Phân biệt: Phạt trễ xe (5) & phí ưu tiên KD (2 nếu chọn) trừ 1 lần ở N0; Phí vốn (10/30 ngày) trừ ngày thu; Va chạm không phạt tiền."
                : $"• 若第30天准时回款：仅付1期资金费(10){deductZh} → A {pA30} > B {pB}。\n" +
                  $"• 若延至第60天回款：付2期资金费(20){deductZh} → B {pB} > A {pA60}，排名反转！\n" +
                  "• 区别：超时罚(5)与可选加急费(2)在第0天扣一次；资金费(10/30天)在回款日扣；碰撞不额外扣钱。";
            _sumCollisionStat.text = PortTripLoc.F("sum_collision_stat", comp.CollisionCount, comp.CollisionTimeLostSeconds, comp.WrongStationCount);

            _cashChart.SetData(comp, _font);
            _fromHistoryPreview = fromHistory;
        }

        static string FormatOutcomeCol(ContractOutcome o)
        {
            string c0 = o.NetCashAtDelivery >= 0 ? $"+{o.NetCashAtDelivery}" : $"−{System.Math.Abs(o.NetCashAtDelivery)}";
            string cap = o.CapitalFeeTotal > 0 ? $"−{o.CapitalFeeTotal}" : "0";
            string exp = o.ExpressFee > 0 ? $"−{o.ExpressFee}" : "0";
            string late = o.DrivingLatePenalty > 0 ? $"−{o.DrivingLatePenalty}" : "0";
            return $"{o.SalePrice}\n−{o.LotCost}\n{c0}\n{o.ReceivableAtDelivery}\n{cap}\n{exp}\n{late}\n<b>{o.FinalProfit}</b>";
        }

        void PopulateHistory()
        {
            for (int i = _histContent.childCount - 1; i >= 0; i--)
                Destroy(_histContent.GetChild(i).gameObject);

            var list = PortTripHistoryService.Load();
            _histEmpty.gameObject.SetActive(list.Count == 0);
            foreach (var rec in list)
            {
                var captured = rec;
                var row = PortTripUiTheme.Card(_histContent, $"Row_{rec.SessionCode}", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderSoft, 1.5f);
                var rt = row.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(0f, 48f);

                string scen = rec.PaymentScenario == "D60" ? (PortTripLoc.Current == LangCode.VI ? "Ngày 60" : "第60天") : (PortTripLoc.Current == LangCode.VI ? "Ngày 30" : "第30天");
                string rush = rec.TripKind == "RUSH"
                    ? (" · " + (rec.QuarantineLane == "PRI" ? PortTripLoc.T("rush_tag_pri") : PortTripLoc.T("rush_tag_reg")))
                    : "";
                string late = PortTripLoc.T(rec.DrivingLate ? "hist_late" : "hist_ontime");
                string txt = PortTripLoc.F("hist_row", rec.SessionCode, rec.Contract, scen + rush, late, rec.ElapsedSeconds, rec.FinalProfit);
                var lbl = PortTripUiTheme.Label(row.transform, _font, txt, 15f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
                PortTripUiTheme.Rect(lbl.gameObject, new Vector2(0, 0), new Vector2(0.80f, 1), new Vector2(14, 0), new Vector2(-8, 0));

                var btn = PortTripUiTheme.MakeButton(row.transform, _font, "BtnView", PortTripLoc.T("hist_btn_view"), PortTripUiTheme.Gold, PortTripUiTheme.Ink, 14f, () =>
                {
                    Audio?.Play(PortSfx.Click, 0.7f);
                    LastComparison = PortTripCalculator.FromSessionRecord(captured);
                    LastSessionCode = captured.SessionCode;
                    _historyOverlay.SetActive(false);
                    _startOverlay.SetActive(false);
                    _summaryOverlay.SetActive(true);
                    RenderSummary(LastComparison, LastSessionCode, true);
                });
                PortTripUiTheme.Rect(btn.gameObject, new Vector2(0.81f, 0.14f), new Vector2(0.985f, 0.86f), Vector2.zero, Vector2.zero);
            }
        }

        static void SelectControl(Selectable sel)
        {
            if (sel != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(sel.gameObject);
        }

        public void SimulateFocusLossForQa()
        {
            HandleFocusChanged(false, bypassQaGuard: true);
        }

        void OnApplicationFocus(bool hasFocus)
        {
            HandleFocusChanged(hasFocus, bypassQaGuard: false);
        }

        void HandleFocusChanged(bool hasFocus, bool bypassQaGuard)
        {
            if (hasFocus) return;
            if (Truck != null) Truck.TouchState.ClearAll();
            if ((!_noFocusPauseFlag || bypassQaGuard) && TripState.IsDriving && !IsPauseOpen && !IsConfirmOpen && !IsHistoryOpen && !IsSummaryOpen && !IsStartOpen && !IsDeliveringBannerOpen)
            {
                SetPaused(true, PortTripLoc.T("focus_lost_pause"));
            }
        }

        void OnApplicationQuit()
        {
            PlayerPrefs.Save();
        }
    }
}
