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
    /// Controller hoàn chỉnh cho bản r6 vùng xuất khẩu liên vùng (440×280m, 123,200 m², 6 khu vực,
    /// sông & 3 cầu, núi đá vôi, GPS theo đồ thị đường, bản đồ tổng thể M có chú giải,
    /// nhu cầu ngẫu nhiên 3×3 độc lập từng khách A/B, mua lô -> đóng gói/kiểm tra (50 chung, miễn phí KD)
    /// -> đúng 1 lựa chọn thương lượng không ép buộc -> ký mới bắt đầu đếm giờ -> giao đúng đích!).
    /// </summary>
    public sealed class PortTripRegionApp : MonoBehaviour
    {
        public TMP_FontAsset PrimaryBundledFont;
        public Material StandardMaterialTemplate;
        public Material TransparentMaterialTemplate;
        public Sprite SchoolLogoSprite;

        public PortTripRegionWorldBuilder World { get; private set; }
        public PortTripTruckController Truck { get; private set; }
        public PortTripCameraController CamCtrl { get; private set; }
        public PortTripAudio Audio { get; private set; }

        public MarketDemandSnapshot CurrentMarket { get; private set; }
        public RegionTradeStage Stage { get; private set; } = RegionTradeStage.ChooseSource;
        public DurianGrade SelectedGrade { get; private set; } = DurianGrade.Standard;
        public bool LotPurchased { get; private set; }
        public bool PackingDone { get; private set; }
        public bool Signed { get; private set; }
        public ContractId SignedBuyer { get; private set; } = ContractId.A;
        public DealTerms SelectedTermsA { get; private set; } = DealTerms.Base;
        public DealTerms SelectedTermsB { get; private set; } = DealTerms.Base;
        public DealTerms SignedTerms { get; private set; } = DealTerms.Base;
        public MapLandmark SignedDestination => SignedBuyer == ContractId.A ? MapLandmark.SeaportA : MapLandmark.LandBorderB;
        public GpsGuidance CurrentGps { get; private set; }
        public R6OfferBreakdown LastBreakdown { get; private set; }
        public R6OfferBreakdown LastADeferred30 { get; private set; }
        public R6OfferBreakdown LastADeferred60 { get; private set; }
        public string LastSessionCode { get; private set; } = "";

        public double DeliveryElapsedSeconds { get; private set; }
        public double ActiveDeadlineSeconds => Signed ? PortTripR6Economy.GetDeadline(SignedBuyer, SignedTerms) : PortTripR6Economy.NormalDeadlineSeconds;
        public int CollisionCount { get; private set; }
        public bool IsStartOpen => _startOverlay != null && _startOverlay.activeSelf;
        public bool IsMapOpen => _mapOverlay != null && _mapOverlay.activeSelf;
        public bool IsPauseOpen => _pauseOverlay != null && _pauseOverlay.activeSelf;
        public bool IsConfirmOpen => _confirmOverlay != null && _confirmOverlay.activeSelf;
        public bool IsBuyModalOpen => _buyModal != null && _buyModal.activeSelf;
        public bool IsPackModalOpen => _packModal != null && _packModal.activeSelf;
        public bool IsDeliverBannerOpen => _deliverBanner != null && _deliverBanner.activeSelf;
        public bool IsSummaryOpen => _summaryOverlay != null && _summaryOverlay.activeSelf;
        public bool IsHistoryOpen => _historyOverlay != null && _historyOverlay.activeSelf;
        public GameObject CurrentFocusedObject => EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        public string ActiveToastText => (_toastObj != null && _toastObj.activeSelf && _toastText != null) ? _toastText.text : "";

        TMP_FontAsset _font;
        Canvas _canvas;
        readonly System.Random _rng = new System.Random();

        GameObject _startOverlay, _hudOverlay, _touchGroup, _mapOverlay, _buyModal, _packModal, _deliverBanner, _summaryOverlay, _pauseOverlay, _confirmOverlay, _historyOverlay, _toastObj;
        GameObject _focusRing, _focusBeforeConfirm;
        RectTransform _focusRingRt;

        // Start refs
        TextMeshProUGUI _startTitle, _startSub, _startUnit, _startName, _startId, _refQuoteA, _refQuoteB, _sourcesHeader;
        Button _btnSrc1, _btnSrc2, _btnNewMarket, _btnStartHist, _btnStartExit, _btnZh, _btnVi, _btnFs;

        // HUD refs
        TextMeshProUGUI _hudGps, _hudStep, _hudTimer, _hudSpeed;
        Button _btnHudMap, _btnHudUnstuck, _btnHudTouch, _btnHudPause, _btnReopenZone;

        // Map refs
        TextMeshProUGUI _mapTitle, _mapLegend;
        Button _btnMapClose;
        PortTripMinimap _miniCompact, _miniFull;

        // Buy modal refs
        TextMeshProUGUI _buyTitle, _buyBody;
        Button _btnBuyYes, _btnBuySwitch, _btnBuyClose;

        // Stop-to-open interaction zone state (Decision 9)
        MapLandmark _insideLandmark = MapLandmark.None;
        MapLandmark _dismissedLandmark = MapLandmark.None;
        float _stopDwell;
        const float StopSpeedThreshold = 2.6f;
        const float StopDwellRequired = 0.22f;

        // Pack & Negotiate modal refs
        TextMeshProUGUI _packTitle, _packSub, _packCardA, _packCardB;
        Button _btnNegA, _btnNegB, _btnSignA, _btnSignB, _btnPackReturn;

        // Delivery & Summary refs
        TextMeshProUGUI _deliverText, _sumTitle, _sumSession, _sumScore, _sumDriveBadge, _sumStudentLine, _sumBodyM, _sumBodyCol1, _sumBodyCol2, _sumReason, _sumAcctNote;
        PortTripCashChart _cashChart;
        Button _btnSumAgain, _btnSumNewMkt, _btnSumHist, _btnSumExit;

        // Pause, Confirm, History, Toast
        TextMeshProUGUI _pauseTitle, _confirmTitle, _histTitle, _histEmpty, _toastText;
        RectTransform _histContent;
        Button _btnResume, _btnPauseSelect, _btnPauseExit, _btnConfirmCancel, _btnConfirmYes, _btnHistBack, _btnHistClear;
        System.Action _confirmAction;

        float _toastTimer, _gpsTimer, _deliverTimer;
        string _toastKey;
        bool _pausedByUser, _isTouchVisible = true, _deliverySaved;
        int _lastActionFrame = -10;
        bool _noFocusPauseFlag;

        void Awake()
        {
            PortTripWindowManager.ApplyDefaultWindowedIfNoScreenArg();
            foreach (var arg in System.Environment.GetCommandLineArgs())
                if (arg == "-qa-no-focus-pause") _noFocusPauseFlag = true;

            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            PortTripLoc.Current = LangCode.ZH;
            _font = PortTripFontProvider.GetUiFont(PrimaryBundledFont);
            Audio = gameObject.AddComponent<PortTripAudio>();

            var worldGo = new GameObject("RegionWorldBuilder");
            World = worldGo.AddComponent<PortTripRegionWorldBuilder>();
            World.StandardMaterialTemplate = StandardMaterialTemplate;
            World.TransparentMaterialTemplate = TransparentMaterialTemplate;
            World.BuildWorld(_font);
            World.OnLandmarkTriggered = HandleLandmarkEnter;
            World.OnLandmarkExited = HandleLandmarkExit;

            var truckGo = new GameObject("DurianTruck");
            Truck = truckGo.AddComponent<PortTripTruckController>();
            Truck.BoundsMinX = PortTripRoadGraph.MapMinX + 4f;
            Truck.BoundsMaxX = PortTripRoadGraph.MapMaxX - 4f;
            Truck.BoundsMinZ = PortTripRoadGraph.MapMinZ + 4f;
            Truck.BoundsMaxZ = PortTripRoadGraph.MapMaxZ - 4f;
            Truck.Initialize(World.TruckSpawnPos, World.TruckSpawnRot, World.RoadRecoveryPoints, StandardMaterialTemplate);
            Truck.OnPhysicalCollision += _ =>
            {
                CollisionCount++;
                Truck.FlashCollision();
                CamCtrl.TriggerShake(0.40f, 0.20f);
                Audio?.Play(PortSfx.Collision, 0.7f);
            };
            Truck.OnUnstuckUsed += () => Audio?.Play(PortSfx.Unstuck, 0.7f);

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
            CamCtrl.OrbitMode = true;

            CurrentMarket = PortTripR6Economy.RollMarket(_rng.Next(0, 3), _rng.Next(0, 3), _rng.Next(0, 100));

            BuildCanvas();
            RefreshAllStrings();
            ShowStartScreen(keepMarket: true);
        }

        public void SetMarketForQa(MarketDemandSnapshot market)
        {
            CurrentMarket = market;
            RefreshStartCards();
            if (IsPackModalOpen) RefreshPackModal();
        }

        public void RollNewMarket()
        {
            CurrentMarket = PortTripR6Economy.RollMarket(_rng.Next(0, 3), _rng.Next(0, 3), _rng.Next(0, 100));
            Audio?.Play(PortSfx.Switch, 0.7f);
            ShowStartScreen(keepMarket: true);
        }

        public MapLandmark ActiveTargetLandmark
        {
            get
            {
                switch (Stage)
                {
                    case RegionTradeStage.DriveToOrchard:
                    case RegionTradeStage.OrchardBuyModal:
                        return SelectedGrade == DurianGrade.Premium ? MapLandmark.Orchard2 : MapLandmark.Orchard1;
                    case RegionTradeStage.DriveToPacking:
                    case RegionTradeStage.PackingNegotiateModal:
                        return MapLandmark.PackingPlant;
                    case RegionTradeStage.DriveToCustomer:
                        return SignedDestination;
                    default:
                        return MapLandmark.None;
                }
            }
        }

        void BuildCanvas()
        {
            var cGo = new GameObject("RegionCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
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
            BuildBuyModal(root);
            BuildPackModal(root);
            BuildDeliverBanner(root);
            BuildSummaryOverlay(root);
            BuildHistoryOverlay(root);
            BuildPauseOverlay(root);
            BuildConfirmOverlay(root);
            BuildGlobalBar(root);
            BuildToast(root);
            BuildFocusRing(root);
        }

        void BuildGlobalBar(Transform root)
        {
            var bar = PortTripUiTheme.Panel(root, "GlobalBar", PortTripUiTheme.CreamPaper, true, false);
            PortTripUiTheme.Rect(bar, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-282, -52), new Vector2(-14, -10));
            var h = bar.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(5, 5, 4, 4); h.spacing = 5;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = h.childForceExpandHeight = true;
            _btnFs = PortTripUiTheme.MakeButton(bar.transform, _font, "BtnFs", "", PortTripUiTheme.CreamCard, PortTripUiTheme.Ink, 13.5f, () => { PortTripWindowManager.ToggleFullscreen(); RefreshAllStrings(); });
            _btnZh = PortTripUiTheme.MakeButton(bar.transform, _font, "BtnZH", "中文", PortTripUiTheme.Emerald, Color.white, 15.5f, () => SetLanguage(LangCode.ZH));
            _btnVi = PortTripUiTheme.MakeButton(bar.transform, _font, "BtnVI", "VI", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 15.5f, () => SetLanguage(LangCode.VI));
        }

        void BuildStartOverlay(Transform root)
        {
            _startOverlay = PortTripUiTheme.Panel(root, "StartOverlay", PortTripUiTheme.ScrimSoft, false, true);
            PortTripUiTheme.Stretch(_startOverlay);
            var card = PortTripUiTheme.Card(_startOverlay.transform, "StartCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-575, -312), new Vector2(575, 305));

            Color logoBlue = PortTripUiTheme.Hex("#0A4F8A"), logoNavy = PortTripUiTheme.Hex("#0B355C");
            var idBadge = PortTripUiTheme.Card(card.transform, "StartIdentityBadge", PortTripUiTheme.Hex("#FCFCFA"), logoBlue, 2f);
            PortTripUiTheme.Rect(idBadge, new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -108), new Vector2(342, -12));
            var lg = new GameObject("StartLogo", typeof(RectTransform), typeof(Image)); lg.transform.SetParent(idBadge.transform, false);
            PortTripUiTheme.Rect(lg, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, -40), new Vector2(88, 40));
            var li = lg.GetComponent<Image>(); li.sprite = SchoolLogoSprite; li.preserveAspect = true; li.raycastTarget = false;
            _startName = PortTripUiTheme.Label(idBadge.transform, _font, "", 16f, FontStyles.Bold, logoNavy, TextAlignmentOptions.MidlineLeft, false);
            _startName.enableAutoSizing = true; _startName.fontSizeMin = 12.5f; _startName.fontSizeMax = 16.5f;
            PortTripUiTheme.Rect(_startName.gameObject, new Vector2(0, 0.48f), new Vector2(1, 1), new Vector2(96, 0), new Vector2(-10, -8));
            _startId = PortTripUiTheme.Label(idBadge.transform, _font, "", 15f, FontStyles.Bold, logoBlue, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_startId.gameObject, new Vector2(0, 0), new Vector2(1, 0.52f), new Vector2(96, 8), new Vector2(-10, 0));

            _startTitle = PortTripUiTheme.Label(card.transform, _font, "", 25f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_startTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(354, -54), new Vector2(-24, -12));
            _startSub = PortTripUiTheme.Label(card.transform, _font, "", 14.5f, FontStyles.Bold, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_startSub.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(354, -84), new Vector2(-24, -54));
            _startUnit = PortTripUiTheme.Label(card.transform, _font, "", 12.8f, FontStyles.Bold, PortTripUiTheme.GoldDark, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_startUnit.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(354, -108), new Vector2(-24, -84));

            var qA = PortTripUiTheme.Card(card.transform, "RefQuoteA", PortTripUiTheme.CreamCard, PortTripUiTheme.HighlightA, 2.2f);
            PortTripUiTheme.Rect(qA, new Vector2(0, 0), new Vector2(0.49f, 1), new Vector2(26, 158), new Vector2(-8, -120));
            _refQuoteA = PortTripUiTheme.Label(qA.transform, _font, "", 14.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.TopLeft, true);
            PortTripUiTheme.Rect(_refQuoteA.gameObject, new Vector2(0, 0), new Vector2(1, 1), new Vector2(18, 12), new Vector2(-18, -12));

            var qB = PortTripUiTheme.Card(card.transform, "RefQuoteB", PortTripUiTheme.EmeraldTint, PortTripUiTheme.HighlightB, 2.2f);
            PortTripUiTheme.Rect(qB, new Vector2(0.51f, 0), new Vector2(1, 1), new Vector2(8, 158), new Vector2(-26, -120));
            _refQuoteB = PortTripUiTheme.Label(qB.transform, _font, "", 14.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.TopLeft, true);
            PortTripUiTheme.Rect(_refQuoteB.gameObject, new Vector2(0, 0), new Vector2(1, 1), new Vector2(18, 12), new Vector2(-18, -12));

            // Clear visual divider + heading separating Buyer Quotes (random!) from Orchard Source selection!
            _sourcesHeader = PortTripUiTheme.Label(card.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_sourcesHeader.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(26, 126), new Vector2(-26, 152));

            _btnSrc1 = PortTripUiTheme.MakeButton(card.transform, _font, "BtnChooseOrch1", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 14.8f, () => StartRegionTrip(DurianGrade.Standard));
            PortTripUiTheme.Rect(_btnSrc1.gameObject, new Vector2(0, 0), new Vector2(0.49f, 0), new Vector2(26, 68), new Vector2(-8, 122));
            _btnSrc2 = PortTripUiTheme.MakeButton(card.transform, _font, "BtnChooseOrch2", "", PortTripUiTheme.Emerald, Color.white, 14.8f, () => StartRegionTrip(DurianGrade.Premium));
            PortTripUiTheme.Rect(_btnSrc2.gameObject, new Vector2(0.51f, 0), new Vector2(1, 0), new Vector2(8, 68), new Vector2(-26, 122));

            _btnNewMarket = PortTripUiTheme.MakeButton(card.transform, _font, "BtnNewMarket", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14f, RollNewMarket);
            PortTripUiTheme.Rect(_btnNewMarket.gameObject, new Vector2(0, 0), new Vector2(0.24f, 0), new Vector2(26, 14), new Vector2(0, 56));
            _btnStartHist = PortTripUiTheme.MakeButton(card.transform, _font, "BtnStartHist", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 14.5f, OpenHistory);
            PortTripUiTheme.Rect(_btnStartHist.gameObject, new Vector2(0.68f, 0), new Vector2(0.83f, 0), new Vector2(0, 14), new Vector2(-6, 56));
            _btnStartExit = PortTripUiTheme.MakeButton(card.transform, _font, "BtnStartExit", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 14.5f, OpenConfirmQuit);
            PortTripUiTheme.Rect(_btnStartExit.gameObject, new Vector2(0.84f, 0), new Vector2(1, 0), new Vector2(0, 14), new Vector2(-26, 56));
        }

        void BuildHudOverlay(Transform root)
        {
            _hudOverlay = new GameObject("HudOverlay", typeof(RectTransform));
            _hudOverlay.transform.SetParent(root, false);
            PortTripUiTheme.Stretch(_hudOverlay);

            var topBar = PortTripUiTheme.Card(_hudOverlay.transform, "HudTop", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 2f);
            PortTripUiTheme.Rect(topBar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(14, -76), new Vector2(-296, -10));
            _hudGps = PortTripUiTheme.Label(topBar.transform, _font, "", 16.5f, FontStyles.Bold, PortTripUiTheme.HighlightA, TextAlignmentOptions.MidlineLeft, false);
            _hudGps.enableAutoSizing = true; _hudGps.fontSizeMin = 12f; _hudGps.fontSizeMax = 16.5f;
            PortTripUiTheme.Rect(_hudGps.gameObject, new Vector2(0, 0.48f), new Vector2(0.42f, 1), new Vector2(14, 0), new Vector2(-4, -2));
            _hudStep = PortTripUiTheme.Label(topBar.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.Emerald, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_hudStep.gameObject, new Vector2(0, 0), new Vector2(0.42f, 0.52f), new Vector2(14, 2), new Vector2(-4, 0));
            _hudTimer = PortTripUiTheme.Label(topBar.transform, _font, "", 14f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_hudTimer.gameObject, new Vector2(0.42f, 0.48f), new Vector2(0.62f, 1), new Vector2(2, 0), new Vector2(-2, -2));
            _hudSpeed = PortTripUiTheme.Label(topBar.transform, _font, "", 13f, FontStyles.Normal, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_hudSpeed.gameObject, new Vector2(0.42f, 0), new Vector2(0.62f, 0.52f), new Vector2(2, 2), new Vector2(-2, 0));

            var acts = new GameObject("HudActs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            acts.transform.SetParent(topBar.transform, false);
            PortTripUiTheme.Rect(acts, new Vector2(0.62f, 0.14f), new Vector2(1, 0.86f), new Vector2(0, 0), new Vector2(-10, 0));
            var hl = acts.GetComponent<HorizontalLayoutGroup>(); hl.spacing = 4; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = true;
            _btnHudMap = PortTripUiTheme.MakeButton(acts.transform, _font, "BtnMap", "", PortTripUiTheme.Teal, Color.white, 12f, ToggleMap);
            _btnHudUnstuck = PortTripUiTheme.MakeButton(acts.transform, _font, "BtnUnstuck", "", PortTripUiTheme.CreamCard, PortTripUiTheme.Ink, 12f, () => Truck.UnstuckToNearestRoad());
            _btnHudTouch = PortTripUiTheme.MakeButton(acts.transform, _font, "BtnTouch", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 12f, () => { _isTouchVisible = !_isTouchVisible; _touchGroup.SetActive(_isTouchVisible); });
            _btnHudPause = PortTripUiTheme.MakeButton(acts.transform, _font, "BtnPause", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 12f, () => SetPaused(true));

            var miniCard = PortTripUiTheme.Card(_hudOverlay.transform, "MinimapCorner", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 2f);
            PortTripUiTheme.Rect(miniCard, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-248, -220), new Vector2(-14, -62));
            var miniGo = new GameObject("MinimapCanvas", typeof(RectTransform), typeof(CanvasRenderer), typeof(PortTripMinimap));
            miniGo.transform.SetParent(miniCard.transform, false); PortTripUiTheme.Stretch(miniGo, 4f);
            _miniCompact = miniGo.GetComponent<PortTripMinimap>();
            miniCard.AddComponent<Button>().onClick.AddListener(ToggleMap);

            _touchGroup = new GameObject("TouchControls", typeof(RectTransform));
            _touchGroup.transform.SetParent(_hudOverlay.transform, false);
            PortTripUiTheme.Stretch(_touchGroup);
            AddTouchPad(_touchGroup.transform, "TouchLeft", TouchAction.Left, new Vector2(0, 0), new Vector2(0, 0), new Vector2(24, 24), new Vector2(128, 120), "touch_left");
            AddTouchPad(_touchGroup.transform, "TouchRight", TouchAction.Right, new Vector2(0, 0), new Vector2(0, 0), new Vector2(146, 24), new Vector2(250, 120), "touch_right");
            AddTouchPad(_touchGroup.transform, "TouchRev", TouchAction.Reverse, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-264, 24), new Vector2(-152, 120), "touch_rev");
            AddTouchPad(_touchGroup.transform, "TouchGas", TouchAction.Gas, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-136, 24), new Vector2(-24, 136), "touch_gas");

            _btnReopenZone = PortTripUiTheme.MakeButton(_hudOverlay.transform, _font, "BtnReopenZone", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 17f, TryReopenZoneModal);
            PortTripUiTheme.Rect(_btnReopenZone.gameObject, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-140f, 30f), new Vector2(140f, 82f));
            _btnReopenZone.gameObject.SetActive(false);
        }

        void AddTouchPad(Transform parent, string name, TouchAction action, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, string key)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(PortTripTouchControl));
            go.transform.SetParent(parent, false); PortTripUiTheme.Rect(go, aMin, aMax, oMin, oMax);
            var img = go.GetComponent<Image>(); img.sprite = PortTripUiTheme.CardSprite(); img.type = Image.Type.Sliced; img.color = new Color(1f, 0.98f, 0.90f, 0.84f);
            var c = go.GetComponent<PortTripTouchControl>(); c.Action = action; c.State = Truck.TouchState; c.Visual = img;
            var lbl = PortTripUiTheme.Label(go.transform, _font, PortTripLoc.T(key), 22f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
            lbl.name = key;
            PortTripUiTheme.Stretch(lbl.gameObject);
        }

        void BuildMapOverlay(Transform root)
        {
            _mapOverlay = PortTripUiTheme.Panel(root, "MapOverlay", PortTripUiTheme.Scrim, false, true);
            PortTripUiTheme.Stretch(_mapOverlay);
            var card = PortTripUiTheme.Card(_mapOverlay.transform, "MapCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Teal, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-520, -315), new Vector2(520, 310));
            _mapTitle = PortTripUiTheme.Label(card.transform, _font, "", 18f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_mapTitle.gameObject, new Vector2(0, 1), new Vector2(0.84f, 1), new Vector2(20, -48), new Vector2(0, -10));
            _btnMapClose = PortTripUiTheme.MakeButton(card.transform, _font, "BtnMapClose", "", PortTripUiTheme.Emerald, Color.white, 15f, ToggleMap);
            PortTripUiTheme.Rect(_btnMapClose.gameObject, new Vector2(0.85f, 1), new Vector2(1, 1), new Vector2(0, -46), new Vector2(-18, -12));
            var fullGo = new GameObject("MapFullCanvas", typeof(RectTransform), typeof(CanvasRenderer), typeof(PortTripMinimap));
            fullGo.transform.SetParent(card.transform, false); PortTripUiTheme.Rect(fullGo, new Vector2(0, 0), new Vector2(1, 1), new Vector2(20, 44), new Vector2(-20, -54));
            _miniFull = fullGo.GetComponent<PortTripMinimap>();
            _mapLegend = PortTripUiTheme.Label(card.transform, _font, "", 13f, FontStyles.Bold, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_mapLegend.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(16, 10), new Vector2(-16, 38));
            _mapOverlay.SetActive(false);
        }

        void BuildBuyModal(Transform root)
        {
            _buyModal = PortTripUiTheme.Panel(root, "BuyModal", PortTripUiTheme.Scrim, false, true);
            PortTripUiTheme.Stretch(_buyModal);
            var card = PortTripUiTheme.Card(_buyModal.transform, "BuyCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Gold, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-410, -160), new Vector2(410, 160));
            _buyTitle = PortTripUiTheme.Label(card.transform, _font, "", 20f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_buyTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -56), new Vector2(-24, -14));
            _buyBody = PortTripUiTheme.Label(card.transform, _font, "", 15.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_buyBody.gameObject, new Vector2(0, 0.34f), new Vector2(1, 1), new Vector2(26, 4), new Vector2(-26, -60));
            _btnBuySwitch = PortTripUiTheme.MakeButton(card.transform, _font, "BtnBuySwitch", "", PortTripUiTheme.Teal, Color.white, 15f, SwitchToOtherOrchardFromBuy);
            PortTripUiTheme.Rect(_btnBuySwitch.gameObject, new Vector2(0.04f, 0.10f), new Vector2(0.46f, 0.30f), Vector2.zero, Vector2.zero);
            _btnBuyYes = PortTripUiTheme.MakeButton(card.transform, _font, "BtnBuyConfirm", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 15.5f, ConfirmBuyLot);
            PortTripUiTheme.Rect(_btnBuyYes.gameObject, new Vector2(0.48f, 0.10f), new Vector2(0.84f, 0.30f), Vector2.zero, Vector2.zero);
            _btnBuyClose = PortTripUiTheme.MakeButton(card.transform, _font, "BtnBuyClose", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 15f, DismissActiveZoneModal);
            PortTripUiTheme.Rect(_btnBuyClose.gameObject, new Vector2(0.86f, 0.10f), new Vector2(0.96f, 0.30f), Vector2.zero, Vector2.zero);
            _buyModal.SetActive(false);
        }

        void BuildPackModal(Transform root)
        {
            _packModal = PortTripUiTheme.Panel(root, "PackModal", PortTripUiTheme.Scrim, false, true);
            PortTripUiTheme.Stretch(_packModal);
            var card = PortTripUiTheme.Card(_packModal.transform, "PackCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Teal, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-545, -260), new Vector2(545, 255));
            _packTitle = PortTripUiTheme.Label(card.transform, _font, "", 19.5f, FontStyles.Bold, PortTripUiTheme.Teal, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_packTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -44), new Vector2(-20, -10));
            _packSub = PortTripUiTheme.Label(card.transform, _font, "", 14f, FontStyles.Bold, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Rect(_packSub.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(20, -70), new Vector2(-20, -44));

            var cA = PortTripUiTheme.Card(card.transform, "PackCardA", PortTripUiTheme.CreamCard, PortTripUiTheme.HighlightA, 2f);
            PortTripUiTheme.Rect(cA, new Vector2(0, 0), new Vector2(0.49f, 1), new Vector2(22, 62), new Vector2(-6, -80));
            _packCardA = PortTripUiTheme.Label(cA.transform, _font, "", 14.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.TopLeft, true);
            PortTripUiTheme.Rect(_packCardA.gameObject, new Vector2(0, 0.36f), new Vector2(1, 1), new Vector2(16, 4), new Vector2(-16, -12));
            _btnNegA = PortTripUiTheme.MakeButton(cA.transform, _font, "BtnNegA", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 13.5f, () => ToggleNegotiate(ContractId.A));
            PortTripUiTheme.Rect(_btnNegA.gameObject, new Vector2(0.05f, 0.21f), new Vector2(0.95f, 0.35f), Vector2.zero, Vector2.zero);
            _btnSignA = PortTripUiTheme.MakeButton(cA.transform, _font, "BtnSignAPort", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 16f, () => SignCustomer(ContractId.A));
            PortTripUiTheme.Rect(_btnSignA.gameObject, new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.19f), Vector2.zero, Vector2.zero);

            var cB = PortTripUiTheme.Card(card.transform, "PackCardB", PortTripUiTheme.EmeraldTint, PortTripUiTheme.HighlightB, 2f);
            PortTripUiTheme.Rect(cB, new Vector2(0.51f, 0), new Vector2(1, 1), new Vector2(6, 62), new Vector2(-22, -80));
            _packCardB = PortTripUiTheme.Label(cB.transform, _font, "", 14.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.TopLeft, true);
            PortTripUiTheme.Rect(_packCardB.gameObject, new Vector2(0, 0.36f), new Vector2(1, 1), new Vector2(16, 4), new Vector2(-16, -12));
            _btnNegB = PortTripUiTheme.MakeButton(cB.transform, _font, "BtnNegB", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 13.5f, () => ToggleNegotiate(ContractId.B));
            PortTripUiTheme.Rect(_btnNegB.gameObject, new Vector2(0.05f, 0.21f), new Vector2(0.95f, 0.35f), Vector2.zero, Vector2.zero);
            _btnSignB = PortTripUiTheme.MakeButton(cB.transform, _font, "BtnSignBBorder", "", PortTripUiTheme.Emerald, Color.white, 16f, () => SignCustomer(ContractId.B));
            PortTripUiTheme.Rect(_btnSignB.gameObject, new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.19f), Vector2.zero, Vector2.zero);

            _btnPackReturn = PortTripUiTheme.MakeButton(card.transform, _font, "BtnPackReturn", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 14.5f, () => { _packModal.SetActive(false); ShowStartScreen(keepMarket: true); });
            PortTripUiTheme.Rect(_btnPackReturn.gameObject, new Vector2(0.32f, 0), new Vector2(0.68f, 0), new Vector2(0, 12), new Vector2(0, 50));
            _packModal.SetActive(false);
        }

        void BuildDeliverBanner(Transform root)
        {
            _deliverBanner = PortTripUiTheme.Card(root, "DeliveryBanner", PortTripUiTheme.CreamPaper, PortTripUiTheme.Gold, 3f);
            PortTripUiTheme.Rect(_deliverBanner, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-420f, 34f), new Vector2(420f, 96f));
            _deliverBanner.AddComponent<Button>().onClick.AddListener(FinishDeliveryToSummary);
            _deliverText = PortTripUiTheme.Label(_deliverBanner.transform, _font, "", 19f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Stretch(_deliverText.gameObject, 12f);
            _deliverBanner.SetActive(false);
        }

        void BuildSummaryOverlay(Transform root)
        {
            _summaryOverlay = PortTripUiTheme.Panel(root, "SummaryOverlay", PortTripUiTheme.Scrim, false, true);
            PortTripUiTheme.Stretch(_summaryOverlay);
            var card = PortTripUiTheme.Card(_summaryOverlay.transform, "SummaryCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-590, -325), new Vector2(590, 320));

            _sumTitle = PortTripUiTheme.Label(card.transform, _font, "", 22f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            PortTripUiTheme.Rect(_sumTitle.gameObject, new Vector2(0, 1), new Vector2(0.68f, 1), new Vector2(24, -46), new Vector2(0, -10));
            _sumSession = PortTripUiTheme.Label(card.transform, _font, "", 13f, FontStyles.Normal, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineRight, false);
            PortTripUiTheme.Rect(_sumSession.gameObject, new Vector2(0.56f, 1), new Vector2(1, 1), new Vector2(0, -44), new Vector2(-24, -12));

            var sb = PortTripUiTheme.Card(card.transform, "ScoreBanner", PortTripUiTheme.EmeraldTint, PortTripUiTheme.Emerald, 2f);
            PortTripUiTheme.Rect(sb, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -96), new Vector2(-24, -52));
            _sumScore = PortTripUiTheme.Label(sb.transform, _font, "", 17f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false);
            _sumScore.enableAutoSizing = true; _sumScore.fontSizeMin = 12.5f; _sumScore.fontSizeMax = 17.5f;
            PortTripUiTheme.Rect(_sumScore.gameObject, new Vector2(0, 0), new Vector2(0.56f, 1), new Vector2(16, 0), new Vector2(-6, 0));
            _sumDriveBadge = PortTripUiTheme.Label(sb.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.Emerald, TextAlignmentOptions.MidlineRight, false);
            _sumDriveBadge.enableAutoSizing = true; _sumDriveBadge.fontSizeMin = 11.5f; _sumDriveBadge.fontSizeMax = 14f;
            PortTripUiTheme.Rect(_sumDriveBadge.gameObject, new Vector2(0.56f, 0), new Vector2(1, 1), new Vector2(6, 0), new Vector2(-16, 0));

            var tbl = PortTripUiTheme.Card(card.transform, "SumTable", PortTripUiTheme.CreamCard, PortTripUiTheme.BorderSoft, 1.5f);
            PortTripUiTheme.Rect(tbl, new Vector2(0, 0), new Vector2(0.56f, 1), new Vector2(24, 152), new Vector2(-8, -108));
            _sumBodyM = PortTripUiTheme.Label(tbl.transform, _font, "", 13.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.TopLeft, false);
            _sumBodyM.lineSpacing = 14f;
            PortTripUiTheme.Rect(_sumBodyM.gameObject, new Vector2(0, 0), new Vector2(0.52f, 1), new Vector2(14, 114), new Vector2(-4, -14));
            _sumBodyCol1 = PortTripUiTheme.Label(tbl.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.HighlightA, TextAlignmentOptions.Top, false);
            _sumBodyCol1.lineSpacing = 14f;
            PortTripUiTheme.Rect(_sumBodyCol1.gameObject, new Vector2(0.52f, 0), new Vector2(0.76f, 1), new Vector2(0, 114), new Vector2(0, -14));
            _sumBodyCol2 = PortTripUiTheme.Label(tbl.transform, _font, "", 13.5f, FontStyles.Bold, PortTripUiTheme.HighlightB, TextAlignmentOptions.Top, false);
            _sumBodyCol2.lineSpacing = 14f;
            PortTripUiTheme.Rect(_sumBodyCol2.gameObject, new Vector2(0.76f, 0), new Vector2(1, 1), new Vector2(0, 114), new Vector2(-8, -14));

            var idStrip = PortTripUiTheme.Card(tbl.transform, "SummaryIdentityStrip", PortTripUiTheme.Hex("#FCFCFA"), PortTripUiTheme.Hex("#0A4F8A"), 1.8f);
            PortTripUiTheme.Rect(idStrip, new Vector2(0, 0), new Vector2(1, 0), new Vector2(12, 44), new Vector2(-12, 110));
            var sl = new GameObject("SumLogo", typeof(RectTransform), typeof(Image)); sl.transform.SetParent(idStrip.transform, false);
            PortTripUiTheme.Rect(sl, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, -27), new Vector2(64, 27));
            var si = sl.GetComponent<Image>(); si.sprite = SchoolLogoSprite; si.preserveAspect = true;
            _sumStudentLine = PortTripUiTheme.Label(idStrip.transform, _font, "", 16f, FontStyles.Bold, PortTripUiTheme.Hex("#0B355C"), TextAlignmentOptions.MidlineLeft, false);
            _sumStudentLine.enableAutoSizing = true; _sumStudentLine.fontSizeMin = 12f; _sumStudentLine.fontSizeMax = 16f;
            PortTripUiTheme.Rect(_sumStudentLine.gameObject, new Vector2(0, 0), new Vector2(1, 1), new Vector2(78, 0), new Vector2(-10, 0));
            _sumAcctNote = PortTripUiTheme.Label(tbl.transform, _font, "", 12f, FontStyles.Italic, PortTripUiTheme.InkMuted, TextAlignmentOptions.MidlineLeft, true);
            PortTripUiTheme.Rect(_sumAcctNote.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(12, 4), new Vector2(-12, 40));

            var chartCard = PortTripUiTheme.Card(card.transform, "ChartCard", PortTripUiTheme.CreamCard, PortTripUiTheme.BorderSoft, 1.5f);
            PortTripUiTheme.Rect(chartCard, new Vector2(0.56f, 0), new Vector2(1, 1), new Vector2(8, 152), new Vector2(-24, -108));
            var cg = new GameObject("CashChart", typeof(RectTransform), typeof(CanvasRenderer), typeof(PortTripCashChart));
            cg.transform.SetParent(chartCard.transform, false); PortTripUiTheme.Stretch(cg, 12f);
            _cashChart = cg.GetComponent<PortTripCashChart>();

            var rc = PortTripUiTheme.Card(card.transform, "ReasonCard", PortTripUiTheme.CreamCard, PortTripUiTheme.Gold, 1.8f);
            PortTripUiTheme.Rect(rc, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 64), new Vector2(-24, 144));
            _sumReason = PortTripUiTheme.Label(rc.transform, _font, "", 13.2f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, true);
            PortTripUiTheme.Stretch(_sumReason.gameObject, 12f);

            var bb = new GameObject("SumBtns", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            bb.transform.SetParent(card.transform, false); PortTripUiTheme.Rect(bb, new Vector2(0, 0), new Vector2(1, 0), new Vector2(24, 14), new Vector2(-24, 56));
            var bl = bb.GetComponent<HorizontalLayoutGroup>(); bl.spacing = 12; bl.childControlWidth = bl.childControlHeight = true; bl.childForceExpandWidth = bl.childForceExpandHeight = true;
            _btnSumAgain = PortTripUiTheme.MakeButton(bb.transform, _font, "BtnSumAgain", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 16f, () => ShowStartScreen(keepMarket: true));
            _btnSumNewMkt = PortTripUiTheme.MakeButton(bb.transform, _font, "BtnSumNewMkt", "", PortTripUiTheme.Emerald, Color.white, 16f, RollNewMarket);
            _btnSumHist = PortTripUiTheme.MakeButton(bb.transform, _font, "BtnSumHist", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 16f, OpenHistory);
            _btnSumExit = PortTripUiTheme.MakeButton(bb.transform, _font, "BtnSumExit", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 16f, OpenConfirmQuit);
            _summaryOverlay.SetActive(false);
        }

        void BuildHistoryOverlay(Transform root)
        {
            _historyOverlay = PortTripUiTheme.Panel(root, "HistoryOverlay", PortTripUiTheme.Scrim, false, true);
            PortTripUiTheme.Stretch(_historyOverlay);
            var card = PortTripUiTheme.Card(_historyOverlay.transform, "HistoryCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 3f);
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
            _btnHistClear = PortTripUiTheme.MakeButton(card.transform, _font, "BtnHistClear", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 15f, () => { PortTripHistoryService.Clear(); PopulateHistory(); });
            PortTripUiTheme.Rect(_btnHistClear.gameObject, new Vector2(0, 0), new Vector2(0.28f, 0), new Vector2(22, 14), new Vector2(0, 54));
            _btnHistBack = PortTripUiTheme.MakeButton(card.transform, _font, "BtnHistBack", "", PortTripUiTheme.Emerald, Color.white, 16f, () => _historyOverlay.SetActive(false));
            PortTripUiTheme.Rect(_btnHistBack.gameObject, new Vector2(0.72f, 0), new Vector2(1, 0), new Vector2(0, 14), new Vector2(-22, 54));
            _historyOverlay.SetActive(false);
        }

        void BuildPauseOverlay(Transform root)
        {
            _pauseOverlay = PortTripUiTheme.Panel(root, "PauseOverlay", PortTripUiTheme.Scrim, false, true);
            PortTripUiTheme.Stretch(_pauseOverlay);
            var card = PortTripUiTheme.Card(_pauseOverlay.transform, "PauseCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderWarm, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-250, -175), new Vector2(250, 175));
            var body = new GameObject("Body", typeof(RectTransform), typeof(VerticalLayoutGroup));
            body.transform.SetParent(card.transform, false); PortTripUiTheme.Stretch(body);
            var v = body.GetComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(28, 28, 24, 24); v.spacing = 12; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = v.childForceExpandHeight = true;
            _pauseTitle = PortTripUiTheme.Label(body.transform, _font, "", 17f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            _btnResume = PortTripUiTheme.MakeButton(body.transform, _font, "BtnResume", "", PortTripUiTheme.Gold, PortTripUiTheme.Ink, 18f, () => SetPaused(false));
            _btnPauseSelect = PortTripUiTheme.MakeButton(body.transform, _font, "BtnSelect", "", PortTripUiTheme.CreamDeep, PortTripUiTheme.Ink, 17f, () => { SetPaused(false); ShowStartScreen(keepMarket: true); });
            _btnPauseExit = PortTripUiTheme.MakeButton(body.transform, _font, "BtnPauseExit", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 17f, OpenConfirmQuit);
            _pauseOverlay.SetActive(false);
        }

        void BuildConfirmOverlay(Transform root)
        {
            _confirmOverlay = PortTripUiTheme.Panel(root, "ConfirmOverlay", PortTripUiTheme.Scrim, false, true);
            PortTripUiTheme.Stretch(_confirmOverlay);
            var card = PortTripUiTheme.Card(_confirmOverlay.transform, "ConfirmCard", PortTripUiTheme.CreamPaper, PortTripUiTheme.Crimson, 3f);
            PortTripUiTheme.Rect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-270, -105), new Vector2(270, 105));
            _confirmTitle = PortTripUiTheme.Label(card.transform, _font, "", 19f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Rect(_confirmTitle.gameObject, new Vector2(0, 0.48f), new Vector2(1, 1), new Vector2(20, 4), new Vector2(-20, -14));
            _btnConfirmCancel = PortTripUiTheme.MakeButton(card.transform, _font, "BtnConfirmCancel", "", PortTripUiTheme.Emerald, Color.white, 18f, CloseConfirm);
            PortTripUiTheme.Rect(_btnConfirmCancel.gameObject, new Vector2(0.06f, 0.14f), new Vector2(0.48f, 0.44f), Vector2.zero, Vector2.zero);
            _btnConfirmYes = PortTripUiTheme.MakeButton(card.transform, _font, "BtnConfirmYes", "", PortTripUiTheme.CrimsonBg, PortTripUiTheme.Crimson, 18f, () => { var a = _confirmAction; CloseConfirm(); a?.Invoke(); });
            PortTripUiTheme.Rect(_btnConfirmYes.gameObject, new Vector2(0.52f, 0.14f), new Vector2(0.94f, 0.44f), Vector2.zero, Vector2.zero);
            _confirmOverlay.SetActive(false);
        }

        void BuildToast(Transform root)
        {
            _toastObj = PortTripUiTheme.Card(root, "ToastBanner", PortTripUiTheme.CreamPaper, PortTripUiTheme.Gold, 2.5f);
            PortTripUiTheme.Rect(_toastObj, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-360, -140), new Vector2(360, -86));
            _toastText = PortTripUiTheme.Label(_toastObj.transform, _font, "", 16.5f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, true);
            PortTripUiTheme.Stretch(_toastText.gameObject, 10f);
            _toastObj.SetActive(false);
        }

        void BuildFocusRing(Transform root)
        {
            _focusRing = new GameObject("FocusRing", typeof(RectTransform));
            _focusRing.transform.SetParent(root, false);
            _focusRingRt = _focusRing.GetComponent<RectTransform>();
            _focusRingRt.anchorMin = _focusRingRt.anchorMax = _focusRingRt.pivot = new Vector2(0.5f, 0.5f);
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

        // ============ FLOW METHODS ============

        void HideToast()
        {
            _toastTimer = 0f;
            _toastKey = null;
            if (_toastObj != null) _toastObj.SetActive(false);
        }

        public void ShowStartScreen(bool keepMarket = true)
        {
            if (!keepMarket || CurrentMarket == null)
                CurrentMarket = PortTripR6Economy.RollMarket(_rng.Next(0, 3), _rng.Next(0, 3), _rng.Next(0, 100));

            HideToast();
            Time.timeScale = 1f; _pausedByUser = false; _deliverySaved = false;
            Stage = RegionTradeStage.ChooseSource; LotPurchased = false; PackingDone = false; Signed = false;
            SelectedTermsA = DealTerms.Base; SelectedTermsB = DealTerms.Base; DeliveryElapsedSeconds = 0; CollisionCount = 0;
            Truck.IsPaused = true; Truck.ResetTruck();
            World.SetPackingOpen(false); World.SetBorderOpen(false); World.SetActiveTargetLandmark(MapLandmark.Orchard1);
            CamCtrl.OrbitMode = true; CamCtrl.PanoramaMode = false;

            _startOverlay.SetActive(true); _hudOverlay.SetActive(false); _mapOverlay.SetActive(false);
            _buyModal.SetActive(false); _packModal.SetActive(false); _deliverBanner.SetActive(false);
            _summaryOverlay.SetActive(false); _pauseOverlay.SetActive(false); _confirmOverlay.SetActive(false); _historyOverlay.SetActive(false);
            RefreshStartCards();
            SelectControl(_btnSrc1);
        }

        public void StartRegionTrip(DurianGrade grade)
        {
            HideToast();
            SelectedGrade = grade;
            Stage = RegionTradeStage.DriveToOrchard;
            LotPurchased = false; PackingDone = false; Signed = false;
            SelectedTermsA = DealTerms.Base; SelectedTermsB = DealTerms.Base;
            DeliveryElapsedSeconds = 0; CollisionCount = 0; _deliverySaved = false;
            _insideLandmark = MapLandmark.None; _dismissedLandmark = MapLandmark.None; _stopDwell = 0f;
            if (_btnReopenZone != null) _btnReopenZone.gameObject.SetActive(false);

            // Spawn facing the direction of the chosen orchard (West -90 for Vườn Tây, East +90 for Vườn Đông) -> ZERO U-turn at start!
            Truck.ResetTruck();
            Quaternion startRot = grade == DurianGrade.Standard ? Quaternion.Euler(0f, -90f, 0f) : Quaternion.Euler(0f, 90f, 0f);
            Truck.Teleport(World.TruckSpawnPos, startRot);
            Truck.IsPaused = false; Truck.SetCargoStage(CargoStage.Empty);
            World.SetPackingOpen(false); World.SetBorderOpen(false); World.SetActiveTargetLandmark(ActiveTargetLandmark);
            CamCtrl.OrbitMode = false; CamCtrl.PanoramaMode = false; CamCtrl.SnapToTarget();

            _startOverlay.SetActive(false); _hudOverlay.SetActive(true); _touchGroup.SetActive(_isTouchVisible);
            _summaryOverlay.SetActive(false); _buyModal.SetActive(false); _packModal.SetActive(false);
            _mapOverlay.SetActive(false); _pauseOverlay.SetActive(false); _confirmOverlay.SetActive(false);
            _deliverBanner.SetActive(false); _historyOverlay.SetActive(false);
            Time.timeScale = 1f;
            UpdateGpsNow();
        }

        void HandleLandmarkEnter(MapLandmark lm)
        {
            _insideLandmark = lm;
            _stopDwell = 0f;

            // Speeding past an active stop zone does NOT auto-open! Show crisp brake prompt instead (Decision 9).
            if (lm == ActiveTargetLandmark && Truck != null && Truck.CurrentSpeed > StopSpeedThreshold)
            {
                ShowToastKey("r6_toast_brake_to_open", PortTripUiTheme.Gold, 2.2f);
            }
            else if (Stage == RegionTradeStage.DriveToOrchard && lm != ActiveTargetLandmark)
            {
                ShowToastKey("r6_toast_need_orch", PortTripUiTheme.Crimson, 2.5f);
            }
            else if (Stage == RegionTradeStage.DriveToPacking && lm != MapLandmark.PackingPlant)
            {
                ShowToastKey("r6_toast_need_pack", PortTripUiTheme.Crimson, 2.5f);
            }
            else if (Stage == RegionTradeStage.DriveToCustomer && lm != SignedDestination)
            {
                ShowToastKey("r6_toast_wrong_dest", PortTripUiTheme.Crimson, 2.8f);
            }
        }

        void HandleLandmarkExit(MapLandmark lm)
        {
            if (_insideLandmark == lm)
            {
                _insideLandmark = MapLandmark.None;
                _stopDwell = 0f;
            }
            if (_dismissedLandmark == lm)
                _dismissedLandmark = MapLandmark.None;
            if (_btnReopenZone != null) _btnReopenZone.gameObject.SetActive(false);
        }

        public void OpenActiveZoneModalNow(MapLandmark lm)
        {
            HideToast();
            if (Stage == RegionTradeStage.DriveToOrchard && lm == ActiveTargetLandmark)
            {
                Stage = RegionTradeStage.OrchardBuyModal;
                Truck.IsPaused = true; Truck.TouchState.ClearAll(); Time.timeScale = 0f;
                if (_btnReopenZone != null) _btnReopenZone.gameObject.SetActive(false);
                RefreshBuyModal(); _buyModal.SetActive(true);
                SelectControl(CurrentMarket.AnyBuyerAccepts(SelectedGrade) ? _btnBuyYes : _btnBuySwitch);
            }
            else if (Stage == RegionTradeStage.DriveToPacking && lm == MapLandmark.PackingPlant)
            {
                PackingDone = true;
                Stage = RegionTradeStage.PackingNegotiateModal;
                Truck.IsPaused = true; Truck.TouchState.ClearAll(); Time.timeScale = 0f;
                if (_btnReopenZone != null) _btnReopenZone.gameObject.SetActive(false);
                RefreshPackModal(); _packModal.SetActive(true);
                SelectControl(CurrentMarket.Accepts(ContractId.A, SelectedGrade) ? _btnSignA : (CurrentMarket.Accepts(ContractId.B, SelectedGrade) ? _btnSignB : _btnPackReturn));
            }
            else if (Stage == RegionTradeStage.DriveToCustomer && Signed && lm == SignedDestination)
            {
                if (_btnReopenZone != null) _btnReopenZone.gameObject.SetActive(false);
                StartDelivery(lm);
            }
        }

        public void DismissActiveZoneModal()
        {
            if (Time.frameCount == _lastActionFrame) return;
            _lastActionFrame = Time.frameCount;
            if (IsBuyModalOpen)
            {
                _buyModal.SetActive(false);
                Stage = RegionTradeStage.DriveToOrchard;
                _dismissedLandmark = ActiveTargetLandmark;
            }
            else if (IsPackModalOpen)
            {
                _packModal.SetActive(false);
                Stage = RegionTradeStage.DriveToPacking;
                _dismissedLandmark = MapLandmark.PackingPlant;
            }
            Truck.TouchState.ClearAll();
            Truck.IsPaused = false;
            Time.timeScale = 1f;
            if (_btnReopenZone != null && _insideLandmark == _dismissedLandmark)
                _btnReopenZone.gameObject.SetActive(true);
        }

        public void TryReopenZoneModal()
        {
            if (_insideLandmark != MapLandmark.None && _insideLandmark == ActiveTargetLandmark)
            {
                _dismissedLandmark = MapLandmark.None;
                OpenActiveZoneModalNow(_insideLandmark);
            }
        }

        public void SwitchToOtherOrchardFromBuy()
        {
            if (Time.frameCount == _lastActionFrame) return;
            _lastActionFrame = Time.frameCount;
            SelectedGrade = SelectedGrade == DurianGrade.Standard ? DurianGrade.Premium : DurianGrade.Standard;
            LotPurchased = false;
            Stage = RegionTradeStage.DriveToOrchard;
            _buyModal.SetActive(false);
            _dismissedLandmark = MapLandmark.None;
            if (_btnReopenZone != null) _btnReopenZone.gameObject.SetActive(false);
            Truck.TouchState.ClearAll();
            Truck.IsPaused = false;
            Time.timeScale = 1f;
            World.SetActiveTargetLandmark(ActiveTargetLandmark);
            UpdateGpsNow(); // Redirects GPS arrows & minimap route immediately from current truck pos!
        }

        public void ConfirmBuyLot()
        {
            if (Stage != RegionTradeStage.OrchardBuyModal || LotPurchased || Time.frameCount == _lastActionFrame) return;
            _lastActionFrame = Time.frameCount;
            LotPurchased = true;
            Stage = RegionTradeStage.DriveToPacking;
            _buyModal.SetActive(false);
            Truck.IsPaused = false; Truck.SetCargoStage(CargoStage.LoadedDurian);
            World.SetActiveTargetLandmark(MapLandmark.PackingPlant);
            Time.timeScale = 1f;
            Audio?.Play(PortSfx.Checkpoint, 0.9f);
            UpdateGpsNow();
        }

        public void ToggleNegotiate(ContractId buyer)
        {
            if (buyer == ContractId.A)
                SelectedTermsA = SelectedTermsA == DealTerms.Base ? DealTerms.A_CashNowMinus15 : DealTerms.Base;
            else
                SelectedTermsB = SelectedTermsB == DealTerms.Base ? DealTerms.B_ExpressPlus4 : DealTerms.Base;
            Audio?.Play(PortSfx.Switch, 0.7f);
            RefreshPackModal();
        }

        public void SignCustomer(ContractId buyer)
        {
            if (Stage != RegionTradeStage.PackingNegotiateModal || !PackingDone || Signed || !CurrentMarket.Accepts(buyer, SelectedGrade)) return;
            Signed = true;
            SignedBuyer = buyer;
            SignedTerms = buyer == ContractId.A ? SelectedTermsA : SelectedTermsB;
            DeliveryElapsedSeconds = 0.0; // Delivery timer starts strictly UPON SIGNING!
            Stage = RegionTradeStage.DriveToCustomer;
            _packModal.SetActive(false);
            Truck.IsPaused = false; Truck.SetCargoStage(CargoStage.QuarantineSealed);
            World.SetPackingOpen(true);
            World.SetActiveTargetLandmark(SignedDestination);
            Time.timeScale = 1f;
            Audio?.Play(PortSfx.Checkpoint, 0.95f);
            UpdateGpsNow();
        }

        void StartDelivery(MapLandmark dest)
        {
            Stage = RegionTradeStage.Delivering;
            Truck.SetCargoStage(CargoStage.Delivered); Truck.IsPaused = true; Truck.TouchState.ClearAll();
            World.SetActiveTargetLandmark(MapLandmark.None);
            if (dest == MapLandmark.LandBorderB) World.SetBorderOpen(true);

            bool late = DeliveryElapsedSeconds > ActiveDeadlineSeconds;
            LastBreakdown = PortTripR6Economy.EvaluateOffer(CurrentMarket, SignedBuyer, SelectedGrade, SignedTerms, late);
            LastADeferred30 = PortTripR6Economy.EvaluateOffer(CurrentMarket, ContractId.A, SelectedGrade, DealTerms.Base, late, PaymentScenario.OnTimeDay30);
            LastADeferred60 = PortTripR6Economy.EvaluateOffer(CurrentMarket, ContractId.A, SelectedGrade, DealTerms.Base, late, PaymentScenario.LateDay60);

            if (!_deliverySaved)
            {
                _deliverySaved = true;
                var rec = new TripComparison
                {
                    ChosenContract = SignedBuyer,
                    ActiveScenario = CurrentMarket.ADeferredScenario,
                    DrivingLate = late,
                    ElapsedSeconds = DeliveryElapsedSeconds,
                    DeadlineSeconds = ActiveDeadlineSeconds,
                    CollisionCount = CollisionCount,
                    A_Day30 = ToOutcome(LastADeferred30),
                    A_Day60 = ToOutcome(LastADeferred60),
                    B_Day0 = ToOutcome(PortTripR6Economy.EvaluateOffer(CurrentMarket, ContractId.B, SelectedGrade, SignedBuyer == ContractId.B ? SignedTerms : DealTerms.Base, late))
                };
                LastSessionCode = PortTripHistoryService.SaveNew(rec, PortTripLoc.Current);
            }

            Audio?.Play(PortSfx.Deliver, 0.95f);
            CamCtrl.PanoramaTarget = dest; CamCtrl.PanoramaMode = true;
            _hudOverlay.SetActive(false);
            _deliverText.text = PortTripLoc.T("deliver_banner");
            _deliverBanner.SetActive(true);
            _deliverTimer = 2.2f;
        }

        static ContractOutcome ToOutcome(R6OfferBreakdown b) => new ContractOutcome
        {
            Contract = b.Buyer,
            PaymentDay = b.PaymentDay,
            SalePrice = b.PriceAfterTerms,
            LotCost = b.TotalCost,
            CapitalFeeTotal = b.CapitalFee,
            DrivingLatePenalty = b.LatePenalty,
            NetCashAtDelivery = b.NetCashDay0,
            ReceivableAtDelivery = b.ReceivableDay0,
            FinalProfit = b.FinalProfit,
            Day0 = b.Day0,
            Day30 = b.Day30,
            Day60 = b.Day60
        };

        public void FinishDeliveryToSummary()
        {
            _deliverBanner.SetActive(false); CamCtrl.PanoramaMode = false; Stage = RegionTradeStage.Completed;
            _summaryOverlay.SetActive(true);
            RenderSummary();
            SelectControl(_btnSumAgain);
        }

        public void ToggleMap()
        {
            bool open = !IsMapOpen;
            if (open) HideToast();
            _mapOverlay.SetActive(open);
            bool freeze = open || _pausedByUser || IsBuyModalOpen || IsPackModalOpen;
            Truck.IsPaused = freeze; Truck.TouchState.ClearAll();
            Time.timeScale = freeze ? 0f : 1f;
            if (open) _miniFull.SetState(World.Graph, CurrentGps, Truck.transform.position, Truck.transform.forward, MapLandmark.Orchard1, Signed ? SignedDestination : MapLandmark.None, _font, false);
        }

        public void SetPaused(bool paused)
        {
            if (paused) HideToast();
            _pausedByUser = paused;
            _pauseOverlay.SetActive(paused);
            bool freeze = paused || IsMapOpen || IsBuyModalOpen || IsPackModalOpen;
            Truck.IsPaused = freeze; Truck.TouchState.ClearAll();
            Time.timeScale = freeze ? 0f : 1f;
            if (paused) SelectControl(_btnResume);
        }

        public void OpenConfirmQuit()
        {
            _focusBeforeConfirm = EventSystem.current?.currentSelectedGameObject;
            _confirmTitle.text = PortTripLoc.T("confirm_quit_title");
            _confirmAction = () => { PlayerPrefs.Save(); Application.Quit(); };
            _confirmOverlay.SetActive(true);
            SelectControl(_btnConfirmCancel);
        }

        public void CloseConfirm()
        {
            _confirmAction = null; _confirmOverlay.SetActive(false);
            if (_focusBeforeConfirm != null && _focusBeforeConfirm.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(_focusBeforeConfirm);
        }

        public void OpenHistory()
        {
            _historyOverlay.SetActive(true); PopulateHistory(); SelectControl(_btnHistBack);
        }

        void PopulateHistory()
        {
            for (int i = _histContent.childCount - 1; i >= 0; i--) Destroy(_histContent.GetChild(i).gameObject);
            var list = PortTripHistoryService.Load();
            _histEmpty.gameObject.SetActive(list.Count == 0);
            foreach (var rec in list)
            {
                var row = PortTripUiTheme.Card(_histContent, $"Row_{rec.SessionCode}", PortTripUiTheme.CreamPaper, PortTripUiTheme.BorderSoft, 1.5f);
                row.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 44);
                string txt = $"{rec.SessionCode}  |  {rec.Contract}  |  {rec.ElapsedSeconds:0.0}s  |  {rec.FinalProfit}";
                PortTripUiTheme.Stretch(PortTripUiTheme.Label(row.transform, _font, txt, 14.5f, FontStyles.Normal, PortTripUiTheme.Ink, TextAlignmentOptions.MidlineLeft, false).gameObject, 12f);
            }
        }

        public void SetLanguage(LangCode lang)
        {
            PortTripLoc.Current = lang;
            RefreshAllStrings();
            World?.RefreshSignLabels();
            if (!string.IsNullOrEmpty(_toastKey) && _toastObj.activeSelf)
                _toastText.text = PortTripLoc.T(_toastKey);
            if (IsBuyModalOpen) RefreshBuyModal();
            if (IsPackModalOpen) RefreshPackModal();
            if (IsSummaryOpen) RenderSummary();
            if (IsMapOpen) _miniFull.SetState(World.Graph, CurrentGps, Truck.transform.position, Truck.transform.forward, MapLandmark.Orchard1, Signed ? SignedDestination : MapLandmark.None, _font, false);
        }

        // ============ UI RENDERING ============

        void RefreshAllStrings()
        {
            bool isZh = PortTripLoc.Current == LangCode.ZH;
            _btnZh.GetComponent<Image>().color = isZh ? PortTripUiTheme.Emerald : PortTripUiTheme.CreamDeep;
            _btnZh.GetComponentInChildren<TextMeshProUGUI>().color = isZh ? Color.white : PortTripUiTheme.Ink;
            _btnVi.GetComponent<Image>().color = !isZh ? PortTripUiTheme.Emerald : PortTripUiTheme.CreamDeep;
            _btnVi.GetComponentInChildren<TextMeshProUGUI>().color = !isZh ? Color.white : PortTripUiTheme.Ink;
            PortTripUiTheme.SetBtnText(_btnFs, PortTripLoc.T(PortTripWindowManager.IsFullscreen ? "btn_windowed" : "btn_fullscreen"));

            _startTitle.text = PortTripLoc.T("r6_title");
            _startSub.text = PortTripLoc.T("r6_choose_source_title");
            _startUnit.text = isZh ? "单位：百万 | 包装运输费 50（一次） | 签单后才开始计时" : "Triệu VND | Đóng gói & VC chung: 50 (1 lần) | Ký xong mới tính giờ";
            if (_sourcesHeader != null) _sourcesHeader.text = PortTripLoc.T("r6_sources_header");
            _startName.text = PortTripLoc.T("student_name_line");
            _startId.text = PortTripLoc.T("student_id_line");
            _sumStudentLine.text = PortTripLoc.T("student_summary_line");

            PortTripUiTheme.SetBtnText(_btnNewMarket, PortTripLoc.T("r6_btn_new_market"));
            PortTripUiTheme.SetBtnText(_btnStartHist, PortTripLoc.T("btn_history"));
            PortTripUiTheme.SetBtnText(_btnStartExit, PortTripLoc.T("btn_exit"));

            PortTripUiTheme.SetBtnText(_btnHudMap, PortTripLoc.T("btn_map"));
            PortTripUiTheme.SetBtnText(_btnHudUnstuck, PortTripLoc.T("btn_unstuck"));
            PortTripUiTheme.SetBtnText(_btnHudTouch, PortTripLoc.T("btn_touch"));
            PortTripUiTheme.SetBtnText(_btnHudPause, PortTripLoc.T("btn_pause"));
            if (_btnReopenZone != null) PortTripUiTheme.SetBtnText(_btnReopenZone, PortTripLoc.T("r6_btn_reopen_zone"));
            if (_btnBuyClose != null) PortTripUiTheme.SetBtnText(_btnBuyClose, PortTripLoc.T("btn_close"));
            if (_touchGroup != null)
                foreach (var tmp in _touchGroup.GetComponentsInChildren<TextMeshProUGUI>(true))
                    tmp.text = PortTripLoc.T(tmp.gameObject.name);

            _mapTitle.text = PortTripLoc.T("map_title");
            _mapLegend.text = PortTripLoc.T("r6_map_legend");
            PortTripUiTheme.SetBtnText(_btnMapClose, PortTripLoc.T("btn_close"));

            _pauseTitle.text = PortTripLoc.T("pause_title");
            PortTripUiTheme.SetBtnText(_btnResume, PortTripLoc.T("btn_resume"));
            PortTripUiTheme.SetBtnText(_btnPauseSelect, PortTripLoc.T("btn_to_select"));
            PortTripUiTheme.SetBtnText(_btnPauseExit, PortTripLoc.T("btn_exit"));
            PortTripUiTheme.SetBtnText(_btnConfirmCancel, PortTripLoc.T("btn_cancel"));
            PortTripUiTheme.SetBtnText(_btnConfirmYes, PortTripLoc.T("btn_confirm"));
            _histTitle.text = PortTripLoc.T("hist_title"); _histEmpty.text = PortTripLoc.T("hist_empty");
            PortTripUiTheme.SetBtnText(_btnHistClear, PortTripLoc.T("hist_clear"));
            PortTripUiTheme.SetBtnText(_btnHistBack, PortTripLoc.T("btn_back"));
            PortTripUiTheme.SetBtnText(_btnSumAgain, PortTripLoc.T("r6_btn_replay_same_mkt"));
            PortTripUiTheme.SetBtnText(_btnSumNewMkt, PortTripLoc.T("r6_btn_new_market"));
            PortTripUiTheme.SetBtnText(_btnSumHist, PortTripLoc.T("btn_history"));
            PortTripUiTheme.SetBtnText(_btnSumExit, PortTripLoc.T("btn_exit"));

            RefreshStartCards();
            UpdateGpsNow();
        }

        string DemandText(BuyerDemand d) => d switch
        {
            BuyerDemand.StandardOnly => PortTripLoc.T("r6_dem_std"),
            BuyerDemand.PremiumOnly => PortTripLoc.T("r6_dem_prem"),
            _ => PortTripLoc.T("r6_dem_both")
        };

        void RefreshStartCards()
        {
            if (CurrentMarket == null) return;
            bool isVi = PortTripLoc.Current == LangCode.VI;
            string aStd = CurrentMarket.Accepts(ContractId.A, DurianGrade.Standard) ? "<b>980</b>" : $"<color=#A33>({PortTripLoc.T("r6_reject_need_prem")})</color>";
            string aPrem = CurrentMarket.Accepts(ContractId.A, DurianGrade.Premium) ? "<b>1015</b>" : $"<color=#A33>({PortTripLoc.T("r6_reject_need_std")})</color>";
            string bStd = CurrentMarket.Accepts(ContractId.B, DurianGrade.Standard) ? "<b>970</b>" : $"<color=#A33>({PortTripLoc.T("r6_reject_need_prem")})</color>";
            string bPrem = CurrentMarket.Accepts(ContractId.B, DurianGrade.Premium) ? "<b>995</b>" : $"<color=#A33>({PortTripLoc.T("r6_reject_need_std")})</color>";

            _refQuoteA.text = isVi
                ? $"<b>Khách A · Cảng biển</b>\nNhu cầu: <b>{DemandText(CurrentMarket.DemandA)}</b>\nTiêu chuẩn (820 + 50): {aStd}\nHàng tuyển (850 + 50): {aPrem}\nGốc: Thu sau 30/60 ngày (phí vốn 10 / 30 ngày)\nThương lượng: −15 thu ngay Ngày 0"
                : $"<b>客户 A · 海港码头</b>\n随机需求：<b>{DemandText(CurrentMarket.DemandA)}</b>\n标准果 (820 + 50)：{aStd}\n精选果 (850 + 50)：{aPrem}\n原条款：第30/60天回款（资金费 10/30天）\n议价：折让15，第0天立即回款";

            _refQuoteB.text = isVi
                ? $"<b>Khách B · Cửa khẩu đường bộ</b>\nNhu cầu: <b>{DemandText(CurrentMarket.DemandB)}</b>\nTiêu chuẩn (820 + 50): {bStd}\nHàng tuyển (850 + 50): {bPrem}\nGốc: Thu ngay Ngày 0 (hạn 45 giây sau ký)\nThương lượng: giao sớm 22 giây (+4 / trễ −5)"
                : $"<b>客户 B · 陆路口岸</b>\n随机需求：<b>{DemandText(CurrentMarket.DemandB)}</b>\n标准果 (820 + 50)：{bStd}\n精选果 (850 + 50)：{bPrem}\n原条款：第0天立即回款（签后45秒）\n议价：22秒早交（准时+4 / 超时−5）";

            // Live acceptance badges on orchard source buttons (NEVER implies A maps to Orchard 1!)
            string BuyersFor(DurianGrade g)
            {
                bool a = CurrentMarket.Accepts(ContractId.A, g);
                bool b = CurrentMarket.Accepts(ContractId.B, g);
                if (a && b) return isVi ? "Nhận: A, B" : "可售: A, B";
                if (a) return isVi ? "Nhận: A" : "可售: A";
                if (b) return isVi ? "Nhận: B" : "可售: B";
                return isVi ? "[!] Không ai nhận" : "[!] 无人收购";
            }
            PortTripUiTheme.SetBtnText(_btnSrc1, $"{PortTripLoc.T("r6_src_orch1")}  [{BuyersFor(DurianGrade.Standard)}]");
            PortTripUiTheme.SetBtnText(_btnSrc2, $"{PortTripLoc.T("r6_src_orch2")}  [{BuyersFor(DurianGrade.Premium)}]");
        }

        void RefreshBuyModal()
        {
            bool isVi = PortTripLoc.Current == LangCode.VI;
            string gName = SelectedGrade == DurianGrade.Premium ? (isVi ? "Hàng tuyển (850)" : "精选果 (850)") : (isVi ? "Tiêu chuẩn (820)" : "标准果 (820)");
            bool anyOk = CurrentMarket.AnyBuyerAccepts(SelectedGrade);
            _buyTitle.text = PortTripLoc.T("r6_buy_lot_title");
            _buyBody.text = (isVi ? $"Lô tại vườn: <b>{gName}</b> · Phí đóng gói & VC chung: <b>50</b>\n" : $"果园批次：<b>{gName}</b> · 包装运输费：<b>50</b>\n")
                          + (anyOk ? (isVi ? "Có khách phù hợp đang chờ sau trạm Đóng gói!" : "已有匹配客户在分拣厂等待签约！") : $"<color=#B42318>{PortTripLoc.T("r6_no_buyer_warn")}</color>");
            PortTripUiTheme.SetBtnText(_btnBuyYes, PortTripLoc.T("r6_btn_buy_lot"));
            PortTripUiTheme.SetBtnText(_btnBuySwitch, PortTripLoc.T("r6_btn_switch_other_orch"));
            _btnBuyYes.interactable = anyOk;
        }

        void RefreshPackModal()
        {
            bool isVi = PortTripLoc.Current == LangCode.VI;
            _packTitle.text = PortTripLoc.T("r6_pack_title");
            _packSub.text = PortTripLoc.T("r6_neg_title");

            bool accA = CurrentMarket.Accepts(ContractId.A, SelectedGrade);
            if (!accA)
            {
                _packCardA.text = $"<b>A · Cảng biển</b>\n\n<color=#B42318>{PortTripLoc.T(PortTripR6Economy.GetRejectReasonKey(CurrentMarket, ContractId.A, SelectedGrade))}</color>";
                _btnNegA.gameObject.SetActive(false); _btnSignA.gameObject.SetActive(false);
            }
            else
            {
                _btnNegA.gameObject.SetActive(true); _btnSignA.gameObject.SetActive(true);
                var p30 = PortTripR6Economy.EvaluateOffer(CurrentMarket, ContractId.A, SelectedGrade, SelectedTermsA, false, PaymentScenario.OnTimeDay30);
                var p60 = PortTripR6Economy.EvaluateOffer(CurrentMarket, ContractId.A, SelectedGrade, SelectedTermsA, false, PaymentScenario.LateDay60);
                _packCardA.text = SelectedTermsA == DealTerms.A_CashNowMinus15
                    ? $"<b>A · Cảng biển (Thu ngay Ngày 0)</b>\nGiá sau −15: <b>{p30.PriceAfterTerms}</b> | Vốn + Đóng gói: {p30.TotalCost}\nPhí vốn: <b>0</b> | Lãi ròng: <b>{p30.FinalProfit}</b>\nHạn giao sau ký: <b>{p30.DeadlineSeconds:0} giây</b>"
                    : $"<b>A · Cảng biển (Trả chậm gốc)</b>\nGiá gốc: <b>{p30.PriceAfterTerms}</b> | Vốn + Đóng gói: {p30.TotalCost}\nLãi Ngày 30 (−10): <b>{p30.FinalProfit}</b> | Ngày 60 (−20): <b>{p60.FinalProfit}</b>\nHạn giao sau ký: <b>{p30.DeadlineSeconds:0} giây</b>";
                PortTripUiTheme.SetBtnText(_btnNegA, SelectedTermsA == DealTerms.Base ? PortTripLoc.T("r6_btn_neg_a_cash") : PortTripLoc.T("r6_btn_keep_base"));
                PortTripUiTheme.SetBtnText(_btnSignA, PortTripLoc.T("r6_btn_sign_a_port"));
            }

            bool accB = CurrentMarket.Accepts(ContractId.B, SelectedGrade);
            if (!accB)
            {
                _packCardB.text = $"<b>B · Cửa khẩu</b>\n\n<color=#B42318>{PortTripLoc.T(PortTripR6Economy.GetRejectReasonKey(CurrentMarket, ContractId.B, SelectedGrade))}</color>";
                _btnNegB.gameObject.SetActive(false); _btnSignB.gameObject.SetActive(false);
            }
            else
            {
                _btnNegB.gameObject.SetActive(true); _btnSignB.gameObject.SetActive(true);
                var ok = PortTripR6Economy.EvaluateOffer(CurrentMarket, ContractId.B, SelectedGrade, SelectedTermsB, false);
                var lt = PortTripR6Economy.EvaluateOffer(CurrentMarket, ContractId.B, SelectedGrade, SelectedTermsB, true);
                _packCardB.text = SelectedTermsB == DealTerms.B_ExpressPlus4
                    ? $"<b>B · Cửa khẩu (Giao sớm 22 giây)</b>\nGiá đúng hạn: <b>{ok.PriceAfterTerms}</b> | Vốn + Đóng gói: {ok.TotalCost}\nĐúng hạn: <b>{ok.FinalProfit}</b> | Trễ mất +4 & −5: <b>{lt.FinalProfit}</b>"
                    : $"<b>B · Cửa khẩu (Điều khoản gốc)</b>\nGiá gốc: <b>{ok.PriceAfterTerms}</b> | Vốn + Đóng gói: {ok.TotalCost}\nĐúng hạn: <b>{ok.FinalProfit}</b> | Trễ (−5): <b>{lt.FinalProfit}</b>\nHạn giao sau ký: <b>{ok.DeadlineSeconds:0} giây</b>";
                PortTripUiTheme.SetBtnText(_btnNegB, SelectedTermsB == DealTerms.Base ? PortTripLoc.T("r6_btn_neg_b_exp") : PortTripLoc.T("r6_btn_keep_base"));
                PortTripUiTheme.SetBtnText(_btnSignB, PortTripLoc.T("r6_btn_sign_b_border"));
            }
            PortTripUiTheme.SetBtnText(_btnPackReturn, PortTripLoc.T("r6_btn_return_hq"));
        }

        void RenderSummary()
        {
            bool isVi = PortTripLoc.Current == LangCode.VI;
            var b = LastBreakdown;
            _sumTitle.text = isVi ? "Tổng kết chuyến buôn r6" : "r6 跨区贸易结算";
            _sumSession.text = PortTripLoc.F("sum_session", string.IsNullOrEmpty(LastSessionCode) ? "-" : LastSessionCode);
            string buyerTxt = b.Buyer == ContractId.A ? (isVi ? "Khách A · Cảng biển" : "客户A·海港") : (isVi ? "Khách B · Cửa khẩu" : "客户B·口岸");
            _sumScore.text = $"{(isVi ? "Lãi ròng" : "净利")}: <b>{b.FinalProfit}</b> · {buyerTxt}";
            _sumDriveBadge.color = b.DrivingLate ? PortTripUiTheme.Crimson : PortTripUiTheme.Emerald;
            _sumDriveBadge.text = b.DrivingLate
                ? PortTripLoc.F("sum_drive_late", DeliveryElapsedSeconds, b.DeadlineSeconds)
                : PortTripLoc.F("sum_drive_ok", DeliveryElapsedSeconds, b.DeadlineSeconds);

            _sumBodyM.text = isVi
                ? "Hạng hàng\nGiá mua tại vườn\nĐóng gói & VC chung\nGiá bán sau đàm phán\nTiền mặt Ngày 0\nKhoản phải thu Ngày 0\nPhí vốn (ngày thu)\nPhạt trễ (1 lần)\n<b>Lãi cuối</b>"
                : "榴莲等级\n果园采购价\n包装运输费\n成交价\n第0天净现金\n第0天应收\n资金费\n超时罚款\n<b>最终净利</b>";
            string gTxt = b.Grade == DurianGrade.Premium ? (isVi ? "Hàng tuyển" : "精选果") : (isVi ? "Tiêu chuẩn" : "标准果");
            string capTxt = b.CapitalFee > 0 ? $"−{b.CapitalFee}" : "0";
            string lateTxt = b.LatePenalty > 0 ? $"−{b.LatePenalty}" : "0";
            string termsTxt = b.Terms switch
            {
                DealTerms.A_CashNowMinus15 => isVi ? "Giảm 15 thu ngay Ngày 0" : "折让15第0天回款",
                DealTerms.B_ExpressPlus4 => isVi ? "Cam kết giao sớm 22 giây (+4)" : "22秒早交(+4)",
                _ => isVi ? "Điều khoản gốc" : "原报价条款"
            };
            _sumBodyCol1.text = $"{gTxt}\n−{b.BuyCost}\n−{b.PackingTransportFee}\n{b.PriceAfterTerms}\n{b.NetCashDay0:+#;−#;0}\n{b.ReceivableDay0}\n{capTxt}\n{lateTxt}\n<b>{b.FinalProfit}</b>";
            _sumBodyCol2.text = isVi ? $"Kỳ hạn\nNgày {b.PaymentDay}" : $"回款日\n第{b.PaymentDay}天";
            _sumAcctNote.text = isVi
                ? $"Chi phí chung 50 tính đúng 1 lần (miễn phí kiểm dịch). Va chạm: {CollisionCount} lần (không phạt tiền)."
                : $"包装运输费50计一次（查验免费）。碰撞 {CollisionCount} 次（不额外扣钱）。";
            _sumReason.text = isVi
                ? $"Hợp đồng đã ký: {buyerTxt} · Điều khoản: {termsTxt} · Giá gốc {b.QuotedBasePrice} → Thực tế {b.PriceAfterTerms} · Hạn {b.DeadlineSeconds:0} giây tính từ lúc ký."
                : $"已签合同：{buyerTxt} · 条款：{termsTxt} · 原价 {b.QuotedBasePrice} → 成交 {b.PriceAfterTerms} · 签后限时 {b.DeadlineSeconds:0} 秒。";

            bool plotA = CurrentMarket.Accepts(ContractId.A, b.Grade);
            bool plotB = CurrentMarket.Accepts(ContractId.B, b.Grade);
            var outA30 = plotA ? ToOutcome(PortTripR6Economy.EvaluateOffer(CurrentMarket, ContractId.A, b.Grade, b.Buyer == ContractId.A ? b.Terms : DealTerms.Base, b.DrivingLate, PaymentScenario.OnTimeDay30)) : default;
            var outA60 = plotA ? ToOutcome(PortTripR6Economy.EvaluateOffer(CurrentMarket, ContractId.A, b.Grade, b.Buyer == ContractId.A ? b.Terms : DealTerms.Base, b.DrivingLate, PaymentScenario.LateDay60)) : default;
            var outB = plotB ? ToOutcome(PortTripR6Economy.EvaluateOffer(CurrentMarket, ContractId.B, b.Grade, b.Buyer == ContractId.B ? b.Terms : DealTerms.Base, b.DrivingLate)) : default;
            var cmp = new TripComparison
            {
                ChosenContract = b.Buyer,
                ActiveScenario = CurrentMarket.ADeferredScenario,
                DrivingLate = b.DrivingLate,
                A_Day30 = outA30,
                A_Day60 = outA60,
                B_Day0 = outB
            };
            bool aIsCashNow = plotA && b.Buyer == ContractId.A && b.Terms == DealTerms.A_CashNowMinus15;
            _cashChart.SetData(cmp, _font, showA30: plotA && (aIsCashNow || b.PaymentDay == 30 || b.Buyer == ContractId.B), showA60: plotA && !aIsCashNow, showB: plotB);
        }

        static string LandmarkLabel(MapLandmark lm) => lm switch
        {
            MapLandmark.CompanyHQ => PortTripLoc.T("r6_lm_hq"),
            MapLandmark.Orchard1 => PortTripLoc.T("r6_lm_orch1"),
            MapLandmark.Orchard2 => PortTripLoc.T("r6_lm_orch2"),
            MapLandmark.PackingPlant => PortTripLoc.T("r6_lm_pack"),
            MapLandmark.SeaportA => PortTripLoc.T("r6_lm_port"),
            MapLandmark.LandBorderB => PortTripLoc.T("r6_lm_border"),
            _ => ""
        };

        public void UpdateGpsNow()
        {
            var target = ActiveTargetLandmark;
            if (target == MapLandmark.None || Truck == null) return;
            string tid = PortTripRoadGraph.NodeIdForLandmark(target);
            CurrentGps = World.Graph.ComputeGuidance(Truck.transform.position.x, Truck.transform.position.z, Truck.transform.forward.x, Truck.transform.forward.z, tid);
            World.UpdateGpsPathVisuals(CurrentGps, Truck.transform.position);
            if (_miniCompact != null) _miniCompact.SetState(World.Graph, CurrentGps, Truck.transform.position, Truck.transform.forward, MapLandmark.Orchard1, Signed ? SignedDestination : MapLandmark.None, _font, true);
            if (IsMapOpen && _miniFull != null) _miniFull.SetState(World.Graph, CurrentGps, Truck.transform.position, Truck.transform.forward, MapLandmark.Orchard1, Signed ? SignedDestination : MapLandmark.None, _font, false);

            if (_hudGps != null)
            {
                string lmName = LandmarkLabel(target);
                _hudGps.text = CurrentGps.NextTurn switch
                {
                    TurnDirection.TurnLeft => PortTripLoc.F("gps_left", CurrentGps.DistanceToTurnMeters),
                    TurnDirection.TurnRight => PortTripLoc.F("gps_right", CurrentGps.DistanceToTurnMeters),
                    TurnDirection.UTurn => PortTripLoc.T("gps_uturn"),
                    TurnDirection.Arrive => PortTripLoc.F("gps_arrive", lmName),
                    _ => PortTripLoc.F("gps_straight", CurrentGps.TotalRoadDistanceMeters)
                };
                _hudStep.text = $"{lmName} · {CurrentGps.TotalRoadDistanceMeters:0}m";
            }
        }

        void Update()
        {
            if (_toastTimer > 0f) { _toastTimer -= Time.unscaledDeltaTime; if (_toastTimer <= 0f) _toastObj.SetActive(false); }
            if (IsDeliverBannerOpen) { _deliverTimer -= Time.unscaledDeltaTime; if (_deliverTimer <= 0f) FinishDeliveryToSummary(); }

            if (!IsStartOpen && !IsSummaryOpen && !IsDeliverBannerOpen && Time.timeScale > 0f)
            {
                if (Signed) DeliveryElapsedSeconds += Time.deltaTime;
                _gpsTimer -= Time.deltaTime;
                if (_gpsTimer <= 0f) { _gpsTimer = 0.14f; UpdateGpsNow(); }
                if (_hudTimer != null)
                    _hudTimer.text = Signed
                        ? $"{DeliveryElapsedSeconds:0.0}s / {ActiveDeadlineSeconds:0}s"
                        : (PortTripLoc.Current == LangCode.VI ? "Chưa tính giờ" : "未开始计时");
                if (_hudSpeed != null) _hudSpeed.text = $"{Truck.CurrentSpeed * 3.6f:0} km/h";

                // Stop-to-Open zone check (Decision 9): truck must STOP inside active pad to auto-open (NO auto-trigger while speeding past!)
                if (_insideLandmark != MapLandmark.None && _insideLandmark == ActiveTargetLandmark && _insideLandmark != _dismissedLandmark)
                {
                    if (Truck.CurrentSpeed <= StopSpeedThreshold)
                    {
                        _stopDwell += Time.deltaTime;
                        if (_stopDwell >= StopDwellRequired)
                        {
                            _stopDwell = 0f;
                            OpenActiveZoneModalNow(_insideLandmark);
                        }
                    }
                    else
                    {
                        _stopDwell = 0f;
                    }
                }
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.f11Key.wasPressedThisFrame) { PortTripWindowManager.ToggleFullscreen(); RefreshAllStrings(); }
                else if (kb.tabKey.wasPressedThisFrame) CycleFocus(kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed ? -1 : 1);
                else if (kb.eKey.wasPressedThisFrame && !IsStartOpen && !IsSummaryOpen && !IsBuyModalOpen && !IsPackModalOpen && !IsPauseOpen && !IsMapOpen) TryReopenZoneModal();
                else if (kb.mKey.wasPressedThisFrame && !IsStartOpen && !IsSummaryOpen && !IsBuyModalOpen && !IsPackModalOpen && !IsPauseOpen && !IsConfirmOpen) ToggleMap();
                else if (kb.escapeKey.wasPressedThisFrame)
                {
                    if (IsConfirmOpen) CloseConfirm();
                    else if (IsHistoryOpen) _historyOverlay.SetActive(false);
                    else if (IsBuyModalOpen || IsPackModalOpen) DismissActiveZoneModal();
                    else if (IsMapOpen) ToggleMap();
                    else if (IsPauseOpen) SetPaused(false);
                    else if (!IsStartOpen && !IsSummaryOpen) SetPaused(true);
                }
                else if (kb.rKey.wasPressedThisFrame && !IsStartOpen && !IsPauseOpen && !IsMapOpen && !IsBuyModalOpen && !IsPackModalOpen) Truck.UnstuckToNearestRoad();
                else if (IsDeliverBannerOpen && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) FinishDeliveryToSummary();
            }
            UpdateFocusRing();
        }

        void CycleFocus(int dir)
        {
            Transform scope = IsConfirmOpen ? _confirmOverlay.transform : IsHistoryOpen ? _historyOverlay.transform : IsPauseOpen ? _pauseOverlay.transform : IsMapOpen ? _mapOverlay.transform : IsPackModalOpen ? _packModal.transform : IsBuyModalOpen ? _buyModal.transform : IsSummaryOpen ? _summaryOverlay.transform : _startOverlay.transform;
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

        void ShowToastKey(string key, Color col, float dur)
        {
            _toastKey = key; _toastText.text = PortTripLoc.T(key);
            _toastObj.GetComponent<Image>().color = col; _toastObj.SetActive(true); _toastTimer = dur;
        }

        static void SelectControl(Selectable s) { if (s != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(s.gameObject); }
        void OnApplicationFocus(bool hasFocus) { if (!hasFocus && Truck != null) { Truck.TouchState.ClearAll(); if (!_noFocusPauseFlag && !IsStartOpen && !IsSummaryOpen && !IsPauseOpen && !IsMapOpen) SetPaused(true); } }
    }
}
