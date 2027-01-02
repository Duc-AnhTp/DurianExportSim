using System;
using System.IO;
using Game.Core;

public static class TeacherVerifyCli
{
    public static int RunIfRequested(string[] args)
    {
        if (args == null || args.Length == 0) return -1;

        string mode = args[0];
        if (string.Equals(mode, "--verify-code", StringComparison.Ordinal))
        {
            if (args.Length < 2)
            {
                Console.Error.WriteLine("Usage: --verify-code <CODE> [--id <MSSV>] [--seed <SEED>]");
                return 2;
            }
            string code = args[1];
            string expectedId = GetOpt(args, "--id");
            string expectedSeed = GetOpt(args, "--seed");
            var res = ReplayCodec.VerifySubmission(code, expectedId, expectedSeed);
            PrintResult("SINGLE", res);
            return res.IsValid ? 0 : 1;
        }

        if (string.Equals(mode, "--verify-batch", StringComparison.Ordinal))
        {
            if (args.Length < 2 || !File.Exists(args[1]))
            {
                Console.Error.WriteLine("Usage: --verify-batch <CSV_PATH> (header: student_id,seed,replay_code)");
                return 2;
            }
            int valid = 0, invalid = 0;
            var lines = File.ReadAllLines(args[1]);
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith("student_id,", StringComparison.OrdinalIgnoreCase)) continue;
                var cols = line.Split(',');
                if (cols.Length < 3)
                {
                    invalid++;
                    Console.WriteLine($"INVALID | line={i + 1} | BAD_CSV_ROW");
                    continue;
                }
                var res = ReplayCodec.VerifySubmission(cols[2].Trim(), cols[0].Trim(), cols[1].Trim());
                PrintResult($"line={i + 1}", res);
                if (res.IsValid) valid++; else invalid++;
            }
            Console.WriteLine($"BATCH_SUMMARY: valid={valid} invalid={invalid}");
            return invalid == 0 ? 0 : 1;
        }

        return -1;
    }

    static string GetOpt(string[] args, string flag)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (string.Equals(args[i], flag, StringComparison.Ordinal))
                return args[i + 1];
        return null;
    }

    static void PrintResult(string label, ReplayVerificationResult res)
    {
        if (!res.IsValid)
        {
            Console.WriteLine($"INVALID | {label} | Code={res.ErrorCode} | Version={res.DetectedVersion ?? "?"} | {res.Message}");
            return;
        }
        var s = res.Session.State;
        double peak = 0;
        for (int i = 0; i < res.Session.Reports.Count; i++)
            if (res.Session.Reports[i].PeakDebt > peak) peak = res.Session.Reports[i].PeakDebt;

        Console.WriteLine($"VALID | {label} | ID={res.Session.StudentId} | Seed={res.Session.Seed} | Outcome={s.Outcome} | Rank={res.Session.Rank()} | Months={res.Session.Reports.Count} | Profit={s.Profit:0.0000} | Cash={s.Cash:0.0000} | Rec={s.Receivables:0.0000} | Debt={s.Debt:0.0000} | PeakDebt={peak:0.0000} | PHC={s.Compliance}");
    }
}
