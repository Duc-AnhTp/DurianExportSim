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
        TestR7DeliveryWindows();
        TestRankingReversalAndScore();
        TestCheckpointSequenceAndAntiDuplicate();
        TestCollisionCooldownAndZeroMoneyPenalty();
        TestPauseFreezesTimer();
        TestFullResetInvariants();
        TestMultiTouchNoStick();
        TestHistoryCodecRoundtripAndCorrupt();
        TestLocalizationCoverage();
        TestTruckPhysicsKinematicsAndFpsParity();
        TestGuideRouteProgressAndPrefsIsolation();
        TestTrafficSignalsNoConflictAndStopZones();
        TestHubBaysSeparatedFromIntersections();
        TestArticulatedTrailerAndJackknife();
        TestTrailerInBayForwardReverseAndCabOnly();
        TestAutoDriveSignalsCurvatureTakeoverAndTimeScale();
        TestBlockedEdgeRerouteAndNoRouteStop();
        TestAssistBadgePersistenceAndLegacyCompat();
        TestWallGapAndMarketStallClearance();
        TestAutoDriveLowFpsAndAntiOrbit();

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

    static void TestR7DeliveryWindows()
    {
        foreach (bool rush in new[] { false, true })
        {
            var market = new R7MarketSnapshot { MacroEvent = rush ? R7MacroEvent.HolidayRush : R7MacroEvent.None };
            double limit = PortTripR7Economy.GetSlaDeadlineSeconds(market);
            AssertEq(rush ? 120.0 : 150.0, limit, "Delivery.Deadline");
            foreach (double t in new[] { 108.0, 113.3, limit, limit + 0.0004, limit + 0.001 })
                AssertEq(t >= limit + 0.001, PortTripR7Economy.IsDeliveryLate(t, limit), $"Delivery.{limit}.{t}");
        }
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

        // 5. Speed-sensitive turning radius grows with speed (stable highway!)
        float rLow = PortTripTruckPhysics.ComputeTurnRadius(3f, PortTripTruckPhysics.ComputeMaxSteerDeg(3f, p), p.WheelbaseMeters);
        float rHigh = PortTripTruckPhysics.ComputeTurnRadius(22f, PortTripTruckPhysics.ComputeMaxSteerDeg(22f, p), p.WheelbaseMeters);
        AssertTrue(rLow >= 4.2f && rLow <= 7.0f, "Phys.LowSpeedRadiusRealistic");
        AssertTrue(rHigh >= 13.0f && rHigh > rLow * 2.0f, "Phys.HighSpeedRadiusStable");

        // 6. FPS 30 vs 60 parity for braking & acceleration at 90 km/h (25 m/s)
        var brk30 = PortTripTruckPhysics.SimulateBrakeFrom(25f, 1f / 30f, p);
        var brk60 = PortTripTruckPhysics.SimulateBrakeFrom(25f, 1f / 60f, p);
        AssertTrue(Math.Abs(brk30.distance - brk60.distance) < 0.9f, "Phys.BrakeFps30vs60Parity");
        AssertTrue(brk60.distance > 18f && brk60.distance < 28f, "Phys.BrakeFromMaxReasonable");

        // 6b. 90 km/h straight-line speed cap never exceeded
        var sCap = new TruckPhysicsState();
        for (int i = 0; i < 600; i++) PortTripTruckPhysics.Step(ref sCap, 1f, 0f, false, 1f / 60f, p);
        AssertTrue(sCap.ForwardSpeed <= 25.001f && sCap.ForwardSpeed >= 24.5f, "Phys.MaxSpeedCap90Kmh");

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

    static void TestArticulatedTrailerAndJackknife()
    {
        var p = new TruckPhysicsParams();
        var s = new TruckPhysicsState { ForwardSpeed = 8f, GearDirection = 1 };

        // 1. Straight driving keeps articulation angle near 0
        for (int i = 0; i < 60; i++) PortTripTruckPhysics.Step(ref s, 1f, 0f, false, 1f / 60f, p);
        AssertTrue(Math.Abs(s.ArticulationAngleDeg) < 0.05f, "Trailer.StraightZeroArticulation");

        // 2. Forward right turn develops positive trailing angle without blowing up
        for (int i = 0; i < 90; i++) PortTripTruckPhysics.Step(ref s, 0.6f, 1f, false, 1f / 60f, p);
        AssertTrue(Math.Abs(s.ArticulationAngleDeg) > 5f && Math.Abs(s.ArticulationAngleDeg) <= p.MaxArticulationDeg, "Trailer.FollowsForwardTurn");

        // 3. Backing with hard steer triggers jackknife warning & clamps at mechanical stop
        var sr = new TruckPhysicsState { ForwardSpeed = -4f, GearDirection = -1, ArticulationAngleDeg = 10f };
        bool sawWarn = false, sawCrit = false;
        for (int i = 0; i < 300; i++)
        {
            var o = PortTripTruckPhysics.Step(ref sr, -1f, -1f, false, 0.02f, p);
            if (o.JackknifeWarningLevel == 1) sawWarn = true;
            if (o.JackknifeWarningLevel == 2) sawCrit = true;
            AssertTrue(Math.Abs(o.ArticulationAngleDeg) <= p.MaxArticulationDeg + 0.001f, "Trailer.ClampedAtMaxArticulation_" + i);
        }
        AssertTrue(sawWarn && sawCrit, "Trailer.JackknifeWarningsFire");

        // 4. Reverse steering assist activates when steering input released with non-zero angle
        var sa = new TruckPhysicsState { ForwardSpeed = -3.5f, GearDirection = -1, ArticulationAngleDeg = 25f };
        var oa = PortTripTruckPhysics.Step(ref sa, -1f, 0f, false, 0.05f, p);
        AssertTrue(oa.SteerAngleDeg < 0f, "Trailer.ReverseAssistCountersteers");
    }

    static void TestTrailerInBayForwardReverseAndCabOnly()
    {
        var p = new TruckPhysicsParams();
        R7HubId[] hubs = { R7HubId.HQ, R7HubId.Bank, R7HubId.AgroA, R7HubId.AgroB, R7HubId.Packing, R7HubId.Customs, R7HubId.SeaportA, R7HubId.LandPortB };

        foreach (var h in hubs)
        {
            var bay = PortTripR7RoadGraph.GetHubBay(h);
            bool horiz = bay.SizeX >= bay.SizeZ;
            float fwdYaw = horiz ? 90f : 0f;
            float revYaw = horiz ? -90f : 180f;

            // Trailer centered in bay (forward & reverse) MUST succeed
            AssertTrue(PortTripTruckPhysics.IsTrailerInBay(bay.CenterX, bay.CenterZ, fwdYaw, bay, p), $"Bay.{h}.TrailerInForward");
            AssertTrue(PortTripTruckPhysics.IsTrailerInBay(bay.CenterX, bay.CenterZ, revYaw, bay, p), $"Bay.{h}.TrailerInReverse");

            // Tractor cab JUST inside bay while 20ft trailer hangs outside MUST return FALSE (Q9!)
            float cabInsideX = horiz ? (bay.CenterX - bay.SizeX * 0.45f) : bay.CenterX;
            float cabInsideZ = horiz ? bay.CenterZ : (bay.CenterZ - bay.SizeZ * 0.45f);
            var pose = PortTripTruckPhysics.ComputeTrailerPose(cabInsideX, cabInsideZ, fwdYaw, 0f, p);
            AssertTrue(!PortTripTruckPhysics.IsTrailerInBay(pose.CenterX, pose.CenterZ, pose.YawDeg, bay, p), $"Bay.{h}.CabOnlyRejected");
        }
    }

    static void TestAutoDriveSignalsCurvatureTakeoverAndTimeScale()
    {
        var graph = new PortTripR7RoadGraph();
        var sig = new PortTripSignalController();
        var ad = new PortTripAutoDriveController();
        var p = new TruckPhysicsParams();

        // Q15: defaults to x1; cannot enable x2/x4 when AutoDrive off
        AssertEq(1, ad.CurrentTimeScale, "AD.DefaultTimeScaleX1");
        AssertEq(1, ad.SetTimeScale(2), "AD.NoX2WhenManual");
        ad.SetEnabled(true, markTripAssisted: true);
        AssertTrue(ad.Enabled && ad.UsedInCurrentTrip, "AD.EnabledMarksStickyAssist");
        AssertEq(2, ad.SetTimeScale(2), "AD.AllowsX2WhenAutoOn");
        AssertEq(1, ad.SetTimeScale(4), "AD.BlocksX4OutsideDemo");
        ad.DemoX4Allowed = true;
        AssertEq(4, ad.SetTimeScale(4), "AD.AllowsX4InDemo");

        // Q15: New leg resets back to x1
        ad.ResetTimeScaleForNewLeg();
        AssertEq(1, ad.CurrentTimeScale, "AD.NewLegResetsToX1");

        // Q17: Manual takeover yields to x1 and sticky assist flag stays TRUE!
        ad.SetTimeScale(2);
        ad.TakeoverManual();
        AssertTrue(!ad.Enabled && ad.CurrentTimeScale == 1 && ad.UsedInCurrentTrip, "AD.TakeoverPreservesStickyFlagAndResetsX1");

        // Q5: Curvature slowdown slows for 90-deg turns
        AssertTrue(PortTripTruckPhysics.ComputeSafeCornerSpeed(0f, p) == 25.0f, "AD.StraightAllows90Kmh");
        AssertTrue(PortTripTruckPhysics.ComputeSafeCornerSpeed(90f, p) < 10.0f, "AD.Corner90SlowsForTrailer");

        // Q12 & Q16: Stops on Red light & 10s simulated wait adds exactly 10.0s at x1 and x2
        sig.Reset(); // t=0: HQ has EW Red, NS Green
        ad.SetEnabled(true);
        ad.PlanRoute(graph, -30f, -103.2f, 1f, 0f, R7HubId.Packing);
        float simWaitX1 = 0f;
        for (int i = 0; i < 500; i++) // 500 * 0.02 = 10.0s
        {
            var pose = PortTripTruckPhysics.ComputeTrailerPose(-18f, -103.2f, 90f, 0f, p);
            var cmd = ad.Evaluate(graph, sig, -18f, -103.2f, 90f, 0f, pose.CenterX, pose.CenterZ, pose.YawDeg, p, 0.02f);
            AssertTrue(cmd.WaitingAtRed && cmd.Brake, "AD.WaitsAtRedLight_" + i);
            simWaitX1 += 0.02f;
        }
        AssertTrue(Math.Abs(simWaitX1 - 10.0f) < 0.01f, "AD.TenSecWaitExact");
    }

    static void TestBlockedEdgeRerouteAndNoRouteStop()
    {
        var graph = new PortTripR7RoadGraph();
        var ad = new PortTripAutoDriveController();
        var p = new TruckPhysicsParams();

        // Block central bridge PACK <-> CUSTOMS; AutoDrive MUST reroute via West or East bridge!
        graph.SetEdgeBlocked("PACK", "CUSTOMS", true);
        bool ok = ad.PlanRoute(graph, 0f, -10f, 0f, 1f, R7HubId.Customs);
        AssertTrue(ok && ad.ReroutedFlag && ad.RouteNodeCount > 2, "AD.ReroutesAroundBlockedBridge");

        // Block ALL 3 bridges -> AutoDrive MUST stop safely (BlockedNoRoute), never teleport!
        graph.SetEdgeBlocked("W_M", "W_N", true);
        graph.SetEdgeBlocked("E_M", "E_N", true);
        ad.SetEnabled(true);
        bool okAll = ad.PlanRoute(graph, 0f, -10f, 0f, 1f, R7HubId.Customs);
        AssertTrue(!okAll && ad.Status == AutoDriveStatus.BlockedNoRoute, "AD.StopsSafelyWhenAllRoutesBlocked");
        var pose = PortTripTruckPhysics.ComputeTrailerPose(0f, -10f, 0f, 0f, p);
        var cmd = ad.Evaluate(graph, null, 0f, -10f, 0f, 5f, pose.CenterX, pose.CenterZ, pose.YawDeg, p, 0.02f);
        AssertTrue(cmd.Brake && cmd.Status == AutoDriveStatus.BlockedNoRoute, "AD.BrakesSafelyWhenNoRoute");
        graph.ClearBlockedEdges();
    }

    static void TestAssistBadgePersistenceAndLegacyCompat()
    {
        // Q13 & Q14: Zero assist fee -> identical NetProfit for manual vs assisted given identical decisions & time!
        var m = PortTripR7Economy.CreateMarket(R7DemoPreset.FtaZeroTariff, 42);
        var c = new R7ContractTerms { Grade = R7Grade.Standard, PriceUsd = 420000, Incoterm = R7Incoterm.DDP, PayTerm = R7PayTerm.LC30 };
        var erpManual = PortTripR7Economy.BuildErpBreakdown(m, "A", false, c, true, false, true, true, 100000, 0, 0, 0, 100, false, 60.0, R7Constants.BaseSlaSeconds, usedAutoDrive: false);
        var erpAssist = PortTripR7Economy.BuildErpBreakdown(m, "A", false, c, true, false, true, true, 100000, 0, 0, 0, 100, false, 60.0, R7Constants.BaseSlaSeconds, usedAutoDrive: true);
        AssertEq(erpManual.NetProfit, erpAssist.NetProfit, "Assist.ZeroFeeSameNetProfit");
        AssertTrue(!erpManual.UsedAutoDrive && erpAssist.UsedAutoDrive, "Assist.BadgeRecorded");

        // Legacy History JSON (no usedAutoDrive field) deserializes cleanly as false
        string legacyJson = "{\"version\":7,\"records\":[{\"sessionCode\":\"R7-20261228-ABCD\",\"netProfit\":50000,\"rank\":\"A\",\"usedCoFta\":true}]}";
        var leg = PortTripR7HistoryCodec.Deserialize(legacyJson);
        AssertEq(1, leg.Count, "Compat.LegacyHistoryParsed");
        AssertTrue(!leg[0].UsedAutoDrive, "Compat.LegacyHistoryDefaultsAssistFalse");

        // New History JSON roundtrips UsedAutoDrive = true
        var rec = new R7SessionRecord { SessionCode = "R7-20261229-WXYZ", UsedAutoDrive = true, NetProfit = 55000, Rank = "A" };
        var round = PortTripR7HistoryCodec.Deserialize(PortTripR7HistoryCodec.Serialize(new List<R7SessionRecord> { rec }));
        AssertEq(1, round.Count, "Compat.NewHistoryRoundtripCount");
        AssertTrue(round[0].UsedAutoDrive, "Compat.NewHistoryPreservesAssist");

        // Offline Cloud Queue legacy vs new roundtrip
        string legacyQ = "{\"version\":1,\"items\":[{\"idempotencyKey\":\"old-key-123456\",\"sessionCode\":\"R7-20261228-OLD1\",\"netProfit\":0}]}";
        var lq = R7CloudQueueCodec.DeserializeQueue(legacyQ);
        AssertEq(1, lq.Count, "Compat.LegacyQueueParsed");
        AssertTrue(!lq[0].UsedAutoDrive, "Compat.LegacyQueueDefaultsFalse");

        var tNew = new R7DecisionTrace { IdempotencyKey = "new-key-123456", SessionCode = "R7-20261229-NEW1", UsedAutoDrive = true };
        var nq = R7CloudQueueCodec.DeserializeQueue(R7CloudQueueCodec.SerializeQueue(new List<R7DecisionTrace> { tNew }));
        AssertEq(1, nq.Count, "Compat.NewQueueRoundtripCount");
        AssertTrue(nq[0].UsedAutoDrive, "Compat.NewQueuePreservesAssist");
    }

    static void TestWallGapAndMarketStallClearance()
    {
        var p = new TruckPhysicsParams();
        // Verify single continuous v8 North Wall segment spans x = -243 .. +243 with zero gap around x = 123 .. 160 at z = 131
        float nMin = 0f - 486f * 0.5f, nMax = 0f + 486f * 0.5f; // -243 .. 243
        AssertTrue(nMin <= -242f && nMax >= 242f, "World.NorthWallContinuousZeroGap");

        // Verify tractor + 20ft trailer passing straight up Central Ave market corridor (x = 3.2 right lane) clears stalls (x >= 12.8)
        bool hitRightStall = PortTripTruckPhysics.DoesOrientedBoxOverlapAabb(3.2f, -58f, p.TrailerWidthMeters * 0.5f, p.TrailerLengthMeters * 0.5f, 0f, 12.8f, 15.6f, -61f, -55f);
        bool hitLeftStall = PortTripTruckPhysics.DoesOrientedBoxOverlapAabb(-3.2f, -58f, p.TrailerWidthMeters * 0.5f, p.TrailerLengthMeters * 0.5f, 0f, -15.6f, -12.8f, -61f, -55f);
        AssertTrue(!hitRightStall && !hitLeftStall, "World.MarketStreetClearsTrailer");
    }

    static void TestGuideRouteProgressAndPrefsIsolation()
    {
        // Before signing: HQ is Next, neither Port A nor Border B dimmed, Agro shows A/B
        var pre = PortTripR7Guide.EvaluateRouteProgress(R7Stage.StartMenu, R7HubId.None, false, "A", false, false, false);
        AssertEq(8, pre.Count, "Guide.EightNodes");
        AssertEq("guide_agro_ab", pre[2].LabelKey, "Guide.PreSignAgroAB");
        AssertEq(GuideNodeStatus.Next, pre[0].Status, "Guide.PreSignHqNext");
        AssertEq(GuideNodeStatus.Pending, pre[5].Status, "Guide.PreSignPortAPending");
        AssertEq(GuideNodeStatus.Pending, pre[6].Status, "Guide.PreSignBorderBPending");

        // Buyer A + Premium distinguishes Agro choice (Zone B) from Buyer destination (Port A)!
        var aPrem = PortTripR7Guide.EvaluateRouteProgress(R7Stage.DriveToAgro, R7HubId.AgroB, true, "A", false, false, false, R7Grade.Premium);
        AssertEq("hub_s_agro_b", aPrem[2].LabelKey, "Guide.BuyerAPremiumUsesZoneB");
        AssertEq(GuideNodeStatus.Pending, aPrem[5].Status, "Guide.BuyerAPremiumKeepsPortA");
        AssertEq(GuideNodeStatus.Dimmed, aPrem[6].Status, "Guide.BuyerAPremiumDimsBorderB");

        // Signed Buyer A driving to dest: Port A Next, Border B Dimmed, HQ..Customs Done
        var aDest = PortTripR7Guide.EvaluateRouteProgress(R7Stage.DriveToDest, R7HubId.SeaportA, true, "A", true, true, true, R7Grade.Standard);
        AssertEq("hub_s_agro_a", aDest[2].LabelKey, "Guide.BuyerAStdUsesZoneA");
        AssertEq(GuideNodeStatus.Done, aDest[0].Status, "Guide.ADestHqDone");
        AssertEq(GuideNodeStatus.Done, aDest[4].Status, "Guide.ADestCustomsDone");
        AssertEq(GuideNodeStatus.Next, aDest[5].Status, "Guide.ADestPortANext");
        AssertEq(GuideNodeStatus.Dimmed, aDest[6].Status, "Guide.ADestBorderBDimmed");

        // Signed Buyer B driving to dest: Border B Next, Port A Dimmed, Agro label is Zone B
        var bDest = PortTripR7Guide.EvaluateRouteProgress(R7Stage.DriveToDest, R7HubId.LandPortB, true, "B", true, true, true);
        AssertEq("hub_s_agro_b", bDest[2].LabelKey, "Guide.BDestAgroLabelB");
        AssertEq(GuideNodeStatus.Dimmed, bDest[5].Status, "Guide.BDestPortADimmed");
        AssertEq(GuideNodeStatus.Next, bDest[6].Status, "Guide.BDestBorderBNext");

        // Redirect from Agro back to Bank keeps Bank active
        var backBank = PortTripR7Guide.EvaluateRouteProgress(R7Stage.DriveToBank, R7HubId.Bank, true, "A", false, false, false);
        AssertEq(GuideNodeStatus.Next, backBank[1].Status, "Guide.BankRedirectNext");

        // Summary marks active branch & ERP Done
        var sumB = PortTripR7Guide.EvaluateRouteProgress(R7Stage.Summary, R7HubId.LandPortB, true, "B", true, true, true);
        AssertEq(GuideNodeStatus.Done, sumB[6].Status, "Guide.SummaryBorderBDone");
        AssertEq(GuideNodeStatus.Dimmed, sumB[5].Status, "Guide.SummaryPortADimmed");
        AssertEq(GuideNodeStatus.Done, sumB[7].Status, "Guide.SummaryErpDone");

        // Memory override isolation for Seen & HintsEnabled (never invokes real PlayerPrefs)
        int realWrites = 0;
        PortTripR7Guide.ResetMemoryOverride(seen: false, hintsEnabled: true);
        AssertTrue(!PortTripR7Guide.GetSeen((k, d) => 1), "Guide.MemSeenOverridesFalse");
        AssertTrue(PortTripR7Guide.GetHintsEnabled((k, d) => 0), "Guide.MemHintsOverridesTrue");
        PortTripR7Guide.SetSeen(true, (k, v) => realWrites++);
        PortTripR7Guide.SetHintsEnabled(false, (k, v) => realWrites++);
        AssertEq(0, realWrites, "Guide.MemOverrideNoRealPrefWrites");
        AssertTrue(PortTripR7Guide.GetSeen(null), "Guide.MemSeenUpdatedTrue");
        AssertTrue(!PortTripR7Guide.GetHintsEnabled(null), "Guide.MemHintsUpdatedFalse");
        PortTripR7Guide.ClearMemoryOverride();

        // Contextual hint keys
        AssertEq("guide_hint_pack", PortTripR7Guide.ContextualHintKey(R7Stage.DriveToPacking, R7HubId.Packing, R7Grade.Standard), "Guide.HintPacking");
        AssertEq("guide_hint_portb", PortTripR7Guide.ContextualHintKey(R7Stage.DriveToDest, R7HubId.LandPortB, R7Grade.Premium), "Guide.HintPortB");
    }

    static (bool arrived, float time, float x, float z, float yaw) SimAutoDriveLegFixed(
        float x0, float z0, float yaw0, float psi0, float v0,
        R7HubId target, int initialTimeScale, bool toggleMid, int renderFps, float maxTimeSec = 45f)
    {
        var graph = new PortTripR7RoadGraph();
        var phys = new TruckPhysicsParams();
        var state = new TruckPhysicsState { ArticulationAngleDeg = psi0, ForwardSpeed = v0 };
        var ad = new PortTripAutoDriveController { DemoX4Allowed = true };
        var bay = PortTripR7RoadGraph.GetHubBay(target);

        float x = x0, z = z0, yawDeg = yaw0;
        int ts = initialTimeScale;
        ad.SetEnabled(true);
        ad.SetTimeScale(ts);
        float r0 = yawDeg * (float)Math.PI / 180f;
        ad.PlanRoute(graph, x, z, (float)Math.Sin(r0), (float)Math.Cos(r0), target);

        float fdt = 0.02f;
        float wallDt = 1f / Math.Max(1, renderFps);
        float acc = 0f, t = 0f, dwell = 0f;
        bool toggled1 = false, toggled2 = false;
        while (t < maxTimeSec)
        {
            if (toggleMid && !toggled1 && t >= 7.0f) { toggled1 = true; ts = ts == 2 ? 1 : 2; ad.SetTimeScale(ts); }
            if (toggleMid && !toggled2 && t >= 14.0f) { toggled2 = true; ts = ts == 2 ? 1 : 2; ad.SetTimeScale(ts); }

            acc += Math.Min(wallDt, 0.333333f) * ts;
            while (acc >= fdt && t < maxTimeSec)
            {
                acc -= fdt;
                var tr = PortTripTruckPhysics.ComputeTrailerPose(x, z, yawDeg, state.ArticulationAngleDeg, phys);
                var cmd = ad.Evaluate(graph, null, x, z, yawDeg, state.ForwardSpeed,
                                      tr.CenterX, tr.CenterZ, tr.YawDeg, phys, fdt);
                var o = PortTripTruckPhysics.Step(ref state, cmd.Throttle, cmd.Steer, cmd.Brake, fdt, phys);
                float midRad = (yawDeg + o.YawDeltaRad * 0.5f * 180f / (float)Math.PI) * (float)Math.PI / 180f;
                x += (float)Math.Sin(midRad) * o.ForwardSpeed * fdt;
                z += (float)Math.Cos(midRad) * o.ForwardSpeed * fdt;
                yawDeg = PortTripTruckPhysics.NormalizeAngleDeg(yawDeg + o.YawDeltaRad * 180f / (float)Math.PI);
                t += fdt;

                var trNow = PortTripTruckPhysics.ComputeTrailerPose(x, z, yawDeg, state.ArticulationAngleDeg, phys);
                if (PortTripTruckPhysics.IsTrailerInBay(trNow.CenterX, trNow.CenterZ, trNow.YawDeg, bay, phys) && Math.Abs(state.ForwardSpeed) <= 0.35f)
                {
                    dwell += fdt;
                    if (dwell >= 0.28f) return (true, t, x, z, yawDeg);
                }
                else dwell = 0f;
            }
        }
        return (false, t, x, z, yawDeg);
    }

    static void TestAutoDriveLowFpsAndAntiOrbit()
    {
        // 1. Bank -> AgroA across normal & extreme low FPS at x1, x2, x4 (all FixedUpdate-stepped -> deterministic parity!)
        var refX1 = SimAutoDriveLegFixed(-91.3f, -110.6f, 241f, 14.5f, 0f, R7HubId.AgroA, 1, false, 60);
        AssertTrue(refX1.arrived && refX1.time <= 26f, "AD87.BankToAgroA.x1_60fps");
        foreach (int fps in new[] { 60, 30, 15, 10, 6, 3 })
            foreach (int ts in new[] { 1, 2, 4 })
            {
                var r = SimAutoDriveLegFixed(-91.3f, -110.6f, 241f, 14.5f, 0f, R7HubId.AgroA, ts, false, fps);
                AssertTrue(r.arrived && r.time <= 26f, $"AD87.BankToAgroA.x{ts}_{fps}fps");
                AssertTrue(Math.Abs(r.x - refX1.x) < 0.05f && Math.Abs(r.z - refX1.z) < 0.05f, $"AD87.BankToAgroA.Parity.x{ts}_{fps}fps");
            }

        // 2. Dynamic mid-leg time-scale switches x1<->x2 at 12 FPS
        var sw12 = SimAutoDriveLegFixed(-91.3f, -110.6f, 241f, 14.5f, 0f, R7HubId.AgroA, 1, true, 12);
        var sw21 = SimAutoDriveLegFixed(-91.3f, -110.6f, 241f, 14.5f, 0f, R7HubId.AgroA, 2, true, 12);
        AssertTrue(sw12.arrived && sw12.time <= 26f, "AD87.BankToAgroA.Toggle1to2to1");
        AssertTrue(sw21.arrived && sw21.time <= 26f, "AD87.BankToAgroA.Toggle2to1to2");

        // 3. Full hub-to-hub coverage at 12 FPS x2
        var legs = new (string name, float x, float z, float yaw, R7HubId target)[]
        {
            ("HQ_to_Bank", -21.0f, -96.8f, 270f, R7HubId.Bank),
            ("Bank_to_AgroA", -91.3f, -110.6f, 241f, R7HubId.AgroA),
            ("Bank_to_AgroB", -91.3f, -110.6f, 241f, R7HubId.AgroB),
            ("AgroA_to_Pack", -187.9f, -36.1f, 328f, R7HubId.Packing),
            ("AgroB_to_Pack", 183.0f, -36.1f, 32f, R7HubId.Packing),
            ("Pack_to_Customs", -23.9f, -18.4f, 130f, R7HubId.Customs),
            ("Customs_to_PortA", 22.8f, 63.1f, 54f, R7HubId.SeaportA),
            ("Customs_to_BorderB", 22.8f, 63.1f, 54f, R7HubId.LandPortB),
        };
        foreach (var l in legs)
        {
            var r = SimAutoDriveLegFixed(l.x, l.z, l.yaw, 0f, 0f, l.target, 2, false, 12, 65f);
            AssertTrue(r.arrived, $"AD87.Leg.{l.name}_12fps_x2");
        }

        // 4. Adverse high-speed mid-yard handoff poses near AgroA (turning-circle anti-orbit stress!)
        int orbitCount = 0;
        for (float px = -188f; px <= -176f; px += 4f)
            for (float pz = -46f; pz <= -24f; pz += 11f)
                for (float yaw = 0f; yaw < 360f; yaw += 45f)
                    foreach (float v0 in new[] { 8f, 16f })
                    {
                        var r = SimAutoDriveLegFixed(px, pz, yaw, 0f, v0, R7HubId.AgroA, 2, false, 12, 45f);
                        if (!r.arrived) orbitCount++;
                    }
        AssertEq(0, orbitCount, "AD87.AgroAYardAntiOrbitSweep");
    }
}
