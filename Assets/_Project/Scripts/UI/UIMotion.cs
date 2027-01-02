using System;
using System.Collections.Generic;
using Coffee.UIEffects;
using PrimeTween;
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

    // Các helper PrimeTween + UIEffect dùng chung (0 GC, an toàn WebGL, luôn tôn trọng ReducedMotion)
    public static class UIJuice
    {
        public static void PunchScale(Transform target, float strength = 0.08f, float duration = 0.14f)
        {
            if (target == null) return;
            if (UIAssets.ReducedMotion)
            {
                Tween.StopAll(target);
                target.localScale = Vector3.one;
                return;
            }
            Tween.StopAll(target);
            target.localScale = Vector3.one;
            Tween.PunchScale(target, new Vector3(strength, strength, 0f), duration, frequency: 8f, useUnscaledTime: true);
        }

        public static void PopScale(Transform target, float fromScale = 0.65f, float duration = 0.28f)
        {
            if (target == null) return;
            Tween.StopAll(target);
            if (UIAssets.ReducedMotion)
            {
                target.localScale = Vector3.one;
                return;
            }
            target.localScale = new Vector3(fromScale, fromScale, 1f);
            Tween.Scale(target, Vector3.one, duration, Ease.OutBack, useUnscaledTime: true);
        }

        public static void ShakeHorizontal(Transform target, float amplitude = 4f, float duration = 0.25f)
        {
            if (target == null) return;
            if (UIAssets.ReducedMotion)
            {
                Tween.StopAll(target);
                return;
            }
            Tween.StopAll(target);
            Tween.ShakeLocalPosition(target, new Vector3(amplitude, 0f, 0f), duration, frequency: 18f, useUnscaledTime: true);
        }

        public static Tween CounterRoll(float from, float to, float duration, Action<float> onValue)
        {
            if (onValue == null) return default;
            if (UIAssets.ReducedMotion || duration <= 0.01f)
            {
                onValue(to);
                return default;
            }
            return Tween.Custom(from, to, new TweenSettings(duration, Ease.OutCubic, useUnscaledTime: true), onValue);
        }

        public static UIEffect EnsureUIEffect(GameObject go)
        {
            if (go == null) return null;
            return go.GetComponent<UIEffect>() ?? go.AddComponent<UIEffect>();
        }

        // Áp hiệu ứng ánh kim chậm (~4-6s/chu kỳ) chỉ cho CTA chính hoặc huy hiệu hạng S/A
        public static UIEffect ApplyCtaShiny(GameObject go, bool active, bool addShadow = true)
        {
            if (go == null) return null;
            var fx = EnsureUIEffect(go);
            if (addShadow)
            {
                fx.shadowMode = ShadowMode.Shadow;
                fx.shadowDistance = new Vector2(0f, -2f);
                fx.shadowColor = new Color(0f, 0f, 0f, 0.35f);
                fx.shadowColorFilter = ColorFilter.Replace;
            }
            if (active && !UIAssets.ReducedMotion)
            {
                fx.transitionFilter = TransitionFilter.Shiny;
                fx.transitionWidth = 0.22f;
                fx.transitionSoftness = 0.35f;
                fx.transitionAutoPlaySpeed = 0.22f; // ~4.5s/chu kỳ
                fx.transitionColor = new Color(1f, 0.96f, 0.80f, 0.45f);
                fx.transitionColorFilter = ColorFilter.Additive;
            }
            else
            {
                fx.transitionFilter = TransitionFilter.None;
                fx.transitionAutoPlaySpeed = 0f;
            }
            fx.SetMaterialDirty();
            return fx;
        }

        public static UIEffect ApplyLockedTone(GameObject go, bool locked)
        {
            if (go == null) return null;
            var fx = EnsureUIEffect(go);
            fx.toneFilter = locked ? ToneFilter.Grayscale : ToneFilter.None;
            fx.toneIntensity = locked ? 0.82f : 0f;
            fx.SetMaterialDirty();
            return fx;
        }
    }

    // Hoạt họa fade + scale mượt khi mở popup (PrimeTween, Time.unscaledDeltaTime, tự tắt khi ReducedMotion)
    public sealed class PopupAnimator : MonoBehaviour
    {
        CanvasGroup _group;
        RectTransform _card;
        float _duration = 0.2f;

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
            Tween.StopAll(_group);
            if (_card != null) Tween.StopAll(_card);
            _group.alpha = 0f;
            Tween.Alpha(_group, 1f, _duration, Ease.OutCubic, useUnscaledTime: true);
            if (_card != null)
            {
                _card.localScale = new Vector3(0.94f, 0.94f, 1f);
                Tween.Scale(_card, Vector3.one, _duration, Ease.OutBack, useUnscaledTime: true);
            }
        }

        public void SnapOpen()
        {
            if (_group != null)
            {
                Tween.StopAll(_group);
                _group.alpha = 1f;
            }
            if (_card != null)
            {
                Tween.StopAll(_card);
                _card.localScale = Vector3.one;
            }
        }
    }

    // Nội suy mượt chiều rộng thanh meter bằng PrimeTween (0 GC alloc mỗi frame)
    public sealed class SmoothBar : MonoBehaviour
    {
        RectTransform _rt;
        float _target = 1f;
        float _current = 1f;
        bool _initialized;
        Tween _tween;

        public void SetTarget(float normalized, bool instant = false)
        {
            if (_rt == null) _rt = GetComponent<RectTransform>();
            float next = Mathf.Clamp01(normalized);
            if (_initialized && !instant && Mathf.Approximately(_target, next)) return;
            _target = next;
            if (_tween.isAlive) _tween.Stop();

            if (!_initialized || instant || UIAssets.ReducedMotion)
            {
                _initialized = true;
                _current = _target;
                Apply();
                return;
            }

            float start = _current;
            _tween = Tween.Custom(start, _target, new TweenSettings(0.22f, Ease.OutCubic, useUnscaledTime: true), v =>
            {
                _current = v;
                Apply();
            });
        }

        void OnDestroy()
        {
            if (_tween.isAlive) _tween.Stop();
        }

        void Apply()
        {
            if (_rt == null) return;
            var max = _rt.anchorMax;
            max.x = _current;
            _rt.anchorMax = max;
        }
    }

    // Hiệu ứng pulse nhẹ khi giá trị KPI thay đổi
    public sealed class ValuePulse : MonoBehaviour
    {
        public void Pulse()
        {
            UIJuice.PunchScale(transform, 0.08f, 0.16f);
        }
    }
}
