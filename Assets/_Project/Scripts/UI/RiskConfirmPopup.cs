using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Game.UI.Localization;

namespace Game.UI
{
    // Hộp xác nhận rủi ro thanh khoản trước khi chốt tháng khi StressPeakDebt > DebtLimit
    public sealed class RiskConfirmPopup : MonoBehaviour
    {
        GameObject _root;
        CanvasGroup _rootGroup;
        RectTransform _cardRt;
        PopupAnimator _animator;
        TextMeshProUGUI _title, _detail, _prompt, _cancelTxt, _confirmTxt;
        Button _cancelBtn, _confirmBtn;
        double _baseDebt, _stressPeakDebt;
        Action _onConfirm;
        Action _onCancel;
        GameObject _previousSelected;

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Build(Transform parent)
        {
            if (_root != null) return;
            _root = UIFactory.Panel(parent, "RiskConfirmPopup", UITheme.ScrimModal, false, raycastTarget: true);
            UIFactory.Stretch(_root);
            _rootGroup = UIFactory.EnsureOverlayGroup(_root);

            var card = UIFactory.LedgerPanel(_root.transform, "RiskCard", UITheme.PanelBg, recessed: false, raycastTarget: false);
            _cardRt = card.GetComponent<RectTransform>();
            UIFactory.SetRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-340, -160), new Vector2(340, 160));
            _animator = _root.AddComponent<PopupAnimator>();
            _animator.Configure(_rootGroup, card.GetComponent<RectTransform>(), 0.18f);

            _title = UIFactory.Tmp(card.transform, "", 20, FontStyles.Bold, UITheme.CrimsonText, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_title.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -56), new Vector2(-28, -18));

            var box = UIFactory.Panel(card.transform, "DetailBox", UITheme.CrimsonBg, true);
            UIFactory.SetRect(box, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -162), new Vector2(-28, -68));
            _detail = UIFactory.Tmp(box.transform, "", 15, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            _detail.lineSpacing = 8f;
            UIFactory.SetRect(_detail.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 8), new Vector2(-14, -8));

            _prompt = UIFactory.Tmp(card.transform, "", 14, FontStyles.Bold, UITheme.Amber, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_prompt.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -206), new Vector2(-28, -172));

            _cancelBtn = UIFactory.Button(card.transform, "BtnCancel", "", UITheme.CardElevated, UITheme.TextPrimary, 16, Cancel);
            _cancelTxt = _cancelBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_cancelBtn.gameObject, new Vector2(0, 0), new Vector2(0.5f, 0), new Vector2(28, 26), new Vector2(-8, 76));

            _confirmBtn = UIFactory.Button(card.transform, "BtnConfirm", "", UITheme.Crimson, Color.white, 16, Confirm);
            _confirmTxt = _confirmBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_confirmBtn.gameObject, new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(8, 26), new Vector2(-28, 76));

            UIFactory.AttachCancelTarget(_root, Cancel, () => IsOpen);
            _root.SetActive(false);
        }

        public void Show(double baseDebt, double stressPeakDebt, Action onConfirm, Action onCancel)
        {
            _baseDebt = baseDebt;
            _stressPeakDebt = stressPeakDebt;
            _onConfirm = onConfirm;
            _onCancel = onCancel;
            _previousSelected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _root.SetActive(true);
            RefreshLocalization();
            _animator?.PlayOpen();
            UIJuice.ShakeHorizontal(_cardRt, 4f, 0.25f);
            SoundManager.Play(SfxId.Warn, 0.85f);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_cancelBtn.gameObject);
        }

        public void Confirm()
        {
            var cb = _onConfirm;
            Close();
            cb?.Invoke();
        }

        public void Cancel()
        {
            PracticeTelemetry.RecordRiskConfirmCancel();
            var cb = _onCancel;
            Close();
            cb?.Invoke();
        }

        void Close()
        {
            _onConfirm = null;
            _onCancel = null;
            if (_root != null) _root.SetActive(false);
            var prev = _previousSelected;
            _previousSelected = null;
            UIFactory.RestoreSelection(prev);
        }

        public void RefreshLocalization()
        {
            if (_root == null || !_root.activeSelf) return;
            _title.text = "▲ " + T("risk_confirm_title");
            _detail.text = F("risk_base", GoldenSeasonView.FormatThresholdNumber(_baseDebt, Game.Core.Balance.DebtLimit)) + "\n" + F("stress", GoldenSeasonView.FormatThresholdNumber(_stressPeakDebt, Game.Core.Balance.DebtLimit));
            _prompt.text = T("confirm_risk");
            _cancelTxt.text = T("cancel");
            _confirmTxt.text = T("confirm");
        }
    }
}
