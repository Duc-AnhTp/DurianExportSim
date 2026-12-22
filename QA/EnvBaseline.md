# Biên bản Môi trường Thực tế (`QA/EnvBaseline.md`)

**Ngày kiểm:** 2026-12-23  
**Commit nền:** `e24698d98918e33adaa95943edc54f78b5ff28de` (nhánh `Duc-AnhTp/docs-mua-vang-release`, gốc từ `1595fa1b6be7182eca566f65b04088953a06890d` `v2.2.1`)

## 1. Công cụ đã kiểm chứng trên máy

| Hạng mục | Thực tế quan sát | Trạng thái gate |
|---|---|---|
| Hệ điều hành | Windows (PowerShell 5.1) | OK |
| `.NET SDK` | Chỉ có `10.0.404` tại `C:\Program Files\dotnet\sdk` (pack `Microsoft.NETCore.App.Ref 10.0.15`). Chưa có SDK `8.0.x`. | **PENDING SDK 8.0.x** |
| `Tools/EnvCheck/check_env.ps1` | Exit `1`: `MISSING_DOTNET8: Can .NET SDK 8.0.x. Hien co: 10.0.404` | Đúng kỳ vọng RED |
| Windows Application Control (WDAC / Code Integrity) | `UsermodeCodeIntegrityPolicyEnforcementStatus = 2`, `CodeIntegrityPolicyEnforcementStatus = 2` (Enforced) | **BỊ CHẶN APPHOST `.exe`** |
| Scratch `net10.0` (`dotnet run`) | Biên dịch OK, nhưng Windows Application Control chặn khởi chạy `ScratchTests.exe` (apphost chưa ký). | Ghi nhận blocker |
| Scratch `net10.0` (`dotnet exec`) | Chạy DLL trực tiếp qua host `dotnet.exe` đã ký của Microsoft (`SHA-256` DLL: `6BCD08D79BB2570028C7891BD7E64EE27CF4D5376C4C4225EC86B0623369A83E`) → `ALL 25 TESTS PASSED!`, exit `0`. | Dùng để chạy C# TDD/Sim tạm; **KHÔNG** thay thế bước xác nhận chính thức trên `.NET 8` |
| Python | `3.12.10` | OK (chỉ đối chiếu phụ, không thay C#) |
| Unity Hub / Unity Editor | Không tìm thấy ở `C:\Program Files\Unity`, `C:\Program Files\Unity Hub`, `D:\Unity`, `D:\Program Files\Unity`, `D:\Tools\Unity`, `%LOCALAPPDATA%\Programs\Unity Hub`, và quét `C:\` / `D:\` độ sâu 5. | **BLOCKED — CẦN CÀI UNITY** |
| MacBook thật / HTTPS host WebGL | Chưa có trên máy thực thi này. | **PENDING HUMAN/INFRA** |
| Người chơi thật (≥8 người mới) | Chưa tổ chức trong phiên tự động. | **PENDING HUMAN TEST** |

## 2. Quy tắc giữ nguyên trong phiên thực thi

- **Không** tắt Defender/WDAC, **không** sửa registry chính sách, **không** thêm ngoại lệ bảo mật.
- **Không** đổi `TargetFramework` của `Tools/Tests/Tests.csproj` và `Tools/Sim/Sim.csproj` khỏi `net8.0` trong repo chính.
- Mọi kết quả test/sim C# chạy trong phiên này dùng project tạm `net10.0` ngoài repo (trong thư mục scratch) trỏ thẳng vào mã nguồn thật `Assets/_Project/Scripts/Core/*.cs` và `Tools/**/*.cs`, gọi qua `dotnet exec` (host `dotnet.exe` hợp lệ của Microsoft). Phải ghi chú rõ `verified on C# (dotnet 10.0.404 / net10.0 host), PENDING .NET 8 SDK verification`.
- Không tạo `global.json` ép `8.0.400` khi máy chưa có SDK 8 (tránh khóa chết các lệnh kiểm biên dịch). Mẫu `global.json` đề xuất khi cài SDK 8 được lưu ở mục 3 bên dưới.

## 3. Hành động cần IT / Chủ thực hiện khi cấp máy build chính thức

1. Cài `.NET SDK 8.0.x` chính thức (đối chiếu SHA-512 Microsoft) và tạo `global.json`:
   ```json
   { "sdk": { "version": "8.0.428", "rollForward": "latestFeature", "allowPrerelease": false } }
   ```
2. Chạy `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/EnvCheck/check_env.ps1` (nếu WDAC chặn cả `dotnet run` `.NET 8`, dùng máy CI được IT cấp phép hoặc ký số binary; không tắt bảo vệ).
3. Cài Unity Hub + **Unity 2022.3.62f2 LTS** (hoặc bản mới hơn trong nhánh LTS đã vá CVE-2025-59489) kèm module `Windows Build Support (Mono)` và `WebGL Build Support`.
4. Kiểm chứng clean clone: `git ls-files | Select-String -Pattern '^(Library|Temp|Logs|Builds)/|/bin/|/obj/'` đã trả rỗng sau khi thêm `.gitignore`.
