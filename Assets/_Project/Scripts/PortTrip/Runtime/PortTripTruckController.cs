using System;
using System.Collections.Generic;
using Game.PortTrip.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.PortTrip.Runtime
{
    public sealed class PortTripTrailerMarker : MonoBehaviour
    {
        public PortTripTruckController Owner;
    }

    /// <summary>控制蓝白牵引车和二十英尺冷藏半挂车的物理与显示。</summary>
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public sealed class PortTripTruckController : MonoBehaviour
    {
        public float MaxForwardSpeed = 25.0f;   // 直线最高时速九十公里
        public float MaxReverseSpeed = 6.5f;    // 倒车最高时速约二十三公里
        public float Acceleration = 11.5f;      // 随车速衰减的起步加速度
        public float BrakeDecel = 12.0f;        // 与物理参数一致的渐进制动减速度
        public float TurnRateDeg = 112f;        // 备用属性
        public float WheelRadius = TruckRigGeometry.WheelRadius;

        public TruckPhysicsParams PhysicsParams { get; } = new TruckPhysicsParams();
        public TruckPhysicsState PhysicsState;
        public float CurrentSteerDeg => PhysicsState.SteerAngleDeg;
        public float ArticulationAngleDeg => PhysicsState.ArticulationAngleDeg;
        public int JackknifeWarningLevel => PhysicsState.JackknifeWarningLevel;
        public bool IsBraking { get; private set; }
        public bool IsReversing { get; private set; }
        public bool UseKinematicBicycle = true;

        // 挂车在世界坐标中的位置和朝向
        public Transform TrailerTransform => _trailerRoot;
        public Transform TrailerVisualTransform => _trailerVisualRoot;
        public Vector3 TrailerWorldCenter { get; private set; }
        public Vector3 TrailerRearPos { get; private set; }
        public Vector3 HitchWorldPos { get; private set; }
        public float TrailerYawDeg { get; private set; }
        public int TrailerCollisionCount { get; private set; }

        // 货物动画状态
        public CargoStage CurrentCargoStage { get; private set; } = CargoStage.Empty;
        public bool IsCargoAnimating => _cargoAnimActive;
        public string ActiveCargoAnimLabelKey { get; private set; } = "";

        // 可行驶区域边界
        public float BoundsMinX = -63.5f;
        public float BoundsMaxX = 63.5f;
        public float BoundsMinZ = -41.5f;
        public float BoundsMaxZ = 41.5f;

        public MultiTouchControlState TouchState { get; } = new MultiTouchControlState();
        public float CurrentSpeed { get; private set; }
        public float ForwardSpeed { get; private set; }
        public bool IsPaused { get; set; }

        public event Action<string> OnPhysicalCollision;
        public event Action<string> OnWallSeparated;
        public event Action OnUnstuckUsed;
        public event Action OnManualInputDuringAutoDrive;
        public event Action OnCargoAnimCompleted;

        string _activeContactWall = "";
        float _lastWallContactTime = -100f;
        Vector3 _lastWallContactPos;
        float _collisionYieldTimer;
        Vector3 _deflectVel;

        Rigidbody _rb;
        Transform _visualTiltRoot;
        float _previousArticulationAngleDeg;
        float _currentArticulationAngleDeg;
        Transform _trailerRoot;
        Transform _trailerVisualRoot;
        Rigidbody _trailerRb;
        BoxCollider _trailerCol;
        Material _tailMat;
        Color _tailBaseColor;
        readonly List<Transform> _allWheels = new List<Transform>();
        readonly List<Transform> _frontWheelPivots = new List<Transform>();
        readonly List<Transform> _trailerWheels = new List<Transform>();

        // 冷藏箱动画对象
        Transform _doorLeftPivot, _doorRightPivot;
        GameObject _sealGroup, _sealStrapGroup, _sealBeaconObj;
        readonly List<Transform> _crateItems = new List<Transform>();
        Renderer _cabRenderer;
        Color _cabBaseColor;
        float _flashTimer;
        float _steerVisual;
        float _wheelAngle;
        bool _built;

        // 归一化装货动画进度
        bool _cargoAnimActive;
        float _cargoAnimTime;
        float _cargoAnimDur;
        CargoStage _cargoAnimTargetStage;
        float _doorOpenAngleDeg = 0f; // 仅在停车装卸时允许打开后门。
        public float RearDoorOpenAngleDeg => Mathf.Abs(_doorOpenAngleDeg);
        float _lastTrailerHitTime = -100f;
        readonly Collider[] _overlapBuf = new Collider[16];

        // 自动驾驶的外部输入接口
        public bool UseExternalOverride;
        public bool ExternalOverrideIsAutoDrive;
        public float OverrideThrottle;
        public float OverrideSteer;
        public bool OverrideBrake;
        public Action<float> FixedUpdateAutoDriveHook;

        // 使用物理状态，避免读取滞后的插值位置。
        public Vector3 PhysicsPosition => _rb != null ? _rb.position : transform.position;
        public Quaternion PhysicsRotation => _rb != null ? _rb.rotation : transform.rotation;

        Vector3 _spawnPos;
        Quaternion _spawnRot;
        Vector3[] _roadRecoveryPoints;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            ConfigureRigidbody();
        }

        void ConfigureRigidbody()
        {
            _rb.mass = 3200f;
            _rb.drag = 0f;
            _rb.angularDrag = 0f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.constraints = RigidbodyConstraints.FreezeRotationX
                            | RigidbodyConstraints.FreezeRotationZ
                            | RigidbodyConstraints.FreezePositionY;
            _rb.centerOfMass = new Vector3(0f, 0.58f, 0f);
        }

        public void SyncPhysicsParamsFromFields()
        {
            PhysicsParams.MaxForwardSpeed = MaxForwardSpeed;
            PhysicsParams.MaxReverseSpeed = MaxReverseSpeed;
            PhysicsParams.Acceleration = Acceleration;
            PhysicsParams.BrakeDecel = BrakeDecel;
            PhysicsParams.WheelRadiusMeters = WheelRadius;
        }

        public void Initialize(Vector3 spawnPos, Quaternion spawnRot, Vector3[] recoveryPoints, Material stdTemplate)
        {
            _spawnPos = spawnPos;
            _spawnRot = spawnRot;
            _roadRecoveryPoints = recoveryPoints;
            if (!_built) BuildRigVisuals(stdTemplate);
            ResetTruck();
        }

        void BuildRigVisuals(Material stdTemplate)
        {
            _built = true;
            var col = GetComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.35f, 0.25f);
            col.size = new Vector3(2.35f, 2.5f, 5.1f);

            Material MakeMat(Color c, float smoothness = 0.35f, float metallic = 0.08f, Texture2D tex = null)
            {
                var m = stdTemplate != null ? new Material(stdTemplate) : new Material(Shader.Find("Standard") ?? Shader.Find("Diffuse"));
                m.color = c;
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
                if (tex != null) m.mainTexture = tex;
                return m;
            }

            // 蓝白配色
            var cabWhiteMat = MakeMat(new Color(0.96f, 0.98f, 1.00f), 0.62f, 0.14f);  // 珠光白驾驶室
            var brandBlueMat = MakeMat(new Color(0.08f, 0.38f, 0.78f), 0.55f, 0.16f); // 钴蓝色装饰
            var goldTrimMat = MakeMat(new Color(0.95f, 0.72f, 0.14f), 0.52f, 0.18f);  // 金色细条纹
            var emeraldMat = MakeMat(new Color(0.08f, 0.58f, 0.40f), 0.45f, 0.08f);   // 绿色封签和徽章
            var chassisMat = MakeMat(new Color(0.18f, 0.21f, 0.25f), 0.25f, 0.28f);
            var glassMat = MakeMat(new Color(0.56f, 0.84f, 0.97f), 0.90f, 0.20f);
            var rubberMat = MakeMat(new Color(0.13f, 0.14f, 0.16f), 0.15f, 0f);
            var rimMat = MakeMat(new Color(0.84f, 0.87f, 0.90f), 0.72f, 0.65f);
            var reeferBodyMat = MakeMat(new Color(0.94f, 0.97f, 0.99f), 0.42f, 0.06f); // 白色隔热冷藏箱
            var interiorMat = MakeMat(new Color(0.76f, 0.82f, 0.86f), 0.20f, 0.04f);  // 冷色铝制内壁
            var floorMat = MakeMat(new Color(0.52f, 0.56f, 0.60f), 0.25f, 0.15f);
            var lightMat = MakeMat(new Color(1.0f, 0.96f, 0.76f), 0.8f, 0f);
            lightMat.EnableKeyword("_EMISSION");
            lightMat.SetColor("_EmissionColor", new Color(0.95f, 0.88f, 0.5f) * 0.65f);
            var tailMat = MakeMat(new Color(0.90f, 0.18f, 0.16f), 0.6f, 0f);
            tailMat.EnableKeyword("_EMISSION");
            _tailBaseColor = new Color(0.35f, 0.04f, 0.04f);
            tailMat.SetColor("_EmissionColor", _tailBaseColor);
            _tailMat = tailMat;
            var crateMat = MakeMat(Color.white, 0.22f, 0f, PortTripTextures.CreateCrateTex());
            var durianFruitMat = MakeMat(new Color(0.95f, 0.80f, 0.16f), 0.25f, 0f);
            var sealBadgeMat = MakeMat(new Color(0.14f, 0.92f, 0.52f), 0.55f, 0.06f);
            sealBadgeMat.EnableKeyword("_EMISSION");
            sealBadgeMat.SetColor("_EmissionColor", new Color(0.10f, 0.85f, 0.48f) * 0.78f);

            _cabBaseColor = cabWhiteMat.color;

            // 牵引车
            var body = new GameObject("TruckVisual");
            body.transform.SetParent(transform, false);

            var shadowGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadowGo.name = "TruckContactShadow";
            var shCol = shadowGo.GetComponent<Collider>();
            if (shCol != null) { shCol.enabled = false; DestroyImmediate(shCol); }
            shadowGo.transform.SetParent(body.transform, false);
            shadowGo.transform.localPosition = new Vector3(0f, 0.08f, 0.15f);
            shadowGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadowGo.transform.localScale = new Vector3(3.2f, 6.0f, 1f);
            var shMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent"));
            shMat.mainTexture = PortTripTextures.CreateContactShadowTex();
            shMat.color = new Color(0f, 0f, 0f, 0.44f);
            var shRend = shadowGo.GetComponent<Renderer>();
            shRend.sharedMaterial = shMat;
            shRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shRend.receiveShadows = false;

            _visualTiltRoot = new GameObject("SuspensionBody").transform;
            _visualTiltRoot.SetParent(body.transform, false);
            _visualTiltRoot.localPosition = new Vector3(0f, 0.58f, 0f); // 以底盘重心为旋转中心。
            var bp = new GameObject("SuspensionParts").transform;
            bp.SetParent(_visualTiltRoot, false);
            bp.localPosition = new Vector3(0f, -0.58f, 0f);

            void RigPart(Transform parent, string name, RigBox box, Material material) =>
                Part(parent, name, PrimitiveType.Cube, new Vector3(box.X, box.Y, box.Z),
                     new Vector3(box.Width, box.Height, box.Length), material);

            var frame = body.transform;
            RigPart(frame, "Chassis", TruckRigGeometry.Chassis, chassisMat);
            Part(frame, "BumperF", PrimitiveType.Cube, new Vector3(0f, 0.56f, 2.58f), new Vector3(2.28f, 0.32f, 0.24f), brandBlueMat);
            Part(frame, "BumperGold", PrimitiveType.Cube, new Vector3(0f, 0.42f, 2.66f), new Vector3(2.00f, 0.10f, 0.12f), goldTrimMat);
            Part(frame, "BumperR", PrimitiveType.Cube, new Vector3(0f, 0.52f, -2.50f), new Vector3(2.15f, 0.22f, 0.18f), chassisMat);
            // 侧裙从转向轮扫掠范围前方开始。
            Part(bp, "CabLowerNose", PrimitiveType.Cube, new Vector3(0f, 0.86f, 2.32f), new Vector3(1.54f, 0.36f, 0.28f), brandBlueMat);
            // 抬高前轮拱和后挡泥板以避开轮胎。
            Part(bp, "CabArchSkirtL", PrimitiveType.Cube, new Vector3(-1.12f, 0.99f, 1.62f), new Vector3(0.50f, 0.07f, 1.18f), brandBlueMat);
            Part(bp, "CabArchSkirtR", PrimitiveType.Cube, new Vector3( 1.12f, 0.99f, 1.62f), new Vector3(0.50f, 0.07f, 1.18f), brandBlueMat);
            foreach (int side in new[] { -1, 1 })
            {
                RigPart(frame, side < 0 ? "FenderL" : "FenderR", TruckRigGeometry.Fender(side), brandBlueMat);
                Part(frame, "FenderPost", PrimitiveType.Cube, new Vector3(side * 0.54f, 0.83f, TruckRigGeometry.RearAxleZ), new Vector3(0.08f, 0.24f, 0.12f), chassisMat);
                Part(frame, "FenderStay", PrimitiveType.Cube, new Vector3(side * 0.72f, 0.95f, TruckRigGeometry.RearAxleZ), new Vector3(0.40f, 0.04f, 0.12f), chassisMat);
            }
            // 鞍座连接板与牵引销贴合。
            Part(frame, "FifthWheelPlate", PrimitiveType.Cylinder, new Vector3(0f, 0.80f, PhysicsParams.HitchLocalZ), new Vector3(0.96f, 0.06f, 0.96f), chassisMat);
            Part(frame, "KingpinRing", PrimitiveType.Cylinder, new Vector3(0f, 0.89f, PhysicsParams.HitchLocalZ), new Vector3(0.36f, 0.03f, 0.36f), goldTrimMat);

            // 驾驶室主体高于前轮。
            var cab = Part(bp, "Cab", PrimitiveType.Cube, new Vector3(0f, 1.82f, 1.52f), new Vector3(2.24f, 1.60f, 1.88f), cabWhiteMat);
            _cabRenderer = cab.GetComponent<Renderer>();
            Part(bp, "CabBlueStripe", PrimitiveType.Cube, new Vector3(0f, 1.24f, 1.52f), new Vector3(2.28f, 0.32f, 1.92f), brandBlueMat);
            Part(bp, "CabGoldPinstripe", PrimitiveType.Cube, new Vector3(0f, 1.44f, 1.52f), new Vector3(2.30f, 0.08f, 1.94f), goldTrimMat);
            // 蓝色车顶导流罩和金色顶饰
            Part(bp, "CabRoofFairing", PrimitiveType.Cube, new Vector3(0f, 2.82f, 1.24f), new Vector3(2.08f, 0.42f, 1.38f), brandBlueMat);
            Part(bp, "CabRoofGold", PrimitiveType.Cube, new Vector3(0f, 3.05f, 1.32f), new Vector3(1.40f, 0.08f, 0.90f), goldTrimMat);
            // 驾驶室门侧徽章
            Part(bp, "DoorBadgeL", PrimitiveType.Cube, new Vector3(-1.14f, 1.28f, 1.44f), new Vector3(0.05f, 0.26f, 0.68f), emeraldMat);
            Part(bp, "DoorBadgeR", PrimitiveType.Cube, new Vector3( 1.14f, 1.28f, 1.44f), new Vector3(0.05f, 0.26f, 0.68f), emeraldMat);

            // 挡风玻璃和侧窗
            Part(bp, "Windshield", PrimitiveType.Cube, new Vector3(0f, 2.02f, 2.47f), new Vector3(1.92f, 0.68f, 0.06f), glassMat);
            Part(bp, "SideWinL", PrimitiveType.Cube, new Vector3(-1.13f, 2.00f, 1.70f), new Vector3(0.06f, 0.58f, 1.04f), glassMat);
            Part(bp, "SideWinR", PrimitiveType.Cube, new Vector3( 1.13f, 2.00f, 1.70f), new Vector3(0.06f, 0.58f, 1.04f), glassMat);
            // 车灯、格栅与后视镜
            Part(bp, "HeadlightL", PrimitiveType.Cube, new Vector3(-0.80f, 1.16f, 2.49f), new Vector3(0.40f, 0.22f, 0.08f), lightMat);
            Part(bp, "HeadlightR", PrimitiveType.Cube, new Vector3( 0.80f, 1.16f, 2.49f), new Vector3(0.40f, 0.22f, 0.08f), lightMat);
            Part(bp, "Grill", PrimitiveType.Cube, new Vector3(0f, 1.18f, 2.48f), new Vector3(1.02f, 0.34f, 0.06f), chassisMat);
            Part(bp, "GrillEmblem", PrimitiveType.Cube, new Vector3(0f, 1.20f, 2.52f), new Vector3(0.32f, 0.14f, 0.05f), goldTrimMat);
            Part(bp, "MirrorL", PrimitiveType.Cube, new Vector3(-1.32f, 2.00f, 2.18f), new Vector3(0.14f, 0.42f, 0.18f), chassisMat);
            Part(bp, "MirrorR", PrimitiveType.Cube, new Vector3( 1.32f, 2.00f, 2.18f), new Vector3(0.14f, 0.42f, 0.18f), chassisMat);
            // 驾驶室后方的双排气管
            Part(bp, "ExhaustL", PrimitiveType.Cylinder, new Vector3(-1.02f, 2.18f, 0.48f), new Vector3(0.14f, 0.92f, 0.14f), rimMat);
            Part(bp, "ExhaustR", PrimitiveType.Cylinder, new Vector3( 1.02f, 2.18f, 0.48f), new Vector3(0.14f, 0.92f, 0.14f), rimMat);

            // 牵引车四轮，前轮分别设置转向轴。
            Vector3[] wheelOffsets =
            {
                new Vector3(-TruckRigGeometry.HalfTrack, WheelRadius, TruckRigGeometry.FrontAxleZ),
                new Vector3( TruckRigGeometry.HalfTrack, WheelRadius, TruckRigGeometry.FrontAxleZ),
                new Vector3(-TruckRigGeometry.HalfTrack, WheelRadius, TruckRigGeometry.RearAxleZ),
                new Vector3( TruckRigGeometry.HalfTrack, WheelRadius, TruckRigGeometry.RearAxleZ),
            };
            for (int i = 0; i < 4; i++)
            {
                var pivot = new GameObject($"WheelPivot_{i}").transform;
                pivot.SetParent(body.transform, false);
                pivot.localPosition = wheelOffsets[i];
                if (i < 2) _frontWheelPivots.Add(pivot);

                var wheelSpin = new GameObject($"WheelSpin_{i}").transform;
                wheelSpin.SetParent(pivot, false);
                _allWheels.Add(wheelSpin);
                BuildWheelMesh(wheelSpin, WheelRadius, TruckRigGeometry.TireHalfWidth, rubberMat, rimMat);
            }

            // 二十英尺铰接冷藏挂车
            var trGo = new GameObject("ReeferTrailer20ft");
            var marker = trGo.AddComponent<PortTripTrailerMarker>();
            marker.Owner = this;
            _trailerRoot = trGo.transform;

            // 使用运动学刚体避免移动静态碰撞体。
            _trailerRb = trGo.AddComponent<Rigidbody>();
            _trailerRb.isKinematic = true;
            _trailerRb.useGravity = false;
            _trailerRb.interpolation = RigidbodyInterpolation.None;

            _trailerCol = trGo.AddComponent<BoxCollider>();
            // 挂车局部原点位于货箱中心。
            float tLen = PhysicsParams.TrailerLengthMeters;
            float tWid = PhysicsParams.TrailerWidthMeters;
            _trailerCol.center = new Vector3(0f, 2.20f, 0f);
            _trailerCol.size = new Vector3(tWid, 2.50f, tLen);
            // 鞍座与冷藏挂车的牵引销连接区
            Physics.IgnoreCollision(col, _trailerCol, true);

            // 在帧末独立更新显示对象以保持连接。
            var trVisGo = new GameObject("TrailerVisual");
            trVisGo.transform.SetParent(_trailerRoot, false);
            _trailerVisualRoot = trVisGo.transform;

            // 挂车下方的地面阴影
            var trShadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            trShadow.name = "TrailerContactShadow";
            var trShCol = trShadow.GetComponent<Collider>();
            if (trShCol != null) { trShCol.enabled = false; DestroyImmediate(trShCol); }
            trShadow.transform.SetParent(_trailerVisualRoot, false);
            trShadow.transform.localPosition = new Vector3(0f, 0.075f, 0f);
            trShadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            trShadow.transform.localScale = new Vector3(3.3f, 7.2f, 1f);
            var trShRend = trShadow.GetComponent<Renderer>();
            trShRend.sharedMaterial = shMat;
            trShRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trShRend.receiveShadows = false;

            // 收窄平板钢架以避开双轴轮胎。
            float trailerAxleLocalZ = PhysicsParams.TrailerKingpinToCenter - PhysicsParams.TrailerKingpinToAxle; // 后移二点二五米
            RigPart(_trailerVisualRoot, "TrailerFrame", TruckRigGeometry.Frame(PhysicsParams), chassisMat);
            RigPart(_trailerVisualRoot, "TrailerBolster", TruckRigGeometry.Bolster(PhysicsParams), chassisMat);
            Part(_trailerVisualRoot, "TrailerKingpinPin", PrimitiveType.Cylinder, new Vector3(0f, 0.95f, PhysicsParams.TrailerKingpinToCenter), new Vector3(0.24f, 0.09f, 0.24f), rimMat);
            Part(_trailerVisualRoot, "TrailerFenderL", PrimitiveType.Cube, new Vector3(-1.14f, 0.98f, trailerAxleLocalZ), new Vector3(0.50f, 0.08f, 2.26f), brandBlueMat);
            Part(_trailerVisualRoot, "TrailerFenderR", PrimitiveType.Cube, new Vector3( 1.14f, 0.98f, trailerAxleLocalZ), new Vector3(0.50f, 0.08f, 2.26f), brandBlueMat);
            Part(_trailerVisualRoot, "TrailerBumperR", PrimitiveType.Cube, new Vector3(0f, 0.72f, -tLen * 0.5f - 0.06f), new Vector3(2.38f, 0.22f, 0.18f), brandBlueMat);
            Part(_trailerVisualRoot, "TrailerTaillightL", PrimitiveType.Cube, new Vector3(-0.88f, 0.76f, -tLen * 0.5f - 0.16f), new Vector3(0.42f, 0.18f, 0.08f), tailMat);
            Part(_trailerVisualRoot, "TrailerTaillightR", PrimitiveType.Cube, new Vector3( 0.88f, 0.76f, -tLen * 0.5f - 0.16f), new Vector3(0.42f, 0.18f, 0.08f), tailMat);

            // 阶梯式车架上方的中空货箱。
            float wallT = 0.12f;
            float boxH = 2.40f;
            var floor = TruckRigGeometry.Floor(PhysicsParams);
            float floorY = floor.Y;
            float midY = floorY + boxH * 0.5f;
            RigPart(_trailerVisualRoot, "BoxFloor", floor, floorMat);
            Part(_trailerVisualRoot, "BoxRoof", PrimitiveType.Cube, new Vector3(0f, floorY + boxH, 0f), new Vector3(tWid, 0.14f, tLen), reeferBodyMat);
            Part(_trailerVisualRoot, "BoxFrontWall", PrimitiveType.Cube, new Vector3(0f, midY, tLen * 0.5f - wallT * 0.5f), new Vector3(tWid, boxH, wallT), reeferBodyMat);
            Part(_trailerVisualRoot, "BoxWallL", PrimitiveType.Cube, new Vector3(-tWid * 0.5f + wallT * 0.5f, midY, 0f), new Vector3(wallT, boxH, tLen), reeferBodyMat);
            Part(_trailerVisualRoot, "BoxWallR", PrimitiveType.Cube, new Vector3( tWid * 0.5f - wallT * 0.5f, midY, 0f), new Vector3(wallT, boxH, tLen), reeferBodyMat);
            // 开门时可见的内衬包边
            Part(_trailerVisualRoot, "InnerLinerL", PrimitiveType.Cube, new Vector3(-tWid * 0.5f + 0.14f, midY, 0f), new Vector3(0.04f, boxH - 0.25f, tLen - 0.3f), interiorMat);
            Part(_trailerVisualRoot, "InnerLinerR", PrimitiveType.Cube, new Vector3( tWid * 0.5f - 0.14f, midY, 0f), new Vector3(0.04f, boxH - 0.25f, tLen - 0.3f), interiorMat);
            // 车厢外部蓝金条纹
            Part(_trailerVisualRoot, "SideStripeL", PrimitiveType.Cube, new Vector3(-tWid * 0.5f - 0.02f, 2.13f, 0f), new Vector3(0.05f, 0.44f, tLen - 0.16f), brandBlueMat);
            Part(_trailerVisualRoot, "SideStripeR", PrimitiveType.Cube, new Vector3( tWid * 0.5f + 0.02f, 2.13f, 0f), new Vector3(0.05f, 0.44f, tLen - 0.16f), brandBlueMat);
            Part(_trailerVisualRoot, "SideGoldL", PrimitiveType.Cube, new Vector3(-tWid * 0.5f - 0.03f, 1.80f, 0f), new Vector3(0.04f, 0.10f, tLen - 0.16f), goldTrimMat);
            Part(_trailerVisualRoot, "SideGoldR", PrimitiveType.Cube, new Vector3( tWid * 0.5f + 0.03f, 1.80f, 0f), new Vector3(0.04f, 0.10f, tLen - 0.16f), goldTrimMat);
            // 货箱前侧的制冷机组
            Part(_trailerVisualRoot, "ReeferUnit", PrimitiveType.Cube, new Vector3(0f, 2.46f, tLen * 0.5f + 0.26f), new Vector3(1.88f, 1.65f, 0.46f), brandBlueMat);
            Part(_trailerVisualRoot, "ReeferVent", PrimitiveType.Cube, new Vector3(0f, 2.80f, tLen * 0.5f + 0.50f), new Vector3(1.32f, 0.72f, 0.06f), chassisMat);
            Part(_trailerVisualRoot, "ReeferUnitCap", PrimitiveType.Cube, new Vector3(0f, 3.32f, tLen * 0.5f + 0.26f), new Vector3(1.94f, 0.14f, 0.50f), goldTrimMat);

            // 货箱内分层排列的榴莲箱
            _crateItems.Clear();
            for (int row = 0; row < 2; row++)
            for (int layer = 0; layer < 2; layer++)
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.52f;
                float y = floorY + 0.48f + layer * 0.86f;
                float z = 1.45f - row * 1.95f;
                var cr = Part(_trailerVisualRoot, $"ReeferCrate_{row}_{layer}_{side}", PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(0.92f, 0.78f, 1.52f), crateMat);
                // 上层金色榴莲标记
                if (layer == 1)
                    Part(cr.transform, "FruitTop", PrimitiveType.Sphere, new Vector3(0f, 0.52f, 0f), new Vector3(0.55f, 0.42f, 0.42f), durianFruitMat);
                _crateItems.Add(cr.transform);
            }

            // 向外打开的铰链式后门
            _doorLeftPivot = new GameObject("RearDoorLeftPivot").transform;
            _doorLeftPivot.SetParent(_trailerVisualRoot, false);
            _doorLeftPivot.localPosition = new Vector3(-tWid * 0.5f + 0.06f, midY, -tLen * 0.5f);
            Part(_doorLeftPivot, "DoorLPanel", PrimitiveType.Cube, new Vector3(tWid * 0.25f - 0.03f, 0f, -0.05f), new Vector3(tWid * 0.48f, boxH - 0.12f, 0.09f), reeferBodyMat);
            Part(_doorLeftPivot, "DoorLStripe", PrimitiveType.Cube, new Vector3(tWid * 0.25f - 0.03f, -0.18f, -0.10f), new Vector3(tWid * 0.46f, 0.40f, 0.04f), brandBlueMat);

            _doorRightPivot = new GameObject("RearDoorRightPivot").transform;
            _doorRightPivot.SetParent(_trailerVisualRoot, false);
            _doorRightPivot.localPosition = new Vector3(tWid * 0.5f - 0.06f, midY, -tLen * 0.5f);
            Part(_doorRightPivot, "DoorRPanel", PrimitiveType.Cube, new Vector3(-tWid * 0.25f + 0.03f, 0f, -0.05f), new Vector3(tWid * 0.48f, boxH - 0.12f, 0.09f), reeferBodyMat);
            Part(_doorRightPivot, "DoorRStripe", PrimitiveType.Cube, new Vector3(-tWid * 0.25f + 0.03f, -0.18f, -0.10f), new Vector3(tWid * 0.46f, 0.40f, 0.04f), brandBlueMat);

            // 检疫封签锁扣与绑带
            _sealGroup = new GameObject("CargoSealRear");
            _sealGroup.transform.SetParent(_trailerVisualRoot, false);
            Part(_sealGroup.transform, "SealLatchPlate", PrimitiveType.Cube, new Vector3(0f, 2.10f, -tLen * 0.5f - 0.18f), new Vector3(0.68f, 0.92f, 0.10f), emeraldMat);
            Part(_sealGroup.transform, "SealLockTag", PrimitiveType.Cube, new Vector3(0f, 2.06f, -tLen * 0.5f - 0.26f), new Vector3(0.38f, 0.44f, 0.08f), goldTrimMat);
            Part(_sealGroup.transform, "SealGlowDot", PrimitiveType.Sphere, new Vector3(0f, 2.42f, -tLen * 0.5f - 0.25f), Vector3.one * 0.28f, sealBadgeMat);

            _sealStrapGroup = new GameObject("CargoSealStraps");
            _sealStrapGroup.transform.SetParent(_trailerVisualRoot, false);
            Part(_sealStrapGroup.transform, "SealStrap1", PrimitiveType.Cube, new Vector3(0f, midY, -0.95f), new Vector3(tWid + 0.12f, boxH + 0.18f, 0.20f), goldTrimMat);
            Part(_sealStrapGroup.transform, "SealStrap2", PrimitiveType.Cube, new Vector3(0f, midY, 0.95f), new Vector3(tWid + 0.12f, boxH + 0.18f, 0.20f), goldTrimMat);
            Part(_sealStrapGroup.transform, "SealRearBar", PrimitiveType.Cube, new Vector3(0f, floorY + boxH + 0.12f, -tLen * 0.5f + 0.25f), new Vector3(tWid * 0.85f, 0.14f, 0.30f), emeraldMat);

            _sealBeaconObj = new GameObject("SealRoofBadge");
            _sealBeaconObj.transform.SetParent(_trailerVisualRoot, false);
            Part(_sealBeaconObj.transform, "BeaconDisc", PrimitiveType.Cylinder, new Vector3(0f, floorY + boxH + 0.20f, -1.65f), new Vector3(0.86f, 0.12f, 0.86f), sealBadgeMat);

            // 与挂车后轴对齐的四个车轮
            Vector3[] trWheelOffsets =
            {
                new Vector3(-1.14f, WheelRadius, trailerAxleLocalZ + 0.55f),
                new Vector3( 1.14f, WheelRadius, trailerAxleLocalZ + 0.55f),
                new Vector3(-1.14f, WheelRadius, trailerAxleLocalZ - 0.55f),
                new Vector3( 1.14f, WheelRadius, trailerAxleLocalZ - 0.55f),
            };
            for (int i = 0; i < trWheelOffsets.Length; i++)
            {
                var ws = new GameObject($"TrailerWheel_{i}").transform;
                ws.SetParent(_trailerVisualRoot, false);
                ws.localPosition = trWheelOffsets[i];
                _trailerWheels.Add(ws);
                BuildWheelMesh(ws, WheelRadius, TruckRigGeometry.TireHalfWidth, rubberMat, rimMat);
            }

            SetCargoStage(CargoStage.Empty, animate: false);
        }

        static void BuildWheelMesh(Transform parent, float radius, float halfWidth, Material rubberMat, Material rimMat)
        {
            var tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tire.name = "Tire";
            Destroy(tire.GetComponent<Collider>());
            tire.transform.SetParent(parent, false);
            tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            tire.transform.localScale = new Vector3(radius * 2f, halfWidth, radius * 2f);
            tire.GetComponent<Renderer>().sharedMaterial = rubberMat;

            var hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hub.name = "Hub";
            Destroy(hub.GetComponent<Collider>());
            hub.transform.SetParent(parent, false);
            hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            hub.transform.localScale = new Vector3(radius * 1.05f, halfWidth + 0.02f, radius * 1.05f);
            hub.GetComponent<Renderer>().sharedMaterial = rimMat;
        }

        static GameObject Part(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            return go;
        }

        public void SetCargoStage(CargoStage stage, bool animate = false)
        {
            if (animate && stage == CargoStage.LoadedDurian)
            {
                _cargoAnimActive = true;
                _cargoAnimTime = 0f;
                _cargoAnimDur = 1.6f;
                _cargoAnimTargetStage = stage;
                ActiveCargoAnimLabelKey = "lbl_loading_crates";
                CurrentCargoStage = stage;
                _doorOpenAngleDeg = 120f;
                SetSealVisible(false);
                ApplyCargoVisualState(0f);
                return;
            }
            if (animate && stage == CargoStage.QuarantineSealed)
            {
                _cargoAnimActive = true;
                _cargoAnimTime = 0f;
                _cargoAnimDur = 1.3f;
                _cargoAnimTargetStage = stage;
                ActiveCargoAnimLabelKey = "lbl_sealing";
                CurrentCargoStage = stage;
                ApplyCargoVisualState(0f);
                return;
            }

            _cargoAnimActive = false;
            ActiveCargoAnimLabelKey = "";
            CurrentCargoStage = stage;
            ApplyFinalCargoState(stage);
        }

        public void SkipCargoAnimation()
        {
            if (!_cargoAnimActive) return;
            _cargoAnimActive = false;
            ActiveCargoAnimLabelKey = "";
            ApplyFinalCargoState(_cargoAnimTargetStage);
            OnCargoAnimCompleted?.Invoke();
        }

        void ApplyFinalCargoState(CargoStage stage)
        {
            var final = CargoVisuals.Final(stage);
            _doorOpenAngleDeg = final.doorAngle;
            foreach (var crate in _crateItems)
            {
                if (crate == null) continue;
                crate.gameObject.SetActive(final.crates);
                crate.localScale = Vector3.one;
            }
            SetSealVisible(final.seal);
            ApplyDoorAngles();
        }

        void ApplyCargoVisualState(float t)
        {
            if (_cargoAnimTargetStage == CargoStage.LoadedDurian)
            {
                _doorOpenAngleDeg = 120f;
                int total = _crateItems.Count;
                for (int i = 0; i < total; i++)
                {
                    float start = (float)i / total * 0.72f;
                    float localT = Mathf.Clamp01((t - start) / 0.28f);
                    var c = _crateItems[i];
                    if (c == null) continue;
                    c.gameObject.SetActive(localT > 0.01f);
                    c.localScale = Vector3.Lerp(new Vector3(0.2f, 0.2f, 0.2f), Vector3.one, localT);
                }
                SetSealVisible(false);
            }
            else if (_cargoAnimTargetStage == CargoStage.QuarantineSealed)
            {
                foreach (var c in _crateItems) if (c != null) { c.gameObject.SetActive(true); c.localScale = Vector3.one; }
                float doorT = Mathf.Clamp01(t / 0.65f);
                _doorOpenAngleDeg = Mathf.Lerp(95f, 0f, doorT);
                SetSealVisible(t >= 0.72f);
            }
            ApplyDoorAngles();
        }

        void SetSealVisible(bool vis)
        {
            if (_sealGroup != null) _sealGroup.SetActive(vis);
            if (_sealStrapGroup != null) _sealStrapGroup.SetActive(vis);
            if (_sealBeaconObj != null) _sealBeaconObj.SetActive(vis);
        }

        void ApplyDoorAngles()
        {
            if (_doorLeftPivot != null) _doorLeftPivot.localRotation = Quaternion.Euler(0f, _doorOpenAngleDeg, 0f);
            if (_doorRightPivot != null) _doorRightPivot.localRotation = Quaternion.Euler(0f, -_doorOpenAngleDeg, 0f);
        }

        public void ResetTruck()
        {
            TouchState.ClearAll();
            UseExternalOverride = false;
            ExternalOverrideIsAutoDrive = false;
            OverrideThrottle = 0f;
            OverrideSteer = 0f;
            OverrideBrake = false;
            _flashTimer = 0f;
            _collisionYieldTimer = 0f;
            _deflectVel = Vector3.zero;
            _activeContactWall = "";
            _lastWallContactTime = -100f;
            _lastTrailerHitTime = -100f;
            TrailerCollisionCount = 0;
            PhysicsState = new TruckPhysicsState();
            IsBraking = false;
            IsReversing = false;
            if (_cabRenderer != null) _cabRenderer.material.color = _cabBaseColor;
            if (_visualTiltRoot != null) _visualTiltRoot.localRotation = Quaternion.identity;

            Teleport(_spawnPos, _spawnRot);
            CurrentSpeed = 0f;
            ForwardSpeed = 0f;
            _steerVisual = 0f;
            SetCargoStage(CargoStage.Empty, animate: false);
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            PhysicsState.ForwardSpeed = 0f;
            PhysicsState.GearDirection = 0;
            PhysicsState.ShiftGateTimer = 0f;
            PhysicsState.SteerAngleDeg = 0f;
            PhysicsState.ArticulationAngleDeg = 0f;
            PhysicsState.TrailerYawRateRad = 0f;
            PhysicsState.JackknifeWarningLevel = 0;
            PhysicsState.VisualPitchDeg = 0f;
            PhysicsState.VisualRollDeg = 0f;
            _previousArticulationAngleDeg = _currentArticulationAngleDeg = 0f;
            _collisionYieldTimer = 0f;
            _deflectVel = Vector3.zero;
            CurrentSpeed = 0f;
            ForwardSpeed = 0f;

            if (_rb != null)
            {
                var origInterp = _rb.interpolation;
                _rb.interpolation = RigidbodyInterpolation.None;
                transform.SetPositionAndRotation(position, rotation);
                _rb.position = position;
                _rb.rotation = rotation;
                _rb.velocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                Physics.SyncTransforms();
                _rb.interpolation = origInterp;
            }
            else
            {
                transform.SetPositionAndRotation(position, rotation);
            }
            SyncTrailerTransformNow();
            foreach (var trigger in FindObjectsOfType<PortTripR7Trigger>(true)) trigger.ResetOverlaps();
        }

        public void UnstuckToNearestRoad()
        {
            if (_roadRecoveryPoints == null || _roadRecoveryPoints.Length == 0) return;
            Vector3 best = _roadRecoveryPoints[0];
            float bestDist = float.MaxValue;
            Vector3 pos = PhysicsPosition;
            foreach (var p in _roadRecoveryPoints)
            {
                float d = (p - pos).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = p; }
            }
            best.y = _spawnPos.y;
            Teleport(best, PhysicsRotation);
            _activeContactWall = "";
            OnUnstuckUsed?.Invoke();
        }

        public void FlashCollision()
        {
            _flashTimer = 0.28f;
        }

        public bool HasManualDrivingInput(out float throttle, out float steer, out bool brake)
        {
            throttle = 0f;
            steer = 0f;
            brake = false;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;
                if (kb.spaceKey.isPressed) brake = true;
            }
            throttle = Mathf.Clamp(throttle + TouchState.Throttle, -1f, 1f);
            steer = Mathf.Clamp(steer + TouchState.Steer, -1f, 1f);
            return Mathf.Abs(throttle) > 0.05f || Mathf.Abs(steer) > 0.05f || brake;
        }

        void Update()
        {
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.unscaledDeltaTime;
                if (_cabRenderer != null)
                    _cabRenderer.material.color = _flashTimer > 0f ? new Color(0.98f, 0.30f, 0.22f) : _cabBaseColor;
            }

            if (_cargoAnimActive)
            {
                _cargoAnimTime += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(_cargoAnimTime / Mathf.Max(0.1f, _cargoAnimDur));
                ApplyCargoVisualState(t);
                if (t >= 1f || CargoVisuals.FinishOnDeparture(CurrentSpeed, _cargoAnimActive))
                    SkipCargoAnimation();
            }

            // 没有动画控制时关闭遗留开启的车门。
            if (!_cargoAnimActive && CurrentSpeed > 0.08f && _doorOpenAngleDeg > 0f)
            {
                _doorOpenAngleDeg = 0f;
                ApplyDoorAngles();
            }

            if (_tailMat != null)
            {
                Color targetEm = IsBraking ? new Color(1.0f, 0.14f, 0.10f) * 1.7f
                               : (IsReversing ? new Color(1.0f, 0.90f, 0.68f) * 1.0f : _tailBaseColor);
                _tailMat.SetColor("_EmissionColor", targetEm);
            }

            if (_visualTiltRoot != null)
                _visualTiltRoot.localRotation = Quaternion.Euler(PhysicsState.VisualPitchDeg, 0f, PhysicsState.VisualRollDeg);

            if (_allWheels.Count > 0)
            {
                if (UseKinematicBicycle)
                {
                    var spinRot = Quaternion.Euler(PhysicsState.WheelSpinDeg, 0f, 0f);
                    foreach (var w in _allWheels) w.localRotation = spinRot;
                    foreach (var tw in _trailerWheels) tw.localRotation = spinRot;
                    var pivotRot = Quaternion.Euler(0f, PhysicsState.SteerAngleDeg, 0f);
                    foreach (var p in _frontWheelPivots) p.localRotation = pivotRot;
                }
                else
                {
                    float dt = IsPaused ? 0f : Time.deltaTime;
                    float circumference = Mathf.Max(0.1f, 2f * Mathf.PI * WheelRadius);
                    _wheelAngle += ForwardSpeed * dt * (360f / circumference);
                    var spinRot = Quaternion.Euler(_wheelAngle, 0f, 0f);
                    foreach (var w in _allWheels) w.localRotation = spinRot;
                    var pivotRot = Quaternion.Euler(0f, _steerVisual * 26f, 0f);
                    foreach (var p in _frontWheelPivots) p.localRotation = pivotRot;
                }
            }
        }

        void FixedUpdate()
        {
            if (IsPaused)
            {
                _rb.velocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
                SyncTrailerTransformNow();
                return;
            }

            float throttle = 0f;
            float steer = 0f;
            bool brake = false;

            float fdt = Time.fixedDeltaTime;
            _previousArticulationAngleDeg = _currentArticulationAngleDeg;
            _currentArticulationAngleDeg = PhysicsState.ArticulationAngleDeg;
            bool manualYielded = false;

            if (UseExternalOverride)
            {
                // 自动驾驶期间收到手动输入时立即交还控制权。
                if (ExternalOverrideIsAutoDrive && HasManualDrivingInput(out float mt, out float ms, out bool mb))
                {
                    UseExternalOverride = false;
                    ExternalOverrideIsAutoDrive = false;
                    manualYielded = true;
                    throttle = mt;
                    steer = ms;
                    brake = mb;
                    OnManualInputDuringAutoDrive?.Invoke();
                }
            }

            if (!manualYielded)
            {
                FixedUpdateAutoDriveHook?.Invoke(fdt);
                if (UseExternalOverride)
                {
                    throttle = Mathf.Clamp(OverrideThrottle, -1f, 1f);
                    steer = Mathf.Clamp(OverrideSteer, -1f, 1f);
                    brake = OverrideBrake;
                }
                else
                {
                    HasManualDrivingInput(out throttle, out steer, out brake);
                }
            }

            SyncPhysicsParamsFromFields();
            _previousArticulationAngleDeg = _currentArticulationAngleDeg;
            _currentArticulationAngleDeg = PhysicsState.ArticulationAngleDeg;

            if (_collisionYieldTimer > 0f)
            {
                _collisionYieldTimer -= fdt;
                _rb.velocity = new Vector3(_deflectVel.x, 0f, _deflectVel.z);
                _deflectVel = Vector3.MoveTowards(_deflectVel, Vector3.zero, 8f * fdt);
                ForwardSpeed = PhysicsState.ForwardSpeed;
                CurrentSpeed = new Vector2(_rb.velocity.x, _rb.velocity.z).magnitude;
            }
            else if (UseKinematicBicycle)
            {
                var outStep = PortTripTruckPhysics.Step(ref PhysicsState, throttle, steer, brake, fdt, PhysicsParams,
                    isAutoDrive: UseExternalOverride && ExternalOverrideIsAutoDrive);
                IsBraking = outStep.IsBraking;
                IsReversing = outStep.IsReversing;

                float yawDeg = outStep.YawDeltaRad * Mathf.Rad2Deg;
                Quaternion startRot = _rb.rotation;
                if (Mathf.Abs(outStep.YawDeltaRad) > 1e-6f)
                    _rb.MoveRotation(startRot * Quaternion.Euler(0f, yawDeg, 0f));

                // 按中点航向计算转动，避免依赖变换同步。
                Quaternion midRot = startRot * Quaternion.Euler(0f, yawDeg * 0.5f, 0f);
                Vector3 fwd = midRot * Vector3.forward;
                Vector3 desiredVel = fwd * outStep.ForwardSpeed;
                _rb.velocity = new Vector3(desiredVel.x, 0f, desiredVel.z);

                ForwardSpeed = outStep.ForwardSpeed;
                CurrentSpeed = outStep.AbsSpeed;
                _steerVisual = PhysicsState.SteerAngleDeg / Mathf.Max(1f, PhysicsParams.MaxSteerDegLowSpeed);
            }
            else
            {
                _steerVisual = Mathf.MoveTowards(_steerVisual, steer, fdt * 8f);
                float fwdVel = Vector3.Dot(_rb.velocity, transform.forward);
                if (brake) fwdVel = Mathf.MoveTowards(fwdVel, 0f, BrakeDecel * fdt);
                else if (throttle > 0.05f) fwdVel = Mathf.MoveTowards(fwdVel, MaxForwardSpeed * throttle, Acceleration * fdt);
                else if (throttle < -0.05f) fwdVel = Mathf.MoveTowards(fwdVel, MaxReverseSpeed * throttle, Acceleration * 0.9f * fdt);
                else fwdVel = Mathf.MoveTowards(fwdVel, 0f, 3.5f * fdt);
                _rb.velocity = transform.forward * fwdVel;
                ForwardSpeed = fwdVel;
                CurrentSpeed = Mathf.Abs(fwdVel);
            }

            // 将车辆限制在当前地图范围内。
            Vector3 pos = _rb.position;
            pos.y = _spawnPos.y;
            if (pos.x < BoundsMinX || pos.x > BoundsMaxX || pos.z < BoundsMinZ || pos.z > BoundsMaxZ)
            {
                pos.x = Mathf.Clamp(pos.x, BoundsMinX, BoundsMaxX);
                pos.z = Mathf.Clamp(pos.z, BoundsMinZ, BoundsMaxZ);
                _rb.position = pos;
                transform.position = pos;
                PhysicsState.ForwardSpeed *= 0.2f;
            }

            _currentArticulationAngleDeg = PhysicsState.ArticulationAngleDeg;
            SyncTrailerTransformNow();
            ResolveTrailerCollisions();

            if (!string.IsNullOrEmpty(_activeContactWall))
            {
                float sepDist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(_lastWallContactPos.x, _lastWallContactPos.z));
                if (Time.unscaledTime - _lastWallContactTime > 0.45f && sepDist > 2.0f)
                {
                    string w = _activeContactWall;
                    _activeContactWall = "";
                    OnWallSeparated?.Invoke(w);
                }
            }
        }

        void LateUpdate()
        {
            // 挂车与车头使用相同的渲染姿态和插值进度。
            if (_trailerVisualRoot == null || _rb == null || IsPaused) return;
            Vector3 vPos = transform.position;
            float vYaw = transform.eulerAngles.y;
            float alpha = Mathf.Clamp01((Time.time - Time.fixedTime) / Mathf.Max(0.0001f, Time.fixedDeltaTime));
            float visualPsi = Mathf.LerpAngle(_previousArticulationAngleDeg, _currentArticulationAngleDeg, alpha);
            var visPose = PortTripTruckPhysics.ComputeTrailerPose(
                vPos.x, vPos.z, vYaw, visualPsi, PhysicsParams);
            _trailerVisualRoot.SetPositionAndRotation(
                new Vector3(visPose.CenterX, _spawnPos.y, visPose.CenterZ),
                Quaternion.Euler(0f, visPose.YawDeg, 0f));
        }

        public void SyncTrailerTransformNow()
        {
            Vector3 pPos = PhysicsPosition;
            float pYaw = PhysicsRotation.eulerAngles.y;
            var pose = PortTripTruckPhysics.ComputeTrailerPose(
                pPos.x, pPos.z,
                pYaw,
                PhysicsState.ArticulationAngleDeg,
                PhysicsParams);

            HitchWorldPos = new Vector3(pose.HitchX, _spawnPos.y + 0.95f, pose.HitchZ);
            TrailerWorldCenter = new Vector3(pose.CenterX, _spawnPos.y, pose.CenterZ);
            TrailerRearPos = new Vector3(pose.RearX, _spawnPos.y, pose.RearZ);
            TrailerYawDeg = pose.YawDeg;

            if (_trailerRoot != null)
            {
                Quaternion q = Quaternion.Euler(0f, pose.YawDeg, 0f);
                _trailerRoot.SetPositionAndRotation(TrailerWorldCenter, q);
                if (_trailerRb != null)
                {
                    _trailerRb.position = TrailerWorldCenter;
                    _trailerRb.rotation = q;
                }
                if (_trailerVisualRoot != null)
                {
                    _trailerVisualRoot.localPosition = Vector3.zero;
                    _trailerVisualRoot.localRotation = Quaternion.identity;
                }
            }
        }

        /// <summary>防止挂车尾部和侧面穿过障碍物。</summary>
        void ResolveTrailerCollisions()
        {
            if (_trailerRoot == null || _trailerCol == null || !PhysicsParams.EnableTrailerArticulation) return;

            Vector3 boxCenter = _trailerRoot.TransformPoint(_trailerCol.center);
            Vector3 halfExtents = _trailerCol.size * 0.5f;
            Quaternion boxRot = _trailerRoot.rotation;

            int count = Physics.OverlapBoxNonAlloc(boxCenter, halfExtents, _overlapBuf, boxRot, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool hitAny = false;
            Vector3 pushAccum = Vector3.zero;
            string hitName = "";

            for (int i = 0; i < count; i++)
            {
                var other = _overlapBuf[i];
                if (other == null || other == _trailerCol) continue;
                if (other.transform == transform || other.transform.IsChildOf(transform)) continue;
                if (other.transform.IsChildOf(_trailerRoot)) continue;

                string nm = other.gameObject.name;
                if (IsFloorSurfaceName(nm)) continue;

                if (Physics.ComputePenetration(
                    _trailerCol, _trailerRoot.position, _trailerRoot.rotation,
                    other, other.transform.position, other.transform.rotation,
                    out Vector3 dir, out float dist))
                {
                    if (dir.y > 0.65f) continue;
                    dir.y = 0f;
                    if (dir.sqrMagnitude < 0.001f || dist <= 0.01f) continue;
                    dir.Normalize();
                    pushAccum += dir * dist;
                    hitAny = true;
                    hitName = nm;
                }
            }

            if (hitAny && pushAccum.sqrMagnitude > 0.0004f)
            {
                float mag = Mathf.Min(pushAccum.magnitude, 1.5f);
                Vector3 pushDir = pushAccum.normalized;
                // 整体推回车组以保持牵引销连接。
                Vector3 newTractorPos = _rb.position + pushDir * mag;
                newTractorPos.y = _spawnPos.y;
                _rb.position = newTractorPos;
                transform.position = newTractorPos;

                float vDotPush = Vector3.Dot(_rb.velocity, pushDir);
                if (vDotPush < 0f)
                {
                    _rb.velocity -= pushDir * vDotPush;
                    PhysicsState.ForwardSpeed = Vector3.Dot(_rb.velocity, PhysicsRotation * Vector3.forward) * 0.6f;
                }
                // 挂车侧向受压时适当减小铰接角。
                SyncTrailerTransformNow();

                if (Time.unscaledTime - _lastTrailerHitTime > 0.45f)
                {
                    _lastTrailerHitTime = Time.unscaledTime;
                    TrailerCollisionCount++;
                    OnPhysicalCollision?.Invoke("Trailer:" + hitName);
                }
            }
        }

        static bool IsFloorSurfaceName(string hitName)
        {
            return hitName.Contains("Ground") || hitName.Contains("LandSouth") || hitName.Contains("LandNorth")
                || hitName.Contains("Road") || hitName.Contains("QuayFloor") || hitName.Contains("Deck")
                || hitName.Contains("LandHillsNE");
        }

        void OnCollisionEnter(Collision collision)
        {
            if (IsPaused) return;
            if (collision.collider == null || collision.collider.isTrigger) return;
            if (collision.collider.transform == _trailerRoot) return;
            string hitName = collision.collider.gameObject.name;
            if (IsFloorSurfaceName(hitName)) return;
            if (collision.contactCount > 0 && collision.GetContact(0).normal.y > 0.65f) return;

            ResolveHorizontalPenetration(collision.collider);

            bool sameWallStillHeld = (_activeContactWall == hitName);
            _activeContactWall = hitName;
            _lastWallContactTime = Time.unscaledTime;
            _lastWallContactPos = _rb.position;

            ResolveHorizontalPenetration(collision.collider);

            if (collision.contactCount > 0)
            {
                Vector3 n = collision.GetContact(0).normal;
                n.y = 0f;
                if (n.sqrMagnitude > 0.01f)
                {
                    n.Normalize();
                    Vector3 curVel = _rb.velocity;
                    Vector3 fwd = PhysicsRotation * Vector3.forward;
                    PortTripTruckPhysics.ComputeCollisionDeflection(
                        curVel.x, curVel.z, fwd.x, fwd.z, n.x, n.z, PhysicsParams,
                        out float ovx, out float ovz, out float newFwd, out bool headOrRear);

                    if (!sameWallStillHeld)
                    {
                        _deflectVel = new Vector3(ovx, 0f, ovz);
                        _rb.velocity = _deflectVel;
                        _collisionYieldTimer = headOrRear ? 0.14f : 0.06f;
                        PhysicsState.ForwardSpeed = newFwd;
                        OnPhysicalCollision?.Invoke(hitName);
                    }
                    else
                    {
                        float vn = curVel.x * n.x + curVel.z * n.z;
                        if (vn < 0f)
                        {
                            _rb.velocity = new Vector3(curVel.x - vn * n.x, 0f, curVel.z - vn * n.z);
                            PhysicsState.ForwardSpeed = Vector3.Dot(_rb.velocity, fwd);
                        }
                    }
                }
            }
        }

        void OnCollisionStay(Collision collision)
        {
            if (IsPaused) return;
            if (collision.collider == null || collision.collider.isTrigger) return;
            if (collision.collider.transform == _trailerRoot) return;
            string hitName = collision.collider.gameObject.name;
            if (IsFloorSurfaceName(hitName)) return;
            if (collision.contactCount > 0 && collision.GetContact(0).normal.y > 0.65f) return;

            _activeContactWall = hitName;
            _lastWallContactTime = Time.unscaledTime;
            _lastWallContactPos = _rb.position;

            ResolveHorizontalPenetration(collision.collider);

            if (collision.contactCount > 0)
            {
                Vector3 n = collision.GetContact(0).normal;
                n.y = 0f;
                if (n.sqrMagnitude > 0.01f)
                {
                    n.Normalize();
                    Vector3 curVel = _rb.velocity;
                    float vn = curVel.x * n.x + curVel.z * n.z;
                    if (vn < 0f)
                    {
                        Vector3 slide = new Vector3(curVel.x - vn * n.x, 0f, curVel.z - vn * n.z);
                        _rb.velocity = slide;
                        PhysicsState.ForwardSpeed = Vector3.Dot(slide, PhysicsRotation * Vector3.forward);
                    }
                }
            }
        }

        void ResolveHorizontalPenetration(Collider other)
        {
            var myCol = GetComponent<BoxCollider>();
            if (myCol == null || other == null || _rb == null) return;
            if (Physics.ComputePenetration(
                myCol, _rb.position, _rb.rotation,
                other, other.transform.position, other.transform.rotation,
                out Vector3 sepDir, out float sepDist))
            {
                sepDir.y = 0f;
                if (sepDir.sqrMagnitude > 1e-4f && sepDist > 0.005f)
                {
                    sepDir.Normalize();
                    Vector3 fixedPos = _rb.position + sepDir * Mathf.Min(sepDist + 0.01f, 0.8f);
                    fixedPos.y = _spawnPos.y;
                    _rb.position = fixedPos;
                }
            }
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                TouchState.ClearAll();
        }

        void OnDisable()
        {
            TouchState.ClearAll();
        }

        void OnDestroy()
        {
            if (_trailerRoot != null) Destroy(_trailerRoot.gameObject);
        }
    }
}
