using System;
using System.Collections.Generic;

namespace Game.Core
{
    // Cửa vào duy nhất cho UI; bảo vệ hoàn toàn trạng thái, lịch sử quyết định và báo cáo tháng
    public sealed class GameSession
    {
        readonly DeterministicRandom _rng;
        readonly GameState _state = new GameState();
        readonly List<Decision> _history = new List<Decision>();
        readonly List<MonthReportSnapshot> _reports = new List<MonthReportSnapshot>();

        public string StudentId { get; }
        public string Seed { get; }
        public GameStateSnapshot State => _state.ToSnapshot();

        // Trả ReadOnlyCollection trên bản sao mảng: không thể ép kiểu về List và không thể sửa phần tử
        public IReadOnlyList<MonthReportSnapshot> Reports => Array.AsReadOnly(_reports.ToArray());

        public GameSession(string studentId, string seed)
        {
            StudentId = SanitizeToken(studentId, "SV");
            Seed = SanitizeToken(seed, "1");

            // Khởi tạo RNG từ RulesetVersion + Seed (không dùng StudentId)
            // để nhiều sinh viên chơi cùng 1 Seed gặp đúng cùng chuỗi biến cố & rủi ro
            _rng = new DeterministicRandom($"{Balance.RulesetVersion}_{Seed}");
        }

        public static string SanitizeToken(string raw, string fallback)
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            var cleaned = raw.Trim().Replace("|", "").Replace("-", "").Replace("\r", "").Replace("\n", "");
            return string.IsNullOrEmpty(cleaned) ? fallback : cleaned;
        }

        public IReadOnlyList<Decision> GetHistoryCopy()
        {
            var copy = new Decision[_history.Count];
            for (int i = 0; i < _history.Count; i++) copy[i] = _history[i].Clone();
            return Array.AsReadOnly(copy);
        }

        public CostEstimate EstimateCosts(Decision d)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            return EconomyEngine.EstimateCosts(State, d);
        }

        public MonthReportSnapshot Play(Decision d)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            if (_state.Outcome != Outcome.Playing) throw new InvalidOperationException("Ván chơi đã kết thúc.");

            var x = d.Clone(); // chuẩn hóa để tái lập khớp tuyệt đối
            x.LinkedShare = ReplayCodec.Snap(x.LinkedShare);
            x.RoadShare = ReplayCodec.Snap(x.RoadShare);
            x.Containers = Math.Max(0, Math.Min(9, x.Containers));
            x.BuyColdStorage = x.BuyColdStorage && _state.CanInvestColdStorage;
            x.ExpandPlant = x.ExpandPlant && _state.CanInvestExpandPlant;

            _history.Add(x);
            var snapshot = EconomyEngine.Resolve(_state, x, _rng).ToSnapshot();
            _reports.Add(snapshot);
            return snapshot;
        }

        // Mã tái lập kết quả nộp cho giảng viên: v2.2.1|HASH|MSSV|Seed|T1-...-Tn
        public string ReplayCode() => ReplayCodec.Encode(StudentId, Seed, _history);

        public string Rank()
        {
            if (_state.Outcome == Outcome.Playing) return "-";
            if (_state.Outcome != Outcome.Completed) return "F";
            if (_state.Profit >= 6 && _state.Compliance >= 80) return "S";
            return _state.Profit >= 5 ? "A" : _state.Profit >= 4 ? "B" : "C";
        }
    }
}
