# Báo cáo hoàn thành Port Trip `r5-final`

## 1. Thông tin gói nộp cuối
- **Tệp ZIP**: `Releases/MuaVang-PortTrip-Win64-Mono-20261228-r5-final.zip`
- **Dung lượng**: `33,042,132 bytes` (`31.51 MB`, đạt `< 50 MB`)
- **SHA-256**: `4252afc9f84dc5e98488759bfe36c28b78b50eb9ef7bc21e61dd597fd073dce7`
- **Số tệp**: `158` (`0` mục QA/DoNotShip)
- **Kiểm tra logo**: `school_logo` đóng gói trong `sharedassets0.assets` (`True`), không nằm trong `resources.assets` (`False`).
- **Hướng dẫn**: `HUONG-DAN-PORT-TRIP.txt` cập nhật `r5`, không chứa tên sinh viên hay MSSV (`GUIDE_NO_PII=True`).
- **Các ZIP cũ**: Giữ nguyên toàn bộ (`r1..r4-final` và 4 ZIP bản 12 tháng).
- **Lịch sử chủ máy**: `OWNER_HISTORY_EXISTS=False` (QA cô lập hoàn toàn).

## 2. Thay đổi chính của `r5-final`
1. **Đồ họa 3D cảng & khoảnh khắc giao hàng**:
   - Đèn nắng dịu hơn để nền bê tông không bị cháy sáng: `sun.intensity`: `1.02f` → `0.94f`; `ambientSkyColor`: `(0.76, 0.90, 0.98)` → `(0.70, 0.85, 0.94)`; `shadowStrength`: `0.65f` → `0.68f`; mặt biển mở rộng từ `60×60` lên `160×160`, giảm vệt bọt lặp (`0.42f` → `0.14f`), sương mù chân trời `120–240m`.
   - 2 giàn cẩu động `WorkingGantryCrane` (chân ray, giằng tam giác, cột chữ A + dây néo, cabin kính, 2 cáp nâng, bộ gắp và container đúng tỉ lệ là anh em dưới `CraneTrolley` `scale=(1,1,1)` — sửa dứt điểm lỗi thùng dẹt dài của bản đầu). Tạm dừng (`Time.timeScale=0`) đóng băng toàn bộ hoạt ảnh cẩu.
   - Tàu hàng bổ sung cửa kính buồng lái và 2 hàng cửa sổ cabin; các ô bãi container (`B1..B4`) chuyển sang nền xám bê tông dịu; container dưới đất thêm khung cửa, khe giữa và 4 thanh khóa bạc ở cả 2 đầu; xe chờ kiểm dịch có kính chắn gió & đèn; công nhân cảng (`>= 3`) có vành mũ bảo hộ, áo phản quang và tay vẫy theo tiến độ.
   - Cảnh chúc mừng giao hàng tại Cảng (~2.2s, camera lùi thấy trọn đỉnh 2 cẩu/tàu/xe/công nhân), khóa điểm và lưu lịch sử đúng 1 lần ngay khi chạm trạm, bỏ qua được bằng `Space`/`Enter`/click.
2. **Chế độ tùy chọn Chuyến gấp (`45s`, phím `G`) & 2 làn kiểm dịch**:
   - Giữ nguyên mặc định `Thường 90s` và 3 chế độ thu tiền A/B (`Tự chơi · chưa rõ ngày thu` 70/30 mặc định, `Demo 30 ngày`, `Demo 60 ngày`).
   - Có gợi ý trước khi ký ở chế độ Gấp rằng lãi trên thẻ chưa gồm phí ưu tiên kiểm dịch tùy chọn `2 triệu`.
   - Đến Kiểm dịch ở Chuyến gấp: mở hộp thoại đóng băng đồng hồ `[1]` Làn thường (miễn phí, `+12s`) vs `[2]` Làn ưu tiên (`+0s`, `−2 triệu` trừ 1 lần ở Ngày 0); đơn vị `5 triệu` ghi rõ. `Esc` mở Tạm dừng và đóng Tạm dừng quay lại đúng hộp thoại chọn làn.
   - Sửa bảng Tổng kết: rút gọn thanh xanh trái/phải tách biệt `auto-size` (hết chồng chữ cả VI/ZH), bổ sung dòng phí ưu tiên kiểm dịch, sinh phần giải thích đảo thứ tự và ghi chú hạch toán N0 động theo đúng phí và phạt thực tế (VD ưu tiên đúng giờ `A 103 > B 98` và `B 98 > A 93`, tiền mặt N0 `A −902 / B +98`).
   - Chơi lại giữ nguyên ngày thanh toán đã rút và loại chuyến, đặt lại làn/phí. Tương thích ngược JSON lịch sử `r4`.
3. **Cửa sổ mặc định, `F11`, bàn phím không chuột & an toàn focus**:
   - `PortTripWindowManager` mở mặc định cửa sổ có viền 16:9 gọn trong màn hình (kể cả `1366×768` DPI 125%). Nhấn `F11` hoặc nút `Toàn màn / 全屏` để chuyển đổi.
   - Điều hướng bàn phím `Tab`/`Shift+Tab` có khung xanh rõ, `Enter` xác nhận, `G` bật/tắt Gấp, `1/2` chọn làn, `Esc` đóng lớp trên cùng/tạm dừng, `R` thoát kẹt, `Space` phanh/bỏ qua cảnh bốc dỡ.
   - Hộp thoại xác nhận luôn mặc định `Hủy`, và khi hủy (`Esc`/`Hủy`) sẽ **trả tiêu điểm về đúng nút đã mở** (`Exit` ở Start, Pause và Summary) để luồng `Enter → Esc → Enter → Tab → Enter` hoạt động chính xác.
   - Mất tiêu điểm khi đang lái xe tự động tạm dừng an toàn và xóa toàn bộ phím/cảm ứng đang giữ.
4. **Cập nhật tên tiếng Việt đúng yêu cầu chủ game**:
   - Ngôn ngữ `VI` hiển thị **`Nguyễn Trần Kim Ngân`**, ngôn ngữ `ZH` giữ **`阮陈金银`**, MSSV **`24249004`**, logo gốc BJTU SEM hiển thị đúng 1 lần ở màn Chọn hợp đồng và 1 lần ở Tổng kết; không ghi tên/MSSV vào HUD khi lái hay lịch sử JSON.

## 3. Kết quả kiểm thử & tái lập
- **`Run10_r5_final` (Unity Mono QA cô lập, `138.0 FPS`)**: **`passed=157, failed=0`**, `EXIT=0`.
  - Đối chiếu sát hạn Gấp: `33.0 + 12.0 = 45.0s` không phạt (`105/95/100`), `33.01 + 12.0 = 45.01s` trễ (`100/90/95`), Ưu tiên đúng giờ `103/93/98`, trễ `98/88/93`, tiền mặt N0 A trễ `−907` / B trễ `+93`.
  - Kiểm chứng tương thích ngược bằng **bản sao riêng** của `Artifacts/PortTripQA/Run8_r4/qa_history.json` (`MV-20261228-YAWK` B `100`, `MV-20261228-TGLD` A `105`), lưu thêm bản ghi Rush mới đủ 3 bản ghi không mất dữ liệu (tệp gốc giữ nguyên). *(Lưu ý: lỗi `Unit.LegacyR4JsonLoads` ban đầu ở `Run9` là do fixture test dùng PascalCase thay vì camelCase của codec, không phải lỗi sản phẩm.)*
  - Kiểm tra cả hai tên theo ngôn ngữ trên Start & Summary và đảm bảo 0 rò rỉ trong HUD/JSON.
  - Kiểm tra cẩu chuyển động khi chạy và đóng băng khi Pause; `OnApplicationFocus(false)` tự động Pause và xóa touch; lái liên tục 0 dịch chuyển đạt cả 3 trạm (`28.3s`, `0` va chạm).
- **`KeyVerify_r5` (cô lập, không chuột, đã gỡ driver tạm)**: **`passed=48, failed=0`, `PID=22176 EXIT=0`**.
  - Kiểm phím `G`, `Tab`/`Shift+Tab`, `F11` (`fs0=False fs1=True fs2=False`), `Enter`, `Esc` Pause/Resume trên màn chọn làn, `1`/`2`, `Space`, trả focus về `Exit` ở Start/Pause/Summary và `Enter → Esc → Enter → Tab → Enter` tự thoát `0`.
  - 2 lượt Gấp liên tục **0 dịch chuyển** cùng lộ trình:
    - Ưu tiên `[2]`: `MV-20261228-6JY9`, `28.39s`, phí `2`, điểm `103`, `cashAtDelivery=-902`.
    - Thường `[1]`: `MV-20261228-CMKQ`, `40.39s` (`+12.00s`), phí `0`, điểm `105`, `cashAtDelivery=-900`.
- **Mở thử bản sạch `r5-final.zip` không truyền cờ `-screen`**:
  - Giải nén `Artifacts/PortTripQA/Run10_r5_final/extracted/MuaVang/MuaVang.exe`, `PID=22800`, cửa sổ có viền `1298×767` (client `1280×720`, `POS=(311,156)`).
  - Gửi `WM_CLOSE` (`CloseMainWindow`) → thoát sạch `EXITED=True`, `EXIT_CODE=0`.

## 4. Ảnh bằng chứng chính
- Cửa sổ viền bản sạch (không cờ `-screen`): `Artifacts/PortTripQA/Run10_r5_final/clean_r5_final_bordered_window.png`
- Start VI/ZH (`720p` & `1080p`): `Artifacts/PortTripQA/Run10_r5_final/02_start_auto_vi_1280x720.png`, `01_start_auto_zh_1280x720.png`, `14b_start_auto_vi_1920x1080.png`
- Summary VI (`720p`): `Artifacts/PortTripQA/Run10_r5_final/12_summary_a30_vi_1280x720.png`
- Toàn cảnh giao hàng 3D (`10b`) & kiểm dịch (`08`): `Artifacts/PortTripQA/Run9_r5/10b_delivery_panorama_zh_1280x720.png`, `08_quarantine_sealed_zh_1280x720.png`
- Hộp thoại chọn làn Gấp (`20b`) & Tổng kết ưu tiên (`21a`/`21b`): `Artifacts/PortTripQA/Run9_r5/20b_rush_qchoice_vi_1280x720.png`, `21a_rush_summary_priority_zh_1280x720.png`, `21b_rush_summary_priority_vi_1280x720.png`
- 2 lượt Gấp thật không dịch chuyển (`KeyVerify_r5`): `Artifacts/PortTripQA/KeyVerify_r5/01b_keyqa_rush_priority_summary_vi.png`, `02b_keyqa_rush_regular_summary_vi.png`

## 5. Giới hạn phần cứng chưa kiểm thử trực tiếp
- Chưa thử bấm tay trên bàn phím vật lý, màn hình cảm ứng đa điểm Windows vật lý, và máy tính Windows sạch thứ hai (toàn bộ kiểm thử phím/cảm ứng dùng mô phỏng Input System / TouchState trên máy phát triển hiện tại).
