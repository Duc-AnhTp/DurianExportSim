using System.Collections.Generic;
using UnityEngine;

namespace Game.PortTrip.Runtime
{
    public enum PortSfx
    {
        Click,
        Switch,
        Checkpoint,
        Deliver,
        Collision,
        Warn,
        Unstuck
    }

    public sealed class PortTripAudio : MonoBehaviour
    {
        const string MuteKey = "PortTrip_Muted";
        AudioSource _source;
        readonly Dictionary<PortSfx, AudioClip> _clips = new Dictionary<PortSfx, AudioClip>();
        public bool Muted { get; private set; }

        void Awake()
        {
            Muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _source.volume = 0.5f;

            Load(PortSfx.Click, "Audio/SFX/sfx_click");
            Load(PortSfx.Switch, "Audio/SFX/sfx_switch");
            Load(PortSfx.Checkpoint, "Audio/SFX/sfx_gain");
            Load(PortSfx.Deliver, "Audio/SFX/sfx_fanfare");
            Load(PortSfx.Collision, "Audio/SFX/sfx_loss");
            Load(PortSfx.Warn, "Audio/SFX/sfx_warn");
            Load(PortSfx.Unstuck, "Audio/SFX/sfx_stamp");
        }

        void Load(PortSfx id, string res)
        {
            var c = Resources.Load<AudioClip>(res);
            if (c != null) _clips[id] = c;
        }

        public bool ToggleMute()
        {
            Muted = !Muted;
            PlayerPrefs.SetInt(MuteKey, Muted ? 1 : 0);
            PlayerPrefs.Save();
            return Muted;
        }

        public void Play(PortSfx id, float vol = 1f)
        {
            if (Muted || _source == null) return;
            if (_clips.TryGetValue(id, out var clip) && clip != null)
                _source.PlayOneShot(clip, Mathf.Clamp01(vol));
        }
    }
}
