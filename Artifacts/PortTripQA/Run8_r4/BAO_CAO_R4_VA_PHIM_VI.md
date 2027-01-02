# Báo cáo hoàn thành `r4` (Logo + Nhận diện SV + Bằng chứng phím `r3`)

- **Commit mới (local, trên nền `cd2ecbc`):** ghi rõ trong `worker_done` (không push; giữ nguyên `cd2ecbc`, `b6b5983`, `fcd7e4b`, `0a36ef6`, `ProjectSettings/ShaderGraphSettings.asset`, game 12 tháng và toàn bộ ZIP cũ).
- **ZIP sạch mới (`r4`, `< 50 MB`):**
  - Đường dẫn: `D:/User/HUCE/HK1_2627/Orca/Workspaces/DurianExportSim/UX-Illustrated-Yard/Releases/MuaVang-PortTrip-Win64-Mono-20261228-r4.zip`
  - Dung lượng: `33,030,387` bytes (`31.50 MB`)
  - SHA-256: `2af8f1f54189a4dd51fc04325b5bbf4431fb3694b0d926a996a057dc0d498bbe`
  - Kiểm tra sạch DLL: `CLEAN_HAS_QA_DRIVER=False`, `CLEAN_HAS_EXIT_QA_DRIVER=False`, `CLEAN_HAS_KEY_QA_DRIVER=False`, `CLEAN_HAS_AUTOPLAY_QA_DRIVER=False`, `0` `*_DoNotShip`.
  - Smoke launch từ thư mục giải nén sạch (`%TEMP%/MuaVang-PortTrip-CleanVerify-r4`): `SMOKE_ALIVE=True`, `RESPONDING=True`, `TITLE=MuaVang`, `OWNER_HISTORY_EXISTS_AFTER_R4=False`.
- **Các ZIP cũ giữ nguyên 100%:**
  - `r3`: `ea0bd77f01cc4a4427c6dcbf56589eb78bb1dc5e15ba3045f37b98e94ae8b18c`
  - `r2`: `62d093791887c2c775cf661fd5c4d2ecf80c7c3dc06966a3bf8e9f938d5373c0`
  - `20261228`: `3e616472ab741fc158504c562caa3ae5c323cbeb7181a55cecaa95eee1111dbc`

## 1. Bằng chứng logo gốc & nhận diện sinh viên (`r4`)
- **Logo gốc byte-for-byte:** `Assets/_Project/Art/PortTrip/school_logo.png` (`74,883` bytes, SHA-256 `67591718B4D72449A281DFE92DB5AFED6E0F6B941BAB394FDB974931735FCEFD`, khớp tuyệt đối tệp chủ gửi).
- **GUID & tái lập build từ commit:** `a8443760e7e2ee841983ef406ea6c530` được tham chiếu trực tiếp trong `Assets/_Project/Scenes/PortTrip.unity` (`SCENE_REFERENCES_GUID=True`). Nằm ngoài `Resources/` nên không lọt sang scene 12 tháng cũ.
- **Đối chiếu asset bên trong ZIP sạch `r4` sau giải nén:**
  - `level0`: `has_PortTrip=True`, `has_school_logo=False`
  - `sharedassets0.assets`: **`has_school_logo=True`**
  - `resources.assets`: **`has_school_logo=False`** (sạch!)
- **Hiển thị thực tế:**
  - **Màn Chọn hợp đồng (Start):** khối nhận diện nền trắng/ngà `#FCFCFA` viền xanh lam `#0A4F8A` ở góc trái trên cạnh tiêu đề (`92×92px` không méo/cắt, `preserveAspect=true`), **`学生：阮陈金银`** / **`学号：24249004`** (VI: **`Sinh viên: 阮陈金银`** / **`MSSV: 24249004`**).
  - **Màn Tổng kết (Summary):** dải nhận diện gọn ngay khoảng trống dưới dòng lãi cuối và trên dòng ghi chú hạch toán bảng trái (`56×56px` + **`学生：阮陈金银  |  学号：24249004`** / **`Sinh viên: 阮陈金银  |  MSSV: 24249004`**).
  - Không lặp chữ `学号`, không che bảng/đồ thị/nút, không cản raycast, không hiện trong HUD lái xe, không ghi tên/MSSV vào mã phiên hay `PortTripHistory.json` (`History.NoStudentPiiSaved` PASS).
- **Ảnh chụp bản sạch giải nén:** `Artifacts/PortTripQA/Run8_r4/clean_r4_extracted_launch.png` (`PrintWindow` thành công, lưu ý Windows DPI 125% khiến `GetClientRect` trả `1024×576` nên ảnh Win32 bị cắt cạnh phải/dưới so với frame đầy đủ `1280×720` trong `Run8_r4`).

## 2. Kết quả QA hồi quy `Run8_r4`
- **Thư mục log & ảnh:** `D:/User/HUCE/HK1_2627/Orca/Workspaces/DurianExportSim/UX-Illustrated-Yard/Artifacts/PortTripQA/Run8_r4`
- **`QA_SUMMARY: passed=91, failed=0, avgFps=138.7`**
- Xác nhận: `Start.LogoLoaded`, `Start.StudentNameOnceZH/VI`, `Start.StudentIdOnceZH/VI`, `Drive.NoIdentityInHud`, `Summary.StudentNameOnceZH/VI`, `Summary.StudentIdOnceZH/VI`, `History.NoStudentPiiSaved`, `OWNER_HISTORY_EXISTS=False`, giữ trọn 80 ca từ `r3` (gồm tì tường `2.5s = 1`, tách `7.32m` va lại `= 2`, lái liên tục 3 trạm không teleport `28.3s`, toast đổi ngay `ZH↔VI`, roll `0/69/70/99`, debounce ký 2 lần).
- Đã mở xem trực tiếp 8 ảnh PNG `720p`/`1080p` ZH & VI: `01`, `02`, `11`, `12`, `14`, `14b`, `16`, `16b` — glyph `阮陈金银` chuẩn giản thể, logo sắc nét nguyên vẹn, không đè chữ.

## 3. Bằng chứng kiểm phím riêng `KeyVerify_r3` (trên `cd2ecbc`, giữ nguyên vì không có lỗi sản phẩm)
- **Đường dẫn log & ảnh:** `D:/User/HUCE/HK1_2627/Orca/Workspaces/DurianExportSim/UX-Illustrated-Yard/Artifacts/PortTripQA/KeyVerify_r3/key_qa_r3.txt` (kèm `01_esc_pause_held_zh_1280x720.png`, `02_pause_exit_confirm_zh_1280x720.png`).
- **Harness cô lập:** `productName = "MuaVangKeyQA"`, chỉ bật `PORT_TRIP_KEY_QA`, không chạy chung driver khác, gửi `QueueStateEvent` sau `WaitForEndOfFrame` và chờ `Update` động xử lý (không gọi `InputSystem.Update()` thủ công).
- **Kết quả:** **`passed=23, failed=0`**, **`PID=36840`, `SELF_EXITED=True`, `EXIT_CODE=0`, `ELAPSED=7.7s`**:
  - `Start.DefaultFocusIsBtnSignA` + `Start.EnterWasPressedObserved` (`delta=1`) → `Start.EnterStartedTripOnFocusedBtnSignA` (`SIGN_CLICKS=1`, không ký đúp).
  - `Drive.EscWasPressedOnce` (`delta=1`) → `Drive.EscOpenedPauseWhileHeld` (`isPauseOpen=True, timeScale=0`).
  - `Pause.RemainsPausedAfterEscRelease` & `Pause.TimerFrozen`.
  - `Pause.SecondEscWasPressedOnce` (`delta=1`) → `Pause.SecondEscResumed` (`isPauseOpen=False, timeScale=1`).
  - `Drive.EscReopenedPause` → `UI.VisibleInteractable.BtnPauseExit` → `PauseExit.CancelIsDefault` (`BtnConfirmCancel`).
  - `Confirm.EscCanceledBackToPause` (`isConfirmOpen=False, isPauseOpen=True, timeScale=0`).
  - `Confirm.EnterWasPressedObserved` (`delta=1`) → `Confirm.EnterSubmittedCancelBackToPause`.
  - `UI.VisibleInteractable.BtnConfirmYes` → game tự thoát sạch `EXIT_CODE=0`.

## 4. Hạn chế còn lại
- Kiểm thử phím/cảm ứng vẫn là mô phỏng qua Input System (`QueueStateEvent`) và `TouchState` + `Button.onClick`; **chưa thử trực tiếp bằng tay trên bàn phím vật lý, màn hình cảm ứng Windows đa điểm vật lý và máy Windows sạch thứ hai**.
- WDAC (`WDAC_UMCI=2;WDAC_CI=2`) chặn binary `.NET` tự build (`PortTripTests.exe`); toàn bộ unit test Core chạy pass trong signed Unity Mono QA Player.
