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

    /// <summary>
    /// Pure C# stage-by-stage AutoDrive planner & controller (Q5, Q11–Q18).
    /// Shares the EXACT same physics, road graph, traffic signals, bay trailer check, and collision rules
    /// as manual driving. NEVER teleports, NEVER skips stations, NEVER makes trade choices.
    /// </summary>
    public sealed class PortTripAutoDriveController
    {
        public bool Enabled { get; private set; }
        public bool UsedInCurrentTrip { get; private set; } // Sticky per trip (Q14)
        public AutoDriveStatus Status { get; private set; } = AutoDriveStatus.Off;
        public R7HubId TargetHub { get; private set; } = R7HubId.None;
        public int CurrentTimeScale { get; private set; } = 1; // 1, 2, or 4 (demo only)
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
                CurrentTimeScale = 1; // Always return to x1 when disabling AutoDrive (Q15, Q17)
                Status = AutoDriveStatus.Off;
            }
        }

        public void TakeoverManual()
        {
            // Player pressed throttle/brake/steer: immediately yield at x1 without wiping velocity! (Q17)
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

            // If starting off-road inside a loading bay (e.g., Bank/Agro/Pack/Customs), FIRST exit straight onto the road
            // (reversing out cleanly if the road lies behind the cab — NEVER driving forward into the bay building!)
            if (g.OffRoadDistanceMeters > 6.5f)
            {
                _waypoints.Add((g.NearestRoadX, g.NearestRoadZ, true, false, false));
            }

            // Skip redundant first node if it's already behind us while moving past it toward the next node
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

            // Append smooth entry approach point aligned with the bay axis so the 20ft trailer pulls cleanly in
            var bay = PortTripR7RoadGraph.GetHubBay(targetHub);
            if (bay.IsOffRoadBay && g.NodePath.Count > 0)
            {
                var hubNode = graph.Nodes[g.NodePath[g.NodePath.Count - 1]];
                float dx = bay.CenterX - hubNode.X;
                float dz = bay.CenterZ - hubNode.Z;
                if (bay.SizeZ > bay.SizeX)
                {
                    // North-South bay offset east/west of road (AgroA, AgroB): pull in cleanly through widened gate opening!
                    float approachSign = Math.Sign(pz - bay.CenterZ);
                    if (Math.Abs(approachSign) < 0.1f) approachSign = -1f;
                    if (_waypoints.Count > 0) _waypoints.RemoveAt(_waypoints.Count - 1);
                    _waypoints.Add((hubNode.X, bay.CenterZ + approachSign * 14.0f, false, true, false));
                    _waypoints.Add((bay.CenterX * 0.55f + hubNode.X * 0.45f, bay.CenterZ + approachSign * 5.0f, false, true, false));
                    _waypoints.Add((bay.CenterX, bay.CenterZ - approachSign * 1.5f, false, true, true));
                }
                else
                {
                    // Bay is offset north/south of road (HQ, Bank, Packing, Customs):
                    // If approaching along the road from the SAME side as the bay (e.g., W_M -> PACK bay at x=-24.5),
                    // replace the hubNode overshoot with a direct pull-in at the bay's entrance!
                    if (g.NodePath.Count >= 2 && Math.Abs(hubNode.X - bay.CenterX) > 2.0f)
                    {
                        var prevN = graph.Nodes[g.NodePath[g.NodePath.Count - 2]];
                        if (Math.Abs(prevN.Z - hubNode.Z) < 2.0f && Math.Sign(prevN.X - hubNode.X) == Math.Sign(bay.CenterX - hubNode.X))
                        {
                            // Drop hubNode overshoot at the end of _waypoints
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
                        // Approaching from right/left straight into bay: pull parallel along bay X slightly on the curb side!
                        float enterDir = Math.Sign(px - bay.CenterX);
                        if (Math.Abs(enterDir) < 0.1f) enterDir = 1f;
                        // Replace hubNode with wide entry alignment slightly BEFORE the bay on the road edge
                        if (_waypoints.Count > 0) _waypoints.RemoveAt(_waypoints.Count - 1);
                        _waypoints.Add((bay.CenterX + enterDir * 12.0f, hubNode.Z, false, true, false));
                        _waypoints.Add((bay.CenterX + enterDir * 6.0f, bay.CenterZ, false, true, false));
                        _waypoints.Add((bay.CenterX - enterDir * 2.0f, bay.CenterZ, false, true, true));
                    }
                }
            }
            else if (_waypoints.Count > 0)
            {
                // On-road terminal destinations (SeaportA, LandPortB): mark final node as bayCenter
                // so AutoDrive decelerates smoothly into the gate arch instead of overshooting at 90 km/h!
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

            // Replan automatically if road blockage changed dynamically (Q18)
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

            // Check if trailer is already inside the destination bay (Q9)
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

            // Advance waypoints passed by tractor (plus overshoot-backtracking guard for bay entry points)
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

            // If starting off-road inside a loading bay and the road lies behind the cab,
            // reverse smoothly for up to 2.2s until clear of the dock apron, then shift forward onto the highway!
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
                    // Steer toward articulation sign (+steer when psi>0 in reverse) to actively straighten trailer out of bay!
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

            // Keep slight right-hand lane discipline on straight road segments before turning into bay
            if (!target.isBayCenter && !target.isBayEntry && _wpIndex > 0)
            {
                var prev = _waypoints[_wpIndex - 1];
                float sdx = target.x - prev.x, sdz = target.z - prev.z;
                float sLen = (float)Math.Sqrt(sdx * sdx + sdz * sdz);
                if (sLen > 14f)
                {
                    float ndx = sdx / sLen, ndz = sdz / sLen;
                    // Right perpendicular vector in XZ (+90 deg clockwise from forward): (ndz, -ndx)
                    float rpx = ndz, rpz = -ndx;
                    float distToTarget = (float)Math.Sqrt((target.x - px) * (target.x - px) + (target.z - pz) * (target.z - pz));
                    if (distToTarget > 16f)
                    {
                        tx += rpx * 1.5f;
                        tz += rpz * 1.5f;
                    }
                }
            }

            // Aim slightly deeper past the bay center so the 20ft TRAILER pulls completely into the bay!
            if (target.isBayCenter)
            {
                float dBay = (float)Math.Sqrt((bay.CenterX - px) * (bay.CenterX - px) + (bay.CenterZ - pz) * (bay.CenterZ - pz));
                float rigPullOffset = -p.HitchLocalZ + p.TrailerKingpinToCenter; // ~4.05m tractor ahead of trailer center
                if (dBay > 1.5f)
                {
                    // Project forward along current bay approach direction
                    float bx = bay.CenterX - px, bz = bay.CenterZ - pz;
                    float bLen = (float)Math.Sqrt(bx * bx + bz * bz);
                    if (bLen > 0.1f)
                    {
                        // Determine dominant entry axis so truck parks squarely aligned with bay
                // Aim along the bay's long axis WITHOUT drifting past the bay into the dock building!
                if (bay.SizeX >= bay.SizeZ)
                {
                    float sign = bx >= 0f ? 1f : -1f;
                    // For short south-offset bays like Packing (-24.5,-20.8) with Pack_Hall at z=-25.4,
                    // turn tightly onto the bay's Z line early so tractor clears the building wall cleanly!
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

            // Compute heading error angle (+ right, - left)
            float cross = fwdZ * toX - fwdX * toZ;
            float dot = fwdX * toX + fwdZ * toZ;
            float angDeg = (float)(Math.Atan2(cross, dot) * 180.0 / Math.PI);

            float steer = Math.Abs(angDeg) < 0.5f ? 0f : Clamp(angDeg / 22f, -1f, 1f);

            // 1. Traffic signal obey rule (Q12): identical PortTripSignalController as ambient traffic!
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
                cmd.Brake = true; // Hold brake (lights illuminated) while stopped at red/yellow!
                cmd.Steer = steer * 0.35f;
                cmd.TargetSpeedMps = 0f;
                cmd.WaitingAtRed = true;
                cmd.Status = Status;
                cmd.ReroutedAroundBlock = ReroutedFlag;
                return cmd;
            }

            // 2. Curvature slowdown considering tractor + 20ft trailer swept path (Q5)
            float desiredSpeed = p.MaxForwardSpeed;

            // Current heading error slowdown + closed-form turning-circle anti-orbit cap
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

            // Lookahead turn slowdown before reaching upcoming corner node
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
                    // Account for safe braking distance from current speed down to turnSpeed
                    float decel = p.BrakeDecel * 0.68f;
                    float brakeDist = (Math.Max(0f, currentForwardSpeed * currentForwardSpeed - turnSpeed * turnSpeed)) / (2f * decel);
                    if (distToTurn <= brakeDist + 13.0f)
                        desiredSpeed = Math.Min(desiredSpeed, turnSpeed);
                    else if (distToTurn <= brakeDist + 24.0f)
                        desiredSpeed = Math.Min(desiredSpeed, Math.Max(turnSpeed, (turnSpeed + p.MaxForwardSpeed) * 0.5f));
                }
            }

            // Slow smoothly for final bay entry:
            // - off-road curb bays use gentle 4.5/7.5/11.0 cap so 20ft trailer aligns squarely (psi ~5 deg!)
            // - on-road port arches (SeaportA, LandPortB) brake from highway speed via sqrt(dist*decel) so zero overshoot!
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
                // Entry waypoints can span a full road segment. Keep the tighter approach
                // cap for the last 18 m, leaving headroom for traffic and leg handoffs.
                desiredSpeed = Math.Min(desiredSpeed, distToAim > 18f ? 9.2f : 8.0f);
            }
            else
            {
                Status = AutoDriveStatus.Driving;
            }

            // Longitudinal throttle/coast/brake tracking with hysteresis to prevent bang-bang brake chatter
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
                throttle = 0.08f; // hold speed softly
            }
            else
            {
                throttle = 0f; // smooth coasting band before braking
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
