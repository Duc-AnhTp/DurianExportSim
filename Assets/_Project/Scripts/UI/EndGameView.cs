using System;
using System.Collections.Generic;
using System.Globalization;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Game.UI.Localization;

namespace Game.UI
{
    // Thẻ tổng kết & nộp bài KHÔNG cuộn (tắt rich text), cooldown 0.6s cho BtnRestart, hộp xác nhận trước khi thoát,
    // Checklist 3 điều kiện thắng/thua/hạng, phân tích "Vì sao thắng/thua" & dải mini-bar xem lại T1..Tn
    public sealed class EndGameView : MonoBehaviour
    {
        GameObject _root;
        CanvasGroup _rootGroup;
        RectTransform _cardRt;
        PopupAnimator _animator;

        TextMeshProUGUI _title, _outcome, _modeBadge, _rankLabelTxt, _rankBadge, _rankComment;
        TextMeshProUGUI _chk12m, _chkProfit, _chkLimits;
        TextMeshProUGUI _stats, _diag, _lessons, _reviewHeader, _submitPrompt, _legacyNotice, _replayTitle, _copyBtnTxt, _restartBtnTxt;
        Image _rankCircle;
        TMP_InputField _replayField;
        Image _replayFieldBg;
        Button _copyBtn, _restartBtn;
        RectTransform _monthBarRoot;
        readonly List<GameObject> _monthButtons = new List<GameObject>();

        // Confirm restart modal
        GameObject _confirmRestartOverlay;
        Button _confirmNoBtn;
        GameObject _previousSelected;
        TextMeshProUGUI _confirmTitle, _confirmBody, _confirmYesTxt, _confirmNoTxt;

        float _copiedTimer;
        float _restartCooldown;
        string _copyStateKey = "copy_code";

        GameSession _session;
        bool _isGraded;
        Action _onRestart;
        Action<int> _onReviewMonth;

        public bool IsOpen => _root != null && _root.activeSelf;
        public bool IsConfirmRestartOpen => _confirmRestartOverlay != null && _confirmRestartOverlay.activeSelf;
        public bool HasVerticalScrollOnSubmissionCard => _root != null && _root.GetComponentInChildren<ScrollRect>(true) != null;
        public TMP_InputField ReplayField => _replayField;
        public string TitleText => _title != null ? _title.text : "";
        public string SubmissionCardText => _stats != null ? _stats.text : "";
        public string CopyButtonText => _copyBtnTxt != null ? _copyBtnTxt.text : "";
        public int ReviewMonthButtonCount => _monthButtons.Count;
        public RectTransform RestartButtonRect => _restartBtn != null ? _restartBtn.GetComponent<RectTransform>() : null;

        public Transform Card => _cardRt;
        public Transform Confirmation => IsConfirmRestartOpen ? _confirmRestartOverlay.transform : null;

        public void Build(Transform parent)
        {
            if (_root != null) return;
            _root = UIFactory.Panel(parent, "EndGameView", UITheme.ScrimEnd, false, raycastTarget: true);
            UIFactory.Stretch(_root);
            _rootGroup = UIFactory.EnsureOverlayGroup(_root);

            var card = UIFactory.LedgerPanel(_root.transform, "EndSubmissionCard", UITheme.PanelBg, recessed: false, raycastTarget: false);
            _cardRt = card.GetComponent<RectTransform>();
            // Taller card (-450..450) so BtnRestart sits strictly below MonthReportView.BtnContinue (-328..-276)
            UIFactory.SetRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-540, -450), new Vector2(540, 450));

            _animator = _root.AddComponent<PopupAnimator>();
            _animator.Configure(_rootGroup, _cardRt, 0.22f);

            _title = UIFactory.Tmp(card.transform, "", 23, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_title.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -48), new Vector2(-28, -12));

            _modeBadge = UIFactory.Tmp(card.transform, "", 12, FontStyles.Bold, UITheme.Cyan, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_modeBadge.gameObject, new Vector2(0, 1), new Vector2(0.35f, 1), new Vector2(32, -74), new Vector2(0, -48));

            _outcome = UIFactory.Tmp(card.transform, "", 17, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_outcome.gameObject, new Vector2(0.2f, 1), new Vector2(0.8f, 1), new Vector2(0, -76), new Vector2(0, -48));

            // Left: Rank circle + label
            _rankLabelTxt = UIFactory.Tmp(card.transform, "", 11, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_rankLabelTxt.gameObject, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -106), new Vector2(150, -86));

            var circle = new GameObject("RankCircle", typeof(RectTransform), typeof(Image));
            circle.transform.SetParent(card.transform, false);
            _rankCircle = circle.GetComponent<Image>();
            _rankCircle.sprite = UITheme.CircleSprite();
            UIFactory.SetRect(circle, new Vector2(0, 1), new Vector2(0, 1), new Vector2(46, -196), new Vector2(138, -104));
            _rankBadge = UIFactory.Tmp(circle.transform, "S", 44, FontStyles.Bold, UITheme.TextDark, TextAlignmentOptions.Center, false);
            UIFactory.Stretch(_rankBadge.gameObject);

            // Right of Rank circle: 3-condition checklist
            var chkBox = UIFactory.Panel(card.transform, "ChecklistBox", UITheme.CardBg, true);
            UIFactory.SetRect(chkBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(162, -198), new Vector2(-32, -88));
            _chk12m = UIFactory.Tmp(chkBox.transform, "", 13, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_chk12m.gameObject, new Vector2(0, 0.66f), new Vector2(1, 1), new Vector2(14, 0), new Vector2(-14, -4));
            _chkProfit = UIFactory.Tmp(chkBox.transform, "", 13, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_chkProfit.gameObject, new Vector2(0, 0.33f), new Vector2(1, 0.66f), new Vector2(14, 0), new Vector2(-14, 0));
            _chkLimits = UIFactory.Tmp(chkBox.transform, "", 13, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_chkLimits.gameObject, new Vector2(0, 0), new Vector2(1, 0.33f), new Vector2(14, 4), new Vector2(-14, 0));

            _rankComment = UIFactory.Tmp(card.transform, "", 13.5f, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_rankComment.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -242), new Vector2(-32, -204));

            var statCard = UIFactory.Panel(card.transform, "EndStats", UITheme.CardBg, true);
            UIFactory.SetRect(statCard, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -352), new Vector2(-32, -248));
            _stats = UIFactory.Tmp(statCard.transform, "", 13.5f, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.Center, richText: false);
            _stats.lineSpacing = 10f;
            UIFactory.SetRect(_stats.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 6), new Vector2(-14, -6));

            _diag = UIFactory.Tmp(card.transform, "", 12.5f, FontStyles.Normal, UITheme.TextMuted, TextAlignmentOptions.Center, richText: false);
            UIFactory.SetRect(_diag.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -384), new Vector2(-32, -358));

            var lesBox = UIFactory.Panel(card.transform, "EndLessons", UITheme.CardElevated, true);
            UIFactory.SetRect(lesBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -460), new Vector2(-32, -390));
            _lessons = UIFactory.Tmp(lesBox.transform, "", 12.5f, FontStyles.Italic, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, richText: false);
            _lessons.lineSpacing = 7f;
            UIFactory.SetRect(_lessons.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 5), new Vector2(-14, -5));

            // T1..Tn mini-bar for read-only review
            _reviewHeader = UIFactory.Tmp(card.transform, "", 12, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_reviewHeader.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -490), new Vector2(-32, -466));

            var barGo = new GameObject("MonthReviewBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            barGo.transform.SetParent(card.transform, false);
            _monthBarRoot = barGo.GetComponent<RectTransform>();
            UIFactory.SetRect(barGo, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -538), new Vector2(-32, -492));
            var mhl = barGo.GetComponent<HorizontalLayoutGroup>();
            mhl.spacing = 6;
            mhl.childAlignment = TextAnchor.MiddleCenter;
            mhl.childControlWidth = false;
            mhl.childControlHeight = false;
            mhl.childForceExpandWidth = false;
            mhl.childForceExpandHeight = false;

            _submitPrompt = UIFactory.Tmp(card.transform, "", 12.5f, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_submitPrompt.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -564), new Vector2(-32, -540));

            _legacyNotice = UIFactory.Tmp(card.transform, "", 11.5f, FontStyles.Italic, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_legacyNotice.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -588), new Vector2(-32, -566));

            _replayTitle = UIFactory.Tmp(card.transform, "", 12.5f, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_replayTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -616), new Vector2(-32, -592));

            var replayRim = UIFactory.Panel(card.transform, "ReplayFieldRim", UITheme.ReplayFieldBorder, true, raycastTarget: false);
            UIFactory.SetRect(replayRim, new Vector2(0, 1), new Vector2(1, 1), new Vector2(32, -708), new Vector2(-32, -620));
            _replayField = UIFactory.Input(replayRim.transform, "ReplayReadOnly", "", readOnly: true, multiLine: true, fontSize: 13f);
            _replayFieldBg = _replayField.GetComponent<Image>();
            _replayFieldBg.color = UITheme.PracticeFieldBg;
            if (_replayField.textComponent != null) _replayField.textComponent.color = UITheme.ReplayTextCream;
            UIFactory.SetRect(_replayField.gameObject, Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));

            // Bottom buttons strictly below y=-350 (EndSubmissionCard center=0, bottom=-450 -> button at y=[-426,-372], completely clear of MonthReportView.BtnContinue [-328,-276])
            _copyBtn = UIFactory.Button(card.transform, "BtnCopy", "", UITheme.Gold, UITheme.TextDark, 18, CopyReplayCode);
            _copyBtnTxt = _copyBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_copyBtn.gameObject, new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(32, 24), new Vector2(-10, 78));

            _restartBtn = UIFactory.Button(card.transform, "BtnRestart", "", UITheme.CardElevated, UITheme.TextDark, 16, RequestRestart);
            _restartBtnTxt = _restartBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_restartBtn.gameObject, new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(10, 24), new Vector2(-32, 78));

            BuildConfirmRestartOverlay(_root.transform);

            // Esc closes the confirm dialog if open; otherwise stays safely on EndGameView so run is never lost abruptly
            UIFactory.AttachCancelTarget(_root, () =>
            {
                if (IsConfirmRestartOpen) _confirmNoBtn.onClick.Invoke();
            }, () => IsOpen && IsConfirmRestartOpen);

            _root.SetActive(false);
        }

        void BuildConfirmRestartOverlay(Transform parent)
        {
            _confirmRestartOverlay = UIFactory.Panel(parent, "ConfirmRestartOverlay", UITheme.ScrimSub, false, raycastTarget: true);
            UIFactory.Stretch(_confirmRestartOverlay);

            var box = UIFactory.LedgerPanel(_confirmRestartOverlay.transform, "ConfirmCard", UITheme.PanelBg, recessed: false, raycastTarget: false);
            UIFactory.SetRect(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-310, -120), new Vector2(310, 120));

            _confirmTitle = UIFactory.Tmp(box.transform, "", 20, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_confirmTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -52), new Vector2(-24, -18));

            _confirmBody = UIFactory.Tmp(box.transform, "", 14, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.Center, false);
            _confirmBody.lineSpacing = 8f;
            UIFactory.SetRect(_confirmBody.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -138), new Vector2(-24, -60));

            _confirmNoBtn = UIFactory.Button(box.transform, "BtnStayCopy", "", UITheme.EmeraldDark, UITheme.TextPrimary, 15, () =>
            {
                _confirmRestartOverlay.SetActive(false);
                if (EventSystem.current != null && _copyBtn != null)
                    EventSystem.current.SetSelectedGameObject(_copyBtn.gameObject);
            });
            _confirmNoTxt = _confirmNoBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_confirmNoBtn.gameObject, new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(24, 22), new Vector2(-8, 72));

            var yesBtn = UIFactory.Button(box.transform, "BtnConfirmRestart", "", UITheme.Crimson, Color.white, 15, ConfirmRestartNow);
            _confirmYesTxt = yesBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(yesBtn.gameObject, new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(8, 22), new Vector2(-24, 72));

            _confirmRestartOverlay.SetActive(false);
        }

        void RequestRestart()
        {
            if (_restartCooldown > 0f) return;
            SoundManager.Play(SfxId.Click, 0.8f);
            _confirmRestartOverlay.SetActive(true);
            if (EventSystem.current != null && _confirmNoBtn != null)
                EventSystem.current.SetSelectedGameObject(_confirmNoBtn.gameObject);
        }

        public void ConfirmRestartNow()
        {
            _confirmRestartOverlay.SetActive(false);
            _onRestart?.Invoke();
        }

        void Update()
        {
            if (_restartCooldown > 0f)
            {
                _restartCooldown -= Time.unscaledDeltaTime;
                if (_restartCooldown <= 0f)
                {
                    _restartCooldown = 0f;
                    if (_restartBtn != null) _restartBtn.interactable = true;
                    if (_restartBtnTxt != null) _restartBtnTxt.text = T("restart");
                }
                else if (_restartBtnTxt != null)
                {
                    _restartBtnTxt.text = $"{T("restart")} ({_restartCooldown.ToString("0.0", CultureInfo.InvariantCulture)}s)";
                }
            }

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

        public void Show(GameSession session, bool isGradedMode, Action onRestart) =>
            Show(session, isGradedMode, onRestart, null);

        public void Show(GameSession session, bool isGradedMode, Action onRestart, Action<int> onReviewMonth)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _isGraded = isGradedMode;
            _onRestart = onRestart;
            _onReviewMonth = onReviewMonth;
            _copyStateKey = "copy_code";
            _copiedTimer = 0f;
            _restartCooldown = 0.6f;
            if (_restartBtn != null) _restartBtn.interactable = false;
            if (_confirmRestartOverlay != null) _confirmRestartOverlay.SetActive(false);

            _previousSelected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _root.SetActive(true);
            RefreshLocalization();
            _animator?.PlayOpen();
            string rank = _session.Rank();
            bool topRank = rank == "S" || rank == "A";
            UIJuice.PopScale(_rankCircle.transform, 0.65f, 0.30f);
            if (topRank) SoundManager.Play(SfxId.Fanfare, 0.9f);
            if (EventSystem.current != null && _copyBtn != null)
                EventSystem.current.SetSelectedGameObject(_copyBtn.gameObject);
        }

        public void Hide()
        {
            if (_confirmRestartOverlay != null) _confirmRestartOverlay.SetActive(false);
            if (_root != null) _root.SetActive(false);
            var prev = _previousSelected;
            _previousSelected = null;
            UIFactory.RestoreSelection(prev);
        }

        public void ClickRestartForTest() => RequestRestart();

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        static extern int CopyTextToClipboard(string text);
#endif

        public void CopyReplayCode()
        {
            if (_session == null) return;
            string code = ReplayLabel.Encode(_session, _isGraded);
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                int ok = CopyTextToClipboard(code);
                if (ok == 1) _copyStateKey = "copied";
                else
                {
                    _copyStateKey = "copy_manual";
                    SelectReplayFieldForManualCopy();
                }
            }
            catch
            {
                _copyStateKey = "copy_manual";
                SelectReplayFieldForManualCopy();
            }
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
            UIJuice.PunchScale(_copyBtn.transform, 0.05f, 0.14f);
            SoundManager.Play(SfxId.Click, 0.9f);
        }

        void SelectReplayFieldForManualCopy()
        {
            if (_replayField == null) return;
            _replayField.ActivateInputField();
            _replayField.Select();
        }

        void RebuildMonthReviewBar(IReadOnlyList<MonthReportSnapshot> reps)
        {
            for (int i = 0; i < _monthButtons.Count; i++)
                if (_monthButtons[i] != null) Destroy(_monthButtons[i]);
            _monthButtons.Clear();

            for (int i = 0; i < reps.Count; i++)
            {
                int monthIdx = i;
                var r = reps[i];
                Color bg = r.Unsettled ? UITheme.Crimson : (r.Profit >= 0 ? UITheme.EmeraldDark : UITheme.RowLossBg);
                string sym = r.Unsettled ? "!" : (r.Profit >= 0 ? "+" : "−");
                var btn = UIFactory.Button(_monthBarRoot, $"EndRev_M{r.Month}", $"{sym}{F("month_short", r.Month)}", bg, r.Unsettled ? Color.white : UITheme.TextPrimary, 14,
                    () => _onReviewMonth?.Invoke(monthIdx));
                btn.GetComponent<RectTransform>().sizeDelta = new Vector2(78f, 44f);
                _monthButtons.Add(btn.gameObject);
            }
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
            _modeBadge.text = T(_isGraded ? "replay_mode_submit" : "replay_mode_draft");
            bool completed = s.Outcome == Outcome.Completed;
            bool profitMet = s.Profit >= Balance.WinProfitThreshold;
            bool won = completed && profitMet;
            bool peakOk = peakDebt <= Balance.DebtLimit;
            bool phcOk = s.Compliance >= Balance.ComplianceMin;
            _outcome.text = string.Format(ic, T("end_stop_month_fmt"), reps.Count, T(s.Outcome.ToString()));
            _outcome.color = completed ? UITheme.Emerald : UITheme.CrimsonText;

            _rankLabelTxt.text = T("rank_label");
            _rankBadge.text = rank;
            _rankCircle.color = rank == "S" ? UITheme.Gold : rank == "A" ? UITheme.Emerald : rank == "B" ? UITheme.Cyan : rank == "C" ? UITheme.Amber : UITheme.Crimson;
            _rankBadge.color = rank == "S" ? UITheme.TextDark : Color.white;
            _rankComment.text = T("rank_" + rank);

            // Checklist 3 conditions (profit decoupled from won; peak debt & PHC displayed separately)
            _chk12m.text = (completed ? "✓ " : "X ") + T("end_chk_12m");
            _chk12m.color = completed ? UITheme.Emerald : UITheme.CrimsonText;
            _chkProfit.text = (profitMet ? "✓ " : "X ") + T("end_chk_profit");
            _chkProfit.color = profitMet ? UITheme.Emerald : UITheme.CrimsonText;
            _chkLimits.text = (peakOk ? "✓ " : "X ") + F("end_chk_peak_fmt", GoldenSeasonView.FormatThresholdNumber(peakDebt, Balance.DebtLimit))
                + "   |   " + (phcOk ? "✓ " : "X ") + F("end_chk_phc_fmt", s.Compliance);
            if (!peakOk) _chkLimits.text = _chkLimits.text.Replace("≤", ">");
            if (!phcOk) _chkLimits.text = _chkLimits.text.Replace("≥", "<");
            _chkLimits.color = peakOk && phcOk ? UITheme.Emerald : UITheme.TextPrimary;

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

            double safeWorst = double.IsInfinity(worstPnl) ? 0.0 : worstPnl;
            _diag.text = F("end_best_worst_fmt", worstMonth, safeWorst, peakMonth, peakDebt)
                + "  |  " + F("end_damage_fmt", totRej, totDes)
                + "  |  " + F("end_cold_exp_fmt", coldActiveMonths, expActiveMonths);

            var picks = new List<string>(2);
            if (won)
            {
                if (coldActiveMonths > 0 && picks.Count < 2) picks.Add(T("lesson_cold"));
                if (expActiveMonths > 0 && picks.Count < 2) picks.Add(T("lesson_expand"));
                if (picks.Count == 0) picks.Add(T("end_why_win_fallback"));
                if (picks.Count < 2) picks.Add(T("lesson_next"));
            }
            else
            {
                if (!peakOk) picks.Add(F("end_reason_bankrupt", peakMonth));
                if (!phcOk && picks.Count < 2) picks.Add(T("end_reason_revoked"));
                if (peakDebt > Balance.DebtLimit * Balance.LiquidityWarnRatio && picks.Count < 2) picks.Add(F("lesson_cash", peakMonth));
                if (totDes > 0 && picks.Count < 2) picks.Add(T("lesson_phc"));
                if (completed && s.Receivables > 0.01 && picks.Count < 2) picks.Add(T("lesson_pay"));
                if (coldActiveMonths > 0 && picks.Count < 2) picks.Add(T("lesson_cold"));
                if (expActiveMonths > 0 && picks.Count < 2) picks.Add(T("lesson_expand"));
                if (picks.Count < 2) picks.Add(T("lesson_next"));
            }
            _lessons.text = $"{T(won ? "end_why_win" : "end_why_loss")}: ● {picks[0]}" + (picks.Count > 1 ? $"\n● {picks[1]}" : "");

            _reviewHeader.text = T("end_review_months");
            RebuildMonthReviewBar(reps);

            if (_replayFieldBg != null) _replayFieldBg.color = UITheme.PracticeFieldBg;
            if (_replayField != null && _replayField.textComponent != null) _replayField.textComponent.color = UITheme.ReplayTextCream;
            if (_isGraded)
            {
                _submitPrompt.text = T("submit");
                _submitPrompt.color = UITheme.TextPrimary;
                _legacyNotice.gameObject.SetActive(true);
                _legacyNotice.text = T("legacy_code_notice");
                _replayTitle.text = T("replay_title");
            }
            else
            {
                _submitPrompt.text = T("end_practice_notice");
                _submitPrompt.color = UITheme.Amber;
                _legacyNotice.gameObject.SetActive(false);
                _replayTitle.text = T("replay_title_practice");
            }
            _replayField.text = ReplayLabel.Encode(_session, _isGraded);
            _copyBtnTxt.text = T(_copyStateKey);
            _restartBtnTxt.text = _restartCooldown > 0f
                ? $"{T("restart")} ({_restartCooldown.ToString("0.0", ic)}s)"
                : T("restart");

            _confirmTitle.text = T("end_confirm_restart_title");
            _confirmBody.text = T("end_confirm_restart_body");
            _confirmYesTxt.text = T("end_confirm_restart_yes");
            _confirmNoTxt.text = T("end_confirm_restart_no");
        }
    }
}
