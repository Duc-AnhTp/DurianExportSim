# Mùa Vàng Xuyên Biên Giới — Environment & Unity Setup Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Chuẩn bị hạ tầng biên dịch `.NET 8` và dự án Unity 2D URP tái lập được từ clone sạch, xử lý hợp lệ blocker Windows Application Control (`0x800711C7`) trước khi sửa Core/UI.

**Architecture:** Khóa `.NET SDK 8.0.x` qua `global.json`, giữ nguyên `Game.Core.asmdef` thuần C# (`noEngineReferences: true`), và khởi tạo Unity 2D URP tối thiểu bao bọc `Assets/_Project/`. Tuyệt đối không tắt bảo mật hệ điều hành; nếu WDAC chặn DLL local thì chuyển kiểm chứng C# sang runner/máy được CNTT cấp phép và lưu bằng chứng có hash.

**Tech Stack:** .NET SDK 8.0.x (`net8.0`, `LangVersion 9`), Unity Hub + Unity 2022.3 LTS (`2022.3.62f2` trở lên đã sửa CVE-2025-59489) hoặc Unity `6000.x` đã chốt, Universal Render Pipeline (2D), Windows PowerShell 5.1, Git.

**Spec:** [2026-12-23-mua-vang-qa-release-spec.md](../specs/2026-12-23-mua-vang-qa-release-spec.md) · [2026-12-23-mua-vang-release-spec.md](../specs/2026-12-23-mua-vang-release-spec.md)

## Global Constraints

- `Assets/_Project/Scripts/Core/Game.Core.asmdef` giữ `"noEngineReferences": true`; cấm tham chiếu `UnityEngine` trong `Core/`.
- Không tắt Microsoft Defender / Windows Application Control (WDAC), không sửa registry chính sách, không thêm ngoại lệ tùy tiện.
- `.NET SDK` hệ thống hiện chỉ có `10.0.404`; **bản SDK tạm `8.0.428`** đã tồn tại tại `%LOCALAPPDATA%\Temp\MuaAudit-d5dcc73a\sdk\dotnet.exe` (lưu ý `$env:TEMP` trong một số shell sandbox có thể trỏ nơi khác!). WDAC đang Enforced (`UMCI=2; CI=2`), chặn chạy `Tests.dll` `.NET 8` (`0x800711C7`).
- Không coi kết quả Python là bằng chứng C# .NET 8 đã pass.
- Chỉ thay đổi cấu hình môi trường/project; không sửa logic kinh tế hoặc UI ở plan này.

## Review Focus

1. **Máy chỉ có SDK 10.0.404 gặp `NU1100` do `NuGet.config` `<clear/>`:** lệnh `dotnet run --project Tools/Tests` phải báo rõ yêu cầu SDK 8 thay vì âm thầm chạy trên `net10.0` và ghi nhầm bằng chứng là `.NET 8`. → Test kiểm ở **Task 1, Step 1**.
2. **WDAC chặn `Tests.dll` / `Sim.dll` (`0x800711C7`):** không được để script tự động nuốt mã lỗi hoặc thử tắt chính sách; phải xuất biên bản `QA/EnvBaseline.md` ghi rõ nguyên nhân, đường dẫn DLL, SHA-256 và chuyển sang runner hợp lệ. → Test kiểm ở **Task 1, Step 3–4**.
3. **Clone sạch thiếu `ProjectSettings` / `Packages/manifest.json` / `.meta` (audit #17):** Unity Editor mở repo ở thư mục mới phải tự load đúng gói URP 2D + TextMeshPro + Input System mà không mất GUID script. → Test kiểm ở **Task 2, Step 1–4**.
4. **Cấu hình Active Input Handling lệch module trên `Gameplay`:** phải chốt giá trị `activeInputHandler` trong `ProjectSettings/ProjectSettings.asset` và ghi rõ trong `QA/EnvBaseline.md` để UI plan tạo đúng 1 `EventSystem`. → Test kiểm ở **Task 2, Step 3–4**.
5. **Thư mục `Library/`, `Temp/`, `Logs/`, `obj/`, `bin/` bị lọt vào Git:** `.gitignore` của Unity/.NET phải chặn đầy đủ artifact sinh tự động, tránh commit phình dung lượng. → Test kiểm ở **Task 3, Step 1–4**.

---

### Task 1: Thiết lập `.NET SDK 8.0.x`, `global.json` và biên bản WDAC hợp lệ

**Brief độc lập:** Cài hoặc xác nhận `.NET SDK 8.0.x` chính thức (kiểm SHA-512 Microsoft), tạo `global.json` khóa nhánh `8.0.x` và giữ `NuGet.config` an toàn. Chạy baseline `Tools/Tests` và `Tools/Sim` trên `v2.2.1` nguyên bản. Nếu Windows Application Control chặn DLL (`0x800711C7`), lưu đầy đủ bằng chứng vào `QA/EnvBaseline.md` và định tuyến sang máy/CI hợp lệ được chủ cấp phép — không bypass, không đổi `TargetFramework` sang `net10.0` trong repo chính.

**Files:**
- Create: `global.json`
- Create: `QA/EnvBaseline.md`
- Create: `Tools/EnvCheck/check_env.ps1`
- Test: chạy `Tools/EnvCheck/check_env.ps1` + `dotnet run -c Release --project Tools/Tests`

**Interfaces:**
- Consumes: `Tools/Tests/Tests.csproj` (`net8.0`), `Tools/Sim/Sim.csproj` (`net8.0`), `Tools/Tests/NuGet.config`, `Tools/Sim/NuGet.config`, HEAD `1595fa1b6be7182eca566f65b04088953a06890d`.
- Produces: `global.json` (`sdk.version = "8.0.428"` hoặc bản `8.0.x` đã cài, `rollForward = "latestFeature"`), `QA/EnvBaseline.md` (chốt trạng thái SDK, WDAC, đường chạy C# hợp lệ), `Tools/EnvCheck/check_env.ps1` (exit `0` khi đạt, exit `2` khi WDAC chặn, exit `1` khi thiếu SDK/Unity).

**Dependency:** Không (Task khởi đầu).  
**Người phụ trách:** Worker Helium High (DevOps/Env) + Chủ/IT (chỉ khi cần cấp phép SDK/WDAC).  
**Thời gian ước tính:** 2–4 giờ (không tính thời gian chờ IT nếu WDAC chặn).  
**Phạm vi cấm:** Không sửa `Assets/_Project/**`, không sửa `Tools/Tests/Program.cs`, không sửa `Tools/Sim/Program.cs`, không sửa `TargetFramework` thành `net10.0`, không tắt Defender/WDAC.

- [ ] **Step 1: Viết script kiểm tra môi trường thất bại rõ khi thiếu SDK 8 / bị WDAC chặn**

Tạo `Tools/EnvCheck/check_env.ps1`:
```powershell
$ErrorActionPreference = 'Stop'
$sdks = & dotnet --list-sdks 2>&1
if ($LASTEXITCODE -ne 0 -or -not ($sdks -match '^8\.0\.')) {
    Write-Error "MISSING_DOTNET8: Can .NET SDK 8.0.x. Hien co: $($sdks -join '; ')"
    exit 1
}
$dg = Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard -ErrorAction SilentlyContinue
Write-Output ("WDAC_UMCI=" + $dg.UsermodeCodeIntegrityPolicyEnforcementStatus + ";WDAC_CI=" + $dg.CodeIntegrityPolicyEnforcementStatus)
$out = & dotnet run -c Release --project Tools/Tests 2>&1 | Out-String
Write-Output $out
if ($out -match '0x800711C7|Application Control') {
    Write-Error "WDAC_BLOCKED: Windows Application Control chan chay binary .NET 8. Khong tat bao ve; chuyen sang runner/ky so hop le."
    exit 2
}
if ($LASTEXITCODE -ne 0 -or ($out -notmatch 'ALL \d+ TESTS PASSED!')) {
    Write-Error "TESTS_FAILED: exit=$LASTEXITCODE"
    exit 1
}
exit 0
```

- [ ] **Step 2: Chạy script kiểm tra trên máy hiện tại để xác nhận FAIL đỏ**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/EnvCheck/check_env.ps1`  
Expected: FAIL exit `1` với chuỗi `MISSING_DOTNET8: Can .NET SDK 8.0.x. Hien co: 10.0.404`.

- [ ] **Step 3: Khóa `global.json`, cài `.NET SDK 8.0.x` chính thức và ghi nhận trạng thái WDAC**

1. Cài `.NET SDK 8.0.x` từ kênh Microsoft chính thức (đối chiếu SHA-512 như audit đã làm với `8.0.428`).
2. Tạo `global.json` tại gốc repo:
```json
{
  "sdk": {
    "version": "8.0.400",
    "rollForward": "latestFeature",
    "allowPrerelease": false
  }
}
```
(Điền đúng phiên bản patch thực tế cài được nếu cao hơn `8.0.400`, giữ `rollForward: "latestFeature"`.)
3. Chạy lại script; nếu `exit 2` (`0x800711C7`), ghi nguyên văn thông báo lỗi, đường dẫn `Tools/Tests/bin/Release/net8.0/Tests.dll`, SHA-256 của DLL và yêu cầu IT ký số/cấp runner hợp lệ vào `QA/EnvBaseline.md` — dừng gate chờ IT/Chủ duyệt runner.

- [ ] **Step 4: Chạy xác minh xanh trên máy hoặc runner hợp lệ**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/EnvCheck/check_env.ps1`  
Expected: exit `0`, in `ALL <N> TESTS PASSED!` (`N = 25` trên `v2.2.1` hoặc `N >= 60` trên `v2.3.0`), `dotnet --version` bắt đầu bằng `8.0.`. (Nếu chạy trên runner hợp lệ vì WDAC local, lưu nguyên văn stdout + timestamp + `git rev-parse HEAD` vào `QA/EnvBaseline.md`.)

- [ ] **Step 5: Commit**

```bash
git add global.json Tools/EnvCheck/check_env.ps1 QA/EnvBaseline.md
git commit -m "chore(env): lock dotnet 8 sdk and record baseline environment check"
```

**Tiêu chí từ chối:** Tắt Defender/WDAC; đổi `TargetFramework` sang `net10.0`; thiếu SHA-512/nguồn cài SDK 8; thiếu `QA/EnvBaseline.md`; nuốt lỗi `0x800711C7`.  
**Bằng chứng bàn giao:** `global.json`, output `dotnet --list-sdks`, log `ALL <N> TESTS PASSED!` (hoặc biên bản escalation IT kèm `exit 2` và hash DLL `0x800711C7`).

---

### Task 2: Khởi tạo dự án Unity 2D URP và khóa phiên bản Editor/Packages

**Brief độc lập:** Cài (hoặc chuyển sang máy có) Unity Hub + bản Editor đã chốt ở quyết định mở #10 (`2022.3.62f2` LTS+ hoặc `6000.x`) kèm module Windows Mono và WebGL. Tạo cấu trúc dự án Unity 2D URP hợp lệ ngay tại repo, giữ nguyên toàn bộ `Assets/_Project/`, khóa `Packages/manifest.json`, `packages-lock.json`, `ProjectSettings/` và sinh đầy đủ `.meta`.

**Files:**
- Create: `ProjectSettings/ProjectVersion.txt`
- Create: `ProjectSettings/ProjectSettings.asset`
- Create: `ProjectSettings/EditorBuildSettings.asset`
- Create: `Packages/manifest.json`
- Create: `Packages/packages-lock.json`
- Create: `Assets/**/*.meta` (do Unity Editor sinh tự động)
- Modify: `QA/EnvBaseline.md` (bổ sung Unity version, danh sách module, `activeInputHandler`)

**Interfaces:**
- Consumes: Quyết định mở #10 (nhánh Unity Editor), `Assets/_Project/Scripts/Core/Game.Core.asmdef`.
- Produces: Dự án Unity mở được trực tiếp từ clone sạch không lỗi compile, có cài sẵn `com.unity.render-pipelines.universal`, `com.unity.textmeshpro` (với Unity 2022.3; trên Unity 6 tích hợp trong `com.unity.ugui`), `com.unity.inputsystem` (nếu chọn New Input System), khóa `activeInputHandler` (`0` = Old, `1` = New, `2` = Both — khuyến nghị `1` hoặc `0` duy nhất rõ ràng).

**Dependency:** Task 1 hoàn tất (hoặc chạy song song nếu dùng máy có sẵn Unity).  
**Người phụ trách:** Worker Helium High (Unity Build Engineer).  
**Thời gian ước tính:** 3–5 giờ (gồm tải Editor/module).  
**Phạm vi cấm:** Không tạo scene `Gameplay.unity` ở task này (thuộc UI plan), không sửa logic trong `Assets/_Project/Scripts/Core/*.cs` hay `UI/*.cs`.

- [ ] **Step 1: Kiểm tra tồn tại tệp dự án Unity (khẳng định FAIL trước khi tạo)**

Run: `Test-Path 'ProjectSettings/ProjectVersion.txt'; Test-Path 'Packages/manifest.json'; Test-Path 'Assets/_Project/Scripts/Core/Game.Core.asmdef.meta'`  
Expected: `False`, `False`, `False`.

- [ ] **Step 2: Khởi tạo cấu trúc Unity 2D URP và khóa phiên bản**

1. Mở repo bằng Unity Hub → Unity Editor đã chốt (module `Windows Build Support (Mono)` và `WebGL Build Support`).
2. Xác nhận package bắt buộc trong `Packages/manifest.json`: URP 2D, uGUI/TextMeshPro, Input System (khớp giá trị `activeInputHandler` đã chọn).
3. Kiểm `Assets/_Project/Scripts/Core/Game.Core.asmdef` vẫn có `"noEngineReferences": true` và sinh đủ `.meta`.
4. Cập nhật `QA/EnvBaseline.md` với: `m_EditorVersion`, tên các package chính + version từ `packages-lock.json`, giá trị `activeInputHandler`, kết quả `Console = 0 errors`.

- [ ] **Step 3: Chạy biên dịch headless Unity batchmode kiểm tra 0 lỗi**

Run: `& "<UNITY_EXE>" -batchmode -nographics -quit -projectPath . -logFile Logs/init-check.log; Select-String -Path Logs/init-check.log -Pattern 'error CS|Compilation failed|Aborting batchmode'`  
Expected: Exit code `0`, không có dòng `error CS` hay `Compilation failed`.

- [ ] **Step 4: Xác nhận các tệp khóa tồn tại**

Run: `Test-Path 'ProjectSettings/ProjectVersion.txt'; Test-Path 'Packages/manifest.json'; Test-Path 'Packages/packages-lock.json'; Test-Path 'Assets/_Project/Scripts/Core/Game.Core.asmdef.meta'`  
Expected: `True`, `True`, `True`, `True`.

- [ ] **Step 5: Commit**

```bash
git add ProjectSettings/ Packages/manifest.json Packages/packages-lock.json QA/EnvBaseline.md
git add -A Assets/
git commit -m "chore(unity): initialize locked 2D URP project metadata and packages"
```

**Tiêu chí từ chối:** Không commit `packages-lock.json` hoặc `.meta`; dùng Unity không có bản vá CVE-2025-59489 mà không có xác nhận chủ; để `Console` còn error; tạo project rời ngoài repo khiến mất liên kết `Assets/_Project/`.  
**Bằng chứng bàn giao:** `ProjectSettings/ProjectVersion.txt`, `Packages/packages-lock.json`, trích đoạn cuối `Logs/init-check.log` (0 error), `QA/EnvBaseline.md`.

---

### Task 3: Bổ sung `.gitignore` chuẩn Unity/.NET và kiểm chứng clone sạch

**Brief độc lập:** Bảo đảm Git không bao giờ theo dõi `Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/`, `Builds/`, `Tools/**/bin/`, `Tools/**/obj/`, `*.csproj` sinh bởi Unity ở root; xác minh clone sạch chạy được kiểm tra env + mở project Unity.

**Files:**
- Create: `.gitignore`
- Modify: `QA/EnvBaseline.md` (ghi kết quả kiểm chứng clone sạch)
- Test: `git status --ignored` + kiểm clone tạm sang thư mục mới ngoài repo

**Interfaces:**
- Consumes: Task 1 (`global.json`, `check_env.ps1`), Task 2 (`ProjectSettings/`, `Packages/`).
- Produces: `.gitignore` bảo vệ toàn bộ artifact phát sinh và kết quả kiểm chứng `clean clone` trong `QA/EnvBaseline.md`.

**Dependency:** Task 1, Task 2.  
**Người phụ trách:** Worker Helium High (DevOps/Env).  
**Thời gian ước tính:** 1 giờ.  
**Phạm vi cấm:** Không xóa tệp người dùng ngoài repo, không push/PR.

- [ ] **Step 1: Xác nhận repo hiện chưa có `.gitignore` bảo vệ artifact Unity/.NET**

Run: `Test-Path '.gitignore'; git status --short`  
Expected: `False` (hoặc thiếu rule `Library/`, `Builds/`, `Tools/**/bin/`).

- [ ] **Step 2: Tạo `.gitignore` tối thiểu đầy đủ cho Unity + .NET + kết quả tạm**

Gồm các mẫu: `/[Ll]ibrary/`, `/[Tt]emp/`, `/[Oo]bj/`, `/[Bb]uild/`, `/[Bb]uilds/`, `/[Ll]ogs/`, `/[Uu]ser[Ss]ettings/`, `Tools/**/bin/`, `Tools/**/obj/`, `Tools/Sim/out/`, `*.sln`, `/*.csproj`, `/*.userprefs`, `.DS_Store`, `Thumbs.db`. Giữ lại `Tools/Tests/*.csproj`, `Tools/Sim/*.csproj`, `Assets/**/*.meta`, `Packages/packages-lock.json`.

- [ ] **Step 3: Kiểm tra không có artifact bị tracked nhầm và giả lập clone sạch**

Run: `git ls-files | Select-String -Pattern '^(Library|Temp|Logs|Builds)/|/bin/|/obj/'; git status --short`  
Expected: Không có dòng nào khớp pattern artifact bị theo dõi.

- [ ] **Step 4: Ghi biên bản clone sạch vào `QA/EnvBaseline.md`**

Tạo clone cục bộ tạm (`git clone . <scratch_dir>/clean-check`), chạy `check_env.ps1` (hoặc kiểm trên runner hợp lệ) và xác nhận đủ `ProjectSettings/ProjectVersion.txt`, `Packages/packages-lock.json`, `Assets/_Project/Scripts/Core/*.meta`. Ghi kết quả rồi xóa thư mục tạm.

- [ ] **Step 5: Commit**

```bash
git add .gitignore QA/EnvBaseline.md
git commit -m "chore(git): add unity and dotnet gitignore verified on clean clone"
```

**Tiêu chí từ chối:** `.gitignore` chặn nhầm `Tools/Tests/Tests.csproj`, `Tools/Sim/Sim.csproj` hoặc `*.meta`; còn sót `Library/`/`bin/`/`obj/` trong `git ls-files`.  
**Bằng chứng bàn giao:** `.gitignore`, output `git ls-files` sạch, mục clean-clone trong `QA/EnvBaseline.md`.
