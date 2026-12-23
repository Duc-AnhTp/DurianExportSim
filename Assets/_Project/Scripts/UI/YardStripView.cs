using System;
using System.Globalization;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Game.UI.Localization;

namespace Game.UI
{
    // Sân bãi minh họa 7 chặng thuần uGUI (pool tĩnh 9 xe + 6 công nhân + 12 thùng, 0 GC alloc mỗi frame)
    public sealed class YardStripView : MonoBehaviour
    {
        public const int MaxTruckPool = 9;
        public const int WorkerPoolSize = 6;
        public const int CratePoolSize = 12;
        public const int ShipBlockPoolSize = 8;
        public const int StageCount = 7;

        static readonly string[] RequiredArtNames =
        {
            "truck_road", "truck_sea", "worker_carry", "cargo_ship",
            "factory_base", "factory_expanded", "cold_storage",
            "border_gate", "barrier_arm", "crate_linked", "crate_spot",
            "icon_coin", "icon_hourglass", "icon_warning", "icon_durian", "icon_lock"
        };

        // Cached sprites
        Sprite _sprTruckRoad, _sprTruckSea, _sprWorker, _sprShip;
        Sprite _sprFactoryBase, _sprFactoryExp, _sprCold;
        Sprite _sprGate, _sprBarrier, _sprCrateLinked, _sprCrateSpot;
        Sprite _sprCoin, _sprHourglass, _sprWarn, _sprDurian, _sprLock;

        RectTransform _rootRt;
        readonly GameObject[] _stageCards = new GameObject[StageCount];
        readonly Image[] _stageBorders = new Image[StageCount];
        readonly TextMeshProUGUI[] _stageLabels = new TextMeshProUGUI[StageCount];
        readonly Image[] _flowArrows = new Image[StageCount - 1];

        // Stage 1: Orchard
        readonly Image[] _orchardCrates = new Image[CratePoolSize];
        TextMeshProUGUI _s1MixTag;
        Image _s1Warn;

        // Stage 2: Packing & Cold Storage
        Image _factoryImg, _coldImg, _coldMist, _overloadLamp;
        TextMeshProUGUI _coldBadgeTxt, _factoryBadgeTxt;

        // Stage 3: Container Yard (pool 9 slots) + 6 workers
        RectTransform _yardArea;
        readonly RectTransform[] _truckSlots = new RectTransform[MaxTruckPool];
        readonly Image[] _truckSlotBg = new Image[MaxTruckPool];
        readonly Image[] _truckImages = new Image[MaxTruckPool];
        readonly TextMeshProUGUI[] _truckModeTags = new TextMeshProUGUI[MaxTruckPool];
        readonly TextMeshProUGUI[] _truckStatusLabels = new TextMeshProUGUI[MaxTruckPool];
        readonly TextMeshProUGUI[] _truckLockLabels = new TextMeshProUGUI[MaxTruckPool];
        readonly Vector2[] _truckRestPos = new Vector2[MaxTruckPool];
        readonly Vector2[] _dispatchStartPos = new Vector2[MaxTruckPool];
        RectTransform _truckMotionLayer;
        readonly RectTransform[] _workers = new RectTransform[WorkerPoolSize];
        readonly Image[] _workerImgs = new Image[WorkerPoolSize];
        readonly Image[] _workerCrates = new Image[WorkerPoolSize];
        readonly float[] _workerPhase = new float[WorkerPoolSize];
        TextMeshProUGUI _yardCountBadge;

        // Stage 4: Testing station (sliding)
        RectTransform _testStationRt;
        TextMeshProUGUI _testStationTxt;
        Image _s4Warn;
        float _testSlideCurrent;
        float _testSlideTarget;

        // Stage 5: Transport split (road + sea + cargo ship)
        Image _roadLaneBar, _seaLaneBar, _s5Warn;
        RectTransform _shipRt;
        Vector2 _shipBasePos;
        readonly Image[] _shipBlocks = new Image[ShipBlockPoolSize];
        TextMeshProUGUI _roadPctTxt, _seaPctTxt;

        // Stage 6: Customs gate + barrier
        RectTransform _barrierRt;
        Image _gateRedLamp, _s6Warn;
        TextMeshProUGUI _gateRedTxt;
        readonly Image[] _jamCones = new Image[3];

        // Stage 7: Payment & Cash
        Image _payIcon, _payLockIcon, _payDashArrow, _s7Warn;
        TextMeshProUGUI _payModeTxt;

        // Static pool of 4 floating delta tags (Offworld Trading Company style, 0 GC alloc)
        const int FloatingTagPoolSize = 4;
        readonly GameObject[] _tagGos = new GameObject[FloatingTagPoolSize];
        readonly RectTransform[] _tagRts = new RectTransform[FloatingTagPoolSize];
        readonly CanvasGroup[] _tagGroups = new CanvasGroup[FloatingTagPoolSize];
        readonly Image[] _tagBgs = new Image[FloatingTagPoolSize];
        readonly TextMeshProUGUI[] _tagTxts = new TextMeshProUGUI[FloatingTagPoolSize];
        readonly float[] _tagTimers = new float[FloatingTagPoolSize];
        readonly float[] _tagStartY = new float[FloatingTagPoolSize];
        int _tagCursor;

        // Rain event overlay
        readonly RectTransform[] _rainStreaks = new RectTransform[8];
        bool _rainActive;

        // Dispatch animation overlay
        GameObject _skipOverlay;
        RectTransform _skipPillRt;
        GameObject _pnlChip;
        TextMeshProUGUI _pnlChipTxt;
        TextMeshProUGUI _destroyChipTxt;
        GameObject _destroyChip;
        TextMeshProUGUI _skipHintTxt;

        // State cache (no alloc)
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
        string _activeEventKey;
        int? _highlightedStage;

        // Animation state
        bool _isDispatching;
        float _dispatchTimer;
        const float DispatchDuration = 1.45f;
        int _dispatchAccepted, _dispatchRejected, _dispatchDestroyed;
        int _dispatchMonth;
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

            // Multi-canvas isolation for WebGL perf: dynamic yard animations rebuild only this sub-canvas
            var root = UIFactory.LedgerPanel(parent, "YardStripView", UITheme.PanelBg, recessed: false, raycastTarget: false);
            var subCanvas = root.AddComponent<Canvas>();
            subCanvas.overrideSorting = false;
            root.AddComponent<GraphicRaycaster>();
            _rootRt = root.GetComponent<RectTransform>();

            // Thin top/bottom emerald accent lines
            var topLine = UIFactory.Panel(root.transform, "TopAccent", UITheme.BorderSubtle, false);
            UIFactory.SetRect(topLine, new Vector2(0, 1), new Vector2(1, 1), new Vector2(8, -2), new Vector2(-8, 0));

            // Horizontal proportions for 7 stages (total width ~1.0, small gaps for arrows)
            float[] xMin = { 0.006f, 0.130f, 0.270f, 0.562f, 0.668f, 0.808f, 0.908f };
            float[] xMax = { 0.118f, 0.258f, 0.550f, 0.656f, 0.796f, 0.896f, 0.994f };

            for (int i = 0; i < StageCount; i++)
            {
                var border = UIFactory.Panel(root.transform, $"StageBorder_{i + 1}", UITheme.BorderSubtle, true);
                UIFactory.SetRect(border, new Vector2(xMin[i], 0), new Vector2(xMax[i], 1), new Vector2(0, 6), new Vector2(0, -6));
                _stageBorders[i] = border.GetComponent<Image>();

                var card = UIFactory.Panel(border.transform, $"Stage_{i + 1}", UITheme.CardBg, true);
                UIFactory.SetRect(card, Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
                _stageCards[i] = card;

                var lbl = UIFactory.Tmp(card.transform, "", 11.5f, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
                lbl.enableAutoSizing = true;
                lbl.fontSizeMin = 9f;
                lbl.fontSizeMax = 11.5f;
                UIFactory.SetRect(lbl.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(8, -22), new Vector2(-6, -3));
                _stageLabels[i] = lbl;

                if (i < StageCount - 1)
                {
                    var arrowGo = UIFactory.Panel(root.transform, $"Arrow_{i + 1}", UITheme.EmeraldDark, true);
                    float ax = (xMax[i] + xMin[i + 1]) * 0.5f;
                    UIFactory.SetRect(arrowGo, new Vector2(ax, 0.5f), new Vector2(ax, 0.5f), new Vector2(-8, -8), new Vector2(8, 8));
                    _flowArrows[i] = arrowGo.GetComponent<Image>();
                    var atxt = UIFactory.Tmp(arrowGo.transform, "→", 11, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.Center, false);
                    UIFactory.Stretch(atxt.gameObject);
                }
            }

            BuildStage1Orchard(_stageCards[0].transform);
            BuildStage2Packing(_stageCards[1].transform);
            BuildStage3Yard(_stageCards[2].transform);
            BuildStage4Testing(_stageCards[3].transform);
            BuildStage5Transport(_stageCards[4].transform);
            BuildStage6Customs(_stageCards[5].transform);
            BuildStage7Payment(_stageCards[6].transform);
            BuildOverlays(root.transform);

            RefreshLocalization();
        }

        void CacheSprites()
        {
            _sprTruckRoad = UIAssets.GetArt("truck_road");
            _sprTruckSea = UIAssets.GetArt("truck_sea");
            _sprWorker = UIAssets.GetArt("worker_carry");
            _sprShip = UIAssets.GetArt("cargo_ship");
            _sprFactoryBase = UIAssets.GetArt("factory_base");
            _sprFactoryExp = UIAssets.GetArt("factory_expanded");
            _sprCold = UIAssets.GetArt("cold_storage");
            _sprGate = UIAssets.GetArt("border_gate");
            _sprBarrier = UIAssets.GetArt("barrier_arm");
            _sprCrateLinked = UIAssets.GetArt("crate_linked");
            _sprCrateSpot = UIAssets.GetArt("crate_spot");
            _sprCoin = UIAssets.GetArt("icon_coin");
            _sprHourglass = UIAssets.GetArt("icon_hourglass");
            _sprWarn = UIAssets.GetArt("icon_warning");
            _sprDurian = UIAssets.GetArt("icon_durian");
            _sprLock = UIAssets.GetArt("icon_lock");
        }

        void BuildStage1Orchard(Transform p)
        {
            var durian = CreateRawImage(p, "DurianIcon", _sprDurian, true);
            UIFactory.SetRect(durian.gameObject, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, -28), new Vector2(54, 16));

            // 12 pooled crates (3 rows x 4 cols)
            for (int i = 0; i < CratePoolSize; i++)
            {
                int col = i % 4;
                int row = i / 4;
                var img = CreateRawImage(p, $"Crate_{i}", _sprCrateLinked, true);
                float x = 62f + col * 27f;
                float y = 14f + row * 24f;
                UIFactory.SetRect(img.gameObject, new Vector2(0, 0), new Vector2(0, 0), new Vector2(x, y), new Vector2(x + 26f, y + 24f));
                _orchardCrates[i] = img;
            }

            _s1MixTag = UIFactory.Tmp(p, "", 9.5f, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_s1MixTag.gameObject, new Vector2(0.02f, 0f), new Vector2(0.98f, 0.14f), Vector2.zero, Vector2.zero);

            _s1Warn = CreateRawImage(p, "WarnS1", _sprWarn, true);
            UIFactory.SetRect(_s1Warn.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -26), new Vector2(-4, -2));
            _s1Warn.gameObject.SetActive(false);
        }

        void BuildStage2Packing(Transform p)
        {
            _factoryImg = CreateRawImage(p, "Factory", _sprFactoryBase, true);
            UIFactory.SetRect(_factoryImg.gameObject, new Vector2(0.04f, 0.08f), new Vector2(0.58f, 0.78f), Vector2.zero, Vector2.zero);

            _factoryBadgeTxt = UIFactory.Tmp(p, "", 10.5f, FontStyles.Bold, UITheme.Cyan, TextAlignmentOptions.Center, false);
            _factoryBadgeTxt.enableAutoSizing = true;
            _factoryBadgeTxt.fontSizeMin = 9f;
            _factoryBadgeTxt.fontSizeMax = 10.5f;
            UIFactory.SetRect(_factoryBadgeTxt.gameObject, new Vector2(0.02f, 0f), new Vector2(0.60f, 0.19f), Vector2.zero, Vector2.zero);

            _overloadLamp = new GameObject("OverloadLamp", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _overloadLamp.transform.SetParent(p, false);
            _overloadLamp.sprite = UITheme.CircleSprite();
            _overloadLamp.color = UITheme.Amber;
            _overloadLamp.raycastTarget = false;
            UIFactory.SetRect(_overloadLamp.gameObject, new Vector2(0.30f, 0.77f), new Vector2(0.30f, 0.77f), new Vector2(-7, -7), new Vector2(7, 7));
            _overloadLamp.gameObject.SetActive(false);

            _coldImg = CreateRawImage(p, "ColdStorage", _sprCold, true);
            UIFactory.SetRect(_coldImg.gameObject, new Vector2(0.58f, 0.10f), new Vector2(0.97f, 0.76f), Vector2.zero, Vector2.zero);

            _coldMist = UIFactory.Panel(p, "ColdMist", new Color(0.22f, 0.74f, 0.97f, 0.22f), true).GetComponent<Image>();
            _coldMist.raycastTarget = false;
            UIFactory.SetRect(_coldMist.gameObject, new Vector2(0.59f, 0.45f), new Vector2(0.96f, 0.80f), Vector2.zero, Vector2.zero);
            _coldMist.gameObject.SetActive(false);

            _coldBadgeTxt = UIFactory.Tmp(p, "", 9.5f, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_coldBadgeTxt.gameObject, new Vector2(0.56f, 0f), new Vector2(0.99f, 0.17f), Vector2.zero, Vector2.zero);
        }

        void BuildStage3Yard(Transform p)
        {
            _yardCountBadge = UIFactory.Tmp(p, "0 / 5", 11, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_yardCountBadge.gameObject, new Vector2(0.55f, 1), new Vector2(1, 1), new Vector2(0, -22), new Vector2(-8, -3));

            var yardGo = new GameObject("YardArea", typeof(RectTransform), typeof(RectMask2D));
            yardGo.transform.SetParent(p, false);
            _yardArea = yardGo.GetComponent<RectTransform>();
            UIFactory.SetRect(yardGo, new Vector2(0, 0), new Vector2(1, 1), new Vector2(6, 6), new Vector2(-6, -24));

            // Road lane strips
            var lane1 = UIFactory.Panel(yardGo.transform, "Lane1", UITheme.LaneBg, true);
            UIFactory.SetRect(lane1, new Vector2(0, 0.52f), new Vector2(1, 0.94f), Vector2.zero, Vector2.zero);
            var lane2 = UIFactory.Panel(yardGo.transform, "Lane2", UITheme.LaneBg, true);
            UIFactory.SetRect(lane2, new Vector2(0, 0.06f), new Vector2(1, 0.48f), Vector2.zero, Vector2.zero);

            // 9 pooled truck slots (5 top row, 4 bottom row)
            for (int i = 0; i < MaxTruckPool; i++)
            {
                bool topRow = i < 5;
                int col = topRow ? i : (i - 5);
                int colsInRow = topRow ? 5 : 4;
                float slotW = topRow ? 0.19f : 0.22f;
                float startX = topRow ? 0.01f : 0.05f;
                float gap = (0.98f - startX - slotW * colsInRow) / Mathf.Max(1, colsInRow - 1);
                float x0 = startX + col * (slotW + gap);
                float y0 = topRow ? 0.54f : 0.08f;
                float y1 = topRow ? 0.92f : 0.46f;

                var slotBg = UIFactory.Panel(yardGo.transform, $"TruckSlot_{i + 1}", new Color(0.11f, 0.20f, 0.17f, 0.65f), true);
                UIFactory.SetRect(slotBg, new Vector2(x0, y0), new Vector2(x0 + slotW, y1), Vector2.zero, Vector2.zero);
                _truckSlotBg[i] = slotBg.GetComponent<Image>();

                var lockTxt = UIFactory.Tmp(slotBg.transform, "", 9f, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.Center, false);
                UIFactory.Stretch(lockTxt.gameObject);
                _truckLockLabels[i] = lockTxt;

                var truckImg = CreateRawImage(slotBg.transform, $"Truck_{i + 1}", _sprTruckRoad, true);
                UIFactory.SetRect(truckImg.gameObject, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.96f), Vector2.zero, Vector2.zero);
                // Mode badge pill centered neatly inside the container cargo body (not floating outside right edge)
                var tagPill = UIFactory.Panel(truckImg.transform, "ModePill", new Color(0.04f, 0.09f, 0.07f, 0.85f), true);
                UIFactory.SetRect(tagPill, new Vector2(0.10f, 0.28f), new Vector2(0.46f, 0.68f), Vector2.zero, Vector2.zero);
                var modeTag = UIFactory.Tmp(tagPill.transform, "", 8.5f, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.Center, false);
                modeTag.enableAutoSizing = true;
                modeTag.fontSizeMin = 7f;
                modeTag.fontSizeMax = 8.5f;
                UIFactory.Stretch(modeTag.gameObject);
                _truckModeTags[i] = modeTag;
                var statusTxt = UIFactory.Tmp(truckImg.transform, "", 8.5f, FontStyles.Bold, UITheme.CrimsonText, TextAlignmentOptions.Top, false);
                statusTxt.enableAutoSizing = true;
                statusTxt.fontSizeMin = 7f;
                statusTxt.fontSizeMax = 9f;
                UIFactory.SetRect(statusTxt.gameObject, new Vector2(0, 0.62f), new Vector2(1, 1.18f), Vector2.zero, Vector2.zero);
                statusTxt.gameObject.SetActive(false);
                _truckStatusLabels[i] = statusTxt;
                _truckImages[i] = truckImg;
                _truckSlots[i] = truckImg.rectTransform;
                _truckRestPos[i] = Vector2.zero;
            }

            // 6 pooled animated workers carrying crates along walkway between orchard/yard
            for (int i = 0; i < WorkerPoolSize; i++)
            {
                var wGo = new GameObject($"Worker_{i}", typeof(RectTransform), typeof(Image));
                wGo.transform.SetParent(yardGo.transform, false);
                var wImg = wGo.GetComponent<Image>();
                wImg.sprite = _sprWorker;
                wImg.preserveAspect = true;
                wImg.raycastTarget = false;
                var wRt = wImg.rectTransform;
                wRt.anchorMin = new Vector2(0.02f, 0.50f);
                wRt.anchorMax = new Vector2(0.02f, 0.50f);
                wRt.sizeDelta = new Vector2(24, 28);
                wRt.anchoredPosition = new Vector2(24f + i * 52f, 0f);
                _workers[i] = wRt;
                _workerImgs[i] = wImg;
                _workerPhase[i] = i * 1.13f;

                var cImg = CreateRawImage(wGo.transform, "CarryCrate", _sprCrateLinked, true);
                UIFactory.SetRect(cImg.gameObject, new Vector2(0.55f, 0.48f), new Vector2(0.55f, 0.48f), new Vector2(-8, -8), new Vector2(8, 8));
                _workerCrates[i] = cImg;
            }
        }

        void BuildStage4Testing(Transform p)
        {
            var track = UIFactory.Panel(p, "TestTrack", UITheme.BgDeep, true);
            UIFactory.SetRect(track, new Vector2(0.08f, 0.14f), new Vector2(0.92f, 0.72f), Vector2.zero, Vector2.zero);

            var stGo = UIFactory.Panel(track.transform, "TestStation", UITheme.EmeraldDark, true);
            _testStationRt = stGo.GetComponent<RectTransform>();
            _testStationRt.anchorMin = new Vector2(0.04f, 0.12f);
            _testStationRt.anchorMax = new Vector2(0.54f, 0.88f);
            _testStationRt.offsetMin = Vector2.zero;
            _testStationRt.offsetMax = Vector2.zero;

            _testStationTxt = UIFactory.Tmp(stGo.transform, "", 10.5f, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.Center, false);
            _testStationTxt.enableAutoSizing = true;
            _testStationTxt.fontSizeMin = 8.5f;
            _testStationTxt.fontSizeMax = 10.5f;
            UIFactory.Stretch(_testStationTxt.gameObject);

            _s4Warn = CreateRawImage(p, "WarnS4", _sprWarn, true);
            UIFactory.SetRect(_s4Warn.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -26), new Vector2(-4, -2));
            _s4Warn.gameObject.SetActive(false);
        }

        void BuildStage5Transport(Transform p)
        {
            // Road lane (top half)
            _roadLaneBar = UIFactory.Panel(p, "RoadLane", UITheme.Cyan, true).GetComponent<Image>();
            UIFactory.SetRect(_roadLaneBar.gameObject, new Vector2(0.06f, 0.56f), new Vector2(0.94f, 0.68f), Vector2.zero, Vector2.zero);
            var miniRoadTruck = CreateRawImage(p, "MiniRoadTruck", _sprTruckRoad, true);
            UIFactory.SetRect(miniRoadTruck.gameObject, new Vector2(0.06f, 0.55f), new Vector2(0.40f, 0.83f), Vector2.zero, Vector2.zero);
            _roadPctTxt = UIFactory.Tmp(p, "50%", 10, FontStyles.Bold, UITheme.Cyan, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_roadPctTxt.gameObject, new Vector2(0.42f, 0.66f), new Vector2(0.94f, 0.84f), Vector2.zero, Vector2.zero);

            // Sea lane + cargo ship (bottom half)
            _seaLaneBar = UIFactory.Panel(p, "SeaLane", UITheme.SeaWater, true).GetComponent<Image>();
            UIFactory.SetRect(_seaLaneBar.gameObject, new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.22f), Vector2.zero, Vector2.zero);

            var shipImg = CreateRawImage(p, "CargoShip", _sprShip, true);
            _shipRt = shipImg.rectTransform;
            UIFactory.SetRect(shipImg.gameObject, new Vector2(0.06f, 0.14f), new Vector2(0.66f, 0.52f), Vector2.zero, Vector2.zero);
            _shipBasePos = _shipRt.anchoredPosition;

            // Synced container blocks on top of cargo ship
            for (int i = 0; i < ShipBlockPoolSize; i++)
            {
                int col = i % 4;
                int row = i / 4;
                var blk = UIFactory.Panel(_shipRt, $"ShipBlk_{i}", UITheme.Emerald, false).GetComponent<Image>();
                blk.raycastTarget = false;
                float bx = 0.20f + col * 0.14f;
                float by = 0.52f + row * 0.18f;
                UIFactory.SetRect(blk.gameObject, new Vector2(bx, by), new Vector2(bx + 0.11f, by + 0.15f), Vector2.zero, Vector2.zero);
                _shipBlocks[i] = blk;
            }

            _seaPctTxt = UIFactory.Tmp(p, "50%", 10, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_seaPctTxt.gameObject, new Vector2(0.66f, 0.24f), new Vector2(0.94f, 0.46f), Vector2.zero, Vector2.zero);

            _s5Warn = CreateRawImage(p, "WarnS5", _sprWarn, true);
            UIFactory.SetRect(_s5Warn.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -26), new Vector2(-4, -2));
            _s5Warn.gameObject.SetActive(false);
        }

        void BuildStage6Customs(Transform p)
        {
            var gate = CreateRawImage(p, "BorderGate", _sprGate, true);
            UIFactory.SetRect(gate.gameObject, new Vector2(0.06f, 0.12f), new Vector2(0.94f, 0.78f), Vector2.zero, Vector2.zero);

            var barImg = CreateRawImage(p, "BarrierArm", _sprBarrier, true);
            _barrierRt = barImg.rectTransform;
            _barrierRt.pivot = new Vector2(0.08f, 0.5f);
            UIFactory.SetRect(barImg.gameObject, new Vector2(0.18f, 0.32f), new Vector2(0.88f, 0.44f), Vector2.zero, Vector2.zero);

            _gateRedLamp = new GameObject("GateRedLamp", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            _gateRedLamp.transform.SetParent(p, false);
            _gateRedLamp.sprite = UITheme.CircleSprite();
            _gateRedLamp.color = UITheme.Emerald;
            _gateRedLamp.raycastTarget = false;
            UIFactory.SetRect(_gateRedLamp.gameObject, new Vector2(0.80f, 0.68f), new Vector2(0.80f, 0.68f), new Vector2(-7, -7), new Vector2(7, 7));

            _gateRedTxt = UIFactory.Tmp(p, "", 9.5f, FontStyles.Bold, UITheme.CrimsonText, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_gateRedTxt.gameObject, new Vector2(0.04f, 0f), new Vector2(0.96f, 0.17f), Vector2.zero, Vector2.zero);

            for (int i = 0; i < _jamCones.Length; i++)
            {
                var cone = UIFactory.Panel(p, $"Cone_{i}", UITheme.Amber, true).GetComponent<Image>();
                cone.raycastTarget = false;
                float cx = 0.22f + i * 0.22f;
                UIFactory.SetRect(cone.gameObject, new Vector2(cx, 0.16f), new Vector2(cx + 0.10f, 0.26f), Vector2.zero, Vector2.zero);
                cone.gameObject.SetActive(false);
                _jamCones[i] = cone;
            }

            _s6Warn = CreateRawImage(p, "WarnS6", _sprWarn, true);
            UIFactory.SetRect(_s6Warn.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -26), new Vector2(-4, -2));
            _s6Warn.gameObject.SetActive(false);
        }

        void BuildStage7Payment(Transform p)
        {
            _payIcon = CreateRawImage(p, "PayIcon", _sprCoin, true);
            UIFactory.SetRect(_payIcon.gameObject, new Vector2(0.20f, 0.28f), new Vector2(0.80f, 0.76f), Vector2.zero, Vector2.zero);

            _payDashArrow = UIFactory.Panel(p, "DeferArrow", UITheme.Amber, true).GetComponent<Image>();
            _payDashArrow.raycastTarget = false;
            UIFactory.SetRect(_payDashArrow.gameObject, new Vector2(0.14f, 0.20f), new Vector2(0.86f, 0.24f), Vector2.zero, Vector2.zero);
            _payDashArrow.gameObject.SetActive(false);

            _payLockIcon = CreateRawImage(p, "PayLock", _sprLock ?? _sprWarn, true);
            _payLockIcon.color = Color.white;
            UIFactory.SetRect(_payLockIcon.gameObject, new Vector2(0.66f, 0.54f), new Vector2(0.95f, 0.80f), Vector2.zero, Vector2.zero);
            _payLockIcon.gameObject.SetActive(false);

            _payModeTxt = UIFactory.Tmp(p, "", 10f, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.Center, false);
            _payModeTxt.enableAutoSizing = true;
            _payModeTxt.fontSizeMin = 8f;
            _payModeTxt.fontSizeMax = 10f;
            UIFactory.SetRect(_payModeTxt.gameObject, new Vector2(0.04f, 0f), new Vector2(0.96f, 0.19f), Vector2.zero, Vector2.zero);

            _s7Warn = CreateRawImage(p, "WarnS7", _sprWarn, true);
            UIFactory.SetRect(_s7Warn.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-28, -26), new Vector2(-4, -2));
            _s7Warn.gameObject.SetActive(false);
        }

        void BuildOverlays(Transform root)
        {
            // Non-masked layer so dispatched trucks glide across stages 4-5 toward Customs gate (stage 6)
            var motionGo = new GameObject("TruckMotionLayer", typeof(RectTransform));
            motionGo.transform.SetParent(root, false);
            _truckMotionLayer = motionGo.GetComponent<RectTransform>();
            UIFactory.Stretch(motionGo);

            // Rain streaks (hidden unless rain_damage)
            for (int i = 0; i < _rainStreaks.Length; i++)
            {
                var r = UIFactory.Panel(root, $"Rain_{i}", new Color(0.55f, 0.85f, 1f, 0.35f), false).GetComponent<Image>();
                r.raycastTarget = false;
                var rt = r.rectTransform;
                rt.anchorMin = new Vector2(0.08f + i * 0.11f, 0.9f);
                rt.anchorMax = new Vector2(0.08f + i * 0.11f, 0.9f);
                rt.sizeDelta = new Vector2(2f, 26f);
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
            UIFactory.SetRect(skipPill, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-88, 4), new Vector2(88, 28));
            _skipHintTxt = UIFactory.Tmp(skipPill.transform, "", 11, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.Center, false);
            UIFactory.Stretch(_skipHintTxt.gameObject);
            _skipOverlay.SetActive(false);

            // Destroyed PHC penalty floating chip (text set via loc.txt)
            _destroyChip = UIFactory.Panel(root, "DestroyChip", UITheme.CrimsonBg, true);
            UIFactory.SetRect(_destroyChip, new Vector2(0.56f, 0.72f), new Vector2(0.68f, 0.92f), Vector2.zero, Vector2.zero);
            _destroyChipTxt = UIFactory.Tmp(_destroyChip.transform, "", 12, FontStyles.Bold, UITheme.CrimsonText, TextAlignmentOptions.Center, false);
            UIFactory.Stretch(_destroyChipTxt.gameObject);
            _destroyChip.SetActive(false);

            // Monthly P&L floating chip
            _pnlChip = UIFactory.Panel(root, "PnlChip", UITheme.CardElevated, true);
            UIFactory.SetRect(_pnlChip, new Vector2(0.42f, 0.56f), new Vector2(0.60f, 0.86f), Vector2.zero, Vector2.zero);
            _pnlChipTxt = UIFactory.Tmp(_pnlChip.transform, "", 14, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.Center, false);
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
                var txt = UIFactory.Tmp(go.transform, "", 11.5f, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.Center, false);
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
            float[] cx = { 0.06f, 0.19f, 0.41f, 0.61f, 0.73f, 0.85f, 0.95f };
            int sIdx = Mathf.Clamp(stage - 1, 0, cx.Length - 1);
            var rt = _tagRts[idx];
            rt.anchorMin = new Vector2(cx[sIdx], 0.62f);
            rt.anchorMax = new Vector2(cx[sIdx], 0.62f);
            rt.sizeDelta = new Vector2(124f, 26f);
            rt.anchoredPosition = new Vector2(0f, 0f);
            _tagStartY[idx] = 0f;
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
                if (_stageBorders[i] != null)
                    _stageBorders[i].color = active ? UITheme.Gold : UITheme.BorderSubtle;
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
            _activeEventKey = lastEventKey;

            ApplyVisualState();
        }

        void ApplyVisualState()
        {
            // S1 Orchard crates proportional to LinkedShare
            int linkedCrates = Mathf.RoundToInt(_linkedShare * CratePoolSize);
            for (int i = 0; i < CratePoolSize; i++)
                _orchardCrates[i].sprite = i < linkedCrates ? _sprCrateLinked : _sprCrateSpot;
            if (_s1MixTag != null)
            {
                int lPct = Mathf.RoundToInt(_linkedShare * 100f);
                _s1MixTag.text = $"{T("yard_tag_linked")} {lPct}% · {T("yard_tag_spot")} {100 - lPct}%";
            }
            bool s1Alert = _farmerTrustLow || _activeEventKey == Events.FarmerBreachKey;
            _s1Warn.gameObject.SetActive(s1Alert);

            // S2 Packing & Cold Storage
            _factoryImg.sprite = _expandReady ? _sprFactoryExp : _sprFactoryBase;
            _factoryImg.color = _expandPreview ? UITheme.Gold : (_expandReadyMonth > 0 && !_expandReady ? new Color(0.65f, 0.85f, 1f, 0.9f) : Color.white);
            if (_expandReady) _factoryBadgeTxt.text = T("yard_expanded_on");
            else if (_expandReadyMonth > 0) _factoryBadgeTxt.text = F("yard_building_short", _expandReadyMonth);
            else if (_expandPreview) _factoryBadgeTxt.text = T("yard_preview");
            else _factoryBadgeTxt.text = F("yard_cap_fmt", _capacity);

            _coldImg.color = _coldReady ? Color.white
                : (_coldReadyMonth > 0 ? new Color(0.55f, 0.85f, 1f, 0.8f)
                : (_coldPreview ? UITheme.Gold : new Color(1f, 1f, 1f, 0.25f)));
            _coldMist.gameObject.SetActive(_coldReady);
            if (_coldReady) _coldBadgeTxt.text = T("yard_cold_on");
            else if (_coldReadyMonth > 0) _coldBadgeTxt.text = F("yard_building_short", _coldReadyMonth);
            else if (_coldPreview) _coldBadgeTxt.text = T("yard_preview");
            else _coldBadgeTxt.text = "";

            _overloadLamp.gameObject.SetActive(_isOverload);

            // S3 Yard: exact visible trucks == _activeContainers, slots 6..7 / 8..9 locked
            _yardCountBadge.text = $"{_activeContainers} / {_maxContainers}";
            int roadTrucks = Mathf.RoundToInt(_activeContainers * _roadShare);
            for (int i = 0; i < MaxTruckPool; i++)
            {
                bool unlocked = i < _maxContainers;
                bool showTruck = unlocked && i < _activeContainers;
                _truckImages[i].gameObject.SetActive(showTruck);
                if (showTruck)
                {
                    bool isRoad = i < roadTrucks;
                    _truckImages[i].sprite = isRoad ? _sprTruckRoad : _sprTruckSea;
                    if (_truckModeTags[i] != null)
                    {
                        _truckModeTags[i].text = T(isRoad ? "yard_tag_road" : "yard_tag_sea");
                        _truckModeTags[i].color = isRoad ? UITheme.Cyan : UITheme.Emerald;
                    }
                    if (!_isDispatching)
                    {
                        _truckImages[i].color = Color.white;
                        _truckStatusLabels[i].gameObject.SetActive(false);
                        _truckSlots[i].anchoredPosition = _truckRestPos[i];
                    }
                }
                _truckSlotBg[i].color = unlocked
                    ? (showTruck ? UITheme.SlotActive : UITheme.SlotEmpty)
                    : UITheme.SlotLocked;
                _truckLockLabels[i].gameObject.SetActive(!unlocked);
                if (!unlocked)
                    _truckLockLabels[i].text = i < 7 ? $"({i + 1}) {T("yard_slot_expand")}" : T("yard_slot_reserve");
            }

            // Workers carry crate colored to dominant sourcing mix (0 workers when yard is empty)
            int activeWorkers = _activeContainers == 0 ? 0 : Mathf.Min(WorkerPoolSize, Mathf.Max(2, _activeContainers));
            for (int i = 0; i < WorkerPoolSize; i++)
            {
                _workers[i].gameObject.SetActive(i < activeWorkers);
                _workerCrates[i].sprite = (i < Mathf.RoundToInt(_linkedShare * activeWorkers)) ? _sprCrateLinked : _sprCrateSpot;
            }

            // S4 Testing station slides left (AtFarm) vs right (AfterPacking)
            _testSlideTarget = _atFarm ? 0f : 1f;
            if (UIAssets.ReducedMotion)
            {
                _testSlideCurrent = _testSlideTarget;
                ApplyTestStationPos();
            }
            _testStationTxt.text = _atFarm ? T("ui_test_farm_short") : T("ui_test_pack_short");
            _testStationRt.GetComponent<Image>().color = _atFarm ? UITheme.EmeraldDark : UITheme.Amber;
            _testStationTxt.color = _atFarm ? UITheme.TextPrimary : UITheme.TextDark;
            _s4Warn.gameObject.SetActive(_activeEventKey == "gacc_crackdown");

            // S5 Transport split
            int rdPct = Mathf.RoundToInt(_roadShare * 100f);
            int seaPct = 100 - rdPct;
            _roadPctTxt.text = $"{rdPct}%";
            _seaPctTxt.text = $"{seaPct}%";
            _roadLaneBar.color = new Color(UITheme.Cyan.r, UITheme.Cyan.g, UITheme.Cyan.b, 0.25f + 0.75f * _roadShare);
            _seaLaneBar.color = new Color(UITheme.Emerald.r, UITheme.Emerald.g, UITheme.Emerald.b, 0.25f + 0.75f * (1f - _roadShare));
            int seaLots = Mathf.Max(0, _activeContainers - roadTrucks);
            for (int i = 0; i < ShipBlockPoolSize; i++)
                _shipBlocks[i].gameObject.SetActive(i < seaLots);
            _s5Warn.gameObject.SetActive(_activeEventKey == "reefer_surge");

            // S6 Customs gate & barrier
            _gateRedLamp.color = _isRedLane ? UITheme.Crimson : UITheme.Emerald;
            _gateRedTxt.text = _isRedLane ? T("yard_red_gate") : "";
            bool isJam = _activeEventKey == "border_jam";
            for (int i = 0; i < _jamCones.Length; i++)
                _jamCones[i].gameObject.SetActive(isJam);
            _s6Warn.gameObject.SetActive(_isRedLane || isJam || _activeEventKey == "gacc_crackdown");
            if (_barrierRt != null && !_isDispatching)
                _barrierRt.localRotation = Quaternion.Euler(0, 0, _isRedLane ? 0f : 58f);

            // S7 Payment
            _payIcon.sprite = _consignment ? _sprHourglass : _sprCoin;
            _payDashArrow.gameObject.SetActive(_consignment);
            _payLockIcon.gameObject.SetActive(_forcedConsign);
            _payModeTxt.text = _consignment ? T("ui_pay_consign_short") : T("ui_pay_now_short");
            _payModeTxt.color = _forcedConsign ? UITheme.Gold : (_consignment ? UITheme.Amber : UITheme.Emerald);
            _s7Warn.gameObject.SetActive(_activeEventKey == "cny_drop" || _activeEventKey == "market_crash" || _activeEventKey == "late_payment");

            // Rain streaks
            _rainActive = _activeEventKey == "rain_damage";
            for (int i = 0; i < _rainStreaks.Length; i++)
                _rainStreaks[i].gameObject.SetActive(_rainActive);
        }

        void ApplyTestStationPos()
        {
            if (_testStationRt == null) return;
            float aMinX = Mathf.Lerp(0.04f, 0.46f, _testSlideCurrent);
            float aMaxX = aMinX + 0.50f;
            _testStationRt.anchorMin = new Vector2(aMinX, 0.12f);
            _testStationRt.anchorMax = new Vector2(aMaxX, 0.88f);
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
            if (report == null)
            {
                onComplete?.Invoke();
                return;
            }
            if (UIAssets.ReducedMotion)
            {
                onComplete?.Invoke();
                return;
            }

            _dispatchAccepted = report.Accepted;
            _dispatchRejected = report.Rejected;
            _dispatchDestroyed = report.Destroyed;
            _dispatchUnsettled = report.Unsettled;
            _dispatchMonth = report.Month;
            _onDispatchComplete = onComplete;
            _isDispatching = true;
            _dispatchTimer = 0f;
            PracticeTelemetry.RecordDispatchAnimShown();

            // Reparent active trucks into non-masked motion layer so they glide toward Customs gate
            if (_truckMotionLayer != null)
            {
                _truckMotionLayer.SetAsLastSibling();
                _skipOverlay.transform.SetAsLastSibling();
                _destroyChip.transform.SetAsLastSibling();
                _pnlChip.transform.SetAsLastSibling();
                for (int i = 0; i < _activeContainers && i < MaxTruckPool; i++)
                {
                    _truckSlots[i].SetParent(_truckMotionLayer, true);
                    _dispatchStartPos[i] = _truckSlots[i].anchoredPosition;
                    if (i < _dispatchRejected)
                    {
                        _truckImages[i].color = new Color(0.55f, 0.58f, 0.58f, 0.72f);
                        _truckStatusLabels[i].text = T("yard_truck_rejected");
                        _truckStatusLabels[i].color = UITheme.TextMuted;
                        _truckStatusLabels[i].gameObject.SetActive(true);
                    }
                    else if (i < _dispatchRejected + _dispatchDestroyed)
                    {
                        _truckImages[i].color = new Color(1f, 0.35f, 0.35f, 1f);
                        _truckStatusLabels[i].text = T("yard_truck_destroyed");
                        _truckStatusLabels[i].color = UITheme.CrimsonText;
                        _truckStatusLabels[i].gameObject.SetActive(true);
                    }
                    else
                    {
                        _truckImages[i].color = Color.white;
                        _truckStatusLabels[i].gameObject.SetActive(false);
                    }
                }
            }

            _skipOverlay.SetActive(true);
            _destroyChip.SetActive(_dispatchDestroyed > 0);
            if (_dispatchDestroyed > 0)
                _destroyChipTxt.text = F("yard_destroy_chip_fmt", 12 * _dispatchDestroyed);

            string sign = report.Profit >= 0 ? "+" : "";
            string pnlStr = sign + report.Profit.ToString("0.00", CultureInfo.InvariantCulture);
            _pnlChipTxt.text = F("yard_chip_fmt", pnlStr);
            _pnlChipTxt.color = report.Profit >= 0 ? UITheme.Emerald : UITheme.CrimsonText;
            _pnlChip.SetActive(false);

            if (_dispatchUnsettled && _barrierRt != null)
                _barrierRt.localRotation = Quaternion.Euler(0, 0, -4f);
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
            for (int i = 0; i < MaxTruckPool; i++)
            {
                if (_truckSlots[i].parent != _truckSlotBg[i].transform)
                {
                    _truckSlots[i].SetParent(_truckSlotBg[i].transform, false);
                    UIFactory.SetRect(_truckSlots[i].gameObject, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.96f), Vector2.zero, Vector2.zero);
                }
                _truckImages[i].color = Color.white;
                _truckStatusLabels[i].gameObject.SetActive(false);
                _truckSlots[i].anchoredPosition = _truckRestPos[i];
            }

            var cb = _onDispatchComplete;
            _onDispatchComplete = null;
            cb?.Invoke();
        }

        void Update()
        {
            if (_rootRt == null) return;
            float dt = Time.unscaledDeltaTime;
            _clock += dt;

            // Smooth test station slide
            if (Mathf.Abs(_testSlideCurrent - _testSlideTarget) > 0.002f)
            {
                _testSlideCurrent = UIAssets.ReducedMotion ? _testSlideTarget : Mathf.Lerp(_testSlideCurrent, _testSlideTarget, Mathf.Clamp01(dt * 12f));
                ApplyTestStationPos();
            }

            if (!UIAssets.ReducedMotion)
            {
                // Animate workers bobbing/flipping/tilting (patrol strictly within ordered trucks 0..n-1)
                float speed = _isOverload ? 2.4f : 1.15f;
                float yardW = _yardArea != null && _yardArea.rect.width > 40f ? _yardArea.rect.width - 36f : 320f;
                int patrolCols = Mathf.Clamp(_activeContainers, 1, 5);
                float maxPatrolX = Mathf.Max(28f, yardW * (patrolCols / 5f) - 18f);
                for (int i = 0; i < WorkerPoolSize; i++)
                {
                    if (!_workers[i].gameObject.activeSelf) continue;
                    float wave = Mathf.Sin(_clock * speed + _workerPhase[i]);
                    float cos = Mathf.Cos(_clock * speed + _workerPhase[i]);
                    float normX = 0.5f + 0.45f * wave;
                    float bobY = Mathf.Abs(Mathf.Sin(_clock * speed * 4f + _workerPhase[i])) * 4f;
                    // Send 1-2 workers to the lower truck row when >5 containers are active
                    float laneY = (_activeContainers > 5 && i >= 4) ? -22f : 0f;
                    _workers[i].anchoredPosition = new Vector2(14f + normX * maxPatrolX, laneY + bobY);
                    _workers[i].localScale = new Vector3(cos >= 0f ? 1f : -1f, 1f, 1f);
                    _workers[i].localRotation = Quaternion.Euler(0, 0, Mathf.Sin(_clock * speed * 4f + _workerPhase[i]) * 5f);
                }

                // Cargo ship gentle bobbing
                if (_shipRt != null)
                {
                    float sway = Mathf.Sin(_clock * 1.4f) * 3f;
                    _shipRt.anchoredPosition = new Vector2(_shipBasePos.x, _shipBasePos.y + sway);
                    _shipRt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(_clock * 1.1f) * 1.8f);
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
                if (_isRedLane && _gateRedLamp != null)
                {
                    float blink = Mathf.Sin(_clock * 6f) > 0f ? 1f : 0.30f;
                    _gateRedLamp.color = new Color(UITheme.Crimson.r, UITheme.Crimson.g, UITheme.Crimson.b, blink);
                }

                // Rain overlay animation
                if (_rainActive)
                {
                    for (int i = 0; i < _rainStreaks.Length; i++)
                    {
                        float y = 0.95f - ((_clock * 1.8f + i * 0.23f) % 0.95f);
                        var amin = _rainStreaks[i].anchorMin;
                        amin.y = y;
                        _rainStreaks[i].anchorMin = amin;
                        _rainStreaks[i].anchorMax = amin;
                    }
                }
            }

            // Update pooled floating delta tags
            for (int i = 0; i < FloatingTagPoolSize; i++)
            {
                if (_tagTimers[i] <= 0f) continue;
                if (UIAssets.ReducedMotion)
                {
                    _tagTimers[i] = 0f;
                    _tagGos[i].SetActive(false);
                    continue;
                }
                _tagTimers[i] -= dt;
                if (_tagTimers[i] <= 0f)
                {
                    _tagGos[i].SetActive(false);
                    continue;
                }
                float progress = 1f - (_tagTimers[i] / 0.95f);
                _tagRts[i].anchoredPosition = new Vector2(0f, _tagStartY[i] + progress * 34f);
                _tagGroups[i].alpha = progress < 0.6f ? 1f : Mathf.Clamp01(1f - (progress - 0.6f) / 0.4f);
            }

            // Close-month dispatch animation
            if (_isDispatching)
            {
                _dispatchTimer += dt;
                float t = Mathf.Clamp01(_dispatchTimer / DispatchDuration);
                float ease = 1f - (1f - t) * (1f - t);

                if (_dispatchUnsettled)
                {
                    float shake = Mathf.Sin(t * 28f) * (1f - t) * 5f;
                    for (int i = 0; i < _activeContainers && i < MaxTruckPool; i++)
                        _truckSlots[i].anchoredPosition = _dispatchStartPos[i] + new Vector2(shake, 0f);
                }
                else
                {
                    for (int i = 0; i < _activeContainers && i < MaxTruckPool; i++)
                    {
                        float xShift;
                        if (i < _dispatchRejected) xShift = -Mathf.Lerp(0f, 36f, ease);
                        else if (i < _dispatchRejected + _dispatchDestroyed) xShift = Mathf.Lerp(0f, 90f, Mathf.Clamp01(ease * 1.4f));
                        else xShift = Mathf.Lerp(0f, 380f, ease);
                        _truckSlots[i].anchoredPosition = _dispatchStartPos[i] + new Vector2(xShift, 0f);
                    }
                }

                if (t >= 0.45f && !_pnlChip.activeSelf)
                    _pnlChip.SetActive(true);

                if (_dispatchTimer >= DispatchDuration)
                    FinishDispatch();
            }
        }
    }
}
