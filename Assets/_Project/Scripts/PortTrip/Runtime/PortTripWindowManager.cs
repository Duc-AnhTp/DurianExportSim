using UnityEngine;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// Quản lý cửa sổ Win64 mặc định dạng cửa sổ viền 16:9 gọn trong vùng làm việc (kể cả 1366x768 DPI 125%),
    /// và chuyển toàn màn hình qua F11 / nút bấm. Không đổi thiết lập DPI hệ thống hay bản 12 tháng.
    /// </summary>
    public static class PortTripWindowManager
    {
        public static bool IsFullscreen => Screen.fullScreenMode == FullScreenMode.FullScreenWindow || Screen.fullScreen;

        public static void ApplyDefaultWindowedIfNoScreenArg()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var args = System.Environment.GetCommandLineArgs();
            foreach (var a in args)
            {
                if (a.StartsWith("-screen-width") || a.StartsWith("-screen-height") || a.StartsWith("-screen-fullscreen"))
                    return;
            }

            // Pick a clean 16:9 bordered window that comfortably leaves taskbar & titlebar margin even on 1366x768 @ 125% DPI!
            var desktop = Screen.currentResolution;
            float usableW = Mathf.Max(640f, desktop.width * 0.86f);
            float usableH = Mathf.Max(360f, desktop.height * 0.80f);

            int targetW = 1280;
            int targetH = 720;
            if (targetW > usableW || targetH > usableH)
            {
                float scale = Mathf.Min(usableW / 1280f, usableH / 720f);
                targetW = Mathf.Max(800, Mathf.FloorToInt(1280f * scale / 16f) * 16);
                targetH = Mathf.RoundToInt(targetW * 9f / 16f);
            }
            Screen.SetResolution(targetW, targetH, FullScreenMode.Windowed);
#endif
        }

        public static bool ToggleFullscreen()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            Screen.fullScreen = !Screen.fullScreen;
            return Screen.fullScreen;
#else
            if (IsFullscreen)
            {
                int w = Mathf.Min(1280, Mathf.Max(800, Mathf.FloorToInt(Screen.currentResolution.width * 0.86f / 16f) * 16));
                int h = Mathf.RoundToInt(w * 9f / 16f);
                Screen.SetResolution(w, h, FullScreenMode.Windowed);
                return false;
            }
            else
            {
                var r = Screen.currentResolution;
                Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
                return true;
            }
#endif
        }
    }
}
