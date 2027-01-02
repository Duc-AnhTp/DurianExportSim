using System.Collections.Generic;
using UnityEngine;

namespace Game.UI
{
    public enum SfxId
    {
        Click,
        Tick,
        Switch,
        Stamp,
        Gain,
        Loss,
        Warn,
        Fanfare
    }

    // UI-only Micro-SFX manager (Kenney CC0 <= 300 KB). Safe when muted, no AudioListener, or before first WebGL gesture.
    public sealed class SoundManager : MonoBehaviour
    {
        public const string MutePrefKey = "MuaVang_Muted";

        static SoundManager _instance;
        static bool _mutedLoaded;
        static bool _muted;

        AudioSource _source;
        readonly Dictionary<SfxId, AudioClip> _clips = new Dictionary<SfxId, AudioClip>();
        float _lastTickTime = -10f;
        bool _unlocked;

        public static bool Muted
        {
            get
            {
                if (!_mutedLoaded)
                {
                    _muted = PlayerPrefs.GetInt(MutePrefKey, 0) == 1;
                    _mutedLoaded = true;
                }
                return _muted;
            }
            set
            {
                _mutedLoaded = true;
                _muted = value;
                PlayerPrefs.SetInt(MutePrefKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static void LoadSavedMute()
        {
            _mutedLoaded = true;
            _muted = PlayerPrefs.GetInt(MutePrefKey, 0) == 1;
        }

        public static void EnsureAttached(GameObject host)
        {
            if (host == null) return;
            if (_instance == null)
                _instance = host.GetComponent<SoundManager>() ?? host.AddComponent<SoundManager>();
        }

        public static SoundManager Instance => _instance;

        void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            _instance = this;
            _source = gameObject.GetComponent<AudioSource>();
            if (_source == null) _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.loop = false;
            _source.spatialBlend = 0f;
            _source.volume = 0.45f;
            LoadClips();
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        void LoadClips()
        {
            TryLoad(SfxId.Click, "Audio/SFX/sfx_click");
            TryLoad(SfxId.Tick, "Audio/SFX/sfx_tick");
            TryLoad(SfxId.Switch, "Audio/SFX/sfx_switch");
            TryLoad(SfxId.Stamp, "Audio/SFX/sfx_stamp");
            TryLoad(SfxId.Gain, "Audio/SFX/sfx_gain");
            TryLoad(SfxId.Loss, "Audio/SFX/sfx_loss");
            TryLoad(SfxId.Warn, "Audio/SFX/sfx_warn");
            TryLoad(SfxId.Fanfare, "Audio/SFX/sfx_fanfare");
        }

        void TryLoad(SfxId id, string resPath)
        {
            var clip = Resources.Load<AudioClip>(resPath);
            if (clip != null) _clips[id] = clip;
        }

        public int LoadedClipCount => _clips.Count;

        public static void UnlockAudio()
        {
            if (_instance != null) _instance._unlocked = true;
        }

        public static void Play(SfxId id, float volumeScale = 1f)
        {
            if (UIAssets.ReducedMotion || Muted || _instance == null || _instance._source == null) return;
            if (!_instance._unlocked && Application.platform == RuntimePlatform.WebGLPlayer) return;
            if (FindObjectOfType<AudioListener>() == null) return;

            if (id == SfxId.Tick)
            {
                float now = Time.unscaledTime;
                if (now - _instance._lastTickTime < 0.06f) return; // throttle slider ticks >= 60ms
                _instance._lastTickTime = now;
            }

            if (_instance._clips.TryGetValue(id, out var clip) && clip != null)
                _instance._source.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
        }

        public static bool ToggleMute()
        {
            Muted = !Muted;
            return Muted;
        }
    }
}
