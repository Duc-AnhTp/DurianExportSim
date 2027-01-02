#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Game.Core;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    // Kiểm chéo 10 fixture chuẩn giữa .NET 8 và Unity Editor Mono với dung sai chặt <= 1e-9
    public static class FixtureVerifier
    {
        const double Eps = 1e-9;

        [MenuItem("Tools/Mua Vang/Verify 10 Canonical Replay Fixtures")]
        public static void RunMenu() => VerifyOrThrow();

        public static void RunCli()
        {
            try
            {
                VerifyOrThrow();
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError(ex.Message);
                EditorApplication.Exit(1);
            }
        }

        public static void VerifyOrThrow()
        {
            string repoRoot = Directory.GetParent(Application.dataPath).FullName;
            string path = Path.Combine(repoRoot, "Tools/Tests/Fixtures/replays.txt");
            if (!File.Exists(path))
                throw new FileNotFoundException($"FIXTURE_VERIFY_FAIL: Missing {path}");

            var ic = CultureInfo.InvariantCulture;
            int count = 0;
            foreach (var raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var parts = line.Split('|');
                if (parts.Length != 13)
                    throw new FormatException($"FIXTURE_VERIFY_FAIL: Bad row (expected 13 fields): {line}");

                string code = string.Join("|", parts.Skip(1).Take(5));
                var res = ReplayCodec.VerifySubmission(code);
                if (!res.IsValid)
                    throw new InvalidOperationException($"FIXTURE_VERIFY_FAIL: {parts[0]} invalid ({res.ErrorCode}: {res.Message})");

                var s = res.Session.State;
                if (s.Outcome.ToString() != parts[6] ||
                    res.Session.Rank() != parts[7] ||
                    Math.Abs(s.Profit - double.Parse(parts[8], ic)) > Eps ||
                    Math.Abs(s.Cash - double.Parse(parts[9], ic)) > Eps ||
                    Math.Abs(s.Debt - double.Parse(parts[10], ic)) > Eps ||
                    Math.Abs(s.Receivables - double.Parse(parts[11], ic)) > Eps ||
                    s.Compliance != int.Parse(parts[12], ic))
                {
                    throw new InvalidOperationException($"FIXTURE_VERIFY_FAIL: {parts[0]} state mismatch beyond {Eps}");
                }
                var reps = res.Session.Reports;
                for (int i = 0; i < reps.Count; i++)
                {
                    var r = reps[i];
                    var b = r.Breakdown;
                    if (b == null)
                        throw new InvalidOperationException($"FIXTURE_VERIFY_FAIL: {parts[0]} M{r.Month} missing Breakdown");
                    double costSum = b.GoodsCost + b.TestCost + b.TransportCost + b.FixedCost + r.Interest;
                    if (Math.Abs(costSum - r.Costs) > Eps)
                        throw new InvalidOperationException($"FIXTURE_VERIFY_FAIL: {parts[0]} M{r.Month} Breakdown cost sum mismatch ({costSum} vs {r.Costs})");
                    if (b.ComplianceBefore + b.ComplianceDelta != r.ComplianceAfter)
                        throw new InvalidOperationException($"FIXTURE_VERIFY_FAIL: {parts[0]} M{r.Month} ComplianceDelta mismatch");
                }
                count++;
            }

            if (count != 10)
                throw new InvalidOperationException($"FIXTURE_VERIFY_FAIL: Expected 10 fixtures, got {count}");

            Debug.Log($"FIXTURE_VERIFY_PASS: 10/10 | Hash={Balance.RulesetHash}");
        }
    }
}
#endif
