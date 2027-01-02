# Báo cáo cập nhật PortTrip Cloud ERP v6 (`task_c522aa445ebd`)

## 1. URL HTTPS & trạng thái phiên bản
- **Cổng ERP**: `https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/`
- **WebGL 3D v6**: `https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/game/`
- **Worker Version ID**: `42f206fd-ab48-4fc0-9668-ddbc2d68830b` (`X-PortTrip-Build: r7-cloud-v6`)
- **D1 SQLite**: `porttrip-cloud-erp-db` — `db: "connected"`, `totalSessions: 3` (thêm 1 bản ghi người chơi thật ngoài 2 mẫu kiểm thử trước đó).
- **Win64 v6 ZIP**: `/api/download/win64` — `33.069.579 bytes`, 157 file, SHA-256 `94fd3a4e67a95cba9e73054942a0423eee2dafec73e1990a158a1a6ba0ff9325`.

## 2. Khắc phục lệch phiên bản / cache query trên `/game/`
- **Nguyên nhân**: Trước đó `_headers` chỉ đặt `no-cache` cho `/game/index.html`, còn `/game/` trả `public, max-age=0, must-revalidate` (`CF=HIT`), khiến các URL khác query string có thể nhận bản HTML khác nhau trong lúc rollout.
- **Cách sửa**:
  - `cloud/public/_headers`: đặt `Cache-Control: no-store, no-cache, must-revalidate, max-age=0` và `CDN-Cache-Control: no-store` cho `/`, `/index.html`, `/game/`, `/game/index.html`.
  - `cloud/worker/wrangler.jsonc` & `cloud/worker/src/index.ts`: đưa `/`, `/index.html`, `/game`, `/game/`, `/game/index.html` qua `run_worker_first` và `handleNoCacheHtml(...)`, redirect `302` từ `/game` -> `/game/` giữ nguyên query `?nick=...&lang=...`, gắn `X-PortTrip-Build: r7-cloud-v6`.
  - `Tools/Cloud/stage_webgl.py`: gắn `?v=6` vào `Cloud_WebGL.{loader.js,data,framework.js,wasm}` bên trong `cloud/public/game/index.html` để chống browser/IndexedDB tái dùng tệp cũ.
- **Kiểm chứng 6/6 URL sau deploy**: `/game/`, `/game/index.html`, `/game/?v=5`, `/game/?map=chase5`, `/game/?nick=PortTrader&lang=ZH`, `/game/?nick=PortTrader&lang=EN` đều trả **`Cloud_WebGL.wasm?v=6 | Build=r7-cloud-v6 | Cache-Control: no-store, no-cache, must-revalidate, max-age=0 | CDN-Cache-Control: no-store`**.

## 3. Bản đồ lớn `M` xoay theo hướng xe & tăng mật độ 60 tòa nhà kiến trúc
- **`PortTripR7Minimap.cs` & `PortTripR7App.cs` & `PortTripR7Loc.cs`**:
  - Thêm chế độ `HeadingUp = true` mặc định trên bản đồ lớn `M` (có `RectMask2D`, nhãn ngang, la bàn `N`) và nút chuyển `车头向上` / `方向：N` (`Heading-Up` / `North-Up`).
- **`PortTripR7WorldBuilder.cs` (`BuildCityAndIndustrialDistricts`)**:
  - Bổ sung **60 tòa nhà kiến trúc đa dạng** (đã xác nhận log thực trên WebGL: `R7_BUILDINGS_PLACED: 60`), tái sử dụng đúng **15 material dùng chung**, **0 collider**:
    - Trung tâm HQ Tây/Đông: 18 cao ốc văn phòng 3–5 tầng (dải kính xanh, mái hiên, tầng tum) & nhà phố mái dốc 2–3 tầng.
    - Đại lộ phía Nam (`z=-134..-132`): 14 tòa cao ốc & nhà phố tạo skyline đô thị cảng.
    - Khu lạnh phía Tây (`x=-160..-116`): 5 kho lạnh (cửa dock, chiller mái), nhà xưởng mái răng cưa và nhà phố.
    - Làng nông sản A & B: 8 nhà vườn mái dốc có silo & cottage.
    - Dải thương mại Đông (`x=+124..+156`): 3 kho lạnh, xưởng răng cưa, nhà phố.
    - Vành đai công nghiệp phía Bắc (gần Cảng A & Cửa khẩu B): 12 kho ngoại quan, xưởng răng cưa, văn phòng hàng hải & nhà phố.
  - **Hiệu năng WebGL so sánh v5 → v6**:
    - `Cloud_WebGL.wasm`: `25,04 MiB` → `25,06 MiB` (`+0,02 MiB`).
    - `Cloud_WebGL.data`: `10,03 MiB` → `10,03 MiB` (`+3,6 KB`).
    - Console Chrome trên HTTPS thật: **0 lỗi console / 0 lỗi collider**.

## 4. Ảnh minh chứng so sánh trước/sau (cùng vị trí)
- Trước (v5, ít nhà): `docs/evidence/after-v5-driving-chase.png`
- Sau (v6, 60 tòa nhà + camera đuổi + minimap Heading-Up):
  - `docs/evidence/after-v6-start.png` (`线上已通 (3)`)
  - `docs/evidence/after-v6-driving-chase.png` (tại đúng điểm xuất phát HQ, nhìn thẳng phố cao ốc + văn phòng + ngân hàng)
  - `docs/evidence/after-v6-driving-turn.png` (rẽ chéo Đông Bắc: camera & minimap xoay đồng bộ, lộ rõ cổng Packing, xe nâng, nhà phố nhiều màu, cao ốc kính xanh, biển chỉ dẫn rõ nét)
  - `docs/evidence/after-v6-map-heading-up.png` (bản đồ lớn `M` mặc định `车头向上`)

## 5. Vấn đề nhỏ còn lại (ghi nhận trung thực)
- Trên bản đồ lớn `M` ở chế độ `车头向上` (`after-v6-map-heading-up.png`):
  1. Góc phải nút `关闭` nằm dưới `GlobalBarR7` (`全屏`/`中文`/`EN`) — người chơi vẫn đóng dễ dàng bằng `M`, `Esc` hoặc phần trái nút `关闭`.
  2. Ba nhãn dài ở hàng giữa (`国际外贸总部`, `分拣质检中心`, `海关与原产地中心`) hơi chạm nhau theo chiều ngang; có thể đổi sang nhãn ngắn + tăng tỉ lệ zoom trong đợt polish tiếp theo mà không cần gấp vì bản đồ nhỏ góc phải khi lái đã hoàn toàn sắc nét.
