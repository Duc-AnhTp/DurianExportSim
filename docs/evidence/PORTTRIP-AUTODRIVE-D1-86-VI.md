# PortTrip AutoDrive kết nối D1 chính thức

Ngày 29/12/2026 · r7-cloud-v8 · Cloudflare Worker 224043c4-90a1-44be-8904-0e80f9ff1b2d.

[Chơi trực tiếp](https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/game/) · [Cổng ERP](https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/) · [Sổ chuyến thử](https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/api/ledger?q=R7-20261228-EVLS)

## Kết nối

WebGL trên tên miền chính dùng PortTripR7CloudService và API cùng tên miền. Bản thử porttrip-autodrive-preview vẫn lưu cục bộ. Không nhập dữ liệu từ bản thử. Khi mở trang chính, kiểm tra nhãn Cloud SQL Online. Khi nhận kết quả, kiểm tra Synced to Cloud và tìm mã phiên ở cổng ERP.

Đã chạy cloud/migrations/001_add_used_auto_drive.sql một lần trên D1 chính. Đối chiếu 10 dòng trước và sau theo từng cột gốc đều khớp. Cột used_auto_drive mới mặc định bằng 0 cho bản cũ. Máy chủ vẫn nhận yêu cầu v7 thiếu cờ này theo hạn 95/76 giây. Bản AutoDrive có cờ true hoặc false, áp dụng 150/120 giây. Không tính lại lịch sử.

## Chuyến thật trên Chrome

Demo86 · R7-20261228-EVLS · Cảng A · DDP · L/C 30 ngày · ×1 · 136,608/150 giây. API trả 201. Đã so sánh các dòng quyết toán trên game với kết quả tính lại của Worker, đúng bản ghi trong D1 và sổ ERP.

| Khoản mục | USD |
|---|---:|
| Doanh thu | 420.000 |
| Thu mua và đóng gói | 300.000 |
| Kho lạnh và vận tải | 20.000 |
| C/O | 4.000 |
| Thuế nhập khẩu | 0 |
| Xử lý biến cố | 5.500 |
| Lãi vay và phí L/C | 4.000 |
| Phạt trễ | 0 |
| Lãi ròng | 86.500 |

Bản ghi có nhãn Assist và xếp loại S. Ảnh quyết toán trước khi sửa hạng hiển thị #3 theo từng chuyến. Đã sửa leaderboardPosition trong cloud/worker/src/index.ts để cả phản hồi ghi mới, phản hồi trùng và cổng ERP đều tính theo lãi cao nhất của từng biệt danh. Gửi lại mã chống trùng của chính chuyến này nhận HTTP 200, duplicate=true, hạng 2 khớp cổng ERP, chỉ một dòng Demo86 trong tổng 11 phiên. Không xóa phiên nào.

## Kiểm thử và giới hạn

- Kiểm tra kiểu TypeScript và 8/8 bài tính kinh tế đạt. Đã kiểm tra D1 cục bộ cho hai phiên bản, sai số tiền, giá không hợp lệ, tên sai, gửi lặp và hạng của nhiều chuyến chung biệt danh.
- Lần tải đầu khi chuyển phiên bản gặp lỗi 404 tệp loader. Khi phát hành ổn định, cả 7 đường dẫn kiểm tra đều trả đúng v8. Bốn tệp game khớp bản dựng. Chrome tải trực tiếp, nhúng và tải lại thành công. Gói Windows tải từ máy chủ khớp SHA-256 d945e3d27e85e56dd10023167cb86ee76d31b8fcdd0f71a150dad9ed63735673. Chưa chạy Windows ghi lên D1 chính trong lần này.
- Khi thử ×2 với Chrome dùng kết xuất phần mềm, xe từng chạy vòng gần vườn A. Đã dừng lượt này trước khi giao. Lượt ×1 hoàn tất và đồng bộ. Chưa xác định nguyên nhân, chưa thử trên điện thoại thật.
