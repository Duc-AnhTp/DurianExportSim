using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    // Bộ tạo control uGUI + TextMeshPro dùng chung (một nguồn token UITheme, không phụ thuộc OS font)
    public static class UIFactory
    {
        public static GameObject Panel(Transform parent, string name, Color col, bool rounded = true, bool raycastTarget = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = col;
            img.raycastTarget = raycastTarget;
            if (rounded) { img.sprite = UITheme.CardElevatedSprite(); img.type = Image.Type.Sliced; }
            return go;
        }

        public static GameObject LedgerPanel(Transform parent, string name, Color col, bool recessed = false, bool raycastTarget = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = col;
            img.raycastTarget = raycastTarget;
            img.sprite = recessed ? UITheme.CardRecessedSprite() : UITheme.PanelFrameSprite();
            img.type = Image.Type.Sliced;
            return go;
        }

        public static TextMeshProUGUI Tmp(Transform parent, string text, float size, FontStyles style, Color col, TextAlignmentOptions align, bool richText = true)
        {
            var go = new GameObject("TMP", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            var font = UITheme.GetTmpFont();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = col;
            t.alignment = align;
            t.richText = richText;
            t.raycastTarget = false;
#if UNITY_6000_0_OR_NEWER
            t.textWrappingMode = TextWrappingModes.Normal;
#else
            t.enableWordWrapping = true;
#endif
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        public static ColorBlock DefaultColorBlock()
        {
            return new ColorBlock
            {
                normalColor = Color.white,
                highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f),
                pressedColor = new Color(0.84f, 0.84f, 0.84f, 1f),
                selectedColor = new Color(1.04f, 1.04f, 1.04f, 1f),
                disabledColor = new Color(0.62f, 0.66f, 0.65f, 0.72f),
                colorMultiplier = 1f,
                fadeDuration = 0.08f
            };
        }

        public static void ExpandHitArea(Graphic graphic, float padding = 6f)
        {
            if (graphic == null) return;
            graphic.raycastTarget = true;
            graphic.raycastPadding = new Vector4(-padding, -padding, -padding, -padding);
        }

        public static Button Button(Transform parent, string name, string label, Color bg, Color txtCol, float fontSize, Action onClick)
        {
            var go = Panel(parent, name, bg, true, raycastTarget: true);
            var btn = go.AddComponent<Button>();
            btn.colors = DefaultColorBlock();
            btn.onClick.AddListener(() => { SoundManager.UnlockAudio(); onClick?.Invoke(); });
            var txt = Tmp(go.transform, label, fontSize, FontStyles.Bold, txtCol, TextAlignmentOptions.Center, false);
            Stretch(txt.gameObject);
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = 44f;
            return btn;
        }

        public static TMP_InputField Input(Transform parent, string name, string initial, bool readOnly = false, bool multiLine = false, float fontSize = 18f)
        {
            var go = Panel(parent, name, UITheme.BgDeep, true, raycastTarget: true);
            go.GetComponent<Image>().sprite = UITheme.CardRecessedSprite();
            var area = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            area.transform.SetParent(go.transform, false);
            SetRect(area, Vector2.zero, Vector2.one, new Vector2(12, 6), new Vector2(-12, -6));

            var textComp = Tmp(area.transform, initial, fontSize, FontStyles.Normal, readOnly ? UITheme.Cyan : UITheme.TextPrimary,
                multiLine ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft, richText: false);
            textComp.richText = false;
            Stretch(textComp.gameObject);

            var input = go.AddComponent<TMP_InputField>();
            input.textViewport = area.GetComponent<RectTransform>();
            input.textComponent = textComp;
            input.richText = false;
            input.readOnly = readOnly;
            input.lineType = multiLine ? TMP_InputField.LineType.MultiLineNewline : TMP_InputField.LineType.SingleLine;
            var font = UITheme.GetTmpFont();
            if (font != null) input.fontAsset = font;
            input.pointSize = fontSize;
            input.text = initial;
            return input;
        }

        public static ScrollRect ScrollArea(Transform parent, string name, out RectTransform content)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = new Color(0, 0, 0, 0);

            var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(go.transform, false);
            content = contentGo.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;

            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 8;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = go.GetComponent<ScrollRect>();
            sr.viewport = go.GetComponent<RectTransform>();
            sr.content = content;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;
            return sr;
        }

        public static CanvasGroup EnsureOverlayGroup(GameObject go)
        {
            var cg = go.GetComponent<CanvasGroup>();
            if (cg == null) cg = go.AddComponent<CanvasGroup>();
            cg.alpha = 1f;
            cg.interactable = true;
            cg.blocksRaycasts = true;
            return cg;
        }

        static bool s_escChecked;
        static PropertyInfo s_kbCurrentProp;
        static PropertyInfo s_escapeKeyProp;
        static PropertyInfo s_wasPressedThisFrameProp;

        public static bool IsCancelPressed()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            return UnityEngine.Input.GetKeyDown(KeyCode.Escape);
#elif ENABLE_INPUT_SYSTEM
            if (!s_escChecked)
            {
                s_escChecked = true;
                var kbType = Type.GetType("UnityEngine.InputSystem.Keyboard, Unity.InputSystem");
                if (kbType != null)
                {
                    s_kbCurrentProp = kbType.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
                    s_escapeKeyProp = kbType.GetProperty("escapeKey", BindingFlags.Public | BindingFlags.Instance);
                }
            }
            var kb = s_kbCurrentProp?.GetValue(null);
            if (kb == null) return false;
            var key = s_escapeKeyProp?.GetValue(kb);
            if (key == null) return false;
            if (s_wasPressedThisFrameProp == null)
                s_wasPressedThisFrameProp = key.GetType().GetProperty("wasPressedThisFrame", BindingFlags.Public | BindingFlags.Instance);
            return s_wasPressedThisFrameProp != null && (bool)s_wasPressedThisFrameProp.GetValue(key);
#else
            return false;
#endif
        }

        public static void RestoreSelection(GameObject target)
        {
            if (target == null || !target.activeInHierarchy) return;
            var sel = target.GetComponent<Selectable>();
            if (sel != null && !sel.IsInteractable()) return;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(target);
        }

        public static PopupCancelTarget AttachCancelTarget(GameObject root, Action onCancel, Func<bool> canCancel = null)
        {
            var ct = root.GetComponent<PopupCancelTarget>() ?? root.AddComponent<PopupCancelTarget>();
            ct.OnCancelRequested = onCancel;
            ct.CanCancel = canCancel;
            return ct;
        }

        public static void Stretch(GameObject go) => SetRect(go, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        public static void SetRect(GameObject go, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.offsetMin = oMin;
            rt.offsetMax = oMax;
        }
    }

    // Gắn lên chính _root của từng popup (thay vì GameRoot dùng chung) để Cancel/Esc chỉ đóng popup trên cùng.
    public sealed class PopupCancelTarget : MonoBehaviour, ICancelHandler
    {
        static readonly List<PopupCancelTarget> OpenStack = new List<PopupCancelTarget>();

        public Func<bool> CanCancel;
        public Action OnCancelRequested;

        public bool IsTopMost => OpenStack.Count > 0 && OpenStack[OpenStack.Count - 1] == this;

        void OnEnable()
        {
            OpenStack.Remove(this);
            OpenStack.Add(this);
        }

        void OnDisable()
        {
            OpenStack.Remove(this);
        }

        void Update()
        {
            if (IsTopMost && UIFactory.IsCancelPressed())
                TryCancel();
        }

        public void OnCancel(BaseEventData eventData)
        {
            if (!IsTopMost || !isActiveAndEnabled) return;
            if (TryCancel()) eventData?.Use();
        }

        public bool TryCancel()
        {
            if (OnCancelRequested == null || (CanCancel != null && !CanCancel())) return false;
            OnCancelRequested.Invoke();
            return true;
        }
    }
}
