using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Core;
using Game.Tools;

int cliExit = TeacherVerifyCli.RunIfRequested(args);
if (cliExit >= 0) return cliExit;

Console.WriteLine($"Mua Vang Tests — {Balance.RulesetVersion} | RulesetHash: {Balance.RulesetHash}");

int passed = 0;
void Check(string name, bool cond)
{
    if (!cond) throw new Exception("FAIL: " + name);
    passed++;
    Console.WriteLine("PASS: " + name);
}

void CheckThrows<TEx>(string name, Action act) where TEx : Exception
{
    try { act(); }
    catch (TEx) { passed++; Console.WriteLine("PASS: " + name); return; }
    throw new Exception("FAIL (expected " + typeof(TEx).Name + "): " + name);
}

// 1. RNG: Cùng Seed, nhiều MSSV -> trùng khít toàn bộ trạng thái và báo cáo từng tháng
var g1 = new GameSession("0204168", "SEED123");
var g2 = new GameSession("0204169", "SEED123");
var std = new Decision { Containers = 3, LinkedShare = 1f, RoadShare = 0.5f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront };
while (g1.State.Outcome == Outcome.Playing) { g1.Play(std); g2.Play(std); }
ReplayAssert.AssertSnapshotsEqual(g1.State, g2.State, "RNG_SameSeed");
ReplayAssert.AssertReportsEqual(g1.Reports, g2.Reports, "RNG_SameSeed");
Check("RNG_SameSeed_FullStateAndReportsIdentical", true);

// 2. CashFlow: Thu công nợ cũ, vay khi thiếu, trả nợ phần vượt 2 tỷ
var gCf = new GameSession("SV_CF", "10");
var rCf1 = gCf.Play(new Decision { Containers = 2, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Consignment });
Check("CashFlow_ConsignmentCreatesReceivablesWhenAccepted", rCf1.Accepted == 0 || gCf.State.Receivables > 0);
double prevRec = gCf.State.Receivables;
var rCf2 = gCf.Play(new Decision { Containers = 0, Payment = Payment.Upfront });
Check("CashFlow_ReceivablesCollectedStartOfNextMonth",
    gCf.State.Receivables == 0 &&
    Math.Abs(rCf2.CashAfter - (rCf1.CashAfter + prevRec - Balance.FixedCost)) < 1e-6);

// 3. Bankruptcy: Vay vượt 4 tỷ ở bước chi phí -> phá sản ngay, chưa tất toán
var gBust = new GameSession("SV_BUST", "1");
var rBust = gBust.Play(new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront, BuyColdStorage = true, ExpandPlant = true });
Check("Bankruptcy_ImmediateWhenDebtExceeds4B",
    gBust.State.Outcome == Outcome.Bankrupt && gBust.State.Debt > Balance.DebtLimit && gBust.Rank() == "F" && rBust.Unsettled && rBust.Revenue == 0);

// 4. Investment: Expand sẵn sàng tháng sau, Cold sẵn sàng sau 2 tháng, chặn đầu tư tháng 12
var gInv = new GameSession("SV_INV", "42");
gInv.Play(new Decision { Containers = 1, ExpandPlant = true, BuyColdStorage = true });
Check("Investment_ExpandReadyInMonth2", gInv.State.Month == 2 && gInv.State.Capacity == Balance.ExpandedCapacity && gInv.State.MaxContainers == 7);
Check("Investment_ColdNotReadyInMonth2", !gInv.State.IsColdStorageReady);
gInv.Play(new Decision { Containers = 1 });
Check("Investment_ColdReadyInMonth3", gInv.State.Month == 3 && gInv.State.IsColdStorageReady);

// Khóa T12 seed "23" (đã kiểm chứng trên mirror độc lập: Completed, Accepted=2, ReceivablesAfter=2.6183424, PHC=92)
// Đồng thời kiểm riêng ca phá sản ở T12 (seed "20000": Bankrupt, Unsettled=true, PeakDebt=5.36) — không tìm seed động để né lỗi
const string T12ValidSeed = "23";
Console.WriteLine($"T12_SEED={T12ValidSeed}");
var gLate = new GameSession("SV_LATE", T12ValidSeed);
for (int i = 0; i < 11; i++)
    gLate.Play(new Decision { Containers = 3, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Consignment });
Check("T12_ReachedAndNotSkipped", gLate.State.Outcome == Outcome.Playing && gLate.State.Month == 12);
Check("Investment_BlockedInMonth12", !gLate.State.CanInvestExpandPlant && !gLate.State.CanInvestColdStorage);
var rep12 = gLate.Play(new Decision { Containers = 3, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Consignment, BuyColdStorage = true, ExpandPlant = true });
Check("T12_CompletedAfterTurn12", gLate.State.Outcome == Outcome.Completed);
Check("Investment_ZeroCapexInMonth12", Math.Abs(rep12.Capex) < 1e-9);
Check("T12_LastMonthReceivablesNotAutoCollected", rep12.Accepted > 0 && rep12.ReceivablesAfter > 0 && Math.Abs(gLate.State.Receivables - rep12.ReceivablesAfter) < 1e-9);

var gLateBust = new GameSession("SV_LATE", "20000");
MonthReportSnapshot repLateBust = null;
while (gLateBust.State.Outcome == Outcome.Playing)
    repLateBust = gLateBust.Play(new Decision { Containers = 3, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Consignment });
Check("T12_Seed20000_BankruptUnsettledAtMonth12",
    repLateBust != null && repLateBust.Month == 12 && repLateBust.Unsettled &&
    gLateBust.State.Outcome == Outcome.Bankrupt && gLateBust.Rank() == "F" && repLateBust.PeakDebt > Balance.DebtLimit);

// 5. Events: Tra cứu theo khóa và phủ đủ 8/8 sự kiện trong 200 seed
Check("Events_GetByKey_FarmerBreach", Events.GetByKey(Events.FarmerBreachKey).Key == Events.FarmerBreachKey);
CheckThrows<InvalidOperationException>("Events_GetByKey_RejectUnknown", () => Events.GetByKey("non_existent_event"));
var seenEvents = new HashSet<string>();
for (int s = 0; s < 200; s++)
{
    var g = new GameSession("EV", s.ToString());
    while (g.State.Outcome == Outcome.Playing)
    {
        var r = g.Play(new Decision { Containers = 2, LinkedShare = 0.5f, RoadShare = 0.5f, Testing = TestTiming.AtFarm, Payment = Payment.Consignment });
        if (!string.IsNullOrEmpty(r.EventKey)) seenEvents.Add(r.EventKey);
    }
}
Check("Events_All8TriggeredWithin200Seeds", Events.All.All(e => seenEvents.Contains(e.Key)));

// 6. Revenue: Ép seed chắc chắn có Accepted > 0
var gRev = new GameSession("SV_REV", "7");
var rRev = gRev.Play(new Decision { Containers = 4, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront });
Check("Revenue_HasAcceptedAndPositiveExport", rRev.Accepted > 0 && rRev.ExportSales > 0 && rRev.OffGradeRevenue > 0);

// 7. Replay & Immutability & Bất biến dòng tiền 50 seed
ReplayAssert.AssertReplayMatches(g1, ReplayMode.Submission);
Check("Replay_HashLength12Hex", Balance.RulesetHash.Length == 12);
CheckThrows<FormatException>("Replay_RejectEmpty", () => ReplayCodec.Replay(""));
CheckThrows<FormatException>("Replay_RejectWrongVersion", () => ReplayCodec.Replay(g1.ReplayCode().Replace(Balance.RulesetVersion, "v1.0")));
CheckThrows<FormatException>("Replay_RejectWrongHash", () => ReplayCodec.Replay(g1.ReplayCode().Replace(Balance.RulesetHash, "DEADBEEF1234")));
CheckThrows<FormatException>("Replay_RejectBadToken", () => ReplayCodec.Replay($"{Balance.RulesetVersion}|{Balance.RulesetHash}|SV|1|3ZF5D00"));

var gZero = new GameSession("001", "001");
gZero.Play(std);
var reZero = ReplayCodec.Replay(gZero.ReplayCode(), ReplayMode.Draft);
Check("Replay_PreservesLeadingZeroIdAndSeed", reZero.StudentId == "001" && reZero.Seed == "001");

for (int s = 0; s < 50; s++)
{
    var g = new GameSession("INV", s.ToString());
    while (g.State.Outcome == Outcome.Playing)
    {
        double prevDebt = g.State.Debt;
        var r = g.Play(new Decision { Containers = 3, LinkedShare = 1f, RoadShare = 0.5f, Testing = TestTiming.AtFarm, Payment = Payment.Consignment });
        double lhs = (r.CashAfter + r.ReceivablesAfter - r.DebtAfter) - (r.OpeningCash + r.PriorReceivablesCollected - prevDebt);
        double rhs = r.Profit - 0.5 * r.Capex;
        if (Math.Abs(lhs - rhs) >= 1e-9)
            throw new Exception($"FAIL: CashBridge S{s} M{r.Month} unsettled={r.Unsettled} lhs={lhs} rhs={rhs}");
    }
    ReplayAssert.AssertReplayMatches(g, ReplayMode.Submission);
}
Check("CashBridge_50SeedsAllMonthsInvariant", true);

// 8. Fixtures check (fail-closed: thiếu hoặc sai fixture bắt buộc fail, dung sai chặt 1e-9 với chuỗi double "R" InvariantCulture)
string fixturePath = LocChecks.ResolveRepoFile("Tools/Tests/Fixtures/replays.txt");
if (!File.Exists(fixturePath))
    throw new FileNotFoundException("FAIL: Missing canonical fixture file: " + fixturePath);

int fc = 0;
var ic = System.Globalization.CultureInfo.InvariantCulture;
foreach (var raw in File.ReadAllLines(fixturePath))
{
    var line = raw.Trim();
    if (line.Length == 0 || line.StartsWith("#")) continue;
    var parts = line.Split('|');
    // label | v2.3.0 | HASH | ID | SEED | TURNS | outcome | rank | profit_R | cash_R | debt_R | receivables_R | compliance
    if (parts.Length != 13) throw new Exception("Invalid fixture line (expected 13 fields): " + line);
    string code = string.Join("|", parts.Skip(1).Take(5));
    var res = ReplayCodec.VerifySubmission(code);
    if (!res.IsValid) throw new Exception($"Fixture {parts[0]} invalid: {res.ErrorCode} {res.Message}");
    var st = res.Session.State;
    if (st.Outcome.ToString() != parts[6]) throw new Exception($"Fixture {parts[0]} outcome mismatch");
    if (res.Session.Rank() != parts[7]) throw new Exception($"Fixture {parts[0]} rank mismatch");
    if (Math.Abs(st.Profit - double.Parse(parts[8], ic)) > 1e-9) throw new Exception($"Fixture {parts[0]} profit mismatch");
    if (Math.Abs(st.Cash - double.Parse(parts[9], ic)) > 1e-9) throw new Exception($"Fixture {parts[0]} cash mismatch");
    if (Math.Abs(st.Debt - double.Parse(parts[10], ic)) > 1e-9) throw new Exception($"Fixture {parts[0]} debt mismatch");
    if (Math.Abs(st.Receivables - double.Parse(parts[11], ic)) > 1e-9) throw new Exception($"Fixture {parts[0]} receivables mismatch");
    if (st.Compliance != int.Parse(parts[12], ic)) throw new Exception($"Fixture {parts[0]} compliance mismatch");
    fc++;
}
Check("Fixtures_Canonical10Match", fc == 10);

var hist = g1.GetHistoryCopy();
hist[0].Containers = 9;
Check("Immutability_HistoryCopyProtected", g1.GetHistoryCopy()[0].Containers == 3);
Check("Immutability_ReportsNotCastableToList", !(g1.Reports is List<MonthReportSnapshot>));
Check("Immutability_CalendarNotCastableToArray", !(Balance.Calendar is MonthData[]));
Check("Immutability_EventsNotCastableToArray", !(Events.All is GameEvent[]));

CoreContractTests.Run(
    Check,
    (name, act) => CheckThrows<ArgumentException>(name, act),
    (name, act) => CheckThrows<FormatException>(name, act),
    (name, act) => CheckThrows<Exception>(name, act));

var locErrors = LocChecks.ValidateFile(LocChecks.ResolveRepoFile("Assets/_Project/Resources/loc.txt"));
if (locErrors.Count > 0)
    throw new Exception("FAIL: Loc_ProjectFileValid => " + string.Join("; ", locErrors.Take(10)));
Check("Loc_ProjectFileValid", true);

Console.WriteLine($"ALL {passed} TESTS PASSED!");
return 0;
