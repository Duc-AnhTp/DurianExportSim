# PortTrip AutoDrive · Hạn giao và dữ liệu WebGL

Kiểm tra ngày 29/12/2026 trên bản thử AutoDrive. Mã thay đổi 0711476, c3f9d43 và kiểm thử e2dc2fa. Bản thử Cloudflare 3e559735-b6a9-4c4e-85a0-47f8a04ee688.

## Chọn hạn giao

Cả hai chuyến mẫu đều vượt mốc cũ 95 giây. Chọn 150 giây để người mới có hơn nửa phút dự phòng cho đèn đỏ, thao tác tại bãi và tìm đường. Đơn cao điểm vẫn rút ngắn 20%, từ 150 xuống 120 giây. Người chơi vẫn chịu chi phí khi giao muộn. AutoDrive ×2 tăng tốc mô phỏng, đồng hồ hợp đồng cũng chạy theo.

| Chuyến Unity | Thời gian mô phỏng | Dư so với 150 giây | Phạt | Lãi ròng |
|---|---:|---:|---:|---:|
| Cảng A, ×1 | 108,0 giây | 42,0 giây | 0 USD | 91.500 USD |
| Cửa khẩu B, ×2 | 113,3 giây | 36,7 giây | 0 USD | 31.925 USD |

Hai lượt chuẩn hoàn thành 10 chặng liên tục, không ghi nhận va chạm. Nếu chỉ thay hạn, hai lượt này còn 12 và 6,7 giây ở mốc 120. Chưa đo đủ mọi pha đèn hoặc mọi tình huống ngẫu nhiên ở chế độ cao điểm. Không dùng kết quả hai lượt để dự báo xác suất thắng.

PortTripR7Models.cs đặt BaseSlaSeconds = 150. PortTripR7Economy.IsDeliveryLate và cloud/worker/src/economy.ts dùng độ chính xác mili giây. Đến đúng hạn không bị phạt. Muộn 0,001 giây tính một lần 9.000 USD. Kịch bản cảng A từng đạt 82.500 USD theo hạn cũ. Chênh lệch 9.000 USD đến từ khoản phạt, không phải ưu đãi C/O.

## Kiểm chứng kết nối

- [Bản thử AutoDrive](https://porttrip-autodrive-preview.porttrip-cloud-erp-worker.workers.dev/game/) lưu tại trình duyệt. Health trả d1=isolated-none. Gửi trực tiếp đến API thử trả stored=false. Trong Chrome, khi vào game, ký hợp đồng, bật ×2 và mở rồi đóng hướng dẫn, game không gọi API ghi hay đọc dữ liệu. Nhãn Local only · No SQL và nút đồng bộ bị vô hiệu hóa giúp tránh nhầm lẫn.
- [WebGL chính v7](https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/game/) vẫn áp dụng 95/76 giây. Health báo db=connected. Đã đọc sổ cái, thống kê, bảng xếp hạng và đếm trực tiếp D1. Có 10 phiên gồm 3 WebGL và 7 Windows, trong đó có dữ liệu kiểm thử. Không ghi thử, sửa, xóa hoặc tính lại lịch sử chính.
- Worker mới chạy với D1 cục bộ. Đã kiểm tra ghi, đọc, chống ghi trùng, đối chiếu lợi nhuận và từ chối bản ghi sai. Sáu phép thử gồm 113,3 giây, đúng hạn và chậm 1 mili giây cho mỗi loại hạn. Gửi thêm dữ liệu từ chuyến A thực tế của Unity nhận HTTP 201, gửi lại nhận 200 với duplicate=true. Sổ cái ghi đúng một dòng 108,009 giây, hạn 150, tự lái, phạt 0 và lãi 91.500 USD.
- PortTripR7CloudService.cs kiểm tra kết nối và hạn của máy chủ trước khi gửi. Chỉ bỏ bản ghi khỏi hàng chờ khi có xác nhận đúng mã phiên. Để đưa lên hệ thống chính cần cập nhật đồng bộ cả game lẫn máy chủ và giữ khả năng đọc dữ liệu cũ.

## Phạm vi kiểm thử

Unity 129/129. Worker kiểm tra kiểu thành công và 8/8 bài tính kinh tế đạt. Bộ Mono có 1.639 phép kiểm tra đạt, còn 4 lỗi cũ của va chạm r5. Kịch bản QA chuyển trực tiếp từ A sang B, bỏ qua màn hình bắt đầu nên chỉ tạo tệp hàng chờ cho A. B kiểm tra trên bảng quyết toán, không tính là đã lưu hai lượt liên tiếp. Chưa thử thiết bị cảm ứng thật.

[Phiếu kiểm tra Unity](guide/r7qa_report.txt) · [Màn hình WebGL](guide/webgl_81_84_signed_150s_en.png) · [Cảng A](guide/erp_81_84_seaport_a_150s_en.png) · [Cửa khẩu B](guide/erp_81_84_landport_b_150s_zh.png)
