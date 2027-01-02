using System;
using System.Collections.Generic;
using Game.Core;

namespace Game.Tools
{
    public static class ReplayAssert
    {
        const double Eps = 1e-9;

        public static void AssertFinite(GameStateSnapshot s, IReadOnlyList<MonthReportSnapshot> reports, string context)
        {
            CheckFinite(s.Cash, context + ".State.Cash");
            CheckFinite(s.Debt, context + ".State.Debt");
            CheckFinite(s.Receivables, context + ".State.Receivables");
            CheckFinite(s.Profit, context + ".State.Profit");

            for (int i = 0; i < reports.Count; i++)
            {
                var r = reports[i];
                string p = $"{context}.M{r.Month}";
                CheckFinite(r.DelayDaysExact, p + ".DelayDaysExact");
                CheckFinite(r.OpeningCash, p + ".OpeningCash");
                CheckFinite(r.PriorReceivablesCollected, p + ".PriorReceivablesCollected");
                CheckFinite(r.NewDebt, p + ".NewDebt");
                CheckFinite(r.PeakDebt, p + ".PeakDebt");
                CheckFinite(r.ExportSales, p + ".ExportSales");
                CheckFinite(r.SalvageRecovery, p + ".SalvageRecovery");
                CheckFinite(r.OffGradeRevenue, p + ".OffGradeRevenue");
                CheckFinite(r.Revenue, p + ".Revenue");
                CheckFinite(r.Costs, p + ".Costs");
                CheckFinite(r.Capex, p + ".Capex");
                CheckFinite(r.Interest, p + ".Interest");
                CheckFinite(r.Profit, p + ".Profit");
                CheckFinite(r.CollectedThisMonth, p + ".CollectedThisMonth");
                CheckFinite(r.Repaid, p + ".Repaid");
                CheckFinite(r.CashAfter, p + ".CashAfter");
                CheckFinite(r.DebtAfter, p + ".DebtAfter");
                CheckFinite(r.ReceivablesAfter, p + ".ReceivablesAfter");
                CheckFinite(r.TotalProfitAfter, p + ".TotalProfitAfter");
            }
        }

        public static void AssertSnapshotsEqual(GameStateSnapshot a, GameStateSnapshot b, string context)
        {
            if (a.Outcome != b.Outcome || a.Month != b.Month || a.Compliance != b.Compliance ||
                a.FarmerTrust != b.FarmerTrust || a.BuyerTrust != b.BuyerTrust || a.Quality != b.Quality ||
                a.Load != b.Load || a.Capacity != b.Capacity || a.MaxContainers != b.MaxContainers ||
                a.ExpandReadyMonth != b.ExpandReadyMonth || a.ColdStorageReadyMonth != b.ColdStorageReadyMonth ||
                a.IsColdStorageReady != b.IsColdStorageReady ||
                a.CanInvestColdStorage != b.CanInvestColdStorage || a.CanInvestExpandPlant != b.CanInvestExpandPlant ||
                !Close(a.Cash, b.Cash) || !Close(a.Debt, b.Debt) ||
                !Close(a.Receivables, b.Receivables) || !Close(a.Profit, b.Profit))
            {
                throw new Exception($"Replay mismatch GameState at {context}");
            }
        }

        public static void AssertReportsEqual(IReadOnlyList<MonthReportSnapshot> ra, IReadOnlyList<MonthReportSnapshot> rb, string context)
        {
            if (ra.Count != rb.Count)
                throw new Exception($"Replay mismatch report count ({ra.Count} vs {rb.Count}) at {context}");

            for (int i = 0; i < ra.Count; i++)
            {
                var x = ra[i];
                var y = rb[i];
                if (x.Month != y.Month || x.Accepted != y.Accepted || x.Rejected != y.Rejected ||
                    x.Destroyed != y.Destroyed || x.OffGrade != y.OffGrade || x.OffGradeKg != y.OffGradeKg ||
                    x.DelayDays != y.DelayDays || x.QualityAfter != y.QualityAfter ||
                    x.ComplianceAfter != y.ComplianceAfter || x.ForcedConsignment != y.ForcedConsignment ||
                    x.Unsettled != y.Unsettled || !string.Equals(x.EventKey, y.EventKey, StringComparison.Ordinal) ||
                    !Close(x.DelayDaysExact, y.DelayDaysExact) ||
                    !Close(x.OpeningCash, y.OpeningCash) ||
                    !Close(x.PriorReceivablesCollected, y.PriorReceivablesCollected) ||
                    !Close(x.NewDebt, y.NewDebt) ||
                    !Close(x.PeakDebt, y.PeakDebt) ||
                    !Close(x.ExportSales, y.ExportSales) ||
                    !Close(x.SalvageRecovery, y.SalvageRecovery) ||
                    !Close(x.OffGradeRevenue, y.OffGradeRevenue) ||
                    !Close(x.Revenue, y.Revenue) ||
                    !Close(x.Costs, y.Costs) ||
                    !Close(x.Capex, y.Capex) ||
                    !Close(x.Interest, y.Interest) ||
                    !Close(x.Profit, y.Profit) ||
                    !Close(x.CollectedThisMonth, y.CollectedThisMonth) ||
                    !Close(x.Repaid, y.Repaid) ||
                    !Close(x.CashAfter, y.CashAfter) ||
                    !Close(x.DebtAfter, y.DebtAfter) ||
                    !Close(x.ReceivablesAfter, y.ReceivablesAfter) ||
                    !Close(x.TotalProfitAfter, y.TotalProfitAfter))
                {
                    throw new Exception($"Replay mismatch MonthReport M{x.Month} at {context}");
                }
            }
        }

        public static void AssertReplayMatches(GameSession orig, ReplayMode mode = ReplayMode.Draft)
        {
            AssertFinite(orig.State, orig.Reports, $"orig(seed={orig.Seed})");
            string code = orig.ReplayCode();
            var re = ReplayCodec.Replay(code, mode);
            AssertFinite(re.State, re.Reports, $"re(seed={orig.Seed})");
            if (!string.Equals(orig.StudentId, re.StudentId, StringComparison.Ordinal) ||
                !string.Equals(orig.Seed, re.Seed, StringComparison.Ordinal))
                throw new Exception($"Replay mismatch token metadata at seed {orig.Seed}");
            AssertSnapshotsEqual(orig.State, re.State, $"seed={orig.Seed}");
            if (orig.Rank() != re.Rank())
                throw new Exception($"Replay mismatch Rank ({orig.Rank()} vs {re.Rank()}) at seed {orig.Seed}");
            AssertReportsEqual(orig.Reports, re.Reports, $"seed={orig.Seed}");
        }

        public static void AssertPrefixMatches(GameSession orig)
        {
            var hist = orig.GetHistoryCopy();
            var prefix = new List<Decision>(hist.Count);
            for (int k = 0; k < hist.Count; k++)
            {
                prefix.Add(hist[k]);
                string code = ReplayCodec.Encode(orig.StudentId, orig.Seed, prefix);
                var re = ReplayCodec.Replay(code, ReplayMode.Draft);
                var expected = new List<MonthReportSnapshot>(k + 1);
                for (int i = 0; i <= k; i++) expected.Add(orig.Reports[i]);
                AssertReportsEqual(expected, re.Reports, $"prefix({k + 1}) seed={orig.Seed}");
            }
        }

        public static double Median(IList<double> sorted)
        {
            if (sorted == null || sorted.Count == 0) throw new ArgumentException("Empty list");
            int mid = sorted.Count / 2;
            return (sorted.Count % 2 == 1) ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) * 0.5;
        }

        public static (double low, double high) Wilson95(int wins, int total)
        {
            if (total <= 0) return (0.0, 0.0);
            const double z = 1.959963984540054;
            double p = (double)wins / total;
            double z2 = z * z;
            double denom = 1.0 + z2 / total;
            double center = (p + z2 / (2.0 * total)) / denom;
            double margin = (z / denom) * Math.Sqrt((p * (1.0 - p) + z2 / (4.0 * total)) / total);
            return (Math.Max(0.0, center - margin), Math.Min(1.0, center + margin));
        }

        static bool Close(double a, double b) => Math.Abs(a - b) <= Eps;

        static void CheckFinite(double v, string field)
        {
            if (double.IsNaN(v) || double.IsInfinity(v))
                throw new Exception($"Non-finite number detected in {field}: {v}");
        }
    }
}
