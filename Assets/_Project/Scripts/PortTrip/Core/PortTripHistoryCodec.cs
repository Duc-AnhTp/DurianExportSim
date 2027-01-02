using System;
using System.Globalization;
using System.Text;

namespace Game.PortTrip.Core
{
    internal static class PortTripHistoryCodec
    {
        internal static string Unquote(string s) => (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"') ? s.Substring(1, s.Length - 2).Replace("\\\"", "\"").Replace("\\\\", "\\") : s;
        internal static int ParseInt(string s, int fb = 0) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fb;
        internal static double ParseDouble(string s, double fb = 0.0) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fb;
        internal static void AppendStr(StringBuilder sb, string k, string v) => sb.Append('"').Append(k).Append("\":\"").Append((v ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"');
        internal static void AppendInt(StringBuilder sb, string k, int v) => sb.Append('"').Append(k).Append("\":").Append(v.ToString(CultureInfo.InvariantCulture));
        internal static void AppendNum(StringBuilder sb, string k, double v) => sb.Append('"').Append(k).Append("\":").Append(v.ToString("0.###", CultureInfo.InvariantCulture));
        internal static void AppendBool(StringBuilder sb, string k, bool v) => sb.Append('"').Append(k).Append("\":").Append(v ? "true" : "false");
    }
}
