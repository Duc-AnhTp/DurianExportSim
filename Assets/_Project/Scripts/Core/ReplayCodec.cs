using System;
using System.Collections.Generic;
using System.Text;

namespace Game.Core
{
    public enum ReplayMode
    {
        Draft,
        Submission
    }

    public sealed class ReplayVerificationResult
    {
        public bool IsValid { get; }
        public string ErrorCode { get; }
        public string Message { get; }
        public string DetectedVersion { get; }
        public GameSession Session { get; }

        public ReplayVerificationResult(bool isValid, string errorCode, string message, string detectedVersion, GameSession session)
        {
            IsValid = isValid;
            ErrorCode = errorCode;
            Message = message;
            DetectedVersion = detectedVersion;
            Session = session;
        }
    }

    // Định dạng v2.3.0: v2.3.0|<RulesetHash12>|<MSSV>|<Seed>|<T1-...-Tn>
    // Mỗi tháng 7 ký tự: Cont(0-9), Linked(0-9,A), F/P, Sea(0-9,A), D/C, Cold(0/1), Expand(0/1)
    public static class ReplayCodec
    {
        public const string Version = Balance.RulesetVersion;
        public const int MaxReplayLength = 256;
        const string Digits = "0123456789A";

        public static float Snap(float share) => (float)Math.Round(Math.Max(0, Math.Min(1, share)) * 10) / 10f;

        public static string Encode(string id, string seed, IReadOnlyList<Decision> history)
        {
            string safeId = TokenValidation.RequireValidStudentId(id);
            string safeSeed = TokenValidation.RequireValidSeed(seed);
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

        // Trích xuất version từ header để phân biệt mã cũ (ví dụ v2.2.1) mà không ném lỗi mất ngữ cảnh
        public static string InspectVersion(string code)
        {
            if (string.IsNullOrEmpty(code) || code.Length > MaxReplayLength) return null;
            if (char.IsWhiteSpace(code[0]) || char.IsWhiteSpace(code[code.Length - 1])) return null;
            int bar = code.IndexOf('|');
            return bar > 0 ? code.Substring(0, bar) : null;
        }

        // Tái lập ván chơi từ mã; kiểm tra chặt chẽ độ dài, ký tự điều khiển, phiên bản, hash và quy tắc trạng thái
        public static GameSession Replay(string code, ReplayMode mode = ReplayMode.Draft)
        {
            if (string.IsNullOrWhiteSpace(code))
                throw new FormatException("EMPTY_CODE: Mã tái lập rỗng.");
            if (code.Length > MaxReplayLength)
                throw new FormatException($"OVER_LENGTH: Độ dài mã ({code.Length}) vượt giới hạn {MaxReplayLength}.");
            if (char.IsWhiteSpace(code[0]) || char.IsWhiteSpace(code[code.Length - 1]))
                throw new FormatException("INVALID_WHITESPACE: Mã tái lập có khoảng trắng đầu/cuối.");
            for (int i = 0; i < code.Length; i++)
            {
                char ch = code[i];
                if (ch < 0x20 || ch == 0x7F || ch == '<' || ch == '>')
                    throw new FormatException("INVALID_CHAR: Mã tái lập chứa ký tự điều khiển hoặc thẻ bị cấm.");
            }

            var p = code.Split('|');
            if (p.Length != 5)
                throw new FormatException("BAD_STRUCTURE: Sai cấu trúc mã tái lập (cần 5 trường ngăn bởi '|').");
            if (!string.Equals(p[0], Version, StringComparison.Ordinal))
                throw new FormatException($"VERSION_MISMATCH: Sai phiên bản (nhận '{p[0]}', cần '{Version}').");
            if (!string.Equals(p[1], Balance.RulesetHash, StringComparison.OrdinalIgnoreCase))
                throw new FormatException($"HASH_MISMATCH: Sai mã bộ luật (nhận '{p[1]}', hiện tại '{Balance.RulesetHash}').");

            if (TokenValidation.ValidateStudentId(p[2]) != TokenError.None)
                throw new FormatException($"INVALID_STUDENT_ID: MSSV không hợp lệ ('{p[2]}').");
            if (TokenValidation.ValidateSeed(p[3]) != TokenError.None)
                throw new FormatException($"INVALID_SEED: Seed không hợp lệ ('{p[3]}').");

            var game = new GameSession(p[2], p[3]);
            if (string.IsNullOrEmpty(p[4]))
            {
                if (mode == ReplayMode.Submission)
                    throw new FormatException("EMPTY_HISTORY: Chế độ nộp không chấp nhận mã chỉ có header.");
                return game;
            }

            var turns = p[4].Split('-');
            if (turns.Length > Balance.Months)
                throw new FormatException($"TOO_MANY_TURNS: Số tháng vượt quá giới hạn ({turns.Length} > {Balance.Months}).");

            for (int i = 0; i < turns.Length; i++)
            {
                if (game.State.Outcome != Outcome.Playing)
                    throw new FormatException($"TURN_AFTER_END: Tháng {i + 1} xuất hiện sau khi ván đã kết thúc ({game.State.Outcome}).");

                var t = turns[i];
                if (t.Length != 7)
                    throw new FormatException($"BAD_TURN_LENGTH: Tháng {i + 1} sai độ dài token (cần 7 ký tự).");
                if (t[0] < '0' || t[0] > '9')
                    throw new FormatException($"BAD_CONTAINERS: Tháng {i + 1} số container không hợp lệ ('{t[0]}').");

                int lnkIdx = Digits.IndexOf(t[1]);
                if (lnkIdx < 0)
                    throw new FormatException($"BAD_LINKED: Tháng {i + 1} tỷ lệ liên kết không hợp lệ ('{t[1]}').");
                if (t[2] != 'F' && t[2] != 'P')
                    throw new FormatException($"BAD_TESTING: Tháng {i + 1} phương thức kiểm nghiệm không hợp lệ ('{t[2]}').");

                int seaIdx = Digits.IndexOf(t[3]);
                if (seaIdx < 0)
                    throw new FormatException($"BAD_SEA: Tháng {i + 1} tỷ lệ đường biển không hợp lệ ('{t[3]}').");
                if (t[4] != 'D' && t[4] != 'C')
                    throw new FormatException($"BAD_PAYMENT: Tháng {i + 1} phương thức thanh toán không hợp lệ ('{t[4]}').");
                if ((t[5] != '0' && t[5] != '1') || (t[6] != '0' && t[6] != '1'))
                    throw new FormatException($"BAD_INVEST: Tháng {i + 1} cờ đầu tư không hợp lệ ('{t[5]}{t[6]}').");

                int containers = t[0] - '0';
                bool buyCold = t[5] == '1';
                bool expand = t[6] == '1';

                if (mode == ReplayMode.Submission)
                {
                    if (containers > game.State.MaxContainers)
                        throw new FormatException($"OVER_MAX_CONTAINERS: Tháng {i + 1} chọn {containers} vượt giới hạn {game.State.MaxContainers}.");
                    if (buyCold && !game.State.CanInvestColdStorage)
                        throw new FormatException($"INVALID_COLD_FLAG: Tháng {i + 1} không được phép mua kho cấp đông.");
                    if (expand && !game.State.CanInvestExpandPlant)
                        throw new FormatException($"INVALID_EXPAND_FLAG: Tháng {i + 1} không được phép mở rộng xưởng.");
                }

                game.Play(new Decision
                {
                    Containers = containers,
                    LinkedShare = lnkIdx / 10f,
                    Testing = t[2] == 'F' ? TestTiming.AtFarm : TestTiming.AfterPacking,
                    RoadShare = (10 - seaIdx) / 10f,
                    Payment = t[4] == 'D' ? Payment.Upfront : Payment.Consignment,
                    BuyColdStorage = buyCold,
                    ExpandPlant = expand
                });
            }

            if (mode == ReplayMode.Submission && game.State.Outcome == Outcome.Playing)
                throw new FormatException("INCOMPLETE_RUN: Chế độ nộp yêu cầu ván đã kết thúc (hoàn tất T12 hoặc F hợp lệ).");

            return game;
        }

        public static ReplayVerificationResult VerifySubmission(string code, string expectedStudentId = null, string expectedSeed = null)
        {
            string detected = InspectVersion(code);
            if (!string.IsNullOrEmpty(detected) && !string.Equals(detected, Version, StringComparison.Ordinal))
            {
                string errCode = string.Equals(detected, "v2.2.1", StringComparison.Ordinal) ? "LEGACY_VERSION_V221" : "VERSION_MISMATCH";
                return new ReplayVerificationResult(false, errCode, $"Phiên bản mã '{detected}' không khớp '{Version}'.", detected, null);
            }

            try
            {
                var session = Replay(code, ReplayMode.Submission);
                if (!string.IsNullOrEmpty(expectedStudentId) && !string.Equals(session.StudentId, expectedStudentId, StringComparison.Ordinal))
                    return new ReplayVerificationResult(false, "ID_MISMATCH", $"MSSV trong mã '{session.StudentId}' khác '{expectedStudentId}'.", detected, null);
                if (!string.IsNullOrEmpty(expectedSeed) && !string.Equals(session.Seed, expectedSeed, StringComparison.Ordinal))
                    return new ReplayVerificationResult(false, "SEED_MISMATCH", $"Seed trong mã '{session.Seed}' khác '{expectedSeed}'.", detected, null);
                return new ReplayVerificationResult(true, "OK", "Hợp lệ.", detected, session);
            }
            catch (FormatException ex)
            {
                int colon = ex.Message.IndexOf(':');
                string errCode = colon > 0 ? ex.Message.Substring(0, colon) : "FORMAT_ERROR";
                return new ReplayVerificationResult(false, errCode, ex.Message, detected, null);
            }
        }
    }
}
