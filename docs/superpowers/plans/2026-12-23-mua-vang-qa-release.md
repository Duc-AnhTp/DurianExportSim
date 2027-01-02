# Mùa Vàng Xuyên Biên Giới — QA, Playtest, Packaging & Release Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Kiểm chéo 10 fixture giữa `.NET 8` / Unity Editor / Player mục tiêu, hoàn tất playtest người thật 5–10 phút (≥8 người mới), đóng gói & kiểm QA **Windows x86-64 Mono ZIP** (2 máy sạch, offline, Defender) và **WebGL HTTPS cho Mac** (Safari/Chrome thật), xuất hướng dẫn, checksum và quy trình rollback để sẵn sàng phát hành `v2.3.0`.

**Architecture:** Một bộ fixture chuẩn duy nhất (`Tools/Tests/Fixtures/replays.txt`) chạy xác minh trên cả 3 runtime. Phát hành kênh chính ngoại tuyến (Windows Mono ZIP) và kênh WebGL HTTPS tách thư mục theo phiên bản (`v2.3.0/`). Mọi gate thiếu người thật/máy Mac/IT phải đánh dấu trung thực `PENDING`, tuyệt đối không giả mạo PASS.

**Tech Stack:** Unity Build Pipeline (Windows x86-64 Mono, WebGL 2), Microsoft Defender, PowerShell `Get-FileHash -Algorithm SHA256`, HTTPS static host (MIME `application/wasm`, `Content-Encoding` br/gzip), Chrome/Edge/Safari.

**Spec:** [2026-12-23-mua-vang-qa-release-spec.md](../specs/2026-12-23-mua-vang-qa-release-spec.md) · [2026-12-23-mua-vang-release-spec.md](../specs/2026-12-23-mua-vang-release-spec.md)

## Global Constraints

- **Cấm** tắt Microsoft Defender/SmartScreen/WDAC hoặc thêm ngoại lệ bảo mật tùy tiện.
- **Cấm** phát hành `index.html` WebGL mở qua `file://`.
- **Cấm** nhận Windows Mono ZIP chạy được trên Mac sau khi giải nén.
- **Cấm** tuyên bố playtest người thật đạt nếu chưa có ≥ 8 người mới hoàn tất thật.
- Lưu trữ bản cũ `v2.2.1` tách biệt để rollback trong ≤ 15 phút; không sửa đè hash trên mã nộp của sinh viên.

## Review Focus

1. **Sai khác dấu phẩy động (`double "R"`) giữa .NET 8, Mono Editor và IL2CPP/WebGL (audit #13):** phải chạy đủ 10 fixture chuẩn trên cả 3 môi trường và so khớp từng trường `Outcome`, `Rank`, `Profit`, `Cash`, `Debt`, `Receivables`, `Compliance`, ledger (`<= 1e-9`). → Test ở **Task 1**.
2. **Đóng gói ZIP Windows sót DLL, chạy trực tiếp trong ZIP, hoặc lỗi đường dẫn có dấu/khoảng trắng (audit #17):** phải giải nén bằng `Extract All` vào đường dẫn kiểu `D:\Bài tập\Mùa Vàng Thử\` trên **2 máy sạch offline** không cài Unity/SDK, quét Defender, loại trừ `*_DoNotShip`. → Test ở **Task 2**.
3. **WebGL lỗi MIME `application/wasm`, sai `Content-Encoding`, kẹt cache phiên bản cũ, hoặc lỗi clipboard trên Safari Mac:** phải test cả lần tải mới và sau cache cũ trên Safari + Chrome trên **MacBook thật**, kèm kiểm fallback chọn tay copy mã. → Test ở **Task 3**.
4. **Người chơi mới không hiểu bài học hoặc vượt 10 phút dù bot cân bằng đạt 71,65%:** phải tách bạch kết quả bot với playtest người thật (≥8 người mới: ≥6/8 xong trong 5–10 phút, ≥6/8 giải thích 2 quan hệ nhân quả, 8/8 nộp ảnh + mã kể cả `F`). → Test ở **Task 4**.
5. **Tài liệu rollback lỗi thời hoặc mất khả năng chấm lại mã cũ khi xảy ra sự cố P0 sau phát hành:** phải diễn tập kịch bản rollback từ `v2.3.0` về bản lưu trữ trước đó và xác minh `ReplayCodec.InspectVersion` nhận diện rõ version cũ. → Test ở **Task 5**.

---

### Task 1: Kiểm chéo 10 Fixture trên `.NET 8`, Unity Editor Mono & chuẩn bị script build

**Brief độc lập:** Tạo editor menu/batchmode `Assets/_Project/Editor/FixtureVerifier.cs` đọc trực tiếp `Tools/Tests/Fixtures/replays.txt` và chạy lại trên Mono trong Unity Editor (cùng `Balance.RulesetHash`), so sánh từng trường với kết quả chuẩn từ `.NET 8`. Ghi kết quả vào `QA/CrossPlatformFixtures.md`.

**Files:**
- Create: `Assets/_Project/Editor/FixtureVerifier.cs`
- Create: `QA/CrossPlatformFixtures.md`
- Test: Unity batchmode `-executeMethod Game.EditorTools.FixtureVerifier.RunCli`

**Interfaces:**
- Consumes: `Tools/Tests/Fixtures/replays.txt` (Balance Plan Task 2), `Game.Core.ReplayCodec.Replay`, `Balance.RulesetHash`.
- Produces: `QA/CrossPlatformFixtures.md` (bảng đối chiếu `.NET 8` vs `Unity Editor Mono`, để trống cột `Win64 Player` / `WebGL` điền ở Task 2–3), exit `0` khi khớp 10/10.

**Dependency:** Balance Plan Task 2 + UI Plan Task 5.  
**Người phụ trách:** Worker Helium High (QA/Build Engineer).  
**Thời gian ước tính:** 2 giờ.  
**Phạm vi cấm:** Không hardcode kết quả bỏ qua việc đọc `Tools/Tests/Fixtures/replays.txt`; không nới sai số vượt `1e-9`.

- [ ] **Step 1: Xác nhận FAIL trước khi tạo verifier**

Run: `Test-Path 'Assets/_Project/Editor/FixtureVerifier.cs'; Test-Path 'QA/CrossPlatformFixtures.md'`  
Expected: `False`, `False`.

- [ ] **Step 2: Viết `FixtureVerifier.cs` (so khớp 10/10 fixture, exit 1 nếu lệch)**

  - `Tools/Tests/Fixtures/replays.txt` gồm đúng **10 dòng** lưu giá trị `double` chuẩn `"R"` (`InvariantCulture`): `<label>|<code_v230>|<outcome>|<rank>|<profit_R>|<cash_R>|<debt_R>|<receivables_R>|<compliance>`.
Đọc từng dòng, gọi `ReplayCodec.Replay(code, ReplayMode.Submission)`, assert `Outcome`, `Rank`, `Compliance`, và `Math.Abs(val - expected) <= 1e-9` cho `Profit`/`Cash`/`Debt`/`Receivables`, in `FIXTURE_VERIFY_PASS: 10/10 | Hash=<HASH>` và thoát `0`.

- [ ] **Step 3: Chạy xác minh trong Unity Editor Mono**

Run: `& "<UNITY_EXE>" -batchmode -nographics -projectPath . -executeMethod Game.EditorTools.FixtureVerifier.RunCli -logFile Logs/fixture-unity.log`  
Expected: Exit `0`, log chứa `FIXTURE_VERIFY_PASS: 10/10` với `Hash` trùng 100% `QA/BalanceReport-v2.3.0.md`.

- [ ] **Step 4: Ghi `QA/CrossPlatformFixtures.md` và cập nhật `QA/Matrix.csv` cột `.NET 8` & `Unity Editor`**

Ghi đầy đủ 10 dòng, hash, số sai lệch (`0`), ngày giờ và commit SHA.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Editor/FixtureVerifier.cs Assets/_Project/Editor/FixtureVerifier.cs.meta QA/CrossPlatformFixtures.md
git commit -m "test(qa): add Unity Editor cross-runtime fixture verifier for 10 canonical replays"
```

**Tiêu chí từ chối:** Hash khác `.NET 8`; bỏ sót bất kỳ fixture nào trong 10 mã; nuốt lỗi sai số.  
**Bằng chứng bàn giao:** `Logs/fixture-unity.log` (`10/10`) + `QA/CrossPlatformFixtures.md`.

---

### Task 2: Build & QA Kênh chính — Windows x86-64 Mono ZIP (2 máy sạch, offline, Defender)

**Brief độc lập:** Tạo script build headless `Assets/_Project/Editor/BuildScripts.cs` xuất Windows x86-64 **Mono** (tắt `Development Build` và `Script Debugging`), loại trừ thư mục `*_DoNotShip`, đóng gói `HUONG-DAN.txt` + `OFL.txt` thành `Builds/Release/MuaVang-v2.3.0-win64-mono.zip` kèm `SHA256SUMS.txt`. Quét Microsoft Defender, kiểm trên **2 máy Windows sạch** không cài Unity/SDK, ngắt mạng, giải nén vào đường dẫn có khoảng trắng + dấu tiếng Việt.

**Files:**
- Create: `Assets/_Project/Editor/BuildScripts.cs`
- Create: `HUONG-DAN.txt`
- Create: `QA/ReleaseWin64.md` (biên bản Defender + 2 máy sạch + path có dấu + copy mã)
- Output ngoài Git (`Builds/`): `Builds/Release/MuaVang-v2.3.0-win64-mono.zip`, `Builds/Release/SHA256SUMS.txt`

**Interfaces:**
- Consumes: UI Plan Task 1–5 (`Gameplay.unity` index 0, `MuaVang-SDF.asset`), Task 1 (`QA/CrossPlatformFixtures.md`), `Assets/_Project/Fonts/OFL.txt`.
- Produces: `MuaVang-v2.3.0-win64-mono.zip`, `SHA256SUMS.txt`, `HUONG-DAN.txt`, biên bản QA Windows sạch.

**Dependency:** Task 1 + L10n Plan Task 4 (`GlyphCheck` pass 0 missing).  
**Người phụ trách:** Worker Helium High (Release Engineer) + Người kiểm thử máy sạch (human).  
**Thời gian ước tính:** 4–6 giờ.  
**Phạm vi cấm:** Không bật `Development Build`; không đóng `*_DoNotShip` hay `Library/`; không tắt Defender/SmartScreen khi có cảnh báo (nếu cảnh báo dừng ngay, lưu hash + ảnh, báo IT).

- [ ] **Step 1: Xác nhận `BuildScripts.cs` và `HUONG-DAN.txt` chưa tồn tại**

Run: `Test-Path 'Assets/_Project/Editor/BuildScripts.cs'; Test-Path 'HUONG-DAN.txt'`  
Expected: `False`, `False`.

- [ ] **Step 2: Implement `BuildScripts.cs` (Windows Mono + WebGL) và soạn `HUONG-DAN.txt`**

`BuildScripts.BuildWin64Mono()`:
- Kiểm gọi `GlyphCheck.VerifyOrThrow()` trước khi build.
- Thiết lập `ScriptingImplementation.Mono2x`, `BuildTarget.StandaloneWindows64`, `BuildOptions.None`.
- Xác nhận scene index `0` là `Assets/_Project/Scenes/Gameplay.unity`.
- Xuất vào `Builds/Win64/MuaVang/`, xóa thư mục `*_DoNotShip` nếu có, copy `HUONG-DAN.txt` và `Assets/_Project/Fonts/OFL.txt`.
`HUONG-DAN.txt` ghi rõ: yêu cầu Windows 64-bit, cách `Extract All` (cấm chạy trong ZIP), cách mở file `.exe`, phím tắt, cách nộp ảnh + mã replay, và **cảnh báo không tắt Defender/SmartScreen** (kèm kênh liên hệ khi bị chặn).

- [ ] **Step 3: Build ZIP, tạo `SHA256SUMS.txt` và quét Microsoft Defender**

Run:
```powershell
& "<UNITY_EXE>" -batchmode -nographics -quit -projectPath . -executeMethod Game.EditorTools.BuildScripts.BuildWin64Mono -logFile Logs/build-win64.log
Compress-Archive -Path 'Builds/Win64/MuaVang/*' -DestinationPath 'Builds/Release/MuaVang-v2.3.0-win64-mono.zip' -Force
(Get-FileHash 'Builds/Release/MuaVang-v2.3.0-win64-mono.zip' -Algorithm SHA256).Hash | Set-Content 'Builds/Release/SHA256SUMS.txt'
```
Quét ZIP và thư mục sau giải nén bằng Microsoft Defender; lưu kết quả vào `QA/ReleaseWin64.md`.

- [ ] **Step 4: Kiểm trên 2 máy Windows sạch offline (đường dẫn có dấu & khoảng trắng)**

Trên mỗi máy (user thường, không Unity/SDK, ngắt mạng): giải nén vào `D:\Bài tập\Mùa Vàng Thử\`, chơi 1 ván thắng + 1 ván `F`, copy mã dán Notepad khớp 100%, đổi VI→EN→ZH cả 5 lớp màn hình, đối chiếu mã qua `--verify-code` giảng viên. Ghi đủ kết quả vào `QA/ReleaseWin64.md` (cập nhật cột `Win64 Player` trong `QA/CrossPlatformFixtures.md`).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Editor/BuildScripts.cs Assets/_Project/Editor/BuildScripts.cs.meta HUONG-DAN.txt QA/ReleaseWin64.md QA/CrossPlatformFixtures.md
git commit -m "build(win64): add Mono release builder, user guide and clean-machine QA log"
```

**Tiêu chí từ chối:** Chứa `*_DoNotShip` hoặc `DebugGameView`; chưa thử máy sạch thứ 2; chưa thử đường dẫn tiếng Việt có dấu; bỏ qua cảnh báo Defender; thiếu `SHA256SUMS.txt`.  
**Bằng chứng bàn giao:** `Logs/build-win64.log`, `SHA256SUMS.txt`, `QA/ReleaseWin64.md` (2 máy sạch + Defender).

---

### Task 3: Build & QA Kênh phụ/Mac — WebGL HTTPS (gate riêng khi lớp có Mac/chặn `.exe`)

**Brief độc lập:** Build `WebGL` vào `Builds/WebGL/v2.3.0/` (tách thư mục phiên bản), cấu hình header HTTPS đúng (`application/wasm`, `Content-Encoding` gzip/br khớp build), kiểm thực trên Chrome/Edge Windows và **Safari/Chrome trên MacBook thật** (tải lần đầu, tải lại cache cũ, không có font CJK hệ thống, clipboard + fallback `copy_manual`).

**Files:**
- Modify: `Assets/_Project/Editor/BuildScripts.cs` (thêm `BuildWebGL()`)
- Create: `QA/ReleaseWebGL.md`
- Create: `Builds/WebGL/v2.3.0/headers.sample.conf` (mẫu cấu hình Nginx/Cloudflare/Vercel header đúng)

**Interfaces:**
- Consumes: Task 2 (`BuildScripts.cs`), Quyết định mở #7 (host HTTPS được duyệt).
- Produces: Gói `Builds/WebGL/v2.3.0/` + `QA/ReleaseWebGL.md` (hoặc ghi rõ `DEFERRED_PENDING_MAC_HOST` nếu chủ chưa cấp host HTTPS/Mac).

**Dependency:** Task 2 + host HTTPS được cấp phép + MacBook thật.  
**Người phụ trách:** Worker Helium High (Release Engineer) + Người test Mac thật.  
**Thời gian ước tính:** 4–8 giờ (ngoài thời gian chờ cấp host).  
**Phạm vi cấm:** Cấm hướng dẫn mở `index.html` bằng `file://`; cấm dùng `iframe` khi kiểm lưu trữ/clipboard; cấm gắn PASS Mac nếu chưa chạy Safari/Chrome trên Mac thật.

- [ ] **Step 1: Xác nhận chưa có build WebGL `v2.3.0`**

Run: `Test-Path 'Builds/WebGL/v2.3.0/index.html'`  
Expected: `False`.

- [ ] **Step 2: Thêm `BuildWebGL()` và mẫu cấu hình header HTTP**

Gọi `GlyphCheck.VerifyOrThrow()`, thiết lập `BuildTarget.WebGL`, `WebGLCompressionFormat.Brotli` (kèm fallback `decompressionFallback = true` nếu host chưa hỗ trợ `br` — ghi rõ trade-off dung lượng trong `QA/ReleaseWebGL.md`), xuất vào `Builds/WebGL/v2.3.0/`.

- [ ] **Step 3: Chạy build WebGL & kiểm response headers trên host HTTPS thử nghiệm**

Run:
```powershell
& "<UNITY_EXE>" -batchmode -nographics -quit -projectPath . -executeMethod Game.EditorTools.BuildScripts.BuildWebGL -logFile Logs/build-webgl.log
curl.exe -sI "https://<HOST>/v2.3.0/Build/v2.3.0.wasm.br"
```
Expected: Exit `0` build; response header có `Content-Type: application/wasm` và `Content-Encoding: br` (hoặc `gzip` khớp đúng cài đặt).

- [ ] **Step 4: Kiểm trên Chrome/Edge Windows & Safari/Chrome MacBook thật**

Kiểm: tải mới, nâng cấp từ cache cũ, đổi VI→EN→ZH (kiểm `嫩黄`/`ễ`/`≥`), chơi 1 ván thắng + 1 ván `F`, copy mã (thử cả fallback chọn tay `copy_manual`), đối chiếu 1 mã replay với `--verify-code`. Cập nhật cột `WebGL` trong `QA/CrossPlatformFixtures.md` và lưu `QA/ReleaseWebGL.md`.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Editor/BuildScripts.cs QA/ReleaseWebGL.md QA/CrossPlatformFixtures.md
git commit -m "build(webgl): add versioned WebGL builder and Safari/Chrome verification log"
```

**Tiêu chí từ chối:** Chưa test `Safari` trên Mac thật nhưng ghi `PASS`; mở qua `file://`; thiếu `Content-Type: application/wasm`; lỗi font CJK trên máy không có font hệ thống.  
**Bằng chứng bàn giao:** `Logs/build-webgl.log`, output `curl.exe -sI`, ảnh chụp Mac Safari/Chrome + `QA/ReleaseWebGL.md` (hoặc trạng thái `PENDING`).

---

### Task 4: Playtest người thật 5–10 phút (≥8 người mới) & Thử nghiệm Giảng viên chấm bài

**Brief độc lập:** Tuyển **≥ 8 người mới** chưa đọc mã nguồn chơi trực tiếp bản `v2.3.0` (Windows Mono ZIP hoặc WebGL đã QA). Không trợ giúp chủ động. Đo thời gian chơi, tỷ lệ hoàn tất trong 5–10 phút, khả năng giải thích 2 quan hệ nhân quả, tỷ lệ nộp được ảnh + mã `Submission` (kể cả ván `F`). Thử nghiệm giảng viên chạy `--verify-batch` chấm theo rubric `4 / 3 / 3`.

**Files:**
- Create: `QA/Playtest.md` (kịch bản, bảng đo 8+ người ẩn danh, lỗi UX phát hiện, quyết định đạt/sửa)
- Create: `QA/TeacherGradingDryRun.md` (log chạy `--verify-batch` trên toàn bộ mã thu được)

**Interfaces:**
- Consumes: Task 2 (gói Win64 đã QA), Task 3 (nếu có WebGL), `Tools/Tests` `--verify-batch`.
- Produces: Bằng chứng playtest người thật & dry-run giảng viên.

**Dependency:** Task 2 (và Task 3 nếu lớp có Mac).  
**Người phụ trách:** Chủ dự án / Giảng viên / Điều phối viên playtest (CON NGƯỜI THẬT — tuyệt đối không thay bằng AI/bot).  
**Thời gian ước tính:** 4–6 giờ (chưa tính lịch hẹn người chơi).  
**Phạm vi cấm:** Cấm dùng kết quả bot `Tools/Sim` để điền `QA/Playtest.md`; cấm ghi MSSV công khai trong tài liệu Git (dùng mã ẩn danh `P01..P08`).

- [ ] **Step 1: Chuẩn bị biểu mẫu `QA/Playtest.md` trước buổi thử**

Gồm bảng cột: `ID (P01..P08)`, `Thiết bị / Độ phân giải`, `Ngôn ngữ`, `Thời gian (giây)`, `Outcome / Rank`, `Số lần khựng/hỏi`, `Giải thích được ≥2 quan hệ nhân quả? (Y/N + trích dẫn)`, `Nộp ảnh + mã PASS? (Y/N)`, `Lỗi UX gặp phải (Severity 0–4)`.

- [ ] **Step 2: Tổ chức ≥ 8 lượt chơi độc lập không trợ giúp**

Ghi nguyên trạng lỗi (nếu xuất hiện lỗi Severity 3–4 hoặc P0/P1 → quay lại chu trình **lỗi → tái hiện → bổ sung spec & regression → giao sửa → test lại & review** rồi mới tái kiểm!).

- [ ] **Step 3: Chạy giảng viên kiểm mã `--verify-batch` trên toàn bộ ≥ 8 mã nộp**

Run: `dotnet run -c Release --project Tools/Tests -- --verify-batch "<PRIVATE_SUBMISSIONS_CSV>"`  
Expected: `8/8` mã hợp lệ (`VALID`), đối chiếu khớp 100% ảnh chụp màn hình (kể cả ván `F`).

- [ ] **Step 4: Chốt ngưỡng Go/No-Go playtest trong `QA/Playtest.md`**

Kiểm 4 điều kiện cứng:
- `≥ 6/8` hoàn thành trong `300–600` giây không cần trợ giúp.
- `≥ 6/8` giải thích đúng `≥ 2` quan hệ nhân quả.
- `8/8` nộp được ảnh + mã hợp lệ kể cả `F`.
- `0` lỗi P0/P1 mở.
(Nếu chưa đủ 8 người thật, ghi rõ `PENDING HUMAN TEST` — không giả PASS.)

- [ ] **Step 5: Commit**

```bash
git add QA/Playtest.md QA/TeacherGradingDryRun.md
git commit -m "docs(qa): record 8-player human playtest and teacher batch grading dry-run"
```

**Tiêu chí từ chối:** Dùng dữ liệu giả/bot; lộ MSSV thật công khai; `< 6/8` trong 5–10 phút mà vẫn ghi `PASS`.  
**Bằng chứng bàn giao:** `QA/Playtest.md` (ẩn danh `P01..P08`) + `QA/TeacherGradingDryRun.md`.

---

### Task 5: Cập nhật `README.md`, `QA/Matrix.csv`, `QA/ReleaseChecklist.md` & Diễn tập Rollback

**Brief độc lập:** Đồng bộ toàn bộ tài liệu phát hành lên `v2.3.0`, lập ma trận `QA/Matrix.csv` nối từng yêu cầu → test → kết quả → bằng chứng, điền `QA/ReleaseChecklist.md` (Go/No-Go), lưu trữ bản `v2.2.1` để rollback ≤ 15 phút, và diễn tập phát hiện/tách mã cũ qua `ReplayCodec.InspectVersion`.

**Files:**
- Modify: `README.md`
- Create: `QA/Matrix.csv`
- Create: `QA/ReleaseChecklist.md`
- Create: `QA/RollbackRunbook.md`

**Interfaces:**
- Consumes: Toàn bộ kết quả của Env, Core, Balance, L10n, UI, và QA Task 1–4.
- Produces: Bộ hồ sơ phát hành `v2.3.0` + quyết định `GO` hoặc `NO-GO` minh bạch.

**Dependency:** Task 1–4 + EGM/ponytail-audit gate & Reviewer toàn nhánh.  
**Người phụ trách:** Worker Helium High (Release Manager) + Chủ duyệt phát hành.  
**Thời gian ước tính:** 2 giờ.  
**Phạm vi cấm:** Không đẩy code lên remote (`git push`), không tạo PR, không phát hành khi còn ≥ 1 mục `FAIL` hoặc `PENDING` chưa được chủ miễn trừ bằng văn bản.

- [ ] **Step 1: Kiểm tra tồn tại `QA/ReleaseChecklist.md` (FAIL trước khi lập)**

Run: `Test-Path 'QA/Matrix.csv'; Test-Path 'QA/ReleaseChecklist.md'; Test-Path 'QA/RollbackRunbook.md'`  
Expected: `False`, `False`, `False`.

- [ ] **Step 2: Cập nhật `README.md` và viết 3 tài liệu QA/Rollback**

- `README.md`: đổi `v2.2.1` → `v2.3.0`, ghi `RulesetHash` thật, phiên bản Unity & `.NET SDK 8` đã khóa, lệnh chạy Tests/Sim/verify-code, cấu trúc scene `Gameplay.unity`, liên kết `HUONG-DAN.txt`.
- **Follow-up sau khi phát hành `v2.3.0`:** Đồng bộ lại `durian-sim-unity/SKILL.md` và `references/` (cập nhật từ `v2.2.1` sang `v2.3.0`, TMP, `TokenValidation`, `OffGradeKg`).
- `QA/Matrix.csv`: ánh xạ toàn bộ audit #1–#19 + yêu cầu phát hành → file/test → trạng thái (`PASS`/`FAIL`/`PENDING`) → đường dẫn bằng chứng.
- `QA/RollbackRunbook.md`: lưu giữ bản `v2.2.1` ở `releases/archive/v2.2.1/`, quy trình thu hồi link/ZIP ≤ 15 phút, mẫu thông báo lớp học, quy tắc giữ nguyên hash mã cũ đã thu để không chấm nhầm.
- `QA/ReleaseChecklist.md`: 8 mục Go/No-Go từ `qa-release-spec.md` §5.

- [ ] **Step 3: Diễn tập nhận diện mã cũ (`v2.2.1`) và kiểm tra tính toàn vẹn SHA-256**

Run:
```powershell
dotnet run -c Release --project Tools/Tests -- --verify-code "v2.2.1|B5647C7D29BA|SV|1|3AP0C00"
Get-FileHash 'Builds/Release/MuaVang-v2.3.0-win64-mono.zip' -Algorithm SHA256
```
Expected: CLI từ chối nộp với thông báo `LEGACY_VERSION_V221` (không crash, chỉ rõ đây là mã cũ); SHA-256 trùng khớp `Builds/Release/SHA256SUMS.txt`.

- [ ] **Step 4: Chốt chữ ký Review toàn nhánh & báo cáo cuối cho chủ**

Rà soát toàn bộ dòng trong `QA/ReleaseChecklist.md`: chỉ ghi `GO` khi 0 mục `FAIL` và 0 P0/P1 mở; nếu còn `PENDING` (ví dụ MacBook thật hoặc playtest người thật), ghi rõ `HOLD — CHỜ <MỤC>`.

- [ ] **Step 5: Commit**

```bash
git add README.md QA/Matrix.csv QA/ReleaseChecklist.md QA/RollbackRunbook.md
git commit -m "docs(release): finalize v2.3.0 README, QA matrix, rollback runbook and checklist"
```

**Tiêu chí từ chối:** `README.md` còn ghi `v2.2.1` hoặc sai hash; `SHA256SUMS.txt` lệch file ZIP; đánh dấu `GO` khi còn mục `FAIL`/`PENDING` chưa duyệt; tự ý push/PR.  
**Bằng chứng bàn giao:** `README.md`, `QA/Matrix.csv`, `QA/ReleaseChecklist.md`, `QA/RollbackRunbook.md`, log diễn tập mã cũ & hash ZIP.
