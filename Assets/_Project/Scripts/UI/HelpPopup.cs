using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Game.UI.Localization;

namespace Game.UI
{
    // Hộp hướng dẫn 6 thẻ bám sát quy trình 7 chặng, mỗi thẻ có tranh minh họa riêng, fade/slide mượt & checkbox "Không tự hiện lại"
    public sealed class HelpPopup : MonoBehaviour
    {
        static readonly string[] TitleKeys =
        {
            "help_c1_title", "help_c2_title", "help_c3_title",
            "help_c4_title", "help_c5_title", "help_c6_title"
        };

        static readonly string[] BodyKeys =
        {
            "help_c1_body", "help_c2_body", "help_c3_body",
            "help_c4_body", "help_c5_body", "help_c6_body"
        };

        static readonly string[] StageSprites =
        {
            "stage_6_results", "stage_1_orchard", "stage_2_packing",
            "stage_3_transport", "stage_4_customs", "stage_5_payment"
        };

        static readonly string[] DefaultGlossaryKeys =
        {
            "replay", "phc", "overload", "offgrade", "redlane", "consign"
        };

        GameObject _root;
        RectTransform _cardRt;
        CanvasGroup _rootGroup;
        PopupAnimator _animator;
        Image _illustration;
        CanvasGroup _contentGroup;
        RectTransform _contentRt;
        TextMeshProUGUI _title, _stepText, _cardTitle, _bodyText, _dontShowTxt;
        TextMeshProUGUI _skipTxt, _backTxt, _nextTxt;
        Button _backBtn, _nextBtn, _skipBtn;
        Toggle _dontShowToggle;
        readonly Image[] _dots = new Image[6];

        GameObject _glossaryBox;
        TextMeshProUGUI _glossaryTitleTxt, _glossaryDefTxt;
        readonly Button[] _glossaryBtns = new Button[7];
        static readonly string[] GlossaryKeys = { "phc", "redlane", "overload", "consign", "offgrade", "capex", "replay" };
        string _activeGlossaryKey;

        int _index;
        float _slideTimer;
        float _slideDir = 1f;
        bool _sliding;
        Action _onDone;
        GameObject _previousSelected;

        public bool IsOpen => _root != null && _root.activeSelf;
        public int CurrentIndex => _index;
        public int CardCount => TitleKeys.Length;
        public Sprite CurrentSprite => _illustration != null ? _illustration.sprite : null;

        public bool AllSpritesLoaded
        {
            get
            {
                for (int i = 0; i < StageSprites.Length; i++)
                    if (UIAssets.GetArt(StageSprites[i]) == null) return false;
                return true;
            }
        }

        public void Build(Transform parent)
        {
            if (_root != null) return;
            _root = UIFactory.Panel(parent, "HelpPopup", UITheme.ScrimModal, false, raycastTarget: true);
            UIFactory.Stretch(_root);
            _rootGroup = UIFactory.EnsureOverlayGroup(_root);

            var card = UIFactory.LedgerPanel(_root.transform, "HelpCard", UITheme.PanelBg, recessed: false, raycastTarget: false);
            _cardRt = card.GetComponent<RectTransform>();
            UIFactory.SetRect(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-460, -330), new Vector2(460, 330));

            _animator = _root.AddComponent<PopupAnimator>();
            _animator.Configure(_rootGroup, _cardRt, 0.22f);

            _title = UIFactory.Tmp(card.transform, "", 22, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_title.gameObject, new Vector2(0, 1), new Vector2(0.65f, 1), new Vector2(28, -52), new Vector2(0, -14));

            _stepText = UIFactory.Tmp(card.transform, "", 14, FontStyles.Bold, UITheme.TextMuted, TextAlignmentOptions.MidlineRight, false);
            UIFactory.SetRect(_stepText.gameObject, new Vector2(0.65f, 1), new Vector2(1, 1), new Vector2(0, -52), new Vector2(-28, -14));

            // Animated content container (image + title + body)
            var contentGo = new GameObject("CardContent", typeof(RectTransform), typeof(CanvasGroup));
            contentGo.transform.SetParent(card.transform, false);
            _contentRt = contentGo.GetComponent<RectTransform>();
            _contentGroup = contentGo.GetComponent<CanvasGroup>();
            UIFactory.SetRect(contentGo, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -462), new Vector2(-28, -56));

            // Stage illustration frame matched closely to 800x450 (16:9) aspect ratio with soft emerald letterbox
            var imgFrame = UIFactory.Panel(contentGo.transform, "IllustrationFrame", UITheme.HelpLetterboxBg, true);
            imgFrame.AddComponent<RectMask2D>();
            UIFactory.SetRect(imgFrame, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-216, -244), new Vector2(216, -2));
            var imgGo = new GameObject("StageIllustration", typeof(RectTransform), typeof(Image));
            imgGo.transform.SetParent(imgFrame.transform, false);
            _illustration = imgGo.GetComponent<Image>();
            _illustration.preserveAspect = true;
            _illustration.raycastTarget = false;
            UIFactory.Stretch(imgGo);

            _cardTitle = UIFactory.Tmp(contentGo.transform, "", 18, FontStyles.Bold, UITheme.Emerald, TextAlignmentOptions.Center, false);
            UIFactory.SetRect(_cardTitle.gameObject, new Vector2(0, 1), new Vector2(1, 1), new Vector2(12, -276), new Vector2(-12, -248));

            var bodyBox = UIFactory.Panel(contentGo.transform, "BodyBox", UITheme.CardBg, true);
            UIFactory.SetRect(bodyBox, new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0), new Vector2(0, -280));
            _bodyText = UIFactory.Tmp(bodyBox.transform, "", 14.5f, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            _bodyText.lineSpacing = 8f;
            _bodyText.enableAutoSizing = true;
            _bodyText.fontSizeMin = 11.5f;
            _bodyText.fontSizeMax = 14.5f;
            UIFactory.SetRect(_bodyText.gameObject, Vector2.zero, Vector2.one, new Vector2(16, 8), new Vector2(-16, -8));

            // Compact inline Glossary strip (Civ VI style quick reference)
            var glWrap = UIFactory.Panel(card.transform, "GlossaryStrip", UITheme.CardElevated, true);
            UIFactory.SetRect(glWrap, new Vector2(0, 0), new Vector2(1, 0), new Vector2(28, 114), new Vector2(-28, 192));
            _glossaryTitleTxt = UIFactory.Tmp(glWrap.transform, "", 11, FontStyles.Bold, UITheme.GoldDark, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_glossaryTitleTxt.gameObject, new Vector2(0, 1), new Vector2(0.16f, 1), new Vector2(10, -32), new Vector2(0, -4));
            var glRow = new GameObject("GlossaryChips", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            glRow.transform.SetParent(glWrap.transform, false);
            UIFactory.SetRect(glRow, new Vector2(0.16f, 1), new Vector2(1, 1), new Vector2(0, -32), new Vector2(-8, -4));
            var ghl = glRow.GetComponent<HorizontalLayoutGroup>();
            ghl.spacing = 4; ghl.childControlWidth = true; ghl.childControlHeight = true; ghl.childForceExpandWidth = true; ghl.childForceExpandHeight = true;
            for (int i = 0; i < GlossaryKeys.Length; i++)
            {
                string gk = GlossaryKeys[i];
                _glossaryBtns[i] = UIFactory.Button(glRow.transform, $"Gl_{gk}", gk, UITheme.CardBg, UITheme.GlossaryInactiveText, 10.5f, () =>
                {
                    _activeGlossaryKey = _activeGlossaryKey == gk ? null : gk;
                    RefreshGlossary();
                });
            }
            _glossaryBox = UIFactory.Panel(glWrap.transform, "GlossaryDef", UITheme.BgDeep, true);
            UIFactory.SetRect(_glossaryBox, new Vector2(0, 0), new Vector2(1, 0), new Vector2(8, 6), new Vector2(-8, 40));
            _glossaryDefTxt = UIFactory.Tmp(_glossaryBox.transform, "", 11.5f, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            _glossaryDefTxt.enableAutoSizing = true; _glossaryDefTxt.fontSizeMin = 9.5f; _glossaryDefTxt.fontSizeMax = 11.5f;
            UIFactory.SetRect(_glossaryDefTxt.gameObject, Vector2.zero, Vector2.one, new Vector2(10, 2), new Vector2(-10, -2));

            // Progress dots
            var dotsRow = new GameObject("Dots", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            dotsRow.transform.SetParent(card.transform, false);
            UIFactory.SetRect(dotsRow, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-78, 86), new Vector2(78, 100));
            var dhl = dotsRow.GetComponent<HorizontalLayoutGroup>();
            dhl.spacing = 10;
            dhl.childAlignment = TextAnchor.MiddleCenter;
            dhl.childControlWidth = false;
            dhl.childControlHeight = false;
            for (int i = 0; i < _dots.Length; i++)
            {
                int captured = i;
                var dotGo = new GameObject($"Dot_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                dotGo.transform.SetParent(dotsRow.transform, false);
                dotGo.GetComponent<RectTransform>().sizeDelta = new Vector2(14, 14);
                var img = dotGo.GetComponent<Image>();
                img.sprite = UITheme.CircleSprite();
                img.color = UITheme.BorderSubtle;
                UIFactory.ExpandHitArea(img, 7f);
                var dotBtn = dotGo.GetComponent<Button>();
                dotBtn.targetGraphic = img;
                dotBtn.transition = Selectable.Transition.ColorTint;
                dotBtn.colors = UIFactory.DefaultColorBlock();
                dotBtn.onClick.AddListener(() => { SoundManager.Play(SfxId.Click, 0.6f); GoToCard(captured, captured >= _index ? 1f : -1f); });
                _dots[i] = img;
            }

            // "Don't show again" toggle (high contrast #1D3830 fill + bright border > 5:1)
            var togGo = new GameObject("DontShowToggle", typeof(RectTransform), typeof(Toggle));
            togGo.transform.SetParent(card.transform, false);
            UIFactory.SetRect(togGo, new Vector2(0, 0), new Vector2(0.45f, 0), new Vector2(28, 78), new Vector2(0, 108));
            var boxBorder = UIFactory.Panel(togGo.transform, "BoxBorder", UITheme.Gold, true);
            UIFactory.SetRect(boxBorder, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, -11), new Vector2(22, 11));
            var boxBg = UIFactory.Panel(boxBorder.transform, "Box", UITheme.ToggleWell, true, raycastTarget: true);
            UIFactory.SetRect(boxBg, Vector2.zero, Vector2.one, new Vector2(2, 2), new Vector2(-2, -2));
            var check = UIFactory.Panel(boxBg.transform, "Check", UITheme.Gold, true);
            UIFactory.SetRect(check, Vector2.zero, Vector2.one, new Vector2(3, 3), new Vector2(-3, -3));
            _dontShowToggle = togGo.GetComponent<Toggle>();
            _dontShowToggle.targetGraphic = boxBg.GetComponent<Image>();
            _dontShowToggle.graphic = check.GetComponent<Image>();
            _dontShowToggle.isOn = UIAssets.HelpDontShowAgain;
            _dontShowToggle.onValueChanged.AddListener(v => UIAssets.HelpDontShowAgain = v);

            _dontShowTxt = UIFactory.Tmp(togGo.transform, "", 12.5f, FontStyles.Normal, UITheme.TextPrimary, TextAlignmentOptions.MidlineLeft, false);
            UIFactory.SetRect(_dontShowTxt.gameObject, new Vector2(0, 0), new Vector2(1, 1), new Vector2(30, 0), Vector2.zero);

            _skipBtn = UIFactory.Button(card.transform, "BtnSkip", "", UITheme.CardElevated, UITheme.TextPrimary, 15, CloseDone);
            _skipTxt = _skipBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_skipBtn.gameObject, new Vector2(0, 0), new Vector2(0.32f, 0), new Vector2(28, 20), new Vector2(-6, 68));

            _backBtn = UIFactory.Button(card.transform, "BtnBack", "", UITheme.CardBg, UITheme.TextPrimary, 15, () =>
            {
                if (_index > 0) GoToCard(_index - 1, -1f);
            });
            _backTxt = _backBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_backBtn.gameObject, new Vector2(0.32f, 0), new Vector2(0.60f, 0), new Vector2(6, 20), new Vector2(-6, 68));

            _nextBtn = UIFactory.Button(card.transform, "BtnNext", "", UITheme.Gold, UITheme.TextDark, 15, () =>
            {
                if (_index < TitleKeys.Length - 1) GoToCard(_index + 1, 1f);
                else CloseDone();
            });
            _nextTxt = _nextBtn.GetComponentInChildren<TextMeshProUGUI>();
            UIFactory.SetRect(_nextBtn.gameObject, new Vector2(0.60f, 0), new Vector2(1, 0), new Vector2(6, 20), new Vector2(-28, 68));

            UIFactory.AttachCancelTarget(_root, CloseDone, () => IsOpen);
            _root.SetActive(false);
        }

        void GoToCard(int nextIdx, float dir)
        {
            _index = Mathf.Clamp(nextIdx, 0, TitleKeys.Length - 1);
            _activeGlossaryKey = DefaultGlossaryKeys[_index];
            PracticeTelemetry.EnterScreen($"help_c{_index + 1}");
            _slideDir = dir;
            if (!UIAssets.ReducedMotion)
            {
                _sliding = true;
                _slideTimer = 0f;
            }
            RefreshLocalization();
        }

        public void SetCardForTest(int index)
        {
            _index = Mathf.Clamp(index, 0, TitleKeys.Length - 1);
            _activeGlossaryKey = DefaultGlossaryKeys[_index];
            _sliding = false;
            if (_contentGroup != null) _contentGroup.alpha = 1f;
            if (_contentRt != null)
            {
                _contentRt.offsetMin = new Vector2(28, -462);
                _contentRt.offsetMax = new Vector2(-28, -56);
            }
            RefreshLocalization();
        }

        void Update()
        {
            if (!_sliding) return;
            if (UIAssets.ReducedMotion)
            {
                _sliding = false;
                _contentGroup.alpha = 1f;
                _contentRt.offsetMin = new Vector2(28, -462);
                _contentRt.offsetMax = new Vector2(-28, -56);
                return;
            }
            _slideTimer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_slideTimer / 0.18f);
            float ease = 1f - (1f - t) * (1f - t);
            _contentGroup.alpha = ease;
            float xOff = (1f - ease) * 32f * _slideDir;
            _contentRt.offsetMin = new Vector2(28 + xOff, -462);
            _contentRt.offsetMax = new Vector2(-28 + xOff, -56);
            if (t >= 1f) _sliding = false;
        }

        public void ShowOnboarding(Action onDone = null) => OpenAtCard(0, null, onDone);

        public void OpenAtCard(int cardIndex, string glossaryKey = null, Action onDone = null)
        {
            _index = Mathf.Clamp(cardIndex, 0, TitleKeys.Length - 1);
            _activeGlossaryKey = string.IsNullOrEmpty(glossaryKey) ? DefaultGlossaryKeys[_index] : glossaryKey;
            _sliding = false;
            _onDone = onDone;
            _previousSelected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _dontShowToggle.SetIsOnWithoutNotify(UIAssets.HelpDontShowAgain);
            _root.SetActive(true);
            PracticeTelemetry.EnterScreen($"help_c{_index + 1}");
            RefreshLocalization();
            _animator?.PlayOpen();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_nextBtn.gameObject);
        }

        void RefreshGlossary()
        {
            if (_glossaryTitleTxt == null) return;
            _glossaryTitleTxt.text = T("glossary_title");
            for (int i = 0; i < GlossaryKeys.Length; i++)
            {
                bool active = GlossaryKeys[i] == _activeGlossaryKey;
                _glossaryBtns[i].GetComponent<Image>().color = active ? UITheme.Gold : UITheme.CardBg;
                var txt = _glossaryBtns[i].GetComponentInChildren<TextMeshProUGUI>();
                txt.text = T("gl_" + GlossaryKeys[i]);
                txt.color = active ? UITheme.TextDark : UITheme.GlossaryInactiveText;
            }
            string descKey = !string.IsNullOrEmpty(_activeGlossaryKey) ? "gl_desc_" + _activeGlossaryKey : "gl_desc_phc";
            _glossaryDefTxt.text = T(descKey);
        }

        public void ClickSkipForTest() => CloseDone();

        void CloseDone()
        {
            var cb = _onDone;
            _onDone = null;
            if (_root != null) _root.SetActive(false);
            var prev = _previousSelected;
            _previousSelected = null;
            UIFactory.RestoreSelection(prev);
            cb?.Invoke();
        }

        public void RefreshLocalization()
        {
            if (_root == null || !_root.activeSelf) return;
            _title.text = T("help");
            _stepText.text = F("card_step_fmt", _index + 1, TitleKeys.Length);
            _illustration.sprite = UIAssets.GetArt(StageSprites[_index]);
            _cardTitle.text = T(TitleKeys[_index]);
            _bodyText.text = T(BodyKeys[_index]);
            _dontShowTxt.text = T("help_dont_show_again");
            _skipTxt.text = T("skip");
            _backTxt.text = T("back");
            _backBtn.interactable = _index > 0;
            _nextTxt.text = _index < TitleKeys.Length - 1 ? T("next") : T("btn_close_short");

            for (int i = 0; i < _dots.Length; i++)
                _dots[i].color = i == _index ? UITheme.Gold : UITheme.BorderSubtle;
            RefreshGlossary();
        }
    }
}
