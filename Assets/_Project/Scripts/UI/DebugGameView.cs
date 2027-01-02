#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Game.Core;
using UnityEngine;
using static Game.UI.Localization;

namespace Game.UI
{
    // UI tạm (IMGUI) chỉ bật trong Editor hoặc Development Build; bản phát hành không chứa giao diện phụ này
    public sealed class DebugGameView : MonoBehaviour
    {
        GameSession _game;
        MonthReportSnapshot _report;
        Decision _d = new Decision();
        string _id = "SV001", _seed = "2026";
        string _err = "";

        void OnGUI()
        {
            GUILayout.BeginArea(new Rect(20, 20, 540, Screen.height - 40));
            GUILayout.BeginHorizontal();
            foreach (Lang l in System.Enum.GetValues(typeof(Lang)))
                if (GUILayout.Button(l.ToString())) Current = l;
            GUILayout.EndHorizontal();

            if (_game == null) DrawStart(); else DrawGame();
            GUILayout.EndArea();
        }

        void DrawStart()
        {
            GUILayout.Label(T("student_id")); _id = GUILayout.TextField(_id);
            GUILayout.Label(T("seed_label")); _seed = GUILayout.TextField(_seed);
            if (!string.IsNullOrEmpty(_err)) GUILayout.Label(_err);
            if (GUILayout.Button(T("start")))
            {
                try { _game = new GameSession(_id, _seed); _err = ""; }
                catch (System.ArgumentException ex) { _err = ex.Message; }
            }
        }

        void DrawGame()
        {
            var s = _game.State;
            GUILayout.Label($"{T("month")} {s.Month} | {T("cash")} {s.Cash:0.00} | {T("debt")} {s.Debt:0.00} | {T("receivable")} {s.Receivables:0.00}");
            GUILayout.Label($"{T("profit")} {s.Profit:0.00} | {T("compliance")} {s.Compliance} | {T("quality")} {s.Quality}% | {T("trust")} {s.FarmerTrust}/{s.BuyerTrust} | {T("load")} {s.Load}%");

            if (_report != null)
                GUILayout.Box($"T{_report.Month}: +{_report.Revenue:0.00} / -{_report.Costs:0.00}\n{T("accepted")} {_report.Accepted}, {T("rejected")} {_report.Rejected}, {T("destroyed")} {_report.Destroyed}\n{(_report.EventKey == null ? "" : T(_report.EventKey))}");

            if (s.Outcome != Outcome.Playing)
            {
                GUILayout.Label($"{_game.StudentId} | {_game.Seed} | {T(s.Outcome.ToString())} | {_game.Rank()}");
                if (GUILayout.Button(T("copy_code"))) GUIUtility.systemCopyBuffer = ReplayLabel.Encode(_game, false);
                if (GUILayout.Button(T("restart"))) { _game = null; _report = null; _d = new Decision(); }
                return;
            }

            var m = Balance.Calendar[s.Month - 1];
            GUILayout.Label($"{T("price")} {m.Buy:0.00} → {m.Sell:0.00} | {T("border")} {m.BorderDays} | {T("risk")} {m.Risk:P0}");
            _d.Containers = Slider("containers", _d.Containers, s.MaxContainers);
            _d.LinkedShare = Slider("linked", Mathf.RoundToInt(_d.LinkedShare * 10), 10) / 10f;
            _d.RoadShare = Slider("road", Mathf.RoundToInt(_d.RoadShare * 10), 10) / 10f;
            _d.Testing = (TestTiming)GUILayout.Toolbar((int)_d.Testing, new[] { T("test_farm"), T("test_pack") });
            if (s.BuyerTrust < Balance.BuyerTrustForcedConsign)
            {
                _d.Payment = Payment.Consignment;
                GUILayout.Label(T("forced_consign"));
            }
            else
            {
                _d.Payment = (Payment)GUILayout.Toolbar((int)_d.Payment, new[] { T("pay_now"), T("pay_consign") });
            }
            if (s.CanInvestColdStorage) _d.BuyColdStorage = GUILayout.Toggle(_d.BuyColdStorage, T("cold"));
            if (s.CanInvestExpandPlant) _d.ExpandPlant = GUILayout.Toggle(_d.ExpandPlant, T("expand"));
            if (GUILayout.Button(F("close_month", s.Month)))
            {
                _report = _game.Play(_d);
                _d.BuyColdStorage = false;
                _d.ExpandPlant = false;
            }
        }

        static int Slider(string key, int value, int max)
        {
            GUILayout.Label($"{T(key)}: {value}");
            return Mathf.RoundToInt(GUILayout.HorizontalSlider(value, 0, max));
        }
    }
}
#endif
