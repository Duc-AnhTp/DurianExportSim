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
        public float MaxForwardSpeed = 19.5f;   // ~70 km/h regional highway speed (610m route in ~35-55s presentation pace!)
        public float MaxReverseSpeed = 8.5f;
        public float Acceleration = 24f;
        public float BrakeDecel = 30f;
        public float TurnRateDeg = 112f;
        public float WheelRadius = 0.45f;

        // Playable region bounds (defaults to r5 quay; r6 overrides from PortTripRoadGraph!)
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

        Rigidbody _rb;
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
            _rb.drag = 1.4f;
            _rb.angularDrag = 4.5f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.constraints = RigidbodyConstraints.FreezeRotationX
                            | RigidbodyConstraints.FreezeRotationZ
                            | RigidbodyConstraints.FreezePositionY;
            _rb.centerOfMass = new Vector3(0f, 0.6f, 0f);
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
            col.size = new Vector3(2.25f, 2.2f, 5.1f);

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
            var bedMat = MakeMat(new Color(0.58f, 0.44f, 0.26f), 0.2f, 0f);
            var crateMat = MakeMat(Color.white, 0.22f, 0f, PortTripTextures.CreateCrateTex());
            var sealMat = MakeMat(new Color(0.08f, 0.60f, 0.42f), 0.38f, 0.06f);
            var strapMat = MakeMat(new Color(0.98f, 0.88f, 0.35f), 0.4f, 0.1f);

            _cabBaseColor = cabMat.color;

            var body = new GameObject("TruckVisual");
            body.transform.SetParent(transform, false);

            // Chassis frame
            Part(body.transform, "Chassis", PrimitiveType.Cube, new Vector3(0f, 0.56f, 0f), new Vector3(1.85f, 0.28f, 4.9f), chassisMat);
            // Front bumper
            Part(body.transform, "BumperF", PrimitiveType.Cube, new Vector3(0f, 0.54f, 2.50f), new Vector3(2.2f, 0.28f, 0.22f), rimMat);
            // Rear bumper
            Part(body.transform, "BumperR", PrimitiveType.Cube, new Vector3(0f, 0.52f, -2.50f), new Vector3(2.15f, 0.24f, 0.18f), chassisMat);

            // Cab main box + emerald stripe + roof visor
            var cab = Part(body.transform, "Cab", PrimitiveType.Cube, new Vector3(0f, 1.48f, 1.48f), new Vector3(2.12f, 1.56f, 1.68f), cabMat);
            _cabRenderer = cab.GetComponent<Renderer>();
            Part(body.transform, "CabStripe", PrimitiveType.Cube, new Vector3(0f, 1.05f, 1.48f), new Vector3(2.16f, 0.24f, 1.72f), trimMat);
            Part(body.transform, "CabRoofCap", PrimitiveType.Cube, new Vector3(0f, 2.34f, 1.42f), new Vector3(1.94f, 0.22f, 1.32f), new ColorMatRef { Mat = trimMat }.Mat);
            // Windshield & side windows
            Part(body.transform, "Windshield", PrimitiveType.Cube, new Vector3(0f, 1.68f, 2.33f), new Vector3(1.78f, 0.66f, 0.06f), glassMat);
            Part(body.transform, "SideWinL", PrimitiveType.Cube, new Vector3(-1.07f, 1.68f, 1.64f), new Vector3(0.06f, 0.56f, 0.96f), glassMat);
            Part(body.transform, "SideWinR", PrimitiveType.Cube, new Vector3(1.07f, 1.68f, 1.64f), new Vector3(0.06f, 0.56f, 0.96f), glassMat);
            // Headlights & Taillights
            Part(body.transform, "HeadlightL", PrimitiveType.Cube, new Vector3(-0.74f, 0.86f, 2.35f), new Vector3(0.36f, 0.22f, 0.08f), lightMat);
            Part(body.transform, "HeadlightR", PrimitiveType.Cube, new Vector3(0.74f, 0.86f, 2.35f), new Vector3(0.36f, 0.22f, 0.08f), lightMat);
            Part(body.transform, "TaillightL", PrimitiveType.Cube, new Vector3(-0.82f, 0.72f, -2.52f), new Vector3(0.34f, 0.16f, 0.08f), tailMat);
            Part(body.transform, "TaillightR", PrimitiveType.Cube, new Vector3(0.82f, 0.72f, -2.52f), new Vector3(0.34f, 0.16f, 0.08f), tailMat);
            // Side mirrors
            Part(body.transform, "MirrorL", PrimitiveType.Cube, new Vector3(-1.24f, 1.66f, 2.04f), new Vector3(0.14f, 0.34f, 0.18f), chassisMat);
            Part(body.transform, "MirrorR", PrimitiveType.Cube, new Vector3(1.24f, 1.66f, 2.04f), new Vector3(0.14f, 0.34f, 0.18f), chassisMat);
            // Grill
            Part(body.transform, "Grill", PrimitiveType.Cube, new Vector3(0f, 0.92f, 2.34f), new Vector3(0.95f, 0.34f, 0.06f), chassisMat);
            // Exhaust stack behind cab
            Part(body.transform, "Exhaust", PrimitiveType.Cylinder, new Vector3(-0.96f, 1.85f, 0.56f), new Vector3(0.14f, 0.7f, 0.14f), rimMat);

            // Flatbed with low side rails
            Part(body.transform, "BedFloor", PrimitiveType.Cube, new Vector3(0f, 0.76f, -0.96f), new Vector3(2.18f, 0.16f, 3.05f), bedMat);
            Part(body.transform, "BedRailL", PrimitiveType.Cube, new Vector3(-1.05f, 1.02f, -0.96f), new Vector3(0.08f, 0.42f, 3.02f), trimMat);
            Part(body.transform, "BedRailR", PrimitiveType.Cube, new Vector3(1.05f, 1.02f, -0.96f), new Vector3(0.08f, 0.42f, 3.02f), trimMat);
            Part(body.transform, "BedRailBack", PrimitiveType.Cube, new Vector3(0f, 1.02f, -2.44f), new Vector3(2.16f, 0.42f, 0.08f), trimMat);
            Part(body.transform, "BedRailFront", PrimitiveType.Cube, new Vector3(0f, 1.24f, 0.54f), new Vector3(2.16f, 0.84f, 0.08f), trimMat);

            // Dynamic Cargo Stage 1: Loaded golden durian crates
            _cargoDurian = new GameObject("Cargo_DurianCrates");
            _cargoDurian.transform.SetParent(body.transform, false);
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
            _cargoSealed.transform.SetParent(body.transform, false);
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
            _flashTimer = 0f;
            _activeContactWall = "";
            _lastWallContactTime = -100f;
            if (_cabRenderer != null) _cabRenderer.material.color = _cabBaseColor;

            Teleport(_spawnPos, _spawnRot);
            CurrentSpeed = 0f;
            ForwardSpeed = 0f;
            _steerVisual = 0f;
            SetCargoStage(CargoStage.Empty);
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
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
            _rb.position = best;
            transform.position = best;
            _rb.velocity = Vector3.zero;
            _rb.angularVelocity = Vector3.zero;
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

            // Animate wheel rotation proportional to actual velocity!
            if (_allWheels.Count > 0)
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

            _steerVisual = Mathf.MoveTowards(_steerVisual, steer, Time.fixedDeltaTime * 8f);

            float fwdVel = Vector3.Dot(_rb.velocity, transform.forward);

            if (brake)
            {
                fwdVel = Mathf.MoveTowards(fwdVel, 0f, BrakeDecel * Time.fixedDeltaTime);
            }
            else if (throttle > 0.05f)
            {
                if (fwdVel < 0f) fwdVel = Mathf.MoveTowards(fwdVel, 0f, BrakeDecel * Time.fixedDeltaTime);
                else fwdVel = Mathf.MoveTowards(fwdVel, MaxForwardSpeed * throttle, Acceleration * Time.fixedDeltaTime);
            }
            else if (throttle < -0.05f)
            {
                if (fwdVel > 0.5f) fwdVel = Mathf.MoveTowards(fwdVel, 0f, BrakeDecel * Time.fixedDeltaTime);
                else fwdVel = Mathf.MoveTowards(fwdVel, MaxReverseSpeed * throttle, Acceleration * 0.9f * Time.fixedDeltaTime);
            }
            else
            {
                fwdVel = Mathf.MoveTowards(fwdVel, 0f, 9.5f * Time.fixedDeltaTime);
            }

            // Friendly responsive steering (works both forward AND reverse, even gently pivoting at low speed!)
            float speedFactor = Mathf.Clamp01(Mathf.Abs(fwdVel) / 2.2f);
            float dirSign = fwdVel >= -0.05f ? 1f : -1f;
            if (Mathf.Abs(steer) > 0.01f && Mathf.Abs(fwdVel) > 0.15f)
            {
                float yaw = steer * dirSign * TurnRateDeg * Mathf.Lerp(0.55f, 1.0f, speedFactor) * Time.fixedDeltaTime;
                _rb.MoveRotation(_rb.rotation * Quaternion.Euler(0f, yaw, 0f));
            }

            // Preserve lateral damping so the truck feels solid & easy to drive without icy drifting
            Vector3 desiredVel = transform.forward * fwdVel;
            Vector3 vel = new Vector3(desiredVel.x, 0f, desiredVel.z);
            _rb.velocity = vel;

            ForwardSpeed = fwdVel;
            CurrentSpeed = Mathf.Abs(fwdVel);

            // Safety clamp inside active map bounds (r5 quay or r6 region configured via PortTripRoadGraph)
            Vector3 pos = _rb.position;
            pos.y = _spawnPos.y;
            if (pos.x < BoundsMinX || pos.x > BoundsMaxX || pos.z < BoundsMinZ || pos.z > BoundsMaxZ)
            {
                pos.x = Mathf.Clamp(pos.x, BoundsMinX, BoundsMaxX);
                pos.z = Mathf.Clamp(pos.z, BoundsMinZ, BoundsMaxZ);
                _rb.position = pos;
                transform.position = pos;
            }

            // Only re-arm collision counter once truck genuinely backs away (> 2.0m & > 0.45s without contact)!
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
            if (hitName.Contains("Ground") || hitName.Contains("Road") || hitName.Contains("QuayFloor")) return;

            bool sameWallStillHeld = (_activeContactWall == hitName);
            _activeContactWall = hitName;
            _lastWallContactTime = Time.unscaledTime;
            _lastWallContactPos = _rb.position;

            // Gentle stop/bounce ONLY on fresh impact so holding W into the wall never bounces into spam re-hits!
            if (!sameWallStillHeld && collision.contactCount > 0)
            {
                Vector3 n = collision.GetContact(0).normal;
                n.y = 0f;
                if (n.sqrMagnitude > 0.01f)
                {
                    n.Normalize();
                    _rb.velocity = n * 1.4f;
                }
                OnPhysicalCollision?.Invoke(hitName);
            }
        }

        void OnCollisionStay(Collision collision)
        {
            if (IsPaused) return;
            if (collision.collider == null || collision.collider.isTrigger) return;
            string hitName = collision.collider.gameObject.name;
            if (hitName.Contains("Ground") || hitName.Contains("Road") || hitName.Contains("QuayFloor")) return;

            // Refresh active wall contact timestamp so leaning continuously NEVER re-arms collision!
            _activeContactWall = hitName;
            _lastWallContactTime = Time.unscaledTime;
            _lastWallContactPos = _rb.position;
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
