using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Game.UI.Localization;

namespace Game.UI
{
    // Hộp xác nhận rủi ro thanh khoản trước khi chốt tháng khi StressPeakDebt > DebtLimit
    public sealed class RiskConfirmPopup : MonoBehaviour, ICancelHandler
    {
        GameObject _root;
        TextMeshProUGUI _title, _detail, _prompt, _cancelTxt, _confirmTxt;
        Button _cancelBtn, _confirmBtn;
        double _stressPeakDebt;
        Action _onConfirm;
        Action _onCancel;
        GameObject _previousSelected;

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Build(Transform parent)
        {
            if (_root != null) return;
            _root = UIFactory.Panel(parent, "RiskConfirmPopup", new Color(0.02f, 0.06f, 0.05f, 0.90f), false);
            UIFactory.Stretch(_root);
            UIFactory.EnsureOverlayGroup(_root);

            var card = UIFactory.Panel(_root.transform, "RiskCard", UITheme.PanelBg, true);
            UIFactory.SetRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-340, -160), new Vector2(340, 160));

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

            _confirmBtn = UIFactory.Button(card.transform, "BtnConfirm", "", UITheme.Crimson, UITheme.TextDark, 16, Confirm);
            _confirmTxt = _confirmBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_confirmBtn.gameObject, new Vector2(0.5f, 0), new Vector2(1, 0), new Vector2(8, 26), new Vector2(-28, 76));

            _root.SetActive(false);
        }

        void Update()
        {
            if (IsOpen && UIFactory.IsCancelPressed()) Cancel();
        }

        public void OnCancel(BaseEventData eventData)
        {
            if (IsOpen) Cancel();
        }

        public void Show(double stressPeakDebt, Action onConfirm, Action onCancel)
        {
            _stressPeakDebt = stressPeakDebt;
            _onConfirm = onConfirm;
            _onCancel = onCancel;
            _previousSelected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _root.SetActive(true);
            RefreshLocalization();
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
            var cb = _onCancel;
            Close();
            cb?.Invoke();
        }

        void Close()
        {
            _onConfirm = null;
            _onCancel = null;
            if (_root != null) _root.SetActive(false);
            if (_previousSelected != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_previousSelected);
        }

        public void RefreshLocalization()
        {
            if (_root == null || !_root.activeSelf) return;
            _title.text = "▲ " + T("risk_confirm_title");
            _detail.text = F("risk_confirm_detail", GoldenSeasonView.FormatThresholdNumber(_stressPeakDebt, Game.Core.Balance.DebtLimit));
            _prompt.text = T("confirm_risk");
            _cancelTxt.text = T("cancel");
            _confirmTxt.text = T("confirm");
        }
    }
}
