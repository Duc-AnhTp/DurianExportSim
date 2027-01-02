# Mùa Vàng Xuyên Biên Giới — Balance Simulation, Shared Comparator & Tests Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Xây dựng comparator hồi quy dùng chung `ReplayAssert`, mở rộng `Tools/Tests` bao phủ toàn bộ 25 ca cũ + 17 nhóm kiểm toán mới, và chạy mô phỏng cân bằng **C# .NET 8 thực thụ** trên `480 × 200` seed (`0–199`) và `2.000` seed mới (`20000–21999`) xác nhận đạt ngưỡng `Random < 15%`, `best fixed 35–50%`, `Adaptive 70–85%`, xuất 10 fixture chuẩn.

**Architecture:** Tách `Tools/Shared/ReplayAssert.cs` dùng chung cho cả `Tools/Tests` và `Tools/Sim` để không lặp logic so khớp snapshot. Tách chiến thuật mô phỏng sang `Tools/Sim/Policies.cs` (giữ `DECIDE.` RNG độc lập cho `Random`/`RandomSafe`). Chạy Sim thật bằng C# .NET 8 và đối chiếu số liệu với `f1.log`/`f2.log`, tuyệt đối không coi kết quả Python là bằng chứng C#.

**Tech Stack:** .NET 8 (`net8.0`, `LangVersion 9`), C#, CSV output ngoài `Assets/`.

**Spec:** [2026-12-23-mua-vang-core-balance-spec.md](../specs/2026-12-23-mua-vang-core-balance-spec.md) · [2026-12-23-mua-vang-qa-release-spec.md](../specs/2026-12-23-mua-vang-qa-release-spec.md)

## Global Constraints

- Bắt buộc chạy bằng **C# .NET 8** (trên máy hoặc runner hợp lệ đã chốt ở Env Plan Task 1). Không dùng kết quả Python (`final.py`) thay cho bằng chứng C#.
- Chỉ tiêu cân bằng trên **cả** `480 × 200` (`0–199`) và `2.000` seed mới (`20000–21999`):
  - `Random < 15%`
  - `best fixed` trong **`35–50%`** (0 chiến thuật fixed nào `≥ 50%`)
  - `Adaptive` trong **`70–85%`**
- `ReplayAssert` kiểm mọi trường `GameStateSnapshot` & `MonthReportSnapshot`, chặn `NaN`/`Infinity`, so từng tiền tố và chứng minh bắt được đột biến (mutation test).
- Kết quả CSV và log Sim lưu tại `Tools/Sim/out/` hoặc `QA/` (bên ngoài `Assets/`).

## Review Focus

1. **Test hồi quy qua rỗng do `Accepted == 0` hoặc thua sớm trước T12 (audit #12):** mọi test doanh thu/T12/sự kiện bắt buộc chọn seed cố định **chắc chắn** đạt `Accepted > 0` và đi đến T12, không dùng `if (Outcome == Playing)`. → Test ở **Task 2, Step 1**.
2. **Trường `double` phát sinh `NaN`/`Infinity` hoặc lệch `TotalProfitAfter` không bị comparator bắt (audit #12):** `ReplayAssert` phải kiểm `double.IsFinite` trên mọi trường số thực và có ca đột biến cố ý đổi 1 trường duy nhất phải ném lỗi. → Test ở **Task 1, Step 1**.
3. **Thống kê `Tools/Sim` sai trung vị (`profits[100]` là phần tử phía trên) hoặc gộp `Bankrupt` với `LicenseRevoked` (audit #16):** phải tính trung vị chuẩn `(sorted[N/2-1] + sorted[N/2]) / 2.0`, tách riêng `Bankrupt` và `LicenseRevoked`, kèm Wilson 95% CI. → Test ở **Task 3, Step 1**.
4. **Chiến thuật `Random` vô tình tiêu RNG môi trường hoặc `Adaptive` đọc trước tương lai:** `Random`/`RandomSafe` dùng `new DeterministicRandom("DECIDE." + seed)` riêng biệt; `Adaptive` chỉ đọc `GameStateSnapshot`, `Balance.Calendar[month-1]`, và `EstimateCosts`. → Test ở **Task 3, Step 3**.
5. **Kết quả C# lệch so với `final.py` (`f1.log` / `f2.log`) ở cùng seed:** phải so trực tiếp bảng số thắng/thua/trung vị/10 fixture; nếu lệch dù 1 ván phải điều tra nguyên nhân (rounding, float/double, thứ tự `Pool`) trước khi chốt cân bằng. → Test ở **Task 4, Step 3**.

---

### Task 1: Tạo comparator chung `Tools/Shared/ReplayAssert.cs` kèm Mutation Test — Audit #12

**Brief độc lập:** Tạo `Tools/Shared/ReplayAssert.cs` duy nhất dùng chung cho `Tools/Tests` và `Tools/Sim` (tham chiếu qua `<Compile Include="../Shared/*.cs" />` trong hai `.csproj`). Kiểm toàn bộ trường `GameStateSnapshot` và `MonthReportSnapshot`, kiểm `double.IsFinite`, so khớp từng tiền tố `1..k` lượt, và kiểm đột biến cố ý đổi `TotalProfitAfter` hoặc `EventKey` bắt buộc ném exception.

**Files:**
- Create: `Tools/Shared/ReplayAssert.cs`
- Modify: `Tools/Tests/Tests.csproj`
- Modify: `Tools/Sim/Sim.csproj`
- Test: `Tools/Tests/CoreContractTests.cs`

**Interfaces:**
- Consumes: `Game.Core.GameSession`, `GameStateSnapshot`, `MonthReportSnapshot`, `ReplayCodec`.
- Produces:
  - `public static class ReplayAssert`
    - `public static void AssertSnapshotsEqual(GameStateSnapshot a, GameStateSnapshot b, string context)`
    - `public static void AssertReportsEqual(IReadOnlyList<MonthReportSnapshot> ra, IReadOnlyList<MonthReportSnapshot> rb, string context)`
    - `public static void AssertFinite(GameStateSnapshot s, IReadOnlyList<MonthReportSnapshot> reports, string context)`
    - `public static void AssertReplayMatches(GameSession orig, ReplayMode mode = ReplayMode.Draft)`
    - `public static void AssertPrefixMatches(GameSession orig)` (replay từng tiền tố `1..k`)
    - `public static double Median(IList<double> sorted)` (test dãy `0..199` trả `99.5`)
    - `public static (double low, double high) Wilson95(int wins, int total)`

**Dependency:** Core Replay Plan Task 4.  
**Người phụ trách:** Worker Helium High (Test/Core Engineer).  
**Thời gian ước tính:** 2 giờ.  
**Phạm vi cấm:** Không copy-paste logic so sánh ở hai nơi khác nhau; không bỏ qua trường mới (`TotalProfitAfter`, `PeakDebt`, `OpeningCash`, `Unsettled`, `OffGradeKg`, `DelayDaysExact`).

- [ ] **Step 1: Write the failing test**

```csharp
var gm = new GameSession("SV1", "10");
gm.Play(new Decision { Containers = 3, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Upfront });
ReplayAssert.AssertReplayMatches(gm, ReplayMode.Draft);
ReplayAssert.AssertPrefixMatches(gm);
// Mutation test: cố ý tạo snapshot lệch TotalProfitAfter -> bắt buộc throw
var fake = new MonthReport { Month = 1, TotalProfitAfter = gm.Reports[0].TotalProfitAfter + 0.01 }.ToSnapshot();
CheckThrows<Exception>("ReplayAssert_CatchesMutatedTotalProfit", () => ReplayAssert.AssertReportsEqual(gm.Reports, new[] { fake }, "mutation"));
CheckThrows<Exception>("ReplayAssert_CatchesNaN", () => ReplayAssert.AssertFinite(gm.State, new[] { new MonthReport { Month = 1, Revenue = double.NaN }.ToSnapshot() }, "nan"));
var seq = Enumerable.Range(0, 200).Select(x => (double)x).ToList();
Check("Stats_MedianOf0To199Is995", Math.Abs(ReplayAssert.Median(seq) - 99.5) < 1e-12);
var (lo, hi) = ReplayAssert.Wilson95(1433, 2000);
Check("Stats_Wilson95_Adaptive2000", lo > 0.69 && lo < 0.70 && hi > 0.73 && hi < 0.74);
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet run --project Tools/Tests`  
Expected: FAIL compile (`ReplayAssert` không tồn tại).

- [ ] **Step 3: Implement `Tools/Shared/ReplayAssert.cs` và cập nhật `.csproj`**

Thêm `<Compile Include="../Shared/*.cs" />` vào `Tools/Tests/Tests.csproj` và `Tools/Sim/Sim.csproj`. Implement đầy đủ các hàm trên dùng sai số `1e-9` cho `double`, `string.Equals(..., StringComparison.Ordinal)` cho `EventKey`, kiểm `double.IsFinite` trên mọi trường số thực, `Median` lấy trung bình hai phần tử giữa với `N` chẵn, `Wilson95` với `z = 1.959963984540054`.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet run --project Tools/Tests`  
Expected: PASS toàn bộ `ReplayAssert_*` và `Stats_*`.

- [ ] **Step 5: Commit**

```bash
git add Tools/Shared/ReplayAssert.cs Tools/Tests/Tests.csproj Tools/Sim/Sim.csproj Tools/Tests/CoreContractTests.cs
git commit -m "test(shared): add full-field ReplayAssert comparator, NaN guard and stats helpers"
```

**Tiêu chí từ chối:** Bỏ sót `TotalProfitAfter` hoặc bất kỳ trường `MonthReportSnapshot` nào; không có mutation test chứng minh bắt lỗi; `Median` trả `sorted[N/2]`.  
**Bằng chứng bàn giao:** Log PASS toàn bộ `ReplayAssert_*` và `Stats_*`.

---

### Task 2: Mở rộng `Tools/Tests` (25 ca gốc + đủ ca kiểm toán 1–19 + toàn bộ 8 sự kiện + CLI `--verify-code`) — Audit #12, #13

**Brief độc lập:** Hoàn thiện `Tools/Tests/Program.cs` gọi toàn bộ nhóm kiểm cũ (đã cập nhật đúng `v2.3.0`) cộng thêm: cưỡng bức phủ đủ 8 sự kiện, ép seed đi đến T12 kiểm chặn CAPEX & phải thu T12 không tự thu T13, kiểm bất biến dòng tiền mọi tháng, kiểm `Accepted > 0` bắt buộc ở test doanh thu, và bổ sung chế độ CLI `--verify-code` / `--verify-batch` để giảng viên kiểm mã bài nộp.

**Files:**
- Modify: `Tools/Tests/Program.cs`
- Create: `Tools/Tests/Fixtures/replays.txt` (10 mã cố định chuẩn `v2.3.0`)
- Create: `Tools/Tests/TeacherVerifyCli.cs`

**Interfaces:**
- Consumes: `ReplayAssert` (Task 1), `ReplayCodec.VerifySubmission`, `Balance`, `Events`, `GameSession`.
- Produces:
  - Test runner exit `0` khi pass toàn bộ.
  - CLI giảng viên:
    - `dotnet run -c Release --project Tools/Tests -- --verify-code "<CODE>" --id "<MSSV>" --seed "<SEED>"`
    - `dotnet run -c Release --project Tools/Tests -- --verify-batch "<CSV_PATH>"`
  - `Tools/Tests/Fixtures/replays.txt` gồm đúng **10 dòng** có format `<label>|<replay_code>|<expected_outcome>|<expected_rank>|<expected_profit_4dp>`.

**Dependency:** Task 1.  
**Người phụ trách:** Worker Helium High (QA/Test Engineer).  
**Thời gian ước tính:** 3 giờ.  
**Phạm vi cấm:** Không sửa `Assets/_Project/Scripts/Core/*.cs`, không cho test T12 hoặc doanh thu pass rỗng (`Accepted == 0` / thua sớm).

- [ ] **Step 1: Write the failing test**

Bổ sung nhóm kiểm trong `Tools/Tests/Program.cs`:
```csharp
// Phủ đủ 8/8 sự kiện trên 200 seed
var seenEvents = new HashSet<string>();
for (int s = 0; s < 200; s++)
{
    var g = new GameSession("EV", s.ToString());
    while (g.State.Outcome == Outcome.Playing)
    {
        var r = g.Play(new Decision { Containers = 2, LinkedShare = 0.5f, RoadShare = 0.5f, Testing = TestTiming.AtFarm, Payment = Payment.Consignment });
        if (!string.IsNullOrEmpty(r.EventKey)) seenEvents.Add(r.EventKey);
    }
}
Check("Events_All8TriggeredWithin200Seeds", Events.All.All(e => seenEvents.Contains(e.Key)));

// Tìm seed đầu tiên trong 0..999 chắc chắn đi hết T12 Completed với Accepted > 0 ở T12 và ReceivablesAfter > 0
// (Lưu ý review: seed 20000 với chiến thuật cố định này bị Bankrupt ở T12 nên KHÔNG hardcode seed 20000.)
GameSession g12 = null;
for (int s = 0; s < 1000; s++)
{
    var cand = new GameSession("T12", s.ToString());
    while (cand.State.Outcome == Outcome.Playing)
        cand.Play(new Decision { Containers = 3, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AtFarm, Payment = Payment.Consignment });
    if (cand.State.Outcome == Outcome.Completed && cand.Reports.Count == 12 && cand.Reports[11].Accepted > 0 && cand.Reports[11].ReceivablesAfter > 0)
    {
        g12 = cand;
        break;
    }
}
Check("T12_ReachedAndNotSkipped", g12 != null && g12.State.Outcome == Outcome.Completed && g12.Reports.Count == 12 && g12.Reports[11].Accepted > 0);
Check("T12_LastMonthReceivablesNotAutoCollected", g12 != null && g12.Reports[11].ReceivablesAfter > 0 && Math.Abs(g12.State.Receivables - g12.Reports[11].ReceivablesAfter) < 1e-9);

// Bất biến dòng tiền trên mọi tháng của 50 seed
for (int s = 0; s < 50; s++)
{
    var g = new GameSession("INV", s.ToString());
    while (g.State.Outcome == Outcome.Playing)
    {
        double prevDebt = g.State.Debt;
        var r = g.Play(new Decision { Containers = 3, LinkedShare = 1f, RoadShare = 0.5f, Testing = TestTiming.AtFarm, Payment = Payment.Consignment });
        if (!r.Unsettled)
        {
            double lhs = (r.CashAfter + r.ReceivablesAfter - r.DebtAfter) - (r.OpeningCash + r.PriorReceivablesCollected - prevDebt);
            double rhs = r.Profit - 0.5 * r.Capex;
            Check($"CashBridge_S{s}_M{r.Month}", Math.Abs(lhs - rhs) < 1e-9);
        }
    }
}
```
Và kiểm CLI giảng viên nhận `--verify-code` trả exit `0` với mã hợp lệ, exit `1` với mã sai ID/sai hash/lượt thừa.

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet run -c Release --project Tools/Tests -- --verify-code "v2.3.0|BAD|001|1|"`  
Expected: Chưa hỗ trợ cờ `--verify-code` (bỏ qua tham số hoặc báo lỗi).

- [ ] **Step 3: Implement `TeacherVerifyCli.cs`, cập nhật `Program.cs` và xuất `Tools/Tests/Fixtures/replays.txt`**

Tạo 10 fixture cố định trong `Tools/Tests/Fixtures/replays.txt` bao phủ: (1) S-rank hoàn tất, (2) A-rank, (3) B-rank, (4) C-rank, (5) `Bankrupt` bước 2, (6) `LicenseRevoked`, (7) `n=0` một tháng rồi về đích, (8) quá tải hợp lệ `5` khi cap `4`, (9) đầu tư kho T3 + xưởng T4, (10) `StudentId="001"` + `Seed="001"` giữ số `0` đầu. Lưu ý `Tools/Tests/Program.cs` gọi `ReplayAssert.AssertReplayMatches` trên cả 10 fixture.

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet run -c Release --project Tools/Tests; dotnet run -c Release --project Tools/Tests -- --verify-code "<FIXTURE_1>" --id "<ID>" --seed "<SEED>"`  
Expected: `ALL <N> TESTS PASSED!` (`N >= 60`, không còn test rỗng) và CLI giảng viên in `VALID | Outcome=... | Rank=... | Profit=... | PeakDebt=... | Compliance=...`.

- [ ] **Step 5: Commit**

```bash
git add Tools/Tests/Program.cs Tools/Tests/TeacherVerifyCli.cs Tools/Tests/Fixtures/replays.txt
git commit -m "test(core): expand suite with 8-event coverage, T12 invariants, 10 fixtures and teacher CLI"
```

**Tiêu chí từ chối:** Bất kỳ test nào dùng `if (Outcome == Playing)` để bỏ qua assert; `< 8` sự kiện xuất hiện; thiếu 1 trong 10 fixture; CLI không phân biệt `Draft` và `Submission`.  
**Bằng chứng bàn giao:** Log đầy đủ `ALL <N> TESTS PASSED!`, nội dung `Tools/Tests/Fixtures/replays.txt`, và stdout mẫu của `--verify-code` cả trường hợp `VALID` và `INVALID`.

---

### Task 3: Tách `Tools/Sim/Policies.cs` & Chuẩn hóa Thống kê Mô phỏng — Audit #16

**Brief độc lập:** Chuyển toàn bộ chiến thuật (`Random`, `RandomSafe`, `AdaptiveOld`, `Adaptive`, `noCold`, `noExpand`, `first` đối chứng nếu cần) vào `Tools/Sim/Policies.cs`. Nâng cấp `Tools/Sim/Program.cs` hỗ trợ tham số `--offset`, `--count`, `--out-dir` để chạy cả `0..199` (200 seed) và `20000..21999` (2.000 seed mới). Tách rõ `Bankrupt` vs `LicenseRevoked`, dùng `ReplayAssert.Median` + `Wilson95`, ghi nhận rõ số chiến thuật hiệu dụng khác nhau sau khi clamp công suất (`384/480`), xuất CSV ngoài `Assets/`.

**Files:**
- Create: `Tools/Sim/Policies.cs`
- Modify: `Tools/Sim/Program.cs`
- Test: chạy CLI chế độ nhanh `--offset 0 --count 20` để kiểm cấu trúc CSV và determinism trước khi chạy full 2.000 seed ở Task 4.

**Interfaces:**
- Consumes: `Game.Core.*`, `ReplayAssert` (Task 1).
- Produces:
  - `Tools/Sim/Policies.cs`: `ChooseRandom`, `ChooseRandomSafe`, `ChooseAdaptiveOld`, `ChooseAdaptive`, `ChooseNoCold`, `ChooseNoExpand`.
  - CLI: `dotnet run -c Release --project Tools/Sim -- --offset <int> --count <int> --out-dir <path>`
  - Output CSV có cột: `strategy,won,total,win_rate,wilson_low,wilson_high,bankrupt,license_revoked,s_rank,median_profit`.

**Dependency:** Task 1.  
**Người phụ trách:** Worker Helium High (Sim/Balance Engineer).  
**Thời gian ước tính:** 2–3 giờ.  
**Phạm vi cấm:** `Adaptive` không được đọc RNG, seed hay `Balance.Calendar[future]` vượt quá tháng hiện tại; `Random`/`RandomSafe` không dùng RNG môi trường (chỉ `new DeterministicRandom("DECIDE." + seed)`).

- [ ] **Step 1: Write the failing test**

Run: `dotnet run -c Release --project Tools/Sim -- --offset 0 --count 20 --out-dir Tools/Sim/out`  
Expected: FAIL vì `Program.cs` cũ chưa hỗ trợ tham số `--offset`/`--count`/`--out-dir` và chưa có cột `wilson_low,bankrupt,license_revoked`.

- [ ] **Step 2: Confirm old output lacks required columns**

Run: `Test-Path 'Tools/Sim/Policies.cs'; Test-Path 'Tools/Sim/out/sim-v2.3.0-0-20.csv'`  
Expected: `False`, `False`.

- [ ] **Step 3: Implement `Tools/Sim/Policies.cs` & cập nhật `Tools/Sim/Program.cs`**

Quy tắc **Adaptive đề xuất** (khớp `Bao-cao.md` §3):
- `LinkedShare = 1f`, `Testing = m.Risk >= 0.16 ? AtFarm : AfterPacking`, `RoadShare = (Testing == AtFarm) ? 0f : 1f`.
- `Payment = s.BuyerTrust < 60 ? Upfront : Consignment`.
- `BuyColdStorage = (s.Month == 3 && s.CanInvestColdStorage)`, `ExpandPlant = (s.Month == 4 && s.CanInvestExpandPlant && s.Cash + s.Receivables >= 5.5)`.
- `Containers`: bắt đầu từ `s.Capacity`, giảm từng lô đến khi `EstimateCosts` cho `ProjectedDebt <= 2.8` hoặc `Containers == 0` (không hủy CAPEX khi `n == 0`).
- Gọi `ReplayAssert.AssertReplayMatches` trên 2 seed đầu mỗi fixed và **toàn bộ** seed cho 6 chính sách bổ sung.
- In rõ dòng: `Unique effective fixed strategies after capacity clamp: <count> / 480`.

- [ ] **Step 4: Run smoke test (`--offset 0 --count 20`) to verify CSV schema & replay**

Run: `dotnet run -c Release --project Tools/Sim -- --offset 0 --count 20 --out-dir Tools/Sim/out`  
Expected: Exit `0`, tạo file `Tools/Sim/out/sim-v2.3.0-0-20.csv` đúng 10 cột, in đủ số `Random`, `RandomSafe`, `Adaptive`, `AdaptiveOld`, `noCold`, `noExpand`, `top 6 fixed`.

- [ ] **Step 5: Commit**

```bash
git add Tools/Sim/Policies.cs Tools/Sim/Program.cs
git commit -m "feat(sim): extract policies, separate bust causes and emit wilson CI CSV"
```

**Tiêu chí từ chối:** `Adaptive` đọc trước dữ liệu tương lai; `Random` không tách RNG `"DECIDE." + seed`; CSV lưu trong `Assets/`; thiếu kiểm replay trên toàn bộ seed chính sách bổ sung.  
**Bằng chứng bàn giao:** Header + 10 dòng mẫu từ `sim-v2.3.0-0-20.csv` và stdout xác nhận 0 lỗi replay.

---

### Task 4: Chạy kiểm cân bằng C# `480 × 200` và `2.000` seed mới + Báo cáo 6 đánh đổi

**Brief độc lập:** Chạy mô phỏng **C# .NET 8 thực thụ** trên đúng 2 tập seed không trùng (`0–199` và `20000–21999`), đối chiếu với kết quả Python `f1.log`/`f2.log` trong thư mục kiểm toán, kiểm cổng cân bằng (`Random < 15%`, `best fixed 35–50%`, `Adaptive 70–85%`, 0 fixed `≥ 50%`), và kiểm 6 đánh đổi kinh tế (tự do/liên kết, ký gửi/ngay, vườn/sau đóng, bộ/biển, kho/không kho, mở/giữ xưởng). Xuất `QA/BalanceReport-v2.3.0.md`.

**Files:**
- Create: `QA/BalanceReport-v2.3.0.md`
- Create: `QA/sim-v2.3.0-0-200.csv`
- Create: `QA/sim-v2.3.0-20000-2000.csv`
- Test: exit code cổng kiểm cân bằng trong `Tools/Sim/Program.cs` (thêm tùy chọn `--assert-targets`)

**Interfaces:**
- Consumes: Task 3 (`Tools/Sim/Program.cs`), đối chiếu `D:/User/HUCE/HK1_2627/MuaVang-Audit-d5dcc73a/f1.log` và `f2.log`.
- Produces: `QA/BalanceReport-v2.3.0.md` (bảng đầy đủ thắng/Wilson 95%/Bankrupt/PHC/Hạng S/trung vị, bảng đối chiếu C# vs Python `final.py`, phân tích 6 đánh đổi, kết luận cân bằng).

**Dependency:** Task 2, Task 3.  
**Người phụ trách:** Worker Helium High (Sim/Balance Engineer).  
**Thời gian ước tính:** 2–4 giờ (tăng nếu lệch Python cần truy vết).  
**Phạm vi cấm:** Không lấy số từ Python điền vào cột C#; không hạ ngưỡng mục tiêu nếu một chính sách trượt; nếu trượt cổng cân bằng phải báo Coordinator + mở vòng tái cân bằng (tăng version + re-run toàn bộ).

- [ ] **Step 1: Xác nhận chưa có báo cáo cân bằng C# `v2.3.0`**

Run: `Test-Path 'QA/BalanceReport-v2.3.0.md'; Test-Path 'QA/sim-v2.3.0-20000-2000.csv'`  
Expected: `False`, `False`.

- [ ] **Step 2: Chạy Sim C# tập đầu `480 × 200` (seed `0–199`)**

Run: `dotnet run -c Release --project Tools/Sim -- --offset 0 --count 200 --out-dir QA --assert-targets`  
Expected: Exit `0`, ghi `QA/sim-v2.3.0-0-200.csv`; so **phân phối** (không kỳ vọng trùng từng seed với `f1.log` do đổi chuỗi RNG `"v2.2-lab"` → `"v2.3.0"`): `Random < 15%`, `best fixed ∈ [35%, 50%]`, `Adaptive ∈ [70%, 85%]`, `>=50% fixed: 0`.

- [ ] **Step 3: Chạy Sim C# tập mới `480 × 2.000` (seed `20000–21999`)**

Run: `dotnet run -c Release --project Tools/Sim -- --offset 20000 --count 2000 --out-dir QA --assert-targets`  
Expected: Exit `0`, ghi `QA/sim-v2.3.0-20000-2000.csv`; so **phân phối** với `f2.log`: `Random < 15%`, `best fixed ∈ [35%, 50%]`, `Adaptive ∈ [70%, 85%]`, `>=50% fixed: 0`. Đối chứng công thức bit-for-bit với Python đã chạy ở test `Resolve_LabV22LabSeed1_ExactMatch` dùng đúng chuỗi RNG `"v2.2-lab_1"`.

- [ ] **Step 4: Lập `QA/BalanceReport-v2.3.0.md` và đối chứng 6 đánh đổi**

Ghi đầy đủ:
- Hash `Balance.RulesetHash` của C# + `git rev-parse HEAD` + phiên bản `.NET SDK` + nơi chạy (local/CI hợp lệ).
- Bảng tổng hợp `0–199` và `20000–21999` kèm Wilson 95% CI, tách `Bankrupt` vs `LicenseRevoked`.
- Kiểm chứng 6 đánh đổi (tự do/liên kết T1 vs T7; ký gửi/ngay uy tín ≥60 vs 40–59; vườn/sau đóng biển T1 vs T8; bộ/biển T1 vs T8; kho/không kho & mở/giữ xưởng: để `Tools/Sim` **tự tìm cặp seed đảo chiều thật** trên `v2.3.0`, KHÔNG hardcode seed `21802`/`20878` từ `v2.2-lab`).
- Nêu trung thực: **Bỏ xưởng** có thể thắng tương đương hoặc hơn 1 ván (`1434` vs `1433` trong lab), nên cần giảng viên xác nhận vai trò sư phạm của xưởng (không ép mua cả hai).

- [ ] **Step 5: Commit**

```bash
git add QA/BalanceReport-v2.3.0.md QA/sim-v2.3.0-0-200.csv QA/sim-v2.3.0-20000-2000.csv
git commit -m "chore(sim): record verified C# .NET 8 balance results for v2.3.0"
```

**Tiêu chí từ chối:** Chạy thiếu 2.000 seed mới; dán số Python vào thay C#; có bất kỳ fixed nào `≥ 50%`; bỏ qua giải thích chênh lệch giữa C# và `f1.log`/`f2.log`; thiếu Wilson 95% CI.  
**Bằng chứng bàn giao:** `QA/BalanceReport-v2.3.0.md` + 2 file CSV + stdout đầy đủ có `RulesetHash` `v2.3.0`.
