# Đặc tả Môi trường, QA, Đóng gói, Phát hành & Rollback — Mùa Vàng Xuyên Biên Giới (v2.3.0)

**Thuộc đặc tả tổng thể:** [2026-12-23-mua-vang-release-spec.md](2026-12-23-mua-vang-release-spec.md)  
**Phạm vi:** Cài đặt `.NET 8` + Unity 2D URP, xử lý Windows Application Control hợp lệ, kiểm chéo 3 môi trường, giảng viên kiểm mã, playtest người thật 5–10 phút, đóng gói Windows Mono ZIP & WebGL HTTPS cho Mac, phát hành và rollback.

---

## 1. Môi trường thực tế & Xử lý Blocker Hợp lệ — Sửa Audit #17

### Hiện trạng đã kiểm chứng trên máy (`2026-12-23`)
- `.NET SDK`: Chỉ có `10.0.404` tại `C:\Program Files\dotnet\sdk`. Thiếu targeting pack / SDK `8.0.x` nên `Tools/Tests` và `Tools/Sim` (`net8.0`) gặp `NU1100` (vì `NuGet.config` có `<packageSources><clear/></packageSources>`).
- `Unity Hub / Editor`: Không tìm thấy tại `C:\Program Files\Unity Hub\Unity Hub.exe`, `%LOCALAPPDATA%\Programs\Unity Hub`, `C:\Program Files\Unity\Hub\Editor`.
- `Windows Application Control (WDAC / Code Integrity)`: `UsermodeCodeIntegrityPolicyEnforcementStatus = 2` và `CodeIntegrityPolicyEnforcementStatus = 2` (đang bật chế độ **Enforced**). Theo `Bao-cao.md`, chính sách này chặn chạy `Tests.dll` .NET 8 và `Sim.dll` sửa đổi (`0x800711C7`).
- `Python`: `3.12.10` (chỉ dùng để đối chiếu phụ, **không** dùng kết quả Python thay C#).

### Quy tắc xử lý Blocker hợp lệ (Zero-Bypass Policy)
- **Cấm tuyệt đối:** tắt Defender/WDAC, sửa registry chính sách, giả mạo chữ ký, dùng script bypass hay thêm ngoại lệ bảo mật không được duyệt.
- **Lộ trình hợp lệ theo thứ tự ưu tiên:**
  1. Cài `.NET SDK 8.0.x` chính thức (kiểm SHA-512 Microsoft) và thêm `global.json` khóa nhánh `8.0.x` (`rollForward: latestFeature`).
  2. Chạy thử `dotnet run -c Release --project Tools/Tests` và `Tools/Sim` trên máy hiện tại.
  3. Nếu gặp `0x800711C7` (WDAC chặn): ghi nhận nguyên văn lỗi, đường dẫn binary và hash SHA-256 → **dừng** tại gate IT và chọn một trong hai đường hợp lệ:
     - Nhờ bộ phận CNTT ký số / cấp phép thư mục build dự án theo chính sách trường; hoặc
     - Chạy kiểm chứng C# .NET 8 trên máy cá nhân không bị chặn / runner CI nội bộ được cấp phép (GitHub Actions / self-hosted hợp lệ) và lưu log có timestamp + commit SHA + SHA-256 artifact về `QA/`.
  4. Cài Unity Hub + Editor được chốt (`2022.3 LTS` bản vá đã sửa CVE-2025-59489 như `2022.3.62f2` trở lên, hoặc `Unity 6000.x` cố định) kèm module **Windows Build Support (Mono)** và **WebGL Build Support**.
  5. Tạo project Unity 2D URP chính thức, commit khóa `Packages/manifest.json`, `packages-lock.json`, `ProjectSettings/ProjectVersion.txt`, `ProjectSettings/ProjectSettings.asset`, `ProjectSettings/EditorBuildSettings.asset`, và toàn bộ `.meta` sinh bởi Unity.

---

## 2. Kiểm chứng chéo & Công cụ Giảng viên kiểm mã

- **Kiểm chéo 3 môi trường (`QA/CrossPlatformFixtures.md`):**
  - Chạy cùng `Tools/Tests/Fixtures/replays.txt` (10 mã cố định) trên:
    1. `.NET 8` CLI (`Tools/Tests`)
    2. `Unity Editor` (Mono) qua EditMode/PlayMode test hoặc MenuItem verifier
    3. `Player mục tiêu` (Windows Mono ZIP và WebGL nếu bật)
  - Khớp 100% `RulesetHash`, `Rank`, `Outcome`, `Profit`, `Cash`, `Debt`, `Receivables`, `Compliance`, từng dòng ledger 4 bước (`double` sai số `<= 1e-9`; file fixture lưu `double` chuẩn `"R"` `InvariantCulture`).
- **Quy trình giảng viên kiểm mã:**
  - Cung cấp lệnh CLI gọn: `dotnet run -c Release --project Tools/Tests -- --verify-code "<CODE>" --id "<MSSV>" --seed "<SEED>"` (hoặc `--verify-batch <submissions.csv>`).
  - Xuất báo cáo: hợp lệ / lỗi (ghi rõ lý do: sai version, sai hash, sai ID/Seed, lượt thừa, quá tải không hợp lệ, cờ đầu tư trễ), `Outcome`, `Rank`, `Profit`, `PeakDebt`, `Compliance`, `Unsettled`, và tóm tắt từng tháng để đối chiếu ảnh chụp màn hình.
  - Rubric tách khỏi hạng game: **4 điểm** tái lập đúng, **3 điểm** giải thích nhân quả, **3 điểm** so sánh phương án có số.

---

## 3. Playtest người thật (tách biệt hẳn kiểm thử bot)

- **Cỡ mẫu tối thiểu:** **≥ 8 sinh viên / người mới** chưa đọc mã nguồn (ưu tiên trộn máy Windows thường, độ phân giải 1366×768 và 1920×1080, có ít nhất 1–2 người chơi thử bản EN hoặc ZH nếu lớp có nhu cầu).
- **Không trợ giúp chủ động:** Ghi giờ bắt đầu → bấm Start → kết thúc EndGame, đếm số lần hỏi/khựng, thu thập log cảm nhận + ảnh chụp + mã replay (kể cả ván `F`).
- **Ngưỡng đậu Go/No-Go:**
  - `≥ 6/8` người hoàn thành 1 ván trong **5–10 phút** (300–600 giây) không cần trợ giúp.
  - `≥ 6/8` người giải thích đúng ít nhất **2 quan hệ nhân quả** (ví dụ: *vì sao có lãi mà vẫn vay/phá sản*, *kiểm vườn vs sau đóng*, *tác động ký gửi lên nợ đỉnh*, *tại sao đường biển giữ độ tươi tốt hơn ở T8*).
  - `8/8` người nộp được cả ảnh chụp màn hình rõ đủ thông tin và mã replay hợp lệ qua chế độ `Submission` (kể cả trường hợp dừng sớm `F`).
  - `0` lỗi P0/P1 mở (không tràn chữ, không double-submit, không kẹt popup, không mất glyph).
- **Nếu chưa đủ 8 người thật:** Không được ghi "Playtest đạt"; ghi rõ trạng thái `PENDING HUMAN TEST` trong báo cáo phát hành.

---

## 4. Đóng gói & QA Nền tảng

### 4.1. Kênh chính — Windows x86-64 Mono ZIP (ngoại tuyến phòng máy)
- Build Profile / Build Settings: Scene `Gameplay.unity` đứng đầu (index 0), Backend **Mono**, tắt `Development Build` và `Script Debugging`, bật strip an toàn không làm mất reflection/serializer nếu có.
- Thư mục đầu ra sạch gồm đầy đủ: `<App>.exe`, `UnityPlayer.dll`, `<App>_Data/`, `MonoBleedingEdge/`, crash handler (nếu có), plugin cần thiết, `HUONG-DAN.txt`, `OFL.txt`, loại trừ thư mục `*_DoNotShip` / `*_BurstDebugInformation_DoNotShip` / log dev.
- Đóng ZIP tên chuẩn: `MuaVang-v2.3.0-win64-mono.zip` + tạo `SHA256SUMS.txt` phát trên kênh lớp riêng.
- **Checklist QA:**
  - Quét ZIP và thư mục sau `Extract All` bằng **Microsoft Defender** (không chạy trực tiếp trong ZIP).
  - Kiểm trên **2 máy Windows sạch** (không cài Unity, không cài .NET SDK, tài khoản user thường, ngắt mạng hoàn toàn).
  - Thử giải nén vào đường dẫn có **khoảng trắng và dấu tiếng Việt** (ví dụ `D:\Bài tập\Mùa Vàng Thử\`).
  - Chơi hết 1 ván thắng, 1 ván `F`, copy mã dán vào Notepad trắng khớp 100%, đổi VI→EN→ZH ở cả 5 màn hình.

### 4.2. Kênh phụ / cho Mac — WebGL HTTPS
- Build riêng vào thư mục `Builds/WebGL/v2.3.0/` (tách đường dẫn theo phiên bản để tránh cache cũ).
- **Cấm** gửi file `index.html` để mở bằng `file://`. Phải phục vụ qua máy chủ HTTPS có cấu hình đúng:
  - `Content-Type: application/wasm` cho `.wasm`
  - `Content-Encoding: br` hoặc `gzip` khớp đúng thiết lập nén của Unity
  - `Cache-Control` an toàn cho `index.html` (revalidate) và immutable cho tệp có hash/phiên bản.
- Kiểm thực trên: **Chrome/Edge Windows** + **Safari & Chrome trên MacBook thật** (tải lần đầu, tải lại sau cache cũ, thử fallback chọn tay/copy mã khi clipboard bị hạn chế, kiểm không có font CJK hệ thống).

---

## 5. Tài liệu phát hành, Rollback & Bảng Go/No-Go

### Tài liệu bàn giao kèm gói
- `README.md` (cập nhật lên `v2.3.0`, khóa đúng phiên bản Unity/packages/.NET 8, bỏ hướng dẫn rời rạc cũ)
- `HUONG-DAN.txt` (cách giải nén/mở game Windows & URL WebGL cho Mac, phím tắt, cách nộp ảnh + mã replay, xử lý khi gặp cảnh báo SmartScreen/Defender không được tắt bảo vệ)
- `OFL.txt` (giấy phép Noto Sans SC)
- `SHA256SUMS.txt` (SHA-256 của ZIP và gói WebGL manifest)
- `QA/Matrix.csv`, `QA/Playtest.md`, `QA/ReleaseChecklist.md`, `QA/CrossPlatformFixtures.md`, `QA/BalanceReport-v2.3.0.md`

### Chiến lược Rollback (≤ 15 phút)
- Giữ nguyên gói cũ / tag `v2.2.1` (hoặc bản phát hành trước đó đã qua QA) ở thư mục lưu trữ tách biệt (`releases/archive/v2.2.1/`).
- Nếu sau phát hành xuất hiện P0/P1 (lỗi crash Player, mất glyph, sai hash, giảng viên không replay được, SmartScreen/Defender báo nhầm hàng loạt, hoặc WebGL kẹt load trên Safari):
  1. Dừng phân phát link/ZIP `v2.3.0` ngay lập tức và đăng thông báo kênh lớp (mã lỗi + ảnh + hash bị ảnh hưởng).
  2. Chuyển kênh WebGL về đường dẫn phiên bản ổn định trước đó (`releases/stable/` → bản cũ) hoặc phát hành gói Windows fallback/hotfix `v2.3.1` đã qua đủ QA gate.
  3. **Không** sửa đè hash/version trên mã đã thu của sinh viên; mọi mã nộp của bản bị thu hồi phải được đánh dấu đúng version header để chấm lại hoặc cho chơi lại có kiểm soát.
  4. Áp dụng chu trình: **tái hiện → bổ sung spec & regression test → sửa tối thiểu → test lại & review độc lập toàn phần chạm tới** trước khi tái phát hành.

### Tiêu chí Go / No-Go
Chỉ gắn nhãn **GO — SẴN SÀNG PHÁT HÀNH** khi **tất cả** đạt `PASS`:
- [ ] `Tools/Tests` C# `.NET 8` pass 100% (bao gồm toàn bộ ca cũ + 17 nhóm mới + `LocChecks` + `ReplayAssert`).
- [ ] `Tools/Sim` C# `.NET 8` đạt `Random <15%`, `best fixed 35–50%`, `Adaptive 70–85%` trên cả `480×200` và `2.000` seed mới.
- [ ] `GlyphCheck` pass (`0` glyph thiếu VI/EN/ZH) & kiểm mắt 5 tỷ lệ màn hình không tràn/chồng.
- [ ] 10 fixture khớp nhau giữa `.NET 8`, `Unity Editor`, và Player mục tiêu.
- [ ] Công cụ giảng viên kiểm mã chạy đúng chế độ `Submission` & từ chối mọi mã gian/sai.
- [ ] Playtest người thật `≥ 8` người mới đạt đủ ngưỡng (hoặc ghi rõ nếu chỉ phát hành thử nghiệm nội bộ).
- [ ] QA Windows Mono ZIP (2 máy sạch, offline, Defender) **và** WebGL HTTPS Mac thật (nếu bật kênh WebGL) đều `PASS`.
- [ ] `0` lỗi P0/P1 mở; Reviewer độc lập toàn nhánh + EGM/ponytail-audit gate hoàn tất; `SHA256SUMS.txt` và `HUONG-DAN.txt` sẵn sàng.
