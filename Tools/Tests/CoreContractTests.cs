using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core;
using Game.Tools;

public static class CoreContractTests
{
    public static void Run(Action<string, bool> check, Action<string, Action> checkThrowsArg, Action<string, Action> checkThrowsFmt, Action<string, Action> checkThrowsAny)
    {
        // --- Task 1: TokenValidation (Audit #1) ---
        check("Token_PreserveLeadingZeros",
            TokenValidation.RequireValidStudentId("001") == "001" &&
            TokenValidation.RequireValidSeed("001") == "001");
        check("Token_LeadingZerosDistinctInRng",
            new GameSession("SV1", "001").Seed != new GameSession("SV1", "1").Seed);
        check("Token_RejectEmpty",
            TokenValidation.ValidateStudentId("") == TokenError.Empty &&
            TokenValidation.ValidateSeed("   ") == TokenError.Empty);
        check("Token_RejectTooLong",
            TokenValidation.ValidateStudentId(new string('A', 21)) == TokenError.TooLong &&
            TokenValidation.ValidateSeed(new string('1', 17)) == TokenError.TooLong);
        check("Token_AcceptExactMaxLength",
            TokenValidation.ValidateStudentId(new string('A', 20)) == TokenError.None &&
            TokenValidation.ValidateSeed(new string('9', 16)) == TokenError.None);

        var badTokens = new[] { "- 0", "SV-01", "SV|01", "SV 01", "SV\n01", "SV\r01", "<color=red>", "SV01\0", "Nguyễn" };
        for (int i = 0; i < badTokens.Length; i++)
            check($"Token_RejectInvalid_{i}", TokenValidation.ValidateStudentId(badTokens[i]) == TokenError.InvalidChar);

        checkThrowsArg("Session_RejectBadSeed", () => new GameSession("SV001", "- 0"));
        checkThrowsArg("Session_RejectDashId", () => new GameSession("SV-01", "1"));
        checkThrowsArg("Session_RejectEmptyId", () => new GameSession("", "1"));

        // --- Task 2: ReplayMode.Draft / Submission (Audit #2) ---
        string hdr = $"{Balance.RulesetVersion}|{Balance.RulesetHash}|001|001|";
        checkThrowsFmt("Replay_Sub_RejectEmptyHistory", () => ReplayCodec.Replay(hdr, ReplayMode.Submission));
        checkThrowsFmt("Replay_Sub_RejectOverMaxContainers", () => ReplayCodec.Replay(hdr + "9AF0D00", ReplayMode.Submission));
        checkThrowsFmt("Replay_Sub_RejectDuplicateCold", () => ReplayCodec.Replay(hdr + "2AF0D10-2AF0D10", ReplayMode.Submission));
        checkThrowsFmt("Replay_Sub_RejectLateColdT11", () => ReplayCodec.Replay(hdr + string.Join("-", Enumerable.Repeat("1AF0D00", 10)) + "-1AF0D10", ReplayMode.Submission));
        checkThrowsFmt("Replay_Sub_RejectTurnAfterBankrupt", () => ReplayCodec.Replay(hdr + "5AP0D11-1AF0D00", ReplayMode.Submission));
        checkThrowsFmt("Replay_RejectOverLength", () => ReplayCodec.Replay(hdr + new string('0', 300), ReplayMode.Draft));
        checkThrowsFmt("Replay_RejectControlChar", () => ReplayCodec.Replay(hdr + "1AF0D00\n", ReplayMode.Draft));
        checkThrowsFmt("Replay_RejectRichTextTag", () => ReplayCodec.Replay($"{Balance.RulesetVersion}|{Balance.RulesetHash}|<b>SV</b>|1|1AF0D00", ReplayMode.Draft));

        var busted = ReplayCodec.Replay(hdr + "5AP0D11", ReplayMode.Submission);
        check("Replay_Sub_AllowValidEarlyF", busted.State.Outcome == Outcome.Bankrupt && busted.Rank() == "F");
        var draftOk = ReplayCodec.Replay(hdr + "3AP0C00", ReplayMode.Draft);
        check("Replay_Draft_AllowSingleTurn", draftOk.Reports.Count == 1 && draftOk.StudentId == "001" && draftOk.Seed == "001");
        var mismatchId = ReplayCodec.VerifySubmission(hdr + "5AP0D11", expectedStudentId: "002", expectedSeed: "001");
        check("VerifySub_RejectWrongStudentId", !mismatchId.IsValid && mismatchId.ErrorCode == "ID_MISMATCH");
        var legacy = ReplayCodec.VerifySubmission("v2.2.1|B5647C7D29BA|SV|1|3AP0C00");
        check("VerifySub_RejectLegacyV221", !legacy.IsValid && legacy.ErrorCode == "LEGACY_VERSION_V221");
        check("InspectVersion_LegacyV221", ReplayCodec.InspectVersion("v2.2.1|B5647C7D29BA|SV|1|3AP0C00") == "v2.2.1");
        var leadingWs = ReplayCodec.VerifySubmission(" v2.2.1|B5647C7D29BA|SV|1|3AP0C00");
        check("VerifySub_LeadingWhitespaceReportsInvalidWhitespace",
            ReplayCodec.InspectVersion(" v2.2.1|B5647C7D29BA|SV|1|3AP0C00") == null &&
            !leadingWs.IsValid && leadingWs.ErrorCode == "INVALID_WHITESPACE");
        var leadingTab = ReplayCodec.VerifySubmission("\tv2.3.0|" + Balance.RulesetHash + "|SV|1|3AP0C00");
        check("VerifySub_LeadingTabReportsInvalidWhitespace",
            ReplayCodec.InspectVersion("\tv2.3.0|" + Balance.RulesetHash + "|SV|1|3AP0C00") == null &&
            !leadingTab.IsValid && leadingTab.ErrorCode == "INVALID_WHITESPACE");
        var trailingTab = ReplayCodec.VerifySubmission("v2.3.0|" + Balance.RulesetHash + "|SV|1|3AP0C00\t");
        check("VerifySub_TrailingTabReportsInvalidWhitespace",
            !trailingTab.IsValid && trailingTab.ErrorCode == "INVALID_WHITESPACE");

        // --- Task 3: Balance, Events, Models, RulesetHash (Audit #6, #13, #19) ---
        check("Balance_VersionIsV230", Balance.RulesetVersion == "v2.3.0");
        check("Balance_KeyConstantsMatchSpec",
            Math.Abs(Balance.ColdCost - 2.4) < 1e-12 &&
            Math.Abs(Balance.ExpandCost - 1.0) < 1e-12 &&
            Math.Abs(Balance.FixedCostExpanded - 0.39) < 1e-12 &&
            Math.Abs(Balance.OffGradeFrozen - 0.115) < 1e-12 &&
            Math.Abs(Balance.LowTrustPenalty - 0.07) < 1e-12 &&
            Balance.ExportKgPerContainer == 18000 &&
            Balance.OffGradeKgPerContainer == 2700);
        check("Balance_CalendarExactTable",
            Math.Abs(Balance.Calendar[0].Sell - 2.328) < 1e-12 &&
            Math.Abs(Balance.Calendar[5].Sell - 1.187) < 1e-12 &&
            Math.Abs(Balance.Calendar[11].Sell - 2.648) < 1e-12);
        check("Events_V230ValuesAndOrder",
            Events.All.Count == 8 &&
            Events.All[0].Key == "farmer_breach" && Math.Abs(Events.All[0].BuyMult - 1.09) < 1e-12 &&
            Events.All[4].Key == "rain_damage" && Events.All[4].QualityPenalty == 12 &&
            Events.All[7].Key == "reefer_surge");
        check("Balance_HashDiffersFromV221", Balance.RulesetHash != "B5647C7D29BA" && Balance.RulesetHash.Length == 12);
        check("Balance_HashMatchesV230Snapshot", Balance.RulesetHash == "42FC9702BF39");
        check("Models_NotesRemoved", typeof(MonthReportSnapshot).GetProperty("Notes") == null);
        check("Models_FourStepFieldsPresent",
            typeof(MonthReportSnapshot).GetProperty("PeakDebt") != null &&
            typeof(MonthReportSnapshot).GetProperty("OffGradeKg") != null &&
            typeof(MonthReportSnapshot).GetProperty("DelayDaysExact") != null &&
            typeof(MonthReportSnapshot).GetProperty("Unsettled") != null);

        // --- Task 4: EconomyEngine.Resolve (Audit #3, #4, #5, #6, #7) ---
        var gb = new GameSession("SV1", "1");
        var rb = gb.Play(new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 0f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront, BuyColdStorage = true, ExpandPlant = true });
        check("Resolve_Bankrupt_UnsettledZeroRevenue",
            gb.State.Outcome == Outcome.Bankrupt && rb.Unsettled && rb.Revenue == 0 && rb.ExportSales == 0 &&
            rb.Repaid == 0 && rb.PeakDebt > 4.0 &&
            Math.Abs(gb.State.Profit - rb.TotalProfitAfter) < 1e-9 &&
            Math.Abs(rb.TotalProfitAfter - (-rb.Costs - 0.5 * rb.Capex)) < 1e-9);

        var gz = new GameSession("SV1", "1");
        var rz = gz.Play(new Decision { Containers = 0, LinkedShare = 0f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront });
        check("Resolve_ZeroCont_NoScoreChange", gz.State.Compliance == 80 && gz.State.FarmerTrust == 75 && gz.State.BuyerTrust == 75 && rz.Accepted == 0 && rz.DelayDaysExact == 0.0);

        var gA = new GameSession("001", "77");
        var gB = new GameSession("999", "77");
        check("Resolve_DifferentMssvSameResult", Math.Abs(gA.Play(new Decision { Containers = 3 }).CashAfter - gB.Play(new Decision { Containers = 3 }).CashAfter) < 1e-12);

        // Audit #6 & #7: Đối chứng bit-for-bit ví dụ v2.2-lab seed 1 T1 Adaptive (dùng đúng chuỗi RNG "v2.2-lab_1")
        var labRng = new DeterministicRandom("v2.2-lab_1");
        var labState = new GameState();
        var labRep = EconomyEngine.Resolve(labState, new Decision { Containers = 4, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AfterPacking, Payment = Payment.Consignment }, labRng);
        check("Resolve_LabV22LabSeed1_ExactMatch",
            labRep.EventKey == "late_payment" &&
            Math.Abs(labRep.Revenue - 9.964501333333333) < 1e-9 &&
            Math.Abs(labRep.Costs - 8.752) < 1e-9 &&
            Math.Abs(labRep.PeakDebt - 2.752) < 1e-9 &&
            Math.Abs(labRep.Profit - 1.212501333333332) < 1e-9);

        var gx = new GameSession("SV1", "1");
        var rx = gx.Play(new Decision { Containers = 4, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AfterPacking, Payment = Payment.Consignment });
        double prevDebt = rx.PeakDebt - rx.NewDebt;
        double lhs = (rx.CashAfter + rx.ReceivablesAfter - rx.DebtAfter) - (rx.OpeningCash + rx.PriorReceivablesCollected - prevDebt);
        double rhs = rx.Profit - 0.5 * rx.Capex;
        check("Resolve_CashBridgeInvariant", Math.Abs(lhs - rhs) < 1e-9);
        check("Resolve_OffGradeKgExact", rx.OffGradeKg == rx.Accepted * 2700);
        var bkx = rx.Breakdown;
        check("Resolve_BreakdownMatchesTotalsAndState",
            bkx != null &&
            Math.Abs((bkx.GoodsCost + bkx.TestCost + bkx.TransportCost + bkx.FixedCost + rx.Interest) - rx.Costs) < 1e-9 &&
            bkx.ComplianceBefore == 80 &&
            bkx.ComplianceBefore + bkx.ComplianceDelta == rx.ComplianceAfter &&
            bkx.QualityBefore == 85 &&
            bkx.FarmerTrustAfter == gx.State.FarmerTrust &&
            bkx.BuyerTrustAfter == gx.State.BuyerTrust &&
            bkx.LoadAfter == gx.State.Load &&
            bkx.ContainersOrdered == 4 &&
            Math.Abs(bkx.BuyPrice - bkx.BaseBuyPrice * bkx.EventBuyMult * bkx.LinkedFactor) < 1e-9 &&
            Math.Abs(bkx.EffectiveRisk - (1.0 - (1.0 - bkx.CadmiumRisk) * (1.0 - bkx.YellowORisk))) < 1e-9);

        var gSeaF = new GameSession("SV1", "42");
        var rSeaF = gSeaF.Play(new Decision { Containers = 1, LinkedShare = 1f, RoadShare = 0f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront });
        var gSeaP = new GameSession("SV1", "42");
        var rSeaP = gSeaP.Play(new Decision { Containers = 1, LinkedShare = 1f, RoadShare = 0f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront });
        check("Resolve_SeaFarmTestAddsDelayAndLoss", Math.Abs(rSeaF.DelayDaysExact - (rSeaP.DelayDaysExact + 3.0)) < 1e-9 && rSeaF.QualityAfter == rSeaP.QualityAfter - 6);

        // --- Task 5: EstimateCosts & Rank boundaries (Audit #9, #14) ---
        var gs = new GameSession("SV1", "1");
        gs.Play(new Decision { Containers = 0 });
        var est = gs.EstimateCosts(new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront });
        check("Estimate_UsesPlannedLoadNotPrevious", est.PlannedLoadPercent == 125 && est.OverloadWarning);
        check("Estimate_StressDebtHigherThanBase", est.StressPeakDebt > est.ProjectedDebt);
        check("Estimate_DoesNotConsumeRng", Math.Abs(gs.EstimateCosts(new Decision { Containers = 3 }).ProjectedDebt - gs.EstimateCosts(new Decision { Containers = 3 }).ProjectedDebt) < 1e-12);
        check("Estimate_FlagsIndependent", est.OverloadWarning && est.StressLiquidityWarning == (est.StressPeakDebt > Balance.DebtLimit));

        check("Rank_Boundary_3999_IsC", GameSession.ComputeRank(Outcome.Completed, 3.999, 80) == "C");
        check("Rank_Boundary_4000_IsB", GameSession.ComputeRank(Outcome.Completed, 4.000, 80) == "B");
        check("Rank_Boundary_4999_IsB", GameSession.ComputeRank(Outcome.Completed, 4.999, 80) == "B");
        check("Rank_Boundary_5000_IsA", GameSession.ComputeRank(Outcome.Completed, 5.000, 80) == "A");
        check("Rank_Boundary_6000_Phc79_IsA", GameSession.ComputeRank(Outcome.Completed, 6.000, 79) == "A");
        check("Rank_Boundary_6000_Phc80_IsS", GameSession.ComputeRank(Outcome.Completed, 6.000, 80) == "S");
        check("Rank_Boundary_T12_Phc19_IsF", GameSession.ComputeRank(Outcome.LicenseRevoked, 9.000, 19) == "F");

        // --- Shared ReplayAssert & Stats (P1B.T1) ---
        var gm = new GameSession("SV1", "10");
        gm.Play(new Decision { Containers = 3, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront });
        ReplayAssert.AssertReplayMatches(gm, ReplayMode.Draft);
        ReplayAssert.AssertPrefixMatches(gm);
        var fake = new MonthReport { Month = 1, TotalProfitAfter = gm.Reports[0].TotalProfitAfter + 0.01 }.ToSnapshot();
        checkThrowsAny("ReplayAssert_CatchesMutatedTotalProfit", () => ReplayAssert.AssertReportsEqual(gm.Reports, new[] { fake }, "mutation"));
        checkThrowsAny("ReplayAssert_CatchesNaN", () => ReplayAssert.AssertFinite(gm.State, new[] { new MonthReport { Month = 1, Revenue = double.NaN }.ToSnapshot() }, "nan"));
        var seq = Enumerable.Range(0, 200).Select(x => (double)x).ToList();
        check("Stats_MedianOf0To199Is995", Math.Abs(ReplayAssert.Median(seq) - 99.5) < 1e-12);
        var (lo, hi) = ReplayAssert.Wilson95(1433, 2000);
        check("Stats_Wilson95_Adaptive2000", lo > 0.69 && lo < 0.70 && hi > 0.73 && hi < 0.74);

        // --- LocChecks unit tests (P2.T1) ---
        check("Loc_RejectDuplicateKey", LocChecks.ValidateText("k|a|b|c\nk|d|e|f", false).Any(e => e.Contains("DUPLICATE_KEY")));
        check("Loc_RejectExtraPipe", LocChecks.ValidateText("k|a|b|c|d", false).Any(e => e.Contains("COL_COUNT")));
        check("Loc_RejectMissingColumn", LocChecks.ValidateText("k|a|b", false).Any(e => e.Contains("COL_COUNT")));
        check("Loc_RejectEmptyCell", LocChecks.ValidateText("k|a||c", false).Any(e => e.Contains("EMPTY_CELL")));
        check("Loc_RejectPlaceholderMismatch", LocChecks.ValidateText("k|Thang {0}|Month {1}|第{0}月", false).Any(e => e.Contains("PLACEHOLDER_MISMATCH")));
        check("Loc_AcceptBomCleanly", LocChecks.ValidateText("\uFEFFk|Thang {0}|Month {0}|第{0}月", false).Count == 0);
        check("Loc_RejectWrongExpandPrice", LocChecks.ValidateText("expand|Xưởng 1,8 tỷ · 4 lên 6 sau 1 tháng|Plant 1.8 B · 4 to 6 next month|扩建18亿越南盾 · 下月从4增至6", true).Any(e => e.Contains("NUMERIC_DRIFT") && e.Contains("expand")));
        check("Loc_RejectEnZhNumericDrift", LocChecks.ValidateText("ev_desc_farmer_breach|Giá mua tăng 9%.|Buy price rises 8%.|采购价上涨8%。", true).Count(e => e.Contains("NUMERIC_DRIFT") && e.Contains("ev_desc_farmer_breach")) == 2);
        check("Loc_RejectZhBareYi", LocChecks.ValidateText("cold|Kho đông 2.40 tỷ|Cold storage 2.40 B|冷库24亿越南盾", true).Any(e => e.Contains("UNIT_DRIFT_ZH")));
        check("Loc_RejectZhStrayBareYiEvenWithTenBillion", LocChecks.ValidateText("cold|Kho đông 2.40 tỷ|Cold storage 2.40 B|冷库 2.40 十亿越南盾，另加5亿罚款", true).Any(e => e.Contains("UNIT_DRIFT_ZH")));
        check("Loc_AcceptZhTenBillionWithConversion", !LocChecks.ValidateText("cold|Kho đông 2.40 tỷ|Cold storage 2.40 B|冷库 2.40 十亿越南盾（24亿）", true).Any(e => e.Contains("UNIT_DRIFT_ZH")));
        check("Loc_AcceptZhTenBillionWithSlashConversion", !LocChecks.ValidateText("rank_A|Từ 5.00 tỷ|At least 5.00 B|（≥5.00 十亿越南盾 / 50亿）", true).Any(e => e.Contains("UNIT_DRIFT_ZH")));
        check("Loc_AcceptZhExpandWithoutSpaceBeforeNumber", !LocChecks.ValidateText("expand|Xưởng 1.00 tỷ|Plant 1.00 B|扩建1.00 十亿越南盾（10亿）", true).Any(e => e.Contains("key=expand")));
        check("Loc_RejectMissing400InGoalAndHow3",
            LocChecks.ValidateText("goal|Đi hết 12 tháng và lãi từ 5.00 tỷ|Finish with 5.00 B|满12个月利润5.00 十亿越南盾", true).Any(e => e.Contains("NUMERIC_DRIFT") && e.Contains("goal")) &&
            LocChecks.ValidateText("how_3|So nợ với 5.00 tỷ|Compare with 5.00 B|与5.00 十亿越南盾比较", true).Any(e => e.Contains("NUMERIC_DRIFT") && e.Contains("how_3")));

        // --- LocChecks file hygiene (BOM / CRLF / trailing LF) ---
        string tmpDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MuaVangUnitTests-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(tmpDir);
        try
        {
            string bomLoc = System.IO.Path.Combine(tmpDir, "bom_loc.txt");
            System.IO.File.WriteAllBytes(bomLoc, new byte[] { 0xEF, 0xBB, 0xBF }.Concat(System.Text.Encoding.UTF8.GetBytes("k|a|b|c\r\n")).ToArray());
            var bomErrs = LocChecks.ValidateFile(bomLoc, false);
            check("Loc_FileRejectsBomAndCrlf", bomErrs.Any(e => e.Contains("ENCODING_BOM")) && bomErrs.Any(e => e.Contains("LINE_ENDING_CRLF")));

            string noLfLoc = System.IO.Path.Combine(tmpDir, "nolf_loc.txt");
            System.IO.File.WriteAllBytes(noLfLoc, System.Text.Encoding.UTF8.GetBytes("k|a|b|c"));
            check("Loc_FileRejectsMissingTrailingLf", LocChecks.ValidateFile(noLfLoc, false).Any(e => e.Contains("MISSING_TRAILING_LF")));

            // --- TeacherVerifyCli: BOM, quoted CSV, InvariantCulture, Unsettled ---
            var parsed = TeacherVerifyCli.ParseCsvRow("\"001\",\"1\",\"v2.3.0|HASH|001|1|1AF0D00\"");
            check("TeacherCli_ParseQuotedCsv", parsed != null && parsed.Count == 3 && parsed[0] == "001" && parsed[2].StartsWith("v2.3.0|"));
            var parsedSpaced = TeacherVerifyCli.ParseCsvRow(" \"001\" , \"1\" , \"v2.3.0|HASH|001|1|1AF0D00\" ");
            check("TeacherCli_ParseQuotedCsvWithSpaces", parsedSpaced != null && parsedSpaced.Count == 3 && parsedSpaced[0] == "001" && parsedSpaced[1] == "1");
            check("TeacherCli_RejectUnclosedQuote", TeacherVerifyCli.ParseCsvRow("\"001,1,bad") == null);
            check("TeacherCli_RejectTrailingGarbageAfterQuote", TeacherVerifyCli.ParseCsvRow("\"001\"x,1,bad") == null);

            string bustCode = $"{Balance.RulesetVersion}|{Balance.RulesetHash}|001|1|5AP0D11";
            string csvPath = System.IO.Path.Combine(tmpDir, "batch.csv");
            var csvBytes = new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat(System.Text.Encoding.UTF8.GetBytes($"# comment before header\n\n\"student_id\", \"seed\", \"replay_code\"\n\"001\", \"1\", \"{bustCode}\"\n"))
                .ToArray();
            System.IO.File.WriteAllBytes(csvPath, csvBytes);
            var origOut = Console.Out;
            var sw = new System.IO.StringWriter();
            int exit;
            try
            {
                Console.SetOut(sw);
                exit = TeacherVerifyCli.RunIfRequested(new[] { "--verify-batch", csvPath });
            }
            finally
            {
                Console.SetOut(origOut);
            }
            string cliOut = sw.ToString();
            check("TeacherCli_BomQuotedBatchValidWithUnsettledAndInvariant",
                exit == 0 &&
                cliOut.Contains("BATCH_SUMMARY: valid=1 invalid=0") &&
                cliOut.Contains("Mode=UNKNOWN") && cliOut.Contains("Profit=-12.5650") &&
                cliOut.Contains("Unsettled=True"));

            var session = ReplayCodec.Replay(bustCode, ReplayMode.Submission);
        string graded = Game.UI.ReplayLabel.Encode(session, true);
        string practice = Game.UI.ReplayLabel.Encode(session, false);
        check("Label_OriginalPreserved", graded == "GRADED|" + bustCode && practice == "PRACTICE|" + bustCode);
        check("Label_Identity", !Game.UI.ReplayLabel.Verify(graded, "002", "1", out _).IsValid);
        check("Label_DoublePrefix", !Game.UI.ReplayLabel.Verify("GRADED|" + practice, "001", "1", out _).IsValid);
        System.IO.File.WriteAllText(csvPath, $"001,1,{graded}\n001,1,{practice}\n");
        sw = new System.IO.StringWriter();
        try
        {
            Console.SetOut(sw);
            check("Label_SingleGraded", TeacherVerifyCli.RunIfRequested(new[] { "--verify-code", graded }) == 0);
            check("Label_SinglePractice", TeacherVerifyCli.RunIfRequested(new[] { "--verify-code", practice }) == 1);
            check("Label_MixedBatch", TeacherVerifyCli.RunIfRequested(new[] { "--verify-batch", csvPath }) == 1);
        }
        finally { Console.SetOut(origOut); }
        check("Label_ModeVisible", sw.ToString().Contains("Mode=GRADED") && sw.ToString().Contains("PRACTICE_ONLY") &&
            sw.ToString().Contains("BATCH_SUMMARY: valid=1 invalid=1"));

        string badCsvPath = System.IO.Path.Combine(tmpDir, "bad_cols.csv");
            System.IO.File.WriteAllText(badCsvPath, $"student_id,seed,replay_code\n001,1,{bustCode},\n001,1,{bustCode},extra\n");
            var badSw = new System.IO.StringWriter();
            int badExit;
            try
            {
                Console.SetOut(badSw);
                badExit = TeacherVerifyCli.RunIfRequested(new[] { "--verify-batch", badCsvPath });
            }
            finally
            {
                Console.SetOut(origOut);
            }
            string badOut = badSw.ToString();
            check("TeacherCli_RejectTrailingCommaAndExtraColumns",
                badExit == 1 && badOut.Contains("BAD_CSV_ROW") && badOut.Contains("BATCH_SUMMARY: valid=0 invalid=2"));
        }
        finally
        {
            if (System.IO.Directory.Exists(tmpDir)) System.IO.Directory.Delete(tmpDir, true);
        }
    }
}
