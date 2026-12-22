using System;
using System.Collections.Generic;
using Game.Core;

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

bool SnapshotsEqual(GameStateSnapshot a, GameStateSnapshot b) =>
    a.Outcome == b.Outcome && a.Month == b.Month && a.Compliance == b.Compliance &&
    a.FarmerTrust == b.FarmerTrust && a.BuyerTrust == b.BuyerTrust && a.Quality == b.Quality &&
    a.Load == b.Load && a.Capacity == b.Capacity && a.MaxContainers == b.MaxContainers &&
    a.ExpandReadyMonth == b.ExpandReadyMonth && a.ColdStorageReadyMonth == b.ColdStorageReadyMonth &&
    a.IsColdStorageReady == b.IsColdStorageReady &&
    a.CanInvestColdStorage == b.CanInvestColdStorage && a.CanInvestExpandPlant == b.CanInvestExpandPlant &&
    Math.Abs(a.Cash - b.Cash) < 1e-9 && Math.Abs(a.Debt - b.Debt) < 1e-9 &&
    Math.Abs(a.Receivables - b.Receivables) < 1e-9 && Math.Abs(a.Profit - b.Profit) < 1e-9;

bool ReportsEqual(IReadOnlyList<MonthReportSnapshot> ra, IReadOnlyList<MonthReportSnapshot> rb)
{
    if (ra.Count != rb.Count) return false;
    for (int i = 0; i < ra.Count; i++)
    {
        var x = ra[i]; var y = rb[i];
        if (x.Month != y.Month || x.Accepted != y.Accepted || x.Rejected != y.Rejected ||
            x.Destroyed != y.Destroyed || x.OffGrade != y.OffGrade || x.DelayDays != y.DelayDays ||
            x.QualityAfter != y.QualityAfter || x.ComplianceAfter != y.ComplianceAfter ||
            x.ForcedConsignment != y.ForcedConsignment || x.EventKey != y.EventKey ||
            Math.Abs(x.Revenue - y.Revenue) > 1e-9 || Math.Abs(x.Costs - y.Costs) > 1e-9 ||
            Math.Abs(x.Capex - y.Capex) > 1e-9 || Math.Abs(x.Interest - y.Interest) > 1e-9 ||
            Math.Abs(x.Profit - y.Profit) > 1e-9 || Math.Abs(x.CashAfter - y.CashAfter) > 1e-9 ||
            Math.Abs(x.DebtAfter - y.DebtAfter) > 1e-9 || Math.Abs(x.ReceivablesAfter - y.ReceivablesAfter) > 1e-9)
            return false;
    }
    return true;
}

// 1. RNG: Cùng Seed, nhiều MSSV -> trùng khít toàn bộ trạng thái và báo cáo từng tháng
var g1 = new GameSession("0204168", "SEED123");
var g2 = new GameSession("0204169", "SEED123");
var std = new Decision { Containers = 3, LinkedShare = 1f, RoadShare = 0.5f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront };
while (g1.State.Outcome == Outcome.Playing) { g1.Play(std); g2.Play(std); }
Check("RNG_SameSeed_FullStateIdentical", SnapshotsEqual(g1.State, g2.State));
Check("RNG_SameSeed_AllMonthlyReportsIdentical", ReportsEqual(g1.Reports, g2.Reports));

// 2. CashFlow: Thu công nợ cũ, vay khi thiếu, trả nợ phần vượt 2 tỷ
var gCf = new GameSession("SV_CF", "10");
var rCf1 = gCf.Play(new Decision { Containers = 2, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Consignment });
Check("CashFlow_ConsignmentCreatesReceivables", rCf1.Accepted == 0 || gCf.State.Receivables > 0);
double prevRec = gCf.State.Receivables;
var rCf2 = gCf.Play(new Decision { Containers = 0, Payment = Payment.Upfront });
Check("CashFlow_ReceivablesCollectedStartOfNextMonth", gCf.State.Receivables == 0 && Math.Abs(rCf2.CashAfter - (rCf1.CashAfter + prevRec - Balance.FixedCost)) < 1e-6);

// 3. Bankruptcy: Vay vượt 4 tỷ ở bước chi phí -> phá sản ngay
var gBust = new GameSession("SV_BUST", "1");
gBust.Play(new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront, BuyColdStorage = true, ExpandPlant = true });
Check("Bankruptcy_ImmediateWhenDebtExceeds4B", gBust.State.Outcome == Outcome.Bankrupt && gBust.State.Debt > Balance.DebtLimit && gBust.Rank() == "F");

// 4. Investment: Expand sẵn sàng tháng sau, Cold sẵn sàng sau 2 tháng, chặn đầu tư tháng 12
var gInv = new GameSession("SV_INV", "42");
gInv.Play(new Decision { Containers = 1, ExpandPlant = true, BuyColdStorage = true });
Check("Investment_ExpandReadyInMonth2", gInv.State.Month == 2 && gInv.State.Capacity == Balance.ExpandedCapacity && gInv.State.MaxContainers == 7);
Check("Investment_ColdNotReadyInMonth2", !gInv.State.IsColdStorageReady);
gInv.Play(new Decision { Containers = 1 });
Check("Investment_ColdReadyInMonth3", gInv.State.Month == 3 && gInv.State.IsColdStorageReady);

var gLate = new GameSession("SV_LATE", "99");
for (int i = 0; i < 11 && gLate.State.Outcome == Outcome.Playing; i++)
    gLate.Play(new Decision { Containers = 2, LinkedShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront });
if (gLate.State.Outcome == Outcome.Playing)
{
    Check("Investment_BlockedInMonth12", !gLate.State.CanInvestExpandPlant && !gLate.State.CanInvestColdStorage);
    var rep12 = gLate.Play(new Decision { Containers = 2, BuyColdStorage = true, ExpandPlant = true });
    Check("Investment_ZeroCapexInMonth12", Math.Abs(rep12.Capex) < 1e-9);
}

// 5. Events: Tra cứu theo khóa, không phụ thuộc index
Check("Events_GetByKey_FarmerBreach", Events.GetByKey(Events.FarmerBreachKey).Key == Events.FarmerBreachKey);
CheckThrows<InvalidOperationException>("Events_GetByKey_RejectUnknown", () => Events.GetByKey("non_existent_event"));

// 6. Revenue: Doanh thu xuất khẩu + tiền hàng dạt khi có container đạt chuẩn
var gRev = new GameSession("SV_REV", "7");
var rRev = gRev.Play(new Decision { Containers = 3, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront });
Check("Revenue_PositiveWhenAccepted", rRev.Accepted == 0 || rRev.Revenue > rRev.Accepted * Balance.OffGradeDump);

// 7. Replay: Kiểm chứng toàn bộ GameStateSnapshot + mọi MonthReportSnapshot & từ chối mã lỗi
string code = g1.ReplayCode();
var re = ReplayCodec.Replay(code);
Check("Replay_FullStateMatch", SnapshotsEqual(g1.State, re.State) && g1.Rank() == re.Rank());
Check("Replay_AllMonthlyReportsMatch", ReportsEqual(g1.Reports, re.Reports));
Check("Replay_HashLength12Hex", Balance.RulesetHash.Length == 12);
CheckThrows<FormatException>("Replay_RejectEmpty", () => ReplayCodec.Replay(""));
CheckThrows<FormatException>("Replay_RejectWrongVersion", () => ReplayCodec.Replay(code.Replace(Balance.RulesetVersion, "v1.0")));
CheckThrows<FormatException>("Replay_RejectWrongHash", () => ReplayCodec.Replay(code.Replace(Balance.RulesetHash, "DEADBEEF1234")));
CheckThrows<FormatException>("Replay_RejectBadToken", () => ReplayCodec.Replay($"{Balance.RulesetVersion}|{Balance.RulesetHash}|SV|1|3ZF5D00"));

var gZero = new GameSession("001", "001");
gZero.Play(std);
var reZero = ReplayCodec.Replay(gZero.ReplayCode());
Check("Replay_PreservesLeadingZeroIdAndSeed", reZero.StudentId == "001" && reZero.Seed == "001");

// 8. Immutability: History, Reports, Calendar, Events.All không thể bị sửa từ ngoài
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

Console.WriteLine($"ALL {passed} TESTS PASSED!");
