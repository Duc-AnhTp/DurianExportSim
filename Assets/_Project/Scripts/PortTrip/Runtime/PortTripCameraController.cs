using UnityEngine;

namespace Game.PortTrip.Runtime
{
    public sealed class PortTripCameraController : MonoBehaviour
    {
        public Transform Target;
        public PortTripTruckController Truck;
        public bool OrbitMode = true;
        public bool PanoramaMode;

        // Sunny isometric angle looking diagonally NE across the port toward ocean & cargo ship!
        public Vector3 FollowOffset = new Vector3(-18f, 22f, -21f);
        public float SmoothTime = 0.22f;
        public float LeadDistance = 4.2f;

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
                // Pulled-back scenic panorama framing FULL tops of both working gantry cranes, booms, cargo ship bridge, dockworkers & truck!
                Vector3 panPos = new Vector3(-2f, 34f, -14f);
                Vector3 panLook = new Vector3(29f, 11f, 40f);
                transform.position = Vector3.SmoothDamp(transform.position, panPos, ref _velocity, 0.45f, Mathf.Infinity, Mathf.Min(dt, 0.05f));
                transform.LookAt(panLook);
                return;
            }

            if (OrbitMode)
            {
                _orbitAngle += dt * 4.5f;
                float rad = _orbitAngle * Mathf.Deg2Rad;
                Vector3 center = new Vector3(6f, 2f, 4f);
                Vector3 orbitPos = center + new Vector3(Mathf.Cos(rad) * 76f, 46f, Mathf.Sin(rad) * 62f);
                transform.position = Vector3.Lerp(transform.position, orbitPos, Mathf.Clamp01(dt * 3f)) + shakeOffset;
                transform.LookAt(center);
                return;
            }

            if (Target == null) return;

            Vector3 lead = Vector3.zero;
            if (Truck != null && Truck.CurrentSpeed > 0.6f)
                lead = Target.forward * Mathf.Clamp01(Truck.ForwardSpeed / Truck.MaxForwardSpeed) * LeadDistance;

            Vector3 lookPoint = Target.position + Vector3.up * 1.4f + lead * 0.45f;
            Vector3 desiredPos = ClampCamera(Target.position + FollowOffset + lead * 0.65f);

            // Simple anti-occlusion guard: stay elevated above cranes/warehouses & never dip below deck/water
            transform.position = Vector3.SmoothDamp(transform.position, desiredPos, ref _velocity, SmoothTime, Mathf.Infinity, Mathf.Min(dt, 0.05f)) + shakeOffset;
            transform.LookAt(lookPoint);
        }

        static Vector3 ClampCamera(Vector3 p)
        {
            p.x = Mathf.Clamp(p.x, -86f, 66f);
            p.y = Mathf.Clamp(p.y, 14f, 52f);
            p.z = Mathf.Clamp(p.z, -66f, 44f);
            return p;
        }
    }
}
