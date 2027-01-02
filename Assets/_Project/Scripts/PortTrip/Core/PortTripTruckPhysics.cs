using System;

namespace Game.PortTrip.Core
{
    /// <summary>
    /// Tuning parameters for the articulated white-blue Mùa Vàng tractor + 20ft reefer trailer.
    /// Straight-line cap: 25.0 m/s (90 km/h). Pure C# — shared identically between Unity FixedUpdate,
    /// AutoDrive, and automated unit/FPS/time-scale tests.
    /// </summary>
    public sealed class TruckPhysicsParams
    {
        public float MaxForwardSpeed = 25.0f;       // 90 km/h straight-line cap (Q2)
        public float MaxReverseSpeed = 6.5f;        // ~23.4 km/h controlled backing
        public float Acceleration = 11.5f;          // m/s^2 brisk launch, tapers smoothly with speed (Q3)
        public float ReverseAcceleration = 5.5f;    // m/s^2 gentle reverse pull
        public float BrakeDecel = 13.5f;            // m/s^2 firm progressive brake
        public float CoastDecel = 2.4f;             // m/s^2 rolling resistance
        public float AeroDragCoeff = 0.004f;        // quadratic drag coefficient
        public float ThrottlePowerTaper = 0.65f;    // torque drop-off approaching 90 km/h (Q3)
        public float WheelbaseMeters = 3.2f;        // tractor front-to-rear axle distance
        public float WheelRadiusMeters = 0.45f;     // tire radius for spin kinematics
        public float MaxSteerDegLowSpeed = 35.0f;   // responsive low-speed turning lock (Q4)
        public float MaxSteerDegHighSpeed = 10.5f;  // base highway steer limit at 90 km/h (Q4)
        public float MaxLatAccelG = 0.90f;          // v8 tire lateral grip cap (~8.83 m/s^2, prevents 3G arcade turns!)
        public float SteerInputRateDeg = 145.0f;    // deg/s wheel turn speed (immediate response)
        public float SteerReturnRateDeg = 165.0f;   // deg/s auto-centering return speed
        public float MaxSteerClampRateDeg = 130.0f; // v8 smooth envelope clamp rate (no snap on brake/accel!)
        public float ShiftStopThreshold = 0.25f;    // m/s must stop before F <-> R shift
        public float ShiftGateSeconds = 0.16f;      // brief pause at 0 m/s before gear flip
        public float MinMovingSpeedForYaw = 0.02f;  // zero rotation when stationary
        public float GrazingSlideThreshold = 0.55f; // dot(fwd, normal) threshold for side slide vs nose hit
        public float BounceSpeedNormal = 1.6f;      // m/s gentle nose/rear rebound away from wall
        public float SideBounceSpeedNormal = 0.9f;  // m/s gentle lateral push-out on side scrape

        // Articulated 20ft reefer container trailer parameters (Q6–Q9)
        public bool EnableTrailerArticulation = true;
        public float HitchLocalZ = -1.65f;              // fifth-wheel kingpin offset behind tractor origin
        public float TrailerKingpinToCenter = 2.40f;    // distance from kingpin back to 20ft box center
        public float TrailerKingpinToAxle = 4.65f;      // distance from kingpin back to trailer rear axle
        public float TrailerLengthMeters = 6.06f;       // ISO 20ft container length
        public float TrailerWidthMeters = 2.44f;        // ISO 20ft container width
        public float TractorLengthMeters = 5.20f;       // tractor visual/collision body length
        public float TractorWidthMeters = 2.35f;        // tractor visual/collision body width
        public float ArticulationWarnDeg = 42.0f;       // amber jackknife warning threshold (Q7)
        public float ArticulationCritDeg = 58.0f;       // red jackknife alert threshold (Q7)
        public float MaxArticulationDeg = 72.0f;        // mechanical kingpin stop limit
        public float ReverseSteerAssistFactor = 0.82f;  // mild steering softening while backing (Q7)
        public float ReverseAssistDeadzoneDeg = 3.0f;   // straighten assist activates beyond this angle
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

        // Articulated trailer state (Q6–Q7)
        public float ArticulationAngleDeg;  // tractorYaw - trailerYaw in [-MaxArticulationDeg, +MaxArticulationDeg]
        public float TrailerYawRateRad;     // rad/s
        public int JackknifeWarningLevel;   // 0=OK, 1=Amber warning, 2=Red critical
    }

    public struct TruckStepOutput
    {
        public float ForwardSpeed;          // signed m/s
        public float AbsSpeed;              // magnitude m/s
        public float SpeedKmh;              // AbsSpeed * 3.6
        public float SteerAngleDeg;         // current front wheel angle deg
        public float YawDeltaRad;           // tractor heading change for this physics step
        public float ArticulationAngleDeg;  // tractor - trailer angle deg
        public float TrailerYawDeltaRad;    // trailer world heading change this step
        public int JackknifeWarningLevel;   // 0/1/2
        public float WheelSpinDeg;          // updated wheel spin deg
        public float VisualPitchDeg;        // updated cosmetic pitch
        public float VisualRollDeg;         // updated cosmetic roll
        public bool IsBraking;              // true when actively braking against motion or Space
        public bool IsReversing;            // true when moving backwards
    }

    public struct TrailerPose
    {
        public float HitchX, HitchZ;
        public float CenterX, CenterZ;
        public float AxleX, AxleZ;
        public float RearX, RearZ;
        public float YawDeg;
        public float ArticulationDeg;
        public int WarningLevel;
    }

    public static class PortTripTruckPhysics
    {
        public static float ComputeMaxSteerDeg(float absSpeed, TruckPhysicsParams p, float longDecelRatio = 0f)
        {
            float maxSpd = p.MaxForwardSpeed > 0.1f ? p.MaxForwardSpeed : 1f;
            float u = Clamp01(absSpeed / maxSpd);
            float t = (float)Math.Pow(u, 0.78);
            float baseDeg = p.MaxSteerDegLowSpeed + (p.MaxSteerDegHighSpeed - p.MaxSteerDegLowSpeed) * t;

            // v8 physical lateral tire grip cap + combined friction circle during braking-in-turn
            if (absSpeed > 0.5f && p.WheelbaseMeters > 0.05f && p.MaxLatAccelG > 0.1f)
            {
                float rLong = Clamp01(longDecelRatio);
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

        /// <summary>
        /// Computes safe maximum speed through an upcoming turn accounting for the tractor + 20ft trailer swept path (Q5).
        /// </summary>
        public static float ComputeSafeCornerSpeed(float turnAngleDeg, TruckPhysicsParams p)
        {
            float absAng = Math.Abs(turnAngleDeg);
            if (absAng < 14f) return p.MaxForwardSpeed;
            if (absAng < 32f) return Math.Min(p.MaxForwardSpeed, 17.5f); // ~63 km/h gentle curve
            if (absAng < 55f) return Math.Min(p.MaxForwardSpeed, 12.0f); // ~43 km/h moderate sweep
            if (absAng < 110f) return Math.Min(p.MaxForwardSpeed, 7.8f); // ~28 km/h 90-deg corner (trailer swept clearance!)
            return Math.Min(p.MaxForwardSpeed, 5.2f);                    // ~18.7 km/h sharp/U-turn
        }

        public static float NormalizeAngleDeg(float deg)
        {
            float a = deg % 360f;
            if (a > 180f) a -= 360f;
            if (a < -180f) a += 360f;
            return a;
        }

        public static float DeltaAngleDeg(float fromDeg, float toDeg) => NormalizeAngleDeg(toDeg - fromDeg);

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
                    ArticulationAngleDeg = s.ArticulationAngleDeg,
                    TrailerYawDeltaRad = 0f,
                    JackknifeWarningLevel = s.JackknifeWarningLevel,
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
                    float driveAccel = p.Acceleration * (1f - p.ThrottlePowerTaper * (float)Math.Pow(ratio, 1.25));
                    float netAccel = Math.Max(0.5f, driveAccel - p.AeroDragCoeff * s.ForwardSpeed * s.ForwardSpeed);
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
                s.ForwardSpeed = MoveTowards(s.ForwardSpeed, 0f, dragDecel * dt);
                if (Math.Abs(s.ForwardSpeed) < 0.04f)
                {
                    s.ForwardSpeed = 0f;
                    s.GearDirection = 0;
                }
            }

            // Hard straight-line speed cap enforcement (never exceeded regardless of time scale!)
            s.ForwardSpeed = Clamp(s.ForwardSpeed, -p.MaxReverseSpeed, p.MaxForwardSpeed);

            // Speed-sensitive steering with v8 0.90g lateral grip cap, friction circle, smooth clamp, and light reverse assist (Q4, Q7)
            float longDecel = Math.Max(0f, -(s.ForwardSpeed - prevSpeed) / dt);
            float gripRef = Math.Max(1.0f, p.MaxLatAccelG * 9.81f);
            float longDecelRatio = isBraking ? Clamp01(longDecel / Math.Max(gripRef, p.BrakeDecel)) : 0f;
            float maxSteer = ComputeMaxSteerDeg(Math.Abs(s.ForwardSpeed), p, longDecelRatio);
            bool reversing = s.ForwardSpeed < -0.05f;
            float effectiveSteerInput = steer;
            if (reversing && p.EnableTrailerArticulation)
            {
                maxSteer *= p.ReverseSteerAssistFactor;
                if (Math.Abs(steer) < 0.05f && Math.Abs(s.ArticulationAngleDeg) > p.ReverseAssistDeadzoneDeg)
                {
                    float assistNorm = Clamp(-s.ArticulationAngleDeg / 38f, -0.35f, 0.35f);
                    effectiveSteerInput = assistNorm;
                }
            }

            float targetSteer = effectiveSteerInput * maxSteer;
            if (Math.Abs(effectiveSteerInput) > 0.01f)
            {
                s.SteerAngleDeg = MoveTowards(s.SteerAngleDeg, targetSteer, p.SteerInputRateDeg * dt);
            }
            else
            {
                float speedBoost = 1f + 0.55f * Clamp01(Math.Abs(s.ForwardSpeed) / Math.Max(0.1f, p.MaxForwardSpeed));
                s.SteerAngleDeg = MoveTowards(s.SteerAngleDeg, 0f, p.SteerReturnRateDeg * speedBoost * dt);
            }
            // Gently pull steer angle into grip envelope without instant snap jumps
            if (Math.Abs(s.SteerAngleDeg) > maxSteer)
            {
                float clampedTarget = Math.Sign(s.SteerAngleDeg) * maxSteer;
                s.SteerAngleDeg = MoveTowards(s.SteerAngleDeg, clampedTarget, p.MaxSteerClampRateDeg * dt);
            }

            // Exact kinematic bicycle yaw rate: omega_t = (v / L) * tan(delta)
            float yawRateRad = 0f;
            if (Math.Abs(s.ForwardSpeed) > p.MinMovingSpeedForYaw && p.WheelbaseMeters > 0.05f)
            {
                float steerRad = (float)(s.SteerAngleDeg * Math.PI / 180.0);
                yawRateRad = (s.ForwardSpeed / p.WheelbaseMeters) * (float)Math.Tan(steerRad);
            }
            float yawDeltaRad = yawRateRad * dt;
            s.LastYawRateRad = yawRateRad;

            // Articulated 20ft trailer kingpin kinematics (Q6–Q7)
            // psi = tractorYaw - trailerYaw
            // d(trailerYaw)/dt = (v / L_tr) * sin(psi) + (h / L_tr) * omega_t * cos(psi)
            // Wait check sign: hitch is at HitchLocalZ = -h behind tractor pivot (h > 0).
            // Rotating tractor RIGHT (+omega_t) swings hitch LEFT (-right_t).
            // At psi = 0, hitch moving LEFT drags trailer nose LEFT -> trailer yaw decreases (-omega_t * h / L_tr)!
            // So sign on hitch-offset term is MINUS (h / L_tr) * omega_t * cos(psi)!
            float trailerYawDeltaRad = 0f;
            if (p.EnableTrailerArticulation && p.TrailerKingpinToAxle > 0.5f && Math.Abs(s.ForwardSpeed) > p.MinMovingSpeedForYaw)
            {
                float h = -p.HitchLocalZ; // positive distance behind tractor origin
                float Ltr = p.TrailerKingpinToAxle;
                float psiRad = (float)(s.ArticulationAngleDeg * Math.PI / 180.0);
                float prevPsiDeg = s.ArticulationAngleDeg;

                float trailerYawRateRad = (s.ForwardSpeed / Ltr) * (float)Math.Sin(psiRad)
                                        - (h / Ltr) * yawRateRad * (float)Math.Cos(psiRad);
                trailerYawDeltaRad = trailerYawRateRad * dt;

                float newPsiDeg = prevPsiDeg + (yawDeltaRad - trailerYawDeltaRad) * (float)(180.0 / Math.PI);
                newPsiDeg = NormalizeAngleDeg(newPsiDeg);

                // Mechanical kingpin hard-stop clamp prevents impossible cab-through-trailer folding
                if (newPsiDeg > p.MaxArticulationDeg)
                {
                    newPsiDeg = p.MaxArticulationDeg;
                    trailerYawDeltaRad = yawDeltaRad - (newPsiDeg - prevPsiDeg) * (float)(Math.PI / 180.0);
                }
                else if (newPsiDeg < -p.MaxArticulationDeg)
                {
                    newPsiDeg = -p.MaxArticulationDeg;
                    trailerYawDeltaRad = yawDeltaRad - (newPsiDeg - prevPsiDeg) * (float)(Math.PI / 180.0);
                }

                s.ArticulationAngleDeg = newPsiDeg;
                s.TrailerYawRateRad = trailerYawDeltaRad / dt;
            }
            else if (!p.EnableTrailerArticulation)
            {
                s.ArticulationAngleDeg = 0f;
                s.TrailerYawRateRad = 0f;
            }
            else
            {
                s.TrailerYawRateRad = 0f;
            }

            float absPsi = Math.Abs(s.ArticulationAngleDeg);
            s.JackknifeWarningLevel = absPsi >= p.ArticulationCritDeg ? 2
                                    : (absPsi >= p.ArticulationWarnDeg ? 1 : 0);

            // Tire rotation synchronized 1:1 with travel distance
            float circumference = Math.Max(0.1f, (float)(2.0 * Math.PI * p.WheelRadiusMeters));
            s.WheelSpinDeg += (s.ForwardSpeed * dt / circumference) * 360f;

            // Cosmetic chassis pitch (squat under accel, dive under brake) & lateral roll
            float rawAccel = (s.ForwardSpeed - prevSpeed) / dt;
            s.LastAccelMps2 = Lerp(s.LastAccelMps2, rawAccel, Clamp01(dt * 8f));
            float targetPitch = Clamp(-s.LastAccelMps2 * 0.22f, -3.2f, 3.6f);
            float latAccel = s.ForwardSpeed * yawRateRad;
            float targetRoll = Clamp(-latAccel * 0.14f, -3.0f, 3.0f);
            s.VisualPitchDeg = Lerp(s.VisualPitchDeg, targetPitch, Clamp01(dt * 9f));
            s.VisualRollDeg = Lerp(s.VisualRollDeg, targetRoll, Clamp01(dt * 9f));

            return new TruckStepOutput
            {
                ForwardSpeed = s.ForwardSpeed,
                AbsSpeed = Math.Abs(s.ForwardSpeed),
                SpeedKmh = Math.Abs(s.ForwardSpeed) * 3.6f,
                SteerAngleDeg = s.SteerAngleDeg,
                YawDeltaRad = yawDeltaRad,
                ArticulationAngleDeg = s.ArticulationAngleDeg,
                TrailerYawDeltaRad = trailerYawDeltaRad,
                JackknifeWarningLevel = s.JackknifeWarningLevel,
                WheelSpinDeg = s.WheelSpinDeg,
                VisualPitchDeg = s.VisualPitchDeg,
                VisualRollDeg = s.VisualRollDeg,
                IsBraking = isBraking,
                IsReversing = reversing
            };
        }

        public static TrailerPose ComputeTrailerPose(
            float tractorX, float tractorZ, float tractorYawDeg,
            float articulationDeg, TruckPhysicsParams p)
        {
            float tRad = (float)(tractorYawDeg * Math.PI / 180.0);
            float tfx = (float)Math.Sin(tRad);
            float tfz = (float)Math.Cos(tRad);

            float hx = tractorX + tfx * p.HitchLocalZ;
            float hz = tractorZ + tfz * p.HitchLocalZ;

            float trYawDeg = NormalizeAngleDeg(tractorYawDeg - articulationDeg);
            float trRad = (float)(trYawDeg * Math.PI / 180.0);
            float trfx = (float)Math.Sin(trRad);
            float trfz = (float)Math.Cos(trRad);

            float cx = hx - trfx * p.TrailerKingpinToCenter;
            float cz = hz - trfz * p.TrailerKingpinToCenter;
            float ax = hx - trfx * p.TrailerKingpinToAxle;
            float az = hz - trfz * p.TrailerKingpinToAxle;
            float rx = hx - trfx * (p.TrailerKingpinToCenter + p.TrailerLengthMeters * 0.5f);
            float rz = hz - trfz * (p.TrailerKingpinToCenter + p.TrailerLengthMeters * 0.5f);

            float absPsi = Math.Abs(articulationDeg);
            int warn = absPsi >= p.ArticulationCritDeg ? 2 : (absPsi >= p.ArticulationWarnDeg ? 1 : 0);

            return new TrailerPose
            {
                HitchX = hx, HitchZ = hz,
                CenterX = cx, CenterZ = cz,
                AxleX = ax, AxleZ = az,
                RearX = rx, RearZ = rz,
                YawDeg = trYawDeg,
                ArticulationDeg = articulationDeg,
                WarningLevel = warn
            };
        }

        /// <summary>
        /// Checks whether the 20ft container trailer (NOT just the tractor cab!) sits inside a hub bay (Q9).
        /// Supports parking forward OR in reverse.
        /// </summary>
        public static bool IsTrailerInBay(
            float trailerCenterX, float trailerCenterZ, float trailerYawDeg,
            R7HubBay bay, TruckPhysicsParams p, float edgeMargin = 0.85f)
        {
            float halfBayX = bay.SizeX * 0.5f + edgeMargin;
            float halfBayZ = bay.SizeZ * 0.5f + edgeMargin;

            // Container center must clearly lie within bay
            if (Math.Abs(trailerCenterX - bay.CenterX) > halfBayX) return false;
            if (Math.Abs(trailerCenterZ - bay.CenterZ) > halfBayZ) return false;

            // Sample front & rear thirds of container length so "cab peeking in" never opens a transaction
            float rad = (float)(trailerYawDeg * Math.PI / 180.0);
            float fx = (float)Math.Sin(rad);
            float fz = (float)Math.Cos(rad);
            float sample = p.TrailerLengthMeters * 0.30f;

            float fpx = trailerCenterX + fx * sample;
            float fpz = trailerCenterZ + fz * sample;
            float rpx = trailerCenterX - fx * sample;
            float rpz = trailerCenterZ - fz * sample;

            bool frontIn = Math.Abs(fpx - bay.CenterX) <= halfBayX + 0.55f && Math.Abs(fpz - bay.CenterZ) <= halfBayZ + 0.55f;
            bool rearIn = Math.Abs(rpx - bay.CenterX) <= halfBayX + 0.55f && Math.Abs(rpz - bay.CenterZ) <= halfBayZ + 0.55f;
            return frontIn && rearIn;
        }

        /// <summary>
        /// Checks whether a point lies inside an axis-aligned rectangle (used by unit & clearance tests).
        /// </summary>
        public static bool DoesOrientedBoxOverlapAabb(
            float boxCx, float boxCz, float boxHalfW, float boxHalfL, float yawDeg,
            float aabbMinX, float aabbMaxX, float aabbMinZ, float aabbMaxZ)
        {
            float rad = (float)(yawDeg * Math.PI / 180.0);
            float fx = (float)Math.Sin(rad), fz = (float)Math.Cos(rad);
            float rx = (float)Math.Cos(rad), rz = -(float)Math.Sin(rad);

            float aabbCx = (aabbMinX + aabbMaxX) * 0.5f;
            float aabbCz = (aabbMinZ + aabbMaxZ) * 0.5f;
            float aabbHx = (aabbMaxX - aabbMinX) * 0.5f;
            float aabbHz = (aabbMaxZ - aabbMinZ) * 0.5f;

            float dx = boxCx - aabbCx, dz = boxCz - aabbCz;

            // SAT across 4 axes: world X, world Z, box right, box forward
            if (Math.Abs(dx) > aabbHx + Math.Abs(rx) * boxHalfW + Math.Abs(fx) * boxHalfL) return false;
            if (Math.Abs(dz) > aabbHz + Math.Abs(rz) * boxHalfW + Math.Abs(fz) * boxHalfL) return false;
            float projR = Math.Abs(dx * rx + dz * rz);
            if (projR > boxHalfW + Math.Abs(rx) * aabbHx + Math.Abs(rz) * aabbHz) return false;
            float projF = Math.Abs(dx * fx + dz * fz);
            if (projF > boxHalfL + Math.Abs(fx) * aabbHx + Math.Abs(fz) * aabbHz) return false;
            return true;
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
            float tx = velX - vn * nx;
            float tz = velZ - vn * nz;

            if (isHeadOrRearHit)
            {
                float bounce = Math.Min(p.BounceSpeedNormal, Math.Max(0.75f, Math.Abs(vn) * 0.25f));
                outVelX = tx * 0.35f + nx * bounce;
                outVelZ = tz * 0.35f + nz * bounce;
                newForwardSpeed = (outVelX * fx + outVelZ * fz) * 0.3f;
            }
            else
            {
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
