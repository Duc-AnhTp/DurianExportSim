using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Game.Core;

public static class LocChecks
{
    static readonly Regex PlaceholderRegex = new Regex(@"\{(\d+)(?::[^}]*)?\}", RegexOptions.Compiled);
    static readonly Regex ExpandPriceViRegex = new Regex(@"\b1\s*tỷ\b", RegexOptions.Compiled);
    static readonly Regex ExpandPriceEnRegex = new Regex(@"\b1\s*B\b", RegexOptions.Compiled);

    static readonly string[] RequiredStaticKeys =
    {
        "how_1", "how_2", "how_3", "how_4", "goal", "practice", "graded", "help",
        "skip", "next", "back", "confirm", "cancel", "selected", "id_invalid", "seed_invalid",
        "confirm_risk", "unsettled", "delay_empty_dash", "break_even_lots", "quality_est",
        "legacy_code_notice", "version_mismatch", "copy_manual",
        "replay_mode_draft", "replay_mode_submit",
        "input_error_empty", "input_error_too_long", "input_error_invalid_char",
        "history_ok_short", "history_pnl_short", "seed_badge_label",
        "border_est_detail", "ledger_cost_detail",
        "predict_t1", "predict_t5", "predict_t12", "btn_review_short",
        "rank_S", "rank_A", "rank_B", "rank_C", "rank_F",
        "lesson_cash", "lesson_source", "lesson_test", "lesson_route", "lesson_pay",
        "lesson_cold", "lesson_expand", "lesson_phc", "lesson_next"
    };

    public static string ResolveRepoFile(string relativePath)
    {
        string[] roots = { Environment.CurrentDirectory, AppContext.BaseDirectory };
        for (int r = 0; r < roots.Length; r++)
        {
            var dir = new DirectoryInfo(roots[r]);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, relativePath);
                if (File.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
        }
        return relativePath;
    }

    public static IReadOnlyList<string> ValidateFile(string locPath, bool checkNumericAlignment = true)
    {
        if (!File.Exists(locPath))
            return new[] { "FILE_MISSING: " + locPath };
        string content = File.ReadAllText(locPath, Encoding.UTF8);
        return ValidateText(content, checkNumericAlignment);
    }

    public static IReadOnlyList<string> ValidateText(string content, bool checkNumericAlignment = true)
    {
        var errors = new List<string>();
        if (string.IsNullOrEmpty(content))
        {
            errors.Add("EMPTY_FILE");
            return errors;
        }

        string text = content.TrimStart('\uFEFF').Replace("\r\n", "\n");
        var lines = text.Split('\n');
        var table = new Dictionary<string, string[]>(StringComparer.Ordinal);

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;

            var cols = line.Split('|');
            if (cols.Length != 4)
            {
                errors.Add($"COL_COUNT line={i + 1} count={cols.Length} raw={line}");
                continue;
            }
            string key = cols[0].Trim();
            if (key.Length == 0)
            {
                errors.Add($"EMPTY_KEY line={i + 1}");
                continue;
            }
            if (table.ContainsKey(key))
            {
                errors.Add($"DUPLICATE_KEY line={i + 1} key={key}");
                continue;
            }
            for (int c = 1; c < 4; c++)
            {
                if (string.IsNullOrWhiteSpace(cols[c]))
                    errors.Add($"EMPTY_CELL line={i + 1} key={key} col={c}");
            }

            var pVi = ExtractPlaceholders(cols[1]);
            var pEn = ExtractPlaceholders(cols[2]);
            var pZh = ExtractPlaceholders(cols[3]);
            if (!pVi.SetEquals(pEn) || !pVi.SetEquals(pZh))
                errors.Add($"PLACEHOLDER_MISMATCH line={i + 1} key={key}");

            table[key] = cols;
        }

        if (!checkNumericAlignment) return errors;

        for (int m = 1; m <= Balance.Months; m++)
            if (!table.ContainsKey("news_m" + m)) errors.Add($"MISSING_KEY news_m{m}");

        for (int i = 0; i < Events.All.Count; i++)
        {
            string k = Events.All[i].Key;
            if (!table.ContainsKey(k)) errors.Add($"MISSING_KEY {k}");
            if (!table.ContainsKey("ev_desc_" + k)) errors.Add($"MISSING_KEY ev_desc_{k}");
        }

        foreach (var o in new[] { nameof(Outcome.Completed), nameof(Outcome.Bankrupt), nameof(Outcome.LicenseRevoked) })
            if (!table.ContainsKey(o)) errors.Add($"MISSING_KEY {o}");

        foreach (var k in RequiredStaticKeys)
            if (!table.ContainsKey(k)) errors.Add($"MISSING_KEY {k}");

        // Đối chiếu hằng số kinh tế chính v2.3.0 trong nội dung dịch (regex chặt)
        CheckContains(table, errors, "ev_desc_farmer_breach", 1, "9%");
        CheckContains(table, errors, "ev_desc_rain_damage", 1, "12");
        CheckContains(table, errors, "ev_desc_late_payment", 1, "80%");
        CheckContains(table, errors, "cold", 1, "2,40");
        if (table.TryGetValue("expand", out var expRow))
        {
            if (!ExpandPriceViRegex.IsMatch(expRow[1]))
                errors.Add($"NUMERIC_DRIFT key=expand col=1 expected=1 tỷ got={expRow[1]}");
            if (!ExpandPriceEnRegex.IsMatch(expRow[2]))
                errors.Add($"NUMERIC_DRIFT key=expand col=2 expected=1 B got={expRow[2]}");
            if (!expRow[3].Contains("10亿"))
                errors.Add($"NUMERIC_DRIFT key=expand col=3 expected=10亿 got={expRow[3]}");
        }

        return errors;
    }

    static HashSet<string> ExtractPlaceholders(string s)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in PlaceholderRegex.Matches(s)) set.Add(m.Groups[1].Value);
        return set;
    }

    static void CheckContains(Dictionary<string, string[]> table, List<string> errors, string key, int col, string expected)
    {
        if (table.TryGetValue(key, out var row) && !row[col].Contains(expected))
            errors.Add($"NUMERIC_DRIFT key={key} expected={expected} got={row[col]}");
    }
}
