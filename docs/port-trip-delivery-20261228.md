# Mùa Vàng Xuyên Biên Giới – Chuyến hàng qua cảng (2026-12-28)

## Đối chiếu đặc tả & xác nhận hoàn thành
| Hạng mục | Yêu cầu | Triển khai & Kiểm chứng |
|---|---|---|
| Nền tảng & ngoại tuyến | Windows x64, Unity `2022.3.62f2`, không mạng/AI/server/WebGL | `Builds/PortTrip/Win64/MuaVang/MuaVang.exe`, Mono x64, `0` dependency mới |
| Bảo toàn bản 12 tháng | Giữ `Gameplay.unity`, `Core/`, `UI/`, `Tools/Tests`, ZIP cũ, sửa đổi chủ | Độc lập hoàn toàn trong `Assets/_Project/Scripts/PortTrip/`, `Assets/_Project/Editor/PortTrip/`, `Assets/_Project/Scenes/PortTrip.unity`, `Tools/PortTripTests/`. Không chạm `ShaderGraphSettings.asset` và các ZIP cũ trong `Releases/`. |
| Màn chọn 2 hợp đồng | Mở thẳng A/B, thông tin giá/kỳ hạn/tiền mặt/lịch sử không quyết định, chọn kịch bản D30/D60 | `PortTripApp.BuildStartOverlay` + nút chọn kịch bản `Đúng hạn Ngày 30` / `Trễ hạn Ngày 60`, ghi rõ lịch sử chỉ tham khảo |
| Cảng 3D isometric nắng ấm | Low-poly sáng đẹp, cổng, kho, thùng quả, kiểm dịch, cảng, cẩu, container, tàu, nước, bóng đổ, đường mạch lạc, xe cabin + bánh xoay + đổi hàng | `PortTripWorldBuilder.cs`, `PortTripTruckController.cs`, `PortTripTextures.cs`, `PortTripCameraController.cs`. Mái kiểm dịch mở thoáng dạng vòm mảnh để không che xe và hàng niêm phong. |
| Va chạm & checkpoint | Vật lý 3D, chống lặp khi tì tường, 0 phạt tiền va chạm, chặn bỏ qua trạm, chống nhân đôi | `PortTripState.cs` (cooldown `1.2s`, mất `+2s`/lần, `0` phạt tiền thêm) + trigger latch. Đã xác nhận trong QA Player Run5 (`56/56 PASS`). |
| Bàn phím & cảm ứng | WASD/mũi tên, Space phanh, R thoát kẹt, Esc tạm dừng thật, Hủy mặc định, cảm ứng đa điểm Windows không kẹt | Input System (`activeInputHandler = 1`), `PortTripTouchControl.cs` + `MultiTouchControlState.cs` (nhả khi `PointerUp`, `PointerExit`, `OnDisable`, `OnApplicationFocus(false)`). |
| Toán kinh tế (triệu VND) | Vốn 900; A 1015 (30n/60n, phí 10/30n); B 1000 (0n); trễ xe phạt 5 đúng 1 lần | Đúng giờ: N0 `A −900 / B +100`; lãi cuối `A30=105, A60=95, B=100`. Đúng sát hạn `90.0s` không phạt. Quá hạn (`90.001s` trở lên): `A30=100, A60=90, B=95`, N0 sau phạt `A −905 / B +95`. |
| Màn tổng kết & biểu đồ | Song song A/B, chỉ rõ lựa chọn thật & giả định, biểu đồ bậc thang Ngày 0/30/60, lý do đảo thứ tự | `PortTripCashChart.cs` vẽ đường bậc thang giữ mức cũ tới đúng ngày thu rồi nhảy 1 lần; ghi rõ trước phạt (`−900 / +100`) và sau phạt (`−905 / +95`) khi xe trễ. |
| Lưu trữ ẩn danh & xem lại | Chỉ lưu trên máy, mã phiên ẩn danh, mở lại xem được | `PortTripHistoryService.cs` lưu `PortTripHistory.json` trong `Application.persistentDataPath` (ghi atomic temp→move, tối đa 50 chuyến, không PII). |
| Ngôn ngữ & máy chiếu | ZH mặc định, nút VI dễ thấy, nền sáng kem, `1280×720` & `1920×1080` | `PortTripLoc.cs` (`LangCode.ZH` mặc định). Kiểm PNG thật cả hai độ phân giải, 0 lỗi glyph tofu. |
| Đóng gói sạch | Không QA/harness, không `DoNotShip`, có hướng dẫn VI/ZH, < 50 MB | `Releases/MuaVang-PortTrip-Win64-Mono-20261228.zip` (`31.43 MB`, `CLEAN_DLL_HAS_QA_DRIVER=False`). |

## Giả định thiết kế đã chốt
1. **Phí vốn và phạt trễ xe:** Ngày 0 ghi chi vốn lô `−900` và phạt lái xe quá hạn `−5` (nếu `elapsed > 90.0s`). Hợp đồng B nhận `+1000` ngay ở Ngày 0. Hợp đồng A treo khoản phải thu `1015` và khấu trừ phí vốn (`10` cho Ngày 30 hoặc `20` cho Ngày 60) đúng vào ngày tất toán thu tiền.
2. **Font Windows không đóng gói bản quyền:** Giữ nguyên `MuaVang-SDF.asset` (OFL Noto Sans SC) làm font chính, đồng thời tạo fallback runtime từ font hệ thống Windows (`msyh.ttc` / `segoeui.ttf`) qua `PortTripFontProvider.cs` để hiển thị đầy đủ cả chữ Giản thể và dấu Tiếng Việt mà không tái phân phối tệp font độc quyền của Microsoft trong ZIP.
3. **Phạt thời gian va chạm:** Va chạm vật lý 3D gây nảy nhẹ và cộng `+2.0s` vào đồng hồ lái xe (cooldown `1.2s` chống lặp khi tì tường), tuyệt đối không trừ tiền thêm.
4. **Thời lượng demo:** Chạy thẳng tối ưu toàn tuyến không teleport mất ~`28.3s` (0 va chạm); demo chậm vừa nói chuyện vừa giải thích 3 trạm mất ~`45–70s`, vừa vặn trong hạn `90s`.
5. **Giới hạn kiểm thử phần cứng & WDAC:**
   - WDAC (`WDAC_UMCI=2;WDAC_CI=2`) chặn chạy binary `.NET` tự build (`Tools/PortTripTests/bin/Release/net10.0/PortTripTests.exe`), nhưng toàn bộ unit test Core đã được chạy và đạt `100%` bên trong signed Unity Mono runtime (`MuaVangQA.exe`).
   - Phím lái (`W`, `S`, va tường) được kiểm riêng qua sự kiện `InputSystem.QueueStateEvent`; lái liên tục toàn tuyến 3 trạm không teleport chạy qua `TouchState`. Chưa thử trực tiếp trên **bàn phím vật lý của người thuyết trình** và **màn hình cảm ứng Windows đa điểm vật lý**.
