using System;
using System.Collections.Generic;
using Game.PortTrip.Core;

internal static class Program
{
    static int _passed;
    static int _failed;

    static void AssertEq<T>(T expected, T actual, string name)
    {
        if (EqualityComparer<T>.Default.Equals(expected, actual))
        {
            _passed++;
        }
        else
        {
            _failed++;
            Console.Error.WriteLine($"FAIL: {name} | expected={expected} | actual={actual}");
        }
    }

    static void AssertTrue(bool cond, string name)
    {
        if (cond) _passed++;
        else
        {
            _failed++;
            Console.Error.WriteLine($"FAIL: {name}");
        }
    }

    static int Main()
    {
        TestEconomyAndCashTimelines();
        TestDrivingDeadlineBoundary();
        TestRankingReversalAndScore();
        TestCheckpointSequenceAndAntiDuplicate();
        TestCollisionCooldownAndZeroMoneyPenalty();
        TestPauseFreezesTimer();
        TestFullResetInvariants();
        TestMultiTouchNoStick();
        TestHistoryCodecRoundtripAndCorrupt();
        TestLocalizationCoverage();
        TestTruckPhysicsKinematicsAndFpsParity();
        TestTrafficSignalsNoConflictAndStopZones();
        TestHubBaysSeparatedFromIntersections();

        Console.WriteLine($"PORT_TRIP_TESTS: passed={_passed}, failed={_failed}");
        if (_failed == 0)
        {
            Console.WriteLine("ALL PORT TRIP UNIT TESTS PASSED!");
            return 0;
        }
        return 1;
    }

    static void TestEconomyAndCashTimelines()
    {
        var compOnTime = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.OnTimeDay30, 62.5);
        // A Day 30 on-time drive
        AssertEq(-900, compOnTime.A_Day30.NetCashAtDelivery, "A30.NetCashAtDelivery");
        AssertEq(1015, compOnTime.A_Day30.ReceivableAtDelivery, "A30.ReceivableAtDelivery");
        AssertEq(10, compOnTime.A_Day30.CapitalFeeTotal, "A30.CapitalFeeTotal");
        AssertEq(0, compOnTime.A_Day30.DrivingLatePenalty, "A30.LatePenaltyOnTime");
        AssertEq(105, compOnTime.A_Day30.FinalProfit, "A30.FinalProfit");
        AssertEq(-900, compOnTime.A_Day30.Day0.CumulativeCash, "A30.Day0.Cash");
        AssertEq(1015, compOnTime.A_Day30.Day0.Receivable, "A30.Day0.Receivable");
        AssertEq(0, compOnTime.A_Day30.Day0.AccruedCapFee, "A30.Day0.Fee");
        AssertEq(105, compOnTime.A_Day30.Day30.CumulativeCash, "A30.Day30.Cash");
        AssertEq(0, compOnTime.A_Day30.Day30.Receivable, "A30.Day30.Receivable");
        AssertEq(10, compOnTime.A_Day30.Day30.AccruedCapFee, "A30.Day30.Fee");
        AssertEq(105, compOnTime.A_Day30.Day60.CumulativeCash, "A30.Day60.Cash");

        // A Day 60 on-time drive
        AssertEq(-900, compOnTime.A_Day60.NetCashAtDelivery, "A60.NetCashAtDelivery");
        AssertEq(20, compOnTime.A_Day60.CapitalFeeTotal, "A60.CapitalFeeTotal");
        AssertEq(95, compOnTime.A_Day60.FinalProfit, "A60.FinalProfit");
        AssertEq(-900, compOnTime.A_Day60.Day30.CumulativeCash, "A60.Day30.StillNegative");
        AssertEq(1015, compOnTime.A_Day60.Day30.Receivable, "A60.Day30.StillReceivable");
        AssertEq(10, compOnTime.A_Day60.Day30.AccruedCapFee, "A60.Day30.AccruedFee10");
        AssertEq(95, compOnTime.A_Day60.Day60.CumulativeCash, "A60.Day60.Cash");
        AssertEq(0, compOnTime.A_Day60.Day60.Receivable, "A60.Day60.ReceivableCleared");
        AssertEq(20, compOnTime.A_Day60.Day60.AccruedCapFee, "A60.Day60.AccruedFee20");

        // B Day 0 on-time drive
        AssertEq(100, compOnTime.B_Day0.NetCashAtDelivery, "B.NetCashAtDelivery");
        AssertEq(0, compOnTime.B_Day0.ReceivableAtDelivery, "B.ReceivableAtDelivery");
        AssertEq(0, compOnTime.B_Day0.CapitalFeeTotal, "B.CapitalFeeTotal");
        AssertEq(100, compOnTime.B_Day0.FinalProfit, "B.FinalProfit");
        AssertEq(100, compOnTime.B_Day0.Day0.CumulativeCash, "B.Day0.Cash");
        AssertEq(100, compOnTime.B_Day0.Day30.CumulativeCash, "B.Day30.Cash");
        AssertEq(100, compOnTime.B_Day0.Day60.CumulativeCash, "B.Day60.Cash");
    }

    static void TestDrivingDeadlineBoundary()
    {
        // Exact deadline (90.000s) MUST NOT be penalized!
        var exact = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.OnTimeDay30, 90.0, 90.0);
        AssertTrue(!exact.DrivingLate, "ExactDeadline.NotLate");
        AssertEq(0, exact.A_Day30.DrivingLatePenalty, "ExactDeadline.A30Penalty");
        AssertEq(105, exact.A_Day30.FinalProfit, "ExactDeadline.A30Profit");
        AssertEq(95, exact.A_Day60.FinalProfit, "ExactDeadline.A60Profit");
        AssertEq(100, exact.B_Day0.FinalProfit, "ExactDeadline.BProfit");

        // Just below deadline (89.999s)
        var justUnder = PortTripCalculator.CompareTrip(ContractId.B, PaymentScenario.LateDay60, 89.999, 90.0);
        AssertTrue(!justUnder.DrivingLate, "JustUnder.NotLate");
        AssertEq(100, justUnder.Score, "JustUnder.BScore");

        // Just over deadline (90.001s) MUST penalize exactly ONCE by 5 -> 100, 90, 95
        var justOver = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.LateDay60, 90.001, 90.0);
        AssertTrue(justOver.DrivingLate, "JustOver.IsLate");
        AssertEq(5, justOver.A_Day30.DrivingLatePenalty, "JustOver.A30Penalty");
        AssertEq(5, justOver.A_Day60.DrivingLatePenalty, "JustOver.A60Penalty");
        AssertEq(5, justOver.B_Day0.DrivingLatePenalty, "JustOver.BPenalty");
        AssertEq(100, justOver.A_Day30.FinalProfit, "JustOver.A30Profit100");
        AssertEq(90, justOver.A_Day60.FinalProfit, "JustOver.A60Profit90");
        AssertEq(95, justOver.B_Day0.FinalProfit, "JustOver.BProfit95");
        AssertEq(-905, justOver.A_Day60.Day0.CumulativeCash, "JustOver.A60Day0Cash");
        AssertEq(95, justOver.B_Day0.Day0.CumulativeCash, "JustOver.BDay0Cash");

        // Very late (500s) MUST STILL penalize only ONCE by 5
        var veryLate = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.OnTimeDay30, 500.0, 90.0);
        AssertEq(5, veryLate.A_Day30.DrivingLatePenalty, "VeryLate.SinglePenalty");
        AssertEq(100, veryLate.A_Day30.FinalProfit, "VeryLate.A30Profit100");
    }

    static void TestRankingReversalAndScore()
    {
        var d30A = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.OnTimeDay30, 60.0);
        AssertTrue(!d30A.RankingReversed, "D30.NotReversed");
        AssertEq(105, d30A.Score, "D30.ScoreA");

        var d30B = PortTripCalculator.CompareTrip(ContractId.B, PaymentScenario.OnTimeDay30, 60.0);
        AssertEq(100, d30B.Score, "D30.ScoreB");

        var d60A = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.LateDay60, 60.0);
        AssertTrue(d60A.RankingReversed, "D60.Reversed");
        AssertEq(95, d60A.Score, "D60.ScoreA");

        var d60B = PortTripCalculator.CompareTrip(ContractId.B, PaymentScenario.LateDay60, 60.0);
        AssertEq(100, d60B.Score, "D60.ScoreB");
    }

    static void TestCheckpointSequenceAndAntiDuplicate()
    {
        var s = new PortTripState();
        s.StartTrip(ContractId.A, PaymentScenario.OnTimeDay30);
        AssertEq(CargoStage.Empty, s.Cargo, "Start.CargoEmpty");
        AssertEq(CheckpointId.Warehouse, s.NextCheckpoint, "Start.NextWarehouse");

        // Trying to skip straight to Port or Quarantine MUST fail
        AssertEq(CheckpointResult.WrongOrder, s.TryEnterCheckpoint(CheckpointId.Quarantine, 1.0), "SkipToQuarantine");
        AssertEq(CheckpointResult.WrongOrder, s.TryEnterCheckpoint(CheckpointId.Port, 3.0), "SkipToPort");
        AssertEq(2, s.WrongStationCount, "WrongStationCount2");
        AssertEq(CargoStage.Empty, s.Cargo, "CargoStillEmpty");
        AssertEq(CheckpointId.Warehouse, s.NextCheckpoint, "NextStillWarehouse");

        // Entering Warehouse works once, duplicates ignored
        AssertEq(CheckpointResult.AdvancedWarehouse, s.TryEnterCheckpoint(CheckpointId.Warehouse, 5.0), "EnterWarehouse");
        AssertEq(CheckpointResult.AlreadyVisited, s.TryEnterCheckpoint(CheckpointId.Warehouse, 5.1), "DuplicateWarehouse");
        AssertEq(CargoStage.LoadedDurian, s.Cargo, "CargoLoaded");
        AssertEq(CheckpointId.Quarantine, s.NextCheckpoint, "NextQuarantine");

        // Skipping Quarantine to Port MUST fail
        AssertEq(CheckpointResult.WrongOrder, s.TryEnterCheckpoint(CheckpointId.Port, 7.0), "SkipQuarantineToPort");
        AssertEq(3, s.WrongStationCount, "WrongStationCount3");

        // Quarantine works once, duplicates ignored
        AssertEq(CheckpointResult.AdvancedQuarantine, s.TryEnterCheckpoint(CheckpointId.Quarantine, 9.0), "EnterQuarantine");
        AssertEq(CheckpointResult.AlreadyVisited, s.TryEnterCheckpoint(CheckpointId.Quarantine, 9.2), "DuplicateQuarantine");
        AssertEq(CargoStage.QuarantineSealed, s.Cargo, "CargoSealed");
        AssertEq(CheckpointId.Port, s.NextCheckpoint, "NextPort");

        // Port completes once, duplicates ignored
        AssertEq(CheckpointResult.CompletedPort, s.TryEnterCheckpoint(CheckpointId.Port, 11.0), "EnterPort");
        AssertEq(TripPhase.Completed, s.Phase, "PhaseCompleted");
        AssertEq(CargoStage.Delivered, s.Cargo, "CargoDelivered");
        AssertEq(CheckpointResult.Ignored, s.TryEnterCheckpoint(CheckpointId.Port, 11.1), "DuplicatePort");
    }

    static void TestCollisionCooldownAndZeroMoneyPenalty()
    {
        var s = new PortTripState();
        s.StartTrip(ContractId.B, PaymentScenario.OnTimeDay30);

        AssertTrue(s.TryRegisterCollision(10.0), "Collision1.Accepted");
        // Leaning on wall within cooldown MUST NOT repeat!
        AssertTrue(!s.TryRegisterCollision(10.1), "Collision.Cooldown0.1s");
        AssertTrue(!s.TryRegisterCollision(10.5), "Collision.Cooldown0.5s");
        AssertTrue(!s.TryRegisterCollision(11.19), "Collision.Cooldown1.19s");
        AssertTrue(s.TryRegisterCollision(11.21), "Collision2.AfterCooldown");

        AssertEq(2, s.CollisionCount, "CollisionCount2");
        AssertEq(4.0, s.CollisionTimeLostSeconds, "CollisionTimeLost4s");
        AssertEq(4.0, s.ElapsedSeconds, "ElapsedIncludesTimeLoss");

        // Zero EXTRA money penalty from collisions!
        var comp = s.BuildComparison();
        AssertEq(100, comp.B_Day0.FinalProfit, "Collision.ZeroExtraMoneyPenaltyB");
        AssertEq(105, comp.A_Day30.FinalProfit, "Collision.ZeroExtraMoneyPenaltyA30");
    }

    static void TestPauseFreezesTimer()
    {
        var s = new PortTripState();
        s.StartTrip(ContractId.A, PaymentScenario.OnTimeDay30);
        s.Tick(15.0);
        s.SetPaused(true);
        AssertEq(TripPhase.Paused, s.Phase, "Pause.State");
        s.Tick(200.0); // Even 200s while paused MUST NOT add time or penalty!
        AssertTrue(!s.TryRegisterCollision(50.0), "Pause.IgnoresCollision");
        AssertEq(15.0, s.ElapsedSeconds, "Pause.TimerFrozen");
        AssertTrue(!s.IsOverDeadline, "Pause.NoLatePenalty");
        s.SetPaused(false);
        s.Tick(5.0);
        AssertEq(20.0, s.ElapsedSeconds, "Resume.TimerContinues");
    }

    static void TestFullResetInvariants()
    {
        var s = new PortTripState();
        s.StartTrip(ContractId.A, PaymentScenario.LateDay60);
        s.Tick(40.0);
        s.TryRegisterCollision(5.0);
        s.TryEnterCheckpoint(CheckpointId.Port, 6.0);
        s.TryEnterCheckpoint(CheckpointId.Warehouse, 8.0);
        s.RestartCurrentTrip();

        AssertEq(TripPhase.Driving, s.Phase, "Reset.PhaseDriving");
        AssertEq(0.0, s.ElapsedSeconds, "Reset.ElapsedZero");
        AssertEq(0, s.CollisionCount, "Reset.CollisionsZero");
        AssertEq(0.0, s.CollisionTimeLostSeconds, "Reset.TimeLostZero");
        AssertEq(0, s.WrongStationCount, "Reset.WrongStationZero");
        AssertEq(CargoStage.Empty, s.Cargo, "Reset.CargoEmpty");
        AssertEq(CheckpointId.Warehouse, s.NextCheckpoint, "Reset.NextWarehouse");
        AssertTrue(!s.WarehouseDone && !s.QuarantineDone && !s.PortDone, "Reset.FlagsCleared");
        AssertEq(ContractId.A, s.ChosenContract, "Reset.PreservesContract");
        AssertEq(PaymentScenario.LateDay60, s.Scenario, "Reset.PreservesScenario");

        s.ResetToSelect();
        AssertEq(TripPhase.ContractSelect, s.Phase, "ResetToSelect.Phase");
    }

    static void TestMultiTouchNoStick()
    {
        var tc = new MultiTouchControlState();
        tc.Press(TouchAction.Left, 1);
        tc.Press(TouchAction.Gas, 2);
        AssertEq(-1f, tc.Steer, "Touch.LeftPressed");
        AssertEq(1f, tc.Throttle, "Touch.GasPressed");

        // Second finger also holds gas; lifting finger 2 leaves finger 3 held
        tc.Press(TouchAction.Gas, 3);
        tc.Release(TouchAction.Gas, 2);
        AssertEq(1f, tc.Throttle, "Touch.MultiPointerHeld");

        // Finger slides off button (ReleasePointerEverywhere)
        tc.ReleasePointerEverywhere(1);
        AssertEq(0f, tc.Steer, "Touch.PointerExitReleases");

        // Focus loss MUST release everything cleanly
        tc.Press(TouchAction.Right, 5);
        tc.Press(TouchAction.Reverse, 6);
        tc.ClearAll();
        AssertEq(0f, tc.Steer, "Touch.FocusLossSteerZero");
        AssertEq(0f, tc.Throttle, "Touch.FocusLossThrottleZero");
        AssertTrue(!tc.AnyPressed, "Touch.FocusLossNonePressed");
    }

    static void TestHistoryCodecRoundtripAndCorrupt()
    {
        var comp = PortTripCalculator.CompareTrip(ContractId.A, PaymentScenario.LateDay60, 92.5, 90.0, 2, 1, 4.0);
        string code = PortTripState.GenerateSessionCode(new DateTime(2026, 12, 28, 9, 0, 0, DateTimeKind.Utc), 123456);
        var rec = PortTripCalculator.ToSessionRecord(code, "2026-12-28T09:00:00Z", comp, LangCode.ZH);

        string json = PortTripHistoryCodec.Serialize(new List<TripSessionRecord> { rec });
        var loaded = PortTripHistoryCodec.Deserialize(json);
        AssertEq(1, loaded.Count, "History.RoundtripCount");
        AssertEq(code, loaded[0].SessionCode, "History.SessionCode");
        AssertEq("A", loaded[0].Contract, "History.Contract");
        AssertEq("D60", loaded[0].PaymentScenario, "History.Scenario");
        AssertTrue(loaded[0].DrivingLate, "History.Late");
        AssertEq(90, loaded[0].FinalProfit, "History.FinalProfit");
        AssertEq(90, loaded[0].Score, "History.Score");
        AssertEq(2, loaded[0].CollisionCount, "History.Collisions");

        // Corrupt JSON must fail safely to empty list
        AssertEq(0, PortTripHistoryCodec.Deserialize("{not valid json").Count, "History.Corrupt1");
        AssertEq(0, PortTripHistoryCodec.Deserialize("").Count, "History.Corrupt2");
        AssertEq(0, PortTripHistoryCodec.Deserialize("{\"records\":[{\"broken").Count, "History.Corrupt3");
    }

    static void TestLocalizationCoverage()
    {
        PortTripLoc.Current = LangCode.ZH;
        AssertTrue(PortTripLoc.T("title").Contains("黄金季"), "Loc.DefaultZH");
        PortTripLoc.Current = LangCode.VI;
        AssertTrue(PortTripLoc.T("title").Contains("Mùa Vàng"), "Loc.VI");
        PortTripLoc.Current = LangCode.ZH;
    }

    static void TestTruckPhysicsKinematicsAndFpsParity()
    {
        var p = new TruckPhysicsParams();

        // 1. Stationary truck NEVER pivots in place even with full steering
        var s0 = new TruckPhysicsState();
        var o0 = PortTripTruckPhysics.Step(ref s0, 0f, 1f, false, 1f / 60f, p);
        AssertEq(0f, o0.YawDeltaRad, "Phys.NoPivotAtZeroSpeed");
        AssertTrue(Math.Abs(o0.SteerAngleDeg) > 0.1f, "Phys.WheelsTurnWhileStopped");

        // 2. Reverse requires braking to 0 first + shift gate
        var sRev = new TruckPhysicsState { ForwardSpeed = 10f, GearDirection = 1 };
        var oRev1 = PortTripTruckPhysics.Step(ref sRev, -1f, 0f, false, 0.02f, p);
        AssertTrue(oRev1.IsBraking && oRev1.ForwardSpeed > 9.0f && oRev1.ForwardSpeed < 10.0f, "Phys.BrakesBeforeReverse");
        for (int i = 0; i < 60; i++) PortTripTruckPhysics.Step(ref sRev, -1f, 0f, false, 0.02f, p);
        AssertTrue(sRev.ForwardSpeed < -0.5f && sRev.GearDirection == -1, "Phys.EngagesReverseAfterStop");

        // 3. Reverse steering flips yaw sign physically (right steer backs rear right -> nose left -> negative yaw)
        var sRevTurn = new TruckPhysicsState { ForwardSpeed = -4.0f, SteerAngleDeg = 20f, GearDirection = -1 };
        var oRevTurn = PortTripTruckPhysics.Step(ref sRevTurn, -1f, 1f, false, 0.02f, p);
        AssertTrue(oRevTurn.YawDeltaRad < 0f, "Phys.ReverseSteerSignCorrect");

        // 4. Auto-centering steering returns toward 0 on release
        var sCtr = new TruckPhysicsState { ForwardSpeed = 12f, SteerAngleDeg = 18f, GearDirection = 1 };
        PortTripTruckPhysics.Step(ref sCtr, 1f, 0f, false, 0.05f, p);
        AssertTrue(sCtr.SteerAngleDeg < 18f && sCtr.SteerAngleDeg >= 0f, "Phys.SteerAutoCenters");

        // 5. Speed-sensitive turning radius grows with speed & stays under lateral tire grip cap!
        float rLow = PortTripTruckPhysics.ComputeTurnRadius(3f, PortTripTruckPhysics.ComputeMaxSteerDeg(3f, p), p.WheelbaseMeters);
        float rHigh = PortTripTruckPhysics.ComputeTurnRadius(p.MaxForwardSpeed, PortTripTruckPhysics.ComputeMaxSteerDeg(p.MaxForwardSpeed, p), p.WheelbaseMeters);
        float aLatHighG = (p.MaxForwardSpeed * p.MaxForwardSpeed / rHigh) / 9.81f;
        AssertTrue(rLow >= 4.2f && rLow <= 7.0f, "Phys.LowSpeedRadiusRealistic");
        AssertTrue(rHigh >= 30.0f && rHigh > rLow * 4.0f, "Phys.HighSpeedRadiusStable");
        AssertTrue(aLatHighG <= p.MaxLatAccelG + 0.05f, "Phys.HighSpeedLatGripCapped");

        // 6. FPS 30 vs 60 parity for braking & acceleration
        var brk30 = PortTripTruckPhysics.SimulateBrakeFrom(p.MaxForwardSpeed, 1f / 30f, p);
        var brk60 = PortTripTruckPhysics.SimulateBrakeFrom(p.MaxForwardSpeed, 1f / 60f, p);
        AssertTrue(Math.Abs(brk30.distance - brk60.distance) < 0.8f, "Phys.BrakeFps30vs60Parity");
        AssertTrue(brk60.distance > 16f && brk60.distance < 35f, "Phys.BrakeFromMaxReasonable");

        var cst = PortTripTruckPhysics.SimulateCoastFrom(13.89f, 0.5f, 1f / 60f, p);
        AssertTrue(cst.distance > 25f && cst.time > 3.5f, "Phys.CoastHasRealInertia");

        // 7. Grazing side collision slides smoothly vs head-on bounces
        PortTripTruckPhysics.ComputeCollisionDeflection(10f, -2f, 1f, 0f, 0f, 1f, p,
            out float svx, out float svz, out _, out bool sideHead);
        AssertTrue(!sideHead && svx > 6f && svz > 0f, "Phys.SideScrapePreservesSlide");

        PortTripTruckPhysics.ComputeCollisionDeflection(10f, 0f, 1f, 0f, -1f, 0f, p,
            out float hvx, out _, out _, out bool noseHead);
        AssertTrue(noseHead && hvx < 0f, "Phys.HeadOnBouncesBack");
    }

    static void TestTrafficSignalsNoConflictAndStopZones()
    {
        var ctrl = new PortTripSignalController();
        AssertTrue(ctrl.Intersections.Count == 4, "Sig.FourIntersections");

        // Sweep 600 steps (120 seconds across full cycles) verifying ZERO green/yellow conflicts!
        bool sawNsGreen = false, sawEwGreen = false, sawYellow = false, sawAllRed = false;
        for (int i = 0; i < 600; i++)
        {
            ctrl.Update(0.2f);
            AssertTrue(!ctrl.HasAnyConflict(), "Sig.NoConflictAtStep_" + i);
            for (int k = 0; k < ctrl.States.Length; k++)
            {
                var st = ctrl.States[k];
                if (st.NsLight == SignalLight.Green) sawNsGreen = true;
                if (st.EwLight == SignalLight.Green) sawEwGreen = true;
                if (st.NsLight == SignalLight.Yellow || st.EwLight == SignalLight.Yellow) sawYellow = true;
                if (st.IsAllRed) sawAllRed = true;
            }
        }
        AssertTrue(sawNsGreen && sawEwGreen && sawYellow && sawAllRed, "Sig.AllPhasesVisited");

        // Verify stop bar logic when HQ (0, -100) has EW Red
        ctrl.Reset(); // at t=0, HQ offset=0 -> NS Green, EW Red
        bool mustStopEw = ctrl.ShouldAmbientVehicleStop(-18f, -103.2f, 1f, 0f, 10f);
        bool mustGoNs = ctrl.ShouldAmbientVehicleStop(3.2f, -118f, 0f, 1f, 10f);
        AssertTrue(mustStopEw, "Sig.StopsOnRedEw");
        AssertTrue(!mustGoNs, "Sig.ProceedsOnGreenNs");
    }

    static void TestHubBaysSeparatedFromIntersections()
    {
        var graph = new PortTripR7RoadGraph();
        var sp = PortTripR7RoadGraph.GetDefaultSpawnPose();
        AssertTrue(Math.Abs(sp.x) > 12f, "Bay.SpawnNotInsideHqIntersection");

        R7HubId[] offRoad = { R7HubId.HQ, R7HubId.Bank, R7HubId.Packing, R7HubId.Customs, R7HubId.AgroA, R7HubId.AgroB };
        foreach (var h in offRoad)
        {
            var bay = PortTripR7RoadGraph.GetHubBay(h);
            AssertTrue(bay.IsOffRoadBay, $"Bay.{h}.MarkedOffRoad");
            var proj = graph.ProjectOntoNearestEdge(bay.CenterX, bay.CenterZ);
            AssertTrue(proj.dist >= 8.5f, $"Bay.{h}.SeparatedFromCenterline");
        }
    }
}
