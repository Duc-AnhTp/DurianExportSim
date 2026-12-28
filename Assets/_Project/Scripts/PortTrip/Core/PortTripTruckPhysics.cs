using System;

namespace Game.PortTrip.Core
{
    /// <summary>
    /// Tuning parameters for the kinematic bicycle-model reefer box truck.
    /// Calibrated for 5.1m x 2.25m light-medium truck on 14m harbor roads (95s SLA, 76s rush).
    /// Pure C# — shared identically between Unity FixedUpdate and automated unit/FPS tests.
    /// </summary>
    public sealed class TruckPhysicsParams
    {
        public float MaxForwardSpeed = 22.0f;       // ~79.2 km/h highway cruise
        public float MaxReverseSpeed = 6.5f;        // ~23.4 km/h controlled backing
        public float Acceleration = 9.5f;           // m/s^2 low-end launch (tapers smoothly with speed)
        public float ReverseAcceleration = 5.5f;    // m/s^2 gentle reverse pull
        public float BrakeDecel = 13.5f;            // m/s^2 (~1.38G presentation-friendly firm brake)
        public float CoastDecel = 2.4f;             // m/s^2 rolling resistance
        public float AeroDragCoeff = 0.004f;        // quadratic drag coefficient
        public float ThrottlePowerTaper = 0.55f;    // torque drop-off near top speed
        public float WheelbaseMeters = 3.0f;        // front-to-rear axle distance
        public float WheelRadiusMeters = 0.45f;     // tire radius for spin kinematics
        public float MaxSteerDegLowSpeed = 34.0f;   // low-speed turning lock (R_min ~4.45m, never pivots!)
        public float MaxSteerDegHighSpeed = 10.5f;  // highway steer limit (R ~16.2m at 79 km/h)
        public float SteerInputRateDeg = 130.0f;    // deg/s wheel turn speed
        public float SteerReturnRateDeg = 145.0f;   // deg/s auto-centering return speed
        public float ShiftStopThreshold = 0.25f;    // m/s must stop before F <-> R shift
        public float ShiftGateSeconds = 0.16f;      // brief pause at 0 m/s before gear flip
        public float MinMovingSpeedForYaw = 0.02f;  // zero rotation when stationary
        public float GrazingSlideThreshold = 0.55f; // dot(fwd, normal) threshold for side slide vs nose hit
        public float BounceSpeedNormal = 1.6f;      // m/s gentle nose/rear rebound away from wall
        public float SideBounceSpeedNormal = 0.9f;  // m/s gentle lateral push-out on side scrape
    }

    public struct TruckPhysicsState
    {
        public float ForwardSpeed;      // signed m/s (+ forward, - reverse)
        public float SteerAngleDeg;     // signed deg (+ right, - left)
        public float ShiftGateTimer;    // seconds remaining in neutral shift gate
        public int GearDirection;       // +1 forward, -1 reverse, 0 stopped/neutral
        public float WheelSpinDeg;      // cumulative tire rotation deg
        public float VisualPitchDeg;    // cosmetic squat/dive deg
        public float VisualRollDeg;     // cosmetic cornering lean deg
        public float LastAccelMps2;     // smoothed longitudinal acceleration
        public float LastYawRateRad;    // yaw angular velocity rad/s
    }

    public struct TruckStepOutput
    {
        public float ForwardSpeed;      // signed m/s
        public float AbsSpeed;          // magnitude m/s
        public float SpeedKmh;          // AbsSpeed * 3.6
        public float SteerAngleDeg;     // current front wheel angle deg
        public float YawDeltaRad;       // heading change for this physics step
        public float WheelSpinDeg;      // updated wheel spin deg
        public float VisualPitchDeg;    // updated cosmetic pitch
        public float VisualRollDeg;     // updated cosmetic roll
        public bool IsBraking;          // true when actively braking against motion or Space
        public bool IsReversing;        // true when moving backwards
    }

    public static class PortTripTruckPhysics
    {
        public static float ComputeMaxSteerDeg(float absSpeed, TruckPhysicsParams p)
        {
            float maxSpd = p.MaxForwardSpeed > 0.1f ? p.MaxForwardSpeed : 1f;
            float u = Clamp01(absSpeed / maxSpd);
            float t = (float)Math.Pow(u, 0.78);
            return p.MaxSteerDegLowSpeed + (p.MaxSteerDegHighSpeed - p.MaxSteerDegLowSpeed) * t;
        }

        public static float ComputeTurnRadius(float speed, float steerDeg, float wheelbaseMeters)
        {
            float absSteer = Math.Abs(steerDeg);
            if (absSteer < 0.05f || wheelbaseMeters <= 0.01f) return float.PositiveInfinity;
            float tan = (float)Math.Tan(absSteer * Math.PI / 180.0);
            if (Math.Abs(tan) < 1e-4f) return float.PositiveInfinity;
            return Math.Abs(wheelbaseMeters / tan);
        }

        public static TruckStepOutput Step(
            ref TruckPhysicsState s,
            float throttleInput,
            float steerInput,
            bool brakePressed,
            float dt,
            TruckPhysicsParams p)
        {
            if (dt <= 0f)
            {
                return new TruckStepOutput
                {
                    ForwardSpeed = s.ForwardSpeed,
                    AbsSpeed = Math.Abs(s.ForwardSpeed),
                    SpeedKmh = Math.Abs(s.ForwardSpeed) * 3.6f,
                    SteerAngleDeg = s.SteerAngleDeg,
                    YawDeltaRad = 0f,
                    WheelSpinDeg = s.WheelSpinDeg,
                    VisualPitchDeg = s.VisualPitchDeg,
                    VisualRollDeg = s.VisualRollDeg,
                    IsBraking = false,
                    IsReversing = s.ForwardSpeed < -0.05f
                };
            }

            float throttle = Clamp(throttleInput, -1f, 1f);
            float steer = Clamp(steerInput, -1f, 1f);
            float prevSpeed = s.ForwardSpeed;

            if (s.ShiftGateTimer > 0f)
                s.ShiftGateTimer = Math.Max(0f, s.ShiftGateTimer - dt);

            bool isBraking = brakePressed;
            float absSpeed = Math.Abs(s.ForwardSpeed);
            float dragDecel = p.CoastDecel + p.AeroDragCoeff * absSpeed * absSpeed;

            if (brakePressed)
            {
                s.ForwardSpeed = MoveTowards(s.ForwardSpeed, 0f, (p.BrakeDecel + p.AeroDragCoeff * absSpeed * absSpeed) * dt);
                if (Math.Abs(s.ForwardSpeed) <= p.ShiftStopThreshold)
                {
                    s.ForwardSpeed = 0f;
                    s.GearDirection = 0;
                }
            }
            else if (throttle > 0.05f)
            {
                if (s.ForwardSpeed < -p.ShiftStopThreshold)
                {
                    // Moving backward while pressing W -> brake smoothly toward 0 first
                    isBraking = true;
                    s.ForwardSpeed = MoveTowards(s.ForwardSpeed, 0f, p.BrakeDecel * dt);
                    if (Math.Abs(s.ForwardSpeed) <= p.ShiftStopThreshold)
                    {
                        s.ForwardSpeed = 0f;
                        s.GearDirection = 0;
                        s.ShiftGateTimer = p.ShiftGateSeconds;
                    }
                }
                else if (s.ShiftGateTimer <= 0f)
                {
                    s.GearDirection = 1;
                    float ratio = Clamp01(Math.Max(0f, s.ForwardSpeed) / Math.Max(0.1f, p.MaxForwardSpeed));
                    float driveAccel = p.Acceleration * (1f - p.ThrottlePowerTaper * (float)Math.Pow(ratio, 1.4));
                    float netAccel = Math.Max(0.4f, driveAccel - p.AeroDragCoeff * s.ForwardSpeed * s.ForwardSpeed);
                    float target = p.MaxForwardSpeed * throttle;
                    if (s.ForwardSpeed < target)
                        s.ForwardSpeed = MoveTowards(s.ForwardSpeed, target, netAccel * dt);
                    else
                        s.ForwardSpeed = MoveTowards(s.ForwardSpeed, target, dragDecel * dt);
                }
                else
                {
                    s.ForwardSpeed = 0f;
                }
            }
            else if (throttle < -0.05f)
            {
                if (s.ForwardSpeed > p.ShiftStopThreshold)
                {
                    // Moving forward while pressing S -> brake cleanly to 0 before engaging reverse
                    isBraking = true;
                    s.ForwardSpeed = MoveTowards(s.ForwardSpeed, 0f, p.BrakeDecel * dt);
                    if (s.ForwardSpeed <= p.ShiftStopThreshold)
                    {
                        s.ForwardSpeed = 0f;
                        s.GearDirection = 0;
                        s.ShiftGateTimer = p.ShiftGateSeconds;
                    }
                }
                else if (s.ShiftGateTimer <= 0f)
                {
                    s.GearDirection = -1;
                    float target = p.MaxReverseSpeed * throttle; // negative
                    float netAccel = p.ReverseAcceleration;
                    if (s.ForwardSpeed > target)
                        s.ForwardSpeed = MoveTowards(s.ForwardSpeed, target, netAccel * dt);
                    else
                        s.ForwardSpeed = MoveTowards(s.ForwardSpeed, target, dragDecel * dt);
                }
                else
                {
                    s.ForwardSpeed = 0f;
                }
            }
            else
            {
                // Coasting with natural inertia (rolling resistance + quadratic aero drag)
                s.ForwardSpeed = MoveTowards(s.ForwardSpeed, 0f, dragDecel * dt);
                if (Math.Abs(s.ForwardSpeed) < 0.04f)
                {
                    s.ForwardSpeed = 0f;
                    s.GearDirection = 0;
                }
            }

            // Speed-sensitive front wheel steering angle with auto-centering
            float maxSteer = ComputeMaxSteerDeg(Math.Abs(s.ForwardSpeed), p);
            float targetSteer = steer * maxSteer;
            if (Math.Abs(steer) > 0.01f)
            {
                s.SteerAngleDeg = MoveTowards(s.SteerAngleDeg, targetSteer, p.SteerInputRateDeg * dt);
            }
            else
            {
                // Faster self-centering at higher forward speed (realistic caster trail)
                float speedBoost = 1f + 0.55f * Clamp01(Math.Abs(s.ForwardSpeed) / Math.Max(0.1f, p.MaxForwardSpeed));
                s.SteerAngleDeg = MoveTowards(s.SteerAngleDeg, 0f, p.SteerReturnRateDeg * speedBoost * dt);
            }
            s.SteerAngleDeg = Clamp(s.SteerAngleDeg, -maxSteer, maxSteer);

            // Exact kinematic bicycle yaw rate: omega = (v / L) * tan(delta)
            // Automatically yields:
            // - ZERO yaw when v == 0 (never pivots in place!)
            // - Realistic reverse steering sign when v < 0
            // - Naturally bounded turning radius R = L / tan(delta)
            float yawRateRad = 0f;
            if (Math.Abs(s.ForwardSpeed) > p.MinMovingSpeedForYaw && p.WheelbaseMeters > 0.05f)
            {
                float steerRad = (float)(s.SteerAngleDeg * Math.PI / 180.0);
                yawRateRad = (s.ForwardSpeed / p.WheelbaseMeters) * (float)Math.Tan(steerRad);
            }
            float yawDeltaRad = yawRateRad * dt;
            s.LastYawRateRad = yawRateRad;

            // Tire rotation synchronized 1:1 with travel distance
            float circumference = Math.Max(0.1f, (float)(2.0 * Math.PI * p.WheelRadiusMeters));
            s.WheelSpinDeg += (s.ForwardSpeed * dt / circumference) * 360f;

            // Cosmetic chassis pitch (squat under accel, dive under brake) & lateral roll
            float rawAccel = (s.ForwardSpeed - prevSpeed) / dt;
            s.LastAccelMps2 = Lerp(s.LastAccelMps2, rawAccel, Clamp01(dt * 8f));
            float targetPitch = Clamp(-s.LastAccelMps2 * 0.22f, -3.2f, 3.6f); // positive = nose down on brake
            float latAccel = s.ForwardSpeed * yawRateRad;
            float targetRoll = Clamp(-latAccel * 0.16f, -3.2f, 3.2f);
            s.VisualPitchDeg = Lerp(s.VisualPitchDeg, targetPitch, Clamp01(dt * 9f));
            s.VisualRollDeg = Lerp(s.VisualRollDeg, targetRoll, Clamp01(dt * 9f));

            return new TruckStepOutput
            {
                ForwardSpeed = s.ForwardSpeed,
                AbsSpeed = Math.Abs(s.ForwardSpeed),
                SpeedKmh = Math.Abs(s.ForwardSpeed) * 3.6f,
                SteerAngleDeg = s.SteerAngleDeg,
                YawDeltaRad = yawDeltaRad,
                WheelSpinDeg = s.WheelSpinDeg,
                VisualPitchDeg = s.VisualPitchDeg,
                VisualRollDeg = s.VisualRollDeg,
                IsBraking = isBraking,
                IsReversing = s.ForwardSpeed < -0.05f
            };
        }

        /// <summary>
        /// Computes realistic wall collision velocity deflection preserving tangential slide on side scrapes
        /// while gently rebounding head-on/rear hits away from the obstacle.
        /// </summary>
        public static void ComputeCollisionDeflection(
            float velX, float velZ,
            float fwdX, float fwdZ,
            float normalX, float normalZ,
            TruckPhysicsParams p,
            out float outVelX, out float outVelZ,
            out float newForwardSpeed,
            out bool isHeadOrRearHit)
        {
            float nLen = (float)Math.Sqrt(normalX * normalX + normalZ * normalZ);
            if (nLen < 1e-4f)
            {
                outVelX = 0f; outVelZ = 0f; newForwardSpeed = 0f; isHeadOrRearHit = false;
                return;
            }
            float nx = normalX / nLen, nz = normalZ / nLen;
            float fLen = (float)Math.Sqrt(fwdX * fwdX + fwdZ * fwdZ);
            float fx = fLen > 1e-4f ? fwdX / fLen : 0f;
            float fz = fLen > 1e-4f ? fwdZ / fLen : 1f;

            float fDotN = Math.Abs(fx * nx + fz * nz);
            isHeadOrRearHit = fDotN >= p.GrazingSlideThreshold;

            float vn = velX * nx + velZ * nz;
            // Remove velocity moving into the wall
            float tx = velX - vn * nx;
            float tz = velZ - vn * nz;

            if (isHeadOrRearHit)
            {
                // Head-on or rear impact: damp tangential motion & rebound gently along normal
                float bounce = Math.Min(p.BounceSpeedNormal, Math.Max(0.75f, Math.Abs(vn) * 0.25f));
                outVelX = tx * 0.35f + nx * bounce;
                outVelZ = tz * 0.35f + nz * bounce;
                newForwardSpeed = (outVelX * fx + outVelZ * fz) * 0.3f;
            }
            else
            {
                // Grazing side scrape: keep 72% tangential glide so truck slides past walls without sticking!
                float bounce = p.SideBounceSpeedNormal;
                outVelX = tx * 0.72f + nx * bounce;
                outVelZ = tz * 0.72f + nz * bounce;
                newForwardSpeed = (outVelX * fx + outVelZ * fz);
            }
        }

        public static (float distance, float time) SimulateBrakeFrom(float startSpeed, float dt, TruckPhysicsParams p)
        {
            var s = new TruckPhysicsState { ForwardSpeed = startSpeed, GearDirection = startSpeed >= 0 ? 1 : -1 };
            float x = 0f, t = 0f;
            int guard = 0;
            while (Math.Abs(s.ForwardSpeed) > 0.02f && guard++ < 5000)
            {
                var o = Step(ref s, 0f, 0f, true, dt, p);
                x += Math.Abs(o.ForwardSpeed) * dt;
                t += dt;
            }
            return (x, t);
        }

        public static (float distance, float time) SimulateCoastFrom(float startSpeed, float stopThreshold, float dt, TruckPhysicsParams p)
        {
            var s = new TruckPhysicsState { ForwardSpeed = startSpeed, GearDirection = startSpeed >= 0 ? 1 : -1 };
            float x = 0f, t = 0f;
            int guard = 0;
            while (Math.Abs(s.ForwardSpeed) > stopThreshold && guard++ < 8000)
            {
                var o = Step(ref s, 0f, 0f, false, dt, p);
                x += Math.Abs(o.ForwardSpeed) * dt;
                t += dt;
            }
            return (x, t);
        }

        public static (float distance, float time) SimulateAccelTo(float targetSpeed, float dt, TruckPhysicsParams p)
        {
            var s = new TruckPhysicsState();
            float x = 0f, t = 0f;
            int guard = 0;
            while (s.ForwardSpeed < targetSpeed && guard++ < 5000)
            {
                var o = Step(ref s, 1f, 0f, false, dt, p);
                x += o.ForwardSpeed * dt;
                t += dt;
            }
            return (x, t);
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        static float Lerp(float a, float b, float t) => a + (b - a) * t;
        static float MoveTowards(float cur, float tgt, float maxDelta)
        {
            if (Math.Abs(tgt - cur) <= maxDelta) return tgt;
            return cur + Math.Sign(tgt - cur) * maxDelta;
        }
    }
}
