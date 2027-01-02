using Game.PortTrip.Core;
using UnityEngine;

namespace Game.PortTrip.Runtime
{
    public sealed class PortTripCameraController : MonoBehaviour
    {
        public Transform Target;
        public PortTripTruckController Truck;
        public bool OrbitMode = true;
        public bool PanoramaMode;
        public bool ChaseHeadingMode; // r7 Cloud: rotates smoothly behind truck heading (never flips on reverse/stop)
        public MapLandmark PanoramaTarget = MapLandmark.SeaportA;
        public bool UseCustomPanorama;
        public Vector3 CustomPanoramaPos;
        public Vector3 CustomPanoramaLook;
        public float MinX = -260f, MaxX = 260f, MinZ = -170f, MaxZ = 160f;

        // Legacy isometric offset (kept intact for r1-r6)
        public Vector3 FollowOffset = new Vector3(-20f, 30f, -28f);
        public float SmoothTime = 0.22f;
        public float LeadDistance = 9.5f;

        // Chase heading-up 3D framing (truck lower-center, wide road ahead!)
        public float ChaseDistance = 26f;
        public float ChaseHeight = 16.5f;
        public float ChaseLookAhead = 13f;
        public float YawSmoothTime = 0.20f;

        Vector3 _velocity;
        float _orbitAngle = 215f;
        float _currentYaw;
        float _yawVelocity;
        bool _yawInitialized;
        float _shakeTime;
        float _shakeAmp;

        public float CurrentCameraYaw => _currentYaw;

        public void TriggerShake(float amplitude = 0.45f, float duration = 0.24f)
        {
            _shakeAmp = amplitude;
            _shakeTime = duration;
        }

        public void SnapToTarget()
        {
            if (Target == null) return;
            _velocity = Vector3.zero;
            _yawVelocity = 0f;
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
                return;
            }

            if (Target == null) return;

            if (ChaseHeadingMode)
            {
                // Always follow truck NOSE yaw (eulerAngles.y), NEVER velocity — so reversing/stopping NEVER flips 180!
                float targetYaw = Target.eulerAngles.y;
                if (!_yawInitialized)
                {
                    _currentYaw = targetYaw;
                    _yawInitialized = true;
                }
                else
                {
                    // SmoothDampAngle uses Mathf.DeltaAngle internally -> ZERO 359/0 wrap-around jump!
                    _currentYaw = Mathf.SmoothDampAngle(_currentYaw, targetYaw, ref _yawVelocity, YawSmoothTime, Mathf.Infinity, clampedDt);
                }

                Quaternion yawRot = Quaternion.Euler(0f, _currentYaw, 0f);
                Vector3 headingFwd = yawRot * Vector3.forward;
                float speedBoost = 0f;
                if (Truck != null && Truck.ForwardSpeed > 0.5f)
                    speedBoost = Mathf.Clamp01(Truck.ForwardSpeed / Mathf.Max(1f, Truck.MaxForwardSpeed)) * 4.5f;

                Vector3 desiredPos = ClampCamera(Target.position - headingFwd * (ChaseDistance + speedBoost * 0.4f) + Vector3.up * ChaseHeight);
                Vector3 lookPoint = Target.position + headingFwd * (ChaseLookAhead + speedBoost) + Vector3.up * 1.4f;

                transform.position = Vector3.SmoothDamp(transform.position, desiredPos, ref _velocity, 0.14f, Mathf.Infinity, clampedDt) + shakeOffset;
                transform.LookAt(lookPoint);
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

        Vector3 ClampCamera(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, MinX, MaxX);
            p.y = Mathf.Clamp(p.y, 12f, 140f);
            p.z = Mathf.Clamp(p.z, MinZ, MaxZ);
            return p;
        }
    }
}
