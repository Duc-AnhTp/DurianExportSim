using Game.PortTrip.Core;
using UnityEngine;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// Dynamic elevated rear chase camera tailored for the articulated tractor + 20ft reefer trailer (Q8):
    /// - High behind tail so container rear doors, seal & road ahead stay crisp
    /// - Smoothly widens FOV & pulls slightly back during turns to show trailer swing
    /// - Transitions smoothly to an angled overhead yard camera when reversing (never flips 180!)
    /// - Soft anti-occlusion sphere-cast so buildings never hide the rig
    /// </summary>
    public sealed class PortTripCameraController : MonoBehaviour
    {
        public Transform Target;
        public PortTripTruckController Truck;
        public bool OrbitMode = true;
        public bool PanoramaMode;
        public bool ChaseHeadingMode;
        public MapLandmark PanoramaTarget = MapLandmark.SeaportA;
        public bool UseCustomPanorama;
        public Vector3 CustomPanoramaPos;
        public Vector3 CustomPanoramaLook;
        public float MinX = -260f, MaxX = 260f, MinZ = -170f, MaxZ = 160f;

        // Legacy isometric offset (kept intact for r1-r6)
        public Vector3 FollowOffset = new Vector3(-20f, 30f, -28f);
        public float SmoothTime = 0.22f;
        public float LeadDistance = 9.5f;

        // Articulated high rear chase framing (Q8)
        public float ChaseDistance = 26.5f;
        public float ChaseHeight = 16.5f;
        public float ChaseLookAhead = 12.5f;
        public float BaseFov = 46f;
        public float TurnFovBonus = 9.5f;
        public float ReverseYardHeight = 25.5f;
        public float ReverseYardBack = 20.0f;
        public float YawSmoothTime = 0.22f;
        public bool EnableAntiOcclusion = true;
        public float MinOcclusionDistance = 10.0f;

        public bool IsOccluded { get; private set; }
        public bool IsReverseYardMode { get; private set; }
        public float CurrentCameraDistance { get; private set; }
        public float CurrentCameraYaw => _currentYaw;

        Camera _cam;
        Vector3 _velocity;
        float _orbitAngle = 215f;
        float _currentYaw;
        float _yawVelocity;
        bool _yawInitialized;
        float _shakeTime;
        float _shakeAmp;
        float _occlusionFrac = 1f;
        float _turnBlend;
        float _reverseBlend;
        readonly RaycastHit[] _occHits = new RaycastHit[12];
        readonly Collider[] _camOverlaps = new Collider[8];

        void Awake()
        {
            _cam = GetComponent<Camera>();
        }

        public void TriggerShake(float amplitude = 0.45f, float duration = 0.24f)
        {
            _shakeAmp = amplitude;
            _shakeTime = duration;
        }

        public void SnapPanorama()
        {
            if (!UseCustomPanorama) return;
            _velocity = Vector3.zero;
            transform.position = CustomPanoramaPos;
            transform.LookAt(CustomPanoramaLook);
        }

        public void SnapToTarget()
        {
            if (Target == null) return;
            _velocity = Vector3.zero;
            _yawVelocity = 0f;
            _turnBlend = 0f;
            _reverseBlend = 0f;
            if (_cam == null) _cam = GetComponent<Camera>();
            if (ChaseHeadingMode)
            {
                _currentYaw = Target.eulerAngles.y;
                _yawInitialized = true;
                Quaternion rot = Quaternion.Euler(0f, _currentYaw, 0f);
                Vector3 back = rot * new Vector3(0f, 0f, -ChaseDistance);
                Vector3 desired = ClampCamera(Target.position + back + Vector3.up * ChaseHeight);
                Vector3 lookPt = Target.position + (rot * Vector3.forward) * ChaseLookAhead + Vector3.up * 1.4f;
                transform.position = desired;
                transform.LookAt(lookPt);
                if (_cam != null) _cam.fieldOfView = BaseFov;
            }
            else
            {
                Vector3 desired = ClampCamera(Target.position + FollowOffset);
                transform.position = desired;
                transform.LookAt(Target.position + Vector3.up * 1.4f);
            }
        }

        void LateUpdate()
        {
            if (_cam == null) _cam = GetComponent<Camera>();
            float dt = Time.unscaledDeltaTime;
            float clampedDt = Mathf.Min(dt, 0.05f);
            Vector3 shakeOffset = Vector3.zero;
            if (_shakeTime > 0f)
            {
                _shakeTime -= dt;
                float s = Mathf.Clamp01(_shakeTime / 0.24f) * _shakeAmp;
                shakeOffset = new Vector3(
                    Mathf.Sin(Time.unscaledTime * 55f) * s,
                    Mathf.Cos(Time.unscaledTime * 47f) * s * 0.5f,
                    0f);
            }

            if (PanoramaMode)
            {
                Vector3 panPos;
                Vector3 panLook;
                if (UseCustomPanorama)
                {
                    panPos = CustomPanoramaPos;
                    panLook = CustomPanoramaLook;
                }
                else if (PanoramaTarget == MapLandmark.LandBorderB)
                {
                    panPos = new Vector3(130f, 34f, 44f);
                    panLook = new Vector3(172f, 10f, 98f);
                }
                else
                {
                    panPos = new Vector3(-192f, 34f, 52f);
                    panLook = new Vector3(-155f, 10f, 110f);
                }
                transform.position = Vector3.SmoothDamp(transform.position, panPos, ref _velocity, 0.45f, Mathf.Infinity, clampedDt);
                transform.LookAt(panLook);
                if (_cam != null) _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 45f, clampedDt * 4f);
                return;
            }

            if (OrbitMode)
            {
                _orbitAngle += dt * 3.8f;
                float rad = _orbitAngle * Mathf.Deg2Rad;
                Vector3 center = new Vector3(0f, 4f, 15f);
                Vector3 orbitPos = center + new Vector3(Mathf.Cos(rad) * 195f, 115f, Mathf.Sin(rad) * 155f);
                transform.position = Vector3.Lerp(transform.position, orbitPos, Mathf.Clamp01(dt * 3f)) + shakeOffset;
                transform.LookAt(center);
                if (_cam != null) _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, 45f, clampedDt * 4f);
                return;
            }

            if (Target == null) return;

            if (ChaseHeadingMode)
            {
                // Always follow tractor cab yaw (never flips 180 on reverse!)
                float targetYaw = Target.eulerAngles.y;
                if (!_yawInitialized)
                {
                    _currentYaw = targetYaw;
                    _yawInitialized = true;
                }
                else
                {
                    _currentYaw = Mathf.SmoothDampAngle(_currentYaw, targetYaw, ref _yawVelocity, YawSmoothTime, Mathf.Infinity, clampedDt);
                }

                // Dynamic turn widening & reverse yard mode (Q8)
                float turnTarget = 0f;
                bool reversing = false;
                if (Truck != null)
                {
                    float steerFrac = Mathf.Clamp01(Mathf.Abs(Truck.CurrentSteerDeg) / 28f);
                    float psiFrac = Mathf.Clamp01(Mathf.Abs(Truck.ArticulationAngleDeg) / 42f);
                    turnTarget = Mathf.Max(steerFrac, psiFrac);
                    reversing = Truck.IsReversing;
                }
                IsReverseYardMode = reversing;

                _turnBlend = Mathf.Lerp(_turnBlend, turnTarget, Mathf.Clamp01(clampedDt * 4.5f));
                _reverseBlend = Mathf.Lerp(_reverseBlend, reversing ? 1f : 0f, Mathf.Clamp01(clampedDt * 3.8f));

                Quaternion yawRot = Quaternion.Euler(0f, _currentYaw, 0f);
                Vector3 headingFwd = yawRot * Vector3.forward;
                Vector3 headingRight = yawRot * Vector3.right;

                float speedBoost = 0f;
                if (Truck != null && Truck.ForwardSpeed > 0.5f)
                    speedBoost = Mathf.Clamp01(Truck.ForwardSpeed / Mathf.Max(1f, Truck.MaxForwardSpeed)) * 5.0f;

                float normalDist = ChaseDistance + speedBoost * 0.35f + _turnBlend * 3.5f;
                float normalHeight = ChaseHeight + _turnBlend * 2.8f;

                // Reverse yard view: elevated slightly offset angle to frame trailer tail + parking bay clearly
                float activeDist = Mathf.Lerp(normalDist, ReverseYardBack, _reverseBlend);
                float activeHeight = Mathf.Lerp(normalHeight, ReverseYardHeight, _reverseBlend);
                float sideOffset = _reverseBlend * 5.2f;

                Vector3 lookAnchor = Target.position + Vector3.up * 2.2f;
                Vector3 focusBase = (Truck != null && _reverseBlend > 0.05f)
                    ? Vector3.Lerp(Target.position, Truck.TrailerWorldCenter, _reverseBlend * 0.65f)
                    : Target.position;

                Vector3 desiredPos = ClampCamera(focusBase - headingFwd * activeDist + headingRight * sideOffset + Vector3.up * activeHeight);
                Vector3 lookPoint = focusBase + headingFwd * Mathf.Lerp(ChaseLookAhead + speedBoost, -3.5f, _reverseBlend) + Vector3.up * 1.4f;

                // Soft anti-occlusion sphere-cast ignoring both tractor AND trailer colliders!
                float targetFrac = 1f;
                IsOccluded = false;
                if (EnableAntiOcclusion)
                {
                    Vector3 toCam = desiredPos - lookAnchor;
                    float dist = toCam.magnitude;
                    if (dist > MinOcclusionDistance + 0.5f)
                    {
                        Vector3 dir = toCam / dist;
                        int hits = Physics.SphereCastNonAlloc(lookAnchor, 0.85f, dir, _occHits, dist - 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        float closest = dist;
                        for (int i = 0; i < hits; i++)
                        {
                            var col = _occHits[i].collider;
                            if (col == null) continue;
                            if (col.transform == Target || col.transform.IsChildOf(Target)) continue;
                            if (Truck != null && Truck.TrailerTransform != null && (col.transform == Truck.TrailerTransform || col.transform.IsChildOf(Truck.TrailerTransform))) continue;
                            string nm = col.gameObject.name;
                            if (nm.Contains("LandSouth") || nm.Contains("LandNorth") || nm.Contains("Ground") || nm.Contains("Deck") || nm.Contains("Road")) continue;
                            if (_occHits[i].distance < closest && _occHits[i].distance > 1.5f)
                                closest = _occHits[i].distance;
                        }
                        if (closest < dist)
                        {
                            IsOccluded = true;
                            float clampedDist = Mathf.Max(MinOcclusionDistance, closest - 1.0f);
                            targetFrac = Mathf.Clamp01(clampedDist / dist);
                        }
                    }
                }
                float fracSpeed = targetFrac < _occlusionFrac ? 9f : 2.8f;
                _occlusionFrac = Mathf.Lerp(_occlusionFrac, targetFrac, Mathf.Clamp01(clampedDt * fracSpeed));

                Vector3 finalDesired = Vector3.Lerp(lookAnchor + Vector3.up * (activeHeight * 0.52f), desiredPos, _occlusionFrac);
                if (IsOccluded)
                    finalDesired.y = Mathf.Max(finalDesired.y, Target.position.y + activeHeight + 4.0f);
                finalDesired.y = Mathf.Max(finalDesired.y, Target.position.y + 9.0f);
                finalDesired = PushCameraOutsideSolids(finalDesired);
                finalDesired = ClampCamera(finalDesired);

                Vector3 nextPos = Vector3.SmoothDamp(transform.position, finalDesired, ref _velocity, 0.14f, Mathf.Infinity, clampedDt) + shakeOffset;
                transform.position = PushCameraOutsideSolids(nextPos);
                transform.LookAt(lookPoint);
                CurrentCameraDistance = Vector3.Distance(transform.position, Target.position);

                if (_cam != null)
                {
                    float targetFov = BaseFov + _turnBlend * TurnFovBonus + _reverseBlend * 6.0f;
                    _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, Mathf.Clamp01(clampedDt * 5.0f));
                }
                return;
            }

            Vector3 lead = Vector3.zero;
            if (Truck != null && Truck.CurrentSpeed > 0.6f)
                lead = Target.forward * Mathf.Clamp01(Truck.ForwardSpeed / Truck.MaxForwardSpeed) * LeadDistance;

            Vector3 isoLook = Target.position + Vector3.up * 1.6f + lead * 0.6f;
            Vector3 isoPos = ClampCamera(Target.position + FollowOffset + lead * 0.85f);

            transform.position = Vector3.SmoothDamp(transform.position, isoPos, ref _velocity, SmoothTime, Mathf.Infinity, clampedDt) + shakeOffset;
            transform.LookAt(isoLook);
        }

        Vector3 PushCameraOutsideSolids(Vector3 camPos)
        {
            int n = Physics.OverlapSphereNonAlloc(camPos, 0.9f, _camOverlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = _camOverlaps[i];
                if (c == null) continue;
                if (Target != null && (c.transform == Target || c.transform.IsChildOf(Target))) continue;
                if (Truck != null && Truck.TrailerTransform != null && (c.transform == Truck.TrailerTransform || c.transform.IsChildOf(Truck.TrailerTransform))) continue;
                string nm = c.gameObject.name;
                if (nm.Contains("LandSouth") || nm.Contains("LandNorth") || nm.Contains("Ground") || nm.Contains("Deck") || nm.Contains("Road")) continue;
                if (c.bounds.Contains(camPos))
                {
                    camPos.y = Mathf.Max(camPos.y, c.bounds.max.y + 3.2f);
                    IsOccluded = true;
                }
            }
            return camPos;
        }

        Vector3 ClampCamera(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, MinX, MaxX);
            p.y = Mathf.Clamp(p.y, 12f, 140f);
            p.z = Mathf.Clamp(p.z, MinZ, MaxZ);
            return p;
        }
    }
}
