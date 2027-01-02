using System;
using System.Collections.Generic;
using Game.PortTrip.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.PortTrip.Runtime
{
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public sealed class PortTripTruckController : MonoBehaviour
    {
        public float MaxForwardSpeed = 25.0f;   // ~90.0 km/h harbor highway speed (synced to PhysicsParams)
        public float MaxReverseSpeed = 6.5f;    // ~23.4 km/h controlled backing
        public float Acceleration = 6.8f;       // m/s^2 realistic loaded box-truck launch with speed taper
        public float BrakeDecel = 9.2f;         // m/s^2 firm progressive ABS brake (~0.94G)
        public float TurnRateDeg = 112f;        // legacy fallback property
        public float WheelRadius = 0.45f;

        public TruckPhysicsParams PhysicsParams { get; } = new TruckPhysicsParams();
        public TruckPhysicsState PhysicsState;
        public float CurrentSteerDeg => PhysicsState.SteerAngleDeg;
        public bool IsBraking { get; private set; }
        public bool IsReversing { get; private set; }
        public bool UseKinematicBicycle = true;

        // Playable region bounds (defaults to r5 quay; r6/r7 overrides from RoadGraph!)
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

        string _activeContactWall = "";
        float _lastWallContactTime = -100f;
        Vector3 _lastWallContactPos;
        float _collisionYieldTimer;
        Vector3 _deflectVel;

        Rigidbody _rb;
        Transform _visualTiltRoot;
        Material _tailMat;
        Color _tailBaseColor;
        readonly List<Transform> _allWheels = new List<Transform>();
        readonly List<Transform> _frontWheelPivots = new List<Transform>();
        GameObject _cargoDurian;
        GameObject _cargoSealed;
        Renderer _cabRenderer;
        Color _cabBaseColor;
        float _flashTimer;
        float _steerVisual;
        float _wheelAngle;
        bool _built;

        // Input override hook used ONLY by QA automated driving tests if needed,
        // normally zeroed and real InputSystem keyboard events drive everything!
        public bool UseExternalOverride;
        public float OverrideThrottle;
        public float OverrideSteer;
        public bool OverrideBrake;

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
            _rb.mass = 2400f;
            _rb.drag = 0f;
            _rb.angularDrag = 0f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.constraints = RigidbodyConstraints.FreezeRotationX
                            | RigidbodyConstraints.FreezeRotationZ
                            | RigidbodyConstraints.FreezePositionY;
            _rb.centerOfMass = new Vector3(0f, 0.55f, 0f);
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
            if (!_built) BuildTruckVisuals(stdTemplate);
            ResetTruck();
        }

        void BuildTruckVisuals(Material stdTemplate)
        {
            _built = true;
            var col = GetComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.25f, 0f);
            col.size = new Vector3(2.28f, 2.2f, 5.22f); // covers full front (+2.61) & rear (-2.59) bumpers!

            Material MakeMat(Color c, float smoothness = 0.35f, float metallic = 0.08f, Texture2D tex = null)
            {
                var m = stdTemplate != null ? new Material(stdTemplate) : new Material(Shader.Find("Standard") ?? Shader.Find("Diffuse"));
                m.color = c;
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
                if (tex != null) m.mainTexture = tex;
                return m;
            }

            var cabMat = MakeMat(new Color(0.96f, 0.68f, 0.14f), 0.55f, 0.12f); // Durian gold cab!
            var trimMat = MakeMat(new Color(0.11f, 0.36f, 0.27f), 0.45f, 0.1f); // Forest emerald accent
            var chassisMat = MakeMat(new Color(0.20f, 0.23f, 0.26f), 0.25f, 0.25f);
            var glassMat = MakeMat(new Color(0.68f, 0.88f, 0.96f), 0.88f, 0.18f);
            var rubberMat = MakeMat(new Color(0.14f, 0.15f, 0.17f), 0.15f, 0f);
            var rimMat = MakeMat(new Color(0.84f, 0.86f, 0.88f), 0.72f, 0.65f);
            var lightMat = MakeMat(new Color(1.0f, 0.96f, 0.75f), 0.8f, 0f);
            lightMat.EnableKeyword("_EMISSION");
            lightMat.SetColor("_EmissionColor", new Color(0.95f, 0.85f, 0.4f) * 0.6f);
            var tailMat = MakeMat(new Color(0.90f, 0.20f, 0.18f), 0.6f, 0f);
            tailMat.EnableKeyword("_EMISSION");
            _tailBaseColor = new Color(0.35f, 0.04f, 0.04f);
            tailMat.SetColor("_EmissionColor", _tailBaseColor);
            _tailMat = tailMat;
            var bedMat = MakeMat(new Color(0.58f, 0.44f, 0.26f), 0.2f, 0f);
            var crateMat = MakeMat(Color.white, 0.22f, 0f, PortTripTextures.CreateCrateTex());
            var sealMat = MakeMat(new Color(0.08f, 0.60f, 0.42f), 0.38f, 0.06f);
            var strapMat = MakeMat(new Color(0.98f, 0.88f, 0.35f), 0.4f, 0.1f);

            _cabBaseColor = cabMat.color;

            var body = new GameObject("TruckVisual");
            body.transform.SetParent(transform, false);

            // Soft ground contact shadow blob under truck (never lifts/rotates with suspension)
            var shadowGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadowGo.name = "TruckContactShadow";
            DestroyImmediate(shadowGo.GetComponent<Collider>());
            shadowGo.transform.SetParent(body.transform, false);
            shadowGo.transform.localPosition = new Vector3(0f, 0.08f, -0.05f);
            shadowGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadowGo.transform.localScale = new Vector3(3.1f, 6.2f, 1f);
            var shMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Transparent"));
            shMat.mainTexture = PortTripTextures.CreateContactShadowTex();
            shMat.color = new Color(0f, 0f, 0f, 0.45f);
            var shRend = shadowGo.GetComponent<Renderer>();
            shRend.sharedMaterial = shMat;
            shRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shRend.receiveShadows = false;

            // Suspension tilt root wraps cab/bed/cargo (wheels stay anchored flat on asphalt!)
            _visualTiltRoot = new GameObject("SuspensionBody").transform;
            _visualTiltRoot.SetParent(body.transform, false);
            var bp = _visualTiltRoot;

            // Chassis frame
            Part(bp, "Chassis", PrimitiveType.Cube, new Vector3(0f, 0.56f, 0f), new Vector3(1.85f, 0.28f, 4.9f), chassisMat);
            // Front bumper
            Part(bp, "BumperF", PrimitiveType.Cube, new Vector3(0f, 0.54f, 2.50f), new Vector3(2.2f, 0.28f, 0.22f), rimMat);
            // Rear bumper
            Part(bp, "BumperR", PrimitiveType.Cube, new Vector3(0f, 0.52f, -2.50f), new Vector3(2.15f, 0.24f, 0.18f), chassisMat);

            // Cab main box + emerald stripe + roof visor
            var cab = Part(bp, "Cab", PrimitiveType.Cube, new Vector3(0f, 1.48f, 1.48f), new Vector3(2.12f, 1.56f, 1.68f), cabMat);
            _cabRenderer = cab.GetComponent<Renderer>();
            Part(bp, "CabStripe", PrimitiveType.Cube, new Vector3(0f, 1.05f, 1.48f), new Vector3(2.16f, 0.24f, 1.72f), trimMat);
            Part(bp, "CabRoofCap", PrimitiveType.Cube, new Vector3(0f, 2.34f, 1.42f), new Vector3(1.94f, 0.22f, 1.32f), new ColorMatRef { Mat = trimMat }.Mat);
            // Windshield & side windows
            Part(bp, "Windshield", PrimitiveType.Cube, new Vector3(0f, 1.68f, 2.33f), new Vector3(1.78f, 0.66f, 0.06f), glassMat);
            Part(bp, "SideWinL", PrimitiveType.Cube, new Vector3(-1.07f, 1.68f, 1.64f), new Vector3(0.06f, 0.56f, 0.96f), glassMat);
            Part(bp, "SideWinR", PrimitiveType.Cube, new Vector3(1.07f, 1.68f, 1.64f), new Vector3(0.06f, 0.56f, 0.96f), glassMat);
            // Headlights & Taillights
            Part(bp, "HeadlightL", PrimitiveType.Cube, new Vector3(-0.74f, 0.86f, 2.35f), new Vector3(0.36f, 0.22f, 0.08f), lightMat);
            Part(bp, "HeadlightR", PrimitiveType.Cube, new Vector3(0.74f, 0.86f, 2.35f), new Vector3(0.36f, 0.22f, 0.08f), lightMat);
            Part(bp, "TaillightL", PrimitiveType.Cube, new Vector3(-0.82f, 0.72f, -2.52f), new Vector3(0.34f, 0.16f, 0.08f), tailMat);
            Part(bp, "TaillightR", PrimitiveType.Cube, new Vector3(0.82f, 0.72f, -2.52f), new Vector3(0.34f, 0.16f, 0.08f), tailMat);
            // Side mirrors
            Part(bp, "MirrorL", PrimitiveType.Cube, new Vector3(-1.24f, 1.66f, 2.04f), new Vector3(0.14f, 0.34f, 0.18f), chassisMat);
            Part(bp, "MirrorR", PrimitiveType.Cube, new Vector3(1.24f, 1.66f, 2.04f), new Vector3(0.14f, 0.34f, 0.18f), chassisMat);
            // Grill
            Part(bp, "Grill", PrimitiveType.Cube, new Vector3(0f, 0.92f, 2.34f), new Vector3(0.95f, 0.34f, 0.06f), chassisMat);
            // Exhaust stack behind cab
            Part(bp, "Exhaust", PrimitiveType.Cylinder, new Vector3(-0.96f, 1.85f, 0.56f), new Vector3(0.14f, 0.7f, 0.14f), rimMat);

            // Flatbed with low side rails
            Part(bp, "BedFloor", PrimitiveType.Cube, new Vector3(0f, 0.76f, -0.96f), new Vector3(2.18f, 0.16f, 3.05f), bedMat);
            Part(bp, "BedRailL", PrimitiveType.Cube, new Vector3(-1.05f, 1.02f, -0.96f), new Vector3(0.08f, 0.42f, 3.02f), trimMat);
            Part(bp, "BedRailR", PrimitiveType.Cube, new Vector3(1.05f, 1.02f, -0.96f), new Vector3(0.08f, 0.42f, 3.02f), trimMat);
            Part(bp, "BedRailBack", PrimitiveType.Cube, new Vector3(0f, 1.02f, -2.44f), new Vector3(2.16f, 0.42f, 0.08f), trimMat);
            Part(bp, "BedRailFront", PrimitiveType.Cube, new Vector3(0f, 1.24f, 0.54f), new Vector3(2.16f, 0.84f, 0.08f), trimMat);

            // Dynamic Cargo Stage 1: Loaded golden durian crates
            _cargoDurian = new GameObject("Cargo_DurianCrates");
            _cargoDurian.transform.SetParent(bp, false);
            for (int row = 0; row < 2; row++)
            for (int layer = 0; layer < 2; layer++)
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.48f;
                float y = 1.22f + layer * 0.66f;
                float z = -0.26f - row * 1.18f;
                Part(_cargoDurian.transform, $"Crate_{row}_{layer}_{side}", PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(0.86f, 0.62f, 1.02f), crateMat);
            }
            // Top highlight durian spheres peeking out
            var durianFruitMat = MakeMat(new Color(0.95f, 0.80f, 0.16f), 0.25f, 0f);
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -0.46f : 0.46f);
                float z = (i < 2 ? -0.26f : -1.44f);
                Part(_cargoDurian.transform, $"Durian_{i}", PrimitiveType.Sphere, new Vector3(x, 2.28f, z), new Vector3(0.46f, 0.40f, 0.46f), durianFruitMat);
            }

            // Dynamic Cargo Stage 2: Quarantine-sealed export canopy / container with bright seal stripe
            _cargoSealed = new GameObject("Cargo_QuarantineSealed");
            _cargoSealed.transform.SetParent(bp, false);
            Part(_cargoSealed.transform, "SealBox", PrimitiveType.Cube, new Vector3(0f, 1.72f, -0.96f), new Vector3(2.04f, 1.72f, 2.86f), sealMat);
            Part(_cargoSealed.transform, "SealStrap1", PrimitiveType.Cube, new Vector3(0f, 1.74f, -0.22f), new Vector3(2.10f, 1.76f, 0.18f), strapMat);
            Part(_cargoSealed.transform, "SealStrap2", PrimitiveType.Cube, new Vector3(0f, 1.74f, -1.68f), new Vector3(2.10f, 1.76f, 0.18f), strapMat);
            Part(_cargoSealed.transform, "SealRoofGlow", PrimitiveType.Cube, new Vector3(0f, 2.60f, -0.96f), new Vector3(1.56f, 0.10f, 2.20f), lightMat);
            // Green quarantine checkmark beacon on roof
            var sealBadgeMat = MakeMat(new Color(0.18f, 0.92f, 0.56f), 0.55f, 0f);
            sealBadgeMat.EnableKeyword("_EMISSION");
            sealBadgeMat.SetColor("_EmissionColor", new Color(0.12f, 0.85f, 0.48f) * 0.65f);
            Part(_cargoSealed.transform, "SealBeacon", PrimitiveType.Cylinder, new Vector3(0f, 2.74f, -0.96f), new Vector3(0.65f, 0.12f, 0.65f), sealBadgeMat);

            SetCargoStage(CargoStage.Empty);

            // 4 Wheels (front pair inside steering pivots!)
            Vector3[] wheelOffsets =
            {
                new Vector3(-1.08f, WheelRadius, 1.48f),  // FL
                new Vector3( 1.08f, WheelRadius, 1.48f),  // FR
                new Vector3(-1.08f, WheelRadius, -1.48f), // RL
                new Vector3( 1.08f, WheelRadius, -1.48f), // RR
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

                var tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tire.name = "Tire";
                Destroy(tire.GetComponent<Collider>());
                tire.transform.SetParent(wheelSpin, false);
                tire.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                tire.transform.localScale = new Vector3(WheelRadius * 2f, 0.22f, WheelRadius * 2f);
                tire.GetComponent<Renderer>().sharedMaterial = rubberMat;

                var hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                hub.name = "Hub";
                Destroy(hub.GetComponent<Collider>());
                hub.transform.SetParent(wheelSpin, false);
                hub.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                hub.transform.localScale = new Vector3(WheelRadius * 1.05f, 0.24f, WheelRadius * 1.05f);
                hub.GetComponent<Renderer>().sharedMaterial = rimMat;
            }
        }

        struct ColorMatRef { public Material Mat; }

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

        public void SetCargoStage(CargoStage stage)
        {
            if (_cargoDurian != null) _cargoDurian.SetActive(stage == CargoStage.LoadedDurian);
            if (_cargoSealed != null) _cargoSealed.SetActive(stage == CargoStage.QuarantineSealed);
        }

        public void ResetTruck()
        {
            TouchState.ClearAll();
            UseExternalOverride = false;
            OverrideThrottle = 0f;
            OverrideSteer = 0f;
            OverrideBrake = false;
            _flashTimer = 0f;
            _collisionYieldTimer = 0f;
            _deflectVel = Vector3.zero;
            _activeContactWall = "";
            _lastWallContactTime = -100f;
            PhysicsState = new TruckPhysicsState();
            IsBraking = false;
            IsReversing = false;
            if (_cabRenderer != null) _cabRenderer.material.color = _cabBaseColor;
            if (_visualTiltRoot != null) _visualTiltRoot.localRotation = Quaternion.identity;

            Teleport(_spawnPos, _spawnRot);
            CurrentSpeed = 0f;
            ForwardSpeed = 0f;
            _steerVisual = 0f;
            SetCargoStage(CargoStage.Empty);
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            PhysicsState.ForwardSpeed = 0f;
            PhysicsState.GearDirection = 0;
            PhysicsState.ShiftGateTimer = 0f;
            PhysicsState.SteerAngleDeg = 0f;
            PhysicsState.VisualPitchDeg = 0f;
            PhysicsState.VisualRollDeg = 0f;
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
        }

        public void UnstuckToNearestRoad()
        {
            if (_roadRecoveryPoints == null || _roadRecoveryPoints.Length == 0) return;
            Vector3 best = _roadRecoveryPoints[0];
            float bestDist = float.MaxValue;
            Vector3 pos = transform.position;
            foreach (var p in _roadRecoveryPoints)
            {
                float d = (p - pos).sqrMagnitude;
                if (d < bestDist) { bestDist = d; best = p; }
            }
            best.y = _spawnPos.y;
            Teleport(best, transform.rotation);
            _activeContactWall = "";
            OnUnstuckUsed?.Invoke();
        }

        public void FlashCollision()
        {
            _flashTimer = 0.28f;
        }

        void Update()
        {
            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.unscaledDeltaTime;
                if (_cabRenderer != null)
                    _cabRenderer.material.color = _flashTimer > 0f ? new Color(0.98f, 0.30f, 0.22f) : _cabBaseColor;
            }

            if (_tailMat != null)
            {
                Color targetEm = IsBraking ? new Color(1.0f, 0.14f, 0.10f) * 1.6f
                               : (IsReversing ? new Color(1.0f, 0.88f, 0.65f) * 0.9f : _tailBaseColor);
                _tailMat.SetColor("_EmissionColor", targetEm);
            }

            if (_visualTiltRoot != null)
                _visualTiltRoot.localRotation = Quaternion.Euler(PhysicsState.VisualPitchDeg, 0f, PhysicsState.VisualRollDeg);

            // Animate wheel rotation & steering angle synchronized 1:1 with bicycle physics!
            if (_allWheels.Count > 0)
            {
                if (UseKinematicBicycle)
                {
                    var spinRot = Quaternion.Euler(PhysicsState.WheelSpinDeg, 0f, 0f);
                    foreach (var w in _allWheels) w.localRotation = spinRot;
                    var pivotRot = Quaternion.Euler(0f, PhysicsState.SteerAngleDeg, 0f);
                    foreach (var p in _frontWheelPivots) p.localRotation = pivotRot;
                }
                else
                {
                    float dt = IsPaused ? 0f : Time.deltaTime;
                    float circumference = Mathf.Max(0.1f, 2f * Mathf.PI * WheelRadius);
                    float degPerMeter = 360f / circumference;
                    _wheelAngle += ForwardSpeed * dt * degPerMeter;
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
                return;
            }

            float throttle = 0f;
            float steer = 0f;
            bool brake = false;

            if (UseExternalOverride)
            {
                throttle = Mathf.Clamp(OverrideThrottle, -1f, 1f);
                steer = Mathf.Clamp(OverrideSteer, -1f, 1f);
                brake = OverrideBrake;
            }
            else
            {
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
            }

            SyncPhysicsParamsFromFields();
            float fdt = Time.fixedDeltaTime;

            // Respect brief post-collision bounce deflection so physics impacts never get wiped immediately!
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
                var outStep = PortTripTruckPhysics.Step(ref PhysicsState, throttle, steer, brake, fdt, PhysicsParams);
                IsBraking = outStep.IsBraking;
                IsReversing = outStep.IsReversing;

                float yawDeg = outStep.YawDeltaRad * Mathf.Rad2Deg;
                Quaternion startRot = _rb.rotation;
                if (Mathf.Abs(outStep.YawDeltaRad) > 1e-6f)
                    _rb.MoveRotation(startRot * Quaternion.Euler(0f, yawDeg, 0f));

                // True midpoint rotation heading (autoSyncTransforms=false, so transform.forward lags 1 step!)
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

            // Safety clamp inside active map bounds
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

            // Re-arm collision counter once truck genuinely separates (> 2.0m & > 0.45s without contact)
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

        void OnCollisionEnter(Collision collision)
        {
            if (IsPaused) return;
            if (collision.collider == null || collision.collider.isTrigger) return;
            string hitName = collision.collider.gameObject.name;
            if (hitName.Contains("Ground") || hitName.Contains("LandSouth") || hitName.Contains("LandNorth")
                || hitName.Contains("Road") || hitName.Contains("QuayFloor") || hitName.Contains("Deck")) return;

            // Ignore horizontal floor normals (contacts pointing mostly UP)
            if (collision.contactCount > 0 && collision.GetContact(0).normal.y > 0.65f) return;

            ResolveHorizontalPenetration(collision.collider);

            bool sameWallStillHeld = (_activeContactWall == hitName);
            _activeContactWall = hitName;
            _lastWallContactTime = Time.unscaledTime;
            _lastWallContactPos = _rb.position;

            if (collision.contactCount > 0)
            {
                Vector3 n = collision.GetContact(0).normal;
                n.y = 0f;
                if (n.sqrMagnitude > 0.01f)
                {
                    n.Normalize();
                    Vector3 curVel = _rb.velocity;
                    Vector3 fwd = transform.forward;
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
                        // Continuous wall lean: remove inward component so truck slides cleanly without tunneling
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
            string hitName = collision.collider.gameObject.name;
            if (hitName.Contains("Ground") || hitName.Contains("LandSouth") || hitName.Contains("LandNorth")
                || hitName.Contains("Road") || hitName.Contains("QuayFloor") || hitName.Contains("Deck")) return;
            if (collision.contactCount > 0 && collision.GetContact(0).normal.y > 0.65f) return;

            _activeContactWall = hitName;
            _lastWallContactTime = Time.unscaledTime;
            _lastWallContactPos = _rb.position;

            ResolveHorizontalPenetration(collision.collider);

            // Keep scraping smoothly without sticking or burying into walls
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
                        PhysicsState.ForwardSpeed = Vector3.Dot(slide, transform.forward);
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
                    // Push cleanly out of static wall/parapet so neither nose, side nor rear cargo bed clips in!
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
    }
}
