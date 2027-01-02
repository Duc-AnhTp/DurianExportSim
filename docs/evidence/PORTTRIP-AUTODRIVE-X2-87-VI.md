# Báo cáo sửa lỗi Mục 87 · AutoDrive ×2 chạy vòng gần Vườn A (FPS thấp & bẫy vòng cua)

Ngày 29/12/2026 · Nhánh `Duc-AnhTp/PortTrip-AutoDrive` · Bảo toàn 100% thay đổi Mục 86 (`7812e06`, `r7-cloud-v8`, D1 chính thức `11` phiên + `Demo86`).

## 1. Nguyên nhân gốc (Root Cause)

1. **Lệch nhịp `Update()` vs `FixedUpdate()` và đọc `transform` đã nội suy (`PortTripR7App.cs`, `PortTripTruckController.cs`):**
   - Trước đây `AutoDrive.Evaluate(...)` chạy trong `Update()`, đọc `Truck.transform.position` / `Truck.transform.eulerAngles.y` khi `RigidbodyInterpolation.Interpolate` đang bật (`autoSyncTransforms = false`).
   - Khi Chrome WebGL dùng kết xuất phần mềm tụt FPS (~3–15 FPS) kết hợp `Time.timeScale = 2f`, Unity chạy dồn nhiều bước `FixedUpdate` (`0.02s`, tối đa `Maximum Allowed Timestep = 0.333s` → tới `33` bước/khung ở `3 FPS ×2`) trong khi `OverrideThrottle/Steer/Brake` bị đóng băng theo khung hình cũ.
   - Tương tự, `SyncTrailerTransformNow()`, `ResolveTrailerCollisions()`, `OnCollisionEnter`/`OnCollisionStay` và `UnstuckToNearestRoad()` đọc `transform` thay vì `_rb.position` / `_rb.rotation`.
   - **Tái hiện bằng mô phỏng tất định (`repro_agroa2..4.cs`):** Tại `3 FPS ×2` (`Upd`), xe quăng lái `±45°` tràn lề (`x=-193..-181`), kéo dài tới `31.1s–72.8s` và dạt ra ngoài ô Vườn A (`x=-196.4`, sát `AgroA_Crate`/`AgroA_Shed`). Chuyển sang `FixedUpdate` giúp xe dừng đúng `(-187.9, -36.2), yaw=-31.6°` ở `21.1s` giống hệt từ `3 FPS` tới `60 FPS`.
2. **Bẫy hình học bán kính vòng cua tối thiểu & waypoint `isBayEntry` (`PortTripAutoDriveController.cs`):**
   - Ở `v = 8.0 m/s` với trần bám ngang `0.90g`, bán kính cua tối thiểu $R_{\min} = v^2 / a_{\text{lat}} \approx 7.25\text{ m}$. Nếu xe vượt `wp1` (`isBayEntry`) với `|angDeg| = 45°–65°`, `ComputeSafeCornerSpeed` vẫn cho chạy `7.8–12.0 m/s` và dải phanh `-1.2` quá rộng, khiến mục tiêu nằm lọt bên trong đường tròn cua.

## 2. Thay đổi đã thực hiện (trước → sau)

| Tệp / Hàm | Trước | Sau |
| --- | --- | --- |
| `PortTripTruckController.cs` (`PhysicsPosition`, `PhysicsRotation`, `FixedUpdateAutoDriveHook`, `SyncTrailerTransformNow`, `ResolveTrailerCollisions`, `OnCollisionEnter/Stay`, `UnstuckToNearestRoad`) | Không có hook `FixedUpdate`; đọc `transform.position` / `transform.forward` cũ trong vật lý & rơ-moóc. | Bổ sung `PhysicsPosition`/`PhysicsRotation` đọc từ `_rb`, thêm `FixedUpdateAutoDriveHook` chạy **mỗi bước `FixedUpdate`** ngay sau kiểm tra nhường lái tay (`HasManualDrivingInput`). Đồng bộ trailer và va chạm theo `_rb`. |
| `PortTripR7App.cs` (`StepAutoDriveFixed`, `Update`) | Gọi `AutoDrive.Evaluate(...)` trong `Update()` mỗi khung hình dựng. | Gọi `AutoDrive.Evaluate(...)` trong `StepAutoDriveFixed(fdt)` qua `FixedUpdateAutoDriveHook` với pose `_rb` thật và `TrailerPose` tính từ `_rb`; `BlockedNoRoute` hoãn mở modal sang `Update()` qua `_pendingBlockedModal`. |
| `PortTripAutoDriveController.cs` (`Evaluate`) | Chỉ phanh gắt khi `|angDeg| > 65°`; `spdErr < -1.2f`; không có cơ chế vượt `isBayEntry` đã nằm phía sau. | Bổ sung giới hạn tốc độ vòng cua dạng đóng $v_{\text{arc}} = \sqrt{m \cdot a_{\text{lat}} \cdot \frac{d}{2\sin|\theta|}}$ (`m = 0.60` trong sân / `0.72` ngoài đường; trần `2.4 m/s` bãi / `3.2 m/s` đường khi `|θ| > 89°`), siết dải phanh `-0.6f` khi vào cua/bãi, và thêm guard vượt `isBayEntry` nếu điểm đã ở sau đầu xe (`dist ≤ 12m`, `dot < -0.5f`, điểm tiếp gần hơn). |
| `Tools/PortTripTests/Program.cs` (`TestAutoDriveLowFpsAndAntiOrbit`) | Chưa có test FPS thấp & chống chạy vòng. | Thêm 60 assertion `AD87.*`: `Bank→AgroA` ở `60/30/15/10/6/3 FPS × {1,2,4}`, đảo `×1↔×2` giữa chặng, đủ 8 chặng `12 FPS ×2`, và quét 192 tư thế giữa sân Vườn A (`v0 = 8, 16 m/s`). |
| `PortTripR7QaDriver.cs` (`DriveWithRealAutoDrive`) | Chưa ép tụt FPS trên `AD_D2_ToAgroA_x2`. | Thêm `simulatedStutterMs: 80` (`~11.9 FPS`) và `toggleMidScale: true` (`×2 → ×1 → ×2`) cho chặng `AD_D2_ToAgroA_x2`. |

## 3. Kết quả kiểm thử

| Hạng mục | Kết quả | Chi tiết |
| --- | --- | --- |
| **Mono unit tests** (`Tools/PortTripTests`) | **`passed=1687, failed=4`** | +60 test `AD87.*` PASS `60/60`; chênh lệch vị trí giữa `3 FPS ×4` và `60 FPS ×1` `< 0.05m`; `0/192` chạy vòng sân Vườn A. Chỉ còn 4 lỗi r5 legacy sẵn có. |
| **Worker TypeScript & kinh tế** | **PASS** | `tsc --noEmit` PASS; `Tools/Cloud/run_unit_tests.cjs` **8/8 PASS**. |
| **Wrangler D1 cục bộ** (`test_api.py` @ `127.0.0.1:8788`) | **PASS (`EXIT=0`)** | `/api/health`, submit Win64/WebGL, gửi lặp `200 duplicate=true`, phân biệt SLA v7/AutoDrive, chặn tamper/giá sai/XSS, ledger/leaderboard/stats, download manifest Win64. **Không chạm D1 thật.** |
| **Font SDF** | **PASS** | `R7_SDF_BUILT: glyphs=605 atlas=2048x2048 missing=0`. |
| **Unity 3D Live QA** (`R7QA_87_Out`, `-cloud-offline -qa-no-focus-pause`) | **`passed=129, failed=0`** | `AD_D2_ToAgroA_x2` (`avgFps=11.9, stutter=80ms, toggle=True`): **`arrived=True, hits=0, sim=21.3s, pos=(-187.8,-36.4), yaw=328°, psi=-3.3°`** — khớp `×1` (`21.1s, (-187.8,-36.4), 328°, -3.3°`). Toàn bộ `10/10` chặng `0` va chạm; `Drive1_SeaportA_x1=120.8s/150s` (`11.1s` đèn đỏ), `Drive2_LandPortB_x2=113.9s/150s`. |
| **Windows `.exe` sạch** | **PASS** | `AUTODRIVE_WIN64_BUILD_PASS: 91385759`, mở lên ổn định 4s và thoát sạch (`WIN64_EXIT_CODE=0`, `REMAINING_PROCS=0`). |
| **Triển khai WebGL chính (`porttrip-cloud-erp`)** | **PASS** | Version **`529dc5ed-d23f-48a2-99d2-e42208c3dcd1`**, `r7-cloud-v8`, `?v=ad87`, giữ nguyên `env.DB` D1. |
| **Triển khai Preview (`porttrip-autodrive-preview`)** | **PASS** | Version **`8aa84406-1c5a-4f6c-941b-ffb8889112d6`**, `d1: "isolated-none"`, `LocalOnly`. |
| **Đối chiếu SHA-256 trên HTTPS chính thức** | **4/4 MATCH** | `loader.js` `20680` (`95d413ec...`), `framework.js` `419263` (`d12efacb...`), `data` `10576741` (`9dc127e8...`), `wasm` `26805740` (`5232b200...`). `HEAD /api/download/win64`: `33116340` bytes, SHA-256 `94a910e9ba9d965f5b64a42698eecc48e92babbbec99f4ed0be91cac63393185`. |
| **Chrome thật trên HTTPS chính thức (`prod87-smoke`)** | **PASS** | `0` lỗi console, hiển thị **`Cloud SQL Online (11)`**, gọi `/api/health` cùng tên miền. Bật **`cpuThrottlingRate: 6`** đi `Bank → Vườn A` ở **AutoDrive `×2`**: xe vào đúng ô vàng, **không chạy vòng**, tự đỗ và tự mở bảng giao dịch Vườn A (`64.1s / 150s`). Nhấn `W` nhường lái tay về `×1` mượt mà. |
| **Bảo toàn D1 chính thức** | **PASS** | Trước & sau toàn bộ kiểm thử: `GET /api/health` giữ nguyên `db: "connected"`, `baseSlaSeconds: 150`, **`totalSessions: 11`**; `/api/ledger?q=R7-20261228-EVLS` giữ nguyên `Demo86` (`net_profit=86500`). |

## 4. Ảnh bằng chứng (`docs/evidence/autodrive87/`)

- [prod_01_start_cloud_online_en.png](file:///D:/User/HUCE/HK1_2627/Orca/Workspaces/DurianExportSim/PortTrip-AutoDrive/docs/evidence/autodrive87/prod_01_start_cloud_online_en.png) — Trang Start chính thức hiển thị `Cloud SQL Online (11)`.
- [prod_02_agro_a_x2_cpu6x_arrived.png](file:///D:/User/HUCE/HK1_2627/Orca/Workspaces/DurianExportSim/PortTrip-AutoDrive/docs/evidence/autodrive87/prod_02_agro_a_x2_cpu6x_arrived.png) — Chrome thật `cpuThrottlingRate: 6`, AutoDrive `×2` đỗ đúng ô `Zone A` và tự mở giao dịch (`64.1s / 150s`).
- [prod_03_manual_takeover_x1.png](file:///D:/User/HUCE/HK1_2627/Orca/Workspaces/DurianExportSim/PortTrip-AutoDrive/docs/evidence/autodrive87/prod_03_manual_takeover_x1.png) — Nhường lái tay bằng phím `W` về `×1`, rơ-moóc 20ft chứa sầu riêng nằm gọn giữa cổng `Zone A`.
- [qa_agro_a_x2_11fps_toggle_zh.png](file:///D:/User/HUCE/HK1_2627/Orca/Workspaces/DurianExportSim/PortTrip-AutoDrive/docs/evidence/autodrive87/qa_agro_a_x2_11fps_toggle_zh.png) — QA 3D Unity `AD_D2_ToAgroA_x2` ép lag `80ms/frame` (`avgFps=11.9`, đảo `×2→×1→×2`).
- [r7qa_report.txt](file:///D:/User/HUCE/HK1_2627/Orca/Workspaces/DurianExportSim/PortTrip-AutoDrive/docs/evidence/autodrive87/r7qa_report.txt) — Log đầy đủ `129 passed, 0 failed`.

## 5. Giới hạn còn lại

- Chưa thử nghiệm trực tiếp trên điện thoại cảm ứng thật / macOS.
- Không chạy giao dịch ghi thật lên D1 chính trong lần này (theo đúng yêu cầu bảo toàn 11 phiên); đã kiểm tra ghi/đọc/idempotency đầy đủ trên Wrangler D1 cục bộ.
- `Drive1_SeaportA_x1` đạt `120.8s / 150s` do dừng đèn đỏ `11.1s` trước Port A (thời gian lái thực tế ~`108.4s`, hoàn toàn trong hạn `150s`).
