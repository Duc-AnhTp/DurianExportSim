using System;
using System.Collections.Generic;

namespace Game.PortTrip.Core
{
    public enum AutoDriveStatus
    {
        Off = 0,
        Driving = 1,
        WaitingSignal = 2,
        ApproachBay = 3,
        BrakingToPark = 4,
        Arrived = 5,
        BlockedNoRoute = 6
    }

    public struct AutoDriveCommand
    {
        public float Throttle;
        public float Steer;
        public bool Brake;
        public float TargetSpeedMps;
        public AutoDriveStatus Status;
        public bool WaitingAtRed;
        public bool ReroutedAroundBlock;
    }

    /// <summary>按运输阶段规划路线并控制自动驾驶，逻辑与引擎解耦。</summary>
    public sealed class PortTripAutoDriveController
    {
        public bool Enabled { get; private set; }
        public bool UsedInCurrentTrip { get; private set; } // 本次运输使用过辅助驾驶后持续保留标记
        public AutoDriveStatus Status { get; private set; } = AutoDriveStatus.Off;
        public R7HubId TargetHub { get; private set; } = R7HubId.None;
        public int CurrentTimeScale { get; private set; } = 1; // 支持一倍、两倍，演示时可选四倍
        public bool DemoX4Allowed { get; set; } = false;
        public bool ReroutedFlag { get; private set; }
        public float SignalWaitAccumSeconds { get; private set; }
        public int RouteNodeCount => _waypoints.Count;

        readonly List<(float x, float z, bool isBayExit, bool isBayEntry, bool isBayCenter)> _waypoints =
            new List<(float, float, bool, bool, bool)>();
        int _wpIndex;
        bool _forceStopUntilDecision;
        bool _brakingLatch;
        string _lastBlockedSig = "";
        float _reverseExitTimer;

        public void ResetTrip()
        {
            Enabled = false;
            UsedInCurrentTrip = false;
            Status = AutoDriveStatus.Off;
            TargetHub = R7HubId.None;
            CurrentTimeScale = 1;
            ReroutedFlag = false;
            SignalWaitAccumSeconds = 0f;
            _forceStopUntilDecision = false;
            _brakingLatch = false;
            _waypoints.Clear();
            _wpIndex = 0;
            _reverseExitTimer = 0f;
            _lastBlockedSig = "";
        }

        public void ResetTimeScaleForNewLeg()
        {
            CurrentTimeScale = 1;
        }

        public void SetEnabled(bool enabled, bool markTripAssisted = true)
        {
            if (enabled)
            {
                Enabled = true;
                if (markTripAssisted) UsedInCurrentTrip = true;
                _forceStopUntilDecision = false;
                if (Status == AutoDriveStatus.Off || Status == AutoDriveStatus.Arrived)
                    Status = AutoDriveStatus.Driving;
            }
            else
            {
                Enabled = false;
                _brakingLatch = false;
                _reverseExitTimer = 0f;
                CurrentTimeScale = 1; // 退出自动驾驶后恢复正常倍速。
                Status = AutoDriveStatus.Off;
            }
        }

        public void TakeoverManual()
        {
            // 玩家操作油门、刹车或方向时立即交还控制权。
            if (Enabled || CurrentTimeScale != 1)
            {
                Enabled = false;
                CurrentTimeScale = 1;
                Status = AutoDriveStatus.Off;
            }
        }

        public int SetTimeScale(int scale)
        {
            if (!Enabled)
            {
                CurrentTimeScale = 1;
                return CurrentTimeScale;
            }
            if (scale == 4 && DemoX4Allowed) CurrentTimeScale = 4;
            else if (scale == 2) CurrentTimeScale = 2;
            else CurrentTimeScale = 1;
            return CurrentTimeScale;
        }

        public int CycleTimeScale()
        {
            if (!Enabled) return 1;
            if (CurrentTimeScale == 1) return SetTimeScale(2);
            if (CurrentTimeScale == 2 && DemoX4Allowed) return SetTimeScale(4);
            return SetTimeScale(1);
        }

        public void ClearBlockedStop()
        {
            _forceStopUntilDecision = false;
            if (Enabled) Status = AutoDriveStatus.Driving;
        }

        public bool PlanRoute(
            PortTripR7RoadGraph graph,
            float px, float pz, float fwdX, float fwdZ,
            R7HubId targetHub)
        {
            TargetHub = targetHub;
            _waypoints.Clear();
            _wpIndex = 0;
            _reverseExitTimer = 0f;
            _brakingLatch = false;
            _lastBlockedSig = BuildBlockedSignature(graph);

            if (graph == null || targetHub == R7HubId.None)
            {
                Status = AutoDriveStatus.Off;
                return false;
            }

            string nodeId = PortTripR7RoadGraph.NodeIdForHub(targetHub);
            var g = graph.ComputeGuidance(px, pz, fwdX, fwdZ, nodeId);
            if (!g.Valid || g.NodePath == null || g.NodePath.Count == 0)
            {
                Status = AutoDriveStatus.BlockedNoRoute;
                _forceStopUntilDecision = true;
                return false;
            }

            ReroutedFlag = graph.BlockedEdges.Count > 0;

            // 从道路外的装卸区出发时，先规划驶回道路的路径。
            if (g.OffRoadDistanceMeters > 6.5f)
            {
                _waypoints.Add((g.NearestRoadX, g.NearestRoadZ, true, false, false));
            }

            // 若首个路点已经在车后，跳过冗余路点。
            int startNodeIdx = 0;
            if (g.NodePath.Count >= 2 && g.OffRoadDistanceMeters > 6.5f)
            {
                var n0 = graph.Nodes[g.NodePath[0]];
                float d0 = (float)Math.Sqrt((n0.X - g.NearestRoadX) * (n0.X - g.NearestRoadX) + (n0.Z - g.NearestRoadZ) * (n0.Z - g.NearestRoadZ));
                if (d0 < 2.5f) startNodeIdx = 1;
            }
            for (int i = startNodeIdx; i < g.NodePath.Count; i++)
            {
                var n = graph.Nodes[g.NodePath[i]];
                _waypoints.Add((n.X, n.Z, false, false, false));
            }

            // 添加对准车位的进场引导点。
            var bay = PortTripR7RoadGraph.GetHubBay(targetHub);
            if (bay.IsOffRoadBay && g.NodePath.Count > 0)
            {
                var hubNode = graph.Nodes[g.NodePath[g.NodePath.Count - 1]];
                float dx = bay.CenterX - hubNode.X;
                float dz = bay.CenterZ - hubNode.Z;
                if (bay.SizeZ > bay.SizeX)
                {
                    // 南北向车位分布在道路的东西两侧。
                    float approachSign = Math.Sign(pz - bay.CenterZ);
                    if (Math.Abs(approachSign) < 0.1f) approachSign = -1f;
                    if (_waypoints.Count > 0) _waypoints.RemoveAt(_waypoints.Count - 1);
                    _waypoints.Add((hubNode.X, bay.CenterZ + approachSign * 14.0f, false, true, false));
                    _waypoints.Add((bay.CenterX * 0.55f + hubNode.X * 0.45f, bay.CenterZ + approachSign * 5.0f, false, true, false));
                    _waypoints.Add((bay.CenterX, bay.CenterZ - approachSign * 1.5f, false, true, true));
                }
                else
                {
                    // 东西向车位分布在道路的南北两侧。
                    if (g.NodePath.Count >= 2 && Math.Abs(hubNode.X - bay.CenterX) > 2.0f)
                    {
                        var prevN = graph.Nodes[g.NodePath[g.NodePath.Count - 2]];
                        if (Math.Abs(prevN.Z - hubNode.Z) < 2.0f && Math.Sign(prevN.X - hubNode.X) == Math.Sign(bay.CenterX - hubNode.X))
                        {
                            // 移除会导致越过终点的枢纽路点。
                            if (_waypoints.Count > 0) _waypoints.RemoveAt(_waypoints.Count - 1);
                            float enterOffset = Math.Sign(prevN.X - bay.CenterX) * 11.0f;
                            _waypoints.Add((bay.CenterX + enterOffset, hubNode.Z, false, true, false));
                            _waypoints.Add((bay.CenterX, bay.CenterZ, false, true, true));
                        }
                        else
                        {
                            float enterOffset = Math.Sign(hubNode.X - bay.CenterX) * 10.0f;
                            _waypoints.Add((bay.CenterX + enterOffset, hubNode.Z, false, true, false));
                            _waypoints.Add((bay.CenterX, bay.CenterZ, false, true, true));
                        }
                    }
                    else
                    {
                        // 从侧面直入车位时，预留牵引车前伸空间。
                        float enterDir = Math.Sign(px - bay.CenterX);
                        if (Math.Abs(enterDir) < 0.1f) enterDir = 1f;
                        // 在枢纽之前布置宽转弯的对齐点。
                        if (_waypoints.Count > 0) _waypoints.RemoveAt(_waypoints.Count - 1);
                        _waypoints.Add((bay.CenterX + enterDir * 12.0f, hubNode.Z, false, true, false));
                        _waypoints.Add((bay.CenterX + enterDir * 6.0f, bay.CenterZ, false, true, false));
                        _waypoints.Add((bay.CenterX - enterDir * 2.0f, bay.CenterZ, false, true, true));
                    }
                }
            }
            else if (_waypoints.Count > 0)
            {
                // 海港和陆路口岸在道路上直接停车。
                var last = _waypoints[_waypoints.Count - 1];
                _waypoints[_waypoints.Count - 1] = (last.x, last.z, false, false, true);
            }

            Status = Enabled ? AutoDriveStatus.Driving : AutoDriveStatus.Off;
            return true;
        }

        public AutoDriveCommand Evaluate(
            PortTripR7RoadGraph graph,
            PortTripSignalController signals,
            float px, float pz, float tractorYawDeg,
            float currentForwardSpeed,
            float trailerCenterX, float trailerCenterZ, float trailerYawDeg,
            TruckPhysicsParams p,
            float dt)
        {
            var cmd = new AutoDriveCommand { Status = Status };
            if (!Enabled || TargetHub == R7HubId.None)
            {
                cmd.Status = AutoDriveStatus.Off;
                return cmd;
            }

            float rad = (float)(tractorYawDeg * Math.PI / 180.0);
            float fwdX = (float)Math.Sin(rad);
            float fwdZ = (float)Math.Cos(rad);

            // 道路阻塞情况变化时自动重新规划。
            string curBlockedSig = BuildBlockedSignature(graph);
            if (curBlockedSig != _lastBlockedSig || _waypoints.Count == 0)
            {
                bool ok = PlanRoute(graph, px, pz, fwdX, fwdZ, TargetHub);
                if (!ok)
                {
                    cmd.Brake = true;
                    cmd.Status = AutoDriveStatus.BlockedNoRoute;
                    return cmd;
                }
            }

            if (_forceStopUntilDecision)
            {
                cmd.Brake = true;
                cmd.Status = AutoDriveStatus.BlockedNoRoute;
                return cmd;
            }

            // 检查挂车是否已经进入目标车位。
            var bay = PortTripR7RoadGraph.GetHubBay(TargetHub);
            bool trailerInBay = PortTripTruckPhysics.IsTrailerInBay(trailerCenterX, trailerCenterZ, trailerYawDeg, bay, p);
            if (trailerInBay)
            {
                _brakingLatch = false;
                Status = Math.Abs(currentForwardSpeed) <= 0.35f ? AutoDriveStatus.Arrived : AutoDriveStatus.BrakingToPark;
                cmd.Brake = Math.Abs(currentForwardSpeed) > 0.15f;
                cmd.Throttle = 0f;
                cmd.Steer = 0f;
                cmd.TargetSpeedMps = 0f;
                cmd.Status = Status;
                cmd.ReroutedAroundBlock = ReroutedFlag;
                return cmd;
            }

            // 越过路点后推进索引，避免回头绕圈。
            while (_wpIndex < _waypoints.Count - 1)
            {
                var wp = _waypoints[_wpIndex];
                float dx = wp.x - px, dz = wp.z - pz;
                float dist = (float)Math.Sqrt(dx * dx + dz * dz);
                float passRadius = wp.isBayExit ? 5.8f : (wp.isBayEntry ? 5.2f : (_wpIndex == 1 ? 4.8f : 7.8f));
                bool passed = dist <= passRadius;
                if (!passed && wp.isBayEntry && dist <= 12.0f)
                {
                    var nxt = _waypoints[_wpIndex + 1];
                    float ndx = nxt.x - px, ndz = nxt.z - pz;
                    float distNext = (float)Math.Sqrt(ndx * ndx + ndz * ndz);
                    float fwdDotWp = fwdX * dx + fwdZ * dz;
                    if (fwdDotWp < -0.5f && distNext < dist + 0.5f)
                        passed = true;
                }
                if (passed) _wpIndex++;
                else break;
            }

            var target = _waypoints[_wpIndex];
            float tx = target.x, tz = target.z;

            // 从装卸区驶上道路时调整车头方向。
            if (target.isBayExit)
            {
                float ex = tx - px, ez = tz - pz;
                float eDot = fwdX * ex + fwdZ * ez;
                float eDist = (float)Math.Sqrt(ex * ex + ez * ez);
                if (eDist <= 5.8f || _reverseExitTimer >= 4.0f)
                {
                    _wpIndex = Math.Min(_wpIndex + 1, _waypoints.Count - 1);
                    target = _waypoints[_wpIndex];
                    tx = target.x; tz = target.z;
                    _reverseExitTimer = 0f;
                }
                else if (eDot < -0.05f)
                {
                    if (dt > 0f) _reverseExitTimer += dt;
                    float psiRad = (float)(Math.Atan2(Math.Sin(tractorYawDeg * Math.PI / 180.0 - trailerYawDeg * Math.PI / 180.0),
                                                      Math.Cos(tractorYawDeg * Math.PI / 180.0 - trailerYawDeg * Math.PI / 180.0)));
                    float psiDeg = psiRad * (float)(180.0 / Math.PI);
                    // 沿铰接角的方向修正转向，减小折角。
                    float revSteer = Clamp(psiDeg / 14f, -0.95f, 0.95f);
                    float reverseThrottle = Math.Abs(psiDeg) >= 35f ? -0.10f : -0.30f;
                    cmd.Throttle = currentForwardSpeed < -1.90f ? 0f : reverseThrottle;
                    cmd.Steer = revSteer;
                    cmd.Brake = currentForwardSpeed < -2.0f;
                    cmd.TargetSpeedMps = -2.0f;
                    cmd.Status = AutoDriveStatus.ApproachBay;
                    cmd.ReroutedAroundBlock = ReroutedFlag;
                    return cmd;
                }
            }

            // 直道略靠右行驶。
            if (!target.isBayCenter && !target.isBayEntry && _wpIndex > 0)
            {
                var prev = _waypoints[_wpIndex - 1];
                float sdx = target.x - prev.x, sdz = target.z - prev.z;
                float sLen = (float)Math.Sqrt(sdx * sdx + sdz * sdz);
                if (sLen > 14f)
                {
                    float ndx = sdx / sLen, ndz = sdz / sLen;
                    // 在水平面上顺时针旋转九十度得到右侧单位向量。
                    float rpx = ndz, rpz = -ndx;
                    float distToTarget = (float)Math.Sqrt((target.x - px) * (target.x - px) + (target.z - pz) * (target.z - pz));
                    if (distToTarget > 16f)
                    {
                        tx += rpx * 1.5f;
                        tz += rpz * 1.5f;
                    }
                }
            }

            // 瞄准车位中心前方，让冷藏挂车也能完全入位。
            if (target.isBayCenter)
            {
                float dBay = (float)Math.Sqrt((bay.CenterX - px) * (bay.CenterX - px) + (bay.CenterZ - pz) * (bay.CenterZ - pz));
                float rigPullOffset = -p.HitchLocalZ + p.TrailerKingpinToCenter; // 牵引车参考点领先挂车中心约四米
                if (dBay > 1.5f)
                {
                    // 沿当前进场方向向前投影。
                    float bx = bay.CenterX - px, bz = bay.CenterZ - pz;
                    float bLen = (float)Math.Sqrt(bx * bx + bz * bz);
                    if (bLen > 0.1f)
                    {
                        // 根据主要进场轴线摆正车身。
                if (bay.SizeX >= bay.SizeZ)
                {
                    float sign = bx >= 0f ? 1f : -1f;
                    // 包装中心等南侧短车位需要缩短进场距离。
                    float aimX = Clamp(bay.CenterX + sign * rigPullOffset * 0.72f, bay.CenterX - bay.SizeX * 0.45f, bay.CenterX + bay.SizeX * 0.45f);
                    tx = aimX;
                    tz = bay.CenterZ;
                }
                else
                {
                    float sign = bz >= 0f ? 1f : -1f;
                    float aimZ = Clamp(bay.CenterZ + sign * rigPullOffset * 0.72f, bay.CenterZ - bay.SizeZ * 0.45f, bay.CenterZ + bay.SizeZ * 0.45f);
                    tx = bay.CenterX;
                    tz = aimZ;
                }
                    }
                }
            }

            float toX = tx - px, toZ = tz - pz;
            float distToAim = (float)Math.Sqrt(toX * toX + toZ * toZ);

            // 航向误差向右为正，向左为负。
            float cross = fwdZ * toX - fwdX * toZ;
            float dot = fwdX * toX + fwdZ * toZ;
            float angDeg = (float)(Math.Atan2(cross, dot) * 180.0 / Math.PI);

            float steer = Math.Abs(angDeg) < 0.5f ? 0f : Clamp(angDeg / 22f, -1f, 1f);

            // 自动驾驶与手动驾驶共用信号灯判定。
            bool waitSignal = false;
            if (signals != null && !target.isBayCenter)
            {
                float lookahead = Math.Max(18.0f, (currentForwardSpeed * currentForwardSpeed) / (2f * Math.Max(4f, p.BrakeDecel * 0.75f)) + 6.0f);
                waitSignal = signals.ShouldAmbientVehicleStop(px, pz, fwdX, fwdZ, Math.Abs(currentForwardSpeed), lookahead);
            }

            if (waitSignal)
            {
                _brakingLatch = false;
                Status = AutoDriveStatus.WaitingSignal;
                if (dt > 0f) SignalWaitAccumSeconds += dt;
                cmd.Throttle = 0f;
                cmd.Brake = true; // 等灯时保持制动并点亮刹车灯。
                cmd.Steer = steer * 0.35f;
                cmd.TargetSpeedMps = 0f;
                cmd.WaitingAtRed = true;
                cmd.Status = Status;
                cmd.ReroutedAroundBlock = ReroutedFlag;
                return cmd;
            }

            // 按牵引车和挂车组合的转弯曲率限速。
            float desiredSpeed = p.MaxForwardSpeed;

            // 根据航向误差和转弯半径计算限速。
            float absAng = Math.Abs(angDeg);
            desiredSpeed = Math.Min(desiredSpeed, PortTripTruckPhysics.ComputeSafeCornerSpeed(angDeg, p));
            if (absAng > 18f && distToAim > 0.5f && distToAim < 40f)
            {
                bool inYard = target.isBayEntry || target.isBayCenter;
                if (absAng > 89f)
                {
                    desiredSpeed = Math.Min(desiredSpeed, inYard ? 2.4f : 3.2f);
                }
                else
                {
                    float sinTheta = (float)Math.Sin(absAng * Math.PI / 180.0);
                    float rReq = distToAim / Math.Max(0.25f, 2f * sinTheta);
                    float aLat = Math.Max(2.0f, p.MaxLatAccelG * 9.81f);
                    float margin = inYard ? 0.60f : 0.72f;
                    float vArc = (float)Math.Sqrt(margin * aLat * rReq);
                    float vFloor = inYard ? 2.0f : 2.2f;
                    desiredSpeed = Math.Min(desiredSpeed, Math.Max(vFloor, vArc));
                }
            }

            // 预判前方弯道并提前减速。
            if (_wpIndex < _waypoints.Count - 1)
            {
                var curWp = _waypoints[_wpIndex];
                var nxtWp = _waypoints[_wpIndex + 1];
                float inX = curWp.x - px, inZ = curWp.z - pz;
                float outX = nxtWp.x - curWp.x, outZ = nxtWp.z - curWp.z;
                float distToTurn = (float)Math.Sqrt(inX * inX + inZ * inZ);
                if (distToTurn > 0.5f && (outX * outX + outZ * outZ) > 1.0f)
                {
                    float turnAng = PortTripRoadGraph.SignedAngleDeg(inX, inZ, outX, outZ);
                    float turnSpeed = PortTripTruckPhysics.ComputeSafeCornerSpeed(turnAng, p);
                    // 根据当前速度预留安全制动距离。
                    float decel = p.BrakeDecel * 0.68f;
                    float brakeDist = (Math.Max(0f, currentForwardSpeed * currentForwardSpeed - turnSpeed * turnSpeed)) / (2f * decel);
                    if (distToTurn <= brakeDist + 13.0f)
                        desiredSpeed = Math.Min(desiredSpeed, turnSpeed);
                    else if (distToTurn <= brakeDist + 24.0f)
                        desiredSpeed = Math.Min(desiredSpeed, Math.Max(turnSpeed, (turnSpeed + p.MaxForwardSpeed) * 0.5f));
                }
            }

            // 靠近终点时按车位类型平稳减速。
            if (target.isBayCenter)
            {
                Status = AutoDriveStatus.ApproachBay;
                float approachCap;
                if (bay.IsOffRoadBay)
                {
                    approachCap = distToAim < 8f ? 4.5f : (distToAim < 18f ? 7.5f : 11.0f);
                }
                else
                {
                    float decelCap = (float)Math.Sqrt(Math.Max(0f, distToAim - 2.0f) * Math.Max(6.0f, p.BrakeDecel * 0.72f));
                    approachCap = distToAim < 8f ? 4.2f : Math.Min(p.MaxForwardSpeed, Math.Max(4.2f, decelCap));
                }
                desiredSpeed = Math.Min(desiredSpeed, approachCap);
            }
            else if (target.isBayEntry)
            {
                Status = AutoDriveStatus.ApproachBay;
                // 进场路点可能跨越整段道路，接近车位后再降至低速。
                desiredSpeed = Math.Min(desiredSpeed, distToAim > 18f ? 9.2f : 8.0f);
            }
            else
            {
                Status = AutoDriveStatus.Driving;
            }

            // 通过不同的加减速阈值避免油门和制动频繁切换。
            float spdErr = desiredSpeed - currentForwardSpeed;
            bool inTightZone = target.isBayEntry || target.isBayCenter || absAng > 45f;
            float brakeEngageBand = inTightZone ? -1.1f : -1.8f;
            float brakeReleaseBand = inTightZone ? -0.15f : -0.25f;

            if (absAng > 65f)
            {
                float sharpCap = (target.isBayEntry || target.isBayCenter) ? 2.4f : 4.2f;
                desiredSpeed = Math.Min(desiredSpeed, sharpCap);
                spdErr = desiredSpeed - currentForwardSpeed;
                brakeEngageBand = -0.65f;
                brakeReleaseBand = -0.05f;
            }

            if (_brakingLatch)
            {
                if (spdErr >= brakeReleaseBand) _brakingLatch = false;
            }
            else if (spdErr < brakeEngageBand)
            {
                _brakingLatch = true;
            }

            bool brake = _brakingLatch;
            float throttle = 0f;
            if (brake)
            {
                throttle = 0f;
            }
            else if (spdErr > 0.25f)
            {
                throttle = Clamp(spdErr / 4.5f + 0.25f, 0.25f, 1.0f);
                if (absAng > 65f) throttle = Math.Min(throttle, 0.30f);
            }
            else if (spdErr > -0.15f)
            {
                throttle = 0.08f; // 轻柔维持车速
            }
            else
            {
                throttle = 0f; // 制动前留出滑行区间
            }

            cmd.Throttle = throttle;
            cmd.Steer = steer;
            cmd.Brake = brake;
            cmd.TargetSpeedMps = desiredSpeed;
            cmd.Status = Status;
            cmd.ReroutedAroundBlock = ReroutedFlag;
            return cmd;
        }

        static string BuildBlockedSignature(PortTripR7RoadGraph graph)
        {
            if (graph == null || graph.BlockedEdges.Count == 0) return "";
            var list = new List<int>(graph.BlockedEdges);
            list.Sort();
            return string.Join(",", list);
        }

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);
    }
}
