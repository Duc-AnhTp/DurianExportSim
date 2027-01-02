using System;
using System.Globalization;
using System.Text;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Game.UI.Localization;

namespace Game.UI
{
    // Overlay báo cáo tách kỳ cho tháng k: Lựa chọn -> Thị trường -> Kết quả + Cầu nối dòng tiền 4 bước
    public sealed class MonthReportView : MonoBehaviour, ICancelHandler
    {
        GameObject _root;
        TextMeshProUGUI _title, _eventText, _summaryText, _ledgerText, _lessonText, _reviewBadge, _continueBtnTxt;
        Button _continueBtn;

        MonthReportSnapshot _report;
        Decision _decision;
        bool _isReviewMode;
        Action _onContinue;
        GameObject _previousSelected;

        public bool IsOpen => _root != null && _root.activeSelf;
        public string TitleText => _title != null ? _title.text : "";
        public string RenderedLedgerText => _ledgerText != null ? _ledgerText.text : "";
        public string DelayDisplayText { get; private set; } = "";

        public void Build(Transform parent)
        {
            if (_root != null) return;
            _root = UIFactory.Panel(parent, "MonthReportView", new Color(0.02f, 0.06f, 0.05f, 0.90f), false);
            UIFactory.Stretch(_root);
            UIFactory.EnsureOverlayGroup(_root);

            var card = UIFactory.Panel(_root.transform, "ReportCard", UITheme.PanelBg, true);
            UIFactory.SetRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460, -350), new Vector2(460, 350));

            _title = UIFactory.Tmp(card.transform, "", 24, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_title.gameObject, new Vector2(0, 1), new Vector2(0.72f, 1), new Vector2(28, -60), new Vector2(0, -18));

            _reviewBadge = UIFactory.Tmp(card.transform, "", 13, FontStyles.Bold, UITheme.Cyan, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_reviewBadge.gameObject, new Vector2(0.72f, 1), new Vector2(1, 1), new Vector2(0, -60), new Vector2(-28, -18));

            var evBox = UIFactory.Panel(card.transform, "EventBox", UITheme.CardBg, true);
            UIFactory.SetRect(evBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -118), new Vector2(-28, -68));
            _eventText = UIFactory.Tmp(evBox.transform, "", 14, FontStyles.Bold, UITheme.CrimsonText, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_eventText.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 6), new Vector2(-14, -6));

            var sr = UIFactory.ScrollArea(card.transform, "ReportScroll", out var content);
            UIFactory.SetRect(sr.gameObject, new Vector2(0, 0), new Vector2(1, 1), new Vector2(28, 92), new Vector2(-28, -128));

            var sumCard = UIFactory.Panel(content, "SummaryCard", UITheme.CardBg, true);
            _summaryText = UIFactory.Tmp(sumCard.transform, "", 15, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
            _summaryText.lineSpacing = 12f;
            UIFactory.SetRect(_summaryText.gameObject, Vector2.zero, Vector2.one, new Vector2(16, 12), new Vector2(-16, -12));
            sumCard.AddComponent<LayoutElement>().minHeight = 96f;

            var ledCard = UIFactory.Panel(content, "LedgerCard", UITheme.CardBg, true);
            _ledgerText = UIFactory.Tmp(ledCard.transform, "", 14, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.TopLeft, false);
            _ledgerText.lineSpacing = 10f;
            UIFactory.SetRect(_ledgerText.gameObject, Vector2.zero, Vector2.one, new Vector2(16, 12), new Vector2(-16, -12));
            ledCard.AddComponent<LayoutElement>().minHeight = 250f;

            var lesCard = UIFactory.Panel(content, "LessonCard", UITheme.CardElevated, true);
            _lessonText = UIFactory.Tmp(lesCard.transform, "", 14, FontStyles.Italic, UITheme.Gold, TextAlignmentOptions.TopLeft, false);
            _lessonText.lineSpacing = 8f;
            UIFactory.SetRect(_lessonText.gameObject, Vector2.zero, Vector2.one, new Vector2(16, 12), new Vector2(-16, -12));
            lesCard.AddComponent<LayoutElement>().minHeight = 64f;

            _continueBtn = UIFactory.Button(card.transform, "BtnContinue", "", UITheme.Gold, UITheme.TextDark, 18, CloseAndContinue);
            _continueBtnTxt = _continueBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_continueBtn.gameObject, new Vector2(0, 0), new Vector2(1, 0), new Vector2(28, 22), new Vector2(-28, 74));

            _root.SetActive(false);
        }

        void Update()
        {
            if (IsOpen && _isReviewMode && UIFactory.IsCancelPressed())
                CloseAndContinue();
        }

        public void OnCancel(BaseEventData eventData)
        {
            if (IsOpen && _isReviewMode)
                CloseAndContinue();
        }

        public void Show(MonthReportSnapshot report, Decision decision, bool isReviewMode, Action onContinue)
        {
            if (report == null) throw new ArgumentNullException(nameof(report));
            _report = report;
            _decision = decision != null ? decision.Clone() : new Decision();
            _isReviewMode = isReviewMode;
            _onContinue = onContinue;
            _previousSelected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;

            _root.SetActive(true);
            RefreshLocalization();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_continueBtn.gameObject);
        }

        public void Hide()
        {
            if (_root != null) _root.SetActive(false);
            if (_previousSelected != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_previousSelected);
        }

        void CloseAndContinue()
        {
            var cb = _onContinue;
            _onContinue = null;
            Hide();
            cb?.Invoke();
        }

        public void RefreshLocalization()
        {
            if (_root == null || !_root.activeSelf || _report == null) return;
            var ic = CultureInfo.InvariantCulture;
            var r = _report;

            _title.text = F("report_title", r.Month);
            _reviewBadge.gameObject.SetActive(_isReviewMode);
            _reviewBadge.text = T("mr_review_badge");

            bool hasEv = !string.IsNullOrEmpty(r.EventKey);
            string evDesc = hasEv ? $"{T(r.EventKey)} — {T("ev_desc_" + r.EventKey)}" : T("no_event");
            _eventText.color = hasEv ? UITheme.CrimsonText : UITheme.Emerald;
            _eventText.text = (hasEv ? "▲ " : "● ") + F("last_event", r.Month) + ": " + evDesc;

            string testLabel = _decision.Testing == TestTiming.AtFarm ? T("ui_test_farm_short") : T("ui_test_pack_short");
            string payLabel = (_decision.Payment == Payment.Upfront && !r.ForcedConsignment) ? T("ui_pay_now_short") : T("ui_pay_consign_short");
            int lnkPct = Mathf.RoundToInt(ReplayCodec.Snap(_decision.LinkedShare) * 100f);
            int rdPct = Mathf.RoundToInt(ReplayCodec.Snap(_decision.RoadShare) * 100f);

            DelayDisplayText = r.Accepted > 0
                ? F("days_fmt", r.DelayDaysExact.ToString("0.0", ic))
                : T("delay_empty_dash");

            var sum = new StringBuilder();
            sum.AppendLine(string.Format(ic, T("mr_choice_fmt"), _decision.Containers, lnkPct, rdPct, testLabel, payLabel));
            sum.AppendLine(string.Format(ic, T("mr_market_fmt"), r.Month, hasEv ? T(r.EventKey) : T("no_event")));
            sum.Append($"{T("accepted")}: {r.Accepted} | {T("rejected")}: {r.Rejected} | {T("destroyed")}: {r.Destroyed} | {T("days_wait")}: {DelayDisplayText}");
            if (r.Unsettled)
            {
                sum.AppendLine();
                sum.Append($"▲ {T("unsettled")} — {T("mr_unsettled_sold")}");
            }
            else
            {
                sum.Append($" | {F("export_t", r.Accepted * Balance.ExportKgPerContainer / 1000)} | {string.Format(ic, T("offgrade_t"), r.OffGradeKg / 1000.0)}");
            }
            _summaryText.text = sum.ToString();

            var u = T("unit_bil");
            string Fmt(double v) => v.ToString("0.00", ic);
            string FmtPeak(double v) => GoldenSeasonView.FormatThresholdNumber(v, Balance.DebtLimit);
            var led = new StringBuilder();
            led.AppendLine($"1) {T("opening")}: {Fmt(r.OpeningCash)} {u} | {T("collect")}: +{Fmt(r.PriorReceivablesCollected)} {u}");
            led.AppendLine($"2) {T("ledger_cost")}: -{Fmt(r.Costs)} {u} ({T("interest")}: {Fmt(r.Interest)} {u}) | {T("ledger_capex")}: -{Fmt(r.Capex)} {u}");
            led.AppendLine($"   {T("new_debt")}: +{Fmt(r.NewDebt)} {u} | {T("peak")}: {FmtPeak(r.PeakDebt)} {u}");
            if (r.Unsettled)
            {
                led.AppendLine($"3) {T("ledger_rev")}: 0.00 {u} ({T("unsettled")})");
            }
            else
            {
                led.AppendLine($"3) {T("sales")}: +{Fmt(r.ExportSales)} {u} | {T("salvage")}: +{Fmt(r.SalvageRecovery)} {u} | {T("offgrade")}: +{Fmt(r.OffGradeRevenue)} {u}");
                led.AppendLine($"   {T("ledger_rev")}: +{Fmt(r.Revenue)} {u} | {T("deferred")}: {Fmt(r.ReceivablesAfter)} {u} | {T("received")}: {Fmt(r.CollectedThisMonth)} {u}");
            }
            led.AppendLine($"   {T("depr")}: -{Fmt(0.5 * r.Capex)} {u} | {T("ledger_profit")}: {r.Profit.ToString("+0.00;-0.00;0.00", ic)} {u}");
            led.Append($"4) {T("repay")}: -{Fmt(r.Repaid)} {u} | {T("closing")}: {Fmt(r.CashAfter)} {u} | {T("debt")}: {FmtPeak(r.DebtAfter)} {u} | {T("quality")}: {r.QualityAfter}% | {T("compliance")}: {r.ComplianceAfter}");
            _ledgerText.text = led.ToString();

            string lessonKey = r.Month == 1 ? "predict_t1"
                : r.Month == 5 ? "predict_t5"
                : r.Month == 12 ? "predict_t12"
                : r.PeakDebt > Balance.DebtLimit * Balance.LiquidityWarnRatio ? "lesson_cash"
                : r.Destroyed > 0 ? "lesson_phc"
                : r.ReceivablesAfter > 0 ? "lesson_pay"
                : "lesson_next";
            _lessonText.text = lessonKey == "lesson_cash" ? F(lessonKey, r.Month) : T(lessonKey);
            _continueBtnTxt.text = _isReviewMode ? T("btn_close_short") : T("next");
        }
    }
}
