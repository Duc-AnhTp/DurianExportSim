# Quy trình Rollback (`v2.3.0` → bản ổn định trước đó, ≤ 15 phút)

## 1. Lưu trữ bản ổn định
- Giữ nguyên gói nguồn/release `v2.2.1` (SHA-256 `64544CE80FE3F0159CBB476632EFB95D21B5F0C5343281CDAEE470FC27A55D8A`, commit `1595fa1b6be7182eca566f65b04088953a06890d`) tại kho lưu trữ tách biệt `releases/archive/v2.2.1/`.

## 2. Điều kiện kích hoạt Rollback
Kích hoạt ngay khi xuất hiện bất kỳ lỗi **P0/P1** nào sau phát hành:
- Crash Player trên Windows sạch hoặc kẹt tải WebGL trên Safari/Chrome Mac.
- Mất glyph VI/EN/ZH nghiêm trọng làm không đọc được số liệu/mã nộp.
- Sai `RulesetHash` hoặc giảng viên không replay được mã nộp hợp lệ.
- SmartScreen/Defender báo nhầm hàng loạt.

## 3. Các bước thực hiện (≤ 15 phút)
1. **Phút 0–3 (Cô lập):** Gỡ liên kết tải ZIP `v2.3.0` hoặc chuyển đường dẫn WebGL ổn định (`releases/stable/`) về bản trước đó; giữ lại thư mục `v2.3.0/` để điều tra.
2. **Phút 3–7 (Thông báo):** Đăng thông báo trên kênh lớp kèm: mã phiên bản bị thu hồi, hash bị ảnh hưởng, hành động tạm cho sinh viên (dùng bản ổn định trước hoặc tạm dừng nộp đến bản vá `v2.3.1`).
3. **Phút 7–15 (Bảo toàn dữ liệu chấm):** Tuyệt đối **không** sửa đè hash/version của các mã replay sinh viên đã nộp. Dùng `ReplayCodec.InspectVersion(code)` để phân tách rõ mã `v2.2.1` (`LEGACY_VERSION_V221`) với `v2.3.0`.
4. **Hậu kiểm:** Tái hiện lỗi → bổ sung spec & regression test đỏ → sửa tối thiểu → chạy lại đầy đủ `Tools/Tests` & `Tools/Sim` + review độc lập mới trước khi phát hành `v2.3.1`.
