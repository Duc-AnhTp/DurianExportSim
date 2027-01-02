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
        public float MaxForwardSpeed = 25.0f;       // ~90.0 km/h highway cruise (owner-approved ceiling)
        public float MaxReverseSpeed = 6.5f;        // ~23.4 km/h controlled backing
        public float Acceleration = 6.8f;           // m/s^2 realistic loaded box-truck launch (~0.69G peak)
        public float ReverseAcceleration = 4.8f;    // m/s^2 gentle reverse pull
        public float BrakeDecel = 9.2f;             // m/s^2 firm ABS truck brake (~0.94G, ~1.0G peak w/ aero)
        public float CoastDecel = 1.9f;             // m/s^2 rolling resistance
        public float AeroDragCoeff = 0.0045f;       // quadratic drag coefficient
        public float ThrottlePowerTaper = 0.48f;    // torque drop-off near top speed
        public float WheelbaseMeters = 3.0f;        // front-to-rear axle distance
        public float WheelRadiusMeters = 0.45f;     // tire radius for spin kinematics
        public float MaxSteerDegLowSpeed = 32.0f;   // low-speed turning lock (R_min ~4.8m, never pivots!)
        public float MaxSteerDegHighSpeed = 9.5f;   // base highway curve before lateral grip cap
        public float MaxLatAccelG = 0.90f;          // tire lateral grip cap (~8.83 m/s^2, prevents 3G arcade turns!)
        public float SteerInputRateDeg = 115.0f;    // deg/s wheel turn speed
        public float SteerReturnRateDeg = 135.0f;   // deg/s auto-centering return speed
        public float MaxSteerClampRateDeg = 130.0f; // deg/s smooth envelope clamp rate (no snap on brake/accel!)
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
        public static float ComputeMaxSteerDeg(float absSpeed, TruckPhysicsParams p, float longDecelRatio = 0f)
        {
            float maxSpd = p.MaxForwardSpeed > 0.1f ? p.MaxForwardSpeed : 1f;
            float u = Clamp01(absSpeed / maxSpd);
            float t = (float)Math.Pow(u, 0.78);
            float baseDeg = p.MaxSteerDegLowSpeed + (p.MaxSteerDegHighSpeed - p.MaxSteerDegLowSpeed) * t;

            // Physical lateral tire grip cap + combined friction circle during braking-in-turn:
            // a_lat = (v^2 / L) * tan(delta) <= a_lat_avail
            if (absSpeed > 0.5f && p.WheelbaseMeters > 0.05f && p.MaxLatAccelG > 0.1f)
            {
                float rLong = Clamp01(longDecelRatio);
                // Keep >= 56% lateral authority under ABS braking so player never feels locked straight
                float frictionScale = (float)Math.Sqrt(Math.Max(0.32f, 1f - 0.68f * rLong * rLong));
                float aLatMax = p.MaxLatAccelG * 9.81f * frictionScale;
                float tanMax = (aLatMax * p.WheelbaseMeters) / (absSpeed * absSpeed);
                float gripDeg = (float)(Math.Atan(tanMax) * 180.0 / Math.PI);
                if (gripDeg < baseDeg) baseDeg = gripDeg;
            }
            return baseDeg;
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

            // Speed-sensitive front wheel steering angle with lateral grip cap, combined friction circle,
            // smooth envelope rate clamping (zero snap when braking or accelerating!), and auto-centering.
            float longDecel = Math.Max(0f, -(s.ForwardSpeed - prevSpeed) / dt);
            float gripRef = Math.Max(1.0f, p.MaxLatAccelG * 9.81f);
            float longDecelRatio = isBraking ? Clamp01(longDecel / Math.Max(gripRef, p.BrakeDecel)) : 0f;
            float maxSteer = ComputeMaxSteerDeg(Math.Abs(s.ForwardSpeed), p, longDecelRatio);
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
            // Gently pull steer angle into envelope without instant snap jumps
            if (Math.Abs(s.SteerAngleDeg) > maxSteer)
            {
                float clampedTarget = Math.Sign(s.SteerAngleDeg) * maxSteer;
                s.SteerAngleDeg = MoveTowards(s.SteerAngleDeg, clampedTarget, p.MaxSteerClampRateDeg * dt);
            }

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
