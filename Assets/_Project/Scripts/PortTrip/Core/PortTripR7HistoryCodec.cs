using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Game.PortTrip.Core
{
    /// <summary>
    /// Pure C# JSON serializer/deserializer for r7 anonymous ERP session history.
    /// Zero external dependencies and zero PII fields.
    /// </summary>
    public static class PortTripR7HistoryCodec
    {
        public static string Serialize(IReadOnlyList<R7SessionRecord> records)
        {
            var sb = new StringBuilder();
            sb.Append("{\"version\":7,\"records\":[");
            int count = records != null ? records.Count : 0;
            for (int i = 0; i < count; i++)
            {
                var r = records[i];
                if (i > 0) sb.Append(',');
                sb.Append('{');
                AppendStr(sb, "sessionCode", r.SessionCode); sb.Append(',');
                AppendStr(sb, "savedAtIso", r.SavedAtIso); sb.Append(',');
                AppendStr(sb, "preset", r.Preset); sb.Append(',');
                AppendStr(sb, "buyer", r.Buyer); sb.Append(',');
                AppendStr(sb, "grade", r.Grade); sb.Append(',');
                AppendStr(sb, "incoterm", r.Incoterm); sb.Append(',');
                AppendStr(sb, "payTerm", r.PayTerm); sb.Append(',');
                AppendInt(sb, "paymentDays", r.PaymentDays); sb.Append(',');
                AppendBool(sb, "usedCoFta", r.UsedCoFta); sb.Append(',');
                AppendBool(sb, "usedAutoDrive", r.UsedAutoDrive); sb.Append(',');
                AppendBool(sb, "drivingLate", r.DrivingLate); sb.Append(',');
                AppendNum(sb, "elapsedSeconds", r.ElapsedSeconds); sb.Append(',');
                AppendNum(sb, "deadlineSeconds", r.DeadlineSeconds); sb.Append(',');
                AppendInt(sb, "grossRevenue", r.GrossRevenue); sb.Append(',');
                AppendInt(sb, "netProfit", r.NetProfit); sb.Append(',');
                AppendStr(sb, "rank", r.Rank); sb.Append(',');
                AppendStr(sb, "lang", r.Lang == "EN" ? "EN" : "ZH");
                sb.Append('}');
            }
            sb.Append("]}");
            return sb.ToString();
        }

        public static List<R7SessionRecord> Deserialize(string json)
        {
            var result = new List<R7SessionRecord>();
            if (string.IsNullOrWhiteSpace(json)) return result;
            try
            {
                int arrStart = json.IndexOf('[');
                int arrEnd = json.LastIndexOf(']');
                if (arrStart < 0 || arrEnd <= arrStart) return result;
                int idx = arrStart + 1;
                while (idx < arrEnd)
                {
                    int objStart = json.IndexOf('{', idx);
                    if (objStart < 0 || objStart >= arrEnd) break;
                    int objEnd = json.IndexOf('}', objStart);
                    if (objEnd < 0 || objEnd > arrEnd) break;
                    var rec = ParseRecord(json.Substring(objStart + 1, objEnd - objStart - 1));
                    if (rec != null && !string.IsNullOrWhiteSpace(rec.SessionCode))
                        result.Add(rec);
                    idx = objEnd + 1;
                }
            }
            catch { return new List<R7SessionRecord>(); }
            return result;
        }

        static R7SessionRecord ParseRecord(string body)
        {
            var rec = new R7SessionRecord();
            bool inStr = false, esc = false;
            int start = 0;
            var pairs = new List<string>();
            for (int i = 0; i < body.Length; i++)
            {
                char c = body[i];
                if (esc) { esc = false; continue; }
                if (c == '\\' && inStr) { esc = true; continue; }
                if (c == '"') { inStr = !inStr; continue; }
                if (c == ',' && !inStr) { pairs.Add(body.Substring(start, i - start)); start = i + 1; }
            }
            if (start < body.Length) pairs.Add(body.Substring(start));

            foreach (var p in pairs)
            {
                int colon = p.IndexOf(':');
                if (colon <= 0) continue;
                string k = Unquote(p.Substring(0, colon).Trim());
                string v = p.Substring(colon + 1).Trim();
                switch (k)
                {
                    case "sessionCode": rec.SessionCode = Unquote(v); break;
                    case "savedAtIso": rec.SavedAtIso = Unquote(v); break;
                    case "preset": rec.Preset = Unquote(v); break;
                    case "buyer": rec.Buyer = Unquote(v); break;
                    case "grade": rec.Grade = Unquote(v); break;
                    case "incoterm": rec.Incoterm = Unquote(v); break;
                    case "payTerm": rec.PayTerm = Unquote(v); break;
                    case "paymentDays": rec.PaymentDays = ParseInt(v, 30); break;
                    case "usedCoFta": rec.UsedCoFta = string.Equals(v, "true", StringComparison.OrdinalIgnoreCase); break;
                    case "usedAutoDrive": rec.UsedAutoDrive = string.Equals(v, "true", StringComparison.OrdinalIgnoreCase); break;
                    case "drivingLate": rec.DrivingLate = string.Equals(v, "true", StringComparison.OrdinalIgnoreCase); break;
                    case "elapsedSeconds": rec.ElapsedSeconds = ParseDouble(v); break;
                    case "deadlineSeconds": rec.DeadlineSeconds = ParseDouble(v, R7Constants.BaseSlaSeconds); break;
                    case "grossRevenue": rec.GrossRevenue = ParseInt(v); break;
                    case "netProfit": rec.NetProfit = ParseInt(v); break;
                    case "rank": rec.Rank = Unquote(v); break;
                    case "lang": rec.Lang = Unquote(v) == "EN" ? "EN" : "ZH"; break;
                }
            }
            return rec;
        }

        static string Unquote(string s) => (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"') ? s.Substring(1, s.Length - 2).Replace("\\\"", "\"").Replace("\\\\", "\\") : s;
        static int ParseInt(string s, int fb = 0) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fb;
        static double ParseDouble(string s, double fb = 0.0) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fb;
        static void AppendStr(StringBuilder sb, string k, string v) => sb.Append('"').Append(k).Append("\":\"").Append((v ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"');
        static void AppendInt(StringBuilder sb, string k, int v) => sb.Append('"').Append(k).Append("\":").Append(v.ToString(CultureInfo.InvariantCulture));
        static void AppendNum(StringBuilder sb, string k, double v) => sb.Append('"').Append(k).Append("\":").Append(v.ToString("0.###", CultureInfo.InvariantCulture));
        static void AppendBool(StringBuilder sb, string k, bool v) => sb.Append('"').Append(k).Append("\":").Append(v ? "true" : "false");
    }
}
