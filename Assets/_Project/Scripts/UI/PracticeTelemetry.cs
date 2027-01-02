using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Game.Core;
using UnityEngine;

namespace Game.UI
{
    // UI-only behavioral telemetry for Practice mode ("Chơi thử").
    // Strictly disabled in Graded mode ("Ván nộp"), zero network calls, zero Core/RNG/Replay impact.
    public static class PracticeTelemetry
    {
        public const string SchemaVersion = "muavang-telemetry-v1";

        struct LangSwitch
        {
            public int Month;
            public string From;
            public string To;
        }

        static bool _active;
        static bool _flushed;
        static string _langInitial = "ZH";
        static readonly List<LangSwitch> _langSwitches = new List<LangSwitch>(8);
        static readonly Dictionary<string, long> _dwellMs = new Dictionary<string, long>(StringComparer.Ordinal);
        static readonly Dictionary<string, int> _helpClicks = new Dictionary<string, int>(StringComparer.Ordinal);
        static readonly List<int> _revisionsPerMonth = new List<int>(12);
        static int _currentMonth = 1;
        static int _currentMonthRevisions;
        static int _dispatchShown;
        static int _dispatchSkipped;
        static int _dispatchSkippedFromM4;
        static int _riskConfirmCancels;

        static string _activeScreen;
        static float _activeScreenStart;

        static string _outcome = "Playing";
        static int _stopMonth;
        static string _rank = "-";
        static double _peakDebt;
        static int _finalCompliance;

        static readonly StringBuilder _sb = new StringBuilder(1024);

        public static bool IsActive => _active;
        public static string LastWrittenPath { get; private set; }
        public static string LastJson { get; private set; }

        public static void BeginSession(bool isGradedMode, Lang initialLang)
        {
            // Flush any previous active practice run before starting a new one
            if (_active && !_flushed) Flush();

            _langSwitches.Clear();
            _dwellMs.Clear();
            _helpClicks.Clear();
            _revisionsPerMonth.Clear();
            _currentMonth = 1;
            _currentMonthRevisions = 0;
            _dispatchShown = 0;
            _dispatchSkipped = 0;
            _dispatchSkippedFromM4 = 0;
            _riskConfirmCancels = 0;
            _outcome = "Playing";
            _stopMonth = 0;
            _rank = "-";
            _peakDebt = 0;
            _finalCompliance = 0;
            _activeScreen = null;
            _activeScreenStart = 0f;
            _flushed = false;
            LastWrittenPath = null;
            LastJson = null;

            _active = !isGradedMode;
            _langInitial = initialLang.ToString();
            if (_active)
                EnterScreen("planning_m1");
        }

        public static void EnterScreen(string screenKey)
        {
            if (!_active || string.IsNullOrEmpty(screenKey)) return;
            float now = Time.realtimeSinceStartup;
            AccumulateActiveDwell(now);
            _activeScreen = screenKey;
            _activeScreenStart = now;
        }

        static void AccumulateActiveDwell(float now)
        {
            if (string.IsNullOrEmpty(_activeScreen)) return;
            long deltaMs = (long)Math.Max(0, Math.Round((now - _activeScreenStart) * 1000.0));
            if (deltaMs <= 0) return;
            _dwellMs.TryGetValue(_activeScreen, out long prev);
            _dwellMs[_activeScreen] = prev + deltaMs;
        }

        public static void RecordLangSwitch(int month, Lang from, Lang to)
        {
            if (!_active || from == to) return;
            _langSwitches.Add(new LangSwitch { Month = month, From = from.ToString(), To = to.ToString() });
        }

        public static void RecordHelpClick(string targetKey)
        {
            if (!_active || string.IsNullOrEmpty(targetKey)) return;
            _helpClicks.TryGetValue(targetKey, out int count);
            _helpClicks[targetKey] = count + 1;
        }

        public static void RecordDecisionRevision(int month)
        {
            if (!_active) return;
            if (month != _currentMonth)
            {
                _currentMonth = month;
                _currentMonthRevisions = 0;
            }
            _currentMonthRevisions++;
        }

        public static void RecordMonthClosed(int month)
        {
            if (!_active) return;
            _revisionsPerMonth.Add(_currentMonthRevisions);
            _currentMonthRevisions = 0;
            _currentMonth = month + 1;
        }

        public static void RecordDispatchAnimShown()
        {
            if (!_active) return;
            _dispatchShown++;
        }

        public static void RecordDispatchAnimSkipped(int month)
        {
            if (!_active) return;
            _dispatchSkipped++;
            if (month >= 4) _dispatchSkippedFromM4++;
        }

        public static void RecordRiskConfirmCancel()
        {
            if (!_active) return;
            _riskConfirmCancels++;
        }

        public static void RecordSessionEnd(GameSession session)
        {
            if (!_active || session == null) return;
            var s = session.State;
            var reps = session.Reports;
            double peak = 0;
            for (int i = 0; i < reps.Count; i++)
                if (reps[i].PeakDebt > peak) peak = reps[i].PeakDebt;

            _outcome = s.Outcome.ToString();
            _stopMonth = reps.Count;
            _rank = session.Rank();
            _peakDebt = peak;
            _finalCompliance = s.Compliance;
            EnterScreen("end");
            Flush();
        }

        public static void Flush()
        {
            if (!_active || _flushed) return;
            AccumulateActiveDwell(Time.realtimeSinceStartup);
            _activeScreen = null;
            _flushed = true;

            string json = BuildJson();
            LastJson = json;

#if !(UNITY_WEBGL && !UNITY_EDITOR)
            try
            {
                string ts = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff", CultureInfo.InvariantCulture);
                string path = Path.Combine(Application.persistentDataPath, $"playtest_telemetry_{ts}.json");
                Directory.CreateDirectory(Application.persistentDataPath);
                File.WriteAllText(path, json, new UTF8Encoding(false));
                LastWrittenPath = path;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PracticeTelemetry] Failed to write local JSON: {ex.Message}");
            }
#endif
        }

        public static void CancelAndReset()
        {
            _active = false;
            _flushed = false;
            _activeScreen = null;
            _langSwitches.Clear();
            _dwellMs.Clear();
            _helpClicks.Clear();
            _revisionsPerMonth.Clear();
            LastWrittenPath = null;
            LastJson = null;
        }

        static string BuildJson()
        {
            var ic = CultureInfo.InvariantCulture;
            _sb.Clear();
            _sb.Append("{\n");
            _sb.Append($"  \"schema\": \"{SchemaVersion}\",\n");
            _sb.Append("  \"mode\": \"practice\",\n");
            _sb.Append($"  \"lang_initial\": \"{_langInitial}\",\n");

            _sb.Append("  \"lang_switches\": [");
            for (int i = 0; i < _langSwitches.Count; i++)
            {
                if (i > 0) _sb.Append(", ");
                var sw = _langSwitches[i];
                _sb.Append($"{{\"month\": {sw.Month}, \"from\": \"{sw.From}\", \"to\": \"{sw.To}\"}}");
            }
            _sb.Append("],\n");

            _sb.Append($"  \"resolution\": \"{Screen.width}x{Screen.height}\",\n");
            _sb.Append($"  \"reduced_motion\": {(UIAssets.ReducedMotion ? "true" : "false")},\n");
            _sb.Append($"  \"muted\": {(SoundManager.Muted ? "true" : "false")},\n");
            _sb.Append($"  \"ruleset_hash\": \"{Balance.RulesetHash}\",\n");

            _sb.Append("  \"screen_dwell_ms\": {");
            int di = 0;
            foreach (var kv in _dwellMs)
            {
                if (di++ > 0) _sb.Append(", ");
                _sb.Append($"\"{Escape(kv.Key)}\": {kv.Value}");
            }
            _sb.Append("},\n");

            _sb.Append("  \"help_clicks\": {");
            int hi = 0;
            foreach (var kv in _helpClicks)
            {
                if (hi++ > 0) _sb.Append(", ");
                _sb.Append($"\"{Escape(kv.Key)}\": {kv.Value}");
            }
            _sb.Append("},\n");

            _sb.Append($"  \"dispatch_anim\": {{\"shown\": {_dispatchShown}, \"skipped\": {_dispatchSkipped}, \"skipped_from_m4\": {_dispatchSkippedFromM4}}},\n");

            _sb.Append("  \"decision_revisions_per_month\": [");
            for (int i = 0; i < _revisionsPerMonth.Count; i++)
            {
                if (i > 0) _sb.Append(", ");
                _sb.Append(_revisionsPerMonth[i]);
            }
            _sb.Append("],\n");

            _sb.Append($"  \"risk_confirm_cancels\": {_riskConfirmCancels},\n");
            _sb.Append($"  \"outcome\": \"{Escape(_outcome)}\",\n");
            _sb.Append($"  \"stop_month\": {_stopMonth},\n");
            _sb.Append($"  \"rank\": \"{Escape(_rank)}\",\n");
            _sb.Append($"  \"peak_debt\": {_peakDebt.ToString("0.00", ic)},\n");
            _sb.Append($"  \"final_compliance\": {_finalCompliance}\n");
            _sb.Append("}\n");
            return _sb.ToString();
        }

        static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
