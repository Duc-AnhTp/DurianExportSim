# Biên bản Môi trường Thực tế (`QA/EnvBaseline.md`)

**Ngày kiểm:** 2026-12-23  
**Commit nền:** `dd5bbd6` (đang sửa các phát hiện từ `review-report-dd5bbd6.md` trên nhánh `Duc-AnhTp/docs-mua-vang-release`, gốc từ `1595fa1b6be7182eca566f65b04088953a06890d` `v2.2.1`)

## 1. Công cụ đã kiểm chứng trên máy

| Hạng mục | Thực tế quan sát | Trạng thái gate |
|---|---|---|
| Hệ điều hành | Windows (PowerShell 5.1) | OK |
| `.NET SDK` hệ thống | `10.0.404` tại `C:\Program Files\dotnet\sdk` (pack `Microsoft.NETCore.App.Ref 10.0.15`). Chưa cài SDK `8.0.x` toàn cục. | Ghi nhận |
| `.NET SDK` tạm (`%LOCALAPPDATA%\Temp\MuaAudit-d5dcc73a\sdk`) | **`8.0.428`** tồn tại sẵn (`dotnet.exe`). **Build thực `Tests.csproj` (`net8.0`) và `Sim.csproj` (`net8.0`) đều `0 Warning(s), 0 Error(s)`.** (`$env:TEMP` trong sandbox có thể trỏ nơi khác, cần gọi qua `$env:LOCALAPPDATA\Temp\...`.) | **BUILD `.NET 8` PASS** |
| Chạy `Tests.dll` với SDK `8.0.428` | `System.IO.FileLoadException: An Application Control policy has blocked this file. (0x800711C7)` tại `Tools\Tests\bin\Release\net8.0\Tests.dll` (`TESTS_RUN8_EXIT=-532462766`). | **RUNTIME BLOCKED BY WDAC (`0x800711C7`)** |
| `Tools/EnvCheck/check_env.ps1` | Exit `1`: `MISSING_DOTNET8: Can .NET SDK 8.0.x. Hien co: 10.0.404` | Đúng kỳ vọng RED |
| Windows Application Control (WDAC / Code Integrity) | `UsermodeCodeIntegrityPolicyEnforcementStatus = 2`, `CodeIntegrityPolicyEnforcementStatus = 2` (Enforced) | **BỊ CHẶN APPHOST `.exe`** |
| Scratch `net10.0` (`dotnet run`) | Biên dịch OK, nhưng Windows Application Control chặn khởi chạy `ScratchTests.exe` (apphost chưa ký). | Ghi nhận blocker |
| Scratch `net10.0` (`dotnet exec`) | Bản gốc `ScratchTests.dll` (SHA-256 `6BCD08D79BB2570028C7891BD7E64EE27CF4D5376C4C4225EC86B0623369A83E`) chạy 1 lần OK (`ALL 25 TESTS PASSED!`). **Sau khi sửa code Core (`P1A.T1`), WDAC chặn `Runner.dll` (`SHA-256: 84499F0A2264FE130B835CF556966EAE8A7950FBAD0205711E27FB29DD19FA76`) với `FileLoadException 0x800711C7`.** | **BLOCKED — CẦN RUNNER/IT** |
| Python | `3.12.10` | OK (chỉ đối chiếu phụ, không thay C#) |
| Unity Hub / Unity Editor | Unity 2022.3.62f2 đã cài tại `C:\Users\ducan\AppData\Local\Unity\Hub\Editor\2022.3.62f2\Editor\Unity.exe`; Unity CLI xác thực Editor và WebGL module, và thư mục `windowsstandalonesupport` chứa support build Windows standalone. Chưa có license/đăng nhập Unity hoạt động. | **EDITOR PRESENT — LICENSE BLOCKER** |
| MacBook thật / HTTPS host WebGL | Chưa có trên máy thực thi này. | **PENDING HUMAN/INFRA** |
| Người chơi thật (≥8 người mới) | Chưa tổ chức trong phiên tự động. | **PENDING HUMAN TEST** |

## 1.1 Bootstrap Unity tại phiên 2026-12-23

- Unity CLI `2022.3.62f2` được xác thực trên đĩa: `C:\Users\ducan\AppData\Local\Unity\Hub\Editor\2022.3.62f2\Editor\Unity.exe`.
- Unity CLI xác nhận Editor tồn tại và module `WebGL Build Support` đã cài.
- Thư mục `Editor\Data\PlaybackEngines\windowsstandalonesupport` tồn tại, cung cấp support build Windows standalone cho Editor.
- `unity license status --format json` trả `active=false`, `signedIn=false`, `licenses=[]`; `unity status --format json` không tìm thấy Editor instance.
- Recheck cuối: license vẫn `active=false`, `signedIn=false`, `licenses=[]` và không có Unity Editor instance/pipeline.
- Không chạy Unity batchmode headless: lệnh batchmode cần license hoạt động để khởi tạo/import, nên không tự kích hoạt license hay tạo scene/font/.meta bằng file hand-crafted.
- Shell đã khóa: `ProjectVersion.txt`, `ProjectSettings.asset` với `activeInputHandler=1` (New Input System only), `EditorBuildSettings.asset` tham chiếu duy nhất `Assets/_Project/Scenes/Gameplay.unity`, và manifest URP 14.0.12 / TextMeshPro 3.0.9 / Input System 1.14.2.
- `Assets/**/*.meta` chưa được tạo trong bootstrap này vì Unity Editor chưa thể chạy/import được với license inactive; không hand-craft `.meta`.

## 2. Quy tắc giữ nguyên trong phiên thực thi

- **Không** tắt Defender/WDAC, **không** sửa registry chính sách, **không** thêm ngoại lệ bảo mật.
- **Không** đổi `TargetFramework` của `Tools/Tests/Tests.csproj` và `Tools/Sim/Sim.csproj` khỏi `net8.0` trong repo chính.
- Mọi kết quả test/sim C# chạy trong phiên này dùng project tạm `net10.0` ngoài repo (trong thư mục scratch) trỏ thẳng vào mã nguồn thật `Assets/_Project/Scripts/Core/*.cs` và `Tools/**/*.cs`, gọi qua `dotnet exec` (host `dotnet.exe` hợp lệ của Microsoft). Phải ghi chú rõ `verified on C# (dotnet 10.0.404 / net10.0 host), PENDING .NET 8 SDK verification`.
- Không tạo `global.json` ép `8.0.400` khi máy chưa có SDK 8 (tránh khóa chết các lệnh kiểm biên dịch). Mẫu `global.json` đề xuất khi cài SDK 8 được lưu ở mục 3 bên dưới.

- GitHub Actions workflow `.github/workflows/dotnet-ci.yml` đã sẵn sàng (fail-closed, `warnaserror`, `Tools/Tests` + `Tools/Sim` + `TeacherVerifyCli` smoke + artifact SHA-256). **Chưa chạy trên GitHub Actions** (cấm tự push/PR khi chưa có lệnh Chủ).
- `Tools/Tests/Fixtures/replays.txt` đã tạo đủ 10 fixture từ nguồn kỳ vọng độc lập (Python IEEE-754 mirror đặc tả `v2.3.0`, `RulesetHash = 42FC9702BF39`); **chưa kiểm chéo trên C# `.NET 8` / Unity Editor / Player**.

## 3. Hành động cần IT / Chủ thực hiện khi cấp máy build chính thức

1. Cài `.NET SDK 8.0.x` chính thức (đối chiếu SHA-512 Microsoft) và tạo `global.json`:
   ```json
   { "sdk": { "version": "8.0.428", "rollForward": "latestFeature", "allowPrerelease": false } }
   ```
2. Chạy `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/EnvCheck/check_env.ps1` (nếu WDAC chặn cả `dotnet run` `.NET 8`, dùng máy CI được IT cấp phép hoặc ký số binary; không tắt bảo vệ).
3. Cài Unity Hub + **Unity 2022.3.62f2 LTS** (hoặc bản mới hơn trong nhánh LTS đã vá CVE-2025-59489) kèm module `Windows Build Support (Mono)` và `WebGL Build Support`.
4. Kiểm chứng clean clone: `git ls-files | Select-String -Pattern '^(Library|Temp|Logs|Builds)/|/bin/|/obj/'` đã trả rỗng sau khi thêm `.gitignore`.
