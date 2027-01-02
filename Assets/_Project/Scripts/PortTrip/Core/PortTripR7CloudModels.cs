using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Game.PortTrip.Core
{
    public enum R7CloudSyncState
    {
        Idle = 0,
        Checking = 1,
        Online = 2,
        Syncing = 3,
        Synced = 4,
        OfflineQueued = 5,
        Rejected = 6,
        Error = 7,
        LocalOnly = 8
    }

    public static class R7NicknameValidator
    {
        // Matches server validation: CJK Han + ASCII alphanumeric + space _ - · . (1..24 chars)
        static readonly Regex ValidPattern = new Regex(@"^[\u4e00-\u9fffa-zA-Z0-9 _\-·.]{1,24}$", RegexOptions.Compiled);

        public static string Normalize(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = raw.Normalize(NormalizationForm.FormKC);
            var sb = new StringBuilder(s.Length);
            bool prevSpace = false;
            foreach (char c in s)
            {
                if (char.IsWhiteSpace(c))
                {
                    if (!prevSpace && sb.Length > 0) sb.Append(' ');
                    prevSpace = true;
                }
                else if (!char.IsControl(c))
                {
                    sb.Append(c);
                    prevSpace = false;
                }
            }
            return sb.ToString().Trim();
        }

        public static bool IsValid(string normalized)
        {
            if (string.IsNullOrEmpty(normalized) || normalized.Length > 24) return false;
            return ValidPattern.IsMatch(normalized);
        }

        public static string SanitizeOrDefault(string raw, string fallback = "PortTrader")
        {
            string n = Normalize(raw);
            return IsValid(n) ? n : fallback;
        }
    }

    [Serializable]
    public sealed class R7DecisionTrace
    {
        public string IdempotencyKey = "";
        public string SessionCode = "";
        public string Nickname = "PortTrader";
        public string ClientPlatform = "win64"; // "win64" | "webgl"
        public string Preset = "RandomMarket";
        public int Seed;
        public string BuyerCode = "A";
        public bool UsedBroker;
        public string Grade = "Standard";
        public int PriceUsd;
        public string Incoterm = "DDP";
        public string PayTerm = "LC30";
        public bool UsedCoFta;
        public bool UsedMrlLab;
        public bool UsedDeepFreeze;
        public bool UsedFxHedge;
        public bool UsedAutoDrive; // Backward-compatible optional flag (Q14)
        public int LoanPrincipalUsd;
        public int CustomsChoice; // 0 = wait free, 1 = pay overtime/express
        public int RouteChoice;   // 0 = none/safe/free/skip, 1 = pay nitrogen/fast-track
        public double ElapsedSeconds;
        public int ClientReportedGross;
        public int ClientReportedNetProfit;
        public string ClientReportedRank = "B";
        public int ClientReportedMfnTariff;
        public int ClientReportedLoanInterest;
        public string Lang = "ZH";
        public int Attempts;
        public string CreatedAtIso = "";

        public string ToApiJson()
        {
            var sb = new StringBuilder(512);
            sb.Append('{');
            Str(sb, "idempotencyKey", IdempotencyKey); sb.Append(',');
            Str(sb, "sessionCode", SessionCode); sb.Append(',');
            Str(sb, "nickname", Nickname); sb.Append(',');
            Str(sb, "clientPlatform", ClientPlatform); sb.Append(',');
            Str(sb, "preset", Preset); sb.Append(',');
            Int(sb, "seed", Seed); sb.Append(',');
            Str(sb, "buyerCode", BuyerCode); sb.Append(',');
            Bool(sb, "usedBroker", UsedBroker); sb.Append(',');
            Str(sb, "grade", Grade); sb.Append(',');
            Int(sb, "priceUsd", PriceUsd); sb.Append(',');
            Str(sb, "incoterm", Incoterm); sb.Append(',');
            Str(sb, "payTerm", PayTerm); sb.Append(',');
            Bool(sb, "usedCoFta", UsedCoFta); sb.Append(',');
            Bool(sb, "usedMrlLab", UsedMrlLab); sb.Append(',');
            Bool(sb, "usedDeepFreeze", UsedDeepFreeze); sb.Append(',');
            Bool(sb, "usedFxHedge", UsedFxHedge); sb.Append(',');
            Bool(sb, "usedAutoDrive", UsedAutoDrive); sb.Append(',');
            Int(sb, "loanPrincipalUsd", LoanPrincipalUsd); sb.Append(',');
            Int(sb, "customsChoice", CustomsChoice); sb.Append(',');
            Int(sb, "routeChoice", RouteChoice); sb.Append(',');
            Num(sb, "elapsedSeconds", ElapsedSeconds); sb.Append(',');
            Int(sb, "clientReportedGross", ClientReportedGross); sb.Append(',');
            Int(sb, "clientReportedNetProfit", ClientReportedNetProfit); sb.Append(',');
            Str(sb, "clientReportedRank", ClientReportedRank); sb.Append(',');
            Int(sb, "clientReportedMfnTariff", ClientReportedMfnTariff); sb.Append(',');
            Int(sb, "clientReportedLoanInterest", ClientReportedLoanInterest); sb.Append(',');
            Str(sb, "lang", Lang == "EN" ? "EN" : "ZH");
            sb.Append('}');
            return sb.ToString();
        }

        internal static void Str(StringBuilder sb, string k, string v)
        {
            sb.Append('"').Append(k).Append("\":\"");
            if (!string.IsNullOrEmpty(v))
            {
                foreach (char c in v)
                {
                    switch (c)
                    {
                        case '\\': sb.Append("\\\\"); break;
                        case '"': sb.Append("\\\""); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (c < ' ') sb.Append(' ');
                            else sb.Append(c);
                            break;
                    }
                }
            }
            sb.Append('"');
        }
        internal static void Int(StringBuilder sb, string k, int v) => sb.Append('"').Append(k).Append("\":").Append(v.ToString(CultureInfo.InvariantCulture));
        internal static void Num(StringBuilder sb, string k, double v) => sb.Append('"').Append(k).Append("\":").Append(Math.Round(v, 3).ToString("0.###", CultureInfo.InvariantCulture));
        internal static void Bool(StringBuilder sb, string k, bool v) => sb.Append('"').Append(k).Append("\":").Append(v ? "true" : "false");
    }

    public static class R7CloudQueueCodec
    {
        public static string SerializeQueue(IReadOnlyList<R7DecisionTrace> items)
        {
            var sb = new StringBuilder();
            sb.Append("{\"version\":1,\"items\":[");
            if (items != null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    var t = items[i];
                    string core = t.ToApiJson();
                    sb.Append(core.Substring(0, core.Length - 1));
                    sb.Append(',');
                    R7DecisionTrace.Int(sb, "attempts", t.Attempts);
                    sb.Append(',');
                    R7DecisionTrace.Str(sb, "createdAtIso", t.CreatedAtIso);
                    sb.Append('}');
                }
            }
            sb.Append("]}");
            return sb.ToString();
        }

        public static List<R7DecisionTrace> DeserializeQueue(string json)
        {
            var result = new List<R7DecisionTrace>();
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
                    var item = ParseObject(json.Substring(objStart + 1, objEnd - objStart - 1));
                    if (item != null && !string.IsNullOrWhiteSpace(item.IdempotencyKey))
                        result.Add(item);
                    idx = objEnd + 1;
                }
            }
            catch
            {
                return new List<R7DecisionTrace>();
            }
            return result;
        }

        static R7DecisionTrace ParseObject(string body)
        {
            var item = new R7DecisionTrace();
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
                    case "idempotencyKey": item.IdempotencyKey = Unquote(v); break;
                    case "sessionCode": item.SessionCode = Unquote(v); break;
                    case "nickname": item.Nickname = Unquote(v); break;
                    case "clientPlatform": item.ClientPlatform = Unquote(v); break;
                    case "preset": item.Preset = Unquote(v); break;
                    case "seed": item.Seed = PInt(v); break;
                    case "buyerCode": item.BuyerCode = Unquote(v); break;
                    case "usedBroker": item.UsedBroker = PBool(v); break;
                    case "grade": item.Grade = Unquote(v); break;
                    case "priceUsd": item.PriceUsd = PInt(v); break;
                    case "incoterm": item.Incoterm = Unquote(v); break;
                    case "payTerm": item.PayTerm = Unquote(v); break;
                    case "usedCoFta": item.UsedCoFta = PBool(v); break;
                    case "usedMrlLab": item.UsedMrlLab = PBool(v); break;
                    case "usedDeepFreeze": item.UsedDeepFreeze = PBool(v); break;
                    case "usedFxHedge": item.UsedFxHedge = PBool(v); break;
                    case "usedAutoDrive": item.UsedAutoDrive = PBool(v); break;
                    case "loanPrincipalUsd": item.LoanPrincipalUsd = PInt(v); break;
                    case "customsChoice": item.CustomsChoice = PInt(v); break;
                    case "routeChoice": item.RouteChoice = PInt(v); break;
                    case "elapsedSeconds": item.ElapsedSeconds = PDouble(v); break;
                    case "clientReportedGross": item.ClientReportedGross = PInt(v); break;
                    case "clientReportedNetProfit": item.ClientReportedNetProfit = PInt(v); break;
                    case "clientReportedRank": item.ClientReportedRank = Unquote(v); break;
                    case "clientReportedMfnTariff": item.ClientReportedMfnTariff = PInt(v); break;
                    case "clientReportedLoanInterest": item.ClientReportedLoanInterest = PInt(v); break;
                    case "lang": item.Lang = Unquote(v) == "EN" ? "EN" : "ZH"; break;
                    case "attempts": item.Attempts = PInt(v); break;
                    case "createdAtIso": item.CreatedAtIso = Unquote(v); break;
                }
            }
            return item;
        }

        static string Unquote(string s)
        {
            if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"')
                return s.Substring(1, s.Length - 2).Replace("\\\"", "\"").Replace("\\\\", "\\");
            return s;
        }
        static int PInt(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
        static double PDouble(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0.0;
        static bool PBool(string s) => string.Equals(s, "true", StringComparison.OrdinalIgnoreCase);
    }
}
