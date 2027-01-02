using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Game.UI.Localization;

namespace Game.UI
{
    // Hộp hướng dẫn 4 thẻ (how_1..4) có Bỏ qua/Quay lại/Tiếp tục, bẫy focus và phím Esc
    public sealed class HelpPopup : MonoBehaviour, ICancelHandler
    {
        static readonly string[] CardKeys = { "how_1", "how_2", "how_3", "how_4" };

        GameObject _root;
        TextMeshProUGUI _title, _stepText, _goalText, _bodyText;
        TextMeshProUGUI _skipTxt, _backTxt, _nextTxt;
        Button _backBtn, _nextBtn, _skipBtn;
        int _index;
        Action _onDone;
        GameObject _previousSelected;

        public bool IsOpen => _root != null && _root.activeSelf;
        public int CurrentIndex => _index;

        public void Build(Transform parent)
        {
            if (_root != null) return;
            _root = UIFactory.Panel(parent, "HelpPopup", new Color(0.02f, 0.06f, 0.05f, 0.90f), false);
            UIFactory.Stretch(_root);
            UIFactory.EnsureOverlayGroup(_root);

            var card = UIFactory.Panel(_root.transform, "HelpCard", UITheme.PanelBg, true);
            UIFactory.SetRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-380, -210), new Vector2(380, 210));

            _title = UIFactory.Tmp(card.transform, "", 22, FontStyles.Bold, UITheme.Gold, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_title.gameObject, new Vector2(0, 1), new Vector2(0.7f, 1), new Vector2(28, -56), new Vector2(0, -18));

            _stepText = UIFactory.Tmp(card.transform, "", 14, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_stepText.gameObject, new Vector2(0.7f, 1), new Vector2(1, 1), new Vector2(0, -56), new Vector2(-28, -18));

            var goalBox = UIFactory.Panel(card.transform, "GoalBox", UITheme.CardElevated, true);
            UIFactory.SetRect(goalBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -124), new Vector2(-28, -64));
            _goalText = UIFactory.Tmp(goalBox.transform, "", 14, FontStyles.Normal, UITheme.Emerald, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_goalText.gameObject, Vector2.zero, Vector2.one, new Vector2(14, 6), new Vector2(-14, -6));

            var bodyBox = UIFactory.Panel(card.transform, "BodyBox", UITheme.CardBg, true);
            UIFactory.SetRect(bodyBox, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -280), new Vector2(-28, -138));
            _bodyText = UIFactory.Tmp(bodyBox.transform, "", 17, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            _bodyText.lineSpacing = 10f;
            UIFactory.SetRect(_bodyText.gameObject, Vector2.zero, Vector2.one, new Vector2(18, 12), new Vector2(-18, -12));

            _skipBtn = UIFactory.Button(card.transform, "BtnSkip", "", UITheme.CardElevated, UITheme.TextPrimary, 15, CloseDone);
            _skipTxt = _skipBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_skipBtn.gameObject, new Vector2(0, 0), new Vector2(0.32f, 0), new Vector2(28, 24), new Vector2(-6, 74));

            _backBtn = UIFactory.Button(card.transform, "BtnBack", "", UITheme.CardBg, UITheme.TextPrimary, 15, () =>
            {
                if (_index > 0) { _index--; RefreshLocalization(); }
            });
            _backTxt = _backBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_backBtn.gameObject, new Vector2(0.32f, 0), new Vector2(0.60f, 0), new Vector2(6, 24), new Vector2(-6, 74));

            _nextBtn = UIFactory.Button(card.transform, "BtnNext", "", UITheme.Gold, UITheme.TextDark, 15, () =>
            {
                if (_index < CardKeys.Length - 1) { _index++; RefreshLocalization(); }
                else CloseDone();
            });
            _nextTxt = _nextBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_nextBtn.gameObject, new Vector2(0.60f, 0), new Vector2(1, 0), new Vector2(6, 24), new Vector2(-28, 74));

            _root.SetActive(false);
        }

        void Update()
        {
            if (IsOpen && UIFactory.IsCancelPressed()) CloseDone();
        }

        public void OnCancel(BaseEventData eventData)
        {
            if (IsOpen) CloseDone();
        }

        public void ShowOnboarding(Action onDone = null)
        {
            _index = 0;
            _onDone = onDone;
            _previousSelected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _root.SetActive(true);
            RefreshLocalization();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_nextBtn.gameObject);
        }

        public void ClickSkipForTest() => CloseDone();

        void CloseDone()
        {
            var cb = _onDone;
            _onDone = null;
            if (_root != null) _root.SetActive(false);
            if (_previousSelected != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_previousSelected);
            cb?.Invoke();
        }

        public void RefreshLocalization()
        {
            if (_root == null || !_root.activeSelf) return;
            _title.text = T("help");
            _stepText.text = F("card_step_fmt", _index + 1, CardKeys.Length);
            _goalText.text = T("goal");
            _bodyText.text = T(CardKeys[_index]);
            _skipTxt.text = T("skip");
            _backTxt.text = T("back");
            _backBtn.interactable = _index > 0;
            _nextTxt.text = _index < CardKeys.Length - 1 ? T("next") : T("btn_close_short");
        }
    }
}
