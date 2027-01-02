# Mùa Vàng Xuyên Biên Giới — Core, Replay & Financial Engine Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Nâng cấp Core thuần C# lên `v2.3.0`, xử lý dứt điểm các lỗi P0/P1 về seed, xác thực nộp bài replay, phá sản trước doanh thu, tháng trống `n=0`, công thức 18 tấn/`Q=90`, cầu nối dòng tiền 4 bước, `RulesetHash` phủ toàn diện, và `EstimateCosts` kèm kịch bản xấu.

**Architecture:** Giữ nguyên kiến trúc 1 chiều `UI → GameSession → EconomyEngine → (Balance, Events, GameModels, DeterministicRandom)` với `Game.Core.asmdef` có `noEngineReferences: true`. Tách hàm validate token 1 lần (`TokenValidation`), tách `ReplayMode.Draft` vs `ReplayMode.Submission` trong `ReplayCodec`, mở rộng `MonthReport`/`MonthReportSnapshot` và `CostEstimate` mà không đưa chuỗi ngôn ngữ hay tham chiếu Unity vào Core.

**Tech Stack:** C# 9 (`net8.0`), `System.Security.Cryptography.SHA256`, `System.Text.RegularExpressions`, `Game.Core.asmdef` (`noEngineReferences: true`).

**Spec:** [2026-12-23-mua-vang-core-balance-spec.md](../specs/2026-12-23-mua-vang-core-balance-spec.md) · [2026-12-23-mua-vang-release-spec.md](../specs/2026-12-23-mua-vang-release-spec.md)

## Global Constraints

- `Assets/_Project/Scripts/Core/Game.Core.asmdef` giữ `"noEngineReferences": true`. Cấm `UnityEngine` trong `Core/`.
- `DeterministicRandom`: FNV-1a 32-bit UTF-16 char + xorshift32 (`<<13`, `>>17`, `<<5`, trạng thái `0 → 1u`). Seed = `"{Balance.RulesetVersion}_{Seed}"`, không chứa `StudentId`. Luôn rút đúng **19 số/tháng**.
- `Balance.RulesetVersion = "v2.3.0"`, `RulesetHash` SHA-256 12 hex viết hoa bao phủ toàn bộ hằng số, ngưỡng hạng/biên, `Calendar`, `Events.All`, `RuleFormulaId`.
- `StudentId`: regex `^[A-Za-z0-9]{1,20}$`; `Seed`: regex `^[A-Za-z0-9]{1,16}$`; chuẩn hóa 1 lần, giữ số `0` đầu.
- Replay 7 ký tự/tháng, bước `0.1`, giới hạn tổng độ dài `256` trước `Split`.
- Sai số bất biến dòng tiền `<= 1e-9` trên mọi tháng đã tất toán.

## Review Focus

1. **Seed/MSSV có khoảng trắng, `-`, `|`, xuống dòng, `<script>`, hoặc số `0` đầu (`"001"` vs `"1"`):** phải ném `ArgumentException` với mã lỗi tường minh ngay tại `GameSession` / `FormatException` tại `ReplayCodec`, và `"001"` phải round-trip nguyên văn khác `"1"`. → Test ở **Task 1, Step 1**.
2. **Mã replay nộp bài gian lận hoặc dư lượt (`v2.3.0|HASH|SV|1|`, `9AF0D00` ở T1, cờ mua kho lần 2, thêm lượt sau phá sản):** chế độ `ReplayMode.Submission` phải ném `FormatException` (tuyệt đối không lọt `InvalidOperationException`), trong khi quá tải hợp lệ (`5` khi công suất `4`) và kết thúc `F` hợp lệ phải PASS. → Test ở **Task 2, Step 1**.
3. **Phá sản ở bước chi với `PeakDebt = 4.0001` vs đúng `4.0`:** ở `4.0` vẫn chơi tiếp và ghi doanh thu; ở `4.0001` phải đặt `Unsettled = true`, `Revenue = 0`, `ExportSales = 0`, `SalvageRecovery = 0`, `OffGradeRevenue = 0`, `Repaid = 0`, `Outcome = Outcome.Bankrupt`, không cho gọi `Play` lần nữa. → Test ở **Task 4, Step 1**.
4. **Tháng trống `n = 0` hoặc tất cả bị từ chối tại vườn (`Accepted == 0`):** vẫn rút đúng 19 số RNG, chỉ tính chi cố định/lãi/CAPEX/công nợ; `n=0` không đổi `Compliance`/`FarmerTrust`/`BuyerTrust`; `Accepted==0` không đổi `BuyerTrust`. → Test ở **Task 4, Step 1**.
5. **T12 cùng lúc vi phạm `PHC < 20` và `Profit >= 4.0` hoặc `Profit = 3.999` vs `4.0`:** `Outcome.LicenseRevoked` (`Rank = "F"`) phải ưu tiên trước `Completed`; `3.999` phải là `"C"`, `4.0` phải là `"B"`, `5.0` là `"A"`, `6.0` + `PHC 79` là `"A"`, `6.0` + `PHC 80` là `"S"`. → Test ở **Task 3, Step 1** & **Task 5, Step 1**.

---

### Task 1: Chuẩn hóa Token 1 lần (`TokenValidation`) — Audit #1

**Brief độc lập:** Loại bỏ cơ chế cắt/sửa token hai lần của `GameSession.SanitizeToken`. Tạo lớp `TokenValidation` trong Core kiểm tra nghiêm ngặt `StudentId` (`^[A-Za-z0-9]{1,20}$`) và `Seed` (`^[A-Za-z0-9]{1,16}$`), giữ nguyên số `0` đầu, cấm ký tự điều khiển/`|`/`-`/`<`/`>`/khoảng trắng. Mọi lỗi đều ném `ArgumentException` có `ParamName` và enum `TokenError`.

**Files:**
- Create: `Assets/_Project/Scripts/Core/TokenValidation.cs`
- Modify: `Assets/_Project/Scripts/Core/GameSession.cs`
- Test: `Tools/Tests/CoreContractTests.cs` (gọi tạm từ `Tools/Tests/Program.cs`)

**Interfaces:**
- Consumes: Không.
- Produces:
  - `public enum TokenError { None, Empty, TooLong, InvalidChar }`
  - `public static class TokenValidation`
    - `public const int MaxStudentIdLength = 20;`
    - `public const int MaxSeedLength = 16;`
    - `public static TokenError ValidateStudentId(string value)`
    - `public static TokenError ValidateSeed(string value)`
    - `public static string RequireValidStudentId(string value)`
    - `public static string RequireValidSeed(string value)`
  - `GameSession(string studentId, string seed)` gọi `RequireValidStudentId` / `RequireValidSeed` đúng 1 lần; xóa `SanitizeToken`.

**Dependency:** Env Plan Task 1 (chạy được `dotnet run --project Tools/Tests`).  
**Người phụ trách:** Worker Helium High (Core Engineer).  
**Thời gian ước tính:** 2 giờ.  
**Phạm vi cấm:** Không đổi `DeterministicRandom.cs`, không đổi `EconomyEngine.cs`, không thêm `UnityEngine`.

- [ ] **Step 1: Write the failing test**

Thêm các ca kiểm vào `Tools/Tests/CoreContractTests.cs`:
```csharp
Check("Token_PreserveLeadingZeros", TokenValidation.RequireValidStudentId("001") == "001" && TokenValidation.RequireValidSeed("001") == "001");
Check("Token_LeadingZerosDistinctInRng", new GameSession("SV1", "001").Seed != new GameSession("SV1", "1").Seed);
Check("Token_RejectEmpty", TokenValidation.ValidateStudentId("") == TokenError.Empty && TokenValidation.ValidateSeed("   ") == TokenError.Empty);
Check("Token_RejectTooLong", TokenValidation.ValidateStudentId(new string('A', 21)) == TokenError.TooLong && TokenValidation.ValidateSeed(new string('1', 17)) == TokenError.TooLong);
for (int i = 0; i < badTokens.Length; i++)
    Check($"Token_RejectInvalid_{i}", TokenValidation.ValidateStudentId(badTokens[i]) == TokenError.InvalidChar);
CheckThrows<ArgumentException>("Session_RejectBadSeed", () => new GameSession("SV001", "- 0"));
CheckThrows<ArgumentException>("Session_RejectDashId", () => new GameSession("SV-01", "1"));
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet run --project Tools/Tests`  
Expected: FAIL compile với lỗi `'TokenValidation' does not exist in the current context`.

- [ ] **Step 3: Implement `TokenValidation.cs` và cập nhật `GameSession.cs`**

Viết `TokenValidation` dùng vòng lặp ký tự ASCII (`'0'..'9'`, `'A'..'Z'`, `'a'..'z'`) thay vì regex phức tạp để rõ ràng và không chấp nhận `\n` cuối chuỗi. Trong `GameSession(string studentId, string seed)`, gán `StudentId = TokenValidation.RequireValidStudentId(studentId); Seed = TokenValidation.RequireValidSeed(seed);` và xóa `SanitizeToken`.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet run --project Tools/Tests`  
Expected: PASS toàn bộ test `Token_*` và `Session_Reject*` (cập nhật tạm `Replay_SanitizedStudentIdAndSeed` ở `Tools/Tests/Program.cs` vì `SV|01-A` giờ bị từ chối có chủ đích).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Scripts/Core/TokenValidation.cs Assets/_Project/Scripts/Core/GameSession.cs Tools/Tests/CoreContractTests.cs Tools/Tests/Program.cs
git commit -m "fix(core): validate student id and seed once without double sanitization"
```

**Tiêu chí từ chối:** Còn gọi `.Replace("-", "")` hoặc `.Trim()` sau validate; chấp nhận `"001"` thành `"1"`; cho lọt ký tự `<` hoặc `\n`.  
**Bằng chứng bàn giao:** Diff sạch `TokenValidation.cs` + `GameSession.cs` và log PASS đầy đủ các ca `Token_*`.

---

### Task 2: Tách `ReplayMode.Draft` / `ReplayMode.Submission` & Chống mã nộp giả — Audit #2

**Brief độc lập:** Sửa `ReplayCodec.cs` để: giới hạn độ dài `256` ký tự trước `Split`, cấm ký tự điều khiển/`<`/`>`, ghi nguyên văn token hợp lệ không gọi `SanitizeToken`, thêm `ReplayMode.Draft` và `ReplayMode.Submission` kiểm chặt `Containers <= MaxContainers`, cờ đầu tư theo `CanInvest*`, cấm lượt sau khi `Outcome != Playing` (ném `FormatException`), bắt buộc kết thúc hợp lệ ở `Submission`, thêm `InspectVersion` & `VerifySubmission` phục vụ giảng viên.

**Files:**
- Modify: `Assets/_Project/Scripts/Core/ReplayCodec.cs`
- Test: `Tools/Tests/CoreContractTests.cs`

**Interfaces:**
- Consumes: `TokenValidation.RequireValidStudentId`, `TokenValidation.RequireValidSeed`, `Balance.RulesetVersion`, `Balance.RulesetHash`, `Balance.Months`, `GameSession`.
- Produces:
  - `public enum ReplayMode { Draft, Submission }`
  - `public sealed class ReplayVerificationResult { public bool IsValid { get; } public string ErrorCode { get; } public string Message { get; } public string DetectedVersion { get; } public GameSession Session { get; } }`
  - `public const int MaxReplayLength = 256;`
  - `public static float Snap(float share)` *(giữ nguyên signature cho UI/Core)*
  - `public static string Encode(string id, string seed, IReadOnlyList<Decision> history)`
  - `public static string InspectVersion(string code)`
  - `public static GameSession Replay(string code, ReplayMode mode = ReplayMode.Draft)`
  - `public static ReplayVerificationResult VerifySubmission(string code, string expectedStudentId = null, string expectedSeed = null)` *(danh mục `ErrorCode` chuẩn xem `core-balance-spec.md` §3)*

**Dependency:** Task 1.  
**Người phụ trách:** Worker Helium High (Core Engineer).  
**Thời gian ước tính:** 3 giờ.  
**Phạm vi cấm:** Không đổi format 7 ký tự/tháng, không tự sửa/cắt bớt container vượt biên khi decode `Submission`, không throw `InvalidOperationException` khi decode lượt sau phá sản.

- [ ] **Step 1: Write the failing test**

```csharp
string hdr = $"{Balance.RulesetVersion}|{Balance.RulesetHash}|001|001|";
CheckThrows<FormatException>("Replay_Sub_RejectEmptyHistory", () => ReplayCodec.Replay(hdr, ReplayMode.Submission));
CheckThrows<FormatException>("Replay_Sub_RejectOverMaxContainers", () => ReplayCodec.Replay(hdr + "9AF0D00", ReplayMode.Submission));
CheckThrows<FormatException>("Replay_Sub_RejectDuplicateCold", () => ReplayCodec.Replay(hdr + "2AF0D10-2AF0D10", ReplayMode.Submission));
CheckThrows<FormatException>("Replay_Sub_RejectLateColdT11", () => ReplayCodec.Replay(hdr + string.Join("-", Enumerable.Repeat("1AF0D00", 10)) + "-1AF0D10", ReplayMode.Submission));
CheckThrows<FormatException>("Replay_Sub_RejectTurnAfterBankrupt", () => ReplayCodec.Replay(hdr + "5AP0D11-1AF0D00", ReplayMode.Submission));
CheckThrows<FormatException>("Replay_RejectOverLength", () => ReplayCodec.Replay(hdr + new string('0', 300), ReplayMode.Draft));
CheckThrows<FormatException>("Replay_RejectControlChar", () => ReplayCodec.Replay(hdr + "1AF0D00\n", ReplayMode.Draft));
CheckThrows<FormatException>("Replay_RejectRichTextTag", () => ReplayCodec.Replay($"{Balance.RulesetVersion}|{Balance.RulesetHash}|<b>SV</b>|1|1AF0D00", ReplayMode.Draft));
var busted = ReplayCodec.Replay(hdr + "5AP0D11", ReplayMode.Submission);
Check("Replay_Sub_AllowValidEarlyF", busted.State.Outcome == Outcome.Bankrupt && busted.Rank() == "F");
var draftOk = ReplayCodec.Replay(hdr + "3AP0C00", ReplayMode.Draft);
Check("Replay_Draft_AllowSingleTurn", draftOk.Reports.Count == 1 && draftOk.StudentId == "001" && draftOk.Seed == "001");
var mismatchId = ReplayCodec.VerifySubmission(hdr + "5AP0D11", expectedStudentId: "002", expectedSeed: "001");
Check("VerifySub_RejectWrongStudentId", !mismatchId.IsValid && mismatchId.ErrorCode == "ID_MISMATCH");
Check("InspectVersion_LegacyV221", ReplayCodec.InspectVersion("v2.2.1|B5647C7D29BA|SV|1|3AP0C00") == "v2.2.1");
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet run --project Tools/Tests`  
Expected: FAIL compile với lỗi `'ReplayMode' does not exist`.

- [ ] **Step 3: Implement `ReplayCodec.cs`**

Kiểm tra theo thứ tự: null/rỗng → `code.Length > MaxReplayLength` → cấm ký tự `< 0x20`, `0x7F`, `<`, `>` → `Trim`? (chỉ từ chối khoảng trắng/newline đầu cuối hoặc `Trim` trước khi check độ dài: từ chối `\r`/`\n` trực tiếp, chỉ `Trim(' ')` nếu cần; an toàn nhất là cấm mọi ký tự trắng ngoài chuẩn trong header) → `Split('|')` phải đúng 5 phần → check `Version`, `RulesetHash`, `TokenValidation` → duyệt lượt: kiểm `state.Outcome == Outcome.Playing` (nếu không ném `FormatException`), check độ dài 7, parse 7 ký tự, ở `Submission` check `Containers <= state.MaxContainers`, `BuyColdStorage => CanInvestColdStorage`, `ExpandPlant => CanInvestExpandPlant`, và sau vòng lặp `Submission` bắt buộc `state.Outcome != Outcome.Playing`. `VerifySubmission` bọc `Replay(..., Submission)` và so khớp `expectedStudentId`/`expectedSeed` (Ordinal).

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet run --project Tools/Tests`  
Expected: PASS toàn bộ test `Replay_*`, `VerifySub_*`, `InspectVersion_*`.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Scripts/Core/ReplayCodec.cs Tools/Tests/CoreContractTests.cs
git commit -m "feat(core): add draft and strict submission replay validation"
```

**Tiêu chí từ chối:** Chế độ `Submission` còn lọt `InvalidOperationException`, cho qua mã chỉ có header, cho qua `9AF0D00`, hoặc silently bỏ qua cờ đầu tư trễ.  
**Bằng chứng bàn giao:** Log PASS đủ 12 ca kiểm trên.

---

### Task 3: Nâng cấp `Balance.cs`, `Events.cs`, `GameModels.cs` & `RulesetHash` `v2.3.0` — Audit #6, #13, #19

**Brief độc lập:** Chuyển toàn bộ hằng số kinh tế, `Calendar` 12 tháng làm tròn chính xác, 8 sự kiện theo thứ tự cố định và ngưỡng chấm hạng/biên vào `Balance.cs` với `RulesetVersion = "v2.3.0"`. Bổ sung các trường dòng tiền 4 bước (`OpeningCash`, `PriorReceivablesCollected`, `NewDebt`, `PeakDebt`, `CollectedThisMonth`, `Repaid`, `ExportSales`, `SalvageRecovery`, `OffGradeRevenue`, `OffGradeKg`, `DelayDaysExact`, `Unsettled`) vào `MonthReport`/`MonthReportSnapshot`, xóa `Notes` rỗng 3 dòng (ponytail audit #19), và đảm bảo `RulesetHash` bao phủ `RuleFormulaId` cùng toàn bộ ngưỡng mới.

**Files:**
- Modify: `Assets/_Project/Scripts/Core/Balance.cs`
- Modify: `Assets/_Project/Scripts/Core/Events.cs`
- Modify: `Assets/_Project/Scripts/Core/GameModels.cs`
- Modify: `Assets/_Project/Scripts/Core/GameSession.cs` (`Rank()` dùng hằng số `Balance.*`)
- Test: `Tools/Tests/CoreContractTests.cs`

**Interfaces:**
- Consumes: Task 1–2.
- Produces:
  - `Balance.RulesetVersion = "v2.3.0"`, `Balance.RuleFormulaId = "core-v2.3.0-4step-q90-unsettled"`.
  - Hằng số mới: `ColdCost = 2.4`, `ExpandCost = 1.0`, `FixedCostExpanded = 0.39`, `OffGradeFrozen = 0.115`, `LowTrustPenalty = 0.07`, `WinProfitThreshold = 4.0`, `RankAProfit = 5.0`, `RankSProfit = 6.0`, `RankSCompliance = 80`, `ComplianceMin = 20`, `RedLaneCompliance = 50`, `BuyerTrustConsignPenalty = 60`, `BuyerTrustForcedConsign = 40`, `FarmerTrustLowThreshold = 75`, `FreshnessTrustThreshold = 75`, `ExportKgPerContainer = 18000`, `OffGradeKgPerContainer = 2700`, `ReferenceFreshness = 90.0`, `LiquidityWarnRatio = 0.85`.
  - `Events.All` giữ nguyên thứ tự 8 key với `farmer_breach: buyMult 1.09`, `rain_damage: qualityPenalty 12`.
  - `MonthReportSnapshot` thêm đủ trường 4 bước tiền + `OffGradeKg`, `DelayDaysExact`, `Unsettled`, bỏ `Notes`.
  - `CostEstimate` thêm `PlannedLoadPercent`, `StressOutflow`, `StressPeakDebt`, `EstimatedRisk`, `ProjectedQuality`, `BreakEvenLots`, `StressLiquidityWarning`.

**Dependency:** Task 2.  
**Người phụ trách:** Worker Helium High (Core Engineer).  
**Thời gian ước tính:** 2–3 giờ.  
**Phạm vi cấm:** Không đổi thứ tự `Events.All`, không đổi `DeterministicRandom.cs`, không đưa `UnityEngine` vào Core.

- [ ] **Step 1: Write the failing test**

```csharp
Check("Balance_VersionIsV230", Balance.RulesetVersion == "v2.3.0");
Check("Balance_KeyConstantsMatchSpec",
    Math.Abs(Balance.ColdCost - 2.4) < 1e-12 &&
    Math.Abs(Balance.ExpandCost - 1.0) < 1e-12 &&
    Math.Abs(Balance.FixedCostExpanded - 0.39) < 1e-12 &&
    Math.Abs(Balance.OffGradeFrozen - 0.115) < 1e-12 &&
    Math.Abs(Balance.LowTrustPenalty - 0.07) < 1e-12 &&
    Balance.ExportKgPerContainer == 18000 &&
    Balance.OffGradeKgPerContainer == 2700);
Check("Balance_CalendarExactTable",
    Math.Abs(Balance.Calendar[0].Sell - 2.328) < 1e-12 &&
    Math.Abs(Balance.Calendar[5].Sell - 1.187) < 1e-12 &&
    Math.Abs(Balance.Calendar[11].Sell - 2.648) < 1e-12);
Check("Events_V230ValuesAndOrder",
    Events.All.Count == 8 &&
    Events.All[0].Key == "farmer_breach" && Math.Abs(Events.All[0].BuyMult - 1.09) < 1e-12 &&
    Events.All[4].Key == "rain_damage" && Events.All[4].QualityPenalty == 12 &&
    Events.All[7].Key == "reefer_surge");
Check("Balance_HashMatchesV230Formula", Balance.RulesetHash != "B5647C7D29BA" && Balance.RulesetHash.Length == 12);
Check("Models_NotesRemoved", typeof(MonthReportSnapshot).GetProperty("Notes") == null);
Check("Models_FourStepFieldsPresent",
    typeof(MonthReportSnapshot).GetProperty("PeakDebt") != null &&
    typeof(MonthReportSnapshot).GetProperty("OffGradeKg") != null &&
    typeof(MonthReportSnapshot).GetProperty("DelayDaysExact") != null &&
    typeof(MonthReportSnapshot).GetProperty("Unsettled") != null);
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet run --project Tools/Tests`  
Expected: FAIL compile / FAIL assertion (`RulesetVersion` là `v2.2.1`, thiếu property `PeakDebt`, `Notes` còn tồn tại).

- [ ] **Step 3: Implement updates in `Balance.cs`, `Events.cs`, `GameModels.cs`, `GameSession.cs`**

Cập nhật bảng `Calendar` 12 tháng nguyên văn theo Spec §4.2, cập nhật `ComputeRulesetHash()` nối thêm mọi hằng số mới + `RuleFormulaId`. Xóa 3 dòng `Notes` ở `GameModels.cs`. Cập nhật `GameSession.Rank()` đọc `Balance.WinProfitThreshold`, `Balance.RankAProfit`, `Balance.RankSProfit`, `Balance.RankSCompliance`. (Ghi chú: cập nhật `Tools/Tests/Program.cs` chỉ để compile nếu cần đổi field tên cũ.)

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet run --project Tools/Tests`  
Expected: PASS toàn bộ assertion `Balance_*`, `Events_V230*`, `Models_*`.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Scripts/Core/Balance.cs Assets/_Project/Scripts/Core/Events.cs Assets/_Project/Scripts/Core/GameModels.cs Assets/_Project/Scripts/Core/GameSession.cs Tools/Tests/CoreContractTests.cs
git commit -m "feat(core): upgrade Balance, Events, Models and RulesetHash to v2.3.0"
```

**Tiêu chí từ chối:** Còn sót bất kỳ hằng số cũ (`1.6`, `1.8`, `0.48`, `0.18`, `0.04` LowTrustPenalty, `1.08` farmer_breach, `15` rain_damage); `RulesetHash` vẫn bằng `B5647C7D29BA`; giữ `Notes` rỗng không có quyết định chủ.  
**Bằng chứng bàn giao:** In `Balance.RulesetHash` mới + log PASS các ca `Balance_*`, `Events_V230*`, `Models_*`.

---

### Task 4: Triển khai `EconomyEngine.Resolve` `v2.3.0` (4 bước tiền, phá sản, `n=0`, `Q=90`, chờ biển) — Audit #3, #4, #5, #6, #7, #14

**Brief độc lập:** Sửa `EconomyEngine.Resolve` và `UpdateScores` khớp 100% đặc tả `core-balance-spec.md` §4.5 & §5: giữ nguyên 19 lần rút RNG mỗi tháng, tính `buy = Buy * e.BuyMult * (0.98 + 0.04*L)`, `sell = Sell * e.SellMult * payMod * Q/90`, cộng `3*F` vào `seaDelay` và `2*3*F` vào `seaLoss`, `roadLoss` kho `×0.8`, `MidpointRounding.ToEven`, `OffGradeKg = Accepted * 2700`, `DelayDaysExact`, kiểm tra phá sản `peakDebt > 4.0` **trước** khi ghi doanh thu (`Unsettled = true`, `Revenue = 0`), xử lý `n=0` và `Accepted==0` không đổi uy tín/PHC không hợp lệ, ưu tiên `F` (`LicenseRevoked`) trước `Completed` kể cả T12.

**Files:**
- Modify: `Assets/_Project/Scripts/Core/EconomyEngine.cs`
- Test: `Tools/Tests/CoreContractTests.cs`

**Interfaces:**
- Consumes: Task 3 (`Balance`, `Events`, `GameModels`).
- Produces: `EconomyEngine.Resolve(GameState s, Decision d, DeterministicRandom rng) -> MonthReport` khớp tuyệt đối 4 bước dòng tiền (sai số `<= 1e-9`) và đối chứng `final.py` (`f1.log`, `cases-lab.log` seed 1 T1 Adaptive).

**Dependency:** Task 3.  
**Người phụ trách:** Worker Helium High (Core Engineer).  
**Thời gian ước tính:** 4 giờ.  
**Phạm vi cấm:** Không thay đổi thứ tự 19 lần `rng.Next()`, không dùng `StudentId` trong RNG, không tự thu phải thu T13.

- [ ] **Step 1: Write the failing test**

```csharp
// Audit #3: Phá sản ở bước 2 không ghi doanh thu
var gb = new GameSession("SV1", "1");
var rb = gb.Play(new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 0f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront, BuyColdStorage = true, ExpandPlant = true });
Check("Resolve_Bankrupt_UnsettledZeroRevenue",
    gb.State.Outcome == Outcome.Bankrupt && rb.Unsettled && rb.Revenue == 0 && rb.ExportSales == 0 &&
    rb.Repaid == 0 && rb.PeakDebt > 4.0 &&
    Math.Abs(gb.State.Profit - rb.TotalProfitAfter) < 1e-9 &&
    Math.Abs(rb.TotalProfitAfter - (-rb.Costs - 0.5 * rb.Capex)) < 1e-9);

// Audit #4: n=0 không đổi PHC/FarmerTrust/BuyerTrust, RNG vẫn tiến 19 lần
var gz = new GameSession("SV1", "1");
var rz = gz.Play(new Decision { Containers = 0, LinkedShare = 0f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront });
Check("Resolve_ZeroCont_NoScoreChange", gz.State.Compliance == 80 && gz.State.FarmerTrust == 75 && gz.State.BuyerTrust == 75 && rz.Accepted == 0);

// Audit #5: Lệch MSSV giống nhau; đổi quyết định giữ đúng nhịp 19 số T2
var gA = new GameSession("001", "77");
var gB = new GameSession("999", "77");
Check("Resolve_DifferentMssvSameResult", gA.Play(new Decision { Containers = 3 }).CashAfter == gB.Play(new Decision { Containers = 3 }).CashAfter);

// Audit #6 & #7: Đối chiếu trực tiếp ví dụ v2.2-lab seed 1 T1 Adaptive (RNG chuỗi "v2.2-lab_1"!) -> late_payment
// Lưu ý: "v2.3.0_1" cho dãy RNG khác hoàn toàn so với "v2.2-lab_1" nên KHÔNG đánh đồng kết quả giữa 2 chuỗi version.
var labRng = new DeterministicRandom("v2.2-lab_1");
var labState = new GameState();
var labRep = EconomyEngine.Resolve(labState, new Decision { Containers = 4, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AfterPacking, Payment = Payment.Consignment }, labRng);
Check("Resolve_LabV22LabSeed1_ExactMatch",
    labRep.EventKey == "late_payment" &&
    Math.Abs(labRep.Revenue - 9.964501333333333) < 1e-9 &&
    Math.Abs(labRep.Costs - 8.752) < 1e-9 &&
    Math.Abs(labRep.PeakDebt - 2.752) < 1e-9 &&
    Math.Abs(labRep.Profit - 1.212501333333332) < 1e-9);

// Audit #6: Đường biển kiểm vườn cộng 3 ngày chờ và 6 điểm hao hụt so với sau đóng
var gSeaF = new GameSession("SV1", "42");
var rSeaF = gSeaF.Play(new Decision { Containers = 1, LinkedShare = 1f, RoadShare = 0f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront });
var gSeaP = new GameSession("SV1", "42");
var rSeaP = gSeaP.Play(new Decision { Containers = 1, LinkedShare = 1f, RoadShare = 0f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront });
Check("Resolve_SeaFarmTestAddsDelayAndLoss", Math.Abs(rSeaF.DelayDaysExact - (rSeaP.DelayDaysExact + 3.0)) < 1e-9 && rSeaF.QualityAfter == rSeaP.QualityAfter - 6);
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet run --project Tools/Tests`  
Expected: FAIL tại `Resolve_Bankrupt_UnsettledZeroRevenue`, `Resolve_ZeroCont_NoScoreChange`, `Resolve_SeaFarmTestAddsDelayAndLoss`.

- [ ] **Step 3: Implement `EconomyEngine.Resolve` và `UpdateScores`**

Cập nhật `EconomyEngine.cs` đúng từng bước trong `core-balance-spec.md` §4.5 & §5:
- Đảm bảo kiểm `peakDebt > Balance.DebtLimit` **ngay sau bước 2** (chặt `>`, bằng `4.0` vẫn còn chơi).
- Ghi đầy đủ `OpeningCash`, `PriorReceivablesCollected`, `NewDebt`, `PeakDebt`, `ExportSales`, `SalvageRecovery`, `OffGradeRevenue`, `OffGradeKg`, `CollectedThisMonth`, `Repaid`, `DelayDaysExact`, `Unsettled`.
- `UpdateScores`: chỉ cập nhật `Compliance`/`FarmerTrust` khi `n > 0`; chỉ cập nhật `BuyerTrust` khi `r.Accepted > 0`.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet run --project Tools/Tests`  
Expected: PASS toàn bộ `Resolve_*` và kiểm toán sai số dòng tiền `< 1e-9`.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Scripts/Core/EconomyEngine.cs Tools/Tests/CoreContractTests.cs
git commit -m "fix(core): implement v2.3.0 4-step cashflow, unsettled bankruptcy, n=0 and Q=90 rules"
```

**Tiêu chí từ chối:** `Revenue > 0` khi phá sản; `BuyerTrust` thay đổi khi `Accepted == 0`; `seaDelay` vẫn bằng `0` hoặc không cộng `3*F`; mất nhịp 19 lần rút; lệch bất biến dòng tiền `> 1e-9`.  
**Bằng chứng bàn giao:** Log PASS toàn bộ `Resolve_*` kèm in chi tiết seed 1 T1 đối chiếu `Bao-cao.md` §Bốn bước tiền.

---

### Task 5: `EconomyEngine.EstimateCosts` đồng nhất kèm kịch bản xấu & biên `Rank()` — Audit #9, #14

**Brief độc lập:** Mở rộng `EstimateCosts(GameStateSnapshot s, Decision d)` trả đủ: `PlannedLoadPercent`, `ProjectedDebt`, `StressOutflow`, `StressPeakDebt` (xét max biến cố hợp lệ tháng đó: `farmer_breach` ×1.09, `reefer_surge` từ T7), `EstimatedRisk`, `ProjectedQuality`, `BreakEvenLots`, `LiquidityWarning` (`> 3.40`), `StressLiquidityWarning` (`> 4.0`), `OverloadWarning` (`n > Capacity`). Đồng thời viết test kiểm biên chính xác cho `Rank()` (`3.999`, `4.0`, `4.001`, `PHC 19/20`, T12 vừa đủ lãi vừa mất PHC).

**Files:**
- Modify: `Assets/_Project/Scripts/Core/EconomyEngine.cs` (`EstimateCosts`)
- Test: `Tools/Tests/CoreContractTests.cs`

**Interfaces:**
- Consumes: Task 3 (`CostEstimate`, `Balance`, `Events`), Task 4 (`Resolve` dùng cùng công thức chi phí).
- Produces: `EconomyEngine.EstimateCosts(GameStateSnapshot s, Decision d) -> CostEstimate` (không tiêu RNG!).

**Dependency:** Task 4.  
**Người phụ trách:** Worker Helium High (Core Engineer).  
**Thời gian ước tính:** 2 giờ.  
**Phạm vi cấm:** Không gọi `DeterministicRandom` trong `EstimateCosts`, không dùng `s.Load` kỳ trước cho `PlannedLoadPercent`.

- [ ] **Step 1: Write the failing test**

```csharp
var gs = new GameSession("SV1", "1");
// Audit #9: Chốt 0 trước đó (Load cũ = 0), kéo sang 5 -> cả PlannedLoadPercent=125 và OverloadWarning + StressPeakDebt
gs.Play(new Decision { Containers = 0 });
var est = gs.EstimateCosts(new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront });
Check("Estimate_UsesPlannedLoadNotPrevious", est.PlannedLoadPercent == 125 && est.OverloadWarning);
Check("Estimate_StressDebtHigherThanBase", est.StressPeakDebt > est.ProjectedDebt);
Check("Estimate_DoesNotConsumeRng", gs.EstimateCosts(new Decision { Containers = 3 }).ProjectedDebt == gs.EstimateCosts(new Decision { Containers = 3 }).ProjectedDebt);
Check("Estimate_FlagsIndependent", est.OverloadWarning && est.StressLiquidityWarning == (est.StressPeakDebt > Balance.DebtLimit));

// Audit #14: Kiểm biên xếp hạng trực tiếp qua pure static helper GameSession.ComputeRank (không dùng reflection)
Check("Rank_Boundary_3999_IsC", GameSession.ComputeRank(Outcome.Completed, 3.999, 80) == "C");
Check("Rank_Boundary_4000_IsB", GameSession.ComputeRank(Outcome.Completed, 4.000, 80) == "B");
Check("Rank_Boundary_4999_IsB", GameSession.ComputeRank(Outcome.Completed, 4.999, 80) == "B");
Check("Rank_Boundary_5000_IsA", GameSession.ComputeRank(Outcome.Completed, 5.000, 80) == "A");
Check("Rank_Boundary_6000_Phc79_IsA", GameSession.ComputeRank(Outcome.Completed, 6.000, 79) == "A");
Check("Rank_Boundary_6000_Phc80_IsS", GameSession.ComputeRank(Outcome.Completed, 6.000, 80) == "S");
Check("Rank_Boundary_T12_Phc19_IsF", GameSession.ComputeRank(Outcome.LicenseRevoked, 9.000, 19) == "F");

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet run --project Tools/Tests`  
Expected: FAIL compile / FAIL assertion (`PlannedLoadPercent`, `StressPeakDebt` chưa có giá trị đúng).

- [ ] **Step 3: Implement `EstimateCosts` mở rộng trong `EconomyEngine.cs`**

Tái sử dụng chung helper tính đơn giá mua (`BuyPrice`), cước (`TransportCost`), độ tươi (`ComputeQuality`), rủi ro (`ComputeRisk`) giữa `Resolve` và `EstimateCosts` để triệt tiêu sai lệch hai nơi (ponytail). Với `StressOutflow`, duyệt từng sự kiện hợp lệ ở `s.Month` (không phải `GameEvent.None`) để lấy `max` chi phí tăng thêm (`farmer_breach` hoặc `reefer_surge`). Tính `BreakEvenLots` = số nguyên nhỏ nhất `k >= 0` sao cho `k * (expectedUnitRev - expectedUnitCost) >= fixedCost + interest` (hoặc `-1` nếu biên âm).

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet run --project Tools/Tests`  
Expected: PASS toàn bộ `Estimate_*` và `Rank_Boundary_*`.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Scripts/Core/EconomyEngine.cs Tools/Tests/CoreContractTests.cs
git commit -m "feat(core): unify cost estimate with stress scenario and planned load"
```

**Tiêu chí từ chối:** `EstimateCosts` dùng `s.Load` cũ; nhân đôi logic tính chi phí lệch với `Resolve`; không xét `reefer_surge` từ T7; mở public setter trái phép trên `GameState` chỉ để test.  
**Bằng chứng bàn giao:** Log PASS toàn bộ `Estimate_*` và `Rank_Boundary_*` kèm đối chứng 1 tháng thường + 1 tháng T8 có `reefer_surge`.
