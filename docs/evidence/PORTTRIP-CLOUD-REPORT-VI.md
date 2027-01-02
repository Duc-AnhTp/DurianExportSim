# Báo cáo triển khai PortTrip Cloud ERP (r7 — Mục 74)

## 1. URL HTTPS thật & tài nguyên Cloudflare Free
- **Portal ERP sáng (`中文` mặc định / `EN`)**: `https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/`
- **WebGL 3D trực tiếp (Cloud v5)**: `https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/game/`
- **Health API**: `https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/api/health`
- **Tải trọn bộ Win64 `.exe` ZIP (stream một lần)**: `https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/api/download/win64`
- **Mô hình 3D nguyên bản `.obj`/`.mtl`**: `/assets/models/porttrip_reefer_crane_hub.obj` & `.mtl` (1.322 đỉnh, 630 tam giác, 90.991 B)
- **Cloudflare Worker Version hiện tại**: `2d7570f3-bd07-4824-9ca4-ae3d0535a569`
- **Cloudflare D1 SQLite (Free tier, region APAC/HKG)**: `porttrip-cloud-erp-db` (`d777bd2a-c3e6-405e-8643-a89f983de107`), 3 bảng (`sessions`, `rate_limits`, `audit_rejections`). Không gắn thẻ, không bật billing, không đổi quyền repo.

## 2. Đối chiếu r7 & mốc khôi phục
- Đã kiểm tra `git diff --stat restore-r7-base..94afbdb`: **rỗng (khớp 100%)** với commit r7 cuối `94afbdb`. Không chạm vào workspace `../UX-Illustrated-Yard` hay các gói r6/r7.
- Các mốc git trên nhánh `Duc-AnhTp/PortTrip-Cloud-ERP`:
  - `80dd32e` (tag `restore-r7-base`): snapshot r7 gốc sạch.
  - `b877bd5` (tag `restore-before-chase-cam`): tích hợp Cloud + sửa nút Window trước khi đổi camera/minimap/cảnh cảng.
  - `65be42e`: bản cuối cùng gồm camera đuổi đầu xe, minimap Heading-Up, HUD lái gọn sáng, 7 khu cảng sống động, mô hình `.obj`, kiểm thử và minh chứng.

## 3. File / hàm chính đã thêm hoặc sửa
- **Backend Cloudflare Worker (`cloud/worker/src/`)**:
  - `rng.ts` (`DotNetRandom`, `roundAwayFromZero`): port chính xác `System.Random` của .NET để tái lập `RandomMarket` theo seed.
  - `economy.ts` (`createMarket`, `validateContractLegality`, `calculateAuthoritativeErp`): tái tính toàn bộ P&L tháng USD r7 gồm T/T 3%, giá vốn/đóng gói, cold-chain/freight/FX/MRL, C/O 0% vs MFN 12%, chi phí sự cố, SLA penalty, quality claim <85%, lãi vay 1.8% / L/C 1.2% + $2.200, thấu chi 3.5% + $2.000, biên lợi nhuận, ROE và xếp hạng S–F.
  - `validation.ts` (`sanitizeNickname`, `validateIdempotencyKey`, `sha256Hex`): xác thực nickname an toàn (ZH/EN/số/`_`/`-`, 1–24 ký tự), chống XSS, rate limit theo IP băm SHA-256 ngắn hạn.
  - `index.ts` (`handleHealth`, `handleSubmitSession`, `handleLedger`, `handleLeaderboard`, `handleStats`, `handleDownloadWin64`, `handleStreamedWasm`): truy vấn SQL tham số hóa `.bind(...)`, ghi nguyên tử `INSERT OR IGNORE` chống ghi trùng theo `idempotency_key`, từ chối HTTP 422 khi sai lệch số liệu, stream ghép mảnh tĩnh `< 25 MiB` cho cả `.wasm` và Win64 ZIP.
- **SQL & mẫu sạch**: `cloud/schema.sql`, `cloud/sample/porttrip-cloud-sample.sqlite` (tạo bằng `Tools/Cloud/generate_sample_sqlite.py`).
- **Portal ERP (`cloud/public/`)**: `index.html`, `styles.css`, `i18n.js`, `app.js`, `_headers` — thiết kế theo `design-system/porttrip-cloud-erp/` (sinh bởi `ui-ux-pro-max --design-system`), bảng màu sáng dễ trình chiếu (`#EFF6FF`, `#FFFFFF`, `#2563EB`, `#EA580C`), icon SVG không emoji, `中文` mặc định / `EN` tức thời, game 3D trên cùng, KPI/台账/BXH/thống kê/tải Win64 bên dưới, trạng thái tải/lỗi/offline trung thực, nút thoát toàn màn hình nổi.
- **Unity r7 Cloud + Sửa lỗi + UX mới**:
  - `PortTripR7CloudModels.cs` & `PortTripR7CloudService.cs`: `UnityWebRequest` hai chiều, nickname an toàn, hàng đợi offline bền vững (`PortTripR7CloudQueue.json` nguyên tử trên Win64 / `PlayerPrefs` trên WebGL), retry lũy thừa và `idempotencyKey`.
  - `PortTripCloudWeb.jslib` & `PortTripWindowManager.cs`: sửa dứt điểm lỗi nút **Window** bị kẹt toàn màn hình trên WebGL (do `Screen.fullScreenMode == FullScreenWindow` luôn trả về `true` trên Unity 2022.3 WebGL), chuyển sang DOM `document.fullscreenElement` trực tiếp và `postMessage` cho iframe cổng ERP; Win64 lưu/khôi phục kích thước cửa sổ an toàn.
  - `PortTripCameraController.cs`: thêm `ChaseHeadingMode` (camera 3D sau-trên theo yaw mũi xe, `SmoothDampAngle` không giật 359°/0°, không lật 180° khi lùi/dừng).
  - `PortTripR7Minimap.cs`: minimap nhỏ góc phải xoay Heading-Up theo hướng xe với `RectMask2D`, nhãn địa điểm và chữ `N` luôn nằm ngang dễ đọc; bản đồ `M` giữ North-Up.
  - `PortTripR7WorldBuilder.cs`: gắn mô hình gốc `.obj` (`OriginalObj_ReeferCraneHub`) ở Seaport A và làm phong phú 7 khu (tòa phụ & cột cờ HQ, reefer Ngân hàng/Hải quan/Cảng A, nhà kính & thùng hàng 2 khu nông sản, 2 xe nâng chuyển động, tàu lai dắt, xe chờ Cửa khẩu B, đèn đường, cây xanh, mũi tên chỉ làn) không thêm vật cản gameplay.
  - `PortTripR7App.cs`, `PortTripR7Loc.cs`, `PortTripR7SceneBuilder.cs`, `Assets/_Project/link.xml`, `Assets/WebGLTemplates/PortTripR7/index.html`, `Packages/manifest.json`.
  - Đã áp dụng các nguyên tắc từ `ui-ux-pro-max`, `craft-game-floors` (`camera-rigs.md`, `game-shell.md`, `live-floor.md`), `optimize-web` (giảm `Cloud_WebGL.wasm` từ 30,00 → 25,04 MiB và `data` từ 11,34 → 10,03 MiB; `targetFrameRate = -1` trên WebGL; giữ `Physics`/`UnityWebRequest` qua `link.xml`), và kiểm tra CLI `unity editors` (Unity `2022.3.62f2`, không dùng `com.unity.pipeline` do yêu cầu Unity 6.0+).

## 4. Kết quả kiểm thử (phân biệt rõ Local vs Online)
- **Local unit & economy parity (`node Tools/Cloud/run_unit_tests.cjs`)**: 7/7 PASS (FTA full loan $83.108 S, min loan overdraft $80.429 S, MFN+Storm+Claim+Late+OD $22.925 B, Net-30 60d cash crunch $72.770 A, Emergency Broker + từ chối giá sai, nickname/idempotency validator, RandomMarket seed tất định).
- **Local Wrangler dev + D1 (`Tools/Cloud/test_api.py http://127.0.0.1:8787`)**: 7/7 PASS.
- **Online HTTPS thật (`Tools/Cloud/test_api.py https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev`)**:
  - `GET /api/health` -> 200, `db: "connected"`.
  - `POST /api/sessions` (Win64 nickname `测试海运_1521AE` ZH) -> 201 (`$83.108`, Rank S).
  - Gửi trùng cùng `idempotencyKey` -> 200 (`duplicate: true`, không ghi trùng).
  - `POST /api/sessions` (WebGL nickname `WebGL_EN_1521AE` EN) -> 201 (`$22.925`, Rank B, OD `$120k`, MFN `$51k`, Claim `$14.875`, SLA `$9k`).
  - Gian lận `netProfit=999999` -> **422**; giá vượt trần -> **422**; XSS `<script>alert(1)</script>` -> **400**.
  - `GET /api/ledger`, `/api/leaderboard`, `/api/stats` -> 200 với đúng số liệu thật từ D1 và `rejectedSubmissions: 3`.
- **Online Streaming Download (`Tools/Cloud/test_download_win64.py`)**: tải đầy đủ `MuaVang-PortTrip-Cloud-Win64.zip` (`33.066.843 bytes`, 157 file, khớp SHA-256 `73f026fa9b3c5fc71a76b7f9a6ef4f958f9829705b14f447e62b219e6053032a`).
- **Online WebAssembly & Headers**: `GET /game/Build/Cloud_WebGL.wasm` -> `200`, `Content-Type: application/wasm`, edge tự nén `Content-Encoding: br`, magic bytes gốc `0061736d01000000` (không lỗi double-compression).
- **Trình duyệt Chrome trên URL HTTPS thật (`chrome-devtools`)**:
  - Portal `/`: 0 lỗi console, `中文`/`EN` tức thời, từ chối `<script>bad</script>` tại ô nickname, hiển thị dữ liệu thật từ D1, nút thoát fullscreen ẩn khi không fullscreen (`display: none`).
  - WebGL `/game/`: **0 lỗi console / 0 lỗi `MeshCollider`/`CapsuleCollider`/`SphereCollider`**, thanh Cloud hiển thị trực tiếp `线上已通 (2)`, nút góc phải hiển thị đúng `全屏` khi ở cửa sổ thường, đã lái thực tế qua Ngân hàng (`$410.000`, `58 km/h`), rẽ hướng Đông -> camera 3D & minimap Heading-Up xoay đồng bộ, chữ ngang dễ đọc.
  - Chu kỳ phóng to/thu lại fullscreen trực tiếp trên `/game/`: **2/2 chu kỳ PASS** (`unity-container` vào/thoát sạch, pill thoát hiện/ẩn đúng, kích thước canvas khôi phục `1536×746`).
- **Win64 `.exe` local**: `Builds/PortTrip/Cloud_Win64/MuaVang/MuaVang.exe` khởi chạy ổn định (`WIN64_LAUNCHED_ALIVE=True`) và đóng sạch bằng `CloseMainWindow` (`WIN64_EXITED_CLEANLY=True`).

## 5. Gói bàn giao (`Releases/PortTrip-Cloud-ERP-r7/`)
- `MuaVang-PortTrip-Cloud-Win64.zip` (31,53 MiB)
- `MuaVang-PortTrip-Cloud-WebGL.zip` (13,01 MiB)
- `model/porttrip_reefer_crane_hub.obj` & `.mtl`
- `database/schema.sql` & `database/porttrip-cloud-sample.sqlite`
- `backend-worker/` (mã Worker sạch, không `node_modules` / `.wrangler`)
- `README-CLOUD-DEPLOY-ZH-EN.md`
- `SHA256SUMS.txt`
- Ảnh minh chứng trước/sau: `docs/evidence/before-r7-start.png`, `after-v5-start.png`, `after-v5-driving-chase.png`, `after-v5-driving-turn.png`, `portal-live-before-polish.png`, `portal-live-v5-after-polish.png`.

## 6. Chưa xác minh / rủi ro còn lại
- Chưa chơi thủ công trọn vòng giao hàng từ trình duyệt/Win64 trên thiết bị cảm ứng thật (HarmonyOS/iOS Safari) và Brave/Edge GUI thật; chỉ xác minh trực tiếp qua Chrome (WebGL HTTPS + ERP portal + fullscreen cycles) và kiểm thử API/tải file trực tiếp trên HTTPS.
- `GET /api/download/win64` khi đi qua `TransformStream` có thể trả `Transfer-Encoding: chunked` thay vì `Content-Length` trên phản hồi `GET` (trong khi `HEAD` vẫn trả đủ `Content-Length`). Đã xác minh kích thước tải thực tế và SHA-256 trùng khớp 100%.
- D1 hiện có 2 bản ghi kiểm thử khói (`1521AE`) và 3 lượt đếm `audit_rejections` để chứng minh đọc/ghi thật; có thể xóa nếu muốn sạch hoàn toàn trước buổi trình chiếu.
- Giới hạn miễn phí Cloudflare: mỗi tệp tĩnh <= 25 MiB (đã xử lý bằng tách chunk `16 MiB` cho `Cloud_WebGL.wasm` 25,04 MiB và Win64 ZIP 31,53 MiB), D1 Free 5M read / 100K write mỗi ngày.
- Trong `eval` không tương tác trực tiếp của Chrome DevTools, lời gọi `requestFullscreen()` trên tab `pageId: 4` (chưa focus) bị trình duyệt chặn user-gesture (`Error: not granted`); đã xác minh đầy đủ 2 chu kỳ trên tab game đang focus `pageId: 5` và trạng thái CSS/DOM nút thoát trên portal.
