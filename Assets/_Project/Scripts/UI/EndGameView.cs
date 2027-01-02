using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Game.UI.Localization;

namespace Game.UI
{
    // Thẻ tổng kết & nộp bài KHÔNG cuộn, tắt rich text cho mọi trường dữ liệu, hỗ trợ copy & chọn tay fallback
    public sealed class EndGameView : MonoBehaviour
    {
        GameObject _root;
        TextMeshProUGUI _title, _outcome, _modeBadge, _rankBadge, _rankComment, _stats, _diag, _lessons, _submitPrompt, _replayTitle, _copyBtnTxt, _restartBtnTxt;
        Image _rankCircle;
        TMP_InputField _replayField;
        float _copiedTimer;
        string _copyStateKey = "copy_code";

        GameSession _session;
        bool _isGraded;
        Action _onRestart;

        public bool IsOpen => _root != null && _root.activeSelf;
        public bool HasVerticalScrollOnSubmissionCard => _root != null && _root.GetComponentInChildren<ScrollRect>(true) != null;
        public TMP_InputField ReplayField => _replayField;
        public string TitleText => _title != null ? _title.text : "";
        public string SubmissionCardText => _stats != null ? _stats.text : "";
        public string CopyButtonText => _copyBtnTxt != null ? _copyBtnTxt.text : "";

        public void Build(Transform parent)
        {
            if (_root != null) return;
            _root = UIFactory.Panel(parent, "EndGameView", new Color(0.02f, 0.06f, 0.05f, 0.94f), false);
            UIFactory.Stretch(_root);
            UIFactory.EnsureOverlayGroup(_root);

            var card = UIFactory.Panel(_root.transform, "EndSubmissionCard", UITheme.PanelBg, true);
            UIFactory.SetRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-500, -400), new Vector2(500, 400));

            _title = UIFactory.Tmp(card.transform, "", 24, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_title.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -56), new Vector2(-28, -16));

            _modeBadge = UIFactory.Tmp(card.transform, "", 13, FontStyles.Bold, UITheme.Cyan, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_modeBadge.gameObject, new Vector2(0, 1), new Vector2(0.35f, 1), new Vector2(28, -90), new Vector2(0, -58));

            _outcome = UIFactory.Tmp(card.transform, "", 18, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_outcome.gameObject, new Vector2(0.2f, 1), new Vector2(0.8f, 1), new Vector2(0, -90), new Vector2(0, -58));

            var circle = new GameObject("RankCircle", typeof(RectTransform), typeof(Image));
            circle.transform.SetParent(card.transform, false);
            _rankCircle = circle.GetComponent<Image>();
            _rankCircle.sprite = UITheme.CircleSprite();
            UIFactory.SetRect(circle, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-48, -196), new Vector2(48, -100));
            _rankBadge = UIFactory.Tmp(circle.transform, "S", 46, FontStyles.Bold, UITheme.TextDark, TextAlignmentOptions.Center, false);
            UIFactory.Stretch(_rankBadge.gameObject);

            _rankComment = UIFactory.Tmp(card.transform, "", 15, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_rankComment.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -264), new Vector2(-36, -204));

            var statCard = UIFactory.Panel(card.transform, "EndStats", UITheme.CardBg, true);
            UIFactory.SetRect(statCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -390), new Vector2(-36, -272));
            _stats = UIFactory.Tmp(statCard.transform, "", 14, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.Center, richText: false);
            _stats.lineSpacing = 12f;
            UIFactory.SetRect(_stats.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 8), new Vector2(-14, -8));

            _diag = UIFactory.Tmp(card.transform, "", 13, FontStyles.Normal, UITheme.TextMuted, TextAlignmentOptions.Center, richText: false);
            UIFactory.SetRect(_diag.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -424), new Vector2(-36, -396));

            var lesBox = UIFactory.Panel(card.transform, "EndLessons", UITheme.CardElevated, true);
            UIFactory.SetRect(lesBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -508), new Vector2(-36, -430));
            _lessons = UIFactory.Tmp(lesBox.transform, "", 13, FontStyles.Italic, UITheme.Gold, TextAlignmentOptions.MidlineLeft, richText: false);
            _lessons.lineSpacing = 8f;
            UIFactory.SetRect(_lessons.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 6), new Vector2(-14, -6));

            _submitPrompt = UIFactory.Tmp(card.transform, "", 13, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_submitPrompt.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -538), new Vector2(-36, -514));

            _replayTitle = UIFactory.Tmp(card.transform, "", 13, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_replayTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -564), new Vector2(-36, -540));

            _replayField = UIFactory.Input(card.transform, "ReplayReadOnly", "", readOnly: true, multiLine: true, fontSize: 13f);
            UIFactory.SetRect(_replayField.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(36, -650), new Vector2(-36, -566));

            var copyBtn = UIFactory.Button(card.transform, "BtnCopy", "", UITheme.Emerald, UITheme.TextDark, 16, CopyReplayCode);
            _copyBtnTxt = copyBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(copyBtn.gameObject, new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(36, 28), new Vector2(-10, 82));

            var restartBtn = UIFactory.Button(card.transform, "BtnRestart", "", UITheme.Gold, UITheme.TextDark, 16, () => _onRestart?.Invoke());
            _restartBtnTxt = restartBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(restartBtn.gameObject, new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(10, 28), new Vector2(-36, 82));

            _root.SetActive(false);
        }

        void Update()
        {
            if (_copiedTimer > 0f)
            {
                _copiedTimer -= Time.unscaledDeltaTime;
                if (_copiedTimer <= 0f)
                {
                    _copyStateKey = "copy_code";
                    if (_copyBtnTxt != null) _copyBtnTxt.text = T(_copyStateKey);
                }
            }
        }

        public void Show(GameSession session, bool isGradedMode, Action onRestart)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _isGraded = isGradedMode;
            _onRestart = onRestart;
            _copyStateKey = "copy_code";
            _copiedTimer = 0f;
            _root.SetActive(true);
            RefreshLocalization();
        }

        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
        }

        public void CopyReplayCode()
        {
            if (_session == null) return;
            string code = _session.ReplayCode();
#if UNITY_WEBGL && !UNITY_EDITOR
            // Unity WebGL systemCopyBuffer chỉ ghi bộ đệm nội bộ player nên đọc lại vẫn khớp dù clipboard trình duyệt không nhận.
            // Chuyển thẳng sang chọn tay để tránh báo giả "copied" trên Safari/Chrome. (Cầu .jslib sẽ kiểm tra ở vòng QA WebGL trên Mac.)
            _copyStateKey = "copy_manual";
            SelectReplayFieldForManualCopy();
#else
            try
            {
                GUIUtility.systemCopyBuffer = code;
                if (!string.Equals(GUIUtility.systemCopyBuffer, code, StringComparison.Ordinal))
                    throw new InvalidOperationException("Clipboard write mismatch");
                _copyStateKey = "copied";
            }
            catch
            {
                _copyStateKey = "copy_manual";
                SelectReplayFieldForManualCopy();
            }
#endif
            _copiedTimer = 2.5f;
            if (_copyBtnTxt != null) _copyBtnTxt.text = T(_copyStateKey);
        }

        void SelectReplayFieldForManualCopy()
        {
            if (_replayField == null) return;
            _replayField.ActivateInputField();
            _replayField.Select();
        }

        public void RefreshLocalization()
        {
            if (_root == null || !_root.activeSelf || _session == null) return;
            var ic = CultureInfo.InvariantCulture;
            var s = _session.State;
            var reps = _session.Reports;
            string rank = _session.Rank();

            double peakDebt = 0; int peakMonth = 1;
            double worstPnl = double.PositiveInfinity; int worstMonth = 1;
            int totRej = 0, totDes = 0, coldActiveMonths = 0, expActiveMonths = 0;
            for (int i = 0; i < reps.Count; i++)
            {
                var r = reps[i];
                if (r.PeakDebt >= peakDebt) { peakDebt = r.PeakDebt; peakMonth = r.Month; }
                if (r.Profit < worstPnl) { worstPnl = r.Profit; worstMonth = r.Month; }
                totRej += r.Rejected;
                totDes += r.Destroyed;
                if (s.ColdStorageReadyMonth > 0 && r.Month >= s.ColdStorageReadyMonth) coldActiveMonths++;
                if (s.ExpandReadyMonth > 0 && r.Month >= s.ExpandReadyMonth) expActiveMonths++;
            }

            _title.text = T("end_title");
            _modeBadge.text = T(_isGraded ? "graded" : "practice");
            bool won = s.Outcome == Outcome.Completed && s.Profit >= Balance.WinProfitThreshold;
            _outcome.text = string.Format(ic, T("end_stop_month_fmt"), reps.Count, T(s.Outcome.ToString()));
            _outcome.color = s.Outcome == Outcome.Completed ? UITheme.Emerald : UITheme.CrimsonText;

            _rankBadge.text = rank;
            _rankCircle.color = rank == "S" ? UITheme.Gold : rank == "A" ? UITheme.Emerald : rank == "B" ? UITheme.Cyan : rank == "C" ? UITheme.Amber : UITheme.Crimson;
            _rankComment.text = T("rank_" + rank);

            var u = T("unit_bil");
            double pThreshold = Math.Abs(s.Profit - Balance.RankSProfit) < 0.01 ? Balance.RankSProfit
                : Math.Abs(s.Profit - Balance.RankAProfit) < 0.01 ? Balance.RankAProfit
                : Balance.WinProfitThreshold;
            string pRaw = GoldenSeasonView.FormatThresholdNumber(s.Profit, pThreshold);
            string pFmt = s.Profit > 0 ? "+" + pRaw : pRaw;
            string dFmt = GoldenSeasonView.FormatThresholdNumber(s.Debt, Balance.DebtLimit);
            _stats.text =
                $"{T("game_title")} — {T(won ? "won" : "missed")}\n" +
                $"{T("student_id")}: {_session.StudentId}   |   {T("seed_badge_label")}: {_session.Seed}   |   {T("version")}: {Balance.RulesetVersion}   |   {T("rules_hash")}: {Balance.RulesetHash}\n" +
                $"{T("profit")}: {pFmt} {u}   |   {T("cash")}: {s.Cash.ToString("0.00", ic)} {u}   |   {T("receivable")}: {s.Receivables.ToString("0.00", ic)} {u}\n" +
                $"{T("debt")}: {dFmt} {u}   |   {T("peak")}: {GoldenSeasonView.FormatThresholdNumber(peakDebt, Balance.DebtLimit)} {u}   |   {T("compliance")}: {s.Compliance}/100";

            _diag.text = string.Format(ic, T("end_diag_fmt"), peakMonth, worstMonth, totRej, totDes, coldActiveMonths, expActiveMonths);

            var picks = new List<string>(2);
            if (peakDebt > Balance.DebtLimit * Balance.LiquidityWarnRatio) picks.Add(F("lesson_cash", peakMonth));
            if (totDes > 0 && picks.Count < 2) picks.Add(T("lesson_phc"));
            if (s.ColdStorageReadyMonth > 0 && picks.Count < 2) picks.Add(T("lesson_cold"));
            if (s.ExpandReadyMonth > 0 && picks.Count < 2) picks.Add(T("lesson_expand"));
            if (picks.Count < 2) picks.Add(T("lesson_next"));
            _lessons.text = $"{T("end_lessons_title")}: ● {picks[0]}" + (picks.Count > 1 ? $"\n● {picks[1]}" : "");

            _submitPrompt.text = T("submit");
            _replayTitle.text = T("replay_title");
            _replayField.text = _session.ReplayCode();
            _copyBtnTxt.text = T(_copyStateKey);
            _restartBtnTxt.text = T("restart");
        }
    }
}
