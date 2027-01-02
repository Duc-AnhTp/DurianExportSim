# Mùa Vàng Xuyên Biên Giới (`v2.3.0`)

Mô phỏng giáo dục điều hành xuất khẩu sầu riêng **12 tháng** theo lượt (ngoại tuyến, 5–10 phút), dành cho sinh viên kinh tế / logistics và giảng viên kiểm mã replay công bằng.

> **Trạng thái nhánh hiện tại (`Duc-AnhTp/docs-mua-vang-release`):** Đã nâng cấp mã nguồn Core, Replay, `Tools/Shared/ReplayAssert`, `Tools/Tests`, `Tools/Sim`, `loc.txt` (203 key VI/EN/ZH), font tĩnh subset `NotoSansSC-Regular.otf` + `OFL.txt` + `NOTO-CJK-LICENSE.txt`, Editor tools (`LocCharsetExporter`, `TmpFontSetupUtility`, `SceneSetupUtility.FullSetupCli`, `ProjectSetupValidator`, `GlyphCheck`, `FixtureVerifier`, `BuildScripts`) và UI TMP tách view (`GoldenSeasonView`, `MonthReportView`, `EndGameView`, `HelpPopup`, `RiskConfirmPopup`, `UIFactory`, `UITheme`, `Localization`, `SparklineChart`, `DebugGameView`). **Biên dịch thực đạt 0 Warning / 0 Error trên `.NET SDK 8.0.428` (`-warnaserror`).** Còn các gate phụ thuộc môi trường chưa hoàn tất (WDAC `0x800711C7` chặn thực thi DLL local, chưa cài Unity Editor để dựng scene `Gameplay.unity`/TMP SDF/build Win64/WebGL, chưa chạy MacBook thật và playtest ≥8 người thật) — xem [QA/ReleaseChecklist.md](QA/ReleaseChecklist.md) và [QA/EnvBaseline.md](QA/EnvBaseline.md).

## Kiến trúc (phụ thuộc 1 chiều)
`UI (GoldenSeasonView / DebugGameView)` → `GameSession` → `EconomyEngine` → `(Balance, Events, GameModels, TokenValidation, ReplayCodec, DeterministicRandom)`
- `Assets/_Project/Scripts/Core/Game.Core.asmdef`: `"noEngineReferences": true` (thuần C#, **không** tham chiếu `UnityEngine`).
- RNG: FNV-1a 32-bit UTF-16 + xorshift32, seed `"{Balance.RulesetVersion}_{Seed}"` (không dùng `StudentId`), đúng **19 lần rút/tháng**.
- `StudentId`: ASCII chữ/số `1–20` ký tự; `Seed`: ASCII chữ/số `1–16` ký tự; chuẩn hóa **1 lần**, giữ số `0` đầu.
- Replay: `v2.3.0|<RulesetHash12>|<MSSV>|<Seed>|<T1-...-Tn>` (7 ký tự/tháng, bước `0.1`), tách `ReplayMode.Draft` vs `ReplayMode.Submission`.

## Tài liệu hướng dẫn & đặc tả
- Đặc tả & kế hoạch: `docs/superpowers/specs/` và `docs/superpowers/plans/2026-12-23-mua-vang-release.md`.
- Hướng dẫn người chơi / phòng máy: [HUONG-DAN.txt](HUONG-DAN.txt).
- Biên bản môi trường & WDAC: [QA/EnvBaseline.md](QA/EnvBaseline.md).
- Báo cáo cân bằng & `noExpand`: [QA/BalanceReport-v2.3.0.md](QA/BalanceReport-v2.3.0.md).
- Quy trình dựng scene TMP & build Unity: [QA/UnitySetupRunbook.md](QA/UnitySetupRunbook.md).
- Ma trận kiểm thử & Go/No-Go: [QA/Matrix.csv](QA/Matrix.csv), [QA/ReleaseChecklist.md](QA/ReleaseChecklist.md), [QA/RollbackRunbook.md](QA/RollbackRunbook.md).
- CI `.NET 8` fail-closed: `.github/workflows/dotnet-ci.yml`.

## Lệnh kiểm thử & kiểm mã giảng viên (`.NET 8`)
```powershell
# Kiểm môi trường (exit 0 khi đạt, exit 2 khi WDAC chặn, exit 1 khi thiếu SDK 8)
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/EnvCheck/check_env.ps1

# Chạy toàn bộ unit tests (Core, Replay, CashBridge, 8 sự kiện, T12, LocChecks, ReplayAssert)
dotnet run -c Release --project Tools/Tests

# Chạy mô phỏng cân bằng C# (480 chiến thuật × 200 seed và 2.000 seed mới)
dotnet run -c Release --project Tools/Sim -- --offset 0 --count 200 --out-dir QA --assert-targets
dotnet run -c Release --project Tools/Sim -- --offset 20000 --count 2000 --out-dir QA --assert-targets

# Giảng viên kiểm mã replay nộp bài (1 mã hoặc theo lô CSV: student_id,seed,replay_code)
dotnet run -c Release --project Tools/Tests -- --verify-code "<CODE>" --id "<MSSV>" --seed "<SEED>"
dotnet run -c Release --project Tools/Tests -- --verify-batch "<SUBMISSIONS_CSV>"
```

## Build Unity (khi đã cài Unity 2022.3.62f2 LTS+ với module Win64 Mono & WebGL)
1. Mở repo bằng Unity Hub, xác nhận `Assets/_Project/Scenes/Gameplay.unity` ở index `0` và font tĩnh `Assets/_Project/Fonts/MuaVang-SDF.asset` (`NotoSansSC-Regular.otf` + `OFL.txt` + `NOTO-CJK-LICENSE.txt`).
2. Chạy 1 lệnh **`Tools/Mua Vang/Run Full Editor Setup (SDF + Scene + Verify)`** (`SceneSetupUtility.FullSetupCli` trong batchmode) để xuất `Assets/_Project/Editor/Charset.txt`, tạo/cập nhật static `MuaVang-SDF.asset` (giữ nguyên GUID), dựng/cập nhật `Gameplay.unity` (Main Camera, EventSystem khớp input backend, `GameRoot`), chạy `ProjectSetupValidator`, `GlyphCheck` (`0` missing), và `FixtureVerifier` (`10/10`, sai số `<= 1e-9`).
3. Build Windows x86-64 Mono ZIP (`BuildScripts.BuildWin64MonoCli`) và/hoặc WebGL (`BuildScripts.BuildWebGLCli`) — cả hai đều sao chép `OFL.txt` và `NOTO-CJK-LICENSE.txt` kèm thư mục output.
