using System;

namespace Game.PortTrip.Core
{
    /// <summary>牵引车与二十英尺冷藏挂车的共用物理参数，供驾驶、自动驾驶和测试使用。</summary>
    public sealed class TruckPhysicsParams
    {
        public float MaxForwardSpeed = 25.0f;       // 直线限速每小时九十公里
        public float MaxReverseSpeed = 6.5f;        // 倒车限速约每小时二十三公里
        public float Acceleration = 11.5f;          // 起步加速度，随车速逐渐衰减
        public float ReverseAcceleration = 5.5f;    // 倒车加速度
        public float BrakeDecel = 12.0f;            // 渐进制动减速度
        public float CoastDecel = 2.4f;             // 滑行阻力产生的减速度
        public float AeroDragCoeff = 0.004f;        // 二次风阻系数
        public float ThrottlePowerTaper = 0.65f;    // 接近最高车速时的扭矩衰减
        public float WheelbaseMeters = 3.2f;        // 牵引车轴距，单位为米
        public float WheelRadiusMeters = TruckRigGeometry.WheelRadius;     // 计算车轮转动的轮胎半径
        public float MaxSteerDegLowSpeed = 42.0f;   // 低速最大转向角
        public float MaxSteerDegHighSpeed = 10.5f;  // 高速基础转向上限
        public float MaxLatAccelG = 0.90f;          // 轮胎横向加速度上限，单位为重力加速度
        public float SteerInputRateDeg = 145.0f;    // 每秒转向角度
        public float SteerReturnRateDeg = 165.0f;   // 每秒自动回正角度
        public float MaxSteerClampRateDeg = 130.0f; // 平滑收紧转向范围，防止加减速时突变
        public float ShiftStopThreshold = 0.25f;    // 前进与倒车换挡前的停车阈值
        public float ShiftGateSeconds = 0.16f;      // 换挡前在零速短暂停留
        public float MinMovingSpeedForYaw = 0.02f;  // 静止时不允许原地转向
        public float GrazingSlideThreshold = 0.55f; // 根据前向量和法线点积区分侧擦和正撞
        public float BounceSpeedNormal = 1.6f;      // 正面或尾部撞墙后的回弹速度
        public float SideBounceSpeedNormal = 0.9f;  // 侧擦时向外推离的速度

        // 二十英尺铰接式冷藏挂车参数
        public bool EnableTrailerArticulation = true;
        public float HitchLocalZ = -1.65f;              // 牵引销相对牵引车原点的后移量
        public float TrailerKingpinToCenter = 2.40f;    // 牵引销到货箱中心的距离
        public float TrailerKingpinToAxle = 4.65f;      // 牵引销到挂车后轴的距离
        public float TrailerLengthMeters = 6.06f;       // 标准货箱长度
        public float TrailerWidthMeters = 2.44f;        // 标准货箱宽度
        public float TractorLengthMeters = 5.20f;       // 车头模型和碰撞体长度
        public float TractorWidthMeters = 2.35f;        // 车头模型和碰撞体宽度
        public float ArticulationWarnDeg = 35.0f;       // 主动恢复铰接角的阈值
        public float ArticulationCritDeg = 45.0f;       // 接近操作上限时发出红色警告
        public float OperationalArticulationDeg = 48.0f; // 操作软上限，保留机械限位余量
        public float MaxArticulationDeg = 72.0f;        // 牵引销机械限位
        public float ReverseSteerAssistFactor = 0.82f;  // 倒车时略微减小转向灵敏度
        public float ReverseAssistDeadzoneDeg = 3.0f;   // 超过此角度时辅助回正
    }

    public struct TruckPhysicsState
    {
        public float ForwardSpeed;      // 速度以米每秒计，前进为正
        public float SteerAngleDeg;     // 转向角向右为正
        public float ShiftGateTimer;    // 换挡空挡剩余秒数
        public int GearDirection;       // 正一为前进，负一为倒车，零为停止或空挡
        public float WheelSpinDeg;      // 累计轮胎转角
        public float VisualPitchDeg;    // 车身俯仰显示角度
        public float VisualRollDeg;     // 转弯侧倾显示角度
        public float LastAccelMps2;     // 平滑后的纵向加速度
        public float LastYawRateRad;    // 偏航角速度，单位为弧度每秒

        // 铰接挂车状态
        public float ArticulationAngleDeg;  // 牵引车与挂车的航向差，受机械限位约束
        public float TrailerYawRateRad;     // 单位为弧度每秒
        public int JackknifeWarningLevel;   // 零为正常，一为黄色预警，二为红色警报
    }

    public struct TruckStepOutput
    {
        public float ForwardSpeed;          // 带方向的速度，单位为米每秒
        public float AbsSpeed;              // 速度绝对值，单位为米每秒
        public float SpeedKmh;              // 换算为千米每小时
        public float SteerAngleDeg;         // 当前前轮转角
        public float YawDeltaRad;           // 本次物理步的牵引车航向变化
        public float ArticulationAngleDeg;  // 牵引车与挂车的夹角
        public float TrailerYawDeltaRad;    // 本步挂车在世界坐标中的航向变化
        public int JackknifeWarningLevel;   // 折叠风险等级
        public float WheelSpinDeg;          // 更新后的轮胎转角
        public float VisualPitchDeg;        // 更新后的俯仰角
        public float VisualRollDeg;         // 更新后的侧倾角
        public bool IsBraking;              // 逆向制动或按住空格时为真
        public bool IsReversing;            // 倒车时为真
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

    // 以米为单位描述局部坐标中的车身和轮轴轮廓。
    public readonly struct RigBox
    {
        public readonly float X, Y, Z, Width, Height, Length;
        public RigBox(float x, float y, float z, float width, float height, float length)
        {
            X = x; Y = y; Z = z; Width = width; Height = height; Length = length;
        }
    }

    public static class TruckRigGeometry
    {
        public const float WheelRadius = 0.45f, TireHalfWidth = 0.24f, HalfTrack = 1.12f;
        public const float FrontAxleZ = 1.62f, RearAxleZ = -1.58f;
        public static readonly RigBox Chassis = new RigBox(0f, 0.60f, -0.02f, 1.18f, 0.28f, 5.04f);
        public static RigBox Fender(int side) => new RigBox(side * HalfTrack, 0.96f, RearAxleZ, 0.50f, 0.06f, 1.18f);

        // 深纵梁避开牵引车转动时扫过的空间。
        const float FrameStepZ = 0.70f;
        public static RigBox Frame(TruckPhysicsParams p)
        {
            float rear = -p.TrailerLengthMeters * 0.5f - 0.02f;
            return new RigBox(0f, 0.96f, (rear + FrameStepZ) / 2f, 1.54f, 0.18f, FrameStepZ - rear);
        }
        public static RigBox Bolster(TruckPhysicsParams p)
        {
            float front = p.TrailerLengthMeters * 0.5f;
            return new RigBox(0f, 1.035f, (front + FrameStepZ) / 2f, 1.54f, 0.03f, front - FrameStepZ);
        }
        public static RigBox Floor(TruckPhysicsParams p) =>
            new RigBox(0f, 1.12f, 0f, p.TrailerWidthMeters, 0.14f, p.TrailerLengthMeters);
    }

    public static class PortTripTruckPhysics
    {
        public static float ComputeMaxSteerDeg(float absSpeed, TruckPhysicsParams p, float longDecelRatio = 0f)
        {
            float maxSpd = p.MaxForwardSpeed > 0.1f ? p.MaxForwardSpeed : 1f;
            float u = Clamp01(absSpeed / maxSpd);
            float t = (float)Math.Pow(u, 0.78);
            float baseDeg = p.MaxSteerDegLowSpeed + (p.MaxSteerDegHighSpeed - p.MaxSteerDegLowSpeed) * t;

            // 用轮胎横向抓地力与摩擦圆限制转向。
            if (absSpeed > 0.5f && p.WheelbaseMeters > 0.05f && p.MaxLatAccelG > 0.1f)
            {
                float rLong = Clamp01(longDecelRatio);
                float frictionScale = (float)Math.Sqrt(Math.Max(0.60f, 1f - 0.40f * rLong * rLong));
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

        /// <summary>根据前方转弯角度估算安全车速。</summary>
        public static float ComputeSafeCornerSpeed(float turnAngleDeg, TruckPhysicsParams p)
        {
            float absAng = Math.Abs(turnAngleDeg);
            if (absAng < 14f) return p.MaxForwardSpeed;
            if (absAng < 32f) return Math.Min(p.MaxForwardSpeed, 17.5f); // 缓弯约每小时六十三公里
            if (absAng < 55f) return Math.Min(p.MaxForwardSpeed, 12.0f); // 中等弯道约每小时四十三公里
            if (absAng < 110f) return Math.Min(p.MaxForwardSpeed, 7.8f); // 直角弯约每小时二十八公里，为挂车留出空间
            return Math.Min(p.MaxForwardSpeed, 5.2f);                    // 急弯或掉头约每小时十九公里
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
            TruckPhysicsParams p,
            bool isAutoDrive = false)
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
            // 按转向幅度调节车速，直行时保留动力。
            float steerMagnitude = Math.Abs(steer);
            float steerBlendRaw = Clamp01((steerMagnitude - 0.45f) / 0.45f);
            float steerBlend = steerBlendRaw * steerBlendRaw * (3f - 2f * steerBlendRaw);
            float forwardCornerLimit = Lerp(p.MaxForwardSpeed, Math.Min(p.MaxForwardSpeed, 9.2f), steerBlend);
            float reverseCornerLimit = Lerp(p.MaxReverseSpeed, Math.Min(p.MaxReverseSpeed, 4.0f), steerBlend);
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
                    // 自动驾驶已通过油门表达目标车速，避免重复限速。
                    float target = isAutoDrive ? Math.Min(p.MaxForwardSpeed * throttle, forwardCornerLimit)
                                               : forwardCornerLimit * throttle;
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
                    float target = isAutoDrive ? Math.Max(p.MaxReverseSpeed * throttle, -reverseCornerLimit)
                                               : reverseCornerLimit * throttle;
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

            // 强制执行直线最高车速限制。
            s.ForwardSpeed = Clamp(s.ForwardSpeed, -p.MaxReverseSpeed, p.MaxForwardSpeed);

            // 根据车速和轮胎横向抓地力限制转角。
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
                    // 沿铰接角的方向修正转向。
                    float assistNorm = Clamp(s.ArticulationAngleDeg / 20f, -0.85f, 0.85f);
                    effectiveSteerInput = assistNorm;
                }
            }

            float targetSteer = effectiveSteerInput * maxSteer;
            if (Math.Abs(effectiveSteerInput) > 0.01f)
            {
                // 高速时降低方向变化速率，避免小幅输入引起晃动。
                float steerRate = Math.Min(p.SteerInputRateDeg, Math.Max(22.0f, maxSteer * 6.5f));
                s.SteerAngleDeg = MoveTowards(s.SteerAngleDeg, targetSteer, steerRate * dt);
            }
            else
            {
                float speedBoost = 1f + 0.55f * Clamp01(Math.Abs(s.ForwardSpeed) / Math.Max(0.1f, p.MaxForwardSpeed));
                s.SteerAngleDeg = MoveTowards(s.SteerAngleDeg, 0f, p.SteerReturnRateDeg * speedBoost * dt);
            }
            // 平滑地将前轮转角收回抓地力允许的区间。
            if (Math.Abs(s.SteerAngleDeg) > maxSteer)
            {
                float clampedTarget = Math.Sign(s.SteerAngleDeg) * maxSteer;
                s.SteerAngleDeg = MoveTowards(s.SteerAngleDeg, clampedTarget, p.MaxSteerClampRateDeg * dt);
            }

            // 按单轨模型由车速、轴距和转角计算偏航角速度。
            float yawRateRad = 0f;
            if (Math.Abs(s.ForwardSpeed) > p.MinMovingSpeedForYaw && p.WheelbaseMeters > 0.05f)
            {
                float steerRad = (float)(s.SteerAngleDeg * Math.PI / 180.0);
                yawRateRad = (s.ForwardSpeed / p.WheelbaseMeters) * (float)Math.Tan(steerRad);
            }
            float yawDeltaRad = yawRateRad * dt;
            s.LastYawRateRad = yawRateRad;

            // 根据牵引销运动更新冷藏挂车姿态。
            float trailerYawDeltaRad = 0f;
            if (p.EnableTrailerArticulation && p.TrailerKingpinToAxle > 0.5f && Math.Abs(s.ForwardSpeed) > p.MinMovingSpeedForYaw)
            {
                float h = -p.HitchLocalZ; // 向牵引车原点后方的距离为正
                float Ltr = p.TrailerKingpinToAxle;
                float psiRad = (float)(s.ArticulationAngleDeg * Math.PI / 180.0);
                float prevPsiDeg = s.ArticulationAngleDeg;

                float trailerYawRateRad = (s.ForwardSpeed / Ltr) * (float)Math.Sin(psiRad)
                                        - (h / Ltr) * yawRateRad * (float)Math.Cos(psiRad);
                trailerYawDeltaRad = trailerYawRateRad * dt;

                float newPsiDeg = prevPsiDeg + (yawDeltaRad - trailerYawDeltaRad) * (float)(180.0 / Math.PI);
                newPsiDeg = NormalizeAngleDeg(newPsiDeg);

                // 倒车或入位时先应用软限位，再由机械限位兜底。
                float articulationLimit = Math.Min(p.MaxArticulationDeg, p.OperationalArticulationDeg);
                if (newPsiDeg > articulationLimit)
                {
                    newPsiDeg = articulationLimit;
                    trailerYawDeltaRad = yawDeltaRad - (newPsiDeg - prevPsiDeg) * (float)(Math.PI / 180.0);
                }
                else if (newPsiDeg < -articulationLimit)
                {
                    newPsiDeg = -articulationLimit;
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

            // 按实际行驶距离同步车轮转动。
            float circumference = Math.Max(0.1f, (float)(2.0 * Math.PI * p.WheelRadiusMeters));
            s.WheelSpinDeg += (s.ForwardSpeed * dt / circumference) * 360f;

            // 用轻微俯仰表现加速抬头和刹车点头。
            float rawAccel = (s.ForwardSpeed - prevSpeed) / dt;
            s.LastAccelMps2 = Lerp(s.LastAccelMps2, rawAccel, Clamp01(dt * 8f));
            float targetPitch = Math.Abs(s.ForwardSpeed) <= 0.1f
                ? 0f
                : Clamp(-s.LastAccelMps2 * 0.065f, -0.85f, 1.0f);
            float latAccel = s.ForwardSpeed * yawRateRad;
            // 左手坐标系下绕正纵轴旋转使车顶向左倾斜。
            float targetRoll = Clamp(latAccel * 0.065f, -1.2f, 1.2f);
            float pitchBlend = Math.Abs(s.ForwardSpeed) <= 0.1f ? Clamp01(dt * 10f) : Clamp01(dt * 7f);
            s.VisualPitchDeg = Lerp(s.VisualPitchDeg, targetPitch, pitchBlend);
            s.VisualRollDeg = Lerp(s.VisualRollDeg, targetRoll, Clamp01(dt * 7f));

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

        public const float HubStopSpeed = 1.25f;

        public static bool CanOpenHub(R7HubId inside, R7HubId target, R7HubId dismissed,
                                      bool reopening, float speed, bool trailerInside)
        {
            return inside != R7HubId.None && inside == target && (dismissed == inside) == reopening
                && Math.Abs(speed) <= HubStopSpeed && trailerInside;
        }

        /// <summary>检查冷藏挂车是否进入车位，仅车头入位不算到达。</summary>
        public static bool IsTrailerInBay(
            float trailerCenterX, float trailerCenterZ, float trailerYawDeg,
            R7HubBay bay, TruckPhysicsParams p, float edgeMargin = 0.85f)
        {
            float halfBayX = bay.SizeX * 0.5f + edgeMargin;
            float halfBayZ = bay.SizeZ * 0.5f + edgeMargin;

            // 货箱中心必须明确位于车位内。
            if (Math.Abs(trailerCenterX - bay.CenterX) > halfBayX) return false;
            if (Math.Abs(trailerCenterZ - bay.CenterZ) > halfBayZ) return false;

            // 沿货箱前后各取采样点，防止车头单独触发到站。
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

        /// <summary>判断点是否位于轴对齐矩形内。</summary>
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

            // 在世界坐标双轴与车身双轴上执行分离轴检测。
            if (Math.Abs(dx) > aabbHx + Math.Abs(rx) * boxHalfW + Math.Abs(fx) * boxHalfL) return false;
            if (Math.Abs(dz) > aabbHz + Math.Abs(rz) * boxHalfW + Math.Abs(fz) * boxHalfL) return false;
            float projR = Math.Abs(dx * rx + dz * rz);
            if (projR > boxHalfW + Math.Abs(rx) * aabbHx + Math.Abs(rz) * aabbHz) return false;
            float projF = Math.Abs(dx * fx + dz * fz);
            if (projF > boxHalfL + Math.Abs(fx) * aabbHx + Math.Abs(fz) * aabbHz) return false;
            return true;
        }

        /// <summary>根据碰撞法线区分正撞回弹与沿墙滑行。</summary>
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
