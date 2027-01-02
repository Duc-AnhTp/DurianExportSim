# Báo cáo hoàn thành Port Trip `r6` — Bản đồ lớn liên vùng & Giao thương

## 1. Thông tin gói nộp `r6`
- **Tệp ZIP**: `Releases/MuaVang-PortTrip-Win64-Mono-20261228-r6.zip`
- **Dung lượng**: `33,079,849 bytes` (`31.55 MB`, đạt `< 50 MB`)
- **SHA-256**: `9d2308e515182939ec24d37daad7277cd0c422817e51da513c35eae2d1f56668`
- **Số tệp**: `158` (`0` mục QA/DoNotShip)
- **Hướng dẫn kèm theo**: `HUONG-DAN-PORT-TRIP.txt` (chép từ `HUONG-DAN-PORT-TRIP-R6.txt`, song ngữ VI/ZH, không chứa tên/MSSV)
- **Bảo toàn dữ liệu**: Giữ nguyên toàn bộ ZIP cũ (`r1..r5-final` và 4 ZIP bản 12 tháng), game 12 tháng, Core cũ không liên quan, `ProjectSettings/ShaderGraphSettings.asset`, và lịch sử chủ (`OWNER_HISTORY_EXISTS=False`).

## 2. Quy mô bản đồ trước/sau (`r5` → `r6`)
| Chỉ số | `r5-final` | `r6` | Tỉ lệ |
|---|---|---|---|
| Diện tích chơi | `132m × 88m` (`11,616 m²`) | `440m × 280m` (`123,200 m²`) | **`10.6×`** |
| Số địa danh chính | `3` trạm + 1 đích | **`6`** khu (HQ, Vườn Tây, Vườn Đông, Đóng gói & Kiểm tra, Cảng A, Cửa khẩu B) | **`2×`** |
| Cự ly Cảng A ↔ Cửa khẩu B | (chỉ 1 đích) | **`320 m`** | Mới |
| Chiều dài 1 ván lái đủ trạm | `~302–326 m` | **`610 m`** (Tuyến A: `195+180+235m`; Tuyến B: `185+180+245m`) | **`~2.0×`** |
| Sông & cầu | Không | Sông lớn Đông-Tây + **3 cầu** (Cầu dây văng trung tâm neo đúng thành cầu) | Mới |
| Địa hình biên giới & vườn | Sân cảng | **8 đỉnh núi đá vôi vát cạnh + hầm xuyên núi sau Cửa khẩu B**, **42+ cây sầu riêng có trái**, hàng rào/nhà vườn/luống cây | Mới |

## 3. Lỗi gốc đã phát hiện & xử lý triệt để
1. **Lỗi kẹt xe vào biên cũ `r5` (`±64, ±42`)** (`PortTripTruckController.FixedUpdate`): Thay bằng thuộc tính `BoundsMinX/MaxX/MinZ/MaxZ` (mặc định giữ nguyên `r5`, `r6` gán từ `PortTripRoadGraph` = `[-216,+216]×[-136,+136]`). Đồng thời tắt tạm `Rigidbody.interpolation` trong `Teleport()` để không bị trượt hình ảnh.
2. **Lỗi deadlock `WaitForFixedUpdate()` khi `Time.timeScale == 0`** (`PortTripR6QaDriver.DriveAndStopAt`): Đổi sang `yield return null` khi dừng đúng ô tự mở hộp thoại.
3. **Lỗi `StartRegionTrip()` không ẩn `_summaryOverlay`**: Bổ sung ẩn toàn bộ overlay cũ khi bắt đầu lượt mới để `DriveA` chạy liền mạch từ HQ.
4. **Cảnh quan & UX từ review ảnh thật**:
   - Đổi tiêu đề `Mùa Vàng Xuyên Biên Giới · Từ vườn đến biên giới` / `黄金季跨境 · 从果园到口岸`, tách biệt rõ khối **Báo giá 2 khách (ngẫu nhiên độc lập)** khỏi **Bước 2: Chọn nguồn hàng** kèm nhãn khách nhận thực tế.
   - Đổi đỉnh núi từ khối lập phương/cầu thành **mesh nón vát cạnh low-poly + chỏm xanh**, thêm **cửa hầm tối xuyên núi** sau Cửa khẩu B, neo cáp cầu dây văng đúng thành cầu, thêm mái hiên/thùng sầu riêng/cây có trái sát ô mua ở cả hai vườn.
   - Xóa toast khi mở Bản đồ/Giao dịch/Start/Pause; sửa ký tự lỗi `\u26A0` → `[!]`, `−0` → `0`, bỏ tên enum `B_ExpressPlus4`, bỏ viết tắt `N0`/`ORCH1`/`Vốn+ĐG`; thêm nền kem cho nhãn bản đồ tổng thể và chú giải rõ ở 720p.

## 4. Kết quả kiểm thử (QA cô lập)
- **`R6_FinalQA` (Unity Mono QA Player, `136.7 FPS`)**: **`passed=27, failed=0`, `R6QA_RUN_EXIT=0`**.
  - Kiểm đủ ma trận kinh tế **`3×3` nhu cầu × `2` hạng × `2` khách × gốc/thương lượng × đúng/trễ**: A trả chậm `100/90` (Tiêu chuẩn) & `105/95` (Tuyển), A thu ngay `−15` = `95` / `100`; B gốc = `100` / `95`, B giao sớm `22s` (`+4` đúng hạn / mất `+4` & `−5` trễ) = `104/95` (Tiêu chuẩn) & `99/90` (Tuyển).
  - **Không có khách nhận hạng đã chọn**: Khóa nút Mua (`BuyStrictlyLocked=PASS`), nút **Đổi sang vườn kia** đổi GPS tức thì sang Vườn Đông (`0` phí).
  - **Dừng đúng ô tự mở giao dịch**: Lướt nhanh không tự mở, dừng hẳn tự mở, đóng hộp thoại không mở lặp mỗi khung, `E`/nút `Mở giao dịch` mở lại được.
  - **Hai nút chơi lại**: `Chơi lại thị trường này` giữ nguyên nhu cầu 2 khách và ngày trả ẩn của A; `Ván mới` quay lại độc lập.
  - **Lái thật liên tục 0 teleport — Tuyến B (`MV-20261228-28UV`)**: HQ → Vườn Tây (`13.6s`) → Đóng gói (`18.0s`, đồng hồ vẫn `0.0s` trước ký) → Cửa khẩu B (**`16.80s / 22s`** sau ký, dự phòng ~`24%`), lãi **`104`**.
  - **Lái thật liên tục 0 teleport — Tuyến A (`MV-20261228-TB77`)**: HQ → Vườn Đông (`12.9s`) → Đóng gói (`13.0s`) → Cảng biển A (**`16.20s / 45s`** sau ký, `0` va chạm), A thu ngay `−15`, lãi **`100`**.
  - **Bản đồ `M` đóng băng đồng hồ**, không rò rỉ tên/MSSV vào lịch sử JSON (`History.NoPiiSaved=PASS`).
- **Mở thử bản sạch `r6.zip` không cờ `-screen`**: `PID=33088`, cửa sổ có viền **`1298×767`** (client **`1280×720`**), đóng bằng `WM_CLOSE` thoát sạch **`EXIT_CODE=0`**, `OWNER_HISTORY_EXISTS=False`.

## 5. Ảnh bằng chứng chính
- Cửa sổ viền bản sạch (không cờ `-screen`): `Artifacts/PortTripQA/R6_FinalQA/clean_r6_bordered_window.png`
- Start VI/ZH (`1280×720`, `1366×768`, `1920×1080`): `01_r6_start_zh_1280x720.png`, `02_r6_start_vi_1280x720.png`, `12b_r6_start_vi_1366x768.png`, `13_r6_start_vi_1920x1080.png`
- Khóa mua khi 0 khách nhận: `02b_r6_nobuyer_locked_vi_1280x720.png`
- Spawn hướng Tây, Bản đồ tổng thể `M`, Vườn Tây, Vườn Đông, Cầu dây văng, Cảng A, Cửa khẩu B (núi vát + hầm): `03..09_*.png`
- Đóng gói & thương lượng B giao sớm: `10_r6_pack_neg_b_express_vi_1280x720.png`
- Tổng kết thật B giao sớm (`104`, `MV-20261228-28UV`) & A thu ngay (`100`, `MV-20261228-TB77`): `11_r6_summary_b_express_vi_1280x720.png`, `12_r6_summary_a_cashnow_zh_1280x720.png`

## 6. Giới hạn chưa kiểm thử trực tiếp
- Chưa thử trực tiếp trên bàn phím vật lý, màn hình cảm ứng đa điểm Windows vật lý, và máy tính Windows sạch thứ hai.
- Chưa thêm ngôn ngữ `EN` riêng trong `PortTrip` (giữ chuẩn song ngữ `ZH`/`VI` như `r5`).
