using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Game.Core;
using Game.Sim;
using Game.Tools;

int offset = 0, count = 200;
string outDir = "out";
bool assertTargets = false;

var cliIc = CultureInfo.InvariantCulture;
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--offset" && i + 1 < args.Length) offset = int.Parse(args[++i], NumberStyles.Integer, cliIc);
    else if (args[i] == "--count" && i + 1 < args.Length) count = int.Parse(args[++i], NumberStyles.Integer, cliIc);
    else if (args[i] == "--out-dir" && i + 1 < args.Length) outDir = args[++i];
    else if (args[i] == "--assert-targets") assertTargets = true;
}
if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count), $"--count must be > 0 (got {count})");
if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset), $"--offset must be >= 0 (got {offset})");

Console.WriteLine($"Mua Vang Simulator — {Balance.RulesetVersion} | RulesetHash (SHA-256): {Balance.RulesetHash} | seeds={offset}..{offset + count - 1}");

var fixedRows = new List<SimRow>();
var uniqueEffective = new HashSet<string>();

foreach (int n in new[] { 3, 4, 5, 6, 7 })
foreach (float linked in new[] { 0f, .5f, 1f })
foreach (float road in new[] { 0f, 1f })
foreach (var test in new[] { TestTiming.AtFarm, TestTiming.AfterPacking })
foreach (var pay in new[] { Payment.Upfront, Payment.Consignment })
foreach (bool cold in new[] { false, true })
foreach (bool expand in new[] { false, true })
{
    var d = new Decision { Containers = n, LinkedShare = linked, RoadShare = road, Testing = test, Payment = pay, BuyColdStorage = cold, ExpandPlant = expand };
    int effN = Math.Min(n, expand ? (int)(Balance.ExpandedCapacity * Balance.MaxLoad) : (int)(Balance.BaseCapacity * Balance.MaxLoad));
    uniqueEffective.Add($"{effN}|{linked}|{road}|{test}|{pay}|{cold}|{expand}");
    string label = $"({n},{(int)Math.Round(linked * 10)},{(test == TestTiming.AtFarm ? 1 : 0)},{(int)Math.Round(road * 10)},{(pay == Payment.Upfront ? 1 : 0)},{(cold ? 1 : 0)},{(expand ? 1 : 0)})";

    fixedRows.Add(RunPolicy(label, offset, count, s =>
    {
        var decision = d.Clone();
        decision.Containers = Math.Min(decision.Containers, s.MaxContainers);
        return decision;
    }, replayLimit: 2));
}

Console.WriteLine($"Fixed Strategies: {fixedRows.Count} (unique effective after clamp: {uniqueEffective.Count}), win>=50%: {fixedRows.Count(r => r.Won * 2 >= count)}");

var extraRows = new List<SimRow>
{
    RunRandom("Random", offset, count, safe: false),
    RunRandom("RandomSafe", offset, count, safe: true),
    RunPolicy("AdaptiveOld", offset, count, s => Policies.ChooseAdaptiveOld(s), replayLimit: count),
    RunPolicy("Adaptive", offset, count, s => Policies.ChooseAdaptive(s), replayLimit: count),
    RunPolicy("noCold", offset, count, s => Policies.ChooseAdaptive(s, allowCold: false, allowExpand: true), replayLimit: count),
    RunPolicy("noExpand", offset, count, s => Policies.ChooseAdaptive(s, allowCold: true, allowExpand: false), replayLimit: count)
};

var bestFixed = fixedRows.OrderByDescending(r => r.Won).ThenByDescending(r => r.MedianProfit).First();
foreach (var r in fixedRows.OrderByDescending(x => x.Won).ThenByDescending(x => x.MedianProfit).Take(6).Concat(extraRows))
{
    Console.WriteLine($"  {r.Strategy,-24} | win {r.WinRate * 100,5:0.00}% [{r.WilsonLow * 100,5:0.00}-{r.WilsonHigh * 100,5:0.00}] | B {r.Bankrupt,4} | PHC {r.LicenseRevoked,4} | S {r.SRank,4} | med {r.MedianProfit:+0.000;-0.000;0.000}");
}

Directory.CreateDirectory(outDir);
string csvPath = Path.Combine(outDir, $"sim-{Balance.RulesetVersion}-{offset}-{count}.csv");
using (var sw = new StreamWriter(csvPath, false))
{
    var ic = CultureInfo.InvariantCulture;
    sw.WriteLine("strategy,won,total,win_rate,wilson_low,wilson_high,bankrupt,license_revoked,s_rank,median_profit");
    foreach (var r in fixedRows.Concat(extraRows))
        sw.WriteLine($"{r.Strategy},{r.Won},{r.Total},{r.WinRate.ToString("0.000000", ic)},{r.WilsonLow.ToString("0.000000", ic)},{r.WilsonHigh.ToString("0.000000", ic)},{r.Bankrupt},{r.LicenseRevoked},{r.SRank},{r.MedianProfit.ToString("0.000000", ic)}");
}
Console.WriteLine($"Saved CSV: {csvPath}");

// Tự tìm cặp seed đảo chiều thật trên v2.3.0 (không hardcode seed 21802/20878 từ v2.2-lab)
PrintReversalPair("ColdStorage", offset, count,
    s => Policies.ChooseAdaptive(s, allowCold: true, allowExpand: true),
    s => Policies.ChooseAdaptive(s, allowCold: false, allowExpand: true));
PrintReversalPair("ExpandPlant", offset, count,
    s => Policies.ChooseAdaptive(s, allowCold: true, allowExpand: true),
    s => Policies.ChooseAdaptive(s, allowCold: true, allowExpand: false));

if (assertTargets)
{
    var randRow = extraRows.First(r => r.Strategy == "Random");
    var adaptRow = extraRows.First(r => r.Strategy == "Adaptive");
    if (randRow.WinRate >= 0.15) throw new Exception($"TARGET_FAIL: Random win rate {randRow.WinRate:P2} >= 15%");
    if (bestFixed.WinRate < 0.35 || bestFixed.WinRate > 0.50) throw new Exception($"TARGET_FAIL: Best fixed win rate {bestFixed.WinRate:P2} outside [35%, 50%]");
    if (fixedRows.Any(r => r.WinRate >= 0.50)) throw new Exception("TARGET_FAIL: A fixed strategy reached >= 50%");
    if (adaptRow.WinRate < 0.70 || adaptRow.WinRate > 0.85) throw new Exception($"TARGET_FAIL: Adaptive win rate {adaptRow.WinRate:P2} outside [70%, 85%]");
    Console.WriteLine("BALANCE_TARGETS_PASS");
}

static SimRow RunPolicy(string name, int offset, int count, Func<GameStateSnapshot, Decision> choose, int replayLimit)
{
    int won = 0, bankrupt = 0, revoked = 0, sRank = 0;
    var profits = new List<double>(count);
    for (int i = 0; i < count; i++)
    {
        int seed = offset + i;
        var g = new GameSession("SIM", seed.ToString());
        while (g.State.Outcome == Outcome.Playing) g.Play(choose(g.State));
        if (g.State.Outcome == Outcome.Completed && g.State.Profit >= Balance.WinProfitThreshold) won++;
        if (g.State.Outcome == Outcome.Bankrupt) bankrupt++;
        if (g.State.Outcome == Outcome.LicenseRevoked) revoked++;
        if (g.Rank() == "S") sRank++;
        profits.Add(g.State.Profit);
        if (i < replayLimit) ReplayAssert.AssertReplayMatches(g, ReplayMode.Submission);
    }
    profits.Sort();
    var (lo, hi) = ReplayAssert.Wilson95(won, count);
    return new SimRow(name, won, count, (double)won / count, lo, hi, bankrupt, revoked, sRank, ReplayAssert.Median(profits));
}

static SimRow RunRandom(string name, int offset, int count, bool safe)
{
    int won = 0, bankrupt = 0, revoked = 0, sRank = 0;
    var profits = new List<double>(count);
    for (int i = 0; i < count; i++)
    {
        int seed = offset + i;
        var decideRng = new DeterministicRandom("DECIDE." + seed);
        var g = new GameSession("SIM", seed.ToString());
        while (g.State.Outcome == Outcome.Playing) g.Play(Policies.ChooseRandom(g.State, decideRng, safe));
        if (g.State.Outcome == Outcome.Completed && g.State.Profit >= Balance.WinProfitThreshold) won++;
        if (g.State.Outcome == Outcome.Bankrupt) bankrupt++;
        if (g.State.Outcome == Outcome.LicenseRevoked) revoked++;
        if (g.Rank() == "S") sRank++;
        profits.Add(g.State.Profit);
        ReplayAssert.AssertReplayMatches(g, ReplayMode.Submission);
    }
    profits.Sort();
    var (lo, hi) = ReplayAssert.Wilson95(won, count);
    return new SimRow(name, won, count, (double)won / count, lo, hi, bankrupt, revoked, sRank, ReplayAssert.Median(profits));
}

static void PrintReversalPair(string label, int offset, int count, Func<GameStateSnapshot, Decision> withInv, Func<GameStateSnapshot, Decision> withoutInv)
{
    int bestPosSeed = -1, bestNegSeed = -1;
    double bestPosDiff = double.NegativeInfinity, bestNegDiff = double.PositiveInfinity;
    for (int i = 0; i < count; i++)
    {
        int seed = offset + i;
        var gA = new GameSession("REV", seed.ToString());
        while (gA.State.Outcome == Outcome.Playing) gA.Play(withInv(gA.State));
        var gB = new GameSession("REV", seed.ToString());
        while (gB.State.Outcome == Outcome.Playing) gB.Play(withoutInv(gB.State));
        if (gA.State.Outcome != Outcome.Completed || gB.State.Outcome != Outcome.Completed) continue;
        double diff = gA.State.Profit - gB.State.Profit;
        if (diff > bestPosDiff) { bestPosDiff = diff; bestPosSeed = seed; }
        if (diff < bestNegDiff) { bestNegDiff = diff; bestNegSeed = seed; }
    }
    Console.WriteLine($"REVERSAL[{label}]: bestWith=seed {bestPosSeed} (delta {bestPosDiff:+0.000;-0.000;0.000}) | bestWithout=seed {bestNegSeed} (delta {bestNegDiff:+0.000;-0.000;0.000})");
}

sealed record SimRow(string Strategy, int Won, int Total, double WinRate, double WilsonLow, double WilsonHigh, int Bankrupt, int LicenseRevoked, int SRank, double MedianProfit);
