using System;
using System.Globalization;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Game.UI.Localization;

namespace Game.UI
{
    // Diorama 6 chặng liền mạch (290 px, khớp tọa độ diorama_bg.jpg 1600x290),
    // nằm trên sub-Canvas riêng (0 GC alloc mỗi frame, tôn trọng ReducedMotion, khớp 1-1 Core state).
    public sealed class YardStripView : MonoBehaviour
    {
        public const int MaxTruckPool = 9;
        public const int WorkerPoolSize = 2;
        public const int CratePoolSize = 7;
        public const int BridgeTruckPoolSize = 4;
        public const int ShipBoxPoolSize = 6; // max 2 layers x 3 cols to preserve bridge clearance
        public const int StageCount = 6;

        static readonly string[] RequiredArtNames =
        {
            "diorama_bg", "start_hero_bg",
            "truck_road", "truck_sea", "worker_carry", "cargo_ship", "container_sea_box",
            "factory_base", "factory_expanded", "cold_storage", "scanner_arch",
            "border_gate", "barrier_arm", "crate_linked", "crate_spot",
            "icon_coin", "icon_hourglass", "icon_warning", "icon_durian", "icon_lock"
        };

        // Cached sprites
        Sprite _sprBg, _sprTruckRoad, _sprWorker, _sprShip, _sprSeaBox;
        Sprite _sprFactoryBase, _sprFactoryExp, _sprCold, _sprScanner;
        Sprite _sprGate, _sprBarrier, _sprCrateLinked, _sprCrateSpot;
        Sprite _sprCoin, _sprHourglass, _sprWarn, _sprLock;

        RectTransform _rootRt;
        RectTransform _sceneRt;
        Canvas _subCanvas;

        // Bottom 6-zone navigation/label strip (seamless, no hard vertical box walls in diorama!)
        readonly Image[] _zoneBgs = new Image[StageCount];
        readonly Image[] _zoneUnderlines = new Image[StageCount];
        readonly TextMeshProUGUI[] _stageLabels = new TextMeshProUGUI[StageCount];

        // Top-right container counter badge
        TextMeshProUGUI _yardCountBadge;

        // Zone 1 (0..16%): Orchard & Sourcing
        readonly Image[] _orchardCrates = new Image[CratePoolSize];
        readonly RectTransform[] _workers = new RectTransform[WorkerPoolSize];
        readonly Image[] _workerImgs = new Image[WorkerPoolSize];
        readonly Image[] _workerCrates = new Image[WorkerPoolSize];
        readonly float[] _workerPhase = { 0f, 2.1f };
        TextMeshProUGUI _s1MixTag;
        Image _s1Warn;

        // Zone 2 (16..34%): Packing Plant & Cold Storage
        Image _factoryImg, _coldImg, _coldMist, _coldLock, _overloadLamp, _s2Warn;
        TextMeshProUGUI _factoryBadgeTxt, _coldBadgeTxt;

        // Zone 3 (34..46%): Inspection Scanner
        RectTransform _scannerRt;
        Image _scannerConnector;
        TextMeshProUGUI _scannerModeTxt, _scannerRiskTxt;
        float _scannerSlideCurrent, _scannerSlideTarget;

        // Zone 4 (46..73%): Road Bridge (top) & River Cargo Ship (bottom)
        readonly RectTransform[] _bridgeTrucks = new RectTransform[BridgeTruckPoolSize];
        readonly Image[] _bridgeTruckImgs = new Image[BridgeTruckPoolSize];
        readonly Vector2[] _bridgeTruckRest = new Vector2[BridgeTruckPoolSize];
        GameObject _bridgeCountPill;
        TextMeshProUGUI _bridgeCountTxt, _roadPctTxt;

        RectTransform _shipRt;
        Image _shipImg;
        Vector2 _shipBasePos;
        readonly Image[] _shipBoxes = new Image[ShipBoxPoolSize];
        GameObject _shipCountPill;
        TextMeshProUGUI _shipCountTxt, _seaPctTxt;
        Image _s4Warn;

        // Zone 5 (73..88%): Border Customs Gate + Barrier
        RectTransform _barrierRt;
        Image _gateLamp, _s5Warn;
        TextMeshProUGUI _gateWaitTxt;
        readonly Image[] _jamCones = new Image[2];

        // Zone 6 (88..100%): Payment & Cash Flow
        Image _payCoin, _payHourglass, _payLock;
        Image _payBarNow, _payBarDefer;
        TextMeshProUGUI _payNowTxt, _payDeferTxt, _payZeroTxt;
        Image _s6Warn;

        // Pooled floating delta tags
        const int FloatingTagPoolSize = 4;
        readonly GameObject[] _tagGos = new GameObject[FloatingTagPoolSize];
        readonly RectTransform[] _tagRts = new RectTransform[FloatingTagPoolSize];
        readonly CanvasGroup[] _tagGroups = new CanvasGroup[FloatingTagPoolSize];
        readonly Image[] _tagBgs = new Image[FloatingTagPoolSize];
        readonly TextMeshProUGUI[] _tagTxts = new TextMeshProUGUI[FloatingTagPoolSize];
        readonly float[] _tagTimers = new float[FloatingTagPoolSize];
        int _tagCursor;

        // Rain event overlay
        readonly RectTransform[] _rainStreaks = new RectTransform[10];
        bool _rainActive;

        // Dispatch overlay
        GameObject _skipOverlay;
        RectTransform _skipPillRt;
        TextMeshProUGUI _skipHintTxt;
        GameObject _destroyChip;
        TextMeshProUGUI _destroyChipTxt;
        GameObject _pnlChip;
        TextMeshProUGUI _pnlChipTxt;

        // State cache (mirrors Core snapshot 1-to-1)
        int _activeContainers;
        int _capacity = Balance.BaseCapacity;
        int _maxContainers = 5;
        float _linkedShare = 0.5f;
        float _roadShare = 0.5f;
        bool _atFarm = true;
        bool _consignment;
        bool _forcedConsign;
        bool _coldReady;
        int _coldReadyMonth;
        bool _coldPreview;
        bool _expandReady;
        int _expandReadyMonth;
        bool _expandPreview;
        bool _isRedLane;
        bool _isOverload;
        bool _farmerTrustLow;
        double _estRisk;
        int _estBorderDays = 2;
        string _activeEventKey;
        int? _highlightedStage;

        // Dispatch animation
        bool _isDispatching;
        float _dispatchTimer;
        const float DispatchDuration = 1.45f;
        int _dispatchAccepted, _dispatchRejected, _dispatchDestroyed, _dispatchMonth;
        bool _dispatchUnsettled;
        Action _onDispatchComplete;
        float _clock;

        public int ActiveTruckCount => _activeContainers;
        public int ActiveWorkerCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < WorkerPoolSize; i++)
                    if (_workers[i] != null && _workers[i].gameObject.activeSelf) c++;
                return c;
            }
        }
        public int TotalTruckPoolSize => MaxTruckPool;
        public bool IsAnimating => _isDispatching;
        public int? HighlightedStage => _highlightedStage;
        public RectTransform SkipHintPillRect => _skipPillRt;
        public RectTransform YardCountBadgeRect => _yardCountBadge != null ? _yardCountBadge.rectTransform : null;

        public bool AllSpritesLoaded
        {
            get
            {
                for (int i = 0; i < RequiredArtNames.Length; i++)
                    if (UIAssets.GetArt(RequiredArtNames[i]) == null) return false;
                return true;
            }
        }

        public void Build(Transform parent)
        {
            if (_rootRt != null) return;
            CacheSprites();

            // Sub-Canvas isolated for WebGL performance (only diorama rebuilds during animations)
            var root = UIFactory.LedgerPanel(parent, "YardStripView", UITheme.PanelBg, recessed: false, raycastTarget: false);
            _subCanvas = root.AddComponent<Canvas>();
            _subCanvas.overrideSorting = false;
            root.AddComponent<GraphicRaycaster>();
            _rootRt = root.GetComponent<RectTransform>();

            // Inner masked diorama scene (seamless panorama, zero vertical dividing walls)
            var sceneGo = new GameObject("DioramaScene", typeof(RectTransform), typeof(RectMask2D));
            sceneGo.transform.SetParent(root.transform, false);
            _sceneRt = sceneGo.GetComponent<RectTransform>();
            UIFactory.SetRect(sceneGo, Vector2.zero, Vector2.one, new Vector2(3, 28), new Vector2(-3, -3));

            var bgImg = CreateRawImage(sceneGo.transform, "DioramaBg", _sprBg, preserveAspect: false);
            UIFactory.Stretch(bgImg.gameObject);

            BuildZone1Orchard(sceneGo.transform);
            BuildZone2Packing(sceneGo.transform);
            BuildZone3Testing(sceneGo.transform);
            BuildZone4BridgeAndRiver(sceneGo.transform);
            BuildZone5Customs(sceneGo.transform);
            BuildZone6Payment(sceneGo.transform);
            BuildBottomStageBar(root.transform);
            BuildOverlays(root.transform);

            RefreshLocalization();
        }

        void CacheSprites()
        {
            _sprBg = UIAssets.GetArt("diorama_bg");
            _sprTruckRoad = UIAssets.GetArt("truck_road");
            _sprWorker = UIAssets.GetArt("worker_carry");
            _sprShip = UIAssets.GetArt("cargo_ship");
            _sprSeaBox = UIAssets.GetArt("container_sea_box");
            _sprFactoryBase = UIAssets.GetArt("factory_base");
            _sprFactoryExp = UIAssets.GetArt("factory_expanded");
            _sprCold = UIAssets.GetArt("cold_storage");
            _sprScanner = UIAssets.GetArt("scanner_arch");
            _sprGate = UIAssets.GetArt("border_gate");
            _sprBarrier = UIAssets.GetArt("barrier_arm");
            _sprCrateLinked = UIAssets.GetArt("crate_linked");
            _sprCrateSpot = UIAssets.GetArt("crate_spot");
            _sprCoin = UIAssets.GetArt("icon_coin");
            _sprHourglass = UIAssets.GetArt("icon_hourglass");
            _sprWarn = UIAssets.GetArt("icon_warning");
            _sprLock = UIAssets.GetArt("icon_lock");
        }

        // Zone 1 (0..16%): Orchard crates (EXACTLY N = Containers!) + worker when N > 0
        void BuildZone1Orchard(Transform p)
        {
            // Pyramid-like neat stack grounded on orchard earth (y=0.14..0.52)
            float[] cx = { 0.015f, 0.048f, 0.081f, 0.031f, 0.064f, 0.048f, 0.098f };
            float[] cy = { 0.14f,  0.14f,  0.14f,  0.29f,  0.29f,  0.44f,  0.29f };
            for (int i = 0; i < CratePoolSize; i++)
            {
                var img = CreateRawImage(p, $"OrchardCrate_{i}", _sprCrateLinked, true);
                UIFactory.SetRect(img.gameObject, new Vector2(cx[i], cy[i]), new Vector2(cx[i] + 0.034f, cy[i] + 0.19f), Vector2.zero, Vector2.zero);
                img.gameObject.SetActive(false);
                _orchardCrates[i] = img;
            }

            for (int i = 0; i < WorkerPoolSize; i++)
            {
                var wGo = new GameObject($"Worker_{i}", typeof(RectTransform), typeof(Image));
                wGo.transform.SetParent(p, false);
                var wImg = wGo.GetComponent<Image>();
                wImg.sprite = _sprWorker;
                wImg.preserveAspect = true;
                wImg.raycastTarget = false;
                var wRt = wImg.rectTransform;
                wRt.anchorMin = new Vector2(0.115f, 0.14f);
                wRt.anchorMax = new Vector2(0.115f, 0.14f);
                wRt.pivot = new Vector2(0.5f, 0f);
                wRt.sizeDelta = new Vector2(46f, 54f);
                wRt.anchoredPosition = new Vector2(i * 18f, 0f);
                wGo.SetActive(false);
                _workers[i] = wRt;
                _workerImgs[i] = wImg;

                var cImg = CreateRawImage(wGo.transform, "CarryCrate", _sprCrateLinked, true);
                UIFactory.SetRect(cImg.gameObject, new Vector2(0.45f, 0.36f), new Vector2(0.95f, 0.72f), Vector2.zero, Vector2.zero);
                _workerCrates[i] = cImg;
            }

            var mixPill = UIFactory.Panel(p, "S1MixPill", UITheme.PillDarkBg, true);
            UIFactory.SetRect(mixPill, new Vector2(0.01f, 0.01f), new Vector2(0.145f, 0.115f), Vector2.zero, Vector2.zero);
            _s1MixTag = UIFactory.Tmp(mixPill.transform, "", 10.5f, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.Center, false);
            _s1MixTag.enableAutoSizing = true; _s1MixTag.fontSizeMin = 8.5f; _s1MixTag.fontSizeMax = 10.5f;
            UIFactory.Stretch(_s1MixTag.gameObject);

            _s1Warn = CreateRawImage(p, "WarnS1", _sprWarn, true);
            UIFactory.SetRect(_s1Warn.gameObject, new Vector2(0.125f, 0.74f), new Vector2(0.155f, 0.90f), Vector2.zero, Vector2.zero);
            _s1Warn.gameObject.SetActive(false);
        }

        // Zone 2 (16..34%): Packing Plant & Cold Storage grounded at y=0.21
        void BuildZone2Packing(Transform p)
        {
            _factoryImg = CreateRawImage(p, "Factory", _sprFactoryBase, true);
            UIFactory.SetRect(_factoryImg.gameObject, new Vector2(0.162f, 0.15f), new Vector2(0.268f, 0.68f), Vector2.zero, Vector2.zero);

            var fPill = UIFactory.Panel(p, "FactoryBadgePill", UITheme.PillDarkBg, true);
            UIFactory.SetRect(fPill, new Vector2(0.172f, 0.02f), new Vector2(0.258f, 0.12f), Vector2.zero, Vector2.zero);
            _factoryBadgeTxt = UIFactory.Tmp(fPill.transform, "", 10.5f, FontStyles.Bold, UITheme.Cyan, TextAlignmentOptions.Center, false);
            _factoryBadgeTxt.enableAutoSizing = true; _factoryBadgeTxt.fontSizeMin = 8.5f; _factoryBadgeTxt.fontSizeMax = 10.5f;
            UIFactory.Stretch(_factoryBadgeTxt.gameObject);

            _overloadLamp = new GameObject("OverloadLamp", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _overloadLamp.transform.SetParent(p, false);
            _overloadLamp.sprite = UITheme.CircleSprite();
            _overloadLamp.color = UITheme.Amber;
            _overloadLamp.raycastTarget = false;
            UIFactory.SetRect(_overloadLamp.gameObject, new Vector2(0.215f, 0.68f), new Vector2(0.215f, 0.68f), new Vector2(-8, -8), new Vector2(8, 8));
            _overloadLamp.gameObject.SetActive(false);

            _s2Warn = CreateRawImage(p, "WarnS2", _sprWarn, true);
            UIFactory.SetRect(_s2Warn.gameObject, new Vector2(0.238f, 0.62f), new Vector2(0.265f, 0.78f), Vector2.zero, Vector2.zero);
            _s2Warn.gameObject.SetActive(false);

            _coldImg = CreateRawImage(p, "ColdStorage", _sprCold, true);
            UIFactory.SetRect(_coldImg.gameObject, new Vector2(0.268f, 0.15f), new Vector2(0.340f, 0.62f), Vector2.zero, Vector2.zero);

            _coldMist = UIFactory.Panel(p, "ColdMist", new Color(0.22f, 0.74f, 0.97f, 0.22f), true).GetComponent<Image>();
            _coldMist.raycastTarget = false;
            UIFactory.SetRect(_coldMist.gameObject, new Vector2(0.272f, 0.42f), new Vector2(0.336f, 0.68f), Vector2.zero, Vector2.zero);
            _coldMist.gameObject.SetActive(false);

            _coldLock = CreateRawImage(p, "ColdLock", _sprLock, true);
            UIFactory.SetRect(_coldLock.gameObject, new Vector2(0.292f, 0.30f), new Vector2(0.318f, 0.48f), Vector2.zero, Vector2.zero);
            _coldLock.gameObject.SetActive(false);

            var cPill = UIFactory.Panel(p, "ColdBadgePill", UITheme.PillDarkBg, true);
            UIFactory.SetRect(cPill, new Vector2(0.268f, 0.02f), new Vector2(0.340f, 0.12f), Vector2.zero, Vector2.zero);
            _coldBadgeTxt = UIFactory.Tmp(cPill.transform, "", 10f, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.Center, false);
            _coldBadgeTxt.enableAutoSizing = true; _coldBadgeTxt.fontSizeMin = 8f; _coldBadgeTxt.fontSizeMax = 10f;
            UIFactory.Stretch(_coldBadgeTxt.gameObject);
        }

        // Zone 3 (34..46%): Inspection Scanner Arch (slides left AtFarm vs right AfterPacking)
        void BuildZone3Testing(Transform p)
        {
            // Ground-level route conduit placed behind props (right after DioramaBg) so it never slices through buildings
            _scannerConnector = UIFactory.Panel(p, "ScannerConnector", new Color(UITheme.Emerald.r, UITheme.Emerald.g, UITheme.Emerald.b, 0.45f), false).GetComponent<Image>();
            _scannerConnector.sprite = UITheme.SquareSprite();
            _scannerConnector.transform.SetSiblingIndex(1);
            UIFactory.SetRect(_scannerConnector.gameObject, new Vector2(0.135f, 0.138f), new Vector2(0.36f, 0.156f), Vector2.zero, Vector2.zero);

            var scanImg = CreateRawImage(p, "ScannerArch", _sprScanner, true);
            _scannerRt = scanImg.rectTransform;
            UIFactory.SetRect(scanImg.gameObject, new Vector2(0.36f, 0.16f), new Vector2(0.44f, 0.62f), Vector2.zero, Vector2.zero);

            var mPill = UIFactory.Panel(p, "ScanModePill", UITheme.PillDarkBg, true);
            UIFactory.SetRect(mPill, new Vector2(0.348f, 0.64f), new Vector2(0.452f, 0.76f), Vector2.zero, Vector2.zero);
            _scannerModeTxt = UIFactory.Tmp(mPill.transform, "", 10.5f, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.Center, false);
            _scannerModeTxt.enableAutoSizing = true; _scannerModeTxt.fontSizeMin = 8.5f; _scannerModeTxt.fontSizeMax = 10.5f;
            UIFactory.Stretch(_scannerModeTxt.gameObject);

            var rPill = UIFactory.Panel(p, "ScanRiskPill", UITheme.PillDarkBg, true);
            UIFactory.SetRect(rPill, new Vector2(0.352f, 0.02f), new Vector2(0.448f, 0.12f), Vector2.zero, Vector2.zero);
            _scannerRiskTxt = UIFactory.Tmp(rPill.transform, "", 10f, FontStyles.Bold, UITheme.Amber, TextAlignmentOptions.Center, false);
            _scannerRiskTxt.enableAutoSizing = true; _scannerRiskTxt.fontSizeMin = 8f; _scannerRiskTxt.fontSizeMax = 10f;
            UIFactory.Stretch(_scannerRiskTxt.gameObject);
        }

        // Zone 4 (46..73%): Overpass Bridge (Road trucks grounded at y=0.566) + River Ship (Sea containers max 2 layers)
        void BuildZone4BridgeAndRiver(Transform p)
        {
            // Bridge deck top = y=0.566; up to 4 trucks cleanly spaced along x=0.470..0.716
            for (int i = 0; i < BridgeTruckPoolSize; i++)
            {
                float x0 = 0.472f + i * 0.059f;
                var tImg = CreateRawImage(p, $"BridgeTruck_{i}", _sprTruckRoad, true);
                UIFactory.SetRect(tImg.gameObject, new Vector2(x0, 0.565f), new Vector2(x0 + 0.056f, 0.775f), Vector2.zero, Vector2.zero);
                tImg.gameObject.SetActive(false);
                _bridgeTruckImgs[i] = tImg;
                _bridgeTrucks[i] = tImg.rectTransform;
                _bridgeTruckRest[i] = _bridgeTrucks[i].anchoredPosition;
            }

            _bridgeCountPill = UIFactory.Panel(p, "BridgeCountPill", UITheme.Gold, true);
            UIFactory.SetRect(_bridgeCountPill, new Vector2(0.665f, 0.72f), new Vector2(0.710f, 0.83f), Vector2.zero, Vector2.zero);
            _bridgeCountTxt = UIFactory.Tmp(_bridgeCountPill.transform, "", 10f, FontStyles.Bold, UITheme.TextDark, TextAlignmentOptions.Center, false);
            UIFactory.Stretch(_bridgeCountTxt.gameObject);
            _bridgeCountPill.SetActive(false);

            var rPctPill = UIFactory.Panel(p, "RoadPctPill", UITheme.PillDarkBg, true);
            UIFactory.SetRect(rPctPill, new Vector2(0.472f, 0.80f), new Vector2(0.558f, 0.90f), Vector2.zero, Vector2.zero);
            _roadPctTxt = UIFactory.Tmp(rPctPill.transform, "", 10f, FontStyles.Bold, UITheme.Cyan, TextAlignmentOptions.Center, false);
            _roadPctTxt.enableAutoSizing = true; _roadPctTxt.fontSizeMin = 8f; _roadPctTxt.fontSizeMax = 10f;
            UIFactory.Stretch(_roadPctTxt.gameObject);

            // Cargo ship on river (y=0.05..0.33), strictly below bridge underside y=0.503
            _shipImg = CreateRawImage(p, "CargoShip", _sprShip, true);
            _shipRt = _shipImg.rectTransform;
            UIFactory.SetRect(_shipImg.gameObject, new Vector2(0.505f, 0.045f), new Vector2(0.690f, 0.305f), Vector2.zero, Vector2.zero);
            _shipBasePos = _shipRt.anchoredPosition;

            // Max 2 layers x 3 cols of container_sea_box seated neatly on flat deck (u=0.51..1.05 inside ship)
            for (int i = 0; i < ShipBoxPoolSize; i++)
            {
                int col = i % 3;
                int row = i / 3;
                float bx = 0.24f + col * 0.16f;
                float by = 0.50f + row * 0.36f;
                var box = CreateRawImage(_shipRt, $"SeaBox_{i}", _sprSeaBox, true);
                UIFactory.SetRect(box.gameObject, new Vector2(bx, by), new Vector2(bx + 0.155f, by + 0.35f), Vector2.zero, Vector2.zero);
                box.gameObject.SetActive(false);
                _shipBoxes[i] = box;
            }

            _shipCountPill = UIFactory.Panel(p, "ShipCountPill", UITheme.Emerald, true);
            UIFactory.SetRect(_shipCountPill, new Vector2(0.655f, 0.32f), new Vector2(0.700f, 0.43f), Vector2.zero, Vector2.zero);
            _shipCountTxt = UIFactory.Tmp(_shipCountPill.transform, "", 10f, FontStyles.Bold, UITheme.TextDark, TextAlignmentOptions.Center, false);
            UIFactory.Stretch(_shipCountTxt.gameObject);
            _shipCountPill.SetActive(false);

            var sPctPill = UIFactory.Panel(p, "SeaPctPill", UITheme.PillDarkBg, true);
            UIFactory.SetRect(sPctPill, new Vector2(0.630f, 0.015f), new Vector2(0.718f, 0.115f), Vector2.zero, Vector2.zero);
            _seaPctTxt = UIFactory.Tmp(sPctPill.transform, "", 10f, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.Center, false);
            _seaPctTxt.enableAutoSizing = true; _seaPctTxt.fontSizeMin = 8f; _seaPctTxt.fontSizeMax = 10f;
            UIFactory.Stretch(_seaPctTxt.gameObject);

            _s4Warn = CreateRawImage(p, "WarnS4", _sprWarn, true);
            UIFactory.SetRect(_s4Warn.gameObject, new Vector2(0.692f, 0.78f), new Vector2(0.722f, 0.94f), Vector2.zero, Vector2.zero);
            _s4Warn.gameObject.SetActive(false);
        }

        // Zone 5 (73..88%): Border Gate grounded on right road + Barrier pivoted INSIDE left pillar (never crosses roof!)
        void BuildZone5Customs(Transform p)
        {
            var gate = CreateRawImage(p, "BorderGate", _sprGate, true);
            var gateRt = gate.rectTransform;
            UIFactory.SetRect(gate.gameObject, new Vector2(0.735f, 0.14f), new Vector2(0.875f, 0.72f), Vector2.zero, Vector2.zero);

            // Signal lamp inside gate center crossbeam recess
            _gateLamp = new GameObject("GateLamp", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _gateLamp.transform.SetParent(gateRt, false);
            _gateLamp.sprite = UITheme.CircleSprite();
            _gateLamp.color = UITheme.Emerald;
            _gateLamp.raycastTarget = false;
            UIFactory.SetRect(_gateLamp.gameObject, new Vector2(0.50f, 0.69f), new Vector2(0.50f, 0.69f), new Vector2(-8, -8), new Vector2(8, 8));

            // Barrier arm anchored strictly inside left pillar (x=0.127), pivot=(0.076, 0.518), open angle <= 38 deg
            var barImg = CreateRawImage(gateRt, "BarrierArm", _sprBarrier, true);
            _barrierRt = barImg.rectTransform;
            _barrierRt.anchorMin = new Vector2(0.127f, 0.34f);
            _barrierRt.anchorMax = new Vector2(0.127f, 0.34f);
            _barrierRt.pivot = new Vector2(0.076f, 0.518f);
            _barrierRt.sizeDelta = new Vector2(126f, 17f);
            _barrierRt.anchoredPosition = Vector2.zero;

            for (int i = 0; i < _jamCones.Length; i++)
            {
                var cone = UIFactory.Panel(gateRt, $"Cone_{i}", UITheme.Amber, true).GetComponent<Image>();
                cone.raycastTarget = false;
                float cx = 0.34f + i * 0.24f;
                UIFactory.SetRect(cone.gameObject, new Vector2(cx, 0.04f), new Vector2(cx + 0.12f, 0.16f), Vector2.zero, Vector2.zero);
                cone.gameObject.SetActive(false);
                _jamCones[i] = cone;
            }

            var wPill = UIFactory.Panel(p, "GateWaitPill", UITheme.PillDarkBg, true);
            UIFactory.SetRect(wPill, new Vector2(0.752f, 0.02f), new Vector2(0.858f, 0.12f), Vector2.zero, Vector2.zero);
            _gateWaitTxt = UIFactory.Tmp(wPill.transform, "", 10f, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.Center, false);
            _gateWaitTxt.enableAutoSizing = true; _gateWaitTxt.fontSizeMin = 8f; _gateWaitTxt.fontSizeMax = 10f;
            UIFactory.Stretch(_gateWaitTxt.gameObject);

            _s5Warn = CreateRawImage(p, "WarnS5", _sprWarn, true);
            UIFactory.SetRect(_s5Warn.gameObject, new Vector2(0.848f, 0.72f), new Vector2(0.875f, 0.88f), Vector2.zero, Vector2.zero);
            _s5Warn.gameObject.SetActive(false);
        }

        // Zone 6 (88..100%): Payment & Cash Flow split bar matching Core PaymentTerm
        void BuildZone6Payment(Transform p)
        {
            _payCoin = CreateRawImage(p, "PayCoin", _sprCoin, true);
            UIFactory.SetRect(_payCoin.gameObject, new Vector2(0.892f, 0.30f), new Vector2(0.938f, 0.66f), Vector2.zero, Vector2.zero);

            _payHourglass = CreateRawImage(p, "PayHourglass", _sprHourglass, true);
            UIFactory.SetRect(_payHourglass.gameObject, new Vector2(0.946f, 0.30f), new Vector2(0.988f, 0.66f), Vector2.zero, Vector2.zero);

            _payLock = CreateRawImage(p, "PayLock", _sprLock, true);
            UIFactory.SetRect(_payLock.gameObject, new Vector2(0.962f, 0.54f), new Vector2(0.992f, 0.72f), Vector2.zero, Vector2.zero);
            _payLock.gameObject.SetActive(false);

            // Upfront vs Deferred visual bar
            var track = UIFactory.Panel(p, "PaySplitTrack", UITheme.BgDeep, false);
            UIFactory.SetRect(track, new Vector2(0.890f, 0.17f), new Vector2(0.990f, 0.255f), Vector2.zero, Vector2.zero);
            _payBarNow = UIFactory.Panel(track.transform, "PayNowFill", UITheme.Emerald, false).GetComponent<Image>();
            _payBarNow.sprite = UITheme.SquareSprite();
            UIFactory.SetRect(_payBarNow.gameObject, new Vector2(0f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            _payBarDefer = UIFactory.Panel(track.transform, "PayDeferFill", UITheme.Amber, false).GetComponent<Image>();
            _payBarDefer.sprite = UITheme.SquareSprite();
            UIFactory.SetRect(_payBarDefer.gameObject, new Vector2(1f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);

            var pPill = UIFactory.Panel(p, "PayLabelPill", UITheme.PillDarkBg, true);
            UIFactory.SetRect(pPill, new Vector2(0.888f, 0.02f), new Vector2(0.992f, 0.125f), Vector2.zero, Vector2.zero);
            _payNowTxt = UIFactory.Tmp(pPill.transform, "", 9.5f, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.MidlineLeft, false);
            _payNowTxt.enableAutoSizing = true; _payNowTxt.fontSizeMin = 7.5f; _payNowTxt.fontSizeMax = 9.5f;
            UIFactory.SetRect(_payNowTxt.gameObject, new Vector2(0.05f, 0f), new Vector2(0.54f, 1f), Vector2.zero, Vector2.zero);
            _payDeferTxt = UIFactory.Tmp(pPill.transform, "", 9.5f, FontStyles.Bold, UITheme.Amber, TextAlignmentOptions.MidlineRight, false);
            _payDeferTxt.enableAutoSizing = true; _payDeferTxt.fontSizeMin = 7.5f; _payDeferTxt.fontSizeMax = 9.5f;
            UIFactory.SetRect(_payDeferTxt.gameObject, new Vector2(0.50f, 0f), new Vector2(0.95f, 1f), Vector2.zero, Vector2.zero);

            _payZeroTxt = UIFactory.Tmp(p, "", 12f, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_payZeroTxt.gameObject, new Vector2(0.89f, 0.66f), new Vector2(0.99f, 0.78f), Vector2.zero, Vector2.zero);
            _payZeroTxt.gameObject.SetActive(false);

            _s6Warn = CreateRawImage(p, "WarnS6", _sprWarn, true);
            UIFactory.SetRect(_s6Warn.gameObject, new Vector2(0.890f, 0.72f), new Vector2(0.920f, 0.88f), Vector2.zero, Vector2.zero);
            _s6Warn.gameObject.SetActive(false);
        }

        // Seamless bottom label strip for 6 stages (matches diorama proportions)
        void BuildBottomStageBar(Transform root)
        {
            var bar = UIFactory.Panel(root, "StageLabelBar", UITheme.BgDeep, false);
            UIFactory.SetRect(bar, new Vector2(0, 0), new Vector2(1, 0), new Vector2(3, 3), new Vector2(-3, 27));

            float[] xMin = { 0.00f, 0.16f, 0.34f, 0.46f, 0.73f, 0.88f };
            float[] xMax = { 0.16f, 0.34f, 0.46f, 0.73f, 0.88f, 1.00f };
            for (int i = 0; i < StageCount; i++)
            {
                var zBg = UIFactory.Panel(bar.transform, $"ZoneLabel_{i + 1}", UITheme.CardBg, false);
                UIFactory.SetRect(zBg, new Vector2(xMin[i], 0), new Vector2(xMax[i], 1), new Vector2(1, 0), new Vector2(-1, 0));
                _zoneBgs[i] = zBg.GetComponent<Image>();

                var ul = UIFactory.Panel(zBg.transform, "HighlightLine", UITheme.Gold, false);
                UIFactory.SetRect(ul, new Vector2(0.06f, 1f), new Vector2(0.94f, 1f), new Vector2(0, -2.5f), Vector2.zero);
                ul.SetActive(false);
                _zoneUnderlines[i] = ul.GetComponent<Image>();

                var lbl = UIFactory.Tmp(zBg.transform, "", 11.5f, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.Center, false);
                lbl.enableAutoSizing = true; lbl.fontSizeMin = 9f; lbl.fontSizeMax = 11.5f;
                UIFactory.Stretch(lbl.gameObject);
                _stageLabels[i] = lbl;
            }
        }

        void BuildOverlays(Transform root)
        {
            // Compact container counter badge top-right (strictly clear of SkipHintPill)
            var cntPill = UIFactory.Panel(root, "YardCountPill", UITheme.PillDarkBg, true);
            UIFactory.SetRect(cntPill, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-84, -30), new Vector2(-10, -8));
            _yardCountBadge = UIFactory.Tmp(cntPill.transform, "0 / 5", 12, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.Center, false);
            UIFactory.Stretch(_yardCountBadge.gameObject);

            // Rain streaks (hidden unless rain_damage)
            for (int i = 0; i < _rainStreaks.Length; i++)
            {
                var r = UIFactory.Panel(root, $"Rain_{i}", new Color(0.55f, 0.85f, 1f, 0.35f), false).GetComponent<Image>();
                r.raycastTarget = false;
                var rt = r.rectTransform;
                rt.anchorMin = new Vector2(0.06f + i * 0.095f, 0.9f);
                rt.anchorMax = new Vector2(0.06f + i * 0.095f, 0.9f);
                rt.sizeDelta = new Vector2(2f, 34f);
                rt.localRotation = Quaternion.Euler(0, 0, -18f);
                r.gameObject.SetActive(false);
                _rainStreaks[i] = rt;
            }

            // Click-to-skip transparent overlay active during close-month dispatch animation
            _skipOverlay = UIFactory.Panel(root, "SkipDispatchOverlay", new Color(0, 0, 0, 0.01f), false, raycastTarget: true);
            UIFactory.Stretch(_skipOverlay);
            var skipBtn = _skipOverlay.AddComponent<Button>();
            skipBtn.transition = Selectable.Transition.None;
            skipBtn.onClick.AddListener(SkipAnimation);
            var skipPill = UIFactory.Panel(_skipOverlay.transform, "SkipHintPill", UITheme.PillDarkBg, true);
            _skipPillRt = skipPill.GetComponent<RectTransform>();
            // Centered strictly above bottom label strip -> zero chance of overlapping top-right "3 / 5"
            UIFactory.SetRect(skipPill, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-92, 34), new Vector2(92, 62));
            _skipHintTxt = UIFactory.Tmp(skipPill.transform, "", 12, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.Center, false);
            UIFactory.Stretch(_skipHintTxt.gameObject);
            _skipOverlay.SetActive(false);

            // Destroyed PHC penalty chip
            _destroyChip = UIFactory.Panel(root, "DestroyChip", UITheme.CrimsonBg, true);
            UIFactory.SetRect(_destroyChip, new Vector2(0.36f, 0.78f), new Vector2(0.47f, 0.91f), Vector2.zero, Vector2.zero);
            _destroyChipTxt = UIFactory.Tmp(_destroyChip.transform, "", 12, FontStyles.Bold, UITheme.CrimsonText, TextAlignmentOptions.Center, false);
            UIFactory.Stretch(_destroyChipTxt.gameObject);
            _destroyChip.SetActive(false);

            // Monthly P&L floating chip
            _pnlChip = UIFactory.Panel(root, "PnlChip", UITheme.CardElevated, true);
            UIFactory.SetRect(_pnlChip, new Vector2(0.46f, 0.79f), new Vector2(0.64f, 0.93f), Vector2.zero, Vector2.zero);
            _pnlChipTxt = UIFactory.Tmp(_pnlChip.transform, "", 14, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.Center, false);
            UIFactory.Stretch(_pnlChipTxt.gameObject);
            _pnlChip.SetActive(false);

            // Static pool of 4 floating delta chips
            for (int i = 0; i < FloatingTagPoolSize; i++)
            {
                var go = UIFactory.Panel(root, $"FloatTag_{i}", UITheme.CardElevated, true);
                var cg = go.AddComponent<CanvasGroup>();
                cg.blocksRaycasts = false;
                cg.interactable = false;
                var img = go.GetComponent<Image>();
                img.raycastTarget = false;
                var txt = UIFactory.Tmp(go.transform, "", 11.5f, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.Center, false);
                UIFactory.Stretch(txt.gameObject);
                go.SetActive(false);
                _tagGos[i] = go;
                _tagRts[i] = go.GetComponent<RectTransform>();
                _tagGroups[i] = cg;
                _tagBgs[i] = img;
                _tagTxts[i] = txt;
                _tagTimers[i] = 0f;
            }
        }

        public void SpawnFloatingTag(int stage, string text, Color bgCol, Color txtCol)
        {
            if (_rootRt == null || UIAssets.ReducedMotion || string.IsNullOrEmpty(text)) return;
            int idx = _tagCursor;
            _tagCursor = (_tagCursor + 1) % FloatingTagPoolSize;
            float[] cx = { 0.08f, 0.25f, 0.40f, 0.595f, 0.805f, 0.94f };
            int sIdx = Mathf.Clamp(stage - 1, 0, cx.Length - 1);
            var rt = _tagRts[idx];
            rt.anchorMin = new Vector2(cx[sIdx], 0.72f);
            rt.anchorMax = new Vector2(cx[sIdx], 0.72f);
            rt.sizeDelta = new Vector2(130f, 26f);
            rt.anchoredPosition = Vector2.zero;
            _tagBgs[idx].color = bgCol;
            _tagTxts[idx].color = txtCol;
            _tagTxts[idx].text = text;
            _tagGroups[idx].alpha = 1f;
            _tagTimers[idx] = 0.95f;
            _tagGos[idx].SetActive(true);
            _tagGos[idx].transform.SetAsLastSibling();
        }

        static Image CreateRawImage(Transform parent, string name, Sprite sprite, bool preserveAspect)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = preserveAspect;
            img.raycastTarget = false;
            return img;
        }

        public void SetHighlightedStage(int? stage)
        {
            _highlightedStage = stage;
            for (int i = 0; i < StageCount; i++)
            {
                bool active = stage.HasValue && stage.Value == i + 1;
                if (_zoneBgs[i] != null)
                    _zoneBgs[i].color = active ? UITheme.CardElevated : UITheme.CardBg;
                if (_zoneUnderlines[i] != null)
                    _zoneUnderlines[i].gameObject.SetActive(active);
                if (_stageLabels[i] != null)
                    _stageLabels[i].color = active ? UITheme.Gold : UITheme.TextMuted;
            }
        }

        public void SyncState(GameStateSnapshot s, Decision d, CostEstimate est, string lastEventKey)
        {
            if (_rootRt == null || s == null || d == null) return;

            _activeContainers = Mathf.Clamp(d.Containers, 0, s.MaxContainers);
            _capacity = s.Capacity;
            _maxContainers = s.MaxContainers;
            _linkedShare = ReplayCodec.Snap(d.LinkedShare);
            _roadShare = ReplayCodec.Snap(d.RoadShare);
            _atFarm = d.Testing == TestTiming.AtFarm;
            _forcedConsign = s.BuyerTrust < Balance.BuyerTrustForcedConsign;
            _consignment = _forcedConsign || d.Payment == Payment.Consignment;
            _coldReady = s.IsColdStorageReady;
            _coldReadyMonth = s.ColdStorageReadyMonth;
            _coldPreview = d.BuyColdStorage && s.CanInvestColdStorage;
            _expandReady = s.Capacity > Balance.BaseCapacity;
            _expandReadyMonth = s.ExpandReadyMonth;
            _expandPreview = d.ExpandPlant && s.CanInvestExpandPlant;
            _isRedLane = s.Compliance < Balance.RedLaneCompliance;
            _isOverload = est != null && est.OverloadWarning;
            _farmerTrustLow = s.FarmerTrust < Balance.FarmerTrustLowThreshold;
            _estRisk = est != null ? est.EstimatedRisk : 0.0;
            var m = Balance.Calendar[Mathf.Clamp(s.Month - 1, 0, Balance.Months - 1)];
            _estBorderDays = m.BorderDays + (_isRedLane ? 4 : 0);
            _activeEventKey = lastEventKey;

            ApplyVisualState();
        }

        void ApplyVisualState()
        {
            // Badge top-right
            _yardCountBadge.text = $"{_activeContainers} / {_maxContainers}";

            // Zone 1: EXACT N = Containers crates (0 crates when empty!)
            int linkedCount = Mathf.RoundToInt(_activeContainers * _linkedShare);
            for (int i = 0; i < CratePoolSize; i++)
            {
                bool show = i < _activeContainers;
                _orchardCrates[i].gameObject.SetActive(show);
                if (show)
                    _orchardCrates[i].sprite = i < linkedCount ? _sprCrateLinked : _sprCrateSpot;
            }
            int lPct = Mathf.RoundToInt(_linkedShare * 100f);
            _s1MixTag.text = _activeContainers == 0
                ? T("dio_empty_zero")
                : $"{T("yard_tag_linked")} {lPct}% · {T("yard_tag_spot")} {100 - lPct}%";

            int activeWorkers = _activeContainers == 0 ? 0 : (_activeContainers >= 4 ? 2 : 1);
            for (int i = 0; i < WorkerPoolSize; i++)
            {
                _workers[i].gameObject.SetActive(i < activeWorkers);
                if (i < activeWorkers)
                    _workerCrates[i].sprite = (i == 0 && _linkedShare >= 0.5f) || (i == 1 && _linkedShare > 0.7f) ? _sprCrateLinked : _sprCrateSpot;
            }
            _s1Warn.gameObject.SetActive(_farmerTrustLow || _activeEventKey == Events.FarmerBreachKey);

            // Zone 2: Factory & Cold Storage
            _factoryImg.sprite = _expandReady ? _sprFactoryExp : _sprFactoryBase;
            _factoryImg.color = _expandPreview ? UITheme.Gold
                : (_expandReadyMonth > 0 && !_expandReady ? new Color(0.65f, 0.88f, 1f, 0.92f) : Color.white);
            if (_expandReady) _factoryBadgeTxt.text = T("yard_expanded_on");
            else if (_expandReadyMonth > 0) _factoryBadgeTxt.text = F("yard_building_short", _expandReadyMonth);
            else if (_expandPreview) _factoryBadgeTxt.text = T("yard_preview");
            else _factoryBadgeTxt.text = F("yard_cap_fmt", _capacity);

            _overloadLamp.gameObject.SetActive(false); // Redundant orange dot removed; _s2Warn icon_warning marks overload cleanly
            _s2Warn.gameObject.SetActive(_isOverload);

            bool coldUnlocked = _coldReady || _coldReadyMonth > 0 || _coldPreview;
            _coldImg.color = _coldReady ? Color.white
                : (_coldReadyMonth > 0 ? new Color(0.55f, 0.85f, 1f, 0.85f)
                : (_coldPreview ? UITheme.Gold : new Color(0.75f, 0.82f, 0.80f, 0.35f)));
            _coldMist.gameObject.SetActive(_coldReady);
            _coldLock.gameObject.SetActive(!coldUnlocked);
            if (_coldReady) _coldBadgeTxt.text = T("yard_cold_on");
            else if (_coldReadyMonth > 0) _coldBadgeTxt.text = F("yard_building_short", _coldReadyMonth);
            else if (_coldPreview) _coldBadgeTxt.text = T("yard_preview");
            else _coldBadgeTxt.text = T("dio_cold_locked");

            // Zone 3: Inspection Scanner Arch
            _scannerSlideTarget = _atFarm ? 0f : 1f;
            if (UIAssets.ReducedMotion)
            {
                _scannerSlideCurrent = _scannerSlideTarget;
                ApplyScannerPos();
            }
            var scanCol = _atFarm ? UITheme.Emerald : UITheme.Amber;
            _scannerConnector.color = new Color(scanCol.r, scanCol.g, scanCol.b, 0.45f);
            _scannerModeTxt.text = _atFarm ? T("ui_test_farm_short") : T("ui_test_pack_short");
            _scannerModeTxt.color = _atFarm ? UITheme.Emerald : UITheme.Amber;
            _scannerRiskTxt.text = _atFarm
                ? F("dio_risk_fmt", _estRisk * 100.0)
                : $"{F("dio_risk_fmt", _estRisk * 100.0)} · −12";
            _scannerRiskTxt.color = _atFarm ? UITheme.TextPrimary : UITheme.Amber;

            // Zone 4: Bridge Road Trucks & River Cargo Ship (exact counts, zero duplication!)
            int roadContainers = Mathf.RoundToInt(_activeContainers * _roadShare);
            int seaContainers = Mathf.Max(0, _activeContainers - roadContainers);
            int rdPct = Mathf.RoundToInt(_roadShare * 100f);
            _roadPctTxt.text = $"{T("yard_tag_road")} {rdPct}% ({roadContainers})";
            _seaPctTxt.text = $"{T("yard_tag_sea")} {100 - rdPct}% ({seaContainers})";

            int shownBridgeTrucks = roadContainers <= BridgeTruckPoolSize ? roadContainers : 3;
            for (int i = 0; i < BridgeTruckPoolSize; i++)
            {
                bool show = i < shownBridgeTrucks;
                _bridgeTruckImgs[i].gameObject.SetActive(show);
                if (show && !_isDispatching)
                    _bridgeTrucks[i].anchoredPosition = _bridgeTruckRest[i];
            }
            bool showRoadMult = roadContainers > BridgeTruckPoolSize;
            _bridgeCountPill.SetActive(showRoadMult);
            if (showRoadMult) _bridgeCountTxt.text = $"×{roadContainers}";

            // River ship (empty deck & faded when 0 sea containers!)
            // Dynamically center each row inside open flat deck x=52..244 of 320px sprite (center 0.4625)
            _shipImg.color = seaContainers == 0 ? new Color(1f, 1f, 1f, 0.42f) : Color.white;
            int shownSeaBoxes = Mathf.Min(seaContainers, ShipBoxPoolSize);
            const float boxW = 0.160f, boxStep = 0.172f, deckCenter = 0.4625f;
            int botCount = Mathf.Min(shownSeaBoxes, 3);
            int topCount = Mathf.Max(0, shownSeaBoxes - 3);
            for (int i = 0; i < ShipBoxPoolSize; i++)
            {
                bool show = i < shownSeaBoxes;
                _shipBoxes[i].gameObject.SetActive(show);
                if (!show) continue;
                int row = i / 3;
                int col = i % 3;
                int rowCount = row == 0 ? botCount : topCount;
                float rowWidth = rowCount * boxW + (rowCount - 1) * (boxStep - boxW);
                float bx = (deckCenter - rowWidth * 0.5f) + col * boxStep;
                float by = 0.50f + row * 0.36f;
                UIFactory.SetRect(_shipBoxes[i].gameObject, new Vector2(bx, by), new Vector2(bx + boxW, by + 0.35f), Vector2.zero, Vector2.zero);
            }
            bool showSeaMult = seaContainers > ShipBoxPoolSize;
            _shipCountPill.SetActive(showSeaMult);
            if (showSeaMult) _shipCountTxt.text = $"×{seaContainers}";

            _s4Warn.gameObject.SetActive(_activeEventKey == "reefer_surge");

            // Zone 5: Border Gate & Barrier (strictly <= 38 deg open angle)
            bool isJam = _activeEventKey == "border_jam";
            _gateLamp.color = _isRedLane ? UITheme.Crimson : (isJam ? UITheme.Amber : UITheme.Emerald);
            _gateWaitTxt.text = _isRedLane ? T("yard_red_gate") : F("days_fmt", _estBorderDays);
            _gateWaitTxt.color = _isRedLane ? UITheme.CrimsonText : (isJam ? UITheme.Amber : UITheme.Emerald);
            for (int i = 0; i < _jamCones.Length; i++)
                _jamCones[i].gameObject.SetActive(isJam);
            _s5Warn.gameObject.SetActive(_isRedLane || isJam || _activeEventKey == "gacc_crackdown");
            if (_barrierRt != null && !_isDispatching)
                _barrierRt.localRotation = Quaternion.Euler(0, 0, _isRedLane ? 0f : 38f);

            // Zone 6: Payment & Cash Flow split bar matching Core rules
            double deferFrac = _consignment
                ? Math.Min(1.0, Balance.ConsignDefer + (_activeEventKey == "late_payment" ? 0.20 : 0.0))
                : 0.0;
            int deferPct = Mathf.RoundToInt((float)deferFrac * 100f);
            int nowPct = _consignment ? (100 - deferPct) : Mathf.RoundToInt((float)Balance.PayUpfront * 100f);
            float splitX = _consignment ? (float)(1.0 - deferFrac) : (float)Balance.PayUpfront;

            _payBarNow.rectTransform.anchorMax = new Vector2(splitX, 1f);
            _payBarDefer.rectTransform.anchorMin = new Vector2(splitX, 0f);
            _payBarDefer.gameObject.SetActive(true);
            _payBarDefer.color = _consignment ? UITheme.Amber : new Color(UITheme.Amber.r, UITheme.Amber.g, UITheme.Amber.b, 0.42f);

            _payCoin.color = _activeContainers == 0 ? new Color(1, 1, 1, 0.35f) : Color.white;
            _payHourglass.color = _activeContainers == 0 ? new Color(1, 1, 1, 0.25f) : (_consignment ? Color.white : new Color(1, 1, 1, 0.30f));
            _payLock.gameObject.SetActive(_forcedConsign);
            _payZeroTxt.gameObject.SetActive(_activeContainers == 0);
            _payZeroTxt.text = T("dio_empty_zero");

            _payNowTxt.text = F("dio_pay_now_fmt", nowPct);
            if (_consignment)
            {
                _payNowTxt.alignment = TextAlignmentOptions.MidlineLeft;
                UIFactory.SetRect(_payNowTxt.gameObject, new Vector2(0.05f, 0f), new Vector2(0.54f, 1f), Vector2.zero, Vector2.zero);
            }
            else
            {
                _payNowTxt.alignment = TextAlignmentOptions.Center;
                UIFactory.SetRect(_payNowTxt.gameObject, new Vector2(0.04f, 0f), new Vector2(0.96f, 1f), Vector2.zero, Vector2.zero);
            }
            _payDeferTxt.gameObject.SetActive(_consignment);
            _payDeferTxt.text = F("dio_pay_defer_fmt", deferPct);
            _s6Warn.gameObject.SetActive(_forcedConsign || _activeEventKey == "late_payment" || _activeEventKey == "cny_drop" || _activeEventKey == "market_crash");

            // Rain overlay
            _rainActive = _activeEventKey == "rain_damage";
            for (int i = 0; i < _rainStreaks.Length; i++)
                _rainStreaks[i].gameObject.SetActive(_rainActive);
        }

        void ApplyScannerPos()
        {
            if (_scannerRt == null) return;
            // Shift scanner left toward orchard (AtFarm) vs right toward packing plant (AfterPacking)
            float xMin = Mathf.Lerp(0.348f, 0.372f, _scannerSlideCurrent);
            _scannerRt.anchorMin = new Vector2(xMin, 0.16f);
            _scannerRt.anchorMax = new Vector2(xMin + 0.080f, 0.62f);
            if (_scannerConnector != null)
            {
                _scannerConnector.rectTransform.anchorMin = new Vector2(_atFarm ? 0.135f : 0.320f, 0.138f);
                _scannerConnector.rectTransform.anchorMax = new Vector2(xMin + 0.01f, 0.156f);
            }
        }

        public void RefreshLocalization()
        {
            if (_rootRt == null) return;
            for (int i = 0; i < StageCount; i++)
                _stageLabels[i].text = T($"yard_s{i + 1}");
            _skipHintTxt.text = T("yard_skip_hint");
            ApplyVisualState();
        }

        public void PlayDispatchAnimation(MonthReportSnapshot report, Decision decision, Action onComplete)
        {
            if (report == null) { onComplete?.Invoke(); return; }
            if (UIAssets.ReducedMotion) { onComplete?.Invoke(); return; }

            _dispatchAccepted = report.Accepted;
            _dispatchRejected = report.Rejected;
            _dispatchDestroyed = report.Destroyed;
            _dispatchUnsettled = report.Unsettled;
            _dispatchMonth = report.Month;
            _onDispatchComplete = onComplete;
            _isDispatching = true;
            _dispatchTimer = 0f;
            PracticeTelemetry.RecordDispatchAnimShown();

            _skipOverlay.SetActive(true);
            _destroyChip.SetActive(_dispatchDestroyed > 0);
            if (_dispatchDestroyed > 0)
                _destroyChipTxt.text = F("yard_destroy_chip_fmt", 12 * _dispatchDestroyed);

            string sign = report.Profit >= 0 ? "+" : "";
            string pnlStr = sign + report.Profit.ToString("0.00", CultureInfo.InvariantCulture);
            _pnlChipTxt.text = F("yard_chip_fmt", pnlStr);
            _pnlChipTxt.color = report.Profit >= 0 ? UITheme.Emerald : UITheme.CrimsonText;
            _pnlChip.SetActive(false);

            if (_barrierRt != null)
                _barrierRt.localRotation = Quaternion.Euler(0, 0, _dispatchUnsettled ? 0f : 38f);
        }

        public void SkipAnimation()
        {
            if (!_isDispatching) return;
            PracticeTelemetry.RecordDispatchAnimSkipped(_dispatchMonth);
            FinishDispatch();
        }

        void FinishDispatch()
        {
            _isDispatching = false;
            _skipOverlay.SetActive(false);
            _destroyChip.SetActive(false);
            _pnlChip.SetActive(false);
            for (int i = 0; i < BridgeTruckPoolSize; i++)
            {
                _bridgeTruckImgs[i].color = Color.white;
                _bridgeTrucks[i].anchoredPosition = _bridgeTruckRest[i];
            }
            if (_shipRt != null) _shipRt.anchoredPosition = _shipBasePos;

            var cb = _onDispatchComplete;
            _onDispatchComplete = null;
            cb?.Invoke();
        }

        void Update()
        {
            if (_rootRt == null) return;
            float dt = Time.unscaledDeltaTime;
            _clock += dt;

            if (Mathf.Abs(_scannerSlideCurrent - _scannerSlideTarget) > 0.002f)
            {
                _scannerSlideCurrent = UIAssets.ReducedMotion ? _scannerSlideTarget : Mathf.Lerp(_scannerSlideCurrent, _scannerSlideTarget, Mathf.Clamp01(dt * 10f));
                ApplyScannerPos();
            }

            if (!UIAssets.ReducedMotion)
            {
                // Gentle worker walk animation (only active when N > 0)
                float speed = _isOverload ? 2.4f : 1.1f;
                for (int i = 0; i < WorkerPoolSize; i++)
                {
                    if (!_workers[i].gameObject.activeSelf) continue;
                    float wave = Mathf.Sin(_clock * speed + _workerPhase[i]);
                    float cos = Mathf.Cos(_clock * speed + _workerPhase[i]);
                    float bobY = Mathf.Abs(Mathf.Sin(_clock * speed * 4f + _workerPhase[i])) * 3.5f;
                    _workers[i].anchoredPosition = new Vector2(wave * 18f + i * 16f, bobY);
                    _workers[i].localScale = new Vector3(cos >= 0f ? 1f : -1f, 1f, 1f);
                }

                // Cargo ship gentle bobbing
                if (_shipRt != null && !_isDispatching)
                {
                    float sway = Mathf.Sin(_clock * 1.4f) * 2.5f;
                    _shipRt.anchoredPosition = new Vector2(_shipBasePos.x, _shipBasePos.y + sway);
                    _shipRt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(_clock * 1.1f) * 1.4f);
                }

                // Cold storage mist shimmer
                if (_coldReady && _coldMist != null)
                {
                    float a = 0.14f + 0.14f * (0.5f + 0.5f * Mathf.Sin(_clock * 2.5f));
                    _coldMist.color = new Color(0.22f, 0.74f, 0.97f, a);
                }

                // Overload amber lamp blink
                if (_isOverload && _overloadLamp != null)
                {
                    float blink = Mathf.Sin(_clock * 8f) > 0f ? 1f : 0.25f;
                    _overloadLamp.color = new Color(UITheme.Amber.r, UITheme.Amber.g, UITheme.Amber.b, blink);
                }

                // Red lane gate lamp pulse
                if (_isRedLane && _gateLamp != null)
                {
                    float blink = Mathf.Sin(_clock * 6f) > 0f ? 1f : 0.30f;
                    _gateLamp.color = new Color(UITheme.Crimson.r, UITheme.Crimson.g, UITheme.Crimson.b, blink);
                }

                // Rain overlay animation
                if (_rainActive)
                {
                    for (int i = 0; i < _rainStreaks.Length; i++)
                    {
                        float y = 0.95f - ((_clock * 1.8f + i * 0.21f) % 0.90f);
                        var amin = _rainStreaks[i].anchorMin;
                        amin.y = y;
                        _rainStreaks[i].anchorMin = amin;
                        _rainStreaks[i].anchorMax = amin;
                    }
                }
            }

            // Pooled floating delta tags
            for (int i = 0; i < FloatingTagPoolSize; i++)
            {
                if (_tagTimers[i] <= 0f) continue;
                if (UIAssets.ReducedMotion) { _tagTimers[i] = 0f; _tagGos[i].SetActive(false); continue; }
                _tagTimers[i] -= dt;
                if (_tagTimers[i] <= 0f) { _tagGos[i].SetActive(false); continue; }
                float progress = 1f - (_tagTimers[i] / 0.95f);
                _tagRts[i].anchoredPosition = new Vector2(0f, progress * 32f);
                _tagGroups[i].alpha = progress < 0.6f ? 1f : Mathf.Clamp01(1f - (progress - 0.6f) / 0.4f);
            }

            // Close-month dispatch animation (smooth glide along bridge toward Customs gate)
            if (_isDispatching)
            {
                _dispatchTimer += dt;
                float t = Mathf.Clamp01(_dispatchTimer / DispatchDuration);
                float ease = 1f - (1f - t) * (1f - t);

                if (_dispatchUnsettled)
                {
                    float shake = Mathf.Sin(t * 28f) * (1f - t) * 5f;
                    for (int i = 0; i < BridgeTruckPoolSize; i++)
                        if (_bridgeTruckImgs[i].gameObject.activeSelf)
                            _bridgeTrucks[i].anchoredPosition = _bridgeTruckRest[i] + new Vector2(shake, 0f);
                }
                else
                {
                    for (int i = 0; i < BridgeTruckPoolSize; i++)
                    {
                        if (!_bridgeTruckImgs[i].gameObject.activeSelf) continue;
                        if (i < _dispatchRejected)
                        {
                            _bridgeTruckImgs[i].color = new Color(0.55f, 0.58f, 0.58f, 0.72f);
                            _bridgeTrucks[i].anchoredPosition = _bridgeTruckRest[i] + new Vector2(-Mathf.Lerp(0f, 34f, ease), 0f);
                        }
                        else if (i < _dispatchRejected + _dispatchDestroyed)
                        {
                            _bridgeTruckImgs[i].color = new Color(1f, 0.35f, 0.35f, 1f);
                            _bridgeTrucks[i].anchoredPosition = _bridgeTruckRest[i] + new Vector2(Mathf.Lerp(0f, 65f, ease), 0f);
                        }
                        else
                        {
                            _bridgeTruckImgs[i].color = Color.white;
                            _bridgeTrucks[i].anchoredPosition = _bridgeTruckRest[i] + new Vector2(Mathf.Lerp(0f, 220f, ease), 0f);
                        }
                    }
                    if (_shipRt != null)
                        _shipRt.anchoredPosition = _shipBasePos + new Vector2(Mathf.Lerp(0f, 32f, ease), 0f);
                }

                if (t >= 0.45f && !_pnlChip.activeSelf)
                    _pnlChip.SetActive(true);

                if (_dispatchTimer >= DispatchDuration)
                    FinishDispatch();
            }
        }
    }
}
