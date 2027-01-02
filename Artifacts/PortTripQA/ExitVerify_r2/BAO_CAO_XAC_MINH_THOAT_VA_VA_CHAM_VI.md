# Báo cáo xác minh thoát UI, sửa va chạm tì tường & cô lập lịch sử QA (`r2`)

- **Commit mới (riêng biệt, local):** `b6b5983` (`fix(port-trip): prevent repeated wall-rub collisions and isolate QA history`) — giữ nguyên `fcd7e4b`, `0a36ef6`, `ProjectSettings/ShaderGraphSettings.asset`, bản 12 tháng và toàn bộ ZIP cũ.
- **ZIP sạch mới (`r2`):**
  - Đường dẫn: `D:/User/HUCE/HK1_2627/Orca/Workspaces/DurianExportSim/UX-Illustrated-Yard/Releases/MuaVang-PortTrip-Win64-Mono-20261228-r2.zip`
  - Dung lượng: `31.43 MB`
  - SHA-256: `62d093791887c2c775cf661fd5c4d2ecf80c7c3dc06966a3bf8e9f938d5373c0`
  - Kiểm tra sạch: `CLEAN_HAS_QA_DRIVER=False`, `CLEAN_HAS_EXIT_QA_DRIVER=False`, không có `*_DoNotShip`.
  - Smoke launch từ thư mục giải nén sạch (`%TEMP%/MuaVang-PortTrip-CleanVerify-r2`): `SMOKE_ALIVE=True`, `RESPONDING=True`, `TITLE=MuaVang`.
- **ZIP cũ (`fcd7e4b`) được giữ nguyên 100%:**
  - `Releases/MuaVang-PortTrip-Win64-Mono-20261228.zip` — SHA-256: `3e616472ab741fc158504c562caa3ae5c323cbeb7181a55cecaa95eee1111dbc` (khớp tuyệt đối).

## 1. Xác minh nút Thoát `.exe` qua chính uGUI `Button.onClick` (`ExitVerify_r2`, không dùng `CloseMainWindow`, không gọi `Application.Quit()` trong test)
- **Thư mục bằng chứng & ảnh:** `D:/User/HUCE/HK1_2627/Orca/Workspaces/DurianExportSim/UX-Illustrated-Yard/Artifacts/PortTripQA/ExitVerify_r2` (ảnh đối chiếu trước đó `ExitVerify_fcd7e4b`: `02_start_exit_confirm_vi.png`, `03_reopened_history_vi.png`, `04_pause_exit_confirm_zh.png`).
- **Start → Thoát → Hủy → Thoát → Xác nhận:**
  - `PID=15560`, `SELF_EXITED=True`, `EXIT_CODE=0`, `ELAPSED=6.65s`.
  - (Trên `fcd7e4b` trước đó: `PID=28336`, `SELF_EXITED=True`, `EXIT_CODE=0`, `ELAPSED=6.8s`.)
- **Mở lại exe kiểm lịch sử + Giữ phím mô phỏng + Pause → Thoát → Hủy → Thoát → Xác nhận:**
  - `PID=30232`, `SELF_EXITED=True`, `EXIT_CODE=0`, `ELAPSED=8.19s`, `SUMMARY_BEFORE_QUIT_CLICK: passed=21, failed=0`.
  - (Trên `fcd7e4b` trước đó: `PID=14464`, `SELF_EXITED=True`, `EXIT_CODE=0`, `ELAPSED=8.47s`.)
  - Lịch sử từ phiên trước mở lại đọc đúng: `PASS: Reopen.HistoryLoadedFromPrevRun(MV-20261228-842L)` (dữ liệu test cô lập dưới `productName = "MuaVangExitQA"`).
  - Mô phỏng bàn phím Input System (`W` 1.2s rồi `W+D` 0.9s với `BackgroundBehavior.IgnoreFocus` chỉ trong harness): `forwardDist=7.20m`, `turnYawDelta=96.6deg`, kết thúc tại `(-39.41, 0.00, -32.04)`.
  - Hộp thoại `BtnConfirmCancel` mặc định khi xác nhận thoát; sau Hủy từ Pause giữ nguyên `Time.timeScale == 0`, đồng hồ và vị trí xe đứng yên.

## 2. Sửa lỗi va chạm tính lặp khi giữ ga tì rào & kiểm thử `Run6_r2` (driver tách riêng hoàn toàn)
- **Nguyên nhân lỗi ở `fcd7e4b`:** Phản hồi nảy `2.8 m/s` cộng với giữ `W` khiến xe bật vào rào lặp lại sau cooldown `1.2s` → `afterHit=1 afterHold=2`.
- **Cách sửa (`b6b5983`):** Theo dõi tiếp xúc rào theo tên (`_inWallContact` / `_activeWallName` trong `PortTripState.cs` + `OnCollisionEnter`/`OnCollisionStay`/`OnWallSeparated` trong `PortTripTruckController.cs`). Khi giữ ga tì liên tục vào cùng 1 rào, giảm tốc nảy về `1.4 m/s` ở cú chạm đầu và không bao giờ tính lặp cho tới khi xe **tách rào thực sự** (`> 2.0m` và `> 0.45s` không chạm).
- **Kết quả `Run6_r2` (`Artifacts/PortTripQA/Run6_r2/qa_report.txt`):**
  - **`QA_SUMMARY: passed=62, failed=0, avgFps=139.2`**
  - `METRIC: CollisionCount before=0 afterHit=1 afterHold2.5s=1 sepDist=7.32m endZ=-39.65 afterReHit=2`
  - `PASS: Physics.WallCollisionFirstHitIs1`
  - `PASS: Physics.HoldAgainstSameWall2.5sStays1`
  - `PASS: Physics.SeparateAndReHitCounts2`
  - `PASS: Physics.NoExtraMoneyPenalty`
  - `METRIC: ContinuousNoTeleportDrive elapsed=28.3s collisions=0 wpReached=10/11 ok=True`

## 3. Cô lập & làm sạch lịch sử QA
- Kiểm tra read-only `C:/Users/ducan/AppData/LocalLow/DefaultCompany/MuaVang/PortTripHistory.json`: chứa đúng **5 bản ghi QA** (`MV-20261228-HTR5`, `0CNA`, `BYL0`, `8EH8`, `4LTU`), `0` bản ghi của chủ.
- Đã backup toàn bộ sang `Artifacts/PortTripQA/HistoryBackup_20261228.json` trước khi xóa 5 bản ghi QA đó.
- `PortTripQaDriver` từ bản `r2` ghi hoàn toàn sang `Artifacts/PortTripQA/Run6_r2/qa_history.json` qua `PortTripHistoryService.CustomPathOverride`.
- Sau toàn bộ QA `r2`: `OWNER_HISTORY_EXISTS_AFTER_R2=False`.

## 4. Phân biệt phần mô phỏng vs thao tác thật
- Tất cả kiểm thử nút Thoát/Hủy/Xác nhận gọi trực tiếp `Button.onClick.Invoke()` trong tiến trình Windows x64 thật (không `CloseMainWindow`, không gọi `Application.Quit()` từ harness).
- Kiểm thử phím lái dùng sự kiện mô phỏng `InputSystem.QueueStateEvent` trong Unity Input System (`IgnoreFocus` chỉ trong QA harness để không mất focus nền); kiểm lái liên tục 3 trạm dùng `TouchState`.
- **Chưa kiểm trực tiếp** bằng tay trên bàn phím vật lý, màn hình cảm ứng Windows đa điểm vật lý và máy Windows sạch thứ hai.
