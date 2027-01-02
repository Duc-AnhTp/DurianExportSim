# Báo cáo bàn giao Mục 81 (+ gộp 84) · Hệ thống Hướng dẫn 3 Tab, Toast Non-Overlap, SLA 150s/120s & Preview Local-Only

- **Nhánh / Workspace:** `Duc-AnhTp/PortTrip-AutoDrive` (`D:/User/HUCE/HK1_2627/Orca/Workspaces/DurianExportSim/PortTrip-AutoDrive`)
- **Commit chính:**
  - `67064a1` — Cài đặt Mục 81: Hướng dẫn 3 tab, sơ đồ tuyến đường vector `MaskableGraphic`, gợi ý lái 1 dòng lưu cục bộ, QA suite.
  - `f6f26c4` — Phân biệt `Agro A/B` theo `signedGrade`, làm rõ `DDP without C/O` cho thuế MFN `12%`, ví dụ minh họa `30 days`, chặn rò phím khung hình đóng Guide (`_guideClosedFrame`).
  - `4a13ba9` — Sửa lỗi `ToastBanner` đè lên `HudContextHint` / nút `×` ngay sau khi ký hợp đồng (`msg_acb408443329`), thêm kiểm tra hình học non-overlap `1280x720` & `1024x600`.
  - `0711476` (coordinator, Mục 84) — Điều chỉnh SLA `150s` (chuẩn) / `120s` (`HolidayRush` 80%), `IsDeliveryLate` làm tròn 3 chữ số thập phân, chế độ `LocalOnly` cho preview, kiểm tra `db: "connected"` + `baseSlaSeconds` + biên nhận `session_code`.
  - `c3f9d43` — Sửa lỗi mã hóa chuỗi `cloud_local` từ `0711476` (`"???? ? ???"` / `"Local only ? No SQL"`) thành `"仅本地 · 无 SQL"` / `"Local only · No SQL"` (`0` ký tự thiếu trong `PortTripR7Charset.txt`).
- **Tài liệu & bằng chứng trước đó (được giữ nguyên 100%):** `docs/evidence/PORTTRIP-AUTODRIVE-REPORT-VI.md` và toàn bộ `docs/evidence/autodrive/`.

## 1. Đáp ứng đặc tả Mục 81 (`e1672` + Q1–Q10 + `msg_ed3927f1e447`) & gộp 84

| Hạng mục | Trạng thái | Chi tiết xác minh |
| --- | --- | --- |
| **Tab Tổng quan (Overview)** | Đạt | Tự mở đúng 1 lần trên mỗi máy/trình duyệt (mặc định **ZH**), có nút **Skip** (`跳过`) và chuyển nhanh **`中文 / EN`** ngay phía trên. Đóng/Skip quay về màn hình chọn đơn, không tự ký hợp đồng hay chạy SLA. |
| **Sơ đồ tuyến đường vector** | Đạt | `HQ → Bank → Agro → Packing → Customs → (Port A \| Border B) → ERP P&L` bằng `MaskableGraphic` vector sắc nét, đánh dấu `Done` (`✓` xanh), `Next Stop` (vàng), `Pending`, làm mờ nhánh không chọn sau khi ký. |
| **Phân biệt Agro A/B vs Buyer A/B** | Đạt | Trước khi ký hiển thị `产区 A/B` / `Zone A/B`; sau khi ký chọn `Zone B` cho `Premium` và `Zone A` cho `Standard` độc lập với điểm đến `Port A` / `Border B`. |
| **Gợi ý lái 1 dòng (HUD)** | Đạt | Hiển thị ngay dưới mục tiêu (`HudContextHint` `x=12..390, y=-104..-78`), nút tắt `×`, lưu cục bộ `PortTripAutoDrive_GuideHints_v1`; `HudStatusPill` (`x=398..710`) và `OverdraftBadge` (`x=12..290, y=-138..-108`) tách biệt hoàn toàn. |
| **Tab Điều khiển (Controls)** | Đạt | Giải thích lái tay, AutoDrive (`G`/nút), `×1`/`×2`, takeover về `×1` giữ vận tốc, Continue, `M`, `E`, `Esc`, `F11`, tạm dừng khi đọc. Mở lại được từ Start, HUD và Pause; đóng Guide trả đúng màn hình, trạng thái tạm dừng và `timeScale` (`×2`). |
| **Tab Thương mại (Business)** | Đạt | C/O & FTA (`0%` DDP vs **`12%` MFN cho `DDP without C/O`**), vay vốn lưu động & thấu chi khẩn cấp, công thức ERP P&L, và ví dụ cố định (không phải báo giá live): **`$100,000 × assumed 1%/month (30 days) = $1,000 interest`**. |
| **Chống rò phím & cô lập QA** | Đạt | `_guideClosedFrame` chặn rò phím khung hình đóng; `ToggleMap`/`SetPaused` bỏ qua khi Guide đang mở. QA dùng `PortTripR7Guide.ResetMemoryOverride` & `OfflineOnlyOverride` trước `Awake/Start`, không ghi đè `PlayerPrefs` người chơi. |
| **Sửa lỗi `ToastBanner` (`msg_acb408443329`)** | Đạt | Khi lái (`!IsStartOpen && !IsSummaryOpen`), `ToastBanner` nằm ở `y=-188..-144`, `±280` (`auto-sizing 10.5–15.5`), nằm dưới cả `HudContextHint`, `HudStatusPill` và `OverdraftBadge`, tránh `MinimapCorner` ở `1024x600`, `1024x768`, `1280x720`, `1920x1080`. |
| **Gộp Mục 84 (SLA & LocalOnly)** | Đạt | Hạn SLA chuẩn **`150s`**, `HolidayRush` **`120s`** (`80%`). `IsDeliveryLate` so sánh ở độ chính xác 3 chữ số. Preview origin `porttrip-autodrive-preview` tự chuyển `LocalOnly` (`仅本地 · 无 SQL` / `Local only · No SQL`, vô hiệu hóa nút Sync, **0** request API). |

## 2. Kết quả kiểm thử trên `c3f9d43` (gộp 81+84)

- **Kiểm tra glyph / font SDF:** `R7_SDF_BUILT: glyphs=605 atlas=2048x2048 missing=0` (`GUIDE_MISSING_CJK=0`, `cloud_local` `0` ký tự thiếu).
- **Mono unit tests (`Tools/PortTripTests`):** `PORT_TRIP_TESTS: passed=1627, failed=4` (toàn bộ 27+ test `Guide.*` và r7 PASS; chỉ còn 4 test r5 legacy có sẵn: `Collision2.AfterCooldown`, `CollisionCount2`, `CollisionTimeLost4s`, `ElapsedIncludesTimeLoss`).
- **QA 3D Unity live (`R7QA_81_84_Out`, `-cloud-offline -qa-no-focus-pause`):** **`R7QA_SUMMARY: passed=129 failed=0`** (`QA_RUN_EXIT=0`):
  - **Biên SLA:** `Econ.RushDeadline` (`120s`), `Econ.ExactlyOnTime150`, `Econ.Late150`, `Econ.ExactlyOnTime120`, `Econ.Late120` — **PASS**.
  - **Chặng 1 (`Seaport A`, `×1`):** `signToErpSLA=108.0s`, `setupLeak=0.04s`, `limit=150s` → **`Drive1.StandardOnTime` PASS**, `Penalty $0`, `Rank: S`, Net Profit `$91,500` (`5/5` chặng `0` va chạm).
  - **Chặng 2 (`Land Port B`, `×2`):** `signToErpSLA=113.3s`, `setupLeak=0.08s`, `limit=150s` → **`Drive2.StandardOnTime` PASS**, `Penalty $0`, `评级: B`, Net Profit `$31,925` (`5/5` chặng `0` va chạm).
  - **Guide & Toast non-overlap:** `Guide.FirstRunAutoOpened`, `Guide.DefaultLanguageZh`, `Guide.FirstRunNoAutoSignOrTimer`, `Guide.FreezeAndRestoreX2`, `Guide.OpenFromPause`, `Guide.CloseFromPauseStaysPaused`, `Guide.HintToggledOff`, `Guide.HintToggledBackOn`, `Guide.ToastPeersFound`, `Guide.ToastNoOverlap1280`, `Guide.ToastNoOverlap1024` — **PASS**.
  - **Font / Ngôn ngữ:** `Font.ZeroMissingGlyphs` PASS, `Loc.ZeroViInLiveUi` PASS, `Cloud.QaIsolatedOffline` PASS.

## 3. Bản xem trước WebGL HTTPS (cô lập, không D1)

- **URL:** `https://porttrip-autodrive-preview.porttrip-cloud-erp-worker.workers.dev/game/`
- **Worker:** `porttrip-autodrive-preview` (Version ID: **`3e559735-b6a9-4c4e-85a0-47f8a04ee688`**, `d1: "isolated-none"`, `POST /api/sessions` trả `stored: false`, không chạm D1/API production).
- **Kích thước asset:** `AUTODRIVE_WEBGL_BUILD_PASS: 37829018`, `AutoDrive_WebGL.wasm`: `26803747` bytes (`part00=16777216`, `part01=10026531`), `HEAD` trả `200 application/wasm`.
- **Smoke test Chrome (`isolatedContext=combined81-84-smoke`):**
  - Chỉ tải 5 file tĩnh từ origin preview; **0** request `/api/health`, **0** request `/api/sessions`, **0** request domain ngoài, **0** lỗi console.
  - Màn hình Start hiển thị đúng **`仅本地 · 无 SQL`** / **`Local only · No SQL`** với nút **Sync** bị vô hiệu hóa; HUD lái hiển thị hạn **`150s`**.

## 4. Gói bàn giao tách biệt

| Gói | Đường dẫn | Kích thước / Ghi chú |
| --- | --- | --- |
| **Win64 Offline (81+84)** | `Builds/PortTrip/AutoDrive_Win64/MuaVangAutoDrive/MuaVangAutoDrive.exe` | `AUTODRIVE_WIN64_BUILD_PASS: 91384735` (`666,624` bytes exe, `12/29/2026 3:39:27 AM`), kèm `RUN-OFFLINE-TEST.bat` (`-cloud-offline`). Đã loại bỏ `PORT_TRIP_R7_QA`. |
| **WebGL Preview (81+84)** | `Builds/PortTrip/AutoDrive_WebGL/` | `AUTODRIVE_WEBGL_BUILD_PASS: 37829018`, đã stage vào `cloud/preview-public/` và deploy lên `porttrip-autodrive-preview`. |
| **QA Runner** | `Builds/PortTrip/AutoDrive_QA/MuaVangAutoDriveQA/MuaVangAutoDriveQA.exe` | Chỉ dùng nội bộ để kiểm thử (`PORT_TRIP_R7_QA`). |

> Không ghi đè các gói `Win64_R7`, `WebGL_R7`, `Cloud_Win64`, `Cloud_WebGL` và không chỉnh sửa `docs/evidence/autodrive/`.

## 5. Ảnh bằng chứng (`docs/evidence/guide/`)

- **Guide & đa độ phân giải:** `guide_01_firstrun_overview_zh_1280x720.png`, `guide_02_overview_en_1280x720.png`, `guide_03_controls_en_1280x720.png`, `guide_04_business_en_1280x720.png`, `guide_05_business_zh_1280x720.png`, `guide_06_narrow_en_1024x600.png`, `guide_07_wide_zh_1920x1080.png`, `guide_08_progress_a_zh_1280x720.png`, `guide_09_progress_b_en_1280x720.png`, `guide_10_hud_hint_en_1280x720.png`, `guide_11_hud_hint_zh_1280x720.png`.
- **Toast non-overlap (150s):** `guide_12_signed_toast_en_1280x720.png`, `guide_13_signed_toast_zh_1024x600.png`.
- **ERP đúng hạn 150s (81+84):** `erp_81_84_seaport_a_150s_en.png`, `erp_81_84_landport_b_150s_zh.png`.
- **WebGL preview live:** `webgl_01_firstrun_zh.png`, `webgl_02_business_en.png`, `webgl_03_start_after_skip.png`, `webgl_04_hud_hint_autodrive.png`, `webgl_81_84_start_local_zh.png`, `webgl_81_84_start_local_en.png`, `webgl_81_84_signed_150s_en.png`.
- **Log QA:** `docs/evidence/guide/r7qa_report.txt` (`129 passed, 0 failed`).

## 6. Giới hạn còn lại

- Bản chính v7 vẫn giữ hạn cũ. Đã xác minh kết nối D1 chính ở chế độ chỉ đọc.
- Đã kiểm tra kiểu TypeScript, chạy 8/8 bài thử tính toán và đối chiếu giao dịch với D1 cục bộ. Xem [báo cáo kiểm tra hạn giao và dữ liệu](PORTTRIP-DELIVERY-DB-84-VI.md).
- Chưa kiểm thử trên thiết bị cảm ứng thật hoặc macOS.
- Cột đèn phía nam trạm `Bank` nằm sát góc bệ tím (chỉ là chi tiết thị giác nhỏ, không ảnh hưởng va chạm).
- 4 unit test r5 legacy sẵn có và chuỗi `erp_assist_note` legacy ngoài phạm vi Mục 81 không bị chỉnh sửa.
