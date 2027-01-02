# Hướng dẫn chơi ngắn & chính xác cho 2 bản (chỉ đọc từ tài liệu đi kèm)

## 1. Bản 12 tháng — `MuaVang-Win64-Mono-v2.3.0-cp2-b286e53.zip`
Nguồn: `HUONG-DAN.txt` đi kèm trong gói (trùng khớp tệp gốc trong repo) và ảnh menu `Artifacts/CompareLaunch/01_v230_cp2_b286e53_menu.png`.

- **Bắt đầu ở menu**:
  - Giải nén toàn bộ ZIP ra thư mục có quyền ghi (không chạy trực tiếp trong ZIP), mở `MuaVang.exe`.
  - Chọn ngôn ngữ ở góc trên phải (`VI / EN / ZH`).
  - Nhập **MSSV** (`1–20` chữ/số Latin không dấu, giữ số `0` đầu) và **Seed** (`1–16` chữ/số) do giảng viên giao. (Trên menu có nút `Chơi thử` / `Ván nộp` và nút `BẮT ĐẦU MÙA VỤ`.)
- **Mục tiêu & vòng chơi** (5–10 phút, theo lượt 12 tháng):
  - Mỗi tháng điều chỉnh: số container (chuẩn `4`, mở xưởng lên `6`, tối đa `5/7` nhưng quá tải giảm độ tươi/tăng rủi ro Vàng O/trừ PHC), tỷ lệ liên kết nông dân vs mua tự do, đường bộ vs đường biển, thời điểm kiểm nghiệm (tại vườn vs sau đóng cont), thanh toán (trả ngay `98%` vs ký gửi `103%`, còn `96%` nếu uy tín `<60`, bắt buộc ký gửi nếu `<40`), và đầu tư dài hạn (Kho cấp đông `2,4 tỷ` hạn T10, Mở rộng xưởng `1,0 tỷ` hạn T11).
  - **Thắng**: hoàn tất 12 tháng và lợi nhuận tích lũy `>= 4,0 tỷ` (Hạng B `>= 4`, A `>= 5`, S `>= 6` và `PHC >= 80`).
  - **Thua (Hạng F)**: nợ đỉnh bước chi `> 4,0 tỷ` hoặc `PHC < 20` (kể cả tháng 12).
  - Cuối ván nhấn **SAO CHÉP MÃ** để nộp mã replay kèm ảnh chụp kết quả và 1 câu trả lời ngắn.
- **Điều khiển**: Tài liệu đi kèm **chỉ** nêu thao tác chuột/giao diện (và `Ctrl+C`/`Cmd+C` để sao chép mã replay).
- **Cách thoát**: **Không có** hướng dẫn thoát game trong `HUONG-DAN.txt`. Trên ảnh menu cũng không thấy nút Thoát riêng; khi kiểm thử mở/đóng ở tác vụ trước, `WM_CLOSE` đóng sạch (`EXIT_CODE=0`).
- **Phần chưa xác minh trong `HUONG-DAN.txt` của CP2**:
  - Chưa liệt kê phím tắt điều khiển trong ván (nếu có), phím `Esc`/`Alt+F4` khi đang chơi hoặc ở màn Tổng kết.
  - Chưa ghi rõ nút thoát trên màn hình (chỉ xác minh menu không có nút Thoát).
  - Chưa giải thích chi tiết khác biệt thao tác/điểm giữa `Chơi thử` và `Ván nộp` (mới chỉ ghi trong dòng gợi ý nhỏ trên ảnh menu).

---

## 2. Bản lái xe vùng lớn — `MuaVang-PortTrip-Win64-Mono-20261228-r6.zip`
Nguồn: `HUONG-DAN-PORT-TRIP.txt` đi kèm trong gói (song ngữ VI/ZH) và ảnh menu `Artifacts/CompareLaunch/02_porttrip_r6_menu.png`.

- **Bắt đầu ở menu**:
  - Giải nén toàn bộ ZIP rồi nhấp đúp `MuaVang.exe` (mở mặc định cửa sổ có viền 16:9, ngoại tuyến 100%).
  - Mặc định Tiếng Trung giản thể (`中文`); bấm `VI` ở góc trên phải để đổi sang Tiếng Việt ngay lập tức.
  - Xem trước **nhu cầu ngẫu nhiên 3×3** của 2 khách (A: Cảng biển, B: Cửa khẩu đường bộ) rồi chọn nguồn hàng để xuất phát (`Vườn Tây · Tiêu chuẩn 820` hoặc `Vườn Đông · Hàng tuyển 850`).
- **Mục tiêu & vòng chơi** (đơn vị: triệu VND, phí đóng gói & vận chuyển chung **`50`** tính 1 lần, miễn phí kiểm dịch):
  - Lái xe qua bản đồ vùng `440×280m` (6 khu, sông & 3 cầu): **HQ → Vườn đã chọn → Đóng gói & Kiểm tra → Đích khách đã ký (Cảng A hoặc Cửa khẩu B)**.
  - **Dừng hẳn trong ô** (`Space` phanh) để tự mở hộp thoại giao dịch (lướt nhanh không tự mở; đóng mà vẫn đứng trong ô thì bấm `E` hoặc nút `Mở giao dịch`). Nếu cả 2 khách không nhận hạng đang chọn, nút Mua bị khóa và có nút **Đổi sang vườn kia** (`0` phí).
  - Tại Đóng gói được **đàm phán tối đa 1 lần (không ép buộc)** trước khi ký:
    - Khách A: gốc `980/1015`, trả ngày `30` (`−10` phí vốn) hoặc `60` (`−20`); hoặc thương lượng **`−15` thu ngay Ngày 0** (`0` phí vốn).
    - Khách B: gốc `970/995`, trả ngay Ngày 0, hạn `45s`; hoặc thương lượng **giao sớm `22s`** (`+4` nếu đúng hạn; trễ mất `+4` và phạt `−5` đúng 1 lần).
  - **Hạn giao chỉ bắt đầu tính sau khi ký khách A/B.**
  - Hai nút chơi lại riêng: `Chơi lại thị trường này` (giữ nguyên nhu cầu 2 khách & ngày trả ẩn của A) và `Ván mới` (bốc lại 3×3 & ngày trả ẩn mới).
- **Phím điều khiển**:
  - `WASD` / mũi tên: lái xe · `Space`: phanh / bỏ qua cảnh bốc dỡ cảng · `E`: mở lại giao dịch khi đứng trong ô · `M`: bản đồ tổng thể (đóng băng đồng hồ) · `R`: thoát kẹt về đường · `Tab` / `Shift+Tab`: chuyển nút · `Enter`: xác nhận · `Esc`: đóng lớp / tạm dừng · `F11` (hoặc nút `Toàn màn / 全屏`): toàn màn hình ↔ cửa sổ · nút cảm ứng đa điểm góc dưới.
- **Cách thoát**:
  - Bấm `Thoát game` / `退出游戏` (hộp thoại xác nhận mặc định `Hủy` / `取消`) → bấm `Xác nhận` / `确认`, hoặc đóng trực tiếp bằng nút `X` cửa sổ (`WM_CLOSE` thoát sạch `EXIT_CODE=0`).
- **Phần chưa xác minh trực tiếp**: Thao tác tay trên bàn phím vật lý và màn hình cảm ứng đa điểm Windows vật lý (chỉ đọc hướng dẫn + đã kiểm chứng trước đó bằng mô phỏng).
