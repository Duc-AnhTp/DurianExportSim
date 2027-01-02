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
        public MapLandmark PanoramaTarget = MapLandmark.SeaportA;
        public bool UseCustomPanorama;
        public Vector3 CustomPanoramaPos;
        public Vector3 CustomPanoramaLook;
        public float MinX = -260f, MaxX = 260f, MinZ = -170f, MaxZ = 160f;

        // Sunny isometric angle with generous look-ahead so upcoming intersections & bridges read clearly!
        public Vector3 FollowOffset = new Vector3(-20f, 30f, -28f);
        public float SmoothTime = 0.22f;
        public float LeadDistance = 9.5f;

        Vector3 _velocity;
        float _orbitAngle = 215f;
        float _shakeTime;
        float _shakeAmp;

        public void TriggerShake(float amplitude = 0.45f, float duration = 0.24f)
        {
            _shakeAmp = amplitude;
            _shakeTime = duration;
        }

        public void SnapToTarget()
        {
            if (Target == null) return;
            Vector3 desired = ClampCamera(Target.position + FollowOffset);
            transform.position = desired;
            transform.LookAt(Target.position + Vector3.up * 1.4f);
            _velocity = Vector3.zero;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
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
                transform.position = Vector3.SmoothDamp(transform.position, panPos, ref _velocity, 0.45f, Mathf.Infinity, Mathf.Min(dt, 0.05f));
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

            Vector3 lead = Vector3.zero;
            if (Truck != null && Truck.CurrentSpeed > 0.6f)
                lead = Target.forward * Mathf.Clamp01(Truck.ForwardSpeed / Truck.MaxForwardSpeed) * LeadDistance;

            Vector3 lookPoint = Target.position + Vector3.up * 1.6f + lead * 0.6f;
            Vector3 desiredPos = ClampCamera(Target.position + FollowOffset + lead * 0.85f);

            transform.position = Vector3.SmoothDamp(transform.position, desiredPos, ref _velocity, SmoothTime, Mathf.Infinity, Mathf.Min(dt, 0.05f)) + shakeOffset;
            transform.LookAt(lookPoint);
        }

        Vector3 ClampCamera(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, MinX, MaxX);
            p.y = Mathf.Clamp(p.y, 16f, 140f);
            p.z = Mathf.Clamp(p.z, MinZ, MaxZ);
            return p;
        }
    }
}
