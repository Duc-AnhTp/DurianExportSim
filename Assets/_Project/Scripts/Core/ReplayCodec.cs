using System;
using System.Collections.Generic;
using System.Text;

namespace Game.Core
{
    // Định dạng v2.2.1: v2.2.1|<RulesetHash12>|<MSSV>|<Seed>|<T1-...-Tn>
    // Mỗi tháng 7 ký tự: Cont(0-9), Linked(0-9,A), F/P, Sea(0-9,A), D/C, Cold(0/1), Expand(0/1)
    public static class ReplayCodec
    {
        public const string Version = Balance.RulesetVersion;
        const string Digits = "0123456789A";

        public static float Snap(float share) => (float)Math.Round(Math.Max(0, Math.Min(1, share)) * 10) / 10f;

        public static string Encode(string id, string seed, IReadOnlyList<Decision> history)
        {
            string safeId = GameSession.SanitizeToken(id, "SV");
            string safeSeed = GameSession.SanitizeToken(seed, "1");
            var sb = new StringBuilder($"{Version}|{Balance.RulesetHash}|{safeId}|{safeSeed}|");
            for (int i = 0; i < history.Count; i++)
            {
                var d = history[i];
                if (i > 0) sb.Append('-');
                int c = Math.Max(0, Math.Min(9, d.Containers));
                int lnk = Math.Max(0, Math.Min(10, (int)Math.Round(Snap(d.LinkedShare) * 10)));
                int sea = Math.Max(0, Math.Min(10, (int)Math.Round((1f - Snap(d.RoadShare)) * 10)));

                sb.Append(c)
                  .Append(Digits[lnk])
                  .Append(d.Testing == TestTiming.AtFarm ? 'F' : 'P')
                  .Append(Digits[sea])
                  .Append(d.Payment == Payment.Upfront ? 'D' : 'C')
                  .Append(d.BuyColdStorage ? '1' : '0')
                  .Append(d.ExpandPlant ? '1' : '0');
            }
            return sb.ToString();
        }

        // Tái lập ván chơi từ mã; kiểm tra chặt chẽ định dạng, phiên bản và RulesetHash (SHA-256)
        public static GameSession Replay(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
                throw new FormatException("Mã tái lập rỗng.");

            var p = code.Trim().Split('|');
            if (p.Length != 5)
                throw new FormatException("Sai cấu trúc mã tái lập (cần 5 trường ngăn bởi '|').");
            if (!string.Equals(p[0], Version, StringComparison.Ordinal))
                throw new FormatException($"Sai phiên bản: nhận '{p[0]}', cần '{Version}'.");
            if (!string.Equals(p[1], Balance.RulesetHash, StringComparison.OrdinalIgnoreCase))
                throw new FormatException($"Sai mã bộ luật (RulesetHash): nhận '{p[1]}', hiện tại '{Balance.RulesetHash}'.");
            if (string.IsNullOrWhiteSpace(p[2]) || string.IsNullOrWhiteSpace(p[3]))
                throw new FormatException("Thiếu MSSV hoặc Seed.");

            var game = new GameSession(p[2], p[3]);
            if (string.IsNullOrEmpty(p[4])) return game;

            var turns = p[4].Split('-');
            if (turns.Length > Balance.Months)
                throw new FormatException($"Số tháng vượt quá giới hạn ({turns.Length} > {Balance.Months}).");

            for (int i = 0; i < turns.Length; i++)
            {
                var t = turns[i];
                if (t.Length != 7)
                    throw new FormatException($"Tháng {i + 1}: độ dài token sai ('{t}', cần 7 ký tự).");

                if (t[0] < '0' || t[0] > '9')
                    throw new FormatException($"Tháng {i + 1}: số container không hợp lệ ('{t[0]}').");

                int lnkIdx = Digits.IndexOf(t[1]);
                if (lnkIdx < 0)
                    throw new FormatException($"Tháng {i + 1}: tỷ lệ liên kết không hợp lệ ('{t[1]}').");

                if (t[2] != 'F' && t[2] != 'P')
                    throw new FormatException($"Tháng {i + 1}: phương thức kiểm nghiệm không hợp lệ ('{t[2]}').");

                int seaIdx = Digits.IndexOf(t[3]);
                if (seaIdx < 0)
                    throw new FormatException($"Tháng {i + 1}: tỷ lệ đường biển không hợp lệ ('{t[3]}').");

                if (t[4] != 'D' && t[4] != 'C')
                    throw new FormatException($"Tháng {i + 1}: phương thức thanh toán không hợp lệ ('{t[4]}').");

                if ((t[5] != '0' && t[5] != '1') || (t[6] != '0' && t[6] != '1'))
                    throw new FormatException($"Tháng {i + 1}: cờ đầu tư không hợp lệ ('{t[5]}{t[6]}').");

                game.Play(new Decision
                {
                    Containers = t[0] - '0',
                    LinkedShare = lnkIdx / 10f,
                    Testing = t[2] == 'F' ? TestTiming.AtFarm : TestTiming.AfterPacking,
                    RoadShare = (10 - seaIdx) / 10f,
                    Payment = t[4] == 'D' ? Payment.Upfront : Payment.Consignment,
                    BuyColdStorage = t[5] == '1',
                    ExpandPlant = t[6] == '1'
                });
            }
            return game;
        }
    }
}
