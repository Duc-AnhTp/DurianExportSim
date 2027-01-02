# Mùa Vàng Xuyên Biên Giới (v2.3.0) — Master Release Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Điều phối toàn bộ quá trình nâng cấp *Mùa Vàng Xuyên Biên Giới* từ gói nguồn `v2.2.1` (22 tệp theo dõi, `RulesetHash = B5647C7D29BA`) lên bản phát hành giáo dục **`v2.3.0`** đã kiểm chứng đầy đủ Core/Replay/Balance C# `.NET 8`, `loc.txt` VI/EN/ZH + font tĩnh TMP SDF, 1 scene `Gameplay.unity` 4 panel uGUI, QA Windows Mono ZIP (và WebGL HTTPS cho Mac nếu cần), playtest người thật 5–10 phút, hướng dẫn và rollback.

**Architecture:** Tách thành **4 đặc tả** (`docs/superpowers/specs/`) và **6 plan con** (**26 task** độc lập có kiểm thử TDD + bằng chứng + tiêu chí từ chối riêng) với quyền sở hữu tệp không giao nhau để có thể chạy song song an toàn ở những nhánh không đụng file. Toàn bộ Core giữ thuần C# (`noEngineReferences: true`), UI chỉ giao tiếp qua `GameSession` snapshots, công cụ `.NET 8` dùng chung `Tools/Shared/ReplayAssert.cs`.

**Tech Stack:** C# 9 (`.NET 8`, `Game.Core.asmdef` thuần), Unity 2D URP (`2022.3.62f2` LTS+ hoặc `6000.x` đã khóa), uGUI + TextMeshPro + `NotoSansSC-Regular.ttf` (OFL 1.1), PowerShell 5.1, Git, Microsoft Defender, Windows x86-64 Mono ZIP + WebGL 2 HTTPS.

**Spec:**
- Master: [2026-12-23-mua-vang-release-spec.md](../specs/2026-12-23-mua-vang-release-spec.md)
- Core & Balance: [2026-12-23-mua-vang-core-balance-spec.md](../specs/2026-12-23-mua-vang-core-balance-spec.md)
- UI & L10n: [2026-12-23-mua-vang-ui-l10n-spec.md](../specs/2026-12-23-mua-vang-ui-l10n-spec.md)
- QA & Release: [2026-12-23-mua-vang-qa-release-spec.md](../specs/2026-12-23-mua-vang-qa-release-spec.md)

**Cập nhật chỉ đạo của Chủ (2026-12-23 03:06):** Chủ đã yêu cầu **tự triển khai luôn, không chờ duyệt** và báo mốc kế hoạch cho điều phối viên để bố trí reviewer độc lập; không push, merge hoặc phát hành công khai.

## Global Constraints

- `Assets/_Project/Scripts/Core/Game.Core.asmdef` giữ `"noEngineReferences": true`; cấm tuyệt đối `UnityEngine` trong `Core/`.
- Luồng 1 chiều: `UI → GameSession → EconomyEngine → (Balance, Events, Models, DeterministicRandom)`; UI chỉ đọc `GameStateSnapshot`/`MonthReportSnapshot`/`CostEstimate`.
- `DeterministicRandom`: FNV-1a 32-bit UTF-16 + xorshift32 (`<<13`, `>>17`, `<<5`, `0 → 1u`). Seed RNG = `"{Balance.RulesetVersion}_{Seed}"`, không chứa `StudentId`. Đúng **19 lần rút/tháng**.
- `Balance.RulesetVersion = "v2.3.0"`, `RulesetHash` SHA-256 12 hex viết hoa bao phủ toàn bộ hằng số, ngưỡng hạng/biên, `Calendar`, `Events.All`, `RuleFormulaId`.
- `StudentId`: `^[A-Za-z0-9]{1,20}$`; `Seed`: `^[A-Za-z0-9]{1,16}$`; chuẩn hóa 1 lần, giữ số `0` đầu; replay 7 ký tự/tháng, bước `0.1`, giới hạn độ dài `256`, tách `ReplayMode.Draft` vs `ReplayMode.Submission`.
- Chỉ tiêu cân bằng trên **C# `.NET 8`** (KHÔNG dùng Python thay C#) cho `480 × 200` (`0–199`) và `2.000` seed mới (`20000–21999`): `Random < 15%`, `best fixed 35–50%` (0 fixed `≥ 50%`), `Adaptive 70–85%`.
- Mọi text qua `Localization.T/F` + `loc.txt` đủ `key|vi|en|zh` (UTF-8 không BOM); font tĩnh `NotoSansSC-Regular.ttf` + `OFL.txt` → `MuaVang-SDF.asset` (`0` glyph thiếu qua `GlyphCheck`); WCAG AA `≥ 4.5:1`, vùng bấm `≥ 44×44 px` trên `1920×1080`, `richText = false` trên dữ liệu nhập/mã.
- Cấm tắt Microsoft Defender / Windows Application Control (WDAC status = `2` trên máy hiện tại) / SmartScreen.
- Tách bạch kiểm thử bot (`Tools/Sim`) khỏi playtest người thật (`≥ 8` người mới). Không push, merge hoặc phát hành công khai.

## Review Focus

1. **Chưa có Unity Editor / `.NET SDK 8` và WDAC chặn thực thi DLL (`0x800711C7`) trên máy hiện tại:** kế hoạch cấm bypass và cấm đổi vĩnh viễn `TargetFramework` sang `net10.0` hoặc lấy Python làm bằng chứng C#; mọi bước bị chặn phải dừng tại gate hợp lệ, ghi rõ log + hash và escalations lên điều phối/IT. → Test & gate ở **Env Plan Task 1–2**.
2. **Mất đồng bộ giữa `EstimateCosts`, `Resolve`, `ReplayCodec` và `loc.txt` khi đổi `v2.2.1 → v2.3.0`:** cần kiểm chéo 10 fixture, đối chiếu số hằng trong `loc.txt` qua `LocChecks`, và kiểm bất biến dòng tiền `<= 1e-9` mọi tháng. → Test ở **Core Plan Task 3–5**, **Balance Plan Task 1–2**, **L10n Plan Task 1**.
3. **Bằng chứng giả hoặc "test xanh rỗng" (`Accepted == 0`, thua trước T12, Python thay C#, bot thay playtest người thật):** mọi test doanh thu/T12/8 sự kiện bắt buộc ép seed thật, có mutation test cho `ReplayAssert`, tách `QA/Playtest.md` cho người thật. → Test ở **Balance Plan Task 1–4**, **QA Plan Task 4**.
4. **Hồi quy UX/Accessibility khi dựng `Gameplay.unity` (double-submit, nhầm kỳ, rect chiều cao âm, `EndGameView` che `LanguageBar`, tràn `21:9`, mất glyph VI/EN/ZH):** khóa bằng PlayMode tests + `GlyphCheck` + ma trận chụp `5 kích thước × 3 ngôn ngữ`. → Test ở **L10n Plan Task 4**, **UI Plan Task 1–5**.
5. **Chạm file xung đột khi chạy nhiều agent song song hoặc bỏ sót review độc lập:** mỗi làn song song sở hữu danh sách file rời nhau hoàn toàn; mọi task có reviewer độc lập mới, reviewer toàn nhánh, EGM & `ponytail-audit` gate trước Go/No-Go. → Kiểm theo **Sơ đồ làn song song & Bảng điều phối** bên dưới.

---

## 1. Danh sách Plan con & Tổng hợp Task (6 Plan con · 26 Task)

| # | Plan con | Số task | Phạm vi file sở hữu chính (không giao nhau) | Ước lượng giờ |
|---|---|---:|---|---:|
| P0 | [2026-12-23-mua-vang-env-unity-setup.md](2026-12-23-mua-vang-env-unity-setup.md) | 3 | `global.json`, `.gitignore`, `Tools/EnvCheck/`, `ProjectSettings/`, `Packages/`, `QA/EnvBaseline.md` | 6–10 h |
| P1A | [2026-12-23-mua-vang-core-replay.md](2026-12-23-mua-vang-core-replay.md) | 5 | `Assets/_Project/Scripts/Core/*`, `Tools/Tests/CoreContractTests.cs` | 13–14 h |
| P1B | [2026-12-23-mua-vang-balance-sim-tests.md](2026-12-23-mua-vang-balance-sim-tests.md) | 4 | `Tools/Shared/ReplayAssert.cs`, `Tools/Tests/{Program,TeacherVerifyCli}.cs`, `Tools/Tests/Fixtures/`, `Tools/Sim/*`, `QA/BalanceReport-*` | 9–12 h |
| P2 | [2026-12-23-mua-vang-l10n-font.md](2026-12-23-mua-vang-l10n-font.md) | 4 | `Tools/Tests/LocChecks.cs`, `Assets/_Project/Resources/loc.txt`, `Assets/_Project/Scripts/UI/Localization.cs`, `Assets/_Project/Editor/{LocCharsetExporter,GlyphCheck}.cs`, `Assets/_Project/Fonts/*` | 8–10 h |
| P3 | [2026-12-23-mua-vang-ui-gameplay.md](2026-12-23-mua-vang-ui-gameplay.md) | 5 | `Assets/_Project/Scenes/Gameplay.unity`, `Assets/_Project/Scripts/UI/{GoldenSeasonView,UITheme,SparklineChart,MonthReportView,EndGameView,HelpPopup,DebugGameView}.cs`, `Assets/_Project/Tests/*` | 25–30 h |
| P4 | [2026-12-23-mua-vang-qa-release.md](2026-12-23-mua-vang-qa-release.md) | 5 | `Assets/_Project/Editor/{FixtureVerifier,BuildScripts}.cs`, `README.md`, `HUONG-DAN.txt`, `QA/{CrossPlatformFixtures,ReleaseWin64,ReleaseWebGL,Playtest,TeacherGradingDryRun,Matrix,ReleaseChecklist,RollbackRunbook}.*`, `Builds/` | 16–24 h |
| **Tổng** | **1 Master + 6 Plan con** | **26** | *(đã bao gồm rà soát/viết test + báo cáo; chưa tính chờ IT/tuyển người chơi/host Mac)* | **77–100 h** |

*(Đối chiếu `Bao-cao.md` §5 ước lượng 68–104 h + 6–12 h nếu dựng host WebGL — khớp chặt trong biên.)*

---

## 2. Sơ đồ phụ thuộc & Làn chạy song song an toàn

```mermaid
flowchart LR
    P0T1["P0.T1: .NET 8 + WDAC"] --> P1A["P1A: Core & Replay (T1→T5)"]
    P0T1 --> P0T3["P0.T3: .gitignore + Clean clone"]
    P0T2["P0.T2: Unity 2D URP lock"] --> P0T3
    P1A --> P1B["P1B: ReplayAssert + Tests + Sim C# (T1→T4)"]
    P1A --> P2T1["P2.T1–T2: LocChecks + loc.txt v2.3.0"]
    P2T1 --> P2T3["P2.T3–T4: Charset + NotoSansSC + TMP SDF + GlyphCheck"]
    P0T2 --> P2T3
    P1A --> P3["P3: Gameplay.unity + uGUI (T1→T5)"]
    P2T3 --> P3
    P1B --> P4T1["P4.T1: 10-Fixture Cross-Runtime"]
    P3 --> P4T1
    P4T1 --> P4T2["P4.T2: Win64 Mono ZIP QA"]
    P4T1 --> P4T3["P4.T3: WebGL HTTPS Mac QA"]
    P4T2 --> P4T4["P4.T4: Playtest ≥8 người + Teacher Batch"]
    P4T3 --> P4T4
    P4T4 --> P4T5["P4.T5: README + Matrix + Rollback + Go/No-Go"]
```

### Quy tắc chạy song song (CHỈ song song khi tập file KHÔNG giao nhau)
- **Cặp song song 1:** `P0.T1` (`.NET 8`/`global.json`) ∥ `P0.T2` (Unity 2D URP/`ProjectSettings/`/`Packages/`).
- **Cặp song song 2 (sau khi `P1A.T3` hoàn tất `Balance`/`Events`):** `P1A.T4–T5` (`EconomyEngine.cs`) ∥ `P2.T1–T2` (`LocChecks.cs`, `loc.txt`, `Localization.cs`). *(Lưu ý: `P1A.T1` cũng sửa `Tools/Tests/Program.cs` nên bắt buộc hoàn tất `P1A.T1` trước `P2.T1`, và xếp `P2.T1` nối sau `P1B.T2` khi chạm `Program.cs`.)*
- **Cặp song song 3 (sau khi `P1A.T5` hoàn tất):** `P1B.T1–T4` (`Tools/Shared`, `Tools/Sim`, `Tools/Tests`) ∥ `P2.T3–T4` (`Assets/_Project/Editor`, `Assets/_Project/Fonts`).
- **Cặp song song 4 (sau `P4.T1` hoàn tất):** `P4.T2` (Win64 Mono ZIP) ∥ `P4.T3` (WebGL Mac) *(nếu dùng 2 build machine/workspace riêng)*.
- **Cấm song song:** hai worker cùng sửa `Assets/_Project/Scenes/Gameplay.unity`, `GoldenSeasonView.cs`, `Tools/Tests/Program.cs`, hoặc `EconomyEngine.cs`.

---

## 3. Ma trận Yêu cầu → Plan / Task → Test → Bằng chứng

| Yêu cầu (Đề bài & Audit) | Plan / Task | Test kiểm chứng | Bằng chứng bắt buộc |
|---|---|---|---|
| Khởi tạo Unity 2D URP & khóa Editor/packages (audit #17) | P0.T2, P0.T3 | Batchmode compile 0 lỗi + clean clone check | `ProjectSettings/ProjectVersion.txt`, `Packages/packages-lock.json`, `Logs/init-check.log` |
| `.NET 8` + xử lý blocker Application Control hợp lệ (audit #17) | P0.T1 | `Tools/EnvCheck/check_env.ps1` (exit `0` hoặc `2` + IT escalation) | `global.json`, `QA/EnvBaseline.md`, stdout `.NET 8` (hoặc biên bản `0x800711C7`) |
| Core thuần C#, luồng 1 chiều, snapshot bất biến | P1A.T1–T5 | `Game.Core.asmdef` `noEngineReferences: true`, nhóm `Immutability_*` | Log `Tools/Tests` pass, grep 0 `UnityEngine` trong `Core/` |
| Chuẩn hóa MSSV/Seed 1 lần, giữ số `0` đầu (audit #1) | P1A.T1 | `Token_PreserveLeadingZeros`, `Token_Reject*`, `Session_RejectBadSeed` | Log `Tools/Tests` pass |
| Replay nháp vs nộp, chặn gian lận/lượt thừa/rich text (audit #2) | P1A.T2 | `Replay_Sub_Reject*`, `VerifySub_RejectWrongStudentId`, `InspectVersion_LegacyV221` | Log `Tools/Tests` pass |
| `RulesetVersion = v2.3.0` & `RulesetHash` phủ toàn bộ rule (audit #13) | P1A.T3, P4.T1 | `Balance_HashDiffersFromV221`, kiểm chéo 10 fixture | Hash `v2.3.0` trùng trên `.NET 8`/Editor/Player (`QA/CrossPlatformFixtures.md`) |
| 19 lần rút RNG, không dùng `StudentId`, `FarmerTrust` (audit #5) | P1A.T4 | `Resolve_DifferentMssvSameResult`, `Resolve_ZeroCont_NoScoreChange` | Log `Tools/Tests` pass + `loc.txt` `seed_hint` |
| Tài chính 4 bước, phá sản trước doanh thu, `n=0`, `Q=90`, `18t/2,7t` (audit #3, #4, #6, #7) | P1A.T4 | `Resolve_Bankrupt_UnsettledZeroRevenue`, `CashBridge_S*_M*`, `Resolve_OffGradeKgExact`, `Resolve_SeaFarmTestAddsDelayAndLoss` | Log `Tools/Tests` sai số `< 1e-9` + đối chứng seed 1 T1 |
| 12 tháng / 3 hồi / 8 sự kiện / 5 KPI / 2 đầu tư / ngưỡng thắng-thua-hạng (audit #14) | P1A.T3–T5, P1B.T2 | `Balance_CalendarExactTable`, `Events_All8TriggeredWithin200Seeds`, `Rank_Boundary_*`, `T12_ReachedAndNotSkipped` | Log `Tools/Tests` pass |
| `EstimateCosts` đồng nhất, cảnh báo đồng thời + nợ xấu nhất (audit #9) | P1A.T5, P3.T2 | `Estimate_UsesPlannedLoadNotPrevious`, `ForecastBox_ShowsOverloadAndStressDebtSimultaneously` | Log `Tools/Tests` + `Logs/dash-green.xml` |
| Comparator chung, NaN guard, mutation test, CLI giảng viên (audit #12) | P1B.T1, P1B.T2 | `ReplayAssert_CatchesMutatedTotalProfit`, `ReplayAssert_CatchesNaN`, `--verify-code` | Log `Tools/Tests` + stdout CLI `VALID`/`INVALID` |
| Kiểm balance **C#** `480×200` + `2.000` seed mới, chống áp đảo, Wilson CI, Python ≠ C# (audit #16) | P1B.T3, P1B.T4 | `--offset 0 --count 200 --assert-targets`, `--offset 20000 --count 2000 --assert-targets`, `Stats_MedianOf0To199Is995` | `QA/BalanceReport-v2.3.0.md` + 2 CSV C# `.NET 8` |
| `loc.txt` VI/EN/ZH (168+ key), `LocChecks`, escape `\n` (audit #15) | P2.T1, P2.T2 | `Loc_Reject*`, `Loc_ProjectFileValid` (`0` lỗi) | `Assets/_Project/Resources/loc.txt`, `QA/LocReview.md` |
| Font tĩnh `NotoSansSC-Regular.ttf` + `OFL.txt` + TMP SDF + `GlyphCheck` (audit #11) | P2.T3, P2.T4 | `LocCharsetExporter` NFC + `GlyphCheck.RunCli` (`0` missing) | `QA/FontManifest.md`, `Logs/glyph-green.log` |
| 1 scene `Gameplay.unity`, `EventSystem` chuẩn, 4 panel uGUI + TMP (audit #8, #10, #11, #18, #19) | P3.T1–T5 | `SceneWiringTests`, `DashboardBehaviorTests`, `MonthReportViewTests`, `EndAndPopupTests`, `SparklinePerfTests` | 5 file `Logs/*-green.xml`, grep 0 chuỗi cứng |
| Visual, WCAG AA ≥4.5:1, nút ≥44px, Tab/focus, 5×3 kích thước × ngôn ngữ | P3.T1, P3.T4, P3.T5 | `UITheme_MeetsWcagAA_Contrast`, kiểm mắt 15 khung | `QA/UxVisualAudit.md` + `QA/screenshots/` |
| Sư phạm 5–10 phút, T1/T5/T12, giảng viên kiểm mã & rubric 4/3/3 | P3.T2–T4, P4.T4 | `--verify-batch` + ≥8 người thật không trợ giúp | `QA/Playtest.md` (ẩn danh), `QA/TeacherGradingDryRun.md` |
| QA Windows Mono ZIP (2 máy sạch, offline, Defender, path có dấu) | P4.T2 | Quét Defender + chơi thắng/F + copy mã trên 2 máy | `Builds/Release/SHA256SUMS.txt`, `QA/ReleaseWin64.md` |
| QA WebGL HTTPS cho Mac (MIME `application/wasm`, Safari/Chrome Mac thật) | P4.T3 | `curl -sI` headers + kiểm Safari/Chrome Mac thật | `QA/ReleaseWebGL.md` (hoặc `DEFERRED_PENDING_MAC_HOST`) |
| Phát hành, hướng dẫn `HUONG-DAN.txt`, `README.md`, Rollback ≤15 phút | P4.T5 | Diễn tập `--verify-code` mã cũ `v2.2.1` + hash ZIP | `README.md`, `HUONG-DAN.txt`, `QA/Matrix.csv`, `QA/ReleaseChecklist.md`, `QA/RollbackRunbook.md` |

---

## 4. Quy trình điều phối nhiều agent (Helium High mặc định)

### Vai trò & mô hình mặc định
- **Coordinator (Điều phối):** giữ DAG phụ thuộc, phân bổ làn song song không đụng file, mở gate EGM/`ponytail-audit`/reviewer, tổng hợp báo cáo và escalation lên Chủ khi bế tắc.
- **Implementer (`gemini-helium`, effort `high`):** nhận **đúng 1 task**, đọc brief độc lập + spec tương ứng, làm nghiêm ngặt theo **TDD** (đỏ → chạy fail → sửa tối thiểu theo `ponytail` → chạy xanh → commit trong worktree), trả về diff + bằng chứng stdout.
- **Task Reviewer độc lập MỚI (`gemini-helium`, effort `high`):** **không** dùng lại implementer; context mới chỉ đọc spec + task brief + git diff + log test. Kiểm đúng phạm vi cấm, không hạ chuẩn, không có test xanh rỗng, không hardcode/leak/bloat. Ra phán quyết `APPROVE` hoặc `REJECT` (kèm danh sách lỗi cụ thể có file:dòng và bước tái hiện).
- **Whole-Branch Reviewer (`gemini-helium`, effort `high`):** sau khi xong cả 6 plan con (trước `P4.T5` Go/No-Go), rà soát toàn bộ `git diff 1595fa1..HEAD`, kiểm tính nhất quán kiến trúc, bảo mật, determinism, `loc.txt`, `UITheme`, và tính trung thực của toàn bộ `QA/*.md`.

### Các Gate chất lượng bắt buộc
1. **EGM Goldfish Gate:** Sau khi hoàn thiện spec/plan (và trước khi đóng gói phát hành), nếu được cấp phép khởi chạy reviewer cô lập: chạy `egm-review` (`egm-codebase-details`, `egm-design`, `egm-implementation-readiness`, `egm-zoom-out`) → tổng hợp phát hiện; ghi rõ **nếu chưa chạy** (như phiên lập kế hoạch hiện tại bị cấm subagent → trạng thái `PENDING EGM GOLDFISH`).
2. **`ponytail-audit` Gate:** Chạy sau `P1B` (kiểm Core/Sim) và sau `P3` (kiểm UI) để cắt bloat/mã chết/lặp logic trước khi vào QA đóng gói.
3. **TDD / Debugging / Verification Gate:** Mọi sửa lỗi bắt buộc đi theo skill `test-driven-development`, `systematic-debugging`, `verification-before-completion` — **bằng chứng stdout mới nhất trước mọi tuyên bố pass**.

### Chu trình xử lý lỗi (lặp đến hết lỗi đã biết)
```text
Phát hiện lỗi (từ test / reviewer / playtest)
  → Tái hiện chính xác (đầu vào, seed, replay code, kích thước màn hình, log gốc)
  → Bổ sung spec (nếu thiếu/mờ) + viết regression test FAIL đỏ
  → Giao implementer sửa tối thiểu đúng nguyên nhân gốc (không vá triệu chứng)
  → Chạy lại toàn bộ test liên quan + xác nhận xanh
  → Giao reviewer độc lập MỚI kiểm lại diff + bằng chứng
  → Hết lỗi đã biết (0 P0/P1/P2 mở nghiêm trọng) → mới mở khóa task kế tiếp
```

### Quy tắc không hạ chuẩn & Escalation khi bế tắc
- **Không hạ chuẩn:** cấm xóa/skip test, cấm nới sai số `1e-9`, cấm hạ khoảng cân bằng (`35–50%`, `70–85%`, `<15%`), cấm thay C# bằng Python, cấm thay playtest người thật bằng AI/bot, cấm tắt WDAC/Defender.
- **Escalation khi bế tắc:** sau **2 vòng** sửa-review liên tiếp không hội tụ, hoặc gặp blocker hạ tầng ngoài quyền (WDAC `0x800711C7`, thiếu SDK 8/Unity/Mac/HTTPS host/người chơi thật, mâu thuẫn quyết định mở #1–#10) → gửi `escalation` lên Coordinator/Chủ kèm: lỗi nguyên văn, 2 giả thuyết đã thử, bằng chứng hash/log, và phương án hợp lệ cần chọn.

---

## 5. Quyết định còn mở & Trạng thái Gate hiện tại

Chi tiết đầy đủ 10 quyết định mở nằm tại [2026-12-23-mua-vang-release-spec.md](../specs/2026-12-23-mua-vang-release-spec.md) §5:
1. Tên version `v2.3.0` (mặc định triển khai tạm `v2.3.0` theo chỉ đạo tự triển khai).
2. Mẫu MSSV/Seed (`^[A-Za-z0-9]{1,20}$` / `^[A-Za-z0-9]{1,16}$`).
3. Điểm `Compliance`/`FarmerTrust`/`BuyerTrust` ở lượt `Bankrupt` bước 2 (mặc định khớp `final.py`, có thể chỉnh sau nếu Chủ đổi ý).
4. `15%` hàng dạt tính trên `18 tấn` (`2,7 tấn/lô` ngoài cont).
5. Bỏ 3 dòng `Notes` rỗng (`ponytail`).
6. Giữ `FarmerTrust < 75` đổi xác suất bẻ kèo + cập nhật `seed_hint`.
7. Kênh phát hành: Mono ZIP chính, WebGL HTTPS phụ cho Mac.
8. Rubric giảng viên `4/3/3` tách khỏi rank + chờ người bản ngữ duyệt EN/ZH.
9. Đường chạy `.NET 8` hợp lệ khi WDAC Enforced (`2`).
10. Nhánh Unity Editor (`2022.3.62f2` LTS+ vs `6000.x`).

### Báo cáo bàn giao giai đoạn Kế hoạch (trước khi tự chuyển sang thực thi)
- **Đã hoàn tất:** 4 spec + 1 master plan + 6 plan con (26 task), 100% có header `writing-plans`, `Global Constraints`, `Review Focus` 5 ca + test, interface cụ thể, TDD 5 bước, tiêu chí từ chối và bằng chứng.
- **Môi trường thực tế đã kiểm:** `.NET SDK 10.0.404` hệ thống + SDK tạm **`8.0.428`** tại `%LOCALAPPDATA%\Temp\MuaAudit-d5dcc73a\sdk` (biên dịch `Tests.csproj`/`Sim.csproj` **0 Warning / 0 Error**, nhưng WDAC `Enforced=2` chặn chạy `Tests.dll` với `0x800711C7`), Unity Hub/Editor chưa cài ở đường dẫn mặc định, Python `3.12.10`.
- **Follow-up sau ship `v2.3.0`:** Đồng bộ `C:/Users/ducan/.orca/bots/ngan-beo/skills/durian-sim-unity/SKILL.md` và `references/` từ `v2.2.1` lên `v2.3.0`.
- **Chuyển pha thực thi:** Theo chỉ đạo mới `msg_58428a586789` của Chủ, báo điều phối viên mốc hoàn thành kế hoạch để bố trí review độc lập, đồng thời bắt đầu thực thi các task **khả thi trong worktree hiện tại** (mặc định `executing-plans` + TDD, trung thực ghi nhận mọi chặn WDAC/Unity/Mac/người thật).
