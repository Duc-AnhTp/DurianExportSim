using System.Runtime.InteropServices;
using UnityEngine;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// Safe window/fullscreen manager for Win64 and WebGL (direct + ERP portal iframe).
    /// WebGL uses real DOM document.fullscreenElement via jslib instead of Unity's broken
    /// Screen.fullScreenMode == FullScreenWindow (which always returns true on WebGL and
    /// reparents/locks the canvas via Emscripten Browser.requestFullscreen).
    /// Win64 remembers the last windowed dimensions and safely restores inside desktop bounds.
    /// </summary>
    public static class PortTripWindowManager
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int PortTripCloud_IsFullscreen();
        [DllImport("__Internal")] static extern int PortTripCloud_ToggleFullscreen();
        [DllImport("__Internal")] static extern void PortTripCloud_ExitFullscreen();
#endif

        static int _savedWinW = 1280;
        static int _savedWinH = 720;
        static float _pendingUntil = -1f;
        static bool _pendingFs;

        public static bool IsFullscreen
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                try { return PortTripCloud_IsFullscreen() == 1; }
                catch { return false; }
#else
                if (Time.unscaledTime < _pendingUntil) return _pendingFs;
                return Screen.fullScreenMode != FullScreenMode.Windowed;
#endif
            }
        }

        public static void ApplyDefaultWindowedIfNoScreenArg()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var args = System.Environment.GetCommandLineArgs();
            foreach (var a in args)
            {
                if (a.StartsWith("-screen-width") || a.StartsWith("-screen-height") || a.StartsWith("-screen-fullscreen"))
                    return;
            }
            ComputeSafeWindowedSize(out _savedWinW, out _savedWinH);
            Screen.SetResolution(_savedWinW, _savedWinH, FullScreenMode.Windowed);
#endif
        }

        static void ComputeSafeWindowedSize(out int w, out int h)
        {
            var desktop = Screen.currentResolution;
            float usableW = Mathf.Max(640f, desktop.width * 0.86f);
            float usableH = Mathf.Max(360f, desktop.height * 0.80f);

            w = 1280;
            h = 720;
            if (w > usableW || h > usableH)
            {
                float scale = Mathf.Min(usableW / 1280f, usableH / 720f);
                w = Mathf.Max(800, Mathf.FloorToInt(1280f * scale / 16f) * 16);
                h = Mathf.RoundToInt(w * 9f / 16f);
            }
        }

        public static bool ToggleFullscreen()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { return PortTripCloud_ToggleFullscreen() == 1; }
            catch { return false; }
#else
            bool currentlyFs = Screen.fullScreenMode != FullScreenMode.Windowed;
            if (currentlyFs)
            {
                int w = _savedWinW;
                int h = _savedWinH;
                ComputeSafeWindowedSize(out int maxW, out int maxH);
                if (w < 640 || h < 360 || w > maxW || h > maxH) { w = maxW; h = maxH; }
                _pendingFs = false;
                _pendingUntil = Time.unscaledTime + 0.45f;
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                return false;
            }
            else
            {
                // Save current windowed dimensions before expanding
                if (Screen.width >= 640 && Screen.height >= 360)
                {
                    _savedWinW = Screen.width;
                    _savedWinH = Screen.height;
                }
                var r = Screen.currentResolution;
                _pendingFs = true;
                _pendingUntil = Time.unscaledTime + 0.45f;
                Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
                return true;
            }
#endif
        }

        public static void ExitFullscreenIfActive()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { PortTripCloud_ExitFullscreen(); } catch { }
#else
            if (IsFullscreen) ToggleFullscreen();
#endif
        }
    }
}
