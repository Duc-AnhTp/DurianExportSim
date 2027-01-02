using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Game.UI.Localization;

namespace Game.UI
{
    public sealed partial class GoldenSeasonView
    {
        GameObject _menu;
        Button _resume, _home, _menuQuit, _startQuit, _endQuit, _projector;
        TextMeshProUGUI _menuTitle;
        GameObject _returnFocus;
        bool _confirmLeave, _quit, _presenting;
        readonly List<Selectable> _tabOrder = new List<Selectable>();
        GameObject _lastFocus;
        RectTransform _focusRing;
        readonly Vector3[] _corners = new Vector3[4];

        static void Focus(Selectable control)
        {
            if (control != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(control.gameObject);
        }

        Button QuitButton(Transform parent, string name)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return UIFactory.Button(parent, name, "", UITheme.CrimsonBg, UITheme.CrimsonText, 19, () => ShowMenu(true, true));
#else
            return null;
#endif
        }

        void BuildMenu(Transform parent)
        {
            _menu = UIFactory.Panel(parent, "SessionMenu", UITheme.ScrimModal, false, true);
            UIFactory.Stretch(_menu);
            var card = UIFactory.LedgerPanel(_menu.transform, "MenuCard", UITheme.PanelBg);
            var mid = Vector2.one * .5f;
            UIFactory.SetRect(card, mid, mid, new Vector2(-345, -217), new Vector2(345, 217));
            var list = card.AddComponent<VerticalLayoutGroup>();
            list.spacing = 13;
            list.padding = new RectOffset(36, 36, 28, 28);
            list.childControlHeight = list.childControlWidth = list.childForceExpandHeight = true;
            _menuTitle = UIFactory.Tmp(card.transform, "", 24, FontStyles.Bold, UITheme.TextPrimary, TextAlignmentOptions.Center, false);
            _resume = UIFactory.Button(card.transform, "BtnResume", "", UITheme.Gold, UITheme.TextDark, 23, CloseMenu);
            _home = UIFactory.Button(card.transform, "BtnHome", "", UITheme.CardElevated, UITheme.TextPrimary, 21, () =>
            {
                if (!_confirmLeave) { ShowMenu(true, false); return; }
                CloseMenu();
                ShowStartScreen();
            });
            #if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            _menuQuit = UIFactory.Button(card.transform, "BtnConfirmQuit", "", UITheme.CrimsonBg, UITheme.CrimsonText, 21, () =>
            {
                if (!_confirmLeave) { ShowMenu(true, true); return; }
                PracticeTelemetry.Flush();
                PlayerPrefs.Save();
                #if !UNITY_EDITOR
                Application.Quit();
                #else
                CloseMenu();
                #endif
            });
            #endif
            UIFactory.AttachCancelTarget(_menu, CloseMenu);
            _menu.SetActive(false);

            _projector = UIFactory.Button(_utilitiesPopup.transform, "BtnProjection", "", UITheme.CardElevated, UITheme.TextPrimary, 16, () =>
            {
                SetPresentation(!_presenting);
                _utilitiesPopup.SetActive(false);
                Focus(_btnUtilities);
            });
            UIFactory.Button(_utilitiesPopup.transform, "BtnMenu", "Esc", UITheme.CardElevated, UITheme.TextPrimary, 16, () =>
            {
                _utilitiesPopup.SetActive(false);
                Focus(_btnUtilities);
                ShowMenu(false, false);
            });
            var ring = UIFactory.Panel(parent, "KeyboardFocus", Color.clear, false);
            _focusRing = ring.GetComponent<RectTransform>();
            for (int i = 0; i < 4; i++)
            {
                var edge = UIFactory.Panel(ring.transform, "Edge", UITheme.Cyan, false);
                var start = i == 0 ? Vector2.right : i == 1 ? Vector2.up : Vector2.zero;
                var end = i == 2 ? Vector2.up : i == 3 ? Vector2.right : Vector2.one;
                var pad = i % 2 == 0 ? Vector2.right : Vector2.up;
                UIFactory.SetRect(edge, start, end, -pad * 2, pad * 2);
            }
            ring.SetActive(false);
        }

        void ShowMenu(bool confirm, bool quit)
        {
            if (!_menu.activeSelf) _returnFocus = EventSystem.current.currentSelectedGameObject;
            _confirmLeave = confirm;
            _quit = quit;
            _menu.SetActive(true);
            RefreshMenu();
            Focus(_resume);
        }

        void CloseMenu()
        {
            _menu.SetActive(false);
            UIFactory.RestoreSelection(_returnFocus);
        }

        void RefreshMenu()
        {
            void Label(Button button, string key)
            {
                if (button != null) button.GetComponentInChildren<TextMeshProUGUI>(true).text = T(key);
            }
            Label(_startQuit, "exit_game");
            Label(_endQuit, "exit_game");
            Label(_menuQuit, "exit_game");
            Label(_home, "menu_home");
            Label(_projector, _presenting ? "projector_on" : "projector_off");
            Label(_resume, _confirmLeave ? "cancel" : "menu_resume");
            _menuTitle.text = !_confirmLeave ? T("game_title") :
                T(_game == null ? "quit_ready" : _endGame.IsOpen ? "copy_before_exit" : "discard_run");
            _home.gameObject.SetActive(!_confirmLeave || !_quit);
            if (_menuQuit != null) _menuQuit.gameObject.SetActive(!_confirmLeave || _quit);
        }

        void Back()
        {
            if (PopupCancelTarget.Top != null) { PopupCancelTarget.Top.TryCancel(); return; }
            if (IsTooltipOpen) HideTooltip();
            else if (IsUtilitiesMenuOpen) { _utilitiesPopup.SetActive(false); Focus(_btnUtilities); }
            else if (_estFormulaOpen) { SetEstFormulaOpen(false); Focus(_btnEstFormula); }
            else if (_openAccordionIdx >= 0) { Focus(_accordions[_openAccordionIdx].HeaderBtn); CloseAllAccordions(); }
            else if (_yardStrip.IsAnimating) _yardStrip.SkipAnimation();
            else if (_game != null) ShowMenu(false, false);
            else if (_startQuit != null) ShowMenu(true, true);
        }

        Transform FocusScope()
        {
            var top = PopupCancelTarget.Top;
            if (top != null)
                return _endGame.IsConfirmRestartOpen && top.transform == _endGame.Card.parent
                    ? _endGame.Confirmation : top.transform;
            if (IsTooltipOpen) return _tooltipPopup.transform;
            if (IsUtilitiesMenuOpen) return _utilitiesPopup.transform;
            return _game == null ? _startOverlay.transform : _dashboardRoot.transform;
        }

        void CycleFocus(Transform scope, int step)
        {
            scope.GetComponentsInChildren(false, _tabOrder);
            if (PopupCancelTarget.Top == null && !IsUtilitiesMenuOpen && !IsTooltipOpen)
                _tabOrder.AddRange(_langButtons);
            int index = _tabOrder.FindIndex(c => c.gameObject == EventSystem.current.currentSelectedGameObject);
            if (index < 0 && step < 0) index = 0;
            for (int i = 0; i < _tabOrder.Count; i++)
            {
                index = (index + step + _tabOrder.Count) % _tabOrder.Count;
                var next = _tabOrder[index];
                if (next.IsInteractable() && next.enabled && next.gameObject != _accordionBackdrop)
                {
                    Focus(next);
                    return;
                }
            }
        }

        void LateUpdate()
        {
            var kb = Keyboard.current;
            var es = EventSystem.current;
            if (kb == null || es == null || _menu == null) return;
            if (kb.escapeKey.wasPressedThisFrame && PopupCancelTarget.CancelFrame != Time.frameCount)
                Back();
            var scope = FocusScope();
            var selected = es.currentSelectedGameObject;
            bool keyboard = kb.anyKey.wasPressedThisFrame;
            if (kb.tabKey.wasPressedThisFrame)
                CycleFocus(scope, kb.shiftKey.isPressed ? -1 : 1);
            else if (selected != null && !selected.transform.IsChildOf(scope) &&
                (!selected.transform.IsChildOf(_langBarGlobal.transform) || PopupCancelTarget.Top != null))
            {
                if (_lastFocus != null && _lastFocus.activeInHierarchy && _lastFocus.transform.IsChildOf(scope))
                    UIFactory.RestoreSelection(_lastFocus);
                else CycleFocus(scope, 1);
            }
            else if (keyboard && selected == null) CycleFocus(scope, 1);
            selected = es.currentSelectedGameObject;
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                _focusRing.gameObject.SetActive(false);
            else if (keyboard) _focusRing.gameObject.SetActive(true);
            if (selected == null) _focusRing.gameObject.SetActive(false);
            if (_focusRing.gameObject.activeSelf)
            {
                var rt = selected.GetComponent<RectTransform>();
                if (rt == null) { _focusRing.gameObject.SetActive(false); return; }
                if (selected != _lastFocus)
                {
                    var scroll = rt.GetComponentInParent<ScrollRect>();
                    if (scroll != null && scroll.vertical)
                    {
                        Canvas.ForceUpdateCanvases();
                        var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, rt);
                        var area = scroll.viewport.rect;
                        float delta = Mathf.Max(0, area.yMin - bounds.min.y) + Mathf.Min(0, area.yMax - bounds.max.y);
                        scroll.StopMovement();
                        scroll.content.anchoredPosition += Vector2.up * delta;
                    }
                }
                rt.GetWorldCorners(_corners);
                var parent = (RectTransform)_focusRing.parent;
                var origin = parent.rect.min;
                UIFactory.SetRect(_focusRing.gameObject, Vector2.zero, Vector2.zero,
                    (Vector2)parent.InverseTransformPoint(_corners[0]) - origin,
                    (Vector2)parent.InverseTransformPoint(_corners[2]) - origin);
                _focusRing.SetAsLastSibling();
            }
            _lastFocus = selected;
        }
    }
}
