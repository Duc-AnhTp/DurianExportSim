using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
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
            var res = Game.UI.ReplayLabel.Verify(code, expectedId, expectedSeed, out var label);
            PrintResult($"SINGLE | Mode={label}", res);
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
            bool headerChecked = false;
            var lines = File.ReadAllLines(args[1], Encoding.UTF8);
            for (int i = 0; i < lines.Length; i++)
            {
                var line = (i == 0 ? lines[i].TrimStart('\uFEFF') : lines[i]).Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var cols = ParseCsvRow(line);
                if (cols == null || cols.Count != 3)
                {
                    invalid++;
                    Console.WriteLine($"INVALID | line={i + 1} | BAD_CSV_ROW");
                    continue;
                }
                if (!headerChecked)
                {
                    headerChecked = true;
                    if (string.Equals(cols[0].Trim(), "student_id", StringComparison.OrdinalIgnoreCase)) continue;
                }
                var res = Game.UI.ReplayLabel.Verify(cols[2].Trim(), cols[0].Trim(), cols[1].Trim(), out var label);
                PrintResult($"line={i + 1} | Mode={label}", res);
                if (res.IsValid) valid++; else invalid++;
            }
            Console.WriteLine($"BATCH_SUMMARY: valid={valid} invalid={invalid}");
            return invalid == 0 ? 0 : 1;
        }

        return -1;
    }

    public static List<string> ParseCsvRow(string line)
    {
        var cols = new List<string>();
        int i = 0;
        while (true)
        {
            while (i < line.Length && (line[i] == ' ' || line[i] == '\t')) i++;
            var sb = new StringBuilder();
            if (i < line.Length && line[i] == '"')
            {
                i++;
                bool closed = false;
                while (i < line.Length)
                {
                    char c = line[i++];
                    if (c == '"')
                    {
                        if (i < line.Length && line[i] == '"') { sb.Append('"'); i++; }
                        else { closed = true; break; }
                    }
                    else sb.Append(c);
                }
                if (!closed) return null;
                while (i < line.Length && (line[i] == ' ' || line[i] == '\t')) i++;
                if (i < line.Length && line[i] != ',') return null;
            }
            else
            {
                while (i < line.Length && line[i] != ',')
                {
                    if (line[i] == '"') return null;
                    sb.Append(line[i++]);
                }
            }
            cols.Add(sb.ToString());
            if (i >= line.Length) break;
            i++; // consume ','
        }
        return cols;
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
        var ic = CultureInfo.InvariantCulture;
        var s = res.Session.State;
        double peak = 0;
        bool lastUnsettled = false;
        for (int i = 0; i < res.Session.Reports.Count; i++)
        {
            var r = res.Session.Reports[i];
            if (r.PeakDebt > peak) peak = r.PeakDebt;
            if (i == res.Session.Reports.Count - 1) lastUnsettled = r.Unsettled;
        }

        Console.WriteLine(string.Format(ic,
            "VALID | {0} | ID={1} | Seed={2} | Outcome={3} | Rank={4} | Months={5} | Profit={6:0.0000} | Cash={7:0.0000} | Rec={8:0.0000} | Debt={9:0.0000} | PeakDebt={10:0.0000} | PHC={11} | Unsettled={12}",
            label, res.Session.StudentId, res.Session.Seed, s.Outcome, res.Session.Rank(),
            res.Session.Reports.Count, s.Profit, s.Cash, s.Receivables, s.Debt, peak, s.Compliance, lastUnsettled));
    }
}
