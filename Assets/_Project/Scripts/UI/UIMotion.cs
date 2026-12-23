using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    // Bộ nhớ đệm Sprite trong Resources/Art/* (0 cấp phát mỗi frame) + cài đặt Giảm chuyển động (PlayerPrefs)
    public static class UIAssets
    {
        const string ReducedMotionKey = "MuaVang_ReducedMotion";
        const string HelpDontShowKey = "MuaVang_HelpDontShow";
        const string HelpSeenKey = "MuaVang_HelpSeen";

        static readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        static bool _reducedMotionLoaded;
        static bool _reducedMotion;

        public static bool ReducedMotion
        {
            get
            {
                if (!_reducedMotionLoaded)
                {
                    _reducedMotion = PlayerPrefs.GetInt(ReducedMotionKey, 0) == 1;
                    _reducedMotionLoaded = true;
                }
                return _reducedMotion;
            }
            set
            {
                _reducedMotionLoaded = true;
                _reducedMotion = value;
                PlayerPrefs.SetInt(ReducedMotionKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static bool HelpDontShowAgain
        {
            get => PlayerPrefs.GetInt(HelpDontShowKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(HelpDontShowKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static bool HelpSeenOnce
        {
            get => PlayerPrefs.GetInt(HelpSeenKey, 0) == 1;
            set
            {
                PlayerPrefs.SetInt(HelpSeenKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static Sprite GetArt(string spriteName)
        {
            if (string.IsNullOrEmpty(spriteName)) return null;
            if (_spriteCache.TryGetValue(spriteName, out var cached) && cached != null)
                return cached;
            var s = Resources.Load<Sprite>("Art/" + spriteName);
            _spriteCache[spriteName] = s;
            return s;
        }

        public static Image CreateArtImage(Transform parent, string name, string artName, bool preserveAspect = true, Color? tint = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = GetArt(artName);
            img.preserveAspect = preserveAspect;
            img.raycastTarget = false;
            img.color = tint ?? Color.white;
            return img;
        }

        public static void ClearCacheForTest() => _spriteCache.Clear();
    }

    // Hoạt họa fade + scale mượt khi mở popup (dùng Time.unscaledDeltaTime, tự tắt khi ReducedMotion)
    public sealed class PopupAnimator : MonoBehaviour
    {
        CanvasGroup _group;
        RectTransform _card;
        float _timer;
        float _duration = 0.2f;
        bool _animating;

        public void Configure(CanvasGroup group, RectTransform card, float duration = 0.2f)
        {
            _group = group;
            _card = card;
            _duration = Mathf.Max(0.05f, duration);
        }

        public void PlayOpen()
        {
            if (_group == null) _group = GetComponent<CanvasGroup>();
            if (UIAssets.ReducedMotion || _group == null)
            {
                SnapOpen();
                return;
            }
            _timer = 0f;
            _animating = true;
            _group.alpha = 0f;
            if (_card != null) _card.localScale = new Vector3(0.94f, 0.94f, 1f);
        }

        public void SnapOpen()
        {
            _animating = false;
            if (_group != null) _group.alpha = 1f;
            if (_card != null) _card.localScale = Vector3.one;
        }

        void Update()
        {
            if (!_animating) return;
            if (UIAssets.ReducedMotion)
            {
                SnapOpen();
                return;
            }
            _timer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_timer / _duration);
            float ease = 1f - (1f - t) * (1f - t) * (1f - t); // easeOutCubic
            if (_group != null) _group.alpha = ease;
            if (_card != null)
            {
                float s = Mathf.Lerp(0.94f, 1f, ease);
                _card.localScale = new Vector3(s, s, 1f);
            }
            if (t >= 1f) _animating = false;
        }
    }

    // Nội suy mượt chiều rộng thanh meter / waterfall (0 GC alloc mỗi frame)
    public sealed class SmoothBar : MonoBehaviour
    {
        RectTransform _rt;
        float _target = 1f;
        float _current = 1f;
        bool _initialized;

        public void SetTarget(float normalized, bool instant = false)
        {
            if (_rt == null) _rt = GetComponent<RectTransform>();
            _target = Mathf.Clamp01(normalized);
            if (!_initialized || instant || UIAssets.ReducedMotion)
            {
                _initialized = true;
                _current = _target;
                Apply();
            }
        }

        void Update()
        {
            if (!_initialized || _rt == null) return;
            if (UIAssets.ReducedMotion)
            {
                if (!Mathf.Approximately(_current, _target)) { _current = _target; Apply(); }
                return;
            }
            if (Mathf.Abs(_current - _target) > 0.001f)
            {
                _current = Mathf.Lerp(_current, _target, Mathf.Clamp01(Time.unscaledDeltaTime * 10f));
                Apply();
            }
            else if (!Mathf.Approximately(_current, _target))
            {
                _current = _target;
                Apply();
            }
        }

        void Apply()
        {
            var max = _rt.anchorMax;
            max.x = _current;
            _rt.anchorMax = max;
        }
    }

    // Hiệu ứng pulse nhẹ khi giá trị KPI thay đổi
    public sealed class ValuePulse : MonoBehaviour
    {
        RectTransform _rt;
        float _timer;
        bool _active;

        public void Pulse()
        {
            if (UIAssets.ReducedMotion) return;
            if (_rt == null) _rt = GetComponent<RectTransform>();
            _timer = 0.28f;
            _active = true;
        }

        void Update()
        {
            if (!_active || _rt == null) return;
            if (UIAssets.ReducedMotion)
            {
                _rt.localScale = Vector3.one;
                _active = false;
                return;
            }
            _timer -= Time.unscaledDeltaTime;
            if (_timer <= 0f)
            {
                _rt.localScale = Vector3.one;
                _active = false;
                return;
            }
            float p = Mathf.Sin((_timer / 0.28f) * Mathf.PI);
            float s = 1f + p * 0.075f;
            _rt.localScale = new Vector3(s, s, 1f);
        }
    }
}
