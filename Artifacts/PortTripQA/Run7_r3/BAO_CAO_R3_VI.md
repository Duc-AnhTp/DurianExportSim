# Báo cáo hoàn thành bản `r3` — Chế độ Tự chơi 70/30 & Live Toast Localization

- **Commit mới (local, trên nền `b6b5983`):** được ghi trong `worker_done` (không push; giữ nguyên `b6b5983`, `fcd7e4b`, `0a36ef6`, `ProjectSettings/ShaderGraphSettings.asset`, game 12 tháng và toàn bộ ZIP cũ).
- **ZIP sạch `r3` (< 50 MB):**
  - Đường dẫn: `D:/User/HUCE/HK1_2627/Orca/Workspaces/DurianExportSim/UX-Illustrated-Yard/Releases/MuaVang-PortTrip-Win64-Mono-20261228-r3.zip`
  - Dung lượng: `32,954,406` bytes (`31.43 MB`)
  - SHA-256: `ea0bd77f01cc4a4427c6dcbf56589eb78bb1dc5e15ba3045f37b98e94ae8b18c`
  - Xác minh sạch: `CLEAN_HAS_QA_DRIVER=False`, `CLEAN_HAS_EXIT_QA_DRIVER=False`, `0` `*_DoNotShip`.
  - Smoke launch từ thư mục giải nén sạch (`%TEMP%/MuaVang-PortTrip-CleanVerify-r3`): `SMOKE_ALIVE=True`, `RESPONDING=True`, `TITLE=MuaVang`.
- **ZIP cũ được giữ nguyên 100%:**
  - `r2`: `62d093791887c2c775cf661fd5c4d2ecf80c7c3dc06966a3bf8e9f938d5373c0`
  - `20261228`: `3e616472ab741fc158504c562caa3ae5c323cbeb7181a55cecaa95eee1111dbc`

## 1. File & hàm đã chỉnh sửa
- `Assets/_Project/Scripts/PortTrip/Core/PortTripModels.cs`: thêm enum `PaymentMode` (`UncertainPlay = 0` mặc định, `DemoDay30 = 1`, `DemoDay60 = 2`).
- `Assets/_Project/Scripts/PortTrip/Core/PortTripCalculator.cs`: thêm `ResolvePaymentRoll(int roll0To99)` (`0..69` → `OnTimeDay30`, `70..99` → `LateDay60`, mô hình học tập 70/30 tách biệt hoàn toàn khỏi RNG bản 12 tháng) và `ResolveScenarioForMode(...)`.
- `Assets/_Project/Scripts/PortTrip/Core/PortTripState.cs`: lưu `Mode`, `ScenarioLocked`; `RestartCurrentTrip()` giữ nguyên ngày đã rút; chỉ khi quay về chọn hợp đồng và ký lại mới rút mới.
- `Assets/_Project/Scripts/PortTrip/Core/PortTripLoc.cs`: bổ sung song ngữ ZH/VI cho thanh 3 chế độ (`自玩 · 回款未知` / `Tự chơi · chưa rõ ngày thu`, `演示 · 30天` / `Demo 30 ngày`, `演示 · 60天` / `Demo 60 ngày`), cam kết 30 ngày có rủi ro trễ 60 ngày, lãi giả định `105 / 95`, ghi chú giả định minh họa.
- `Assets/_Project/Scripts/PortTrip/Runtime/PortTripApp.cs`:
  - Sửa lỗi toast giữ ngôn ngữ cũ bằng `_toastKey` + `_toastArgs` và dịch lại ngay trong `SetLanguage(...)` cho cả `ZH→VI` và `VI→ZH`.
  - Dùng `System.Random _paymentRng` riêng chỉ rút 1 lần trong `StartTrip` khi ký Hợp đồng A ở chế độ `UncertainPlay` (B luôn thu Ngày 0, không rút).
  - Thêm debounce `OnSignButtonClicked` (`_lastSignFrame` + kiểm trạng thái màn hình) chống ký 2 lần khi bấm đúp/Enter đúp.
  - Không hé lộ ngày trả thực trên màn Start/HUD/Pause/History trước khi giao hàng tại Cảng; chỉ công bố tại màn Tổng kết (`[自玩·第30天]` / `[Tự chơi · Ngày 30]` hoặc `60`).
- `HUONG-DAN-PORT-TRIP.txt`: cập nhật hướng dẫn VI/ZH nêu rõ 3 chế độ, ví dụ cách chơi và cách thoát an toàn `MuaVang.exe`.

## 2. Kết quả kiểm thử
- **`Run7_r3` (`Artifacts/PortTripQA/Run7_r3`, lịch sử cô lập `qa_history.json`):**
  - **`QA_SUMMARY: passed=80, failed=0, avgFps=139.4`**, `OWNER_HISTORY_EXISTS=False`.
  - Đủ 62 ca cũ (toán biên, tì tường `2.5s` giữ `= 1`, tách `7.32m` va lại `= 2`, lái liên tục 3 trạm không teleport `28.3s`) + 18 ca mới (`Roll 0/69/70/99`, `Demo30/60Fixed`, không đổi/lộ khi tạm dừng/đổi ngôn ngữ/mở lịch sử, `Restart` giữ nguyên ngày, `DoubleSignIgnored`, toast đổi trực tiếp `ZH→VI` và `VI→ZH` không sót chữ cũ, `ResolvedD60Score95`).
  - **20 ảnh PNG thật** trong `Artifacts/PortTripQA/Run7_r3/` (gồm cả `01_start_auto_zh`, `02_start_auto_vi`, `09_driving_port_vi_toast_updated`, `09b_toast_back_to_zh`, `18_summary_auto_d60_zh`, `19_summary_auto_d60_vi`).
- **`AutoPlayVerify_r3` (`Artifacts/PortTripQA/AutoPlayVerify_r3`, harness tạm tách biệt `MuaVangAutoPlayQA.exe`, đã tự gỡ sau test):**
  - Tự chơi Hợp đồng A bằng nút `BtnSignA` → không lộ ngày trên HUD → lái liên tục 3 trạm không teleport (`28.3s`, `0` va chạm) → lưu **ID thật tự nhiên `MV-20261228-MXY5`** (`OnTimeDay30`, lãi `105`) vào `autoplay_history.json` → bấm `BtnSumAgain` giữ nguyên `OnTimeDay30` & `UncertainPlay` → thoát bằng `BtnConfirmYes`: **`PID=18656`, `SELF_EXITED=True`, `EXIT_CODE=0`, `34.86s`**.
  - Ảnh thật: `01_natural_auto_a_summary_zh_1280x720.png`, `02_natural_auto_a_summary_vi_1280x720.png`.
  - Ghi chú trung thực: trong helper `TapKey` của `AutoPlayQA`, việc gọi `InputSystem.Update()` và xóa phím sau 1 coroutine yield khiến `Esc` bị reset trước khung `Update()` kế tiếp nên check `InputSystem.EscOpenedPauseOnce` báo fail kỹ thuật trong harness (khi gọi `BtnPauseExit` lúc Pause chưa mở thì UI đúng không mở được qua tương tác chuột thật); còn `ExitVerify_r2` trước đó đã xác minh đầy đủ `Start` (`PID=15560`) và `Pause` (`PID=30232`) thoát sạch `EXIT_CODE=0`.

## 3. Hạn chế còn lại
- Chưa thử trực tiếp bằng tay trên bàn phím vật lý, màn hình cảm ứng Windows đa điểm vật lý và máy Windows sạch thứ hai.
- WDAC (`WDAC_UMCI=2;WDAC_CI=2`) vẫn chặn chạy trực tiếp `.exe` `.NET` tự build (`PortTripTests.exe`), toàn bộ test Core chạy ổn định trong signed Unity Mono QA Player.
