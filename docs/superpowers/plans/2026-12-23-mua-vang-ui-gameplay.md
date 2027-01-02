# Mùa Vàng Xuyên Biên Giới — Unity Gameplay Scene & uGUI Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Xây dựng 1 scene `Gameplay.unity` hoàn chỉnh với 4 panel uGUI + TextMeshPro (`MuaVang-SDF.asset`), tách sạch `MonthReportView`, `EndGameView` (thẻ nộp bài không cuộn), `HelpPopup` (4 thẻ + cảnh báo rủi ro/lỗi nhập), `LanguageBar` lớp cao nhất, sửa toàn bộ lỗi UX/bố cục/double-submit/EventSystem/hiệu năng và đạt kiểm thử trực quan trên 5 tỷ lệ màn hình × 3 ngôn ngữ.

**Architecture:** Một đường dựng UI duy nhất bố trí sẵn trong `Assets/_Project/Scenes/Gameplay.unity` (không tạo Canvas thứ hai bằng code trong `BuildUI`), tham chiếu serialized trực tiếp tới `GameRoot` (`GoldenSeasonView`) thay vì `FindObjectOfType`/`Type.GetType`. View chỉ đọc `GameStateSnapshot`, `MonthReportSnapshot`, `CostEstimate` từ `GameSession`; không chứa bất kỳ công thức kinh tế nào.

**Tech Stack:** Unity uGUI + TextMeshPro (`TextMeshProUGUI`, `TMP_InputField`), `CanvasScaler` (`1920×1080`, `match 0.5`), `ScrollRect`, `CanvasGroup`, Input System khớp `ProjectSettings`.

**Spec:** [2026-12-23-mua-vang-ui-l10n-spec.md](../specs/2026-12-23-mua-vang-ui-l10n-spec.md) · [2026-12-23-mua-vang-release-spec.md](../specs/2026-12-23-mua-vang-release-spec.md)

## Global Constraints

- Luồng 1 chiều: View chỉ gọi `GameSession.Play`, `GameSession.EstimateCosts`, `GameSession.State`, `GameSession.Reports`, `GameSession.ReplayCode`, `GameSession.Rank`. Cấm tính toán kinh tế trong `UI/`.
- Mọi chuỗi hiển thị qua `Localization.T/F` (0 chuỗi cứng). Tắt `richText = false` trên `TMP_InputField`, MSSV, Seed, và mã `ReplayCode`.
- Dùng `UITheme` token màu/spacing 8px-grid; mọi cặp chữ/nền đạt WCAG AA `>= 4.5:1`; vùng bấm `>= 44×44` px ở `1920×1080`.
- Đúng 1 `Canvas` và 1 `EventSystem` (khớp `activeInputHandler` đã khóa ở Env Plan Task 2).
- `DebugGameView.cs` bọc `#if UNITY_EDITOR || DEVELOPMENT_BUILD`, không gắn vào `Gameplay.unity`.

## Review Focus

1. **Nhấn đôi nút "Chốt tháng" hoặc giữ/nhấn `Enter` liên tiếp (audit #8):** phải khóa nút qua `_isSubmitting`, mở `MonthReportView` gắn đúng tháng `k`, và chỉ cho sang tháng `k+1` (hoặc `EndGameView`) sau thao tác bấm `Tiếp tục` riêng. → Test ở **Task 2 & Task 3**.
2. **Đổi ngôn ngữ `VI → EN → ZH` khi đang nhập MSSV/Seed dở, kéo slider dở, hoặc đang mở `EndGameView` (audit #10):** `LanguageBar` luôn nằm lớp cao nhất không bị che, đổi ngôn ngữ cập nhật cả lớp nền + lớp đang mở + thông báo copy mà **không** reset input, slider, toggle, focus hay tiêu RNG. → Test ở **Task 4, Step 1**.
3. **Rect cảnh báo ép ký gửi chiều cao âm (`offsetMin.y=0, offsetMax.y=-434`) & tràn ở `21:9` (`2560×1080`) / `1280×720` (audit #10):** mọi control phải nhìn thấy và cuộn được trong `DecisionScroll`/`HistoryScroll`, nút `Chốt tháng` ghim đáy không bị che ở cả 5 kích thước (`1280×720`, `1366×768`, `1920×1080`, `2560×1080`, `1440×900`). → Test ở **Task 2 & Task 5**.
4. **Dán mã/tên có rich text `<color=red>X</color>` hoặc clipboard bị chặn trên WebGL (audit #2, #10):** `richText = false` phải hiển thị nguyên văn không đổi màu/cỡ; nút `Copy` nếu lỗi clipboard phải bôi đen tự động `ReplayReadOnly` (`TMP_InputField` readOnly) kèm nhãn `copy_manual`. → Test ở **Task 4, Step 1**.
5. **Kéo slider liên tục ở T12 gây dựng lại toàn bộ lịch sử & vẽ lại `SparklineChart` (audit #18):** kéo slider chỉ chạy `RefreshForecastOnly()`, **không** gọi `_chart.SetData` hay nối lại 12 dòng lịch sử. → Test ở **Task 5, Step 1**.

---

### Task 1: Dựng `Assets/_Project/Scenes/Gameplay.unity`, `EventSystem` chuẩn & cập nhật `UITheme.cs` — Audit #11

**Brief độc lập:** Tạo scene `Assets/_Project/Scenes/Gameplay.unity` có đúng 1 `EventSystem` (khớp `activeInputHandler` trong `ProjectSettings`), 1 `GameRoot` (`GoldenSeasonView`), 1 `Canvas` (`1920×1080`, `match 0.5`) chứa sẵn khung Hierarchy chuẩn theo spec (`Start`, `Dashboard` gồm 4 vùng, `MonthReportView`, `EndGameView`, `HelpPopup`, `LanguageBar` trên cùng). Cập nhật `UITheme.cs` hỗ trợ `TMP_FontAsset` (`MuaVang-SDF.asset`), bổ sung kiểm độ tương phản WCAG AA ≥ 4.5:1 cho toàn bộ cặp token.

**Files:**
- Create: `Assets/_Project/Scenes/Gameplay.unity` (và `.meta`)
- Modify: `ProjectSettings/EditorBuildSettings.asset` (đưa `Gameplay.unity` lên index `0`)
- Modify: `Assets/_Project/Scripts/UI/UITheme.cs`
- Test: `Assets/_Project/Tests/PlayMode/SceneWiringTests.cs` (Unity Test Framework EditMode/PlayMode, hoặc script editor verifier)

**Interfaces:**
- Consumes: `Assets/_Project/Fonts/MuaVang-SDF.asset` (L10n Plan Task 4), `ProjectSettings/ProjectSettings.asset` (Env Plan Task 2).
- Produces: Scene `Gameplay.unity` có `Canvas` + `EventSystem` hợp lệ; `UITheme.SetTmpFont(TMP_FontAsset font)` và `UITheme.GetTmpFont() -> TMP_FontAsset`; `UITheme.ContrastRatio(Color fg, Color bg) -> float`.

**Dependency:** Env Plan Task 2 + L10n Plan Task 4.  
**Người phụ trách:** Worker Helium High (Unity UI Engineer).  
**Thời gian ước tính:** 4–6 giờ.  
**Phạm vi cấm:** Không tạo `Canvas` thứ hai trong runtime `BuildUI`; không để `DebugGameView` trong `Gameplay.unity`; không để `FindObjectOfType`/`Type.GetType` làm đường chính cho `EventSystem`.

- [ ] **Step 1: Write the failing test**

Tạo `Assets/_Project/Tests/PlayMode/SceneWiringTests.cs` (hoặc `EditMode`):
```csharp
[Test]
public void GameplayScene_HasSingleCanvasAndMatchingEventSystem()
{
    Assert.AreEqual(1, Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
    var es = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
    Assert.AreEqual(1, es.Length);
    Assert.AreEqual(1, es[0].GetComponents<BaseInputModule>().Length);
    Assert.AreEqual(0, Object.FindObjectsByType<DebugGameView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
}

[Test]
public void UITheme_MeetsWcagAA_Contrast()
{
    Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.TextPrimary, UITheme.CardBg), 4.5f);
    Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.TextMuted, UITheme.CardBg), 4.5f);
    Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.TextDark, UITheme.Gold), 4.5f);
    Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.TextDark, UITheme.Emerald), 4.5f);
    Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.TextPrimary, UITheme.CrimsonBg), 4.5f);
    Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.CrimsonText, UITheme.CrimsonBg), 4.5f);
}
```
(Nếu `TextMuted #8FAEA3` trên `CardBg #162C25` đạt `< 4.5:1`, chỉnh nhẹ độ sáng token trong `UITheme.cs` để qua chuẩn WCAG AA mà vẫn giữ sắc thái.)

- [ ] **Step 2: Run test to verify it fails**

Run: `& "<UNITY_EXE>" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/ui-wiring-red.xml -logFile Logs/ui-wiring-red.log`  
Expected: FAIL (`Gameplay.unity` chưa tồn tại, `UITheme.ContrastRatio` chưa định nghĩa).

- [ ] **Step 3: Implement `UITheme.cs` và tạo `Gameplay.unity` + cập nhật `EditorBuildSettings.asset`**

- Thêm `SetTmpFont`, `GetTmpFont`, `ContrastRatio` (theo công thức relative luminance WCAG 2.1) vào `UITheme.cs`.
- Tạo `Gameplay.unity` với cấu trúc object theo `ui-l10n-spec.md` §3; đảm bảo `LanguageBar` là con cuối cùng của `Canvas` (vẽ đè trên cùng).
- Đưa `Assets/_Project/Scenes/Gameplay.unity` làm scene enabled index `0` trong `EditorBuildSettings.asset`.

- [ ] **Step 4: Run test to verify it passes**

Run: `& "<UNITY_EXE>" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/ui-wiring-green.xml -logFile Logs/ui-wiring-green.log`  
Expected: PASS 100% test `SceneWiringTests` (kiểm file XML `failed="0"`).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Scenes/Gameplay.unity Assets/_Project/Scenes/Gameplay.unity.meta Assets/_Project/Scripts/UI/UITheme.cs ProjectSettings/EditorBuildSettings.asset Assets/_Project/Tests/
git commit -m "feat(ui): create Gameplay scene with single Canvas/EventSystem and WCAG AA UITheme"
```

**Tiêu chí từ chối:** Có >1 `Canvas` hoặc >1 `BaseInputModule`; `DebugGameView` gắn trong scene; bất kỳ cặp màu chính nào dưới `4.5:1`.  
**Bằng chứng bàn giao:** `Logs/ui-wiring-green.xml` (`failed="0"`), bảng tỷ lệ tương phản các cặp màu `UITheme`.

---

### Task 2: Tái cấu trúc `GoldenSeasonView.cs` (Dashboard 4 panel, cảnh báo đồng thời, khóa double-submit, 0 chuỗi cứng) — Audit #8, #9, #10, #14

**Brief độc lập:** Chuyển `GoldenSeasonView.cs` sang dùng tham chiếu serialized trên `Gameplay.unity` + `TextMeshProUGUI`/`TMP_InputField` (`richText = false` cho input). Sửa rect cảnh báo ép ký gửi không âm, đặt `DecisionPanel` và `LedgerPanel` trong `ScrollRect` (nút `Chốt tháng` ghim đáy). Hiển thị đồng thời tải dự kiến + nợ cơ sở + nợ đỉnh kịch bản xấu + lô hòa vốn (bỏ `else if`). Hiển thị 4 chữ số thập phân khi `|Profit - threshold| < 0.01` hoặc `|Debt - 4.0| < 0.01`. Khóa double-submit bằng `_isSubmitting`. Tách câu dự đoán ngắn tại T1/T5/T12. Bỏ toàn bộ chữ cứng (`SELECTED`, `OK`, `P&L`, `Seed`).

**Files:**
- Modify: `Assets/_Project/Scripts/UI/GoldenSeasonView.cs`
- Test: `Assets/_Project/Tests/PlayMode/DashboardBehaviorTests.cs`

**Interfaces:**
- Consumes: `GameSession`, `CostEstimate`, `Balance`, `Localization`, `UITheme` (Task 1), `MonthReportView` (Task 3), `EndGameView` (Task 4), `HelpPopup` (Task 4).
- Produces: `GoldenSeasonView` với các phương thức rõ trách nhiệm: `StartSession`, `RefreshLocalization`, `RefreshForecastOnly`, `RefreshHistoryAndChart`, `TryCloseMonth`, `FormatThresholdNumber(double val, double threshold)`.

**Dependency:** Task 1, Core Replay Plan Task 5, L10n Plan Task 2.  
**Người phụ trách:** Worker Helium High (Unity UI Engineer).  
**Thời gian ước tính:** 8–10 giờ.  
**Phạm vi cấm:** Không đưa công thức tính tiền/lãi/rủi ro/hạng vào `GoldenSeasonView.cs`; không còn chuỗi hiển thị cứng ngoài `Localization.T/F`.

- [ ] **Step 1: Write the failing test**

```csharp
[UnityTest]
public IEnumerator CloseMonth_DoubleClickOrRepeatedSubmit_AdvancesOnlyOneMonth()
{
    // Bắt đầu ván mới với MSSV="001", Seed="1"
    view.StartSessionForTest("001", "1", gradedMode: false);
    yield return null;
    view.TryCloseMonth();
    view.TryCloseMonth(); // lần 2 khi MonthReport đang mở / đang khóa submit
    yield return null;
    Assert.AreEqual(1, view.CompletedMonthsCount);
    Assert.IsTrue(view.IsMonthReportVisible);
}

[Test]
public void ForecastBox_ShowsOverloadAndStressDebtSimultaneously()
{
    view.StartSessionForTest("001", "1", gradedMode: false);
    view.SetContainersForTest(5);
    var text = view.GetForecastWarningText();
    Assert.IsTrue(text.Contains(Localization.T("est_warn_load")));
    Assert.IsTrue(view.GetPlannedLoadPercentShown() == 125);
}

[Test]
public void FormatThreshold_Shows4DecimalsNearBoundary()
{
    // Dùng CultureInfo.InvariantCulture cố định để không lệch giữa máy vi-VN và en-US
    Assert.AreEqual("3.9990", GoldenSeasonView.FormatThresholdNumber(3.999, 4.0));
    Assert.AreEqual("4.0000", GoldenSeasonView.FormatThresholdNumber(4.0, 4.0));
    Assert.AreEqual("2.50", GoldenSeasonView.FormatThresholdNumber(2.5, 4.0));
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `& "<UNITY_EXE>" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/dash-red.xml -logFile Logs/dash-red.log`  
Expected: FAIL (chưa có `_isSubmitting`, cảnh báo bị `else if` ẩn, còn chữ cứng, chưa tách `FormatThresholdNumber`).

- [ ] **Step 3: Implement refactored `GoldenSeasonView.cs`**

- Xóa nhánh tạo `Canvas` trùng trong `BuildUI()`; bind toàn bộ component `TextMeshProUGUI` / `TMP_InputField` từ scene.
- `OnValidateInput` trên ô MSSV/Seed chỉ chấp nhận `[A-Za-z0-9]`, giới hạn độ dài `20` / `16`; nếu paste chuỗi lỗi → hiển thị lỗi 3 phần (`input_error_*`) giữ nguyên giá trị để người dùng sửa.
- Chốt tháng: kiểm `_isSubmitting` → nếu `est.StressLiquidityWarning` thì mở `HelpPopup.ShowRiskConfirm` → sau xác nhận gọi `_game.Play(_d)` đúng 1 lần → mở `MonthReportView.Show(report, decision)` ghi rõ tháng `k` → chỉ reset `_isSubmitting = false` và hiển thị Dashboard tháng `k+1` (hoặc `EndGameView`) khi người dùng bấm `Tiếp tục` ở `MonthReportView`.
- Dùng `RefreshForecastOnly()` trong slider/toggle callbacks; `RefreshHistoryAndChart()` chỉ gọi khi start/close/đổi ngôn ngữ.
- Sửa rect `_forcedConsignTxt` chiều cao dương (`> 0`). Quét regex không còn `"SELECTED"`, `"P&L"`, `"Seed:"`, `"OK "` cứng trong `GoldenSeasonView.cs`.

- [ ] **Step 4: Run test to verify it passes**

Run: `& "<UNITY_EXE>" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/dash-green.xml -logFile Logs/dash-green.log`  
Expected: PASS `DashboardBehaviorTests` (`failed="0"`).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Scripts/UI/GoldenSeasonView.cs Assets/_Project/Tests/PlayMode/DashboardBehaviorTests.cs
git commit -m "feat(ui): refactor GoldenSeasonView for TMP, scroll layout, simultaneous warnings and single-submit lock"
```

**Tiêu chí từ chối:** Còn bất kỳ chuỗi cứng nào; còn nhánh `else if` che cảnh báo quá tải; còn double-submit; rect nào có `height <= 0`; gọi `BuildUI()` tạo Canvas thứ hai.  
**Bằng chứng bàn giao:** `Logs/dash-green.xml` + grep kiểm tra 0 chuỗi cứng (`SELECTED`, `"OK "`, `"P&L"`) trong `GoldenSeasonView.cs`.

---

### Task 3: Tách `MonthReportView.cs` (báo cáo tách kỳ & cầu nối dòng tiền 4 bước) — Audit #7, #8

**Brief độc lập:** Tạo component riêng `MonthReportView.cs` trình bày đúng cấu trúc sư phạm cho **tháng `k`** (hoàn toàn tách khỏi tin tháng `k+1`): tiêu đề `Báo cáo tháng k`, biến cố tháng `k` (từ `report.EventKey`), tóm tắt 3 dòng **Lựa chọn → Thị trường → Kết quả**, tách rõ lô qua kiểm (chưa bán nếu `Unsettled`) vs đã xuất bán (`ExportKg`), `OffGradeKg`, `DelayDaysExact` (`"—"` khi trống), bảng dòng tiền **4 bước đầy đủ** (Mở kỳ + thu nợ cũ → Chi/CAPEX/Vay/Nợ đỉnh → Doanh thu/Phải thu/Thu trong kỳ/Lãi → Trả gốc/Nợ cuối/Tiền cuối/PHC), giải thích ngắn cho T1/T5/T12, chế độ xem lại chỉ đọc (`isReviewMode = true`) từ lịch sử 12 tháng, và nút `Tiếp tục` duy nhất.

**Files:**
- Create: `Assets/_Project/Scripts/UI/MonthReportView.cs`
- Modify: `Assets/_Project/Scenes/Gameplay.unity` (nối reference)
- Test: `Assets/_Project/Tests/PlayMode/MonthReportViewTests.cs`

**Interfaces:**
- Consumes: `MonthReportSnapshot`, `Decision`, `Localization`, `UITheme`.
- Produces: `public sealed class MonthReportView : MonoBehaviour` với `Show(MonthReportSnapshot report, Decision decision, bool isReviewMode, Action onContinue)` và `RefreshLocalization()`.

**Dependency:** Task 2.  
**Người phụ trách:** Worker Helium High (Unity UI Engineer).  
**Thời gian ước tính:** 4 giờ.  
**Phạm vi cấm:** Không mutate snapshot hay `Decision`; không hiện tin tháng `k+1` trong popup tháng `k`; không tính lại công thức tiền trong View (chỉ đọc trường trên `MonthReportSnapshot`).

- [ ] **Step 1: Write the failing test**

```csharp
[Test]
public void MonthReport_UnsettledBankrupt_ShowsZeroSoldAndUnsettledLabel()
{
    var r = RunBankruptReport();
    reportView.Show(r, new Decision(), isReviewMode: false, null);
    var body = reportView.GetRenderedLedgerText();
    Assert.IsTrue(body.Contains(Localization.T("unsettled")));
    Assert.IsTrue(body.Contains("0.00"));
}

[Test]
public void MonthReport_ZeroLots_ShowsDashForDelay()
{
    var r = RunZeroLotReport();
    reportView.Show(r, new Decision { Containers = 0 }, isReviewMode: false, null);
    Assert.IsTrue(reportView.GetDelayDisplayText().Contains(Localization.T("delay_empty_dash")));
}

[Test]
public void MonthReport_RefreshLocalization_KeepsExactMonthNumber()
{
    var r = RunMonth1Report();
    reportView.Show(r, new Decision(), isReviewMode: true, null);
    Localization.Current = Lang.EN;
    reportView.RefreshLocalization();
    Assert.IsTrue(reportView.GetTitleText().Contains("1"));
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `& "<UNITY_EXE>" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/mr-red.xml -logFile Logs/mr-red.log`  
Expected: FAIL (`MonthReportView` chưa tồn tại).

- [ ] **Step 3: Implement `MonthReportView.cs` và gắn vào `Gameplay.unity`**

Dùng `ScrollRect` nội bộ cho màn hình nhỏ `1280×720`, nút `Tiếp tục` ghim đáy `>= 44px`, `CanvasGroup.blocksRaycasts = true` chặn click xuyên nền, tự động focus nút `Tiếp tục` khi mở và hỗ trợ `Esc` để đóng khi `isReviewMode == true`.

- [ ] **Step 4: Run test to verify it passes**

Run: `& "<UNITY_EXE>" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/mr-green.xml -logFile Logs/mr-green.log`  
Expected: PASS `MonthReportViewTests` (`failed="0"`).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Scripts/UI/MonthReportView.cs Assets/_Project/Scripts/UI/MonthReportView.cs.meta Assets/_Project/Scenes/Gameplay.unity Assets/_Project/Tests/PlayMode/MonthReportViewTests.cs
git commit -m "feat(ui): add MonthReportView with 4-step cash bridge and period isolation"
```

**Tiêu chí từ chối:** Hiện lẫn tin tháng `k+1` trong báo cáo tháng `k`; không tách được "qua kiểm" vs "đã bán" khi `Unsettled`; hiện số ngày chờ giả khi `n = 0`.  
**Bằng chứng bàn giao:** `Logs/mr-green.xml` + 3 ảnh chụp màn hình VI/EN/ZH (`1280×720` và `1920×1080`).

---

### Task 4: Tạo `EndGameView.cs` (thẻ nộp bài không cuộn, rich text OFF, copy/manual) & `HelpPopup.cs` (4 thẻ hướng dẫn + dialog + focus) — Audit #2, #10

**Brief độc lập:** Tạo `EndGameView.cs` chứa một **khung nộp bài không cuộn** hiển thị đầy đủ thông tin chấm (tên game, MSSV giữ `0` đầu, Seed, version/hash, tháng dừng, đạt/chưa đạt, rank, lãi, tiền, phải thu T12, nợ cuối & đỉnh, PHC, lý do dừng, 2 bài học chọn từ số liệu `lesson_*`, câu hỏi nộp, mã replay đầy đủ tự xuống dòng thị giác trong `TMP_InputField` readOnly với `richText = false`). Có fallback `copy_manual` khi clipboard lỗi. Tạo `HelpPopup.cs` (4 thẻ `how_1..4` có `Bỏ qua`, popup `RiskConfirm`, `InvalidInput`, `RestartConfirm`, focus trap + trả focus + `CanvasGroup` blocker).

**Files:**
- Create: `Assets/_Project/Scripts/UI/EndGameView.cs`
- Create: `Assets/_Project/Scripts/UI/HelpPopup.cs`
- Modify: `Assets/_Project/Scenes/Gameplay.unity` (nối reference, xác nhận `LanguageBar` ở trên cùng)
- Test: `Assets/_Project/Tests/PlayMode/EndAndPopupTests.cs`

**Interfaces:**
- Consumes: `GameSession`, `Balance`, `Localization`, `UITheme`.
- Produces:
  - `EndGameView`: `Show(GameSession session, bool isGradedMode, Action onRestart)`, `RefreshLocalization()`, `CopyReplayCode()`.
  - `HelpPopup`: `ShowOnboarding(Action onDone)`, `ShowRiskConfirm(double stressPeakDebt, Action onConfirm, Action onCancel)`, `ShowError(string key)`, `ShowRestartConfirm(Action onConfirm)`, `RefreshLocalization()`.

**Dependency:** Task 2.  
**Người phụ trách:** Worker Helium High (Unity UI Engineer).  
**Thời gian ước tính:** 5 giờ.  
**Phạm vi cấm:** Không bật `richText` trên dữ liệu MSSV/Seed/ReplayCode; không để `EndGameView` hoặc `HelpPopup` che `LanguageBar`; không dùng cuộn ẩn thông tin trong thẻ nộp bài.

- [ ] **Step 1: Write the failing test**

```csharp
[Test]
public void EndGameView_SubmissionCard_DisablesRichTextAndIncludesAllFields()
{
    var s = CreateCompletedSession("001", "2026");
    endView.Show(s, isGradedMode: true, null);
    Assert.IsFalse(endView.ReplayField.richText);
    var card = endView.GetSubmissionCardText();
    Assert.IsTrue(card.Contains("001") && card.Contains("2026") && card.Contains(Balance.RulesetVersion) && card.Contains(Balance.RulesetHash));
    Assert.IsFalse(endView.HasVerticalScrollOnSubmissionCard);
}

[Test]
public void EndGameView_LanguageBarRemainsAboveModal()
{
    endView.Show(CreateCompletedSession("001", "1"), false, null);
    Assert.Greater(languageBarTransform.GetSiblingIndex(), endView.transform.GetSiblingIndex());
}

[Test]
public void HelpPopup_SkipAndFocusRestore()
{
    bool done = false;
    helpPopup.ShowOnboarding(() => done = true);
    Assert.IsTrue(helpPopup.gameObject.activeSelf);
    helpPopup.ClickSkipForTest();
    Assert.IsTrue(done);
    Assert.IsFalse(helpPopup.gameObject.activeSelf);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `& "<UNITY_EXE>" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/end-red.xml -logFile Logs/end-red.log`  
Expected: FAIL (`EndGameView`, `HelpPopup` chưa tồn tại).

- [ ] **Step 3: Implement `EndGameView.cs` và `HelpPopup.cs`**

Đảm bảo `CopyReplayCode()` bọc `try/catch` khi ghi `GUIUtility.systemCopyBuffer`; khi lỗi hoặc rỗng (hoặc trên WebGL khi cần dự phòng) tự `SelectAll()` trên `TMP_InputField` readOnly và hiện nhãn `copy_manual`. Chọn 2 bài học `lesson_*` từ số liệu thực (`peakDebt > 3.4` → `lesson_cash`; `destroyed > 0` → `lesson_phc`; `coldStorageReadyMonth > 0` → `lesson_cold`; `expandReadyMonth > 0` → `lesson_expand`; mặc định kèm `lesson_next`). Hỗ trợ `Esc` đóng popup an toàn, lưu và trả lại `EventSystem.current.SetSelectedGameObject(previousSelected)`.

- [ ] **Step 4: Run test to verify it passes**

Run: `& "<UNITY_EXE>" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/end-green.xml -logFile Logs/end-green.log`  
Expected: PASS `EndAndPopupTests` (`failed="0"`).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Scripts/UI/EndGameView.cs Assets/_Project/Scripts/UI/EndGameView.cs.meta Assets/_Project/Scripts/UI/HelpPopup.cs Assets/_Project/Scripts/UI/HelpPopup.cs.meta Assets/_Project/Scenes/Gameplay.unity Assets/_Project/Tests/PlayMode/EndAndPopupTests.cs
git commit -m "feat(ui): add non-scrolling EndGame submission card and accessible HelpPopup"
```

**Tiêu chí từ chối:** Thẻ nộp bài cần cuộn mới thấy mã replay hoặc `RulesetHash`; `richText` còn bật trên ô mã; `LanguageBar` bị che khi mở EndGame/Popup.  
**Bằng chứng bàn giao:** `Logs/end-green.xml` + ảnh chụp `EndGameView` hiển thị đủ 100% mã 12 lượt trên cả `1280×720` và `1920×1080`.

---

### Task 5: Tối ưu `SparklineChart.cs`, cô lập `DebugGameView.cs` & Kiểm tra 5 kích thước × 3 ngôn ngữ — Audit #10, #18, #19

**Brief độc lập:** Cập nhật `SparklineChart.cs` chỉ gọi `SetVerticesDirty()` khi dữ liệu thực sự thay đổi (không vẽ lại khi kéo slider ở T12). Bọc `DebugGameView.cs` trong `#if UNITY_EDITOR || DEVELOPMENT_BUILD` và xác nhận build release không chứa giao diện phụ. Chụp kiểm mắt đủ **5 tỷ lệ/kích thước × 3 ngôn ngữ** (`1280×720`, `1366×768`, `1920×1080`, `2560×1080`, `1440×900` × `VI`, `EN`, `ZH`) và điền `QA/UxVisualAudit.md` kèm điểm **UX Heuristics** (Krug + Nielsen + Quick Diagnostic).

**Files:**
- Modify: `Assets/_Project/Scripts/UI/SparklineChart.cs`
- Modify: `Assets/_Project/Scripts/UI/DebugGameView.cs`
- Create: `QA/UxVisualAudit.md`
- Test: `Assets/_Project/Tests/PlayMode/SparklinePerfTests.cs`

**Interfaces:**
- Consumes: Task 1–4.
- Produces: `SparklineChart.SetData` (chỉ dirty khi count hoặc phần tử cuối/bất kỳ đổi), `SparklineChart.DirtyCount` (chỉ để kiểm trong test `#if UNITY_INCLUDE_TESTS` hoặc property read-only nhẹ), `DebugGameView` loại khỏi release build.

**Dependency:** Task 2, Task 3, Task 4.  
**Người phụ trách:** Worker Helium High (Unity UI/QA Engineer).  
**Thời gian ước tính:** 4–5 giờ.  
**Phạm vi cấm:** Không xóa `DebugGameView.cs` (chỉ cô lập bằng `#if`); không tự nhận đạt kiểm mắt nếu chưa mở ảnh chụp ở cả 5 kích thước.

- [ ] **Step 1: Write the failing test**

```csharp
[Test]
public void Sparkline_DoesNotRedrawWhenDataUnchanged()
{
    var dataA = new List<float> { 6f, 5.5f, 7f };
    var dataB = new List<float> { 0f, -0.5f, 1.2f };
    chart.SetData(dataA, dataB);
    int afterFirst = chart.RebuildVersion;
    chart.SetData(dataA, dataB); // cùng dữ liệu -> không dirty lại
    Assert.AreEqual(afterFirst, chart.RebuildVersion);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `& "<UNITY_EXE>" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/spark-red.xml -logFile Logs/spark-red.log`  
Expected: FAIL (`RebuildVersion` chưa có hoặc tăng khi dữ liệu y hệt).

- [ ] **Step 3: Implement guard trong `SparklineChart.cs` & `#if` trong `DebugGameView.cs`**

So sánh phần tử `_cash` và `_profit` (`Mathf.Approximately`) trước khi copy và gọi `SetVerticesDirty()`. Bọc nội dung `DebugGameView.cs` trong `#if UNITY_EDITOR || DEVELOPMENT_BUILD` để player release hoàn toàn không chạy IMGUI.

- [ ] **Step 4: Run test & hoàn thành ma trận kiểm mắt 5×3 trong `QA/UxVisualAudit.md`**

Run: `& "<UNITY_EXE>" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/spark-green.xml -logFile Logs/spark-green.log`  
Expected: PASS (`failed="0"`). Chụp và kiểm 15 khung (`5 kích thước × 3 ngôn ngữ`) không tràn chữ, không cắt dấu Việt kép/chữ Hán, không che `LanguageBar`, mọi nút bấm `>= 44px` trên `1920×1080`, điền điểm Quick Diagnostic (mục tiêu `9–10/10`, `0` lỗi Severity `3–4`).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Scripts/UI/SparklineChart.cs Assets/_Project/Scripts/UI/DebugGameView.cs Assets/_Project/Tests/PlayMode/SparklinePerfTests.cs QA/UxVisualAudit.md
git commit -m "perf(ui): avoid redundant Sparkline redraws, guard DebugGameView and log 5x3 visual audit"
```

**Tiêu chí từ chối:** `SparklineChart` vẫn dirty khi kéo slider; `DebugGameView` lộ trong release build; thiếu bất kỳ ô nào trong ma trận `5 kích thước × 3 ngôn ngữ`; còn lỗi UX Severity 3–4.  
**Bằng chứng bàn giao:** `Logs/spark-green.xml` + `QA/UxVisualAudit.md` + thư mục ảnh chụp kiểm mắt ngoài `Assets/` (lưu `QA/screenshots/`).
