using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Game.PortTrip.Core
{
    /// <summary>
    /// Lưu/đọc JSON thuần C# (không phụ thuộc UnityEngine/JsonUtility/Newtonsoft),
    /// an toàn trước file hỏng và giới hạn số bản ghi.
    /// </summary>
    public static class PortTripHistoryCodec
    {
        public static string Serialize(IReadOnlyList<TripSessionRecord> records)
        {
            var sb = new StringBuilder();
            sb.Append("{\"version\":1,\"records\":[");
            int count = records != null ? records.Count : 0;
            for (int i = 0; i < count; i++)
            {
                var r = records[i];
                if (i > 0) sb.Append(',');
                sb.Append('{');
                AppendStr(sb, "sessionCode", r.SessionCode); sb.Append(',');
                AppendStr(sb, "savedAtIso", r.SavedAtIso); sb.Append(',');
                AppendStr(sb, "contract", r.Contract); sb.Append(',');
                AppendStr(sb, "paymentScenario", r.PaymentScenario); sb.Append(',');
                AppendBool(sb, "drivingLate", r.DrivingLate); sb.Append(',');
                AppendNum(sb, "elapsedSeconds", r.ElapsedSeconds); sb.Append(',');
                AppendNum(sb, "deadlineSeconds", r.DeadlineSeconds); sb.Append(',');
                AppendInt(sb, "collisionCount", r.CollisionCount); sb.Append(',');
                AppendInt(sb, "wrongStationCount", r.WrongStationCount); sb.Append(',');
                AppendNum(sb, "collisionTimeLostSeconds", r.CollisionTimeLostSeconds); sb.Append(',');
                AppendInt(sb, "cashAtDelivery", r.CashAtDelivery); sb.Append(',');
                AppendInt(sb, "receivableAtDelivery", r.ReceivableAtDelivery); sb.Append(',');
                AppendInt(sb, "capitalFee", r.CapitalFee); sb.Append(',');
                AppendInt(sb, "drivingLatePenalty", r.DrivingLatePenalty); sb.Append(',');
                AppendInt(sb, "expressFee", r.ExpressFee); sb.Append(',');
                AppendStr(sb, "tripKind", r.TripKind); sb.Append(',');
                AppendStr(sb, "quarantineLane", r.QuarantineLane); sb.Append(',');
                AppendNum(sb, "quarantineWaitSeconds", r.QuarantineWaitSeconds); sb.Append(',');
                AppendInt(sb, "finalProfit", r.FinalProfit); sb.Append(',');
                AppendInt(sb, "score", r.Score); sb.Append(',');
                AppendStr(sb, "lang", r.Lang);
                sb.Append('}');
            }
            sb.Append("]}");
            return sb.ToString();
        }

        public static List<TripSessionRecord> Deserialize(string json)
        {
            var result = new List<TripSessionRecord>();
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

                    string body = json.Substring(objStart + 1, objEnd - objStart - 1);
                    var rec = ParseRecord(body);
                    if (rec != null && !string.IsNullOrWhiteSpace(rec.SessionCode))
                        result.Add(rec);
                    idx = objEnd + 1;
                }
            }
            catch
            {
                return new List<TripSessionRecord>();
            }
            return result;
        }

        static TripSessionRecord ParseRecord(string body)
        {
            var rec = new TripSessionRecord();
            var pairs = SplitPairs(body);
            foreach (var pair in pairs)
            {
                int colon = pair.IndexOf(':');
                if (colon <= 0) continue;
                string key = Unquote(pair.Substring(0, colon).Trim());
                string val = pair.Substring(colon + 1).Trim();
                switch (key)
                {
                    case "sessionCode": rec.SessionCode = Unquote(val); break;
                    case "savedAtIso": rec.SavedAtIso = Unquote(val); break;
                    case "contract": rec.Contract = Unquote(val) == "B" ? "B" : "A"; break;
                    case "paymentScenario": rec.PaymentScenario = Unquote(val) == "D60" ? "D60" : "D30"; break;
                    case "drivingLate": rec.DrivingLate = string.Equals(val, "true", StringComparison.OrdinalIgnoreCase); break;
                    case "elapsedSeconds": rec.ElapsedSeconds = ParseDouble(val); break;
                    case "deadlineSeconds": rec.DeadlineSeconds = ParseDouble(val, PortTripConstants.DeadlineSeconds); break;
                    case "collisionCount": rec.CollisionCount = ParseInt(val); break;
                    case "wrongStationCount": rec.WrongStationCount = ParseInt(val); break;
                    case "collisionTimeLostSeconds": rec.CollisionTimeLostSeconds = ParseDouble(val); break;
                    case "cashAtDelivery": rec.CashAtDelivery = ParseInt(val); break;
                    case "receivableAtDelivery": rec.ReceivableAtDelivery = ParseInt(val); break;
                    case "capitalFee": rec.CapitalFee = ParseInt(val); break;
                    case "drivingLatePenalty": rec.DrivingLatePenalty = ParseInt(val); break;
                    case "expressFee": rec.ExpressFee = ParseInt(val); break;
                    case "tripKind": rec.TripKind = Unquote(val) == "RUSH" ? "RUSH" : "STD"; break;
                    case "quarantineLane":
                        string ql = Unquote(val);
                        rec.QuarantineLane = ql == "PRI" ? "PRI" : (ql == "REG" ? "REG" : "NONE");
                        break;
                    case "quarantineWaitSeconds": rec.QuarantineWaitSeconds = ParseDouble(val); break;
                    case "finalProfit": rec.FinalProfit = ParseInt(val); break;
                    case "score": rec.Score = ParseInt(val); break;
                    case "lang": rec.Lang = Unquote(val) == "VI" ? "VI" : "ZH"; break;
                }
            }
            return rec;
        }

        static List<string> SplitPairs(string body)
        {
            var list = new List<string>();
            bool inStr = false;
            bool escaped = false;
            int start = 0;
            for (int i = 0; i < body.Length; i++)
            {
                char c = body[i];
                if (escaped) { escaped = false; continue; }
                if (c == '\\' && inStr) { escaped = true; continue; }
                if (c == '"') { inStr = !inStr; continue; }
                if (c == ',' && !inStr)
                {
                    list.Add(body.Substring(start, i - start));
                    start = i + 1;
                }
            }
            if (start < body.Length)
                list.Add(body.Substring(start));
            return list;
        }

        static string Unquote(string s)
        {
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"')
            {
                var sb = new StringBuilder();
                for (int i = 1; i < s.Length - 1; i++)
                {
                    char c = s[i];
                    if (c == '\\' && i + 1 < s.Length - 1)
                    {
                        i++;
                        char n = s[i];
                        if (n == '"') sb.Append('"');
                        else if (n == '\\') sb.Append('\\');
                        else if (n == 'n') sb.Append('\n');
                        else if (n == 'r') sb.Append('\r');
                        else if (n == 't') sb.Append('\t');
                        else sb.Append(n);
                    }
                    else sb.Append(c);
                }
                return sb.ToString();
            }
            return s;
        }

        static double ParseDouble(string s, double fallback = 0.0) =>
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : fallback;

        static int ParseInt(string s, int fallback = 0) =>
            int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

        static void AppendStr(StringBuilder sb, string key, string value)
        {
            sb.Append('"').Append(key).Append("\":\"");
            if (!string.IsNullOrEmpty(value))
            {
                foreach (char c in value)
                {
                    if (c == '"') sb.Append("\\\"");
                    else if (c == '\\') sb.Append("\\\\");
                    else if (c == '\n') sb.Append("\\n");
                    else if (c == '\r') sb.Append("\\r");
                    else if (c == '\t') sb.Append("\\t");
                    else sb.Append(c);
                }
            }
            sb.Append('"');
        }

        static void AppendInt(StringBuilder sb, string key, int value) =>
            sb.Append('"').Append(key).Append("\":").Append(value.ToString(CultureInfo.InvariantCulture));

        static void AppendNum(StringBuilder sb, string key, double value) =>
            sb.Append('"').Append(key).Append("\":").Append(value.ToString("0.###", CultureInfo.InvariantCulture));

        static void AppendBool(StringBuilder sb, string key, bool value) =>
            sb.Append('"').Append(key).Append("\":").Append(value ? "true" : "false");
    }
}
