using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core;

static void AssertReplayMatches(GameSession orig)
{
    var re = ReplayCodec.Replay(orig.ReplayCode());
    var a = orig.State;
    var b = re.State;

    if (a.Outcome != b.Outcome || a.Month != b.Month || a.Compliance != b.Compliance ||
        a.FarmerTrust != b.FarmerTrust || a.BuyerTrust != b.BuyerTrust || a.Quality != b.Quality ||
        a.Load != b.Load || a.Capacity != b.Capacity || a.MaxContainers != b.MaxContainers ||
        a.ExpandReadyMonth != b.ExpandReadyMonth || a.ColdStorageReadyMonth != b.ColdStorageReadyMonth ||
        a.IsColdStorageReady != b.IsColdStorageReady ||
        a.CanInvestColdStorage != b.CanInvestColdStorage || a.CanInvestExpandPlant != b.CanInvestExpandPlant ||
        Math.Abs(a.Cash - b.Cash) > 1e-9 || Math.Abs(a.Debt - b.Debt) > 1e-9 ||
        Math.Abs(a.Receivables - b.Receivables) > 1e-9 || Math.Abs(a.Profit - b.Profit) > 1e-9 ||
        orig.Rank() != re.Rank())
    {
        throw new Exception($"Replay lệch GameState ở seed {orig.Seed}");
    }

    var ra = orig.Reports;
    var rb = re.Reports;
    if (ra.Count != rb.Count) throw new Exception($"Replay lệch số lượng báo cáo tháng ở seed {orig.Seed}");
    for (int i = 0; i < ra.Count; i++)
    {
        var x = ra[i];
        var y = rb[i];
        if (x.Month != y.Month || x.Accepted != y.Accepted || x.Rejected != y.Rejected ||
            x.Destroyed != y.Destroyed || x.OffGrade != y.OffGrade || x.DelayDays != y.DelayDays ||
            x.QualityAfter != y.QualityAfter || x.ComplianceAfter != y.ComplianceAfter ||
            x.ForcedConsignment != y.ForcedConsignment || x.EventKey != y.EventKey ||
            Math.Abs(x.Revenue - y.Revenue) > 1e-9 || Math.Abs(x.Costs - y.Costs) > 1e-9 ||
            Math.Abs(x.Capex - y.Capex) > 1e-9 || Math.Abs(x.Interest - y.Interest) > 1e-9 ||
            Math.Abs(x.Profit - y.Profit) > 1e-9 || Math.Abs(x.CashAfter - y.CashAfter) > 1e-9 ||
            Math.Abs(x.DebtAfter - y.DebtAfter) > 1e-9 || Math.Abs(x.ReceivablesAfter - y.ReceivablesAfter) > 1e-9)
        {
            throw new Exception($"Replay lệch MonthReport tháng {x.Month} ở seed {orig.Seed}");
        }
    }
}

Console.WriteLine($"Mua Vang Simulator — {Balance.RulesetVersion} | RulesetHash (SHA-256): {Balance.RulesetHash}");

var rows = new List<(string name, double win, double sRank, double bust, double med)>();
foreach (int n in new[] { 3, 4, 5, 6, 7 })
foreach (float linked in new[] { 0f, .5f, 1f })
foreach (float road in new[] { 0f, 1f })
foreach (var test in new[] { TestTiming.AtFarm, TestTiming.AfterPacking })
foreach (var pay in new[] { Payment.Upfront, Payment.Consignment })
foreach (bool cold in new[] { false, true })
foreach (bool expand in new[] { false, true })
{
    var d = new Decision { Containers = n, LinkedShare = linked, RoadShare = road, Testing = test, Payment = pay, BuyColdStorage = cold, ExpandPlant = expand };
    int win = 0, bust = 0, sRank = 0;
    var profits = new List<double>();
    for (int seed = 0; seed < 200; seed++)
    {
        var g = new GameSession("SIM", seed.ToString());
        while (g.State.Outcome == Outcome.Playing) g.Play(d);
        if (g.State.Outcome == Outcome.Completed && g.State.Profit >= 4) win++;
        if (g.Rank() == "S") sRank++;
        if (g.State.Outcome != Outcome.Completed) bust++;
        profits.Add(g.State.Profit);
        if (seed < 10) AssertReplayMatches(g);
    }
    profits.Sort();
    rows.Add(($"n={n} linked={linked} {(road == 1 ? "road" : "sea")} {test} {pay} cold={(cold ? 1 : 0)} exp={(expand ? 1 : 0)}", win / 2.0, sRank / 2.0, bust / 2.0, profits[100]));
}

Console.WriteLine($"Fixed Strategies: {rows.Count}, win>=50%: {rows.Count(r => r.win >= 50)}");
foreach (var r in rows.OrderByDescending(r => r.win).ThenByDescending(r => r.med).Take(6))
    Console.WriteLine($"  {r.name} | win {r.win:0.0}% | S {r.sRank:0.0}% | bust {r.bust:0.0}% | med {r.med:+0.00;-0.00;0.00}");

int aWin = 0, aS = 0, aBust = 0;
var aProfits = new List<double>();
for (int seed = 0; seed < 200; seed++)
{
    var g = new GameSession("ADAPT", seed.ToString());
    while (g.State.Outcome == Outcome.Playing)
    {
        var s = g.State;
        var m = Balance.Calendar[s.Month - 1];
        bool atFarm = m.Risk >= 0.16;
        g.Play(new Decision
        {
            Containers = m.Buy <= 1.5 ? s.Capacity : Math.Min(s.Capacity, 3),
            LinkedShare = 1f,
            RoadShare = (m.BorderDays >= 4 || atFarm) ? 0f : 1f,
            Testing = atFarm ? TestTiming.AtFarm : TestTiming.AfterPacking,
            Payment = (s.Cash + s.Receivables < 3.5) ? Payment.Upfront : Payment.Consignment,
            BuyColdStorage = s.Month == 3 && s.CanInvestColdStorage,
            ExpandPlant = s.Month == 4 && s.CanInvestExpandPlant && (s.Cash + s.Receivables >= 4.0)
        });
    }
    if (g.State.Outcome == Outcome.Completed && g.State.Profit >= 4) aWin++;
    if (g.Rank() == "S") aS++;
    if (g.State.Outcome != Outcome.Completed) aBust++;
    aProfits.Add(g.State.Profit);
    if (seed < 20) AssertReplayMatches(g);
}
aProfits.Sort();
Console.WriteLine($"Adaptive Strategy (200 seeds): win {aWin / 2.0:0.0}% | S {aS / 2.0:0.0}% | bust {aBust / 2.0:0.0}% | med {aProfits[100]:+0.00;-0.00;0.00}");
