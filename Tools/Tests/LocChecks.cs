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
    static readonly Regex ExpandPriceViRegex = new Regex(@"\b1(?:\.00)?\s*tỷ\b", RegexOptions.Compiled);
    static readonly Regex ExpandPriceEnRegex = new Regex(@"\b1(?:\.00)?\s*B\b", RegexOptions.Compiled);
    static readonly Regex ExpandPriceZhRegex = new Regex(@"(?<![\d.])1(?:\.00)?\s*十亿越南盾（10亿）", RegexOptions.Compiled);
    // Cho phép "X亿" chỉ khi là chú thích quy đổi gắn liền với "十亿越南盾" (vd: （24亿）, / 50亿, （1 十亿 = 10亿越南盾）)
    static readonly Regex ZhBareYiRegex = new Regex(@"(?<!十)亿", RegexOptions.Compiled);
    static readonly Regex ZhAllowedYiAnnotationRegex = new Regex(
        @"（\s*\d+(?:\.\d+)?\s*亿(?:越南盾)?\s*）|（\s*1\s*十亿\s*=\s*10\s*亿(?:越南盾)?\s*）|(?<=十亿越南盾)\s*/\s*\d+(?:\.\d+)?\s*亿(?:越南盾)?",
        RegexOptions.Compiled);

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
        "mr_choice_fmt", "mr_market_fmt", "mr_unsettled_sold", "mr_review_badge",
        "end_diag_fmt", "end_stop_month_fmt", "end_lessons_title",
        "risk_confirm_title", "risk_confirm_detail", "btn_close_short", "card_step_fmt",
        "est_break_even_none", "ui_test_farm_short", "ui_test_pack_short", "ui_pay_now_short", "ui_pay_consign_short",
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
        byte[] raw = File.ReadAllBytes(locPath);
        var errors = new List<string>();
        if (raw.Length >= 3 && raw[0] == 0xEF && raw[1] == 0xBB && raw[2] == 0xBF)
            errors.Add("ENCODING_BOM: loc.txt must be UTF-8 without BOM");
        string content = Encoding.UTF8.GetString(raw);
        if (content.Contains("\r"))
            errors.Add("LINE_ENDING_CRLF: loc.txt must use LF only");
        if (!content.EndsWith("\n", StringComparison.Ordinal))
            errors.Add("MISSING_TRAILING_LF: loc.txt must end with LF newline");
        errors.AddRange(ValidateText(content, checkNumericAlignment));
        return errors;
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

        // Đối chiếu hằng số kinh tế chính v2.3.0 trên CẢ 3 CỘT VI / EN / ZH
        CheckAllCols(table, errors, "ev_desc_farmer_breach", "9%");
        CheckAllCols(table, errors, "ev_desc_rain_damage", "12");
        CheckAllCols(table, errors, "ev_desc_late_payment", "80%");
        CheckAllCols(table, errors, "cold", "2.40");
        CheckAllCols(table, errors, "test_farm", "0.04");
        CheckAllCols(table, errors, "test_pack", "0.015");
        CheckAllCols(table, errors, "debt_limit_fmt", "4.00");
        CheckAllCols(table, errors, "goal", "4.00");
        CheckAllCols(table, errors, "how_3", "4.00");
        CheckAllCols(table, errors, "est_warn_debt", "4.00");
        CheckAllCols(table, errors, "rank_S", "6.00");
        CheckAllCols(table, errors, "rank_S", "80");
        CheckAllCols(table, errors, "rank_A", "5.00");
        CheckAllCols(table, errors, "rank_B", "4.00");
        CheckAllCols(table, errors, "rank_C", "4.00");

        if (table.TryGetValue("expand", out var expRow))
        {
            if (!ExpandPriceViRegex.IsMatch(expRow[1]))
                errors.Add($"NUMERIC_DRIFT key=expand col=1 expected=1.00 tỷ got={expRow[1]}");
            if (!ExpandPriceEnRegex.IsMatch(expRow[2]))
                errors.Add($"NUMERIC_DRIFT key=expand col=2 expected=1.00 B got={expRow[2]}");
            if (!ExpandPriceZhRegex.IsMatch(expRow[3]))
                errors.Add($"NUMERIC_DRIFT key=expand col=3 expected=1.00 十亿越南盾 got={expRow[3]}");
        }

        // Thống nhất đơn vị tiền tệ ZH: luôn ghi 十亿越南盾; chỉ cho phép quy đổi X亿 trong chú thích chuẩn đi kèm 十亿
        foreach (var kv in table)
        {
            string zh = kv.Value[3];
            string stripped = zh.Contains("十亿") ? ZhAllowedYiAnnotationRegex.Replace(zh, "") : zh;
            if (ZhBareYiRegex.IsMatch(stripped))
                errors.Add($"UNIT_DRIFT_ZH key={kv.Key} bare='亿' without valid '十亿' conversion annotation got={zh}");
        }
        CheckContains(table, errors, "cold", 3, "24亿");
        CheckContains(table, errors, "goal", 3, "10亿");
        CheckContains(table, errors, "how_1", 3, "10亿");
        CheckContains(table, errors, "how_3", 3, "40亿");
        CheckContains(table, errors, "rank_S", 3, "60亿");
        CheckContains(table, errors, "rank_A", 3, "50亿");
        CheckContains(table, errors, "rank_B", 3, "40亿");
        CheckContains(table, errors, "rank_C", 3, "40亿");

        // Yêu cầu đơn vị tiền rõ ràng ở các khóa ZH quan trọng
        CheckContains(table, errors, "debt_limit_fmt", 3, "十亿越南盾");
        CheckContains(table, errors, "test_farm", 3, "十亿越南盾");
        CheckContains(table, errors, "test_pack", 3, "十亿越南盾");
        CheckContains(table, errors, "est_outflow", 3, "十亿越南盾");
        CheckContains(table, errors, "est_warn_debt", 3, "十亿越南盾");

        return errors;
    }

    static HashSet<string> ExtractPlaceholders(string s)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in PlaceholderRegex.Matches(s)) set.Add(m.Groups[1].Value);
        return set;
    }

    static void CheckAllCols(Dictionary<string, string[]> table, List<string> errors, string key, string expected)
    {
        for (int col = 1; col <= 3; col++)
            CheckContains(table, errors, key, col, expected);
    }

    static void CheckContains(Dictionary<string, string[]> table, List<string> errors, string key, int col, string expected)
    {
        if (table.TryGetValue(key, out var row) && !row[col].Contains(expected))
            errors.Add($"NUMERIC_DRIFT key={key} col={col} expected={expected} got={row[col]}");
    }
}
