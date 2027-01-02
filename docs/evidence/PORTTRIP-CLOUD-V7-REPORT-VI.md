# Báo cáo cập nhật PortTrip Cloud ERP v7 (`task_6c652aa88ebf`)

## 1. Commit & URL HTTPS trên Cloudflare Workers Free
- **Commit sửa mã riêng (cho Harbor-Town cherry-pick)**: `783d296986b9b8942f1f170b4499cb7b1a395200` (`fix(porttrip-r7): anchor map card below GlobalBarR7 and add collision-free hub labels`) — chỉ chạm 2 file: `Assets/_Project/Scripts/PortTrip/Runtime/PortTripR7App.cs` và `Assets/_Project/Scripts/PortTrip/Runtime/PortTripR7Minimap.cs`.
- **Cổng ERP**: `https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/`
- **WebGL 3D v7**: `https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/game/`
- **Worker Version ID**: `bb386428-9021-45be-bd5e-aeac4ca51456` (`APP_VERSION: r7-cloud-v7`; lần deploy v7 đầu là `16f0c8f2-7db4-4efe-895a-9b460b593a79`, sau đó deploy bổ sung 1 file CSS sửa khung chờ iframe trên `/`).
- **D1 SQLite**: `porttrip-cloud-erp-db` — `db: "connected"`, `totalSessions: 4` (giữ nguyên toàn bộ dữ liệu D1 và các bản cũ, không sửa Harbor-Town).
- **Win64 v7 ZIP**: `/api/download/win64` — `33.071.822 bytes` (31,54 MiB, 2 chunk < 16 MiB), 157 file, `testzip() = None`, SHA-256 `21da052a06f1fd9f88cc50a862053ada2c107da25a6b473d387fcec9b4059ebe` (khớp byte-for-byte giữa file local và stream HTTPS).
- **WASM v7**: `Cloud_WebGL.wasm` `26.374.545 bytes` (25,15 MiB -> 2 part < 16 MiB), `Cloud_WebGL.data` `10.523.694 bytes` (10,04 MiB).

## 2. Khắc phục 2 lỗi bản đồ v6 + 1 lỗi phụ trên cổng ERP
1. **Tách nút Đóng khỏi `GlobalBarR7`** (`PortTripR7App.cs`):
   - Neo `MapCard` co giãn theo `anchor (0,0)-(1,1)` với `offsetMin (24,18)` và `offsetMax (-24,-66)`, luôn nằm dưới cạnh đáy `GlobalBarR7` (`y=-54`) 12 px ở mọi tỷ lệ màn hình, cửa sổ hẹp và toàn màn hình.
   - Chia lại header `MapCard`: tiêu đề (`0..0.64`), nút `BtnMapMode` (`0.65..0.82`), nút `BtnMapClose` (`0.83..1.0`, cao 40 px) — mép phải nút Đóng không còn bị che và rất dễ bấm/chạm.
2. **Chống chồng lấn nhãn trên mọi góc xoay** (`PortTripR7Minimap.cs`):
   - Tính kích thước pill động theo bề rộng chữ thực tế (`GetPreferredValues`), giữ nhãn luôn nằm ngang, có leader line mảnh nối về đúng tâm điểm hub.
   - Đặt theo thứ tự ưu tiên cụm trung tâm trước (`Packing -> Customs -> HQ -> Bank -> AgroA -> AgroB -> SeaportA -> LandPortB`) và chấm điểm tránh va chạm với mọi pill đã đặt, dot hub, mũi tên xe và huy hiệu la bàn `N`.
   - Đã kiểm tra mô phỏng toán học 96 cấu hình (4 kích thước × ZH/EN × HU/NU × 24 góc 0°..345°): **0/96 va chạm** tại `1280×720`, `ERP 1366×600`, và `Narrow 900×700`.
3. **Sửa lỗi phụ phát hiện khi kiểm thử cổng ERP `/`** (`cloud/public/styles.css`):
   - `.game-placeholder` có `display: flex;` ghi đè thuộc tính HTML `[hidden]`, khiến sau khi bấm `启动 3D 模拟游戏`, iframe WebGL đã tải xong ở bên dưới nhưng vẫn bị lớp placeholder che phủ.
   - Đã thêm `.game-placeholder[hidden] { display: none; }` và deploy lại để cổng ERP hiển thị đúng iframe WebGL sống.

## 3. Kết quả kiểm thử (trực tiếp, không lỗi console)
- **Headers & cache `/game/` (6/6 URL)**: `/game/`, `/game/index.html`, `/game/?v=6`, `/game/?map=v7`, `/game/?nick=PortTrader&lang=ZH`, `/game/?nick=PortTrader&lang=EN` đều trả `Cloud_WebGL.wasm?v=7 | X-PortTrip-Build: r7-cloud-v7 | Cache-Control: no-store, no-cache, must-revalidate, max-age=0 | cdn-cache-control: no-store`. (Lưu ý: ngay giây đầu rollout sau deploy, Edge tạm trả lẫn `v6` trên 2 URL trong vài giây; quét lại ngay sau khi lan truyền đều đạt 6/6 `v7`.)
- **Chrome headless trên WebGL v7 (local + HTTPS `/game/` + ERP iframe `/`)**:
  - **0 lỗi console** (`CONSOLE ERRORS: 0 []` ở cả 3 vòng kiểm thử).
  - `R7_BUILDINGS_PLACED: 60` giữ nguyên đầy đủ 60 tòa nhà.
  - **90° Tây (đúng vị trí v6)**: `ZH` (`after-v7-cdp-90w-zh-hu.png`, `live-v7-map-zh-hu.png`), `EN` (`after-v7-cdp-90w-en-hu.png`, `live-v7-map-en-hu.png`) — cả 3 nhãn giữa (`总部/质检/海关`), cặp `产区A/海运港A`, và cặp `产区B/陆路口岸B` tách rời hoàn toàn, không đè xe hay điểm đến.
  - **90° Đông**: `after-v7-map-90deg-zh-hu.png` — sạch, không chồng.
  - **Góc chéo (~45°)**: `after-v7-cdp-diag-zh-hu.png`, `after-v7-cdp-diag-en-hu.png` — sạch, không chồng, không cắt chữ.
  - **Hướng Bắc (`North-Up`)**: `after-v7-cdp-en-nu.png`, `after-v7-cdp-zh-nu.png` — sạch, không chồng.
  - **Cửa sổ hẹp `760×640` & rộng `1600×900`**: `after-v7-cdp-narrow-zh-hu.png`, `after-v7-cdp-narrow-en-hu.png`, `after-v7-cdp-wide-zh-hu.png` — sạch, `GlobalBarR7` luôn tách khỏi `MapCard`.
  - **Nút Đóng / `M` / `Esc`**: bấm đúng mép phải `BtnMapClose` (`nx=0.945, ny=0.128`, vùng từng bị che ở v6) đóng bản đồ sạch (`after-v7-cdp-after-close-btn.png`, `live-v7-map-closed.png`, `live-v7-erp-iframe-closed.png`); phím `M` mở và `Esc` đóng bình thường (`after-v7-cdp-after-esc.png`).
  - **Khung ERP iframe thật (`/`)**: `live-v7-erp-iframe-start.png` (`线上已通 (4)`), `live-v7-erp-iframe-map-zh.png`, `live-v7-erp-iframe-map-en.png`, `live-v7-erp-iframe-closed.png`.
- **Win64 v7 smoke test**: `Logs/win64-v7-smoke.log` — `MuaVang.exe` chạy `alive=True`, title `MuaVang`, `R7_BUILDINGS_PLACED: 60`, không exception/crash.

## 4. Ảnh so sánh trước / sau
- **Trước (v6)**: `docs/evidence/after-v6-map-heading-up.png`
- **Sau (v7, đúng góc 90° Tây trên HTTPS thật)**: `docs/evidence/live-v7-map-zh-hu.png`, `docs/evidence/live-v7-map-en-hu.png`, `docs/evidence/live-v7-map-closed.png`
- **Sau (v7, trong khung ERP iframe thật trên HTTPS)**: `docs/evidence/live-v7-erp-iframe-start.png`, `docs/evidence/live-v7-erp-iframe-map-zh.png`, `docs/evidence/live-v7-erp-iframe-map-en.png`, `docs/evidence/live-v7-erp-iframe-closed.png`
- **Bổ sung ma trận góc & kích thước**: `docs/evidence/after-v7-cdp-90w-zh-hu.png`, `docs/evidence/after-v7-cdp-90w-en-hu.png`, `docs/evidence/after-v7-cdp-en-nu.png`, `docs/evidence/after-v7-cdp-zh-nu.png`, `docs/evidence/after-v7-cdp-diag-zh-hu.png`, `docs/evidence/after-v7-cdp-diag-en-hu.png`, `docs/evidence/after-v7-cdp-narrow-zh-hu.png`, `docs/evidence/after-v7-cdp-narrow-en-hu.png`, `docs/evidence/after-v7-cdp-wide-zh-hu.png`, `docs/evidence/after-v7-map-90deg-zh-hu.png`, `docs/evidence/after-v7-map-zh-hu.png`

## 5. Giới hạn còn lại (ghi nhận trung thực)
1. **Minimap góc nhỏ khi lái**: trên góc nhỏ (không phải bản đồ `M`), huy hiệu `N` màu xanh dương đôi khi chạm sát cạnh trái viền nhãn `C/O Hall` (`海关C/O`), vẫn đọc rõ chữ và không che đường/xe.
2. **Nút `Full` / `Window` trong Chromium headless**: cú click tổng hợp qua CDP không chuyển trạng thái fullscreen thực của OS/trình duyệt headless (đã kiểm tra không lỗi và nhãn giữ đúng `Full` theo `PortTripWindowManager.IsFullscreen` — cần kiểm tay fullscreen thật trên desktop nếu muốn xác nhận chuyển chữ `Window` ↔ `Full`).
3. **Phần kịch bản đang chờ chốt**: giữ nguyên, chưa chỉnh sửa.
