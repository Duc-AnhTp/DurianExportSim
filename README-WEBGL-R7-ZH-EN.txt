================================================================
International Cold-Chain Export Sim — PortTrip r7 (WebGL)
国际冷链外贸模拟 · PortTrip r7（WebGL 跨平台网页版）
================================================================

[EN] DEPLOYMENT & PLAY (macOS / Windows / Huawei HarmonyOS NEXT)
- IMPORTANT: Do NOT double-click index.html via file://. Always serve over HTTP or HTTPS.
- Quick local test (Python):
    cd <extracted_webgl_folder>
    python3 -m http.server 8080
  Then open http://localhost:8080 in Chrome, Safari (macOS), or Huawei Browser.
- Static HTTPS Hosting (recommended for phones/tablets):
  Upload the entire extracted folder (index.html + Build/ + StreamingAssets if present)
  to any static HTTPS host (GitHub Pages, Cloudflare Pages, Netlify, Vercel, Nginx, OSS).
  This build uses uncompressed WebGL assets with decompressionFallback enabled so NO special
  server Content-Encoding headers are required!
- Touch Controls:
  On Huawei phones/tablets (16:9 - 20:9), multi-touch driving pads appear automatically.
  Rotate to landscape mode for the best view. Keyboard works seamlessly on macOS/Windows.
- Session & Privacy:
  WebGL Exit acts as a safe Reset Session button (never crashes the browser tab).
  Anonymous ERP history is stored locally via browser PlayerPrefs/IndexedDB with try/catch.

[中文] 部署与游玩说明（macOS / Windows / 华为 HarmonyOS NEXT）
- 请勿直接双击 file:// 打开 index.html，需通过 HTTP 或 HTTPS 静态服务器访问。
- 本地快速预览（Python）：
    cd <解压后的WebGL目录>
    python3 -m http.server 8080
  在 Safari / Chrome（macOS）或华为浏览器中打开 http://localhost:8080 即可运行。
- 手机/平板公网访问：直接上传整个目录至任意 HTTPS 静态托管（GitHub Pages、Cloudflare Pages、
  Vercel、Nginx 等）。本包采用无压缩格式并开启 decompressionFallback，无需额外配置 gzip/brotli 响应头。
- 触控支持：手机与平板横屏（16:9 至 20:9）自动启用多点触控按钮，也可点击 HUD「触控」按钮切换。
- 安全退出：WebGL 端「退出/重置」按钮仅安全重置当前会话并返回主菜单，不会导致标签页崩溃。
