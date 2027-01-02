# Đặc tả Core, Replay và Cân bằng Kinh tế — Mùa Vàng Xuyên Biên Giới (v2.3.0)

**Thuộc đặc tả tổng thể:** [2026-12-23-mua-vang-release-spec.md](2026-12-23-mua-vang-release-spec.md)  
**Áp dụng cho:** `Assets/_Project/Scripts/Core/*`, `Tools/Shared/ReplayAssert.cs`, `Tools/Tests/*`, `Tools/Sim/*`  
**Nguyên tắc:** Core thuần C# (`noEngineReferences: true`), không tham chiếu `UnityEngine`, không định dạng ngôn ngữ người dùng trong Core (chỉ trả key/mã lỗi/giá trị số).

---

## 1. Cấu trúc Core & Dọn mã chết (Ponytail)

- **Giữ nguyên ranh giới asmdef:** `Assets/_Project/Scripts/Core/Game.Core.asmdef` có `"noEngineReferences": true`.
- **Giữ `DeterministicRandom.cs`:** FNV-1a 32-bit theo từng `char` UTF-16 (`2166136261`, nhân `16777619`), trạng thái `0 → 1u`, xorshift32 (`<<13`, `>>17`, `<<5`), chia `4294967296.0`.
- **Xóa trường `Notes` rỗng (audit #19):** Loại bỏ `List<string> Notes` khỏi `MonthReport` và `IReadOnlyList<string> Notes` khỏi `MonthReportSnapshot` (3 dòng + tham chiếu), vì mọi bài học/tóm tắt được dựng ở UI từ dữ liệu số qua key `lesson_*` trong `loc.txt`. (Nếu chủ chọn giữ `Notes` ở quyết định mở #5 thì chỉ cần bỏ bước xóa và kiểm tra sâu trong `ReplayAssert`).
- **Tập trung ngưỡng chấm vào `Balance.cs` (audit #13):**
  - `WinProfitThreshold = 4.0`, `RankAProfit = 5.0`, `RankSProfit = 6.0`, `RankSCompliance = 80`.
  - `ComplianceMin = 20`, `RedLaneCompliance = 50`, `BuyerTrustConsignPenalty = 60`, `BuyerTrustForcedConsign = 40`, `FarmerTrustLowThreshold = 75`, `FreshnessTrustThreshold = 75`.
  - `ExportKgPerContainer = 18000`, `OffGradeKgPerContainer = 2700` (15% × 18.000 kg), `ReferenceFreshness = 90.0`.
  - `LiquidityWarnRatio = 0.85` (ngưỡng cảnh báo dự nợ sớm `3.40` tỷ = `0.85 × 4.0`).
  - `RulesetHash` SHA-256 (12 hex viết hoa) bao phủ toàn bộ hằng số trên, `RulesetVersion`, `Calendar`, `Events.All`, `FormatVersion` và công thức định danh luật (`RuleFormulaId = "core-v2.3.0-4step-q90-unsettled"`).

---

## 2. Chuẩn hóa Token (`StudentId`, `Seed`) — Sửa Audit #1

- Loại bỏ hành vi biến đổi hai lần của `SanitizeToken` (`raw.Trim().Replace("-", "")...`).
- Quy định `TokenValidation`:
  - `StudentId`: regex `^[A-Za-z0-9]{1,20}$` (cấm rỗng, khoảng trắng, `-`, `|`, `\r`, `\n`, `<`, `>`, ký tự Unicode/dấu, ký tự điều khiển). Giữ nguyên chữ hoa/thường và số `0` đầu (ví dụ `"001"` giữ `"001"`).
  - `Seed`: regex `^[A-Za-z0-9]{1,16}$` (tương tự, giữ `"001"` khác `"1"`).
- `GameSession(string studentId, string seed)` kiểm tra **một lần duy nhất**; nếu sai ném `ArgumentException` với mã lỗi tường minh (`TokenError.Empty`, `TokenError.TooLong`, `TokenError.InvalidChar`).
- `ReplayCodec.Encode(id, seed, history)` ghi **nguyên văn** `id` và `seed` đã hợp lệ, không gọi lại hàm cắt/thay ký tự.
- `ReplayCodec.Replay(code, mode)` validate token trước khi tạo `GameSession`. Chế độ `Draft` chỉ cho đọc dữ liệu cũ/nháp (có hàm riêng `ReplayLegacyV221` nếu cần kiểm bài cũ `v2.2.1`, không trộn với `v2.3.0`).
- **Hành vi `Seed` trong RNG:** `new DeterministicRandom($"{Balance.RulesetVersion}_{Seed}")`. `StudentId` tuyệt đối không tham gia khởi tạo RNG.

---

## 3. Giao thức Replay & Chế độ Nộp bài — Sửa Audit #2

### Định dạng `v2.3.0`
```text
v2.3.0|<RulesetHash12>|<StudentId>|<Seed>|<T1-...-Tn>
```
Mỗi token `Ti` gồm đúng 7 ký tự ASCII:
- `[0]`: `Containers` (`'0'`–`'9'`)
- `[1]`: `LinkedShare` (`'0'`–`'9'`, `'A'` = `0.0`..`1.0` bước `0.1`)
- `[2]`: `Testing` (`'F'` = `AtFarm`, `'P'` = `AfterPacking`)
- `[3]`: `SeaShare` (`'0'`–`'9'`, `'A'` = `1 - RoadShare` bước `0.1`)
- `[4]`: `Payment` (`'D'` = `Upfront`, `'C'` = `Consignment`)
- `[5]`: `BuyColdStorage` (`'0'`/`'1'`)
- `[6]`: `ExpandPlant` (`'0'`/`'1'`)

### Hai chế độ xác thực: `ReplayMode`
- Giới hạn tổng độ dài đầu vào **trước khi `Split`**: `MaxReplayLength = 256` ký tự (độ dài tối đa hợp lệ là `6 + 1 + 12 + 1 + 20 + 1 + 16 + 1 + (12*7 + 11) = 153`). Vượt quá hoặc chứa ký tự điều khiển (`< 0x20`, `0x7F`, `\r`, `\n`), `<`, `>` → ném `FormatException`.
- **`ReplayMode.Draft`**:
  - Cho phép 0–12 lượt để xem lại giữa ván hoặc đọc lịch sử nháp.
  - Từ chối lượt sau khi `Outcome != Outcome.Playing` bằng `FormatException` (không để lọt `InvalidOperationException`).
  - Cho phép `Containers` vượt `MaxContainers` được clamp trong `Play` (giữ hành vi nháp tương thích), nhưng **chế độ `Submission` từ chối chặt** `Containers > MaxContainers`.
  - Vẫn từ chối sai version, sai hash, sai token ID/Seed, token khác 7 ký tự.
- **`ReplayMode.Submission`** (mặc định khi giảng viên chấm):
  - Từ chối 0 lượt hoặc >12 lượt; chỉ chấp nhận khi sau lượt cuối `Outcome != Outcome.Playing` (nghĩa là hoàn tất `T12` hoặc dừng hợp lệ vì `Bankrupt`/`LicenseRevoked`).
  - Kiểm tra chặt từng lượt **trước** khi gọi `Play`:
    - `Containers <= state.MaxContainers` (ví dụ `9AF0D00` ở T1 bị từ chối vì `MaxContainers = 5`). Quá tải hợp lệ (`5` khi công suất `4`, `7` khi công suất `6`) **được chấp nhận**.
    - `BuyColdStorage == true` chỉ hợp lệ khi `state.CanInvestColdStorage` (`ColdStorageReadyMonth == 0 && Month <= 10`).
    - `ExpandPlant == true` chỉ hợp lệ khi `state.CanInvestExpandPlant` (`ExpandReadyMonth == 0 && Month <= 11`).
    - Không được có thêm token sau lượt đã `Outcome != Outcome.Playing`.
  - Chế độ đối chiếu danh sách lớp (tuỳ chọn ở CLI giảng viên): `VerifySubmission(code, expectedStudentId, expectedSeed)`.
- **Danh mục `ErrorCode` chuẩn của `VerifySubmission`:** `OK`, `LEGACY_VERSION_V221`, `VERSION_MISMATCH`, `HASH_MISMATCH`, `ID_MISMATCH`, `SEED_MISMATCH`, `EMPTY_CODE`, `OVER_LENGTH`, `INVALID_CHAR`, `INVALID_WHITESPACE`, `BAD_STRUCTURE`, `INVALID_STUDENT_ID`, `INVALID_SEED`, `EMPTY_HISTORY`, `TOO_MANY_TURNS`, `TURN_AFTER_END`, `BAD_TURN_LENGTH`, `BAD_CONTAINERS`, `BAD_LINKED`, `BAD_TESTING`, `BAD_SEA`, `BAD_PAYMENT`, `BAD_INVEST`, `OVER_MAX_CONTAINERS`, `INVALID_COLD_FLAG`, `INVALID_EXPAND_FLAG`, `INCOMPLETE_RUN`.
- **Giữ tương thích:** `ReplayCodec.Snap(float)` giữ nguyên signature cho UI/Core. `OffGradeShare = 0.15` và `MonthReport.OffGrade` giữ lại như trường tham khảo làm tròn hiển thị (`OffGradeKg = Accepted * 2700` là nguồn số chính xác).

---

## 4. Lịch 12 tháng, 3 hồi, 8 sự kiện, 5 KPI, 2 đầu tư & Công thức kinh tế

### 4.1. Cấu trúc 3 hồi (12 tháng)
- **Hồi 1 — Khởi động & Cao điểm Tết (T1–T4):** Giá mua/bán cao (T1–T2), sau đó hạ nhiệt vào chính vụ miền Tây (T3–T4). Áp lực vốn lưu động đầu kỳ; cửa sổ chiến lược mua Kho cấp đông (T3) và Mở rộng xưởng (T4).
- **Hồi 2 — Mùa mưa & Đỉnh rủi ro (T5–T8):** Rủi ro nền tăng `16% → 22%`, ngày tắc biên `3 → 5`. Các biến cố nguy hiểm (`border_jam`, `rain_damage`, `gacc_crackdown`, `reefer_surge`) mở khóa. Đánh đổi cốt lõi: kiểm tại vườn + đường biển vs bảo vệ độ tươi/PHC.
- **Hồi 3 — Phục hồi & Về đích (T9–T12):** Giá hồi phục và đạt đỉnh T12, rình rập `market_crash`. Khóa cửa sổ đầu tư (T10 mua kho cuối, T11 mở xưởng cuối, T12 không mua). Chốt lãi `≥ 4.0` tỷ và giữ `PHC ≥ 20`.

### 4.2. Bảng `Balance.Calendar` (`v2.3.0`, chuẩn từ `Bao-cao.md` §3)
| Tháng | Mua (tỷ/cont) | Bán ở `Q=90%` (tỷ/cont) | Ngày biên (đường bộ) | Rủi ro nền |
|---:|---:|---:|---:|---:|
| 1 | `1.90` | `2.328` | `2` | `0.08` |
| 2 | `2.00` | `2.465` | `3` | `0.08` |
| 3 | `1.50` | `1.872` | `2` | `0.10` |
| 4 | `1.10` | `1.415` | `2` | `0.12` |
| 5 | `0.90` | `1.233` | `3` | `0.16` |
| 6 | `0.85` | `1.187` | `4` | `0.18` |
| 7 | `0.95` | `1.324` | `4` | `0.20` |
| 8 | `1.05` | `1.415` | `5` | `0.22` |
| 9 | `1.10` | `1.506` | `2` | `0.12` |
| 10 | `1.25` | `1.689` | `3` | `0.12` |
| 11 | `1.75` | `2.191` | `3` | `0.10` |
| 12 | `2.10` | `2.648` | `4` | `0.10` |

### 4.3. Danh mục 8 sự kiện (`Events.All`, giữ nguyên thứ tự)
Tối đa 1 sự kiện/tháng. 3 lần rút đầu tháng: `farmerRoll`, `eventRoll`, `pickRoll`. Nếu `FarmerTrust < 75`: `35%` bẻ kèo, còn lại `15%`. Nếu không bẻ kèo: `35%` chọn đều một sự kiện đủ tháng (không gồm `farmer_breach`). Tổng xác suất có biến cố: `57.75%` hoặc `44.75%`.

| Thứ tự | Key | Tháng | Hiệu ứng `v2.3.0` |
|---:|---|---|---|
| 0 | `farmer_breach` | 1–12 | `BuyMult = 1.09` (tăng từ `1.08`) |
| 1 | `cny_drop` | 1–12 | `SellMult = 0.95` |
| 2 | `border_jam` | 5–12 | `ExtraDays = 3` |
| 3 | `gacc_crackdown` | 7–12 | `RiskAdd = 0.08` |
| 4 | `rain_damage` | 5–8 | `QualityPenalty = 12` (giảm từ `15`) |
| 5 | `market_crash` | 9–12 | `SellMult = 0.88` |
| 6 | `late_payment` | 1–12 | `ExtraDefer = 0.20` (ký gửi treo `80%`) |
| 7 | `reefer_surge` | 7–12 | `RoadCostMult = 1.2`, `SeaCostMult = 1.5` |

### 4.4. Hằng số vận hành & 2 đầu tư dài hạn
- Tiền đầu: `StartCash = 6.0`, hạn mức nợ: `DebtLimit = 4.0`, lãi vay: `Interest = 0.01`, ngưỡng tự trả gốc: `RepayAbove = 2.0`.
- Chi phí cố định: `FixedCost = 0.30`, `FixedCostExpanded = 0.39` (giảm từ `0.48`).
- Vận tải & kiểm nghiệm: `RoadCost = 0.16`, `SeaCost = 0.12`, `FarmTest = 0.04`, `PackTest = 0.015`, `PackSalvage = 0.45`.
- Hàng dạt ngoài cont: `OffGradeDump = 0.04`, `OffGradeFrozen = 0.115` (giảm từ `0.18`). Mỗi container đạt chuẩn xuất khẩu đủ `18.000 kg`; phần dạt ngoài cont là `2.700 kg/lô` (`15% × 18.000`, tổng nguyên liệu quy đổi `20,7 tấn/lô` đã nằm trong giá mua gói).
- Thanh toán: `PayUpfront = 0.98`, `PayConsign = 1.03`, `LowTrustPenalty = 0.07` (khi `BuyerTrust < 60` nhận `0.96`), `ConsignDefer = 0.60`.
- Công suất: `BaseCapacity = 4`, `ExpandedCapacity = 6`, `MaxLoad = 1.3` (`MaxContainers = floor(1.3 × Capacity)` = `5` rồi `7`).
- **Kho cấp đông (`ColdStorage`):** `ColdCost = 2.4` (tăng từ `1.6`), `ColdDelayMonths = 2`, tháng mua cuối `T10`. Tác dụng: hao hụt bộ `×0.8` (thay `×0.6`) và tăng hàng dạt `0.04 → 0.115`.
- **Mở rộng xưởng (`ExpandPlant`):** `ExpandCost = 1.0` (giảm từ `1.8`), `ExpandDelayMonths = 1`, tháng mua cuối `T11`. Tác dụng: nâng công suất `4 → 6`, `FixedCost 0.30 → 0.39`.
- **Ghi nhận CAPEX:** Trả 100% tiền ở bước 2; ghi nhận `50%` vào chi phí tính điểm ở tháng đầu tư (quy ước trò chơi, không phải chuẩn khấu hao kế toán).

### 4.5. 5 KPI cốt lõi & Công thức `EconomyEngine.Resolve`
Đặt `L = LinkedShare`, `R = RoadShare` (bước `0.1`), `F = (Testing == AtFarm ? 1 : 0)`, `D = (Compliance < 50 ? 1 : 0)`, `O = (Load > 100 ? 1 : 0)`.
- `Compliance` (khởi đầu `80`, biên `0–100`): Nếu `n > 0`, `delta = -12 * destroyed - 3 * O`; nếu `delta == 0` thì `+1`. `< 50` bật Luồng đỏ (`+4` ngày); `< 20` bị `LicenseRevoked` (`F`).
- `Quality` (khởi đầu `85`, biên `30–100`):
  - `roadDelay = m.BorderDays + e.ExtraDays + 4*D + 3*F`
  - `seaDelay = 1 + 4*D + 3*F`
  - `DelayDaysExact = R * roadDelay + (1 - R) * seaDelay` (tuyệt đối không làm tròn ngược vào giá; UI hiển thị `—` khi `n == 0` hoặc `Accepted == 0`).
  - `roadLoss = Max(0, roadDelay - 3) * 5 * (frozen ? 0.8 : 1.0)`
  - `seaLoss = 5 + 3 * (1 + 4*D) + 2 * 3*F`
  - `rawQuality = 92 - 15*O - e.QualityPenalty - (R * roadLoss + (1 - R) * seaLoss)`
  - `Quality = (int)Math.Round(Clamp(rawQuality, 30, 100), MidpointRounding.ToEven)`
- `FarmerTrust` (khởi đầu `75`, biên `0–100`): Nếu `n > 0`, `+(L >= 0.5 ? 3 : -4)`.
- `BuyerTrust` (khởi đầu `75`, biên `0–100`): **Chỉ khi `Accepted > 0`**, `+(Quality >= 75 ? 3 : -6)`.
- `Load` (`n * 100 / Capacity`): `> 100` quá tải (`-15` điểm `Quality`, `+6 pp` Vàng O, `-3` PHC).
- Giá mua/bán & rủi ro mỗi lô:
  - `buy = m.Buy * e.BuyMult * (0.98 + 0.04 * L)`
  - `cadmi = Clamp01((m.Risk + e.RiskAdd) * (1.4 - 0.8 * L))`
  - `vangO = (1 - L) * 0.08 + (O ? 0.06 : 0)`
  - `risk = 1 - (1 - cadmi) * (1 - vangO)`
  - `payMod = (pay == Upfront) ? 0.98 : (1.03 - (BuyerTrust < 60 ? 0.07 : 0))`
  - `sell = m.Sell * e.SellMult * payMod * (Quality / 90.0)`
  - `transport = R * 0.16 * e.RoadCostMult + (1 - R) * 0.12 * e.SeaCostMult`
- Giữ nguyên vòng lặp `n` lô dùng `riskRoll[i]` (những slot còn lại bỏ qua nhưng **luôn rút đủ 19 số mỗi tháng** kể cả `n = 0`).

---

## 5. Tài chính 4 bước, Phá sản & Quy tắc xếp hạng — Sửa Audit #3, #4, #7, #14

1. **Bước 1 — Mở tháng:** Ghi nhận `OpeningCash`, `PriorReceivablesCollected = s.Receivables`, `AvailableCash = s.Cash + s.Receivables`, đặt `s.Receivables = 0`. Ghi lịch đầu tư hợp lệ (`capex = Invest(s, d)`).
2. **Bước 2 — Chi trước & kiểm tra phá sản:**
   - `interest = s.Debt * 0.01`
   - `costs = goods + ops + fixedCost + interest`
   - `totalOutflow = costs + capex`
   - `newDebt = Max(0, totalOutflow - availableCash)`
   - `peakDebt = s.Debt + newDebt`
   - `cashBeforeSales = Max(0, availableCash - totalOutflow)`
   - Cập nhật `Compliance`, `FarmerTrust` (nếu `n > 0`) và `BuyerTrust` (nếu `Accepted > 0`) — khớp `final.py` (chờ chủ xác nhận ở Quyết định mở #3).
   - **Nếu `peakDebt > Balance.DebtLimit` (chặt `>` `4.0`, đúng `4.0` vẫn còn chơi):**
     - `Unsettled = true`, `sales = 0`, `salvage = 0`, `ExportSales = 0`, `OffGradeRevenue = 0`, `SalvageRecovery = 0`, `Revenue = 0`, `Profit = -costs - 0.5 * capex`, **`s.Profit += Profit;`**.
     - Giữ số lô đã kiểm (`Accepted`, `Rejected`, `Destroyed`) nhưng UI phải tách nhãn "Qua kiểm (chưa bán)" vs "Đã xuất bán = 0".
     - `Deferred = 0`, `CollectedThisMonth = 0`, `Repaid = 0`, `s.Cash = cashBeforeSales`, `s.Debt = peakDebt`, `s.Receivables = 0`, `s.Outcome = Outcome.Bankrupt`. Dừng ngay!
3. **Bước 3 — Ghi doanh thu (khi không phá sản):**
   - `Revenue = sales + salvage` (tách `ExportSales`, `SalvageRecovery`, `OffGradeRevenue`)
   - `Profit = Revenue - costs - 0.5 * capex`
   - `s.Profit += Profit`
   - `deferRatio = (pay == Consignment) ? Min(1, 0.60 + e.ExtraDefer) : 0`
   - `deferred = sales * deferRatio` (chỉ treo phần xuất khẩu; hàng dạt + thu hồi nhận ngay)
   - `collected = Revenue - deferred`
   - `s.Cash = cashBeforeSales + collected`
   - `s.Receivables = deferred` (T12 vẫn ghi nhận phải thu, **không** tự thu thêm kỳ T13)
4. **Bước 4 — Trả gốc & kết thúc kỳ:**
   - `repay = Min(peakDebt, Max(0, s.Cash - 2.0))`
   - `s.Cash -= repay`
   - `s.Debt = peakDebt - repay`
   - Nếu `s.Compliance < 20` → `Outcome.LicenseRevoked` (ưu tiên `F` trước `Completed`, kể cả T12).
   - Else nếu `s.Month == 12` → `Outcome.Completed`.
   - Else `s.Month++`.

### Phương trình bất biến kiểm toán dòng tiền từng tháng (khi không phá sản)
```text
(CashAfter + ReceivablesAfter - DebtAfter) - (OpeningCash + PriorReceivables - OpeningDebt)
  == Profit - 0.5 * Capex     (sai số <= 1e-9)
```

### Quy tắc xếp hạng (`GameSession.Rank()`)
- `Outcome.Playing` → `"-"`
- `Outcome != Outcome.Completed` (`Bankrupt` / `LicenseRevoked`) → `"F"`
- `Outcome == Outcome.Completed`:
  - `Profit >= 6.0 && Compliance >= 80` → `"S"`
  - Else `Profit >= 5.0` → `"A"`
  - Else `Profit >= 4.0` → `"B"` (Đạt)
  - Else → `"C"` (Chưa đạt)
- **Biên hiển thị (audit #14):** Khi `|Profit - 4.0| < 0.01`, `|PeakDebt - 4.0| < 0.01` hoặc `|Profit - 5.0| < 0.01`, `|Profit - 6.0| < 0.01`, UI hiển thị **4 chữ số thập phân** (`0.0000`) và bất đẳng thức rõ ràng (`≥ 4,0000`, `> 4,0000`).

---

## 6. `EstimateCosts` đồng nhất & kịch bản xấu — Sửa Audit #9

`CostEstimate` mở rộng từ Core (UI chỉ hiển thị, không tính lại):
- `PlannedLoadPercent` (tải dự kiến theo `d.Containers` hiện tại, không lấy `s.Load` kỳ trước!)
- `EstimatedOutflow`, `AvailableCash`, `ProjectedDebt` (cơ sở, không biến cố, giả định mua hết)
- `StressOutflow`, `StressPeakDebt` (kịch bản xấu nhất trong các biến cố hợp lệ tháng hiện tại: `farmer_breach` ×1.09, `reefer_surge` từ T7 — và nếu `s.Month` đủ điều kiện cả hai thì lấy max từng sự kiện riêng lẻ vì mỗi tháng tối đa 1 sự kiện!)
- `EstimatedRisk` (sau điều chỉnh `LinkedShare` và `Overload` hiện tại)
- `ProjectedQuality` (độ tươi dự kiến chưa có biến cố)
- `BreakEvenLots` (số lô đạt tối thiểu để bù chi cố định + lãi vay ở biên hiện tại, trả `-1` nếu biên âm)
- `LiquidityWarning` (`ProjectedDebt > 3.40`), `StressLiquidityWarning` (`StressPeakDebt > 4.0`), `OverloadWarning` (`n > s.Capacity`) — hiển thị **đồng thời**, cấm dùng `else if` ẩn cảnh báo.

---

## 7. Comparator hồi quy chung & Yêu cầu kiểm chứng C# — Sửa Audit #12, #13, #16

- Tạo `Tools/Shared/ReplayAssert.cs` dùng chung cho `Tools/Tests` và `Tools/Sim`:
  - Kiểm tra mọi trường `GameStateSnapshot` và mọi `MonthReportSnapshot` (kể cả `TotalProfitAfter`, `PeakDebt`, `OpeningCash`, `PriorReceivablesCollected`, `NewDebt`, `CollectedThisMonth`, `Repaid`, `ExportSales`, `SalvageRecovery`, `OffGradeRevenue`, `OffGradeKg`, `DelayDaysExact`, `Unsettled`, `EventKey`, `ForcedConsignment`).
  - Kiểm tra không có `NaN` / `Infinity` trên mọi trường `double`.
  - So khớp từng tiền tố (`1..k` lượt) và có test đột biến (cố ý đổi 1 trường trên fixture → bắt buộc throw).
- **Lưới kiểm cân bằng C# (`Tools/Sim`):**
  - 480 chiến thuật cố định: `n ∈ {3,4,5,6,7} × L ∈ {0,0.5,1} × R ∈ {0,1} × {AtFarm,AfterPacking} × {Upfront,Consignment} × cold ∈ {0,1} × exp ∈ {0,1}`. Ghi chú rõ số chiến thuật hiệu dụng khác nhau sau khi clamp công suất (`384`).
  - `Random` (seed quyết định riêng `"DECIDE." + seed`, không tiêu RNG môi trường), `RandomSafe` (giảm `n` để dự nợ ≤ `2.8`), `AdaptiveOld`, `Adaptive` (đề xuất), `noCold`, `noExpand`.
  - Tách `BankruptCount` và `LicenseRevokedCount`, tính trung vị chuẩn `(sorted[N/2-1] + sorted[N/2]) / 2.0`, khoảng tin cậy Wilson 95%.
  - **Cổng chấp nhận bằng C# .NET 8 (KHÔNG dùng Python thay thế):**
    - `480 × 200` seed (`0–199`) và `2.000` seed mới (`20000–21999`):
    - `Random < 15%`
    - `best fixed` trong **`35%–50%`** (không có fixed nào `≥ 50%`)
    - `Adaptive` trong **`70%–85%`**
    - Đối chứng 6 đánh đổi (tự do/liên kết, ký gửi/ngay, vườn/sau đóng, bộ/biển, kho/không kho, mở/giữ xưởng) và so sánh sai số vs tham chiếu `final.py` (`f1.log`/`f2.log`). Nếu lệch > `1e-9` hoặc đổi phân bố, phải giải thích trước khi chốt.
  - Xuất `Tools/Tests/Fixtures/replays.txt` (10 mã cố định bao phủ thắng, S/A/B/C, phá sản bước 2, mất PHC, `n=0`, T12, quá tải hợp lệ, `001` giữ số 0 đầu) để kiểm chéo .NET 8 vs Unity Editor vs Player.
