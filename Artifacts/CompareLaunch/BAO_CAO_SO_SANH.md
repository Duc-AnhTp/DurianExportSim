# Báo cáo mở thử & chụp ảnh đối chiếu 2 gói phát hành

Không chỉnh sửa mã nguồn, thiết lập hay tệp ZIP; không tạo ván mới. Cả 2 gói được giải nén ra thư mục tạm dưới `Artifacts/CompareLaunch/` và mở lần lượt tới màn khởi đầu/menu rồi đóng sạch bằng `WM_CLOSE`.

## 1. Bản 12 tháng — `Releases/MuaVang-Win64-Mono-v2.3.0-cp2-b286e53.zip`
- **Dung lượng / SHA-256**: `33,048,126 bytes` / `f0788f67d5d49916f79bc8d061feceddff93fe7748f71400c1cc55319eb85775`
- **Executable**: `Artifacts/CompareLaunch/ext_v230_cp2/MuaVang.exe` (`PID=25156`, `TITLE=MuaVang`)
- **Hiển thị**: `WIN=1920x1080 CLIENT=1920x1080 POS=(0,0)` (mở toàn màn hình)
- **Xác nhận đúng tên bản**: `MÙA VÀNG XUYÊN BIÊN GIỚI` — `Mô phỏng điều hành xuất khẩu sầu riêng 12 tháng` (VI mặc định, có `VI/EN/ZH`, `Chơi thử/Ván nộp`, `MSSV`, `Seed`, `Hướng dẫn`, `BẮT ĐẦU MÙA VỤ`).
- **Ảnh bằng chứng**: `Artifacts/CompareLaunch/01_v230_cp2_b286e53_menu.png`
- **Kết quả mở/thoát**: `WM_CLOSE_SENT=True EXITED=True EXIT_CODE=0` — **không có lỗi mở/thoát**. (Ghi chú nhỏ UI: màn menu bản 12 tháng này không đặt nút Thoát riêng trên giao diện, đóng sạch qua `WM_CLOSE`/`Alt+F4`.)

## 2. Bản Port Trip `r6` — `Releases/MuaVang-PortTrip-Win64-Mono-20261228-r6.zip`
- **Dung lượng / SHA-256**: `33,079,849 bytes` / `9d2308e515182939ec24d37daad7277cd0c422817e51da513c35eae2d1f56668`
- **Executable**: `Artifacts/CompareLaunch/ext_porttrip_r6/MuaVang/MuaVang.exe` (`PID=19552`, `TITLE=MuaVang`)
- **Hiển thị**: `WIN=1298x767 CLIENT=1280x720 POS=(-8,0)` (mở dạng cửa sổ có viền 16:9, đầy đủ thanh tiêu đề, nút thu nhỏ/phóng to/X)
- **Xác nhận đúng tên bản**: `黄金季跨境 · 从果园到口岸` (ZH mặc định, có `全屏 / 中文 / VI`, logo BJTU SEM, `学生：阮陈金银`, `学号：24249004`, 2 khung báo giá ngẫu nhiên độc lập A=`仅收标准果` / B=`仅收精选果`, hàng nút riêng chọn Vườn Tây `[可售: A]` / Vườn Đông `[可售: B]`, `重新生成市场需求`, `历史回放`, `退出游戏`).
- **Ảnh bằng chứng**: `Artifacts/CompareLaunch/02_porttrip_r6_menu.png`
- **Kết quả mở/thoát**: `WM_CLOSE_SENT=True EXITED=True EXIT_CODE=0` — **không có lỗi mở/thoát**.
