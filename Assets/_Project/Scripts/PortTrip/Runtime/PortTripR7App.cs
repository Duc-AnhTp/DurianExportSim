using System.Collections.Generic;
using Game.PortTrip.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// Complete PortTrip r7 controller:
    /// 100% ZH (default) <-> EN, USD, 7-Hub 3D regional trade map, 3-axis negotiation (2 rounds + counter-offer + broker),
    /// Bank working capital & L/C loans, 9-event chain (2-3 per trip), emergency overdraft,
    /// full ERP Monthly P&L statement, Win64 + WebGL responsive multi-touch support.
    /// </summary>
    public sealed class PortTripR7App : MonoBehaviour
    {
        public TMP_FontAsset R7BundledFont;
        public Material StandardMaterialTemplate;
        public Material TransparentMaterialTemplate;
        public Sprite SchoolLogoSprite;
        public GameObject ReeferCraneObjPrefab;

        public PortTripR7WorldBuilder World { get; private set; }
        public PortTripTruckController Truck { get; private set; }
        public PortTripCameraController CamCtrl { get; private set; }
        public PortTripAudio Audio { get; private set; }
        public PortTripR7CloudService Cloud { get; private set; }
        public PortTripAutoDriveController AutoDrive { get; } = new PortTripAutoDriveController();
        public int CurrentTimeScale => AutoDrive.CurrentTimeScale;
        public bool DemoX4Allowed { get => AutoDrive.DemoX4Allowed; set => AutoDrive.DemoX4Allowed = value; }

        // Market & Trade state
        public R7DemoPreset SelectedPreset { get; private set; } = R7DemoPreset.RandomMarket;
        public R7MarketSnapshot CurrentMarket { get; private set; }
        public R7Stage Stage { get; private set; } = R7Stage.StartMenu;
        public R7GpsGuidance CurrentGps { get; private set; }
        public R7ErpBreakdown LastErp { get; private set; }
        public string LastSessionCode { get; private set; } = "";

        // Negotiation state
        public ContractId ActiveNegBuyer { get; private set; } = ContractId.A;
        public R7ContractTerms DraftOffer { get; private set; } = new R7ContractTerms { Grade = R7Grade.Standard, PriceUsd = 415000, Incoterm = R7Incoterm.DDP, PayTerm = R7PayTerm.LC30 };
        public int RoundA { get; private set; } = 1;
        public int RoundB { get; private set; } = 1;
        public bool LockedA { get; private set; }
        public bool LockedB { get; private set; }
        public R7ContractTerms CounterA { get; private set; }
        public R7ContractTerms CounterB { get; private set; }
        public string SignedBuyerCode { get; private set; } = "A";
        public bool UsedBroker { get; private set; }
        public R7ContractTerms SignedContract { get; private set; }

        // Operational / Financial state
        public int CashUsd { get; private set; } = R7Constants.OwnEquityUsd;
        public int LoanPrincipalUsd { get; private set; }
        public int OverdraftPrincipalUsd { get; private set; }
        public int OverdraftCount { get; private set; }
        public int IncidentFeesUsd { get; private set; }
        public int QualityPct { get; private set; } = 100;
        public bool DeepFreezeBought { get; private set; }
        public bool FxHedgeBought { get; private set; }
        public bool AgroLotBought { get; private set; }
        public bool PackingDone { get; private set; }
        public bool MrlLabBought { get; private set; }
        public bool CustomsDone { get; private set; }
        public bool CoFtaBought { get; private set; }
        public bool CustomsEventResolved { get; private set; }
        public bool RouteEventResolved { get; private set; }
        public int CustomsChoice { get; private set; }
        public int RouteChoice { get; private set; }
        public double SlaElapsedSeconds { get; private set; }
        public double SlaDeadlineSeconds { get; private set; } = R7Constants.BaseSlaSeconds;
        public int CollisionCount { get; private set; }

        // Modal flags
        public bool IsStartOpen => _startOverlay != null && _startOverlay.activeSelf;
        public bool IsNegOpen => _negModal != null && _negModal.activeSelf;
        public bool IsBankOpen => _bankModal != null && _bankModal.activeSelf;
        public bool IsAgroOpen => _agroModal != null && _agroModal.activeSelf;
        public bool IsPackOpen => _packModal != null && _packModal.activeSelf;
        public bool IsCustomsOpen => _customsModal != null && _customsModal.activeSelf;
        public bool IsEventOpen => _eventModal != null && _eventModal.activeSelf;
        public bool IsMapOpen => _mapOverlay != null && _mapOverlay.activeSelf;
        public bool IsPauseOpen => _pauseOverlay != null && _pauseOverlay.activeSelf;
        public bool IsConfirmOpen => _confirmOverlay != null && _confirmOverlay.activeSelf;
        public bool IsSummaryOpen => _summaryOverlay != null && _summaryOverlay.activeSelf;
        public bool IsHistoryOpen => _historyOverlay != null && _historyOverlay.activeSelf;
        public bool IsDeliverBannerOpen => _deliverBanner != null && _deliverBanner.activeSelf;
        public bool IsNextStopOpen => _nextStopModal != null && _nextStopModal.activeSelf;
        public bool IsBlockedOpen => _blockedModal != null && _blockedModal.activeSelf;
        public bool IsGuideOpen => _guideOverlay != null && _guideOverlay.activeSelf;
        public bool AnyFreezeModalOpen => IsNegOpen || IsBankOpen || IsAgroOpen || IsPackOpen || IsCustomsOpen || IsEventOpen || IsMapOpen || IsPauseOpen || IsConfirmOpen || IsHistoryOpen || IsNextStopOpen || IsBlockedOpen || IsGuideOpen;

        public GuideTab ActiveGuideTab { get; private set; } = GuideTab.Overview;
        public bool GuideHintsEnabled => _guideHintsEnabled;
        public bool GuideSeen => PortTripR7Guide.GetSeen(PlayerPrefs.GetInt);

        TMP_FontAsset _font;
        Canvas _canvas;
        readonly System.Random _rng = new System.Random();
        int _currentSeed = 20261228;

        GameObject _startOverlay, _hudOverlay, _touchGroup, _mapOverlay, _negModal, _bankModal, _agroModal, _packModal, _customsModal, _eventModal, _deliverBanner, _summaryOverlay, _pauseOverlay, _confirmOverlay, _historyOverlay, _toastObj;
        GameObject _nextStopModal, _blockedModal, _hudStatusObj, _cargoSkipBanner;
        TextMeshProUGUI _nextStopTitle, _nextStopHubTxt, _nextStopReasonTxt, _blockedTitle, _blockedBody, _hudStatusTxt, _cargoSkipTxt, _sumAssistNote;
        Button _btnHudAuto, _btnHudSpeed, _btnNextContinue, _btnBlockedManual, _btnBlockedClear, _btnSkipAnim;
        R7HubId _pendingNextHub = R7HubId.None;
        bool _warnedTrailerOutside;
        GameObject _focusRing, _focusBeforeConfirm;
        RectTransform _focusRingRt;

        // Guide (Item 81) refs
        GameObject _guideOverlay, _hudHintObj;
        GameObject[] _guideTabPages = new GameObject[3];
        Button[] _guideTabBtns = new Button[3];
        TextMeshProUGUI _guideTitle, _guideRouteTitle, _guideLgDone, _guideLgNext, _guideLgPend, _guideLgDim;
        TextMeshProUGUI _guideOvRole, _guideOvStep1, _guideOvCloseNote;
        TextMeshProUGUI[] _guideCtTexts = new TextMeshProUGUI[5];
        TextMeshProUGUI[] _guideBzTexts = new TextMeshProUGUI[4];
        TextMeshProUGUI _hudHintTxt;
        PortTripR7RouteDiagram _guideRouteDiagram;
        Button _btnGuideSkip, _btnGuideClose, _btnGuideHints, _btnStartGuide, _btnHudGuide, _btnPauseGuide, _btnHudHintToggle;
        bool _guideHintsEnabled = true;
        bool _guideFirstRunChecked;
        bool _guideFirstRunOpen;
        bool _guidePrevPausedByUser;
        int _guideClosedFrame = -10;
        GameObject _guidePrevFocus;

        // Global bar
        Button _btnFs, _btnZh, _btnEn;

        // Start refs
        TextMeshProUGUI _startTitle, _startSub, _startEq, _startName, _startId, _startBrief, _startDemA, _startDemB, _presetLbl, _nickLbl, _startCloudTxt;
        TMP_InputField _nickInput;
        Button[] _presetBtns = new Button[4];
        Button _btnStartGo, _btnStartNew, _btnStartHist, _btnStartExit, _btnNickSave, _btnStartSync;

        // HUD refs
        TextMeshProUGUI _hudGps, _hudHub, _hudTimer, _hudSpeed, _hudCash, _hudQual, _hudOdBadge;
        GameObject _hudOdObj;
        Button _btnHudMap, _btnHudUnstuck, _btnHudTouch, _btnHudPause, _btnReopen;
        PortTripR7Minimap _miniCompact, _miniFull;

        // Map refs
        TextMeshProUGUI _mapTitle, _mapLegend;
        Button _btnMapMode, _btnMapClose;
        bool _fullMapHeadingUp = true;

        // Neg refs
        TextMeshProUGUI _negTitle, _negBuyerInfo, _negPriceVal, _negGwText, _negCounterText, _negBrokerText;
        Image _negGwBar;
        Button _btnNegTabA, _btnNegTabB, _btnNegGrStd, _btnNegGrPrem, _btnNegMinus, _btnNegPlus;
        Button _btnNegFob, _btnNegCif, _btnNegDdp, _btnNegTt, _btnNegLc, _btnNegNet;
        Button _btnNegSubmit, _btnNegAcceptCtr, _btnNegBroker;
        GameObject _negAxesPanel, _negBrokerPanel, _negCounterBox;

        // Station modal refs
        TextMeshProUGUI _bankTitle, _bankBody, _bankLoanTxt;
        Button _btnBankMin, _btnBankBuf, _btnBankFreeze, _btnBankFx, _btnBankDone, _btnBankClose;

        TextMeshProUGUI _agroTitle, _agroBody;
        Button _btnAgroBank, _btnAgroBuy, _btnAgroClose;

        TextMeshProUGUI _packTitle, _packBody;
        Button _btnPackMrl, _btnPackDone, _btnPackClose;

        TextMeshProUGUI _custTitle, _custBody;
        Button _btnCustCo, _btnCustSkip, _btnCustClose;

        TextMeshProUGUI _evTitle, _evBody;
        Button _btnEvOpt1, _btnEvOpt2;
        System.Action _evAct1, _evAct2;

        // Summary ERP refs
        TextMeshProUGUI _deliverTxt, _sumTitle, _sumSession, _sumSlaBadge, _sumKpi, _sumStudent, _sumCloudTxt;
        TextMeshProUGUI _erpLabels, _erpValues, _sumHeaderL, _sumHeaderV;
        Button _btnSumReplay, _btnSumNew, _btnSumHist, _btnSumExit, _btnSumSync;

        // Pause / Confirm / History / Toast
        TextMeshProUGUI _pauseTitle, _confirmTitle, _histTitle, _histEmpty, _toastText;
        RectTransform _histContent;
        Button _btnResume, _btnPauseMenu, _btnPauseExit, _btnConfNo, _btnConfYes, _btnHistClear, _btnHistBack;
        System.Action _confirmAction;

        R7HubId _insideHub = R7HubId.None;
        R7HubId _dismissedHub = R7HubId.None;
        bool _openedThisEntry;
        float _stopDwell, _toastTimer, _gpsTimer, _deliverTimer;
        string _toastKey;
        bool _pausedByUser, _touchVisible, _deliverySaved, _noFocusPauseFlag, _lastKnownFullscreen, _pendingBlockedModal;
        int _lastActionFrame = -10;

        void Awake()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            PortTripWindowManager.ApplyDefaultWindowedIfNoScreenArg();
#endif
            foreach (var arg in System.Environment.GetCommandLineArgs())
            {
                if (arg == "-qa-no-focus-pause") _noFocusPauseFlag = true;
                if (arg == "-demo-x4") AutoDrive.DemoX4Allowed = true;
            }
            if (_noFocusPauseFlag)
            {
                Application.runInBackground = true;
                // The project default selects Ultra (vSyncCount=1). In background QA this can block
                // a windowed DXGI Present when the desktop is occluded or loses focus.
                QualitySettings.vSyncCount = 0;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            Application.targetFrameRate = -1; // optimize-web: let browser requestAnimationFrame pace frames
#else
            Application.targetFrameRate = 60;
#endif
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            PortTripR7Loc.Current = LangCode.ZH;
            _font = PortTripFontProvider.GetR7EmbeddedFont(R7BundledFont);
            Audio = gameObject.AddComponent<PortTripAudio>();
            Cloud = gameObject.AddComponent<PortTripR7CloudService>();
            Cloud.OnStatusChanged += RefreshCloudStatusLabels;

            // Show touch controls automatically on handheld/touch devices or narrow aspect ratios (>1.9)
            float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1.77f;
            _touchVisible = Application.isMobilePlatform || Input.touchSupported || aspect > 1.92f;
#if UNITY_WEBGL && !UNITY_EDITOR
            _touchVisible = true;
#endif

            var worldGo = new GameObject("R7WorldBuilder");
            World = worldGo.AddComponent<PortTripR7WorldBuilder>();
            World.StandardMaterialTemplate = StandardMaterialTemplate;
            World.TransparentMaterialTemplate = TransparentMaterialTemplate;
            World.ReeferCraneObjPrefab = ReeferCraneObjPrefab;
            World.BuildWorld(_font);
            World.OnHubEntered = HandleHubEnter;
            World.OnHubExited = HandleHubExit;

            var truckGo = new GameObject("DurianTruckR7");
            Truck = truckGo.AddComponent<PortTripTruckController>();
            Truck.BoundsMinX = PortTripR7RoadGraph.MapMinX + 6f;
            Truck.BoundsMaxX = PortTripR7RoadGraph.MapMaxX - 6f;
            Truck.BoundsMinZ = PortTripR7RoadGraph.MapMinZ + 6f;
            Truck.BoundsMaxZ = PortTripR7RoadGraph.MapMaxZ - 6f;
            Truck.MaxForwardSpeed = 25.0f; // 90 km/h straight-line cap (Q2)
            Truck.SyncPhysicsParamsFromFields();
            Truck.Initialize(World.TruckSpawnPos, World.TruckSpawnRot, World.RoadRecoveryPoints, StandardMaterialTemplate);
            Truck.OnManualInputDuringAutoDrive += HandleManualTakeover;
            Truck.FixedUpdateAutoDriveHook = StepAutoDriveFixed;
            Truck.OnPhysicalCollision += _ =>
            {
                CollisionCount++;
                Truck.FlashCollision();
                CamCtrl.TriggerShake(0.35f, 0.18f);
                Audio?.Play(PortSfx.Collision, 0.65f);
            };
            Truck.OnUnstuckUsed += () => Audio?.Play(PortSfx.Unstuck, 0.65f);

            var cam = Camera.main;
            if (cam == null)
            {
                var cg = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                cg.tag = "MainCamera";
                cam = cg.GetComponent<Camera>();
            }
            CamCtrl = cam.GetComponent<PortTripCameraController>() ?? cam.gameObject.AddComponent<PortTripCameraController>();
            CamCtrl.Target = Truck.transform;
            CamCtrl.Truck = Truck;
            CamCtrl.MinX = -290f; CamCtrl.MaxX = 290f;
            CamCtrl.MinZ = -205f; CamCtrl.MaxZ = 195f;
            CamCtrl.ChaseHeadingMode = true; // Heading-up chase camera following truck nose!
            CamCtrl.OrbitMode = true;

            _currentSeed = _rng.Next(1000, 999999);
            CurrentMarket = PortTripR7Economy.CreateMarket(SelectedPreset, _currentSeed);

            BuildCanvas();
            RefreshAllStrings();
            ShowStartScreen(keepMarket: true);
        }

        public R7HubId ActiveTargetHub
        {
            get
            {
                switch (Stage)
                {
                    case R7Stage.DriveToBank: return R7HubId.Bank;
                    case R7Stage.DriveToAgro:
                        return SignedContract != null && SignedContract.Grade == R7Grade.Premium ? R7HubId.AgroB : R7HubId.AgroA;
                    case R7Stage.DriveToPacking: return R7HubId.Packing;
                    case R7Stage.DriveToCustoms: return R7HubId.Customs;
                    case R7Stage.DriveToDest:
                        return SignedBuyerCode == "B" ? R7HubId.LandPortB : R7HubId.SeaportA;
                    default: return R7HubId.None;
                }
            }
        }

        // ============ CANVAS CONSTRUCTION ============

        void BuildCanvas()
        {
            var cGo = new GameObject("R7Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvas = cGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var sc = cGo.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1280f, 720f);
            sc.matchWidthOrHeight = 0.5f;
            var root = cGo.transform;

            BuildStartOverlay(root);
            BuildHudOverlay(root);
            BuildMapOverlay(root);
            BuildNegModal(root);
            BuildBankModal(root);
            BuildAgroModal(root);
            BuildPackModal(root);
            BuildCustomsModal(root);
            BuildEventModal(root);
            BuildNextStopModal(root);
            BuildBlockedModal(root);
            BuildDeliverBanner(root);
            BuildSummaryOverlay(root);
            BuildHistoryOverlay(root);
            BuildPauseOverlay(root);
            BuildConfirmOverlay(root);
            BuildGuideOverlay(root);
            BuildGlobalBar(root);
            BuildToast(root);
            BuildFocusRing(root);
        }

        void BuildGlobalBar(Transform root)
        {
            var bar = PortTripUiTheme.Panel(root, "GlobalBarR7", PortTripUiTheme.CreamPaper, true, false);
            PortTripUiTheme.Rect(bar, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-248, -54), new Vector2(-12, -10));
            var h = bar.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(4, 4, 4, 4); h.spacing = 4;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = true;
            _btnFs = PortTripUiTheme.MakeButton(bar.transform, _font, "BtnFs", "", PortTripUiTheme.CreamCard, PortTripUiTheme.Ink, 13f, () => { _lastKnownFullscreen = PortTripWindowManager.ToggleFullscreen(); RefreshAllStrings(); });
            _btnZh = PortTripUiTheme.MakeButton(bar.transform, _font, "BtnZH", "中文", PortTripUiTheme.Emerald, Color.white, 14f, () => SetLanguage(LangCode.ZH));
            _btnEn = PortTripUiTheme.MakeButton(bar.transform, _font, "BtnEN", "EN", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14f, () => SetLanguage(LangCode.EN));
        }

        void BuildStartOverlay(Transform root)
        {
            _startOverlay = PortTripUiTheme.Panel(root, "StartOverlay", PortTripUiTheme.ScrimSoft, false, true);
            PortTripUiTheme.Stretch(_startOverlay);
            var card = PortTripUiTheme.Card(_startOverlay.transform, "StartCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-580, -315), new Vector2(580, 305));

            // Identity badge (logo + student ONCE on Start!)
            Color logoBlue = PortTripUiTheme.Hex("#0A4F8A"), logoNavy = PortTripUiTheme.Hex("#0B355C");
            var idBadge = PortTripUiTheme.Card(card.transform, "StartIdentityBadge", PortTripUiTheme.Hex("#FCFCFA"), logoBlue, 2f);
            PortTripUiTheme.Rect(idBadge, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -108), new Vector2(356, -12));
            var lg = new GameObject("StartLogo", typeof(RectTransform), typeof(Image)); lg.transform.SetParent(idBadge.transform, false);
            PortTripUiTheme.Rect(lg, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, -38), new Vector2(84, 38));
            var li = lg.GetComponent<Image>(); li.sprite = SchoolLogoSprite; li.preserveAspect = true; li.raycastTarget = false;
            _startName = PortTripUiTheme.Label(idBadge.transform, _font, "", 16f, FontStyles.Bold, logoNavy, TextAlignmentOptions.MidlineLeft, false);
            _startName.enableAutoSizing = true; _startName.fontSizeMin = 12f; _startName.fontSizeMax = 16.5f;
            PortTripUiTheme.Rect(_startName.gameObject, new Vector2(0, 0.48f), new Vector2(1, 1), new Vector2(92, 0), new Vector2(-8, -8));
            _startId = PortTripUiTheme.Label(idBadge.transform, _font, "", 14.5f, FontStyles.Bold, logoBlue, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_startId.gameObject, new Vector2(0, 0), new Vector2(1, 0.52f), new Vector2(92, 8), new Vector2(-8, 0));

            _startTitle = PortTripUiTheme.Label(card.transform, _font, "", 24f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            _startTitle.enableAutoSizing = true; _startTitle.fontSizeMin = 18f; _startTitle.fontSizeMax = 25f;
            PortTripUiTheme.Rect(_startTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(368, -52), new Vector2(-24, -12));
            _startSub = PortTripUiTheme.Label(card.transform, _font, "", 14f, FontStyles.Bold, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_startSub.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(368, -82), new Vector2(-24, -52));
            _startEq = PortTripUiTheme.Label(card.transform, _font, "", 13f, FontStyles.Bold, PortTripUiTheme.GoldDark, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_startEq.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(368, -108), new Vector2(-24, -82));

            // Demo Preset row
            var pBar = PortTripUiTheme.Card(card.transform, "PresetBar", PortTripUiTheme.CreamCard, PortTripUiTheme.BorderSoft, 1.5f);
            PortTripUiTheme.Rect(pBar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -162), new Vector2(-24, -118));
            _presetLbl = PortTripUiTheme.Label(pBar.transform, _font, "", 14f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_presetLbl.gameObject, new Vector2(0, 0), new Vector2(0.14f, 1), new Vector2(14, 0), new Vector2(0, 0));
            var pRow = new GameObject("PresetBtns", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            pRow.transform.SetParent(pBar.transform, false);
            PortTripUiTheme.Rect(pRow, new Vector2(0.14f, 0.12f), new Vector2(0.99f, 0.88f), Vector2.zero, Vector2.zero);
            var phl = pRow.GetComponent<HorizontalLayoutGroup>(); phl.spacing = 6; phl.childControlWidth = phl.childControlHeight = true; phl.childForceExpandWidth = phl.childForceExpandHeight = true;
            for (int i = 0; i < 4; i++)
            {
                var p = (R7DemoPreset)i;
                _presetBtns[i] = PortTripUiTheme.MakeButton(pRow.transform, _font, $"BtnPreset_{p}", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 13.5f, () => SelectPreset(p));
            }

            // Macro brief banner
            var bCard = PortTripUiTheme.Card(card.transform, "MacroBrief", PortTripUiTheme.Hex("#FFF4D6"), PortTripUiTheme.Gold, 2f);
            PortTripUiTheme.Rect(bCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -238), new Vector2(-24, -172));
            _startBrief = PortTripUiTheme.Label(bCard.transform, _font, "", 15f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Stretch(_startBrief.gameObject, 10f);

            // Cloud Nickname + Live Status bar (clean strip between PresetBar and Main CTA!)
            var cBar = PortTripUiTheme.Card(card.transform, "CloudBar", PortTripUiTheme.Hex("#EFF6FF"), PortTripUiTheme.Hex("#2563EB"), 1.5f);
            PortTripUiTheme.Rect(cBar, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 140), new Vector2(-24, 178));
            _nickLbl = PortTripUiTheme.Label(cBar.transform, _font, "Nick:", 13.5f, FontStyles.Bold, PortTripUiTheme.Hex("#1E3A8A"), TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_nickLbl.gameObject, new Vector2(0, 0), new Vector2(0.08f, 1), new Vector2(10, 0), new Vector2(0, 0));

            var nickGo = new GameObject("NickInputField", typeof(RectTransform), typeof(Image), typeof(TMP_InputField));
            nickGo.transform.SetParent(cBar.transform, false);
            PortTripUiTheme.Rect(nickGo, new Vector2(0.08f, 0.14f), new Vector2(0.32f, 0.86f), Vector2.zero, Vector2.zero);
            nickGo.GetComponent<Image>().color = Color.white;
            var ta = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            ta.transform.SetParent(nickGo.transform, false);
            PortTripUiTheme.Stretch(ta, 6f);
            var nPh = PortTripUiTheme.Label(ta.transform, _font, "PortTrader", 13.5f, FontStyles.Italic, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Stretch(nPh.gameObject);
            var nTx = PortTripUiTheme.Label(ta.transform, _font, "", 14f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Stretch(nTx.gameObject);
            _nickInput = nickGo.GetComponent<TMP_InputField>();
            _nickInput.textViewport = ta.GetComponent<RectTransform>();
            _nickInput.textComponent = nTx;
            _nickInput.placeholder = nPh;
            _nickInput.characterLimit = 24;
            _nickInput.text = Cloud != null ? Cloud.Nickname : "PortTrader";
            _nickInput.onEndEdit.AddListener(v => SaveNicknameFromUi(v));

            _btnNickSave = PortTripUiTheme.MakeButton(cBar.transform, _font, "BtnNickSave", "Save", PortTripUiTheme.Hex("#2563EB"), Color.white, 13f, () => SaveNicknameFromUi(_nickInput.text));
            PortTripUiTheme.Rect(_btnNickSave.gameObject, new Vector2(0.33f, 0.14f), new Vector2(0.41f, 0.86f), Vector2.zero, Vector2.zero);

            _startCloudTxt = PortTripUiTheme.Label(cBar.transform, _font, "", 13f, FontStyles.Bold, PortTripUiTheme.Hex("#0F766E"), TextAlignmentOptions.MidlineRight, false);
            _startCloudTxt.enableAutoSizing = true; _startCloudTxt.fontSizeMin = 10.5f; _startCloudTxt.fontSizeMax = 13.5f;
            PortTripUiTheme.Rect(_startCloudTxt.gameObject, new Vector2(0.42f, 0), new Vector2(0.84f, 1), new Vector2(4, 0), new Vector2(-6, 0));
            _btnStartSync = PortTripUiTheme.MakeButton(cBar.transform, _font, "BtnStartSync", "", PortTripUiTheme.CreamCard, PortTripUiTheme.Hex("#1E3A8A"), 12.5f, () => Cloud?.TriggerManualSync());
            PortTripUiTheme.Rect(_btnStartSync.gameObject, new Vector2(0.85f, 0.14f), new Vector2(0.99f, 0.86f), Vector2.zero, Vector2.zero);

            // 3x3 Buyer Demand cards
            var dA = PortTripUiTheme.Card(card.transform, "StartDemandA", PortTripUiTheme.CreamCard, PortTripUiTheme.HighlightA, 2f);
            PortTripUiTheme.Rect(dA, new Vector2(0, 0), new Vector2(0.49f, 1), new Vector2(24, 186), new Vector2(-6, -248));
            _startDemA = PortTripUiTheme.Label(dA.transform, _font, "", 14.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.TopLeft, true);
            PortTripUiTheme.Stretch(_startDemA.gameObject, 12f);

            var dB = PortTripUiTheme.Card(card.transform, "StartDemandB", PortTripUiTheme.EmeraldTint, PortTripUiTheme.HighlightB, 2f);
            PortTripUiTheme.Rect(dB, new Vector2(0.51f, 0), new Vector2(1, 1), new Vector2(6, 186), new Vector2(-24, -248));
            _startDemB = PortTripUiTheme.Label(dB.transform, _font, "", 14.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.TopLeft, true);
            PortTripUiTheme.Stretch(_startDemB.gameObject, 12f);

            // Main CTA buttons (generous bottom row + dedicated ControlsHint strip below with ZERO overlap!)
            _btnStartGo = PortTripUiTheme.MakeButton(card.transform, _font, "BtnEnterHQ", "", PortTripUiTheme.Emerald, Color.white, 19f, OpenNegotiationAtHQ);
            PortTripUiTheme.Rect(_btnStartGo.gameObject, new Vector2(0.24f, 0), new Vector2(0.76f, 0), new Vector2(0, 84), new Vector2(0, 134));

            _btnStartNew = PortTripUiTheme.MakeButton(card.transform, _font, "BtnStartNewMonth", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 14.5f, RollNewMarketMonth);
            PortTripUiTheme.Rect(_btnStartNew.gameObject, new Vector2(0, 0), new Vector2(0.24f, 0), new Vector2(24, 34), new Vector2(0, 74));

            _btnStartGuide = PortTripUiTheme.MakeButton(card.transform, _font, "BtnStartGuide", "", PortTripUiTheme.Hex("#EFF6FF"), PortTripUiTheme.Hex("#1E3A8A"), 14.5f, () => OpenGuide(GuideTab.Overview, firstRun: false));
            PortTripUiTheme.Rect(_btnStartGuide.gameObject, new Vector2(0.25f, 0), new Vector2(0.41f, 0), new Vector2(4, 34), new Vector2(-4, 74));

            _btnStartHist = PortTripUiTheme.MakeButton(card.transform, _font, "BtnStartHist", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14.5f, OpenHistory);
            PortTripUiTheme.Rect(_btnStartHist.gameObject, new Vector2(0.66f, 0), new Vector2(0.82f, 0), new Vector2(0, 34), new Vector2(-6, 74));

            _btnStartExit = PortTripUiTheme.MakeButton(card.transform, _font, "BtnStartExit", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 14.5f, OpenConfirmExitOrReset);
            PortTripUiTheme.Rect(_btnStartExit.gameObject, new Vector2(0.83f, 0), new Vector2(1, 0), new Vector2(0, 34), new Vector2(-24, 74));

            var hint = PortTripUiTheme.Label(card.transform, _font, "", 12f, FontStyles.Normal, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, false);
            hint.name = "ControlsHint";
            PortTripUiTheme.Rect(hint.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(20, 6), new Vector2(-20, 28));
        }

        void BuildHudOverlay(Transform root)
        {
            _hudOverlay = new GameObject("HudOverlayR7", typeof(RectTransform));
            _hudOverlay.transform.SetParent(root, false);
            PortTripUiTheme.Stretch(_hudOverlay);

            var top = PortTripUiTheme.Card(_hudOverlay.transform, "HudTop", new Color(1f, 1f, 1f, 0.94f), PortTripUiTheme.Hex("#2563EB"), 2f);
            PortTripUiTheme.Rect(top, new Vector2(0, 1), new Vector2(1, 1), new Vector2(12, -74), new Vector2(-264, -10));

            _hudGps = PortTripUiTheme.Label(top.transform, _font, "", 18f, FontStyles.Bold, PortTripUiTheme.Hex("#1E3A8A"), TextAlignmentOptions.MidlineLeft, false);
            _hudGps.enableAutoSizing = true; _hudGps.fontSizeMin = 13f; _hudGps.fontSizeMax = 18.5f;
            PortTripUiTheme.Rect(_hudGps.gameObject, new Vector2(0, 0.46f), new Vector2(0.30f, 1), new Vector2(14, 0), new Vector2(-4, -2));
            _hudHub = PortTripUiTheme.Label(top.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.Hex("#0F766E"), TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_hudHub.gameObject, new Vector2(0, 0), new Vector2(0.30f, 0.48f), new Vector2(14, 2), new Vector2(-4, 0));

            _hudCash = PortTripUiTheme.Label(top.transform, _font, "", 14f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_hudCash.gameObject, new Vector2(0.30f, 0.48f), new Vector2(0.45f, 1), new Vector2(4, 0), new Vector2(-2, -2));
            _hudQual = PortTripUiTheme.Label(top.transform, _font, "", 12.5f, FontStyles.Bold, PortTripUiTheme.Teal, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_hudQual.gameObject, new Vector2(0.30f, 0), new Vector2(0.45f, 0.48f), new Vector2(4, 2), new Vector2(-2, 0));

            _hudTimer = PortTripUiTheme.Label(top.transform, _font, "", 14f, FontStyles.Bold, PortTripUiTheme.Hex("#C2410C"), TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_hudTimer.gameObject, new Vector2(0.44f, 0.48f), new Vector2(0.55f, 1), new Vector2(2, 0), new Vector2(-2, -2));
            _hudSpeed = PortTripUiTheme.Label(top.transform, _font, "", 12.5f, FontStyles.Bold, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_hudSpeed.gameObject, new Vector2(0.44f, 0), new Vector2(0.55f, 0.48f), new Vector2(2, 2), new Vector2(-2, 0));

            var acts = new GameObject("HudActs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            acts.transform.SetParent(top.transform, false);
            PortTripUiTheme.Rect(acts, new Vector2(0.55f, 0.14f), new Vector2(1, 0.86f), new Vector2(0, 0), new Vector2(-8, 0));
            var hl = acts.GetComponent<HorizontalLayoutGroup>(); hl.spacing = 4; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            _btnHudAuto = PortTripUiTheme.MakeButton(acts.transform, _font, "BtnAutoDrive", "", PortTripUiTheme.Hex("#0E7490"), Color.white, 11.5f, ToggleAutoDrive);
            _btnHudSpeed = PortTripUiTheme.MakeButton(acts.transform, _font, "BtnTimeScale", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 12f, CycleTimeScale);
            _btnHudMap = PortTripUiTheme.MakeButton(acts.transform, _font, "BtnMap", "", PortTripUiTheme.Hex("#2563EB"), Color.white, 11.5f, ToggleMap);
            _btnHudUnstuck = PortTripUiTheme.MakeButton(acts.transform, _font, "BtnUnstuck", "", PortTripUiTheme.CreamCard, PortTripUiTheme.Ink, 11.5f, () => Truck.UnstuckToNearestRoad());
            _btnHudTouch = PortTripUiTheme.MakeButton(acts.transform, _font, "BtnTouch", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 11.5f, () => { _touchVisible = !_touchVisible; _touchGroup.SetActive(_touchVisible); });
            _btnHudGuide = PortTripUiTheme.MakeButton(acts.transform, _font, "BtnHudGuide", "", PortTripUiTheme.Hex("#EFF6FF"), PortTripUiTheme.Hex("#1E3A8A"), 11f, () => OpenGuide(GuideTab.Overview, firstRun: false));
            _btnHudPause = PortTripUiTheme.MakeButton(acts.transform, _font, "BtnPause", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 11.5f, () => SetPaused(true));
            void SizeHudBtn(Button b, float flexW)
            {
                var le = b.gameObject.AddComponent<LayoutElement>();
                le.flexibleWidth = flexW;
                le.minWidth = 36f;
                var txt = b.GetComponentInChildren<TextMeshProUGUI>(true);
                if (txt != null) { txt.enableAutoSizing = true; txt.fontSizeMin = 8.5f; txt.fontSizeMax = 12.5f; txt.enableWordWrapping = false; }
            }
            SizeHudBtn(_btnHudAuto, 1.75f);
            SizeHudBtn(_btnHudSpeed, 0.68f);
            SizeHudBtn(_btnHudMap, 1.05f);
            SizeHudBtn(_btnHudUnstuck, 1.00f);
            SizeHudBtn(_btnHudTouch, 0.85f);
            SizeHudBtn(_btnHudGuide, 0.90f);
            SizeHudBtn(_btnHudPause, 0.88f);

            // Item 81 · 1-line contextual driving hint right below objective (non-blocking, toggleable & persistent!)
            _hudHintObj = PortTripUiTheme.Card(_hudOverlay.transform, "HudContextHint", new Color(1f, 0.99f, 0.94f, 0.92f), PortTripUiTheme.BorderSoft, 1.5f);
            PortTripUiTheme.Rect(_hudHintObj, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -104), new Vector2(390, -78));
            _hudHintTxt = PortTripUiTheme.Label(_hudHintObj.transform, _font, "", 11.5f, FontStyles.Bold, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineLeft, false);
            _hudHintTxt.enableAutoSizing = true; _hudHintTxt.fontSizeMin = 9f; _hudHintTxt.fontSizeMax = 12f; _hudHintTxt.enableWordWrapping = false;
            PortTripUiTheme.Rect(_hudHintTxt.gameObject, new Vector2(0, 0), new Vector2(0.89f, 1), new Vector2(10, 0), new Vector2(-2, 0));
            _btnHudHintToggle = PortTripUiTheme.MakeButton(_hudHintObj.transform, _font, "BtnHudHintClose", "×", PortTripUiTheme.CreamDeep, PortTripUiTheme.InkMuted, 12f, () => SetGuideHintsEnabled(false));
            PortTripUiTheme.Rect(_btnHudHintToggle.gameObject, new Vector2(0.90f, 0.14f), new Vector2(0.985f, 0.86f), Vector2.zero, Vector2.zero);

            // Dynamic AutoDrive / Jackknife Warning Status Pill (clear of contextual hint!)
            _hudStatusObj = PortTripUiTheme.Card(_hudOverlay.transform, "HudStatusPill", PortTripUiTheme.Hex("#EFF6FF"), PortTripUiTheme.Hex("#0284C7"), 1.8f);
            PortTripUiTheme.Rect(_hudStatusObj, new Vector2(0, 1), new Vector2(0, 1), new Vector2(398, -106), new Vector2(710, -78));
            _hudStatusTxt = PortTripUiTheme.Label(_hudStatusObj.transform, _font, "", 12.5f, FontStyles.Bold, PortTripUiTheme.Hex("#0C4A6E"), TextAlignmentOptions.Center, false);
            PortTripUiTheme.Stretch(_hudStatusTxt.gameObject, 4f);
            _hudStatusObj.SetActive(false);

            // Cargo loading / door-closing / sealing skip bar (Q10)
            _cargoSkipBanner = PortTripUiTheme.Card(_hudOverlay.transform, "CargoSkipBanner", PortTripUiTheme.Hex("#ECFDF5"), PortTripUiTheme.Emerald, 2f);
            PortTripUiTheme.Rect(_cargoSkipBanner, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-190f, 84f), new Vector2(190f, 126f));
            _cargoSkipTxt = PortTripUiTheme.Label(_cargoSkipBanner.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_cargoSkipTxt.gameObject, new Vector2(0, 0), new Vector2(0.72f, 1), new Vector2(12, 0), new Vector2(0, 0));
            _btnSkipAnim = PortTripUiTheme.MakeButton(_cargoSkipBanner.transform, _font, "BtnSkipAnim", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 13f, () => Truck?.SkipCargoAnimation());
            PortTripUiTheme.Rect(_btnSkipAnim.gameObject, new Vector2(0.74f, 0.14f), new Vector2(0.97f, 0.86f), Vector2.zero, Vector2.zero);
            _cargoSkipBanner.SetActive(false);

            // Emergency Overdraft Warning Badge (stacked cleanly below contextual hint strip)
            _hudOdObj = PortTripUiTheme.Card(_hudOverlay.transform, "OverdraftBadge", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 2f);
            PortTripUiTheme.Rect(_hudOdObj, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -138), new Vector2(290, -108));
            _hudOdBadge = PortTripUiTheme.Label(_hudOdObj.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.Crimson, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Stretch(_hudOdBadge.gameObject, 4f);
            _hudOdObj.SetActive(false);

            // Corner Minimap (Heading-Up synchronized with truck nose + RectMask2D clip!)
            var miniCard = PortTripUiTheme.Card(_hudOverlay.transform, "MinimapCorner", PortTripUiTheme.CreamPaper, PortTripUiTheme.Hex("#2563EB"), 2.2f);
            PortTripUiTheme.Rect(miniCard, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-248, -228), new Vector2(-12, -62));
            var miniMask = new GameObject("MinimapMask", typeof(RectTransform), typeof(RectMask2D));
            miniMask.transform.SetParent(miniCard.transform, false); PortTripUiTheme.Stretch(miniMask, 4f);
            var miniGo = new GameObject("MinimapCanvas", typeof(RectTransform), typeof(CanvasRenderer), typeof(PortTripR7Minimap));
            miniGo.transform.SetParent(miniMask.transform, false); PortTripUiTheme.Stretch(miniGo, 0f);
            _miniCompact = miniGo.GetComponent<PortTripR7Minimap>();
            miniCard.AddComponent<Button>().onClick.AddListener(ToggleMap);

            // Multi-touch controls
            _touchGroup = new GameObject("TouchControls", typeof(RectTransform));
            _touchGroup.transform.SetParent(_hudOverlay.transform, false); PortTripUiTheme.Stretch(_touchGroup);
            AddTouchPad(_touchGroup.transform, "TouchLeft", TouchAction.Left, new Vector2(0, 0), new Vector2(0, 0), new Vector2(20, 20), new Vector2(122, 114), "touch_left");
            AddTouchPad(_touchGroup.transform, "TouchRight", TouchAction.Right, new Vector2(0, 0), new Vector2(0, 0), new Vector2(138, 20), new Vector2(240, 114), "touch_right");
            AddTouchPad(_touchGroup.transform, "TouchRev", TouchAction.Reverse, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-254, 20), new Vector2(-144, 114), "touch_rev");
            AddTouchPad(_touchGroup.transform, "TouchGas", TouchAction.Gas, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-128, 20), new Vector2(-20, 132), "touch_gas");

            _btnReopen = PortTripUiTheme.MakeButton(_hudOverlay.transform, _font, "BtnReopenHub", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 16f, TryReopenHubModal);
            PortTripUiTheme.Rect(_btnReopen.gameObject, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-145f, 26f), new Vector2(145f, 76f));
            _btnReopen.gameObject.SetActive(false);
            _hudOverlay.SetActive(false);
        }

        void AddTouchPad(Transform p, string n, TouchAction a, Vector2 a0, Vector2 a1, Vector2 o0, Vector2 o1, string key)
        {
            var go = new GameObject(n, typeof(RectTransform), typeof(Image), typeof(PortTripTouchControl));
            go.transform.SetParent(p, false); PortTripUiTheme.Rect(go, a0, a1, o0, o1);
            var img = go.GetComponent<Image>(); img.sprite = PortTripUiTheme.CardSprite(); img.type = Image.Type.Sliced; img.color = new Color(1f, 0.98f, 0.90f, 0.84f);
            var c = go.GetComponent<PortTripTouchControl>(); c.Action = a; c.State = Truck.TouchState; c.Visual = img;
            var lbl = PortTripUiTheme.Label(go.transform, _font, PortTripR7Loc.T(key), 22f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            lbl.name = key; PortTripUiTheme.Stretch(lbl.gameObject);
        }

        void BuildMapOverlay(Transform root)
        {
            _mapOverlay = PortTripUiTheme.Panel(root, "MapOverlay", PortTripUiTheme.Scrim, false, true); PortTripUiTheme.Stretch(_mapOverlay);
            var card = PortTripUiTheme.Card(_mapOverlay.transform, "MapCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Teal, 3f);
            // v7/v8 fix: anchor strictly below GlobalBarR7 (bottom edge at y=-54) across ALL aspect ratios!
            PortTripUiTheme.Rect(card, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(24f, 18f), new Vector2(-24f, -66f));
            _mapTitle = PortTripUiTheme.Label(card.transform, _font, "", 17f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            _mapTitle.enableAutoSizing = true; _mapTitle.fontSizeMin = 12f; _mapTitle.fontSizeMax = 17.5f;
            PortTripUiTheme.Rect(_mapTitle.gameObject, new Vector2(0f, 1f), new Vector2(0.64f, 1f), new Vector2(20f, -52f), new Vector2(-8f, -8f));
            _btnMapMode = PortTripUiTheme.MakeButton(card.transform, _font, "BtnMapMode", "", PortTripUiTheme.Hex("#2563EB"), Color.white, 13.5f, ToggleFullMapOrientation);
            PortTripUiTheme.Rect(_btnMapMode.gameObject, new Vector2(0.65f, 1f), new Vector2(0.82f, 1f), new Vector2(0f, -50f), new Vector2(-8f, -10f));
            _btnMapClose = PortTripUiTheme.MakeButton(card.transform, _font, "BtnMapClose", "", PortTripUiTheme.Emerald, Color.white, 15f, ToggleMap);
            PortTripUiTheme.Rect(_btnMapClose.gameObject, new Vector2(0.83f, 1f), new Vector2(1f, 1f), new Vector2(0f, -50f), new Vector2(-18f, -10f));
            var fullMask = new GameObject("MapFullMask", typeof(RectTransform), typeof(RectMask2D));
            fullMask.transform.SetParent(card.transform, false); PortTripUiTheme.Rect(fullMask, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(18f, 44f), new Vector2(-18f, -58f));
            var fg = new GameObject("MapFullCanvas", typeof(RectTransform), typeof(CanvasRenderer), typeof(PortTripR7Minimap));
            fg.transform.SetParent(fullMask.transform, false); PortTripUiTheme.Stretch(fg, 0f);
            _miniFull = fg.GetComponent<PortTripR7Minimap>();
            _mapLegend = PortTripUiTheme.Label(card.transform, _font, "", 12f, FontStyles.Bold, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, false);
            _mapLegend.enableAutoSizing = true; _mapLegend.fontSizeMin = 9.5f; _mapLegend.fontSizeMax = 12.5f;
            PortTripUiTheme.Rect(_mapLegend.gameObject, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(14f, 8f), new Vector2(-14f, 40f));
            _mapOverlay.SetActive(false);
        }

        void BuildNegModal(Transform root)
        {
            _negModal = PortTripUiTheme.Panel(root, "NegModal", PortTripUiTheme.Scrim, false, true); PortTripUiTheme.Stretch(_negModal);
            var card = PortTripUiTheme.Card(_negModal.transform, "NegCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-520, -295), new Vector2(520, 295));

            _negTitle = PortTripUiTheme.Label(card.transform, _font, "", 20f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_negTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -48), new Vector2(-20, -10));

            _btnNegTabA = PortTripUiTheme.MakeButton(card.transform, _font, "TabBuyerA", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 15.5f, () => SwitchNegBuyer(ContractId.A));
            PortTripUiTheme.Rect(_btnNegTabA.gameObject, new Vector2(0.04f, 1), new Vector2(0.49f, 1), new Vector2(0, -100), new Vector2(0, -56));
            _btnNegTabB = PortTripUiTheme.MakeButton(card.transform, _font, "TabBuyerB", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 15.5f, () => SwitchNegBuyer(ContractId.B));
            PortTripUiTheme.Rect(_btnNegTabB.gameObject, new Vector2(0.51f, 1), new Vector2(0.96f, 1), new Vector2(0, -100), new Vector2(0, -56));

            _negBuyerInfo = PortTripUiTheme.Label(card.transform, _font, "", 14.5f, FontStyles.Bold, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_negBuyerInfo.gameObject, new Vector2(0.04f, 1), new Vector2(0.96f, 1), new Vector2(0, -138), new Vector2(0, -104));

            // 3-Axis panel
            _negAxesPanel = new GameObject("AxesPanel", typeof(RectTransform)); _negAxesPanel.transform.SetParent(card.transform, false);
            PortTripUiTheme.Rect(_negAxesPanel, new Vector2(0.04f, 0.14f), new Vector2(0.96f, 1), new Vector2(0, 0), new Vector2(0, -142));

            // Grade row
            _btnNegGrStd = PortTripUiTheme.MakeButton(_negAxesPanel.transform, _font, "NegGradeStd", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 14f, () => { DraftOffer.Grade = R7Grade.Standard; RefreshNegModal(); });
            PortTripUiTheme.Rect(_btnNegGrStd.gameObject, new Vector2(0.0f, 0.80f), new Vector2(0.49f, 0.96f), Vector2.zero, Vector2.zero);
            _btnNegGrPrem = PortTripUiTheme.MakeButton(_negAxesPanel.transform, _font, "NegGradePrem", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14f, () => { DraftOffer.Grade = R7Grade.Premium; RefreshNegModal(); });
            PortTripUiTheme.Rect(_btnNegGrPrem.gameObject, new Vector2(0.51f, 0.80f), new Vector2(1.0f, 0.96f), Vector2.zero, Vector2.zero);

            // Axis 1: Price USD
            _btnNegMinus = PortTripUiTheme.MakeButton(_negAxesPanel.transform, _font, "NegPriceMinus", "-$5k", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 16f, () => AdjustPrice(-5000));
            PortTripUiTheme.Rect(_btnNegMinus.gameObject, new Vector2(0.0f, 0.60f), new Vector2(0.18f, 0.75f), Vector2.zero, Vector2.zero);
            var pCard = PortTripUiTheme.Card(_negAxesPanel.transform, "PriceCard", PortTripUiTheme.CreamCard, PortTripUiTheme.BorderWarm, 2f);
            PortTripUiTheme.Rect(pCard, new Vector2(0.20f, 0.60f), new Vector2(0.80f, 0.75f), Vector2.zero, Vector2.zero);
            _negPriceVal = PortTripUiTheme.Label(pCard.transform, _font, "", 20f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Stretch(_negPriceVal.gameObject, 4f);
            _btnNegPlus = PortTripUiTheme.MakeButton(_negAxesPanel.transform, _font, "NegPricePlus", "+$5k", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 16f, () => AdjustPrice(5000));
            PortTripUiTheme.Rect(_btnNegPlus.gameObject, new Vector2(0.82f, 0.60f), new Vector2(1.0f, 0.75f), Vector2.zero, Vector2.zero);

            // Axis 2: Incoterms
            _btnNegFob = PortTripUiTheme.MakeButton(_negAxesPanel.transform, _font, "NegFOB", "FOB (Ex-Freight)", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14f, () => { DraftOffer.Incoterm = R7Incoterm.FOB; RefreshNegModal(); });
            PortTripUiTheme.Rect(_btnNegFob.gameObject, new Vector2(0.0f, 0.42f), new Vector2(0.32f, 0.56f), Vector2.zero, Vector2.zero);
            _btnNegCif = PortTripUiTheme.MakeButton(_negAxesPanel.transform, _font, "NegCIF", "CIF (+$12k Freight)", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14f, () => { DraftOffer.Incoterm = R7Incoterm.CIF; RefreshNegModal(); });
            PortTripUiTheme.Rect(_btnNegCif.gameObject, new Vector2(0.34f, 0.42f), new Vector2(0.66f, 0.56f), Vector2.zero, Vector2.zero);
            _btnNegDdp = PortTripUiTheme.MakeButton(_negAxesPanel.transform, _font, "NegDDP", "DDP (C/O 0% | MFN 12%)", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 13.5f, () => { DraftOffer.Incoterm = R7Incoterm.DDP; RefreshNegModal(); });
            PortTripUiTheme.Rect(_btnNegDdp.gameObject, new Vector2(0.68f, 0.42f), new Vector2(1.0f, 0.56f), Vector2.zero, Vector2.zero);

            // Axis 3: Payment terms
            _btnNegTt = PortTripUiTheme.MakeButton(_negAxesPanel.transform, _font, "NegTT", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 13f, () => { DraftOffer.PayTerm = R7PayTerm.TTSight; RefreshNegModal(); });
            PortTripUiTheme.Rect(_btnNegTt.gameObject, new Vector2(0.0f, 0.24f), new Vector2(0.32f, 0.38f), Vector2.zero, Vector2.zero);
            _btnNegLc = PortTripUiTheme.MakeButton(_negAxesPanel.transform, _font, "NegLC", "", PortTripUiTheme.Teal, Color.white, 13f, () => { DraftOffer.PayTerm = R7PayTerm.LC30; RefreshNegModal(); });
            PortTripUiTheme.Rect(_btnNegLc.gameObject, new Vector2(0.34f, 0.24f), new Vector2(0.66f, 0.38f), Vector2.zero, Vector2.zero);
            _btnNegNet = PortTripUiTheme.MakeButton(_negAxesPanel.transform, _font, "NegNet", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 13f, () => { DraftOffer.PayTerm = R7PayTerm.Net30; RefreshNegModal(); });
            PortTripUiTheme.Rect(_btnNegNet.gameObject, new Vector2(0.68f, 0.24f), new Vector2(1.0f, 0.38f), Vector2.zero, Vector2.zero);

            // Goodwill bar + Counter-offer notice
            var gwBg = PortTripUiTheme.Panel(_negAxesPanel.transform, "GoodwillBg", PortTripUiTheme.CreamDeep, false, false);
            PortTripUiTheme.Rect(gwBg, new Vector2(0.0f, 0.12f), new Vector2(0.58f, 0.20f), Vector2.zero, Vector2.zero);
            var gwFill = new GameObject("Fill", typeof(RectTransform), typeof(Image)); gwFill.transform.SetParent(gwBg.transform, false);
            _negGwBar = gwFill.GetComponent<Image>(); _negGwBar.color = PortTripUiTheme.Emerald;
            PortTripUiTheme.Rect(gwFill, new Vector2(0, 0), new Vector2(0.75f, 1), Vector2.zero, Vector2.zero);
            _negGwText = PortTripUiTheme.Label(_negAxesPanel.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_negGwText.gameObject, new Vector2(0.60f, 0.10f), new Vector2(1.0f, 0.22f), Vector2.zero, Vector2.zero);

            _negCounterBox = PortTripUiTheme.Card(_negAxesPanel.transform, "CounterBox", PortTripUiTheme.Hex("#FFF4D6"), PortTripUiTheme.HighlightA, 2f);
            PortTripUiTheme.Rect(_negCounterBox, new Vector2(0.0f, -0.02f), new Vector2(0.64f, 0.10f), Vector2.zero, Vector2.zero);
            _negCounterText = PortTripUiTheme.Label(_negCounterBox.transform, _font, "", 13f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Stretch(_negCounterText.gameObject, 4f);
            _btnNegAcceptCtr = PortTripUiTheme.MakeButton(_negAxesPanel.transform, _font, "BtnAcceptCounter", "", PortTripUiTheme.HighlightA, Color.white, 14f, AcceptCounterOffer);
            PortTripUiTheme.Rect(_btnNegAcceptCtr.gameObject, new Vector2(0.66f, -0.02f), new Vector2(1.0f, 0.10f), Vector2.zero, Vector2.zero);

            // Emergency Broker fallback panel (shown only when BOTH buyers locked!)
            _negBrokerPanel = PortTripUiTheme.Card(card.transform, "BrokerPanel", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 2.5f);
            PortTripUiTheme.Rect(_negBrokerPanel, new Vector2(0.08f, 0.22f), new Vector2(0.92f, 0.72f), Vector2.zero, Vector2.zero);
            _negBrokerText = PortTripUiTheme.Label(_negBrokerPanel.transform, _font, "", 17f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_negBrokerText.gameObject, new Vector2(0.06f, 0.34f), new Vector2(0.94f, 0.90f), Vector2.zero, Vector2.zero);
            _btnNegBroker = PortTripUiTheme.MakeButton(_negBrokerPanel.transform, _font, "BtnSignBroker", "", PortTripUiTheme.Crimson, Color.white, 17f, SignEmergencyBroker);
            PortTripUiTheme.Rect(_btnNegBroker.gameObject, new Vector2(0.18f, 0.08f), new Vector2(0.82f, 0.28f), Vector2.zero, Vector2.zero);
            _negBrokerPanel.SetActive(false);

            // Submit button bottom
            _btnNegSubmit = PortTripUiTheme.MakeButton(card.transform, _font, "BtnSubmitOffer", "", PortTripUiTheme.Emerald, Color.white, 18f, SubmitNegotiationOffer);
            PortTripUiTheme.Rect(_btnNegSubmit.gameObject, new Vector2(0.28f, 0.025f), new Vector2(0.72f, 0.105f), Vector2.zero, Vector2.zero);
            _negModal.SetActive(false);
        }

        void BuildBankModal(Transform root)
        {
            _bankModal = PortTripUiTheme.Panel(root, "BankModal", PortTripUiTheme.Scrim, false, true); PortTripUiTheme.Stretch(_bankModal);
            var c = PortTripUiTheme.Card(_bankModal.transform, "BankCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Hex("#5B45B8"), 3f);
            PortTripUiTheme.Rect(c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460, -230), new Vector2(460, 230));
            _bankTitle = PortTripUiTheme.Label(c.transform, _font, "", 20f, FontStyles.Bold, PortTripUiTheme.Hex("#3C2B88"), TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_bankTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -48), new Vector2(-20, -10));
            _bankBody = PortTripUiTheme.Label(c.transform, _font, "", 14.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_bankBody.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -108), new Vector2(-24, -52));
            _bankLoanTxt = PortTripUiTheme.Label(c.transform, _font, "", 15f, FontStyles.Bold, PortTripUiTheme.Teal, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_bankLoanTxt.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -172), new Vector2(-24, -112));

            _btnBankMin = PortTripUiTheme.MakeButton(c.transform, _font, "BtnBankMin", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 14.5f, () => DrawLoan(GetProcurementDeficit()));
            PortTripUiTheme.Rect(_btnBankMin.gameObject, new Vector2(0.04f, 0.42f), new Vector2(0.49f, 0.56f), Vector2.zero, Vector2.zero);
            _btnBankBuf = PortTripUiTheme.MakeButton(c.transform, _font, "BtnBankBuf", "", PortTripUiTheme.Hex("#5B45B8"), Color.white, 14.5f, () => DrawLoan(GetProcurementDeficit() + 50000));
            PortTripUiTheme.Rect(_btnBankBuf.gameObject, new Vector2(0.51f, 0.42f), new Vector2(0.96f, 0.56f), Vector2.zero, Vector2.zero);

            _btnBankFreeze = PortTripUiTheme.MakeButton(c.transform, _font, "BtnDeepFreeze", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14f, BuyDeepFreeze);
            PortTripUiTheme.Rect(_btnBankFreeze.gameObject, new Vector2(0.04f, 0.24f), new Vector2(0.49f, 0.38f), Vector2.zero, Vector2.zero);
            _btnBankFx = PortTripUiTheme.MakeButton(c.transform, _font, "BtnFxHedge", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14f, BuyFxHedge);
            PortTripUiTheme.Rect(_btnBankFx.gameObject, new Vector2(0.51f, 0.24f), new Vector2(0.96f, 0.38f), Vector2.zero, Vector2.zero);

            _btnBankDone = PortTripUiTheme.MakeButton(c.transform, _font, "BtnBankDone", "", PortTripUiTheme.Emerald, Color.white, 16f, FinishBankHub);
            PortTripUiTheme.Rect(_btnBankDone.gameObject, new Vector2(0.14f, 0.06f), new Vector2(0.76f, 0.19f), Vector2.zero, Vector2.zero);
            _btnBankClose = PortTripUiTheme.MakeButton(c.transform, _font, "BtnBankClose", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14.5f, DismissActiveModal);
            PortTripUiTheme.Rect(_btnBankClose.gameObject, new Vector2(0.78f, 0.06f), new Vector2(0.96f, 0.19f), Vector2.zero, Vector2.zero);
            _bankModal.SetActive(false);
        }

        void BuildAgroModal(Transform root)
        {
            _agroModal = PortTripUiTheme.Panel(root, "AgroModal", PortTripUiTheme.Scrim, false, true); PortTripUiTheme.Stretch(_agroModal);
            var c = PortTripUiTheme.Card(_agroModal.transform, "AgroCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Gold, 3f);
            PortTripUiTheme.Rect(c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-430, -165), new Vector2(430, 165));
            _agroTitle = PortTripUiTheme.Label(c.transform, _font, "", 20f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_agroTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -52), new Vector2(-20, -12));
            _agroBody = PortTripUiTheme.Label(c.transform, _font, "", 15.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_agroBody.gameObject, new Vector2(0.05f, 0.34f), new Vector2(0.95f, 0.82f), Vector2.zero, Vector2.zero);
            _btnAgroBank = PortTripUiTheme.MakeButton(c.transform, _font, "BtnAgroGotoBank", "", PortTripUiTheme.Hex("#5B45B8"), Color.white, 14.5f, RedirectGpsToBankFromAgro);
            PortTripUiTheme.Rect(_btnAgroBank.gameObject, new Vector2(0.04f, 0.10f), new Vector2(0.36f, 0.28f), Vector2.zero, Vector2.zero);
            _btnAgroBuy = PortTripUiTheme.MakeButton(c.transform, _font, "BtnAgroBuy", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 15f, ConfirmBuyAgroLot);
            PortTripUiTheme.Rect(_btnAgroBuy.gameObject, new Vector2(0.38f, 0.10f), new Vector2(0.80f, 0.28f), Vector2.zero, Vector2.zero);
            _btnAgroClose = PortTripUiTheme.MakeButton(c.transform, _font, "BtnAgroClose", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14.5f, DismissActiveModal);
            PortTripUiTheme.Rect(_btnAgroClose.gameObject, new Vector2(0.82f, 0.10f), new Vector2(0.96f, 0.28f), Vector2.zero, Vector2.zero);
            _agroModal.SetActive(false);
        }

        void BuildPackModal(Transform root)
        {
            _packModal = PortTripUiTheme.Panel(root, "PackModal", PortTripUiTheme.Scrim, false, true); PortTripUiTheme.Stretch(_packModal);
            var c = PortTripUiTheme.Card(_packModal.transform, "PackCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Teal, 3f);
            PortTripUiTheme.Rect(c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-430, -165), new Vector2(430, 165));
            _packTitle = PortTripUiTheme.Label(c.transform, _font, "", 20f, FontStyles.Bold, PortTripUiTheme.Teal, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_packTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -52), new Vector2(-20, -12));
            _packBody = PortTripUiTheme.Label(c.transform, _font, "", 15.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_packBody.gameObject, new Vector2(0.05f, 0.44f), new Vector2(0.95f, 0.82f), Vector2.zero, Vector2.zero);
            _btnPackMrl = PortTripUiTheme.MakeButton(c.transform, _font, "BtnPackMrl", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14.5f, BuyMrlLab);
            PortTripUiTheme.Rect(_btnPackMrl.gameObject, new Vector2(0.18f, 0.27f), new Vector2(0.82f, 0.42f), Vector2.zero, Vector2.zero);
            _btnPackDone = PortTripUiTheme.MakeButton(c.transform, _font, "BtnPackDone", "", PortTripUiTheme.Emerald, Color.white, 15.5f, ConfirmPacking);
            PortTripUiTheme.Rect(_btnPackDone.gameObject, new Vector2(0.10f, 0.07f), new Vector2(0.76f, 0.22f), Vector2.zero, Vector2.zero);
            _btnPackClose = PortTripUiTheme.MakeButton(c.transform, _font, "BtnPackClose", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14.5f, DismissActiveModal);
            PortTripUiTheme.Rect(_btnPackClose.gameObject, new Vector2(0.78f, 0.07f), new Vector2(0.94f, 0.22f), Vector2.zero, Vector2.zero);
            _packModal.SetActive(false);
        }

        void BuildCustomsModal(Transform root)
        {
            _customsModal = PortTripUiTheme.Panel(root, "CustomsModal", PortTripUiTheme.Scrim, false, true); PortTripUiTheme.Stretch(_customsModal);
            var c = PortTripUiTheme.Card(_customsModal.transform, "CustCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Hex("#364156"), 3f);
            PortTripUiTheme.Rect(c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-430, -165), new Vector2(430, 165));
            _custTitle = PortTripUiTheme.Label(c.transform, _font, "", 20f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_custTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -52), new Vector2(-20, -12));
            _custBody = PortTripUiTheme.Label(c.transform, _font, "", 15.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_custBody.gameObject, new Vector2(0.05f, 0.36f), new Vector2(0.95f, 0.82f), Vector2.zero, Vector2.zero);
            _btnCustCo = PortTripUiTheme.MakeButton(c.transform, _font, "BtnFileCO", "", PortTripUiTheme.Emerald, Color.white, 15f, () => ResolveCustoms(true));
            PortTripUiTheme.Rect(_btnCustCo.gameObject, new Vector2(0.04f, 0.10f), new Vector2(0.46f, 0.30f), Vector2.zero, Vector2.zero);
            _btnCustSkip = PortTripUiTheme.MakeButton(c.transform, _font, "BtnSkipCO", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 14f, () => ResolveCustoms(false));
            PortTripUiTheme.Rect(_btnCustSkip.gameObject, new Vector2(0.48f, 0.10f), new Vector2(0.82f, 0.30f), Vector2.zero, Vector2.zero);
            _btnCustClose = PortTripUiTheme.MakeButton(c.transform, _font, "BtnCustClose", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14.5f, DismissActiveModal);
            PortTripUiTheme.Rect(_btnCustClose.gameObject, new Vector2(0.84f, 0.10f), new Vector2(0.96f, 0.30f), Vector2.zero, Vector2.zero);
            _customsModal.SetActive(false);
        }

        void BuildEventModal(Transform root)
        {
            _eventModal = PortTripUiTheme.Panel(root, "EventModal", PortTripUiTheme.Scrim, false, true); PortTripUiTheme.Stretch(_eventModal);
            var c = PortTripUiTheme.Card(_eventModal.transform, "EventCard", PortTripUiTheme.Hex("#FFF4D6"), PortTripUiTheme.Crimson, 3f);
            PortTripUiTheme.Rect(c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-410, -145), new Vector2(410, 145));
            _evTitle = PortTripUiTheme.Label(c.transform, _font, "", 20f, FontStyles.Bold, PortTripUiTheme.Crimson, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_evTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -48), new Vector2(-20, -12));
            _evBody = PortTripUiTheme.Label(c.transform, _font, "", 15.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_evBody.gameObject, new Vector2(0.06f, 0.36f), new Vector2(0.94f, 0.80f), Vector2.zero, Vector2.zero);
            _btnEvOpt1 = PortTripUiTheme.MakeButton(c.transform, _font, "BtnEvOpt1", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 14.5f, () => { var a = _evAct1; _eventModal.SetActive(false); ResumeIfUnblocked(); a?.Invoke(); });
            PortTripUiTheme.Rect(_btnEvOpt1.gameObject, new Vector2(0.05f, 0.10f), new Vector2(0.49f, 0.30f), Vector2.zero, Vector2.zero);
            _btnEvOpt2 = PortTripUiTheme.MakeButton(c.transform, _font, "BtnEvOpt2", "", PortTripUiTheme.Emerald, Color.white, 14.5f, () => { var a = _evAct2; _eventModal.SetActive(false); ResumeIfUnblocked(); a?.Invoke(); });
            PortTripUiTheme.Rect(_btnEvOpt2.gameObject, new Vector2(0.51f, 0.10f), new Vector2(0.95f, 0.30f), Vector2.zero, Vector2.zero);
            _eventModal.SetActive(false);
        }

        void BuildNextStopModal(Transform root)
        {
            _nextStopModal = PortTripUiTheme.Panel(root, "NextStopModal", PortTripUiTheme.ScrimSoft, false, true);
            PortTripUiTheme.Stretch(_nextStopModal);
            var c = PortTripUiTheme.Card(_nextStopModal.transform, "NextStopCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Emerald, 3f);
            PortTripUiTheme.Rect(c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-360, -135), new Vector2(360, 135));
            _nextStopTitle = PortTripUiTheme.Label(c.transform, _font, "", 16f, FontStyles.Bold, PortTripUiTheme.Teal, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_nextStopTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -46), new Vector2(-20, -12));
            _nextStopHubTxt = PortTripUiTheme.Label(c.transform, _font, "", 22f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_nextStopHubTxt.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -88), new Vector2(-20, -50));
            _nextStopReasonTxt = PortTripUiTheme.Label(c.transform, _font, "", 15.5f, FontStyles.Normal, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_nextStopReasonTxt.gameObject, new Vector2(0.06f, 0.34f), new Vector2(0.94f, 0.64f), Vector2.zero, Vector2.zero);
            _btnNextContinue = PortTripUiTheme.MakeButton(c.transform, _font, "BtnNextContinue", "", PortTripUiTheme.Emerald, Color.white, 17f, ConfirmContinueNextLeg);
            PortTripUiTheme.Rect(_btnNextContinue.gameObject, new Vector2(0.24f, 0.09f), new Vector2(0.76f, 0.28f), Vector2.zero, Vector2.zero);
            _nextStopModal.SetActive(false);
        }

        void BuildBlockedModal(Transform root)
        {
            _blockedModal = PortTripUiTheme.Panel(root, "BlockedModal", PortTripUiTheme.ScrimSoft, false, true);
            PortTripUiTheme.Stretch(_blockedModal);
            var c = PortTripUiTheme.Card(_blockedModal.transform, "BlockedCard", PortTripUiTheme.Hex("#FFF4D6"), PortTripUiTheme.Crimson, 3f);
            PortTripUiTheme.Rect(c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-370, -135), new Vector2(370, 135));
            _blockedTitle = PortTripUiTheme.Label(c.transform, _font, "", 19f, FontStyles.Bold, PortTripUiTheme.Crimson, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_blockedTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -50), new Vector2(-20, -12));
            _blockedBody = PortTripUiTheme.Label(c.transform, _font, "", 15f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_blockedBody.gameObject, new Vector2(0.06f, 0.34f), new Vector2(0.94f, 0.72f), Vector2.zero, Vector2.zero);
            _btnBlockedManual = PortTripUiTheme.MakeButton(c.transform, _font, "BtnBlockedManual", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 15.5f, () => { _blockedModal.SetActive(false); AutoDrive.TakeoverManual(); Truck.UseExternalOverride = false; Truck.ExternalOverrideIsAutoDrive = false; RefreshAutoDriveUi(); ResumeIfUnblocked(); });
            PortTripUiTheme.Rect(_btnBlockedManual.gameObject, new Vector2(0.08f, 0.10f), new Vector2(0.48f, 0.29f), Vector2.zero, Vector2.zero);
            _btnBlockedClear = PortTripUiTheme.MakeButton(c.transform, _font, "BtnBlockedClear", "", PortTripUiTheme.Emerald, Color.white, 15.5f, () => { World.Graph.ClearBlockedEdges(); AutoDrive.ClearBlockedStop(); _blockedModal.SetActive(false); RefreshAutoDriveUi(); ResumeIfUnblocked(); });
            PortTripUiTheme.Rect(_btnBlockedClear.gameObject, new Vector2(0.52f, 0.10f), new Vector2(0.92f, 0.29f), Vector2.zero, Vector2.zero);
            _blockedModal.SetActive(false);
        }

        void BuildDeliverBanner(Transform root)
        {
            _deliverBanner = PortTripUiTheme.Card(root, "DeliveryBanner", PortTripUiTheme.CreamPaper, PortTripUiTheme.Gold, 3f);
            PortTripUiTheme.Rect(_deliverBanner, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-380f, 34f), new Vector2(380f, 94f));
            _deliverBanner.AddComponent<Button>().onClick.AddListener(FinishDeliveryToSummary);
            _deliverTxt = PortTripUiTheme.Label(_deliverBanner.transform, _font, "", 19f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Stretch(_deliverTxt.gameObject, 10f);
            _deliverBanner.SetActive(false);
        }

        void BuildSummaryOverlay(Transform root)
        {
            _summaryOverlay = PortTripUiTheme.Panel(root, "SummaryOverlay", PortTripUiTheme.Scrim, false, true); PortTripUiTheme.Stretch(_summaryOverlay);
            var card = PortTripUiTheme.Card(_summaryOverlay.transform, "SummaryCard", PortTripUiTheme.Hex("#FFFFFF"), PortTripUiTheme.BorderWarm, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-565, -325), new Vector2(565, 320));

            _sumTitle = PortTripUiTheme.Label(card.transform, _font, "", 22f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_sumTitle.gameObject, new Vector2(0, 1), new Vector2(0.70f, 1), new Vector2(26, -46), new Vector2(0, -10));
            _sumSession = PortTripUiTheme.Label(card.transform, _font, "", 13.5f, FontStyles.Normal, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineRight, false);
            PortTripUiTheme.Rect(_sumSession.gameObject, new Vector2(0.68f, 1), new Vector2(1, 1), new Vector2(0, -44), new Vector2(-26, -12));

            // KPI banner
            var kb = PortTripUiTheme.Card(card.transform, "KpiBanner", PortTripUiTheme.EmeraldTint, PortTripUiTheme.Emerald, 2f);
            PortTripUiTheme.Rect(kb, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -98), new Vector2(-26, -52));
            _sumKpi = PortTripUiTheme.Label(kb.transform, _font, "", 16.5f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            _sumKpi.enableAutoSizing = true; _sumKpi.fontSizeMin = 12.5f; _sumKpi.fontSizeMax = 17f;
            PortTripUiTheme.Rect(_sumKpi.gameObject, new Vector2(0, 0), new Vector2(0.64f, 1), new Vector2(16, 0), new Vector2(-6, 0));
            _sumSlaBadge = PortTripUiTheme.Label(kb.transform, _font, "", 14f, FontStyles.Bold, PortTripUiTheme.Emerald, TextAlignmentOptions.MidlineRight, false);
            PortTripUiTheme.Rect(_sumSlaBadge.gameObject, new Vector2(0.64f, 0), new Vector2(1, 1), new Vector2(6, 0), new Vector2(-16, 0));

            // Projector-friendly crisp ERP P&L table (right-aligned tabular figures!)
            var tbl = PortTripUiTheme.Card(card.transform, "ErpTable", PortTripUiTheme.Hex("#F9FBF9"), PortTripUiTheme.BorderSoft, 2f);
            PortTripUiTheme.Rect(tbl, new Vector2(0, 0), new Vector2(1, 1), new Vector2(26, 134), new Vector2(-26, -110));

            var hdr = PortTripUiTheme.Panel(tbl.transform, "ErpHdr", PortTripUiTheme.Hex("#0E4F3D"), false, false);
            PortTripUiTheme.Rect(hdr, new Vector2(0, 1), new Vector2(1, 1), new Vector2(2, -38), new Vector2(-2, -2));
            _sumHeaderL = PortTripUiTheme.Label(hdr.transform, _font, "", 15f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_sumHeaderL.gameObject, new Vector2(0, 0), new Vector2(0.72f, 1), new Vector2(20, 0), new Vector2(0, 0));
            _sumHeaderV = PortTripUiTheme.Label(hdr.transform, _font, "", 15f, FontStyles.Bold, Color.white, TextAlignmentOptions.MidlineRight, false);
            PortTripUiTheme.Rect(_sumHeaderV.gameObject, new Vector2(0.72f, 0), new Vector2(1, 1), new Vector2(0, 0), new Vector2(-24, 0));

            _erpLabels = PortTripUiTheme.Label(tbl.transform, _font, "", 16f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.TopLeft, false);
            _erpLabels.lineSpacing = 22f;
            PortTripUiTheme.Rect(_erpLabels.gameObject, new Vector2(0, 0), new Vector2(0.72f, 1), new Vector2(22, 16), new Vector2(0, -52));

            _erpValues = PortTripUiTheme.Label(tbl.transform, _font, "", 16.5f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.TopRight, false);
            _erpValues.lineSpacing = 22f;
            PortTripUiTheme.Rect(_erpValues.gameObject, new Vector2(0.70f, 0), new Vector2(1, 1), new Vector2(0, 16), new Vector2(-24, -52));

            // Identity strip (logo + student ONCE on Summary!) + Cloud Sync status right side
            var idStrip = PortTripUiTheme.Card(card.transform, "SummaryIdentityStrip", PortTripUiTheme.Hex("#FCFCFA"), PortTripUiTheme.Hex("#0A4F8A"), 1.8f);
            PortTripUiTheme.Rect(idStrip, new Vector2(0, 0), new Vector2(1, 0), new Vector2(26, 68), new Vector2(-26, 124));
            var sl = new GameObject("SumLogo", typeof(RectTransform), typeof(Image)); sl.transform.SetParent(idStrip.transform, false);
            PortTripUiTheme.Rect(sl, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(12, -24), new Vector2(68, 24));
            var si = sl.GetComponent<Image>(); si.sprite = SchoolLogoSprite; si.preserveAspect = true;
            _sumStudent = PortTripUiTheme.Label(idStrip.transform, _font, "", 16f, FontStyles.Bold, PortTripUiTheme.Hex("#0B355C"), TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_sumStudent.gameObject, new Vector2(0, 0), new Vector2(0.38f, 1), new Vector2(78, 0), new Vector2(-4, 0));
            _sumAssistNote = PortTripUiTheme.Label(idStrip.transform, _font, "", 12f, FontStyles.Bold, PortTripUiTheme.Hex("#0E7490"), TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_sumAssistNote.gameObject, new Vector2(0.38f, 0), new Vector2(0.62f, 1), new Vector2(2, 0), new Vector2(-2, 0));
            _sumCloudTxt = PortTripUiTheme.Label(idStrip.transform, _font, "", 13f, FontStyles.Bold, PortTripUiTheme.Hex("#0F766E"), TextAlignmentOptions.MidlineRight, false);
            _sumCloudTxt.enableAutoSizing = true; _sumCloudTxt.fontSizeMin = 10f; _sumCloudTxt.fontSizeMax = 13f;
            PortTripUiTheme.Rect(_sumCloudTxt.gameObject, new Vector2(0.62f, 0), new Vector2(0.84f, 1), new Vector2(4, 0), new Vector2(-8, 0));
            _btnSumSync = PortTripUiTheme.MakeButton(idStrip.transform, _font, "BtnSumSync", "", PortTripUiTheme.Hex("#EFF6FF"), PortTripUiTheme.Hex("#1E3A8A"), 12.5f, () => Cloud?.TriggerManualSync());
            PortTripUiTheme.Rect(_btnSumSync.gameObject, new Vector2(0.85f, 0.16f), new Vector2(0.985f, 0.84f), Vector2.zero, Vector2.zero);

            var bb = new GameObject("SumBtns", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            bb.transform.SetParent(card.transform, false); PortTripUiTheme.Rect(bb, new Vector2(0, 0), new Vector2(1, 0), new Vector2(26, 14), new Vector2(-26, 56));
            var bl = bb.GetComponent<HorizontalLayoutGroup>(); bl.spacing = 12; bl.childControlWidth = bl.childControlHeight = true; bl.childForceExpandWidth = bl.childForceExpandHeight = true;
            _btnSumReplay = PortTripUiTheme.MakeButton(bb.transform, _font, "BtnSumReplay", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 16f, () => ShowStartScreen(keepMarket: true));
            _btnSumNew = PortTripUiTheme.MakeButton(bb.transform, _font, "BtnSumNew", "", PortTripUiTheme.Emerald, Color.white, 16f, RollNewMarketMonth);
            _btnSumHist = PortTripUiTheme.MakeButton(bb.transform, _font, "BtnSumHist", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 16f, OpenHistory);
            _btnSumExit = PortTripUiTheme.MakeButton(bb.transform, _font, "BtnSumExit", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 16f, OpenConfirmExitOrReset);
            _summaryOverlay.SetActive(false);
        }

        void BuildHistoryOverlay(Transform root)
        {
            _historyOverlay = PortTripUiTheme.Panel(root, "HistoryOverlay", PortTripUiTheme.Scrim, false, true); PortTripUiTheme.Stretch(_historyOverlay);
            var card = PortTripUiTheme.Card(_historyOverlay.transform, "HistCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460, -250), new Vector2(460, 250));
            _histTitle = PortTripUiTheme.Label(card.transform, _font, "", 20f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_histTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(22, -48), new Vector2(-22, -10));
            var sc = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            sc.transform.SetParent(card.transform, false); PortTripUiTheme.Rect(sc, new Vector2(0, 0), new Vector2(1, 1), new Vector2(22, 66), new Vector2(-22, -56));
            sc.GetComponent<Image>().color = PortTripUiTheme.CreamCard;
            var ct = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            ct.transform.SetParent(sc.transform, false); _histContent = ct.GetComponent<RectTransform>();
            _histContent.anchorMin = new Vector2(0, 1); _histContent.anchorMax = new Vector2(1, 1); _histContent.pivot = new Vector2(0.5f, 1);
            var vl = ct.GetComponent<VerticalLayoutGroup>(); vl.padding = new RectOffset(8, 8, 8, 8); vl.spacing = 6; vl.childControlWidth = true; vl.childControlHeight = false; vl.childForceExpandWidth = true;
            ct.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = sc.GetComponent<ScrollRect>(); sr.viewport = sc.GetComponent<RectTransform>(); sr.content = _histContent; sr.horizontal = false;
            _histEmpty = PortTripUiTheme.Label(sc.transform, _font, "", 15f, FontStyles.Italic, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Stretch(_histEmpty.gameObject, 20f);
            _btnHistClear = PortTripUiTheme.MakeButton(card.transform, _font, "BtnHistClear", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 15f, () => { PortTripR7HistoryService.Clear(); PopulateHistory(); });
            PortTripUiTheme.Rect(_btnHistClear.gameObject, new Vector2(0, 0), new Vector2(0.28f, 0), new Vector2(22, 14), new Vector2(0, 54));
            _btnHistBack = PortTripUiTheme.MakeButton(card.transform, _font, "BtnHistBack", "", PortTripUiTheme.Emerald, Color.white, 16f, () => _historyOverlay.SetActive(false));
            PortTripUiTheme.Rect(_btnHistBack.gameObject, new Vector2(0.72f, 0), new Vector2(1, 0), new Vector2(0, 14), new Vector2(-22, 54));
            _historyOverlay.SetActive(false);
        }

        void BuildPauseOverlay(Transform root)
        {
            _pauseOverlay = PortTripUiTheme.Panel(root, "PauseOverlay", PortTripUiTheme.Scrim, false, true); PortTripUiTheme.Stretch(_pauseOverlay);
            var card = PortTripUiTheme.Card(_pauseOverlay.transform, "PauseCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-255, -205), new Vector2(255, 205));
            var body = new GameObject("Body", typeof(RectTransform), typeof(VerticalLayoutGroup));
            body.transform.SetParent(card.transform, false); PortTripUiTheme.Stretch(body);
            var v = body.GetComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(28, 28, 24, 24); v.spacing = 11; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = v.childForceExpandHeight = true;
            _pauseTitle = PortTripUiTheme.Label(body.transform, _font, "", 16.5f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            _btnResume = PortTripUiTheme.MakeButton(body.transform, _font, "BtnResume", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 18f, () => SetPaused(false));
            _btnPauseGuide = PortTripUiTheme.MakeButton(body.transform, _font, "BtnPauseGuide", "", PortTripUiTheme.Hex("#EFF6FF"), PortTripUiTheme.Hex("#1E3A8A"), 17f, () => OpenGuide(GuideTab.Overview, firstRun: false));
            _btnPauseMenu = PortTripUiTheme.MakeButton(body.transform, _font, "BtnPauseMenu", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 17f, () => { SetPaused(false); ShowStartScreen(keepMarket: true); });
            _btnPauseExit = PortTripUiTheme.MakeButton(body.transform, _font, "BtnPauseExit", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 17f, OpenConfirmExitOrReset);
            _pauseOverlay.SetActive(false);
        }

        void BuildConfirmOverlay(Transform root)
        {
            _confirmOverlay = PortTripUiTheme.Panel(root, "ConfirmOverlay", PortTripUiTheme.Scrim, false, true); PortTripUiTheme.Stretch(_confirmOverlay);
            var card = PortTripUiTheme.Card(_confirmOverlay.transform, "ConfirmCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Crimson, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-270, -105), new Vector2(270, 105));
            _confirmTitle = PortTripUiTheme.Label(card.transform, _font, "", 19f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_confirmTitle.gameObject, new Vector2(0, 0.48f), new Vector2(1, 1), new Vector2(20, 4), new Vector2(-20, -14));
            _btnConfNo = PortTripUiTheme.MakeButton(card.transform, _font, "BtnConfNo", "", PortTripUiTheme.Emerald, Color.white, 17f, CloseConfirm);
            PortTripUiTheme.Rect(_btnConfNo.gameObject, new Vector2(0.06f, 0.14f), new Vector2(0.48f, 0.44f), Vector2.zero, Vector2.zero);
            _btnConfYes = PortTripUiTheme.MakeButton(card.transform, _font, "BtnConfYes", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 17f, () => { var a = _confirmAction; CloseConfirm(); a?.Invoke(); });
            PortTripUiTheme.Rect(_btnConfYes.gameObject, new Vector2(0.52f, 0.14f), new Vector2(0.94f, 0.44f), Vector2.zero, Vector2.zero);
            _confirmOverlay.SetActive(false);
        }

        // ============ ITEM 81 · 3-TAB GUIDE & ROUTE DIAGRAM ============

        void BuildGuideOverlay(Transform root)
        {
            _guideOverlay = PortTripUiTheme.Panel(root, "GuideOverlay", PortTripUiTheme.Scrim, false, true);
            PortTripUiTheme.Stretch(_guideOverlay);

            var card = PortTripUiTheme.Card(_guideOverlay.transform, "GuideCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Hex("#0E7490"), 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.91f), Vector2.zero, Vector2.zero);

            _guideTitle = PortTripUiTheme.Label(card.transform, _font, "", 20f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            _guideTitle.enableAutoSizing = true; _guideTitle.fontSizeMin = 14f; _guideTitle.fontSizeMax = 21f;
            PortTripUiTheme.Rect(_guideTitle.gameObject, new Vector2(0, 1), new Vector2(0.45f, 1), new Vector2(22, -52), new Vector2(-8, -10));

            var tabBar = new GameObject("GuideTabBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabBar.transform.SetParent(card.transform, false);
            PortTripUiTheme.Rect(tabBar, new Vector2(0.46f, 1), new Vector2(0.99f, 1), new Vector2(0, -50), new Vector2(-18, -12));
            var thl = tabBar.GetComponent<HorizontalLayoutGroup>();
            thl.spacing = 6; thl.childControlWidth = thl.childControlHeight = true; thl.childForceExpandWidth = thl.childForceExpandHeight = true;
            string[] tNames = { "BtnGuideTabOverview", "BtnGuideTabControls", "BtnGuideTabBusiness" };
            for (int i = 0; i < 3; i++)
            {
                var tab = (GuideTab)i;
                _guideTabBtns[i] = PortTripUiTheme.MakeButton(tabBar.transform, _font, tNames[i], "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14.5f, () => SelectGuideTab(tab));
            }

            // Tab 1: Overview (Role + Route Diagram + Status Legend)
            var pOv = new GameObject("GuidePageOverview", typeof(RectTransform));
            pOv.transform.SetParent(card.transform, false);
            PortTripUiTheme.Rect(pOv, new Vector2(0, 0), new Vector2(1, 1), new Vector2(20, 62), new Vector2(-20, -58));
            _guideTabPages[0] = pOv;

            var roleCard = PortTripUiTheme.Card(pOv.transform, "GuideRoleCard", PortTripUiTheme.EmeraldTint, PortTripUiTheme.Emerald, 1.8f);
            PortTripUiTheme.Rect(roleCard, new Vector2(0, 0.70f), new Vector2(1, 0.99f), Vector2.zero, Vector2.zero);
            _guideOvRole = PortTripUiTheme.Label(roleCard.transform, _font, "", 15f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, true);
            _guideOvRole.enableAutoSizing = true; _guideOvRole.fontSizeMin = 11.5f; _guideOvRole.fontSizeMax = 15.5f;
            PortTripUiTheme.Rect(_guideOvRole.gameObject, new Vector2(0, 0.44f), new Vector2(1, 0.96f), new Vector2(14, 0), new Vector2(-14, 0));
            _guideOvStep1 = PortTripUiTheme.Label(roleCard.transform, _font, "", 13.5f, FontStyles.Normal, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineLeft, true);
            _guideOvStep1.enableAutoSizing = true; _guideOvStep1.fontSizeMin = 10.5f; _guideOvStep1.fontSizeMax = 14f;
            PortTripUiTheme.Rect(_guideOvStep1.gameObject, new Vector2(0, 0.04f), new Vector2(1, 0.48f), new Vector2(14, 0), new Vector2(-14, 0));

            var rtCard = PortTripUiTheme.Card(pOv.transform, "GuideRouteCard", Color.white, PortTripUiTheme.BorderWarm, 2f);
            PortTripUiTheme.Rect(rtCard, new Vector2(0, 0.09f), new Vector2(1, 0.67f), Vector2.zero, Vector2.zero);
            _guideRouteTitle = PortTripUiTheme.Label(rtCard.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_guideRouteTitle.gameObject, new Vector2(0, 1), new Vector2(0.48f, 1), new Vector2(14, -30), new Vector2(-4, -4));

            var lgRow = new GameObject("GuideLegend", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            lgRow.transform.SetParent(rtCard.transform, false);
            PortTripUiTheme.Rect(lgRow, new Vector2(0.48f, 1), new Vector2(0.99f, 1), new Vector2(0, -30), new Vector2(-12, -4));
            var lhl = lgRow.GetComponent<HorizontalLayoutGroup>();
            lhl.spacing = 8; lhl.childControlWidth = lhl.childControlHeight = true; lhl.childForceExpandWidth = true; lhl.childForceExpandHeight = true;
            TextMeshProUGUI MakeLegend(string n, Color bg, Color fg)
            {
                var p = PortTripUiTheme.Card(lgRow.transform, n, bg, fg, 1.2f);
                var lb = PortTripUiTheme.Label(p.transform, _font, "", 10.5f, FontStyles.Bold, fg, TextAlignmentOptions.Center, false);
                lb.enableAutoSizing = true; lb.fontSizeMin = 8f; lb.fontSizeMax = 11f;
                PortTripUiTheme.Stretch(lb.gameObject, 2f);
                return lb;
            }
            _guideLgDone = MakeLegend("LgDone", PortTripUiTheme.Hex("#ECFDF5"), PortTripUiTheme.Emerald);
            _guideLgNext = MakeLegend("LgNext", PortTripUiTheme.Hex("#FFF7D6"), PortTripUiTheme.Hex("#B45309"));
            _guideLgPend = MakeLegend("LgPend", PortTripUiTheme.CreamPaper, PortTripUiTheme.Hex("#1E3A8A"));
            _guideLgDim = MakeLegend("LgDim", PortTripUiTheme.Hex("#F3F4F6"), PortTripUiTheme.Hex("#6B7280"));

            var diagGo = new GameObject("GuideRouteDiagram", typeof(RectTransform), typeof(CanvasRenderer), typeof(PortTripR7RouteDiagram));
            diagGo.transform.SetParent(rtCard.transform, false);
            PortTripUiTheme.Rect(diagGo, new Vector2(0, 0), new Vector2(1, 1), new Vector2(8, 6), new Vector2(-8, -32));
            _guideRouteDiagram = diagGo.GetComponent<PortTripR7RouteDiagram>();
            _guideRouteDiagram.raycastTarget = false;
            _guideRouteDiagram.AttachIconOverlay();

            _guideOvCloseNote = PortTripUiTheme.Label(pOv.transform, _font, "", 12f, FontStyles.Italic, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_guideOvCloseNote.gameObject, new Vector2(0, 0), new Vector2(1, 0.08f), Vector2.zero, Vector2.zero);

            // Tab 2: Controls
            var pCt = new GameObject("GuidePageControls", typeof(RectTransform));
            pCt.transform.SetParent(card.transform, false);
            PortTripUiTheme.Rect(pCt, new Vector2(0, 0), new Vector2(1, 1), new Vector2(20, 62), new Vector2(-20, -58));
            var ctVl = pCt.AddComponent<VerticalLayoutGroup>();
            ctVl.spacing = 10; ctVl.padding = new RectOffset(4, 4, 8, 8); ctVl.childControlWidth = ctVl.childControlHeight = true; ctVl.childForceExpandWidth = ctVl.childForceExpandHeight = true;
            for (int i = 0; i < 5; i++)
            {
                Color bg = i == 4 ? PortTripUiTheme.Hex("#EFF6FF") : (i == 1 ? PortTripUiTheme.EmeraldTint : PortTripUiTheme.CreamCard);
                Color bd = i == 4 ? PortTripUiTheme.Hex("#2563EB") : (i == 1 ? PortTripUiTheme.Emerald : PortTripUiTheme.BorderWarm);
                var row = PortTripUiTheme.Card(pCt.transform, $"GuideCtrl_{i}", bg, bd, 1.5f);
                var lb = PortTripUiTheme.Label(row.transform, _font, "", 15f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, true);
                lb.enableAutoSizing = true; lb.fontSizeMin = 11f; lb.fontSizeMax = 15.5f;
                PortTripUiTheme.Stretch(lb.gameObject, 12f);
                _guideCtTexts[i] = lb;
            }
            _guideTabPages[1] = pCt;

            // Tab 3: Business (C/O, FTA, Tariff, Loan & Fixed Illustrative USD Example)
            var pBz = new GameObject("GuidePageBusiness", typeof(RectTransform));
            pBz.transform.SetParent(card.transform, false);
            PortTripUiTheme.Rect(pBz, new Vector2(0, 0), new Vector2(1, 1), new Vector2(20, 62), new Vector2(-20, -58));
            var bzVl = pBz.AddComponent<VerticalLayoutGroup>();
            bzVl.spacing = 12; bzVl.padding = new RectOffset(4, 4, 10, 10); bzVl.childControlWidth = bzVl.childControlHeight = true; bzVl.childForceExpandWidth = bzVl.childForceExpandHeight = true;
            for (int i = 0; i < 4; i++)
            {
                Color bg = i == 3 ? PortTripUiTheme.Hex("#FFF4D6") : PortTripUiTheme.CreamCard;
                Color bd = i == 3 ? PortTripUiTheme.Hex("#D97706") : PortTripUiTheme.Teal;
                var row = PortTripUiTheme.Card(pBz.transform, $"GuideBiz_{i}", bg, bd, i == 3 ? 2.2f : 1.5f);
                var lb = PortTripUiTheme.Label(row.transform, _font, "", 15f, FontStyles.Bold, i == 3 ? PortTripUiTheme.Hex("#78350F") : PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, true);
                lb.enableAutoSizing = true; lb.fontSizeMin = 11f; lb.fontSizeMax = 15.5f;
                PortTripUiTheme.Stretch(lb.gameObject, 12f);
                _guideBzTexts[i] = lb;
            }
            _guideTabPages[2] = pBz;

            // Footer: persistent hint toggle + Skip (first-run) + Close/Back to Game
            _btnGuideHints = PortTripUiTheme.MakeButton(card.transform, _font, "BtnGuideHints", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14f, () => SetGuideHintsEnabled(!_guideHintsEnabled));
            PortTripUiTheme.Rect(_btnGuideHints.gameObject, new Vector2(0, 0), new Vector2(0.24f, 0), new Vector2(20, 12), new Vector2(0, 52));

            _btnGuideSkip = PortTripUiTheme.MakeButton(card.transform, _font, "BtnGuideSkip", "", PortTripUiTheme.CreamCard, PortTripUiTheme.InkMuted, 14.5f, CloseGuide);
            PortTripUiTheme.Rect(_btnGuideSkip.gameObject, new Vector2(0.56f, 0), new Vector2(0.75f, 0), new Vector2(0, 12), new Vector2(-6, 52));

            _btnGuideClose = PortTripUiTheme.MakeButton(card.transform, _font, "BtnGuideClose", "", PortTripUiTheme.Emerald, Color.white, 15.5f, CloseGuide);
            PortTripUiTheme.Rect(_btnGuideClose.gameObject, new Vector2(0.76f, 0), new Vector2(1, 0), new Vector2(0, 12), new Vector2(-20, 52));

            _guideOverlay.SetActive(false);
        }

        public void OpenGuide(GuideTab tab = GuideTab.Overview, bool firstRun = false)
        {
            if (_guideOverlay == null) return;
            if (!IsGuideOpen)
            {
                _guidePrevPausedByUser = _pausedByUser;
                _guidePrevFocus = EventSystem.current?.currentSelectedGameObject;
                _guideFirstRunOpen = firstRun;
                HideToast();
            }
            ActiveGuideTab = tab;
            _guideOverlay.SetActive(true);
            _guideOverlay.transform.SetAsLastSibling();
            if (_focusRing != null) _focusRing.transform.SetAsLastSibling();
            var gbar = _canvas?.transform.Find("GlobalBarR7");
            if (gbar != null) gbar.SetAsLastSibling();

            Truck.IsPaused = true;
            Truck.TouchState.ClearAll();
            Time.timeScale = 0f;

            SelectGuideTab(tab);
            SelectControl(_btnGuideClose);
        }

        public void SelectGuideTab(GuideTab tab)
        {
            ActiveGuideTab = tab;
            RefreshGuideModal();
        }

        public void CloseGuide()
        {
            if (_guideOverlay == null || !IsGuideOpen) return;
            _guideOverlay.SetActive(false);
            _guideClosedFrame = Time.frameCount;

            if (_guideFirstRunOpen || !PortTripR7Guide.GetSeen(PlayerPrefs.GetInt))
            {
                _guideFirstRunOpen = false;
                PortTripR7Guide.SetSeen(true, PlayerPrefs.SetInt);
                if (!PortTripR7Guide.UseMemoryOverride) PlayerPrefs.Save();
            }

            bool shouldRemainFrozen = _guidePrevPausedByUser || AnyFreezeModalOpen || IsStartOpen || IsSummaryOpen;
            if (IsStartOpen || IsSummaryOpen)
            {
                Truck.IsPaused = true;
                Time.timeScale = 1f;
                if (_guidePrevFocus != null && _guidePrevFocus.activeInHierarchy)
                    EventSystem.current?.SetSelectedGameObject(_guidePrevFocus);
                else if (IsStartOpen)
                    SelectControl(_btnStartGo);
            }
            else if (shouldRemainFrozen)
            {
                Truck.IsPaused = true;
                Truck.TouchState.ClearAll();
                Time.timeScale = 0f;
                if (_guidePrevFocus != null && _guidePrevFocus.activeInHierarchy)
                    EventSystem.current?.SetSelectedGameObject(_guidePrevFocus);
            }
            else
            {
                Truck.IsPaused = false;
                Time.timeScale = AutoDrive.Enabled ? AutoDrive.CurrentTimeScale : 1f;
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            }
            RefreshAutoDriveUi();
            RefreshHudContextHint();
        }

        public void SetGuideHintsEnabled(bool enabled)
        {
            _guideHintsEnabled = enabled;
            PortTripR7Guide.SetHintsEnabled(enabled, PlayerPrefs.SetInt);
            if (!PortTripR7Guide.UseMemoryOverride) PlayerPrefs.Save();
            RefreshGuideModal();
            RefreshHudContextHint();
        }

        void RefreshGuideModal()
        {
            if (_guideOverlay == null) return;
            _guideTitle.text = PortTripR7Loc.T("guide_title");
            string[] tabKeys = { "guide_tab_overview", "guide_tab_controls", "guide_tab_business" };
            for (int i = 0; i < 3; i++)
            {
                bool active = (int)ActiveGuideTab == i;
                PortTripUiTheme.SetBtnText(_guideTabBtns[i], PortTripR7Loc.T(tabKeys[i]));
                _guideTabBtns[i].GetComponent<Image>().color = active ? PortTripUiTheme.Emerald : PortTripUiTheme.CreamDeep;
                _guideTabBtns[i].GetComponentInChildren<TextMeshProUGUI>().color = active ? Color.white : PortTripUiTheme.Ink;
                _guideTabPages[i].SetActive(active);
            }

            _guideOvRole.text = PortTripR7Loc.T("guide_ov_role");
            _guideOvStep1.text = PortTripR7Loc.T("guide_ov_step1");
            _guideOvCloseNote.text = PortTripR7Loc.T((IsStartOpen || _guideFirstRunOpen) ? "guide_ov_close_note" : "guide_ov_close_trip");
            _guideRouteTitle.text = PortTripR7Loc.T("guide_route_title");
            _guideLgDone.text = PortTripR7Loc.T("guide_lg_done");
            _guideLgNext.text = PortTripR7Loc.T("guide_lg_next");
            _guideLgPend.text = PortTripR7Loc.T("guide_lg_pend");
            _guideLgDim.text = PortTripR7Loc.T("guide_lg_dim");

            string[] ctKeys = { "guide_ct_drive", "guide_ct_auto", "guide_ct_take", "guide_ct_flow", "guide_ct_freeze" };
            for (int i = 0; i < 5; i++) _guideCtTexts[i].text = PortTripR7Loc.T(ctKeys[i]);

            string[] bzKeys = { "guide_bz_co", "guide_bz_loan", "guide_bz_erp", "guide_bz_ex" };
            for (int i = 0; i < 4; i++) _guideBzTexts[i].text = PortTripR7Loc.T(bzKeys[i]);

            PortTripUiTheme.SetBtnText(_btnGuideHints, PortTripR7Loc.T(_guideHintsEnabled ? "guide_hints_on" : "guide_hints_off"));
            _btnGuideHints.GetComponent<Image>().color = _guideHintsEnabled ? PortTripUiTheme.EmeraldTint : PortTripUiTheme.CreamDeep;
            _btnGuideHints.GetComponentInChildren<TextMeshProUGUI>().color = _guideHintsEnabled ? PortTripUiTheme.Emerald : PortTripUiTheme.InkMuted;

            _btnGuideSkip.gameObject.SetActive(_guideFirstRunOpen);
            PortTripUiTheme.SetBtnText(_btnGuideSkip, PortTripR7Loc.T("guide_skip"));
            PortTripUiTheme.SetBtnText(_btnGuideClose, PortTripR7Loc.T("guide_close"));

            if (ActiveGuideTab == GuideTab.Overview && _guideRouteDiagram != null)
            {
                Canvas.ForceUpdateCanvases();
                var states = PortTripR7Guide.EvaluateRouteProgress(
                    Stage, ActiveTargetHub, SignedContract != null, SignedBuyerCode,
                    PackingDone, CustomsDone, AgroLotBought, SignedContract?.Grade);
                _guideRouteDiagram.SetData(states, _font);
                _guideRouteDiagram.SyncIconsDirty();
            }
        }

        void RefreshHudContextHint()
        {
            if (_hudHintObj == null || _hudHintTxt == null) return;
            bool show = _guideHintsEnabled && !IsStartOpen && !IsSummaryOpen && !IsDeliverBannerOpen && ActiveTargetHub != R7HubId.None;
            _hudHintObj.SetActive(show);
            if (show)
            {
                string key = PortTripR7Guide.ContextualHintKey(Stage, ActiveTargetHub, SignedContract?.Grade);
                _hudHintTxt.text = PortTripR7Loc.T(key);
            }
        }

        void BuildToast(Transform root)
        {
            _toastObj = PortTripUiTheme.Card(root, "ToastBanner", PortTripUiTheme.CreamPaper, PortTripUiTheme.Gold, 2.5f);
            PortTripUiTheme.Rect(_toastObj, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-280, -188), new Vector2(280, -144));
            _toastText = PortTripUiTheme.Label(_toastObj.transform, _font, "", 15f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            _toastText.enableAutoSizing = true; _toastText.fontSizeMin = 10.5f; _toastText.fontSizeMax = 15.5f;
            PortTripUiTheme.Stretch(_toastText.gameObject, 6f);
            _toastObj.SetActive(false);
        }

        void BuildFocusRing(Transform root)
        {
            _focusRing = new GameObject("FocusRing", typeof(RectTransform)); _focusRing.transform.SetParent(root, false);
            _focusRingRt = _focusRing.GetComponent<RectTransform>(); _focusRingRt.anchorMin = _focusRingRt.anchorMax = _focusRingRt.pivot = new Vector2(0.5f, 0.5f);
            Color rc = new Color(0.04f, 0.42f, 0.68f, 0.95f); float t = 3.2f;
            void Edge(string n, Vector2 a0, Vector2 a1, Vector2 o0, Vector2 o1)
            {
                var g = new GameObject(n, typeof(RectTransform), typeof(Image)); g.transform.SetParent(_focusRing.transform, false);
                PortTripUiTheme.Rect(g, a0, a1, o0, o1); var im = g.GetComponent<Image>(); im.color = rc; im.raycastTarget = false;
            }
            Edge("T", new Vector2(0, 1), new Vector2(1, 1), new Vector2(-t, -t), new Vector2(t, t));
            Edge("B", new Vector2(0, 0), new Vector2(1, 0), new Vector2(-t, -t), new Vector2(t, t));
            Edge("L", new Vector2(0, 0), new Vector2(0, 1), new Vector2(-t, 0), new Vector2(t, 0));
            Edge("R", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-t, 0), new Vector2(t, 0));
            _focusRing.SetActive(false);
        }

        // ============ FLOW & GAMEPLAY ============

        public void SelectPreset(R7DemoPreset preset)
        {
            SelectedPreset = preset;
            _currentSeed = preset == R7DemoPreset.RandomMarket ? _rng.Next(1000, 999999) : 20261200 + (int)preset * 101;
            CurrentMarket = PortTripR7Economy.CreateMarket(preset, _currentSeed);
            Audio?.Play(PortSfx.Switch, 0.7f);
            RefreshStartScreen();
        }

        public void RollNewMarketMonth()
        {
            SelectedPreset = R7DemoPreset.RandomMarket;
            _currentSeed = _rng.Next(1000, 999999);
            CurrentMarket = PortTripR7Economy.CreateMarket(R7DemoPreset.RandomMarket, _currentSeed);
            Audio?.Play(PortSfx.Switch, 0.7f);
            ShowStartScreen(keepMarket: true);
        }

        public void ShowStartScreen(bool keepMarket = true)
        {
            if (!keepMarket || CurrentMarket == null)
                CurrentMarket = PortTripR7Economy.CreateMarket(SelectedPreset, _currentSeed);

            HideToast();
            Time.timeScale = 1f; _pausedByUser = false; _deliverySaved = false;
            Stage = R7Stage.StartMenu;
            ResetTradeVariables();
            Truck.IsPaused = true; Truck.ResetTruck();
            World.SetPackingOpen(false); World.SetCustomsSignal(true, false); World.SetBorderOpen(false); World.SetActiveTarget(R7HubId.Bank);
            CamCtrl.OrbitMode = true; CamCtrl.PanoramaMode = false;

            HideAllOverlays();
            _startOverlay.SetActive(true);
            _guideHintsEnabled = PortTripR7Guide.GetHintsEnabled(PlayerPrefs.GetInt);
            RefreshAllStrings();
            SelectControl(_btnStartGo);

            if (!_guideFirstRunChecked)
            {
                _guideFirstRunChecked = true;
                if (!PortTripR7Guide.GetSeen(PlayerPrefs.GetInt))
                    OpenGuide(GuideTab.Overview, firstRun: true);
            }
        }

        void ResetTradeVariables()
        {
            CashUsd = R7Constants.OwnEquityUsd;
            LoanPrincipalUsd = 0; OverdraftPrincipalUsd = 0; OverdraftCount = 0; IncidentFeesUsd = 0;
            QualityPct = 100;
            RoundA = 1; RoundB = 1; LockedA = false; LockedB = false; CounterA = null; CounterB = null;
            UsedBroker = false; SignedContract = null; SignedBuyerCode = "A";
            DeepFreezeBought = false; FxHedgeBought = false; AgroLotBought = false;
            PackingDone = false; MrlLabBought = false; CustomsDone = false; CoFtaBought = false;
            CustomsEventResolved = false; RouteEventResolved = false;
            CustomsChoice = 0; RouteChoice = 0;
            SlaElapsedSeconds = 0.0; SlaDeadlineSeconds = PortTripR7Economy.GetSlaDeadlineSeconds(CurrentMarket);
            CollisionCount = 0; _insideHub = R7HubId.None; _dismissedHub = R7HubId.None; _openedThisEntry = false; _stopDwell = 0f;
            _pendingNextHub = R7HubId.None; _warnedTrailerOutside = false;
            AutoDrive.ResetTrip();
            World?.Graph.ClearBlockedEdges();
            if (_hudOdObj != null) _hudOdObj.SetActive(false);
            if (_hudStatusObj != null) _hudStatusObj.SetActive(false);
            if (_cargoSkipBanner != null) _cargoSkipBanner.SetActive(false);
        }

        public void OpenNegotiationAtHQ()
        {
            HideToast();
            HideAllOverlays();
            Stage = R7Stage.NegotiateHQ;
            ResetTradeVariables();
            ActiveNegBuyer = ContractId.A;
            DraftOffer = PortTripR7Economy.GetSuggestedOffer(CurrentMarket, ContractId.A, CurrentMarket.Accepts(ContractId.A, R7Grade.Standard) ? R7Grade.Standard : R7Grade.Premium);
            _negModal.SetActive(true);
            Truck.IsPaused = true; Time.timeScale = 0f;
            RefreshNegModal();
            SelectControl(_btnNegSubmit);
        }

        public void SwitchNegBuyer(ContractId buyer)
        {
            if (buyer == ContractId.A && LockedA) return;
            if (buyer == ContractId.B && LockedB) return;
            ActiveNegBuyer = buyer;
            var g = CurrentMarket.Accepts(buyer, DraftOffer.Grade) ? DraftOffer.Grade : (DraftOffer.Grade == R7Grade.Standard ? R7Grade.Premium : R7Grade.Standard);
            DraftOffer = PortTripR7Economy.GetSuggestedOffer(CurrentMarket, buyer, g);
            RefreshNegModal();
        }

        public void AdjustPrice(int delta)
        {
            int maxP = R7Constants.MaxOfferUsd + (CurrentMarket.MacroEvent == R7MacroEvent.HolidayRush ? R7Constants.HolidayRushCeilingBonus : 0);
            DraftOffer.PriceUsd = Mathf.Clamp(DraftOffer.PriceUsd + delta, R7Constants.MinOfferUsd, maxP);
            RefreshNegModal();
        }

        public void SubmitNegotiationOffer()
        {
            int round = ActiveNegBuyer == ContractId.A ? RoundA : RoundB;
            var res = PortTripR7Economy.EvaluateNegotiation(CurrentMarket, ActiveNegBuyer, DraftOffer, round);
            if (res.Outcome == R7NegotiationOutcome.Accepted)
            {
                SignContract(ActiveNegBuyer == ContractId.A ? "A" : "B", DraftOffer.Clone(), false);
            }
            else if (res.Outcome == R7NegotiationOutcome.CounterOffer)
            {
                if (ActiveNegBuyer == ContractId.A) { RoundA = 2; CounterA = res.CounterOffer; }
                else { RoundB = 2; CounterB = res.CounterOffer; }
                RefreshNegModal();
            }
            else
            {
                if (ActiveNegBuyer == ContractId.A) LockedA = true;
                else LockedB = true;
                ShowToastKey(res.ReasonKey, PortTripUiTheme.Crimson, 3.0f);
                if (!LockedA && ActiveNegBuyer == ContractId.B) SwitchNegBuyer(ContractId.A);
                else if (!LockedB && ActiveNegBuyer == ContractId.A) SwitchNegBuyer(ContractId.B);
                else RefreshNegModal();
            }
        }

        public void AcceptCounterOffer()
        {
            var ctr = ActiveNegBuyer == ContractId.A ? CounterA : CounterB;
            if (ctr == null) return;
            SignContract(ActiveNegBuyer == ContractId.A ? "A" : "B", ctr.Clone(), false);
        }

        public void SignEmergencyBroker()
        {
            var g = R7Grade.Standard;
            var terms = new R7ContractTerms { Grade = g, PriceUsd = R7Constants.BrokerStandardPrice, Incoterm = R7Incoterm.FOB, PayTerm = R7PayTerm.TTSight };
            SignContract("BROKER", terms, true);
        }

        public void SignContract(string buyerCode, R7ContractTerms terms, bool broker)
        {
            SignedBuyerCode = buyerCode;
            SignedContract = terms.Clone();
            UsedBroker = broker;
            SlaElapsedSeconds = 0.0;
            SlaDeadlineSeconds = PortTripR7Economy.GetSlaDeadlineSeconds(CurrentMarket);

            _negModal.SetActive(false);
            Stage = R7Stage.DriveToBank;
            Truck.ResetTruck();
            Truck.Teleport(World.TruckSpawnPos, World.TruckSpawnRot); // Right-hand westbound lane just west of HQ!
            Truck.IsPaused = false; Truck.SetCargoStage(CargoStage.Empty);
            CamCtrl.OrbitMode = false; CamCtrl.PanoramaMode = false; CamCtrl.SnapToTarget();
            World.SetActiveTarget(R7HubId.Bank);

            _hudOverlay.SetActive(true);
            _touchGroup.SetActive(_touchVisible);
            AutoDrive.ResetTimeScaleForNewLeg();
            RefreshAutoDriveUi();
            Time.timeScale = 1f;
            Audio?.Play(PortSfx.Checkpoint, 0.9f);
            ShowToastKey("neg_accepted", PortTripUiTheme.EmeraldTint, 2.8f);
            UpdateGpsNow();
        }

        // ============ STATION MODALS ============

        int GetProcurementDeficit()
        {
            if (SignedContract == null) return 0;
            int cost = PortTripR7Economy.GetProcurementCost(SignedContract.Grade, CurrentMarket);
            return Mathf.Max(0, cost - CashUsd);
        }

        void SpendCashWithOverdraft(int amount)
        {
            if (amount <= 0) return;
            if (CashUsd >= amount) CashUsd -= amount;
            else
            {
                int shortfall = amount - CashUsd;
                CashUsd = 0;
                OverdraftPrincipalUsd += shortfall;
                OverdraftCount++;
                ShowToastKey("toast_od", PortTripUiTheme.CrimsonBg, 3.0f);
                UpdateOverdraftBadge();
            }
            UpdateHudCash();
        }

        void DrawLoan(int amount)
        {
            if (amount <= 0) return;
            LoanPrincipalUsd += amount;
            CashUsd += amount;
            Audio?.Play(PortSfx.Switch, 0.8f);
            RefreshBankModal();
            UpdateHudCash();
        }

        void BuyDeepFreeze()
        {
            if (DeepFreezeBought) return;
            DeepFreezeBought = true;
            SpendCashWithOverdraft(R7Constants.DeepFreezeCost);
            RefreshBankModal();
        }

        void BuyFxHedge()
        {
            if (FxHedgeBought) return;
            FxHedgeBought = true;
            SpendCashWithOverdraft(R7Constants.FxHedgeCost);
            RefreshBankModal();
        }

        void FinishBankHub()
        {
            _bankModal.SetActive(false);
            Stage = R7Stage.DriveToAgro;
            World.SetActiveTarget(ActiveTargetHub);
            ShowNextStopModal(ActiveTargetHub);
            UpdateGpsNow();
        }

        void RedirectGpsToBankFromAgro()
        {
            _agroModal.SetActive(false);
            Stage = R7Stage.DriveToBank;
            World.SetActiveTarget(R7HubId.Bank);
            ShowNextStopModal(R7HubId.Bank);
            UpdateGpsNow();
        }

        void ConfirmBuyAgroLot()
        {
            if (AgroLotBought || SignedContract == null) return;
            int cost = PortTripR7Economy.GetProcurementCost(SignedContract.Grade, CurrentMarket);
            SpendCashWithOverdraft(cost);
            AgroLotBought = true;
            _agroModal.SetActive(false);
            Stage = R7Stage.DriveToPacking;
            Truck.SetCargoStage(CargoStage.LoadedDurian, animate: true);
            World.SetActiveTarget(R7HubId.Packing);
            Audio?.Play(PortSfx.Checkpoint, 0.9f);
            ShowNextStopModal(R7HubId.Packing);
            UpdateGpsNow();
        }

        void BuyMrlLab()
        {
            if (MrlLabBought) return;
            MrlLabBought = true;
            SpendCashWithOverdraft(R7Constants.MrlLabCost);
            RefreshPackModal();
        }

        void ConfirmPacking()
        {
            if (PackingDone) return;
            PackingDone = true;
            SpendCashWithOverdraft(R7Constants.PackingCost);
            _packModal.SetActive(false);
            Stage = R7Stage.DriveToCustoms;
            Truck.SetCargoStage(CargoStage.QuarantineSealed, animate: true);
            World.SetPackingOpen(true);
            World.SetActiveTarget(R7HubId.Customs);
            Audio?.Play(PortSfx.Checkpoint, 0.9f);
            ShowNextStopModal(R7HubId.Customs);
            UpdateGpsNow();
        }

        void ResolveCustoms(bool fileCo)
        {
            if (CustomsDone) return;
            CustomsDone = true;
            CoFtaBought = fileCo;
            if (fileCo) SpendCashWithOverdraft(R7Constants.CoFilingCost);
            if (CurrentMarket.MacroEvent == R7MacroEvent.MrlResidueTight && !MrlLabBought)
            {
                IncidentFeesUsd += R7Constants.MrlRetestFineCost;
                SpendCashWithOverdraft(R7Constants.MrlRetestFineCost);
            }
            _customsModal.SetActive(false);
            World.SetCustomsSignal(isRed: CurrentMarket.CustomsEvent == R7CustomsEvent.RedChannelInspect, gateOpen: true);
            Stage = R7Stage.DriveToDest;
            World.SetActiveTarget(ActiveTargetHub);

            if (!CustomsEventResolved)
            {
                CustomsEventResolved = true;
                ShowCustomsIncidentModal();
            }
            else
            {
                ShowNextStopModal(ActiveTargetHub);
            }
            UpdateGpsNow();
        }

        void ShowCustomsIncidentModal()
        {
            Truck.IsPaused = true; Truck.TouchState.ClearAll(); Time.timeScale = 0f;
            if (CurrentMarket.CustomsEvent == R7CustomsEvent.RedChannelInspect)
            {
                _evTitle.text = PortTripR7Loc.T("ev_c_red_title");
                _evBody.text = PortTripR7Loc.T("ev_c_red_body");
                PortTripUiTheme.SetBtnText(_btnEvOpt1, PortTripR7Loc.T("ev_c_red_free"));
                PortTripUiTheme.SetBtnText(_btnEvOpt2, PortTripR7Loc.T("ev_c_red_pay"));
                _evAct1 = () => { CustomsChoice = 0; SlaElapsedSeconds += 10.0; World.SetCustomsSignal(false, true); ShowNextStopModal(ActiveTargetHub); };
                _evAct2 = () => { CustomsChoice = 1; SlaElapsedSeconds += 2.0; IncidentFeesUsd += R7Constants.RedChannelOvertimeCost; SpendCashWithOverdraft(R7Constants.RedChannelOvertimeCost); World.SetCustomsSignal(false, true); ShowNextStopModal(ActiveTargetHub); };
            }
            else
            {
                _evTitle.text = PortTripR7Loc.T("ev_c_cold_title");
                _evBody.text = PortTripR7Loc.T("ev_c_cold_body");
                PortTripUiTheme.SetBtnText(_btnEvOpt1, PortTripR7Loc.T("ev_c_cold_free"));
                PortTripUiTheme.SetBtnText(_btnEvOpt2, PortTripR7Loc.T("ev_c_cold_pay"));
                _evAct1 = () => { CustomsChoice = 0; SlaElapsedSeconds += 8.0; World.SetCustomsSignal(false, true); ShowNextStopModal(ActiveTargetHub); };
                _evAct2 = () => { CustomsChoice = 1; SlaElapsedSeconds += 1.0; IncidentFeesUsd += R7Constants.ColdCertExpressCost; SpendCashWithOverdraft(R7Constants.ColdCertExpressCost); World.SetCustomsSignal(false, true); ShowNextStopModal(ActiveTargetHub); };
            }
            _eventModal.SetActive(true);
            SelectControl(_btnEvOpt2);
        }

        void CheckTriggerEnRouteEvent()
        {
            if (RouteEventResolved || Stage != R7Stage.DriveToDest || CurrentMarket.RouteEvent == R7RouteEvent.None) return;
            // Trigger around the North corridor (z >= 95 or x distance > 85 from Customs!)
            if (Truck.transform.position.z < 92f && Mathf.Abs(Truck.transform.position.x) < 90f) return;

            RouteEventResolved = true;
            if (CurrentMarket.RouteEvent == R7RouteEvent.ReeferTempSpike)
            {
                if (DeepFreezeBought)
                {
                    ShowToastKey("ev_r_temp_safe", PortTripUiTheme.EmeraldTint, 3.0f);
                    return;
                }
                Truck.IsPaused = true; Truck.TouchState.ClearAll(); Time.timeScale = 0f;
                _evTitle.text = PortTripR7Loc.T("ev_r_temp_title");
                _evBody.text = PortTripR7Loc.T("ev_r_temp_body");
                PortTripUiTheme.SetBtnText(_btnEvOpt1, PortTripR7Loc.T("ev_r_temp_skip"));
                PortTripUiTheme.SetBtnText(_btnEvOpt2, PortTripR7Loc.T("ev_r_temp_pay"));
                _evAct1 = () => { RouteChoice = 0; QualityPct = 80; UpdateHudCash(); };
                _evAct2 = () => { RouteChoice = 1; IncidentFeesUsd += R7Constants.NitrogenEmergencyCost; SpendCashWithOverdraft(R7Constants.NitrogenEmergencyCost); };
                _eventModal.SetActive(true);
                SelectControl(_btnEvOpt2);
            }
            else if (CurrentMarket.RouteEvent == R7RouteEvent.PortCongestion)
            {
                Truck.IsPaused = true; Truck.TouchState.ClearAll(); Time.timeScale = 0f;
                _evTitle.text = PortTripR7Loc.T("ev_r_cong_title");
                _evBody.text = PortTripR7Loc.T("ev_r_cong_body");
                PortTripUiTheme.SetBtnText(_btnEvOpt1, PortTripR7Loc.T("ev_r_cong_free"));
                PortTripUiTheme.SetBtnText(_btnEvOpt2, PortTripR7Loc.T("ev_r_cong_pay"));
                _evAct1 = () => { RouteChoice = 0; SlaElapsedSeconds += 12.0; };
                _evAct2 = () => { RouteChoice = 1; SlaElapsedSeconds += 2.0; IncidentFeesUsd += R7Constants.PortFastTrackCost; SpendCashWithOverdraft(R7Constants.PortFastTrackCost); };
                _eventModal.SetActive(true);
                SelectControl(_btnEvOpt2);
            }
        }

        public void ShowNextStopModal(R7HubId nextHub)
        {
            if (nextHub == R7HubId.None || _nextStopModal == null) { ResumeIfUnblocked(); return; }
            _pendingNextHub = nextHub;
            AutoDrive.ResetTimeScaleForNewLeg(); // New leg ALWAYS starts at x1 (Q15)
            AutoDrive.PlanRoute(World.Graph, Truck.transform.position.x, Truck.transform.position.z, Truck.transform.forward.x, Truck.transform.forward.z, nextHub);
            FreezeForModal();
            _nextStopTitle.text = PortTripR7Loc.T("lbl_next_title");
            _nextStopHubTxt.text = PortTripR7Loc.HubName(nextHub, false);
            _nextStopReasonTxt.text = PortTripR7Loc.NextStopReason(nextHub);
            PortTripUiTheme.SetBtnText(_btnNextContinue, PortTripR7Loc.T("btn_continue"));
            _nextStopModal.SetActive(true);
            RefreshAutoDriveUi();
            SelectControl(_btnNextContinue);
        }

        public void ConfirmContinueNextLeg()
        {
            if (_nextStopModal != null) _nextStopModal.SetActive(false);
            AutoDrive.ResetTimeScaleForNewLeg();
            if (_pendingNextHub != R7HubId.None)
                AutoDrive.PlanRoute(World.Graph, Truck.transform.position.x, Truck.transform.position.z, Truck.transform.forward.x, Truck.transform.forward.z, _pendingNextHub);
            _pendingNextHub = R7HubId.None;
            RefreshAutoDriveUi();
            ResumeIfUnblocked();
        }

        internal void ShutdownAutoDrive()
        {
            AutoDrive.SetEnabled(false);
            _pendingBlockedModal = false;
            Truck.OverrideThrottle = Truck.OverrideSteer = 0f;
            Truck.OverrideBrake = false;
            Truck.UseExternalOverride = Truck.ExternalOverrideIsAutoDrive = false;
            // Keep frozen overlays paused. ResumeIfUnblocked will resume at x1.
            if (!AnyFreezeModalOpen && !IsStartOpen && !IsSummaryOpen && !IsDeliverBannerOpen)
                Time.timeScale = 1f;
            RefreshAutoDriveUi();
        }

        public void ToggleAutoDrive()
        {
            if (IsStartOpen || IsSummaryOpen || IsDeliverBannerOpen || AnyFreezeModalOpen) return;
            if (AutoDrive.Enabled)
            {
                ShutdownAutoDrive();
                return;
            }
            AutoDrive.SetEnabled(true);
            if (!AutoDrive.PlanRoute(World.Graph, Truck.transform.position.x, Truck.transform.position.z,
                                     Truck.transform.forward.x, Truck.transform.forward.z, ActiveTargetHub))
                OpenBlockedModal();
            else
                Truck.UseExternalOverride = Truck.ExternalOverrideIsAutoDrive = true;
            RefreshAutoDriveUi();
        }

        public void CycleTimeScale()
        {
            if (!AutoDrive.Enabled)
            {
                Time.timeScale = 1f;
                RefreshAutoDriveUi();
                return;
            }
            int ts = AutoDrive.CycleTimeScale();
            if (!AnyFreezeModalOpen && !IsStartOpen && !IsSummaryOpen)
                Time.timeScale = ts;
            RefreshAutoDriveUi();
        }

        public void SetAutoDriveTimeScale(int scale)
        {
            int ts = AutoDrive.SetTimeScale(scale);
            if (!AnyFreezeModalOpen && !IsStartOpen && !IsSummaryOpen)
                Time.timeScale = ts;
            RefreshAutoDriveUi();
        }

        void HandleManualTakeover()
        {
            AutoDrive.TakeoverManual();
            Time.timeScale = 1f;
            RefreshAutoDriveUi();
            ShowToastKey("lbl_ad_takeover", PortTripUiTheme.Hex("#EFF6FF"), 1.6f);
        }

        void OpenBlockedModal()
        {
            if (_blockedModal == null) return;
            Truck.OverrideThrottle = 0f; Truck.OverrideBrake = true;
            FreezeForModal();
            _blockedTitle.text = PortTripR7Loc.T("lbl_ad_blocked");
            _blockedBody.text = PortTripR7Loc.T("lbl_ad_blocked_body");
            PortTripUiTheme.SetBtnText(_btnBlockedManual, PortTripR7Loc.T("btn_ad_manual"));
            PortTripUiTheme.SetBtnText(_btnBlockedClear, PortTripR7Loc.T("btn_ad_clear"));
            _blockedModal.SetActive(true);
            SelectControl(_btnBlockedManual);
        }

        void RefreshAutoDriveUi()
        {
            if (_btnHudAuto != null)
            {
                bool on = AutoDrive.Enabled;
                PortTripUiTheme.SetBtnText(_btnHudAuto, PortTripR7Loc.T(on ? "btn_autodrive_off" : "btn_autodrive_on"));
                _btnHudAuto.GetComponent<Image>().color = on ? PortTripUiTheme.Emerald : PortTripUiTheme.Hex("#0E7490");
            }
            if (_btnHudSpeed != null)
            {
                int ts = AutoDrive.CurrentTimeScale;
                PortTripUiTheme.SetBtnText(_btnHudSpeed, PortTripR7Loc.T(ts == 4 ? "btn_speed_x4" : (ts == 2 ? "btn_speed_x2" : "btn_speed_x1")));
                _btnHudSpeed.interactable = AutoDrive.Enabled;
                _btnHudSpeed.GetComponent<Image>().color = ts > 1 ? PortTripUiTheme.Gold : PortTripUiTheme.CreamDeep;
            }
        }

        void HandleHubEnter(R7HubId hub)
        {
            _insideHub = hub;
            _stopDwell = 0f;
            _openedThisEntry = false;
            _warnedTrailerOutside = false;
            if (hub == ActiveTargetHub && Truck.CurrentSpeed > PortTripTruckPhysics.HubStopSpeed)
                ShowToastKey("toast_brake", PortTripUiTheme.Gold, 2.2f);
        }

        void HandleHubExit(R7HubId hub)
        {
            if (_insideHub == hub) { _insideHub = R7HubId.None; _stopDwell = 0f; _openedThisEntry = false; _warnedTrailerOutside = false; }
            if (_dismissedHub == hub) _dismissedHub = R7HubId.None;
            if (_btnReopen != null) _btnReopen.gameObject.SetActive(false);
        }

        void TryOpenHubModal(bool reopening)
        {
            var hub = _insideHub;
            if (hub == R7HubId.None || hub != ActiveTargetHub || IsStartOpen || IsSummaryOpen ||
                IsDeliverBannerOpen || AnyFreezeModalOpen || (!reopening && _openedThisEntry)) return;

            bool trailerInside = PortTripTruckPhysics.IsTrailerInBay(Truck.TrailerWorldCenter.x,
                Truck.TrailerWorldCenter.z, Truck.TrailerYawDeg, PortTripR7RoadGraph.GetHubBay(hub), Truck.PhysicsParams);
            if (!PortTripTruckPhysics.CanOpenHub(hub, ActiveTargetHub, _dismissedHub, reopening, Truck.CurrentSpeed, trailerInside))
            {
                // An unsolicited E press must not interrupt a normal arrival's dwell.
                if (!reopening) _stopDwell = 0f;
                if (!trailerInside && Truck.CurrentSpeed <= PortTripTruckPhysics.HubStopSpeed && !_warnedTrailerOutside)
                {
                    _warnedTrailerOutside = true;
                    ShowToastKey("lbl_trailer_not_in", PortTripUiTheme.Gold, 2.5f);
                }
                return;
            }
            if (!reopening)
            {
                _stopDwell += Time.deltaTime;
                if (_stopDwell < 0.28f) return;
            }

            _stopDwell = 0f;
            _dismissedHub = R7HubId.None;
            ShutdownAutoDrive();
            HideToast();
            _openedThisEntry = true;
            if (_btnReopen != null) _btnReopen.gameObject.SetActive(false);

            if (hub == R7HubId.Bank && Stage == R7Stage.DriveToBank)
            {
                FreezeForModal(); RefreshBankModal(); _bankModal.SetActive(true); SelectControl(_btnBankMin);
            }
            else if ((hub == R7HubId.AgroA || hub == R7HubId.AgroB) && Stage == R7Stage.DriveToAgro && hub == ActiveTargetHub)
            {
                FreezeForModal(); RefreshAgroModal(); _agroModal.SetActive(true); SelectControl(GetProcurementDeficit() > 0 ? _btnAgroBank : _btnAgroBuy);
            }
            else if (hub == R7HubId.Packing && Stage == R7Stage.DriveToPacking)
            {
                FreezeForModal(); RefreshPackModal(); _packModal.SetActive(true); SelectControl(_btnPackDone);
            }
            else if (hub == R7HubId.Customs && Stage == R7Stage.DriveToCustoms)
            {
                FreezeForModal(); RefreshCustomsModal(); _customsModal.SetActive(true); SelectControl(_btnCustCo);
            }
            else if ((hub == R7HubId.SeaportA || hub == R7HubId.LandPortB) && Stage == R7Stage.DriveToDest && hub == ActiveTargetHub)
            {
                StartDelivery(hub);
            }
        }

        void FreezeForModal() { Truck.IsPaused = true; Truck.TouchState.ClearAll(); Time.timeScale = 0f; }
        void ResumeIfUnblocked()
        {
            if (!AnyFreezeModalOpen && !IsStartOpen && !IsSummaryOpen)
            {
                Truck.TouchState.ClearAll();
                Truck.IsPaused = false;
                Time.timeScale = AutoDrive.Enabled ? AutoDrive.CurrentTimeScale : 1f;
            }
        }

        public void DismissActiveModal()
        {
            if (Time.frameCount == _lastActionFrame) return;
            _lastActionFrame = Time.frameCount;
            _bankModal.SetActive(false); _agroModal.SetActive(false); _packModal.SetActive(false); _customsModal.SetActive(false);
            _dismissedHub = ActiveTargetHub;
            ResumeIfUnblocked();
            if (_btnReopen != null && _insideHub == _dismissedHub) _btnReopen.gameObject.SetActive(true);
        }

        public void TryReopenHubModal() => TryOpenHubModal(reopening: true);

        void StartDelivery(R7HubId dest)
        {
            Stage = R7Stage.Delivering;
            Truck.SetCargoStage(CargoStage.Delivered); Truck.IsPaused = true; Truck.TouchState.ClearAll();
            World.SetActiveTarget(R7HubId.None);
            if (dest == R7HubId.LandPortB) World.SetBorderOpen(true);

            bool late = PortTripR7Economy.IsDeliveryLate(SlaElapsedSeconds, SlaDeadlineSeconds);
            LastErp = PortTripR7Economy.BuildErpBreakdown(
                CurrentMarket, SignedBuyerCode, UsedBroker, SignedContract,
                CoFtaBought, MrlLabBought, DeepFreezeBought, FxHedgeBought,
                LoanPrincipalUsd, OverdraftPrincipalUsd, OverdraftCount, IncidentFeesUsd,
                QualityPct, late, SlaElapsedSeconds, SlaDeadlineSeconds,
                usedAutoDrive: AutoDrive.UsedInCurrentTrip);

            if (!_deliverySaved)
            {
                _deliverySaved = true;
                LastSessionCode = PortTripR7HistoryService.SaveNew(LastErp, SelectedPreset, PortTripR7Loc.Current);
                if (Cloud != null)
                {
                    var trace = new R7DecisionTrace
                    {
                        IdempotencyKey = $"r7:{LastSessionCode}:{_currentSeed}:{System.Guid.NewGuid().ToString("N").Substring(0, 8)}",
                        SessionCode = LastSessionCode,
                        Preset = SelectedPreset.ToString(),
                        Seed = _currentSeed,
                        BuyerCode = SignedBuyerCode,
                        UsedBroker = UsedBroker,
                        Grade = SignedContract.Grade.ToString(),
                        PriceUsd = SignedContract.PriceUsd,
                        Incoterm = SignedContract.Incoterm.ToString(),
                        PayTerm = SignedContract.PayTerm.ToString(),
                        UsedCoFta = CoFtaBought,
                        UsedMrlLab = MrlLabBought,
                        UsedDeepFreeze = DeepFreezeBought,
                        UsedFxHedge = FxHedgeBought,
                        UsedAutoDrive = AutoDrive.UsedInCurrentTrip,
                        LoanPrincipalUsd = LoanPrincipalUsd,
                        CustomsChoice = CustomsChoice,
                        RouteChoice = RouteChoice,
                        ElapsedSeconds = System.Math.Round(SlaElapsedSeconds, 3),
                        ClientReportedGross = LastErp.GrossSalesRevenue,
                        ClientReportedNetProfit = LastErp.NetProfit,
                        ClientReportedRank = LastErp.RankGrade,
                        ClientReportedMfnTariff = LastErp.MfnTariffCost,
                        ClientReportedLoanInterest = LastErp.LoanInterest,
                        Lang = PortTripR7Loc.Current == LangCode.EN ? "EN" : "ZH"
                    };
                    Cloud.EnqueueAndSubmit(trace);
                }
            }

            Audio?.Play(PortSfx.Deliver, 0.95f);
            CamCtrl.UseCustomPanorama = true;
            if (dest == R7HubId.LandPortB)
            {
                CamCtrl.CustomPanoramaPos = new Vector3(150f, 34f, 68f);
                CamCtrl.CustomPanoramaLook = new Vector3(198f, 8f, 118f);
            }
            else
            {
                CamCtrl.CustomPanoramaPos = new Vector3(-226f, 34f, 70f);
                CamCtrl.CustomPanoramaLook = new Vector3(-184f, 10f, 130f);
            }
            CamCtrl.PanoramaMode = true;
            _hudOverlay.SetActive(false);
            _deliverTxt.text = PortTripR7Loc.T("toast_delivered");
            _deliverBanner.SetActive(true);
            _deliverTimer = 2.0f;
        }

        public void FinishDeliveryToSummary()
        {
            _deliverBanner.SetActive(false); CamCtrl.PanoramaMode = false; CamCtrl.UseCustomPanorama = false;
            Stage = R7Stage.Summary;
            _summaryOverlay.SetActive(true);
            RenderSummaryErp();
            SelectControl(_btnSumReplay);
        }

        public void ToggleFullMapOrientation()
        {
            _fullMapHeadingUp = !_fullMapHeadingUp;
            if (_btnMapMode != null) PortTripUiTheme.SetBtnText(_btnMapMode, PortTripR7Loc.T(_fullMapHeadingUp ? "map_mode_heading" : "map_mode_north"));
            if (IsMapOpen && _miniFull != null)
            {
                Canvas.ForceUpdateCanvases();
                _miniFull.SetState(World.Graph, CurrentGps, Truck.transform.position, Truck.transform.forward, _font, false, _fullMapHeadingUp);
            }
        }

        public void ToggleMap()
        {
            if (IsGuideOpen) return;
            bool open = !IsMapOpen;
            if (open) HideToast();
            _mapOverlay.SetActive(open);
            bool freeze = open || _pausedByUser || AnyFreezeModalOpen;
            Truck.IsPaused = freeze; Truck.TouchState.ClearAll();
            Time.timeScale = freeze ? 0f : (AutoDrive.Enabled ? AutoDrive.CurrentTimeScale : 1f);
            if (open)
            {
                Canvas.ForceUpdateCanvases();
                _miniFull.SetState(World.Graph, CurrentGps, Truck.transform.position, Truck.transform.forward, _font, false, _fullMapHeadingUp);
            }
        }

        public void SetPaused(bool paused)
        {
            if (paused && IsGuideOpen) return;
            if (paused) HideToast();
            _pausedByUser = paused;
            _pauseOverlay.SetActive(paused);
            bool freeze = paused || AnyFreezeModalOpen;
            Truck.IsPaused = freeze; Truck.TouchState.ClearAll();
            Time.timeScale = freeze ? 0f : (AutoDrive.Enabled ? AutoDrive.CurrentTimeScale : 1f);
            if (paused) SelectControl(_btnResume);
        }

        public void OpenConfirmExitOrReset()
        {
            _focusBeforeConfirm = EventSystem.current?.currentSelectedGameObject;
#if UNITY_WEBGL && !UNITY_EDITOR
            _confirmTitle.text = PortTripR7Loc.T("confirm_reset_web");
            _confirmAction = () => ShowStartScreen(keepMarket: true);
#else
            _confirmTitle.text = PortTripR7Loc.T("confirm_quit_title");
            _confirmAction = () => { PlayerPrefs.Save(); Application.Quit(); };
#endif
            _confirmOverlay.SetActive(true);
            SelectControl(_btnConfNo);
        }

        void CloseConfirm()
        {
            _confirmAction = null; _confirmOverlay.SetActive(false);
            if (_focusBeforeConfirm != null && _focusBeforeConfirm.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(_focusBeforeConfirm);
            ResumeIfUnblocked();
        }

        public void OpenHistory() { _historyOverlay.SetActive(true); PopulateHistory(); SelectControl(_btnHistBack); }

        void PopulateHistory()
        {
            for (int i = _histContent.childCount - 1; i >= 0; i--) Destroy(_histContent.GetChild(i).gameObject);
            var list = PortTripR7HistoryService.Load();
            _histEmpty.gameObject.SetActive(list.Count == 0);
            foreach (var r in list)
            {
                var row = PortTripUiTheme.Card(_histContent, $"Row_{r.SessionCode}", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderSoft, 1.5f);
                row.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 42);
                string assistBadge = r.UsedAutoDrive ? $" {PortTripR7Loc.T("lbl_assist_tag")}" : "";
                string txt = $"{r.SessionCode}{assistBadge}  |  {r.Buyer} · {r.Grade} · {r.Incoterm} · {r.PayTerm}  |  {PortTripR7Economy.FormatUsd(r.NetProfit)}  [{r.Rank}]";
                PortTripUiTheme.Stretch(PortTripUiTheme.Label(row.transform, _font, txt, 13.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false).gameObject, 12f);
            }
        }

        public void SetLanguage(LangCode lang)
        {
            PortTripR7Loc.Current = lang == LangCode.EN ? LangCode.EN : LangCode.ZH;
            RefreshAllStrings();
            World?.RefreshSignLabels();
            if (!string.IsNullOrEmpty(_toastKey) && _toastObj.activeSelf) _toastText.text = PortTripR7Loc.T(_toastKey);
            if (IsNegOpen) RefreshNegModal();
            if (IsBankOpen) RefreshBankModal();
            if (IsAgroOpen) RefreshAgroModal();
            if (IsPackOpen) RefreshPackModal();
            if (IsCustomsOpen) RefreshCustomsModal();
            if (IsSummaryOpen) RenderSummaryErp();
            if (IsMapOpen)
            {
                Canvas.ForceUpdateCanvases();
                _miniFull.SetState(World.Graph, CurrentGps, Truck.transform.position, Truck.transform.forward, _font, false, _fullMapHeadingUp);
            }
            if (IsNextStopOpen && _pendingNextHub != R7HubId.None)
            {
                _nextStopTitle.text = PortTripR7Loc.T("lbl_next_title");
                _nextStopHubTxt.text = PortTripR7Loc.HubName(_pendingNextHub, false);
                _nextStopReasonTxt.text = PortTripR7Loc.NextStopReason(_pendingNextHub);
                PortTripUiTheme.SetBtnText(_btnNextContinue, PortTripR7Loc.T("btn_continue"));
            }
            if (IsGuideOpen) RefreshGuideModal();
            RefreshAutoDriveUi();
        }

        // ============ UI REFRESH ============

        void RefreshAllStrings()
        {
            bool isEn = PortTripR7Loc.IsEn;
            _btnZh.GetComponent<Image>().color = !isEn ? PortTripUiTheme.Emerald : PortTripUiTheme.CreamDeep;
            _btnZh.GetComponentInChildren<TextMeshProUGUI>().color = !isEn ? Color.white : PortTripUiTheme.Ink;
            _btnEn.GetComponent<Image>().color = isEn ? PortTripUiTheme.Emerald : PortTripUiTheme.CreamDeep;
            _btnEn.GetComponentInChildren<TextMeshProUGUI>().color = isEn ? Color.white : PortTripUiTheme.Ink;
            _lastKnownFullscreen = PortTripWindowManager.IsFullscreen;
            PortTripUiTheme.SetBtnText(_btnFs, PortTripR7Loc.T(_lastKnownFullscreen ? "btn_win" : "btn_fs"));

            RefreshStartScreen();

            PortTripUiTheme.SetBtnText(_btnHudMap, PortTripR7Loc.T("btn_map"));
            PortTripUiTheme.SetBtnText(_btnHudUnstuck, PortTripR7Loc.T("btn_unstuck"));
            PortTripUiTheme.SetBtnText(_btnHudTouch, PortTripR7Loc.T("btn_touch"));
            PortTripUiTheme.SetBtnText(_btnHudGuide, PortTripR7Loc.T("btn_guide"));
            PortTripUiTheme.SetBtnText(_btnHudPause, PortTripR7Loc.T("btn_pause"));
            PortTripUiTheme.SetBtnText(_btnPauseGuide, PortTripR7Loc.T("btn_guide"));
            PortTripUiTheme.SetBtnText(_btnStartGuide, PortTripR7Loc.T("btn_guide"));
            RefreshGuideModal();
            RefreshHudContextHint();
            PortTripUiTheme.SetBtnText(_btnReopen, PortTripR7Loc.T("btn_reopen"));
            foreach (var tmp in _touchGroup.GetComponentsInChildren<TextMeshProUGUI>(true)) tmp.text = PortTripR7Loc.T(tmp.gameObject.name);

            _mapTitle.text = PortTripR7Loc.T("map_title");
            _mapLegend.text = PortTripR7Loc.T("map_legend");
            if (_btnMapMode != null) PortTripUiTheme.SetBtnText(_btnMapMode, PortTripR7Loc.T(_fullMapHeadingUp ? "map_mode_heading" : "map_mode_north"));
            PortTripUiTheme.SetBtnText(_btnMapClose, PortTripR7Loc.T("btn_close"));
            _pauseTitle.text = PortTripR7Loc.T("pause_title");
            PortTripUiTheme.SetBtnText(_btnResume, PortTripR7Loc.T("btn_resume"));
            PortTripUiTheme.SetBtnText(_btnPauseMenu, PortTripR7Loc.T("btn_to_menu"));
#if UNITY_WEBGL && !UNITY_EDITOR
            string exitLbl = PortTripR7Loc.T("btn_reset_session");
#else
            string exitLbl = PortTripR7Loc.T("btn_exit");
#endif
            PortTripUiTheme.SetBtnText(_btnPauseExit, exitLbl);
            PortTripUiTheme.SetBtnText(_btnStartExit, exitLbl);
            PortTripUiTheme.SetBtnText(_btnSumExit, exitLbl);

            PortTripUiTheme.SetBtnText(_btnConfNo, PortTripR7Loc.T("btn_cancel"));
            PortTripUiTheme.SetBtnText(_btnConfYes, PortTripR7Loc.T("btn_confirm"));
            _histTitle.text = PortTripR7Loc.T("hist_title"); _histEmpty.text = PortTripR7Loc.T("hist_empty");
            PortTripUiTheme.SetBtnText(_btnHistClear, PortTripR7Loc.T("hist_clear"));
            PortTripUiTheme.SetBtnText(_btnHistBack, PortTripR7Loc.T("btn_back"));
            PortTripUiTheme.SetBtnText(_btnSumReplay, PortTripR7Loc.T("btn_replay_same"));
            PortTripUiTheme.SetBtnText(_btnSumNew, PortTripR7Loc.T("btn_new_month"));
            PortTripUiTheme.SetBtnText(_btnSumHist, PortTripR7Loc.T("btn_history"));

            UpdateHudCash();
            UpdateOverdraftBadge();
            RefreshAutoDriveUi();
            UpdateGpsNow();
        }

        void RefreshStartScreen()
        {
            _startTitle.text = PortTripR7Loc.T("title");
            _startSub.text = PortTripR7Loc.T("subtitle");
            _startEq.text = PortTripR7Loc.T("equity_note");
            _startName.text = PortTripR7Loc.T("student_name");
            _startId.text = PortTripR7Loc.T("student_id");
            _sumStudent.text = PortTripR7Loc.T("student_summary");
            _presetLbl.text = PortTripR7Loc.T("preset_label");

            for (int i = 0; i < 4; i++)
            {
                var p = (R7DemoPreset)i;
                bool active = p == SelectedPreset;
                PortTripUiTheme.SetBtnText(_presetBtns[i], PortTripR7Loc.PresetText(p));
                _presetBtns[i].GetComponent<Image>().color = active ? PortTripUiTheme.Emerald : PortTripUiTheme.CreamDeep;
                _presetBtns[i].GetComponentInChildren<TextMeshProUGUI>().color = active ? Color.white : PortTripUiTheme.Ink;
            }

            _startBrief.text = $"[{PortTripR7Loc.T("ev_macro_tag")}]  {PortTripR7Loc.MacroEventText(CurrentMarket.MacroEvent)}";
            bool en = PortTripR7Loc.IsEn;
            _startDemA.text = en
                ? $"<b>{PortTripR7Loc.T("hub_port_a")} (Buyer A)</b>\nDemand: <b>{PortTripR7Loc.DemandText(CurrentMarket.DemandA)}</b>\nStandard: $280k (+$20k pack)\nPremium: $310k (+$20k pack)\nAccepts FOB / CIF / DDP · T/T, L/C, Net-30"
                : $"<b>{PortTripR7Loc.T("hub_port_a")}（客户 A）</b>\n本月需求：<b>{PortTripR7Loc.DemandText(CurrentMarket.DemandA)}</b>\n标准果：$280k（另加包装 $20k）\n精选果：$310k（另加包装 $20k）\n支持 FOB / CIF / DDP · 三种结算";
            _startDemB.text = en
                ? $"<b>{PortTripR7Loc.T("hub_border_b")} (Buyer B)</b>\nDemand: <b>{PortTripR7Loc.DemandText(CurrentMarket.DemandB)}</b>\nStandard: $280k (+$20k pack)\nPremium: $310k (+$20k pack)\nAccepts FOB / CIF / DDP · T/T, L/C, Net-30"
                : $"<b>{PortTripR7Loc.T("hub_border_b")}（客户 B）</b>\n本月需求：<b>{PortTripR7Loc.DemandText(CurrentMarket.DemandB)}</b>\n标准果：$280k（另加包装 $20k）\n精选果：$310k（另加包装 $20k）\n支持 FOB / CIF / DDP · 三种结算";

            PortTripUiTheme.SetBtnText(_btnStartGo, PortTripR7Loc.T("btn_start_month"));
            PortTripUiTheme.SetBtnText(_btnStartNew, PortTripR7Loc.T("btn_new_month"));
            PortTripUiTheme.SetBtnText(_btnStartHist, PortTripR7Loc.T("btn_history"));
            if (_nickLbl != null) _nickLbl.text = PortTripR7Loc.T("nick_label");
            if (_btnNickSave != null) PortTripUiTheme.SetBtnText(_btnNickSave, PortTripR7Loc.T("nick_save"));
            if (_btnStartSync != null) PortTripUiTheme.SetBtnText(_btnStartSync, PortTripR7Loc.T("cloud_sync_btn"));
            if (_btnSumSync != null) PortTripUiTheme.SetBtnText(_btnSumSync, PortTripR7Loc.T("cloud_sync_btn"));
            if (_nickInput != null && Cloud != null && !_nickInput.isFocused) _nickInput.text = Cloud.Nickname;
            RefreshCloudStatusLabels();
            var hint = _startOverlay.transform.Find("StartCard/ControlsHint")?.GetComponent<TextMeshProUGUI>();
            if (hint != null) hint.text = PortTripR7Loc.T("controls_hint");
        }

        void SaveNicknameFromUi(string raw)
        {
            if (Cloud == null) return;
            if (!Cloud.TrySetNickname(raw))
            {
                ShowToastKey("nick_bad", PortTripUiTheme.CrimsonBg, 2.8f);
                if (_nickInput != null) _nickInput.text = Cloud.Nickname;
            }
            else if (_nickInput != null)
            {
                _nickInput.text = Cloud.Nickname;
            }
        }

        void RefreshCloudStatusLabels()
        {
            if (Cloud == null) return;
            if (_btnStartSync != null) _btnStartSync.interactable = !Cloud.LocalOnly;
            if (_btnSumSync != null) _btnSumSync.interactable = !Cloud.LocalOnly;
            string txt = Cloud.State switch
            {
                R7CloudSyncState.LocalOnly => PortTripR7Loc.T("cloud_local"),
                R7CloudSyncState.Checking => PortTripR7Loc.T("cloud_checking"),
                R7CloudSyncState.Online => PortTripR7Loc.F("cloud_online", Cloud.TotalCloudSessions),
                R7CloudSyncState.Syncing => PortTripR7Loc.T("cloud_syncing"),
                R7CloudSyncState.Synced => PortTripR7Loc.F("cloud_synced", Cloud.LastStatusDetail),
                R7CloudSyncState.OfflineQueued => PortTripR7Loc.F("cloud_queued", Cloud.PendingCount),
                R7CloudSyncState.Rejected => PortTripR7Loc.F("cloud_rejected", Cloud.LastStatusDetail),
                R7CloudSyncState.Error => PortTripR7Loc.T("cloud_error"),
                _ => PortTripR7Loc.T("cloud_idle")
            };
            Color col = Cloud.State switch
            {
                R7CloudSyncState.Online or R7CloudSyncState.Synced => PortTripUiTheme.Hex("#047857"),
                R7CloudSyncState.Rejected or R7CloudSyncState.Error => PortTripUiTheme.Crimson,
                R7CloudSyncState.OfflineQueued or R7CloudSyncState.Syncing => PortTripUiTheme.Hex("#B45309"),
                _ => PortTripUiTheme.Hex("#475569")
            };
            if (_startCloudTxt != null) { _startCloudTxt.text = txt; _startCloudTxt.color = col; }
            if (_sumCloudTxt != null) { _sumCloudTxt.text = txt; _sumCloudTxt.color = col; }
        }

        void RefreshNegModal()
        {
            _negTitle.text = PortTripR7Loc.T("neg_title");
            PortTripUiTheme.SetBtnText(_btnNegTabA, PortTripR7Loc.T("neg_buyer_a") + (LockedA ? " [X]" : ""));
            PortTripUiTheme.SetBtnText(_btnNegTabB, PortTripR7Loc.T("neg_buyer_b") + (LockedB ? " [X]" : ""));
            _btnNegTabA.interactable = !LockedA;
            _btnNegTabB.interactable = !LockedB;
            _btnNegTabA.GetComponent<Image>().color = ActiveNegBuyer == ContractId.A && !LockedA ? PortTripUiTheme.Gold : PortTripUiTheme.CreamDeep;
            _btnNegTabB.GetComponent<Image>().color = ActiveNegBuyer == ContractId.B && !LockedB ? PortTripUiTheme.Emerald : PortTripUiTheme.CreamDeep;
            _btnNegTabB.GetComponentInChildren<TextMeshProUGUI>().color = ActiveNegBuyer == ContractId.B && !LockedB ? Color.white : PortTripUiTheme.Ink;

            bool bothLocked = LockedA && LockedB;
            _negAxesPanel.SetActive(!bothLocked);
            _btnNegSubmit.gameObject.SetActive(!bothLocked);
            _negBrokerPanel.SetActive(bothLocked);

            if (bothLocked)
            {
                _negBuyerInfo.text = PortTripR7Loc.T("neg_locked");
                _negBrokerText.text = $"<b>{PortTripR7Loc.T("neg_broker_title")}</b>\n\n{PortTripR7Loc.T("neg_broker_body")}";
                PortTripUiTheme.SetBtnText(_btnNegBroker, PortTripR7Loc.T("neg_broker_btn"));
                SelectControl(_btnNegBroker);
                return;
            }

            int rnd = ActiveNegBuyer == ContractId.A ? RoundA : RoundB;
            var dem = ActiveNegBuyer == ContractId.A ? CurrentMarket.DemandA : CurrentMarket.DemandB;
            _negBuyerInfo.text = $"{PortTripR7Loc.F("neg_round", rnd)}  |  {PortTripR7Loc.DemandText(dem)}  |  {PortTripR7Loc.MacroEventText(CurrentMarket.MacroEvent)}";

            PortTripUiTheme.SetBtnText(_btnNegGrStd, PortTripR7Loc.T("grade_std"));
            PortTripUiTheme.SetBtnText(_btnNegGrPrem, PortTripR7Loc.T("grade_prem"));
            _btnNegGrStd.GetComponent<Image>().color = DraftOffer.Grade == R7Grade.Standard ? PortTripUiTheme.Gold : PortTripUiTheme.CreamDeep;
            _btnNegGrPrem.GetComponent<Image>().color = DraftOffer.Grade == R7Grade.Premium ? PortTripUiTheme.Gold : PortTripUiTheme.CreamDeep;

            _negPriceVal.text = PortTripR7Economy.FormatUsd(DraftOffer.PriceUsd);

            _btnNegFob.GetComponent<Image>().color = DraftOffer.Incoterm == R7Incoterm.FOB ? PortTripUiTheme.Gold : PortTripUiTheme.CreamDeep;
            _btnNegCif.GetComponent<Image>().color = DraftOffer.Incoterm == R7Incoterm.CIF ? PortTripUiTheme.Gold : PortTripUiTheme.CreamDeep;
            _btnNegDdp.GetComponent<Image>().color = DraftOffer.Incoterm == R7Incoterm.DDP ? PortTripUiTheme.Gold : PortTripUiTheme.CreamDeep;

            PortTripUiTheme.SetBtnText(_btnNegTt, PortTripR7Loc.T("neg_pay_tt"));
            PortTripUiTheme.SetBtnText(_btnNegLc, PortTripR7Loc.T("neg_pay_lc"));
            PortTripUiTheme.SetBtnText(_btnNegNet, PortTripR7Loc.T("neg_pay_net"));
            _btnNegTt.GetComponent<Image>().color = DraftOffer.PayTerm == R7PayTerm.TTSight ? PortTripUiTheme.Teal : PortTripUiTheme.CreamDeep;
            _btnNegLc.GetComponent<Image>().color = DraftOffer.PayTerm == R7PayTerm.LC30 ? PortTripUiTheme.Teal : PortTripUiTheme.CreamDeep;
            _btnNegNet.GetComponent<Image>().color = DraftOffer.PayTerm == R7PayTerm.Net30 ? PortTripUiTheme.Teal : PortTripUiTheme.CreamDeep;
            _btnNegTt.GetComponentInChildren<TextMeshProUGUI>().color = DraftOffer.PayTerm == R7PayTerm.TTSight ? Color.white : PortTripUiTheme.Ink;
            _btnNegLc.GetComponentInChildren<TextMeshProUGUI>().color = DraftOffer.PayTerm == R7PayTerm.LC30 ? Color.white : PortTripUiTheme.Ink;
            _btnNegNet.GetComponentInChildren<TextMeshProUGUI>().color = DraftOffer.PayTerm == R7PayTerm.Net30 ? Color.white : PortTripUiTheme.Ink;

            bool acceptsGrade = CurrentMarket.Accepts(ActiveNegBuyer, DraftOffer.Grade);
            int ceil = PortTripR7Economy.GetBuyerCeilingUsd(CurrentMarket, ActiveNegBuyer, DraftOffer.Grade, DraftOffer.Incoterm, DraftOffer.PayTerm);
            float ratio = acceptsGrade ? Mathf.Clamp01(1f - (DraftOffer.PriceUsd - ceil) / 45000f) : 0.05f;
            _negGwBar.rectTransform.anchorMax = new Vector2(Mathf.Max(0.12f, ratio), 1f);
            if (!acceptsGrade) { _negGwBar.color = PortTripUiTheme.Crimson; _negGwText.text = PortTripR7Loc.T(DraftOffer.Grade == R7Grade.Standard ? "neg_reject_need_prem" : "neg_reject_need_std"); }
            else if (DraftOffer.PriceUsd <= ceil) { _negGwBar.color = PortTripUiTheme.Emerald; _negGwText.text = PortTripR7Loc.T("neg_gw_ok"); }
            else if (DraftOffer.PriceUsd <= ceil + 15000) { _negGwBar.color = PortTripUiTheme.Gold; _negGwText.text = PortTripR7Loc.T("neg_gw_mid"); }
            else { _negGwBar.color = PortTripUiTheme.Crimson; _negGwText.text = PortTripR7Loc.T("neg_gw_bad"); }

            var ctr = ActiveNegBuyer == ContractId.A ? CounterA : CounterB;
            bool showCtr = ctr != null && rnd == 2;
            _negCounterBox.SetActive(showCtr);
            _btnNegAcceptCtr.gameObject.SetActive(showCtr);
            if (showCtr)
            {
                _negCounterText.text = $"{PortTripR7Loc.T("neg_counter_title")} {PortTripR7Economy.FormatUsd(ctr.PriceUsd)} · {ctr.Incoterm} · {ctr.PayTerm}";
                PortTripUiTheme.SetBtnText(_btnNegAcceptCtr, PortTripR7Loc.T("neg_btn_accept_counter"));
            }
            PortTripUiTheme.SetBtnText(_btnNegSubmit, PortTripR7Loc.T("neg_btn_submit"));
        }

        void RefreshBankModal()
        {
            _bankTitle.text = PortTripR7Loc.T("bank_title");
            _bankBody.text = PortTripR7Loc.T("bank_body");
            int def = GetProcurementDeficit();
            string rate = SignedContract != null && SignedContract.PayTerm == R7PayTerm.LC30
                ? (PortTripR7Loc.IsEn ? "L/C 30d: 1.2%/30d + $2,200 fee" : "L/C 30天：1.2%/30天 + $2,200 手续费")
                : (PortTripR7Loc.IsEn ? "Working Capital: 1.8%/30d (10d T/T | 30d/60d Net-30)" : "营运贷：1.8%/30天（T/T 10天 | Net-30 30/60天）");
            _bankLoanTxt.text = PortTripR7Loc.F("bank_loan_info", PortTripR7Economy.FormatUsd(def), PortTripR7Economy.FormatUsd(CashUsd), PortTripR7Economy.FormatUsd(LoanPrincipalUsd), rate);

            PortTripUiTheme.SetBtnText(_btnBankMin, PortTripR7Loc.F("bank_btn_draw_min", PortTripR7Economy.FormatUsd(def)));
            _btnBankMin.interactable = def > 0;
            PortTripUiTheme.SetBtnText(_btnBankBuf, PortTripR7Loc.T("bank_btn_draw_buf"));
            PortTripUiTheme.SetBtnText(_btnBankFreeze, PortTripR7Loc.T(DeepFreezeBought ? "bank_btn_freeze_on" : "bank_btn_freeze"));
            _btnBankFreeze.interactable = !DeepFreezeBought;
            PortTripUiTheme.SetBtnText(_btnBankFx, PortTripR7Loc.T(FxHedgeBought ? "bank_btn_fx_on" : "bank_btn_fx"));
            _btnBankFx.interactable = !FxHedgeBought;
            PortTripUiTheme.SetBtnText(_btnBankDone, PortTripR7Loc.T("bank_btn_done"));
            PortTripUiTheme.SetBtnText(_btnBankClose, PortTripR7Loc.T("btn_close"));
        }

        void RefreshAgroModal()
        {
            _agroTitle.text = PortTripR7Loc.T("agro_title");
            int cost = PortTripR7Economy.GetProcurementCost(SignedContract.Grade, CurrentMarket);
            int def = Mathf.Max(0, cost - CashUsd);
            _agroBody.text = def > 0
                ? $"<color=#B42318>{PortTripR7Loc.F("agro_short_warn", PortTripR7Economy.FormatUsd(CashUsd), PortTripR7Economy.FormatUsd(cost))}</color>"
                : PortTripR7Loc.F("agro_ready", PortTripR7Economy.FormatUsd(CashUsd), PortTripR7Economy.FormatUsd(cost));
            PortTripUiTheme.SetBtnText(_btnAgroBank, PortTripR7Loc.T("agro_btn_goto_bank"));
            PortTripUiTheme.SetBtnText(_btnAgroBuy, PortTripR7Loc.F("agro_btn_buy", PortTripR7Economy.FormatUsd(cost)));
            PortTripUiTheme.SetBtnText(_btnAgroClose, PortTripR7Loc.T("btn_close"));
        }

        void RefreshPackModal()
        {
            _packTitle.text = PortTripR7Loc.T("pack_title");
            _packBody.text = PortTripR7Loc.T("pack_body");
            PortTripUiTheme.SetBtnText(_btnPackMrl, PortTripR7Loc.T(MrlLabBought ? "pack_btn_mrl_on" : "pack_btn_mrl"));
            _btnPackMrl.interactable = !MrlLabBought;
            PortTripUiTheme.SetBtnText(_btnPackDone, PortTripR7Loc.T("pack_btn_done"));
            PortTripUiTheme.SetBtnText(_btnPackClose, PortTripR7Loc.T("btn_close"));
        }

        void RefreshCustomsModal()
        {
            _custTitle.text = PortTripR7Loc.T("cust_title");
            _custBody.text = PortTripR7Loc.T("cust_body");
            PortTripUiTheme.SetBtnText(_btnCustCo, PortTripR7Loc.T("cust_btn_co"));
            PortTripUiTheme.SetBtnText(_btnCustSkip, PortTripR7Loc.T("cust_btn_skip"));
            PortTripUiTheme.SetBtnText(_btnCustClose, PortTripR7Loc.T("btn_close"));
        }

        void RenderSummaryErp()
        {
            var e = LastErp;
            if (e == null) return;
            _sumTitle.text = PortTripR7Loc.T("erp_title");
            _sumSession.text = PortTripR7Loc.F("erp_session", string.IsNullOrEmpty(LastSessionCode) ? "-" : LastSessionCode);
            _sumHeaderL.text = PortTripR7Loc.T("erp_metric_col");
            _sumHeaderV.text = PortTripR7Loc.T("erp_val_col");
            _sumKpi.text = PortTripR7Loc.F("erp_kpi", e.NetMarginPct, e.RoePct, e.RankGrade);
            _sumSlaBadge.color = e.DrivingLate ? PortTripUiTheme.Crimson : PortTripUiTheme.Emerald;
            _sumSlaBadge.text = e.DrivingLate
                ? PortTripR7Loc.F("erp_sla_late", e.ElapsedSeconds, e.DeadlineSeconds)
                : PortTripR7Loc.F("erp_sla_ok", e.ElapsedSeconds, e.DeadlineSeconds);
            if (_sumAssistNote != null)
            {
                _sumAssistNote.text = e.UsedAutoDrive ? PortTripR7Loc.T("lbl_assist_tag") : "";
                _sumAssistNote.gameObject.SetActive(e.UsedAutoDrive);
            }

            string taxTag = e.MfnTariffCost > 0 ? $" [MFN 12%]" : (e.UsedCoFta ? " [C/O 0%]" : "");
            _erpLabels.text =
                $"{PortTripR7Loc.T("erp_l_gross")}  ({e.BuyerCode} · {e.Grade} · {e.Incoterm} · {e.PayTerm} {e.PaymentDays}d)\n"
              + $"{PortTripR7Loc.T("erp_l_tt")}\n"
              + $"{PortTripR7Loc.T("erp_l_cogs")}\n"
              + $"{PortTripR7Loc.T("erp_l_cold")}\n"
              + $"{PortTripR7Loc.T("erp_l_tax")}{taxTag}\n"
              + $"{PortTripR7Loc.T("erp_l_inc")}\n"
              + $"{PortTripR7Loc.T("erp_l_fin")}\n"
              + $"<b>{PortTripR7Loc.T("erp_l_net")}</b>";

            string Neg(int v) => v > 0 ? "-" + PortTripR7Economy.FormatUsd(v) : "$0";
            string netCol = e.NetProfit >= 0 ? "#096342" : "#B43324";
            _erpValues.text =
                $"<mspace=0.58em>{PortTripR7Economy.FormatUsd(e.GrossSalesRevenue)}\n"
              + $"{Neg(e.EarlyPaymentDiscount)}\n"
              + $"{Neg(e.ProcurementAndPackingCogs)}\n"
              + $"{Neg(e.ColdChainFreightMrlHedge)}\n"
              + $"{Neg(e.CustomsTariffAndCoFiling)}\n"
              + $"{Neg(e.IncidentSlaAndQualityClaim)}\n"
              + $"{Neg(e.BankLoanLcAndOverdraftCost)}\n"
              + $"<b><color={netCol}>{PortTripR7Economy.FormatUsd(e.NetProfit)}</color></b></mspace>";
        }

        void UpdateHudCash()
        {
            if (_hudCash != null) _hudCash.text = PortTripR7Loc.F("hud_cash", PortTripR7Economy.FormatUsd(CashUsd));
            if (_hudQual != null) _hudQual.text = PortTripR7Loc.F("hud_quality", QualityPct);
        }

        void UpdateOverdraftBadge()
        {
            if (_hudOdObj == null) return;
            bool show = OverdraftPrincipalUsd > 0 && !IsStartOpen && !IsSummaryOpen;
            _hudOdObj.SetActive(show);
            if (show) _hudOdBadge.text = PortTripR7Loc.F("hud_od_badge", PortTripR7Economy.FormatUsd(OverdraftPrincipalUsd));
        }

        public void UpdateGpsNow()
        {
            var target = ActiveTargetHub;
            if (target == R7HubId.None || Truck == null) return;
            CurrentGps = World.Graph.ComputeGuidance(Truck.transform.position.x, Truck.transform.position.z, Truck.transform.forward.x, Truck.transform.forward.z, PortTripR7RoadGraph.NodeIdForHub(target));
            World.UpdateGpsPathVisuals(CurrentGps);
            if (_miniCompact != null) _miniCompact.SetState(World.Graph, CurrentGps, Truck.transform.position, Truck.transform.forward, _font, true, true);
            if (IsMapOpen && _miniFull != null)
            {
                Canvas.ForceUpdateCanvases();
                _miniFull.SetState(World.Graph, CurrentGps, Truck.transform.position, Truck.transform.forward, _font, false, _fullMapHeadingUp);
            }

            if (_hudGps != null)
            {
                string nm = PortTripR7Loc.HubName(target, false);
                _hudGps.text = CurrentGps.NextTurn switch
                {
                    TurnDirection.TurnLeft => PortTripR7Loc.F("gps_left", CurrentGps.DistanceToTurnMeters),
                    TurnDirection.TurnRight => PortTripR7Loc.F("gps_right", CurrentGps.DistanceToTurnMeters),
                    TurnDirection.UTurn => PortTripR7Loc.T("gps_uturn"),
                    TurnDirection.Arrive => PortTripR7Loc.F("gps_arrive", nm),
                    _ => PortTripR7Loc.F("gps_straight", CurrentGps.TotalRoadDistanceMeters)
                };
                _hudHub.text = $"{nm} · {CurrentGps.TotalRoadDistanceMeters:0}m";
            }
            RefreshHudContextHint();
        }

        void Update()
        {
            // Keep Full / Window button label strictly synced with real browser/OS fullscreen state (Esc, F11, browser UI, iframe)
            bool curFs = PortTripWindowManager.IsFullscreen;
            if (curFs != _lastKnownFullscreen)
            {
                _lastKnownFullscreen = curFs;
                if (_btnFs != null) PortTripUiTheme.SetBtnText(_btnFs, PortTripR7Loc.T(curFs ? "btn_win" : "btn_fs"));
            }

            if (_toastTimer > 0f) { _toastTimer -= Time.unscaledDeltaTime; if (_toastTimer <= 0f) _toastObj.SetActive(false); }
            if (IsDeliverBannerOpen) { _deliverTimer -= Time.unscaledDeltaTime; if (_deliverTimer <= 0f) FinishDeliveryToSummary(); }

            if (!IsStartOpen && !IsSummaryOpen && !IsDeliverBannerOpen && Time.timeScale > 0f)
            {
                if (SignedContract != null) SlaElapsedSeconds += Time.deltaTime;
                _gpsTimer -= Time.unscaledDeltaTime;
                if (_gpsTimer <= 0f) { _gpsTimer = 0.08f; UpdateGpsNow(); }
                if (_hudTimer != null)
                    _hudTimer.text = SignedContract != null ? $"{SlaElapsedSeconds:0.0}s / {SlaDeadlineSeconds:0}s" : PortTripR7Loc.T("hud_sla_wait");
                if (_hudSpeed != null) _hudSpeed.text = $"{Truck.CurrentSpeed * 3.6f:0} km/h";

                if (_pendingBlockedModal)
                {
                    _pendingBlockedModal = false;
                    OpenBlockedModal();
                }

                // Update dynamic HUD status strip (jackknife warning / AutoDrive status)
                if (_hudStatusObj != null)
                {
                    int jk = Truck.JackknifeWarningLevel;
                    if (jk >= 2)
                    {
                        _hudStatusObj.SetActive(true);
                        _hudStatusObj.GetComponent<Image>().color = PortTripUiTheme.CrimsonBg;
                        _hudStatusTxt.color = PortTripUiTheme.Crimson;
                        _hudStatusTxt.text = PortTripR7Loc.T("lbl_jackknife_crit");
                    }
                    else if (jk == 1)
                    {
                        _hudStatusObj.SetActive(true);
                        _hudStatusObj.GetComponent<Image>().color = PortTripUiTheme.Hex("#FEF3C7");
                        _hudStatusTxt.color = PortTripUiTheme.Hex("#92400E");
                        _hudStatusTxt.text = PortTripR7Loc.T("lbl_jackknife_warn");
                    }
                    else if (AutoDrive.Enabled)
                    {
                        _hudStatusObj.SetActive(true);
                        _hudStatusObj.GetComponent<Image>().color = AutoDrive.Status == AutoDriveStatus.WaitingSignal ? PortTripUiTheme.Hex("#FEF3C7") : PortTripUiTheme.Hex("#ECFDF5");
                        _hudStatusTxt.color = AutoDrive.Status == AutoDriveStatus.WaitingSignal ? PortTripUiTheme.Hex("#B45309") : PortTripUiTheme.Emerald;
                        string key = AutoDrive.Status == AutoDriveStatus.WaitingSignal ? "lbl_ad_red"
                                   : (AutoDrive.Status == AutoDriveStatus.BrakingToPark || AutoDrive.Status == AutoDriveStatus.Arrived ? "lbl_ad_park"
                                   : (AutoDrive.ReroutedFlag ? "lbl_ad_reroute" : "lbl_ad_drive"));
                        _hudStatusTxt.text = PortTripR7Loc.T(key);
                    }
                    else
                    {
                        _hudStatusObj.SetActive(false);
                    }
                }

                // Update cargo animation skip pill (Q10)
                if (_cargoSkipBanner != null)
                {
                    bool showSkip = Truck.IsCargoAnimating;
                    _cargoSkipBanner.SetActive(showSkip);
                    if (showSkip)
                    {
                        _cargoSkipTxt.text = PortTripR7Loc.T(Truck.ActiveCargoAnimLabelKey);
                        PortTripUiTheme.SetBtnText(_btnSkipAnim, PortTripR7Loc.T("btn_skip_anim"));
                    }
                }

                CheckTriggerEnRouteEvent();

                TryOpenHubModal(reopening: false);
            }

            var kb = Keyboard.current;
            if (kb != null && Time.frameCount != _guideClosedFrame)
            {
                bool typingNick = _nickInput != null && _nickInput.isFocused;
#if !UNITY_WEBGL || UNITY_EDITOR
                if (!typingNick && kb.f11Key.wasPressedThisFrame) { PortTripWindowManager.ToggleFullscreen(); RefreshAllStrings(); }
#endif
                if (!typingNick && kb.tabKey.wasPressedThisFrame) CycleFocus(kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed ? -1 : 1);
                else if (IsGuideOpen)
                {
                    if (!typingNick && kb.escapeKey.wasPressedThisFrame) CloseGuide();
                }
                else if (IsNextStopOpen && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) ConfirmContinueNextLeg();
                else if (!typingNick && kb.gKey.wasPressedThisFrame && !IsStartOpen && !IsSummaryOpen && !AnyFreezeModalOpen) ToggleAutoDrive();
                else if (!typingNick && kb.eKey.wasPressedThisFrame && !IsStartOpen && !IsSummaryOpen && !AnyFreezeModalOpen) TryReopenHubModal();
                else if (!typingNick && kb.mKey.wasPressedThisFrame && !IsStartOpen && !IsSummaryOpen && !IsNegOpen && !IsBankOpen && !IsAgroOpen && !IsPackOpen && !IsCustomsOpen && !IsEventOpen && !IsPauseOpen && !IsConfirmOpen && !IsNextStopOpen && !IsBlockedOpen && !IsGuideOpen) ToggleMap();
                else if (!typingNick && kb.escapeKey.wasPressedThisFrame)
                {
                    if (IsConfirmOpen) CloseConfirm();
                    else if (IsHistoryOpen) _historyOverlay.SetActive(false);
                    else if (IsBankOpen || IsAgroOpen || IsPackOpen || IsCustomsOpen) DismissActiveModal();
                    else if (IsMapOpen) ToggleMap();
                    else if (IsPauseOpen) SetPaused(false);
                    else if (!IsStartOpen && !IsSummaryOpen && !IsNegOpen && !IsEventOpen && !IsNextStopOpen && !IsBlockedOpen) SetPaused(true);
                }
                else if (!typingNick && kb.rKey.wasPressedThisFrame && !IsStartOpen && !IsSummaryOpen && !AnyFreezeModalOpen) Truck.UnstuckToNearestRoad();
                else if (IsDeliverBannerOpen && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) FinishDeliveryToSummary();
            }
            UpdateFocusRing();
        }

        void CycleFocus(int dir)
        {
            Transform scope = IsGuideOpen ? _guideOverlay.transform : IsConfirmOpen ? _confirmOverlay.transform : IsHistoryOpen ? _historyOverlay.transform : IsPauseOpen ? _pauseOverlay.transform : IsMapOpen ? _mapOverlay.transform : IsBlockedOpen ? _blockedModal.transform : IsNextStopOpen ? _nextStopModal.transform : IsEventOpen ? _eventModal.transform : IsCustomsOpen ? _customsModal.transform : IsPackOpen ? _packModal.transform : IsAgroOpen ? _agroModal.transform : IsBankOpen ? _bankModal.transform : IsNegOpen ? _negModal.transform : IsSummaryOpen ? _summaryOverlay.transform : _startOverlay.transform;
            var list = new List<Button>();
            foreach (var b in scope.GetComponentsInChildren<Button>(false))
                if (b.interactable && b.gameObject.activeInHierarchy) list.Add(b);
            if (list.Count == 0) return;
            var cur = EventSystem.current?.currentSelectedGameObject;
            int idx = list.FindIndex(b => b.gameObject == cur);
            SelectControl(list[idx < 0 ? 0 : (idx + dir + list.Count) % list.Count]);
        }

        void UpdateFocusRing()
        {
            if (_focusRing == null) return;
            var cur = EventSystem.current?.currentSelectedGameObject;
            if (cur == null || !cur.activeInHierarchy || cur.GetComponent<Button>() == null || IsDeliverBannerOpen) { _focusRing.SetActive(false); return; }
            var crt = _canvas.GetComponent<RectTransform>();
            var c = new Vector3[4]; cur.GetComponent<RectTransform>().GetWorldCorners(c);
            Vector2 mn = crt.InverseTransformPoint(c[0]), mx = crt.InverseTransformPoint(c[2]);
            _focusRingRt.anchoredPosition = (mn + mx) * 0.5f;
            _focusRingRt.sizeDelta = new Vector2(Mathf.Abs(mx.x - mn.x) + 6f, Mathf.Abs(mx.y - mn.y) + 6f);
            _focusRing.SetActive(true); _focusRing.transform.SetAsLastSibling();
        }

        void HideAllOverlays()
        {
            _startOverlay.SetActive(false); _hudOverlay.SetActive(false); _mapOverlay.SetActive(false);
            _negModal.SetActive(false); _bankModal.SetActive(false); _agroModal.SetActive(false);
            _packModal.SetActive(false); _customsModal.SetActive(false); _eventModal.SetActive(false);
            _nextStopModal.SetActive(false); _blockedModal.SetActive(false);
            _deliverBanner.SetActive(false); _summaryOverlay.SetActive(false); _pauseOverlay.SetActive(false);
            _confirmOverlay.SetActive(false); _historyOverlay.SetActive(false);
            if (_guideOverlay != null) _guideOverlay.SetActive(false);
        }

        void ApplyToastPlacement()
        {
            if (_toastObj == null) return;
            var rt = _toastObj.GetComponent<RectTransform>();
            if (!IsStartOpen && !IsSummaryOpen)
            {
                // Keep driving toasts cleanly below HudContextHint, HudStatusPill, and OverdraftBadge (and clear of MinimapCorner) across all resolutions.
                rt.offsetMin = new Vector2(-280f, -188f);
                rt.offsetMax = new Vector2(280f, -144f);
            }
            else
            {
                rt.offsetMin = new Vector2(-320f, -140f);
                rt.offsetMax = new Vector2(320f, -88f);
            }
        }
        void StepAutoDriveFixed(float fdt)
        {
            if (IsStartOpen || IsSummaryOpen || IsDeliverBannerOpen || AnyFreezeModalOpen) return;
            if (!AutoDrive.Enabled || ActiveTargetHub == R7HubId.None || World == null || Truck == null) return;

            // Step AutoDrive every physics substep using authoritative Rigidbody pose (prevents low-FPS x2 orbiting!)
            Vector3 physPos = Truck.PhysicsPosition;
            float physYaw = Truck.PhysicsRotation.eulerAngles.y;
            var trPose = PortTripTruckPhysics.ComputeTrailerPose(
                physPos.x, physPos.z, physYaw,
                Truck.PhysicsState.ArticulationAngleDeg,
                Truck.PhysicsParams);

            var adCmd = AutoDrive.Evaluate(
                World.Graph, World.Town.Signals,
                physPos.x, physPos.z,
                physYaw,
                Truck.PhysicsState.ForwardSpeed,
                trPose.CenterX, trPose.CenterZ, trPose.YawDeg,
                Truck.PhysicsParams,
                fdt);

            if (adCmd.Status == AutoDriveStatus.BlockedNoRoute)
            {
                _pendingBlockedModal = true;
                Truck.UseExternalOverride = true;
                Truck.ExternalOverrideIsAutoDrive = true;
                Truck.OverrideThrottle = 0f;
                Truck.OverrideSteer = 0f;
                Truck.OverrideBrake = true;
            }
            else
            {
                Truck.UseExternalOverride = true;
                Truck.ExternalOverrideIsAutoDrive = true;
                Truck.OverrideThrottle = adCmd.Throttle;
                Truck.OverrideSteer = adCmd.Steer;
                Truck.OverrideBrake = adCmd.Brake;
            }
        }

        void HideToast() { _toastTimer = 0f; _toastKey = null; if (_toastObj != null) _toastObj.SetActive(false); }
        void ShowToastKey(string key, Color col, float dur) { if (AnyFreezeModalOpen) return; ApplyToastPlacement(); _toastKey = key; _toastText.text = PortTripR7Loc.T(key); _toastObj.GetComponent<Image>().color = col; _toastObj.SetActive(true); _toastTimer = dur; }
        static void SelectControl(Selectable s) { if (s != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(s.gameObject); }
        void OnApplicationFocus(bool hasFocus) { if (!hasFocus && Truck != null) { Truck.TouchState.ClearAll(); if (!_noFocusPauseFlag && !IsStartOpen && !IsSummaryOpen && !AnyFreezeModalOpen) SetPaused(true); } }
    }
}
