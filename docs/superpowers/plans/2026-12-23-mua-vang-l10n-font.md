# Mùa Vàng Xuyên Biên Giới — Localization (VI/EN/ZH) & TMP Font Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Đưa bảng dịch `loc-lab.txt` (168+ key VI/EN/ZH) chuẩn hóa vào `Assets/_Project/Resources/loc.txt`, chặn mọi lỗi dịch ở build-time qua `LocChecks`, đóng gói font tĩnh `NotoSansSC-Regular.ttf` + `OFL.txt` tạo `MuaVang-SDF.asset`, và khóa 0 glyph thiếu bằng `GlyphCheck`.

**Architecture:** Tách kiểm tra nội dung `loc.txt` vào `Tools/Tests/LocChecks.cs` (chạy được ngoài Unity qua `.NET 8`), giữ `Localization.cs` có fallback cột VI lúc runtime mà không nuốt lỗi trong test/build. Font TMP static tạo bằng `Assets/_Project/Editor/Charset.txt` (NFC, nằm ngoài `Resources/`) và xác minh bằng `TMP_FontAssetUtilities.GetCharacterFromFontAsset`.

**Tech Stack:** UTF-8 (không BOM), C# 9 (`net8.0`), Unity TextMeshPro (`TMP_FontAsset`, `TMP_FontAssetUtilities`), Noto Sans SC Regular (OFL 1.1).

**Spec:** [2026-12-23-mua-vang-ui-l10n-spec.md](../specs/2026-12-23-mua-vang-ui-l10n-spec.md)

## Global Constraints

- Mọi chuỗi hiển thị đi qua `Localization.T/F` + `Assets/_Project/Resources/loc.txt` đủ 4 cột `key|vi|en|zh` (UTF-8, newline nhất quán).
- Cấm hardcode chữ UI (bao gồm `"SELECTED"`, `"OK"`, `"P&L"`, `"Seed"`).
- Font tĩnh đóng gói kèm giấy phép `OFL.txt`; không phụ thuộc font cài sẵn trên máy Windows/Mac/WebGL.
- `Charset.txt` đặt tại `Assets/_Project/Editor/Charset.txt`, không đặt trong `Resources/`.
- `GlyphCheck` bắt buộc fail nếu thiếu `> 0` glyph.

## Review Focus

1. **Dòng `loc.txt` có dư dấu `|`, thiếu cột, ô trống, trùng key, hoặc UTF-8 BOM ở dòng 1 (audit #15):** `LocChecks` phải bắt chính xác số dòng + tên key và fail exit `1`; `Localization.cs` runtime phải cắt BOM và xử lý escape `\\n` thành xuống dòng thật. → Test ở **Task 1, Step 1** & **Task 2, Step 1**.
2. **Placeholder `{0}` / `{1}` lệch giữa cột VI, EN, ZH hoặc gọi `F(key)` sai số tham số:** `LocChecks` phải bắt lệch tập placeholder; `Localization.F` runtime không được crash ứng dụng mà trả pattern an toàn đã ghi log cảnh báo ở Editor/Dev. → Test ở **Task 1, Step 1** & **Task 2, Step 1**.
3. **Số hằng trong text (`loc.txt`) lệch với `Balance.cs` v2.3.0 (ví dụ ghi `1.6 tỷ` kho cũ thay `2,40 tỷ`, `8%` thay `9%`, `15 điểm` thay `12 điểm`):** `LocChecks` phải đối chiếu trực tiếp các câu mô tả chi phí/sự kiện/ngưỡng với hằng số `Balance`/`Events`. → Test ở **Task 1, Step 1**.
4. **Dấu tiếng Việt kép (`ễ`, `ự`, `ằ`, `ớ`, `ộ`, `ử`), chữ Hán (`嫩黄`, `寄售`, `跨境黄金季`) hoặc ký hiệu (`≥`, `−`, `✓`, `▲`, `—`, `→`) bị ô vuông trong WebGL/máy sạch (audit #11):** `LocCharsetExporter` phải chuẩn hóa NFC và gộp đủ ASCII + ký hiệu động; `GlyphCheck` phải quét từng codepoint bằng API TMP và fail nếu thiếu `> 0`. → Test ở **Task 3–4, Step 1–4**.
5. **Chưa có người bản ngữ duyệt cột EN/ZH:** ghi rõ trạng thái `PENDING NATIVE REVIEW` trong `QA/LocReview.md` (không tự nhận đã duyệt bản ngữ). → Kiểm ở **Task 2, Step 4**.

---

### Task 1: Tạo trình kiểm định `Tools/Tests/LocChecks.cs` (Build-time Gate) — Audit #15

**Brief độc lập:** Viết `Tools/Tests/LocChecks.cs` (tích hợp chạy trong `Tools/Tests/Program.cs`) để kiểm định `Assets/_Project/Resources/loc.txt`: đúng 4 cột, không trùng key, không ô rỗng, chuẩn hóa kiểm BOM, khớp tập placeholder `{n}` giữa VI/EN/ZH, đủ key động bắt buộc (`news_m1..12`, `ev_desc_<Events.All>`, `<Outcome>`, `rank_S/A/B/C/F`, `how_1..4`, 9 key `lesson_*`), và khớp các số hằng kinh tế quan trọng với `Balance`/`Events` `v2.3.0`.

**Files:**
- Create: `Tools/Tests/LocChecks.cs`
- Modify: `Tools/Tests/Program.cs` (gọi `LocChecks.RunAll(...)`)
- Test: chạy trên `loc.txt` hiện tại (đỏ) và trên fixture chuỗi lỗi cố ý

**Interfaces:**
- Consumes: `Assets/_Project/Resources/loc.txt`, `Game.Core.Balance`, `Game.Core.Events`, `Game.Core.Outcome`.
- Produces: `public static class LocChecks` với `public static IReadOnlyList<string> ValidateText(string content, bool checkNumericAlignment = true)` và `public static void RunAll(string locPath)`.

**Dependency:** Core Replay Plan Task 3 (`Balance`/`Events` `v2.3.0` đã xong).  
**Người phụ trách:** Worker Helium High (L10n/Tooling Engineer).  
**Thời gian ước tính:** 2 giờ.  
**Phạm vi cấm:** Không sửa `Assets/_Project/Scripts/Core/*.cs`, không bỏ qua lỗi dòng sai.

- [ ] **Step 1: Write the failing test**

Thêm các ca unit test trong `Tools/Tests/LocChecks.cs`:
```csharp
Check("Loc_RejectDuplicateKey", LocChecks.ValidateText("k|a|b|c\nk|d|e|f", false).Any(e => e.Contains("DUPLICATE")));
Check("Loc_RejectExtraPipe", LocChecks.ValidateText("k|a|b|c|d", false).Any(e => e.Contains("COL_COUNT")));
Check("Loc_RejectMissingColumn", LocChecks.ValidateText("k|a|b", false).Any(e => e.Contains("COL_COUNT")));
Check("Loc_RejectEmptyCell", LocChecks.ValidateText("k|a||c", false).Any(e => e.Contains("EMPTY_CELL")));
Check("Loc_RejectPlaceholderMismatch", LocChecks.ValidateText("k|Thang {0}|Month {1}|第{0}月", false).Any(e => e.Contains("PLACEHOLDER")));
Check("Loc_AcceptBomCleanly", LocChecks.ValidateText("\uFEFFk|Thang {0}|Month {0}|第{0}月", false).Count == 0);
Check("Loc_ProjectFileValid", LocChecks.ValidateFile(LocChecks.ResolveRepoFile("Assets/_Project/Resources/loc.txt")).Count == 0);
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet run --project Tools/Tests`  
Expected: FAIL compile (`LocChecks` chưa tồn tại) và khi đã tạo validator, `Loc_ProjectFileValid` phải FAIL trên `loc.txt` `v2.2.1` cũ (111 key, thiếu `how_1..4`, `lesson_*`, còn số `1.6 tỷ`, `8%`, `15 điểm`).

- [ ] **Step 3: Implement `Tools/Tests/LocChecks.cs` và gọi trong `Tools/Tests/Program.cs`**

Kiểm tra các key bắt buộc:
- `news_m1`..`news_m12`
- `ev_desc_<key>` và `<key>` cho cả 8 sự kiện trong `Events.All`
- `Completed`, `Bankrupt`, `LicenseRevoked`, `rank_S`, `rank_A`, `rank_B`, `rank_C`, `rank_F`
- `how_1`..`how_4`, `goal`, `practice`, `graded`, `help`, `skip`, `next`, `back`, `confirm`, `cancel`, `selected`, `id_invalid`, `seed_invalid`, `confirm_risk`, `unsettled`, `delay_empty_dash`, `break_even_lots`, `quality_est`, `legacy_code_notice`, `version_mismatch`, `copy_manual`
- `lesson_cash`, `lesson_source`, `lesson_test`, `lesson_route`, `lesson_pay`, `lesson_cold`, `lesson_expand`, `lesson_phc`, `lesson_next`
- Kiểm số liệu khớp `v2.3.0` bằng regex chặt: `ev_desc_farmer_breach` chứa `9%`, `ev_desc_rain_damage` chứa `12`, `ev_desc_late_payment` chứa `80%`, `cold` chứa `2,40`/`2.40`, `expand` khớp `\b1\s*(tỷ|B)\b|10亿`.

- [ ] **Step 4: Run test để xác nhận unit tests `Loc_Reject*` PASS và `Loc_ProjectFileValid` đang ĐỎ (sẵn sàng cho Task 2)**

Run: `dotnet run --project Tools/Tests`  
Expected: Toàn bộ `Loc_Reject*` và `Loc_AcceptBomCleanly` PASS; duy nhất `Loc_ProjectFileValid` báo rõ danh sách key thiếu/lệch số của `v2.2.1` cũ.

- [ ] **Step 5: Commit**

```bash
git add Tools/Tests/LocChecks.cs Tools/Tests/Program.cs
git commit -m "test(l10n): add build-time LocChecks validator for keys, columns, placeholders and v2.3.0 numbers"
```

**Tiêu chí từ chối:** Không bắt dư dấu `|`; không bắt lệch `{0}` vs `{1}`; không đối chiếu số liệu `v2.3.0`.  
**Bằng chứng bàn giao:** Output của `LocChecks` chỉ rõ các dòng thiếu/lệch trên `loc.txt` `v2.2.1` cũ.

---

### Task 2: Hợp nhất `loc.txt` `v2.3.0` (168+ key VI/EN/ZH) & Sửa `Localization.cs` — Audit #10, #15

**Brief độc lập:** Chuyển nội dung từ `D:/User/HUCE/HK1_2627/MuaVang-Audit-d5dcc73a/loc-lab.txt` (168 key) sang `Assets/_Project/Resources/loc.txt` (UTF-8 không BOM, LF), cập nhật/bổ sung đầy đủ các key `v2.3.0` mới để pass `LocChecks` (`0` lỗi), sửa `Localization.cs` giải mã `\\n` → `\n` và ghi log cảnh báo ở Editor/Dev khi thiếu key hoặc lỗi `FormatException`, giữ fallback VI an toàn lúc runtime.

**Files:**
- Modify: `Assets/_Project/Resources/loc.txt`
- Modify: `Assets/_Project/Scripts/UI/Localization.cs`
- Create: `QA/LocReview.md` (danh sách câu EN/ZH chờ người bản ngữ duyệt + đối chiếu từ điển thuật ngữ)

**Interfaces:**
- Consumes: `D:/User/HUCE/HK1_2627/MuaVang-Audit-d5dcc73a/loc-lab.txt`, `Tools/Tests/LocChecks.cs` (Task 1).
- Produces: `Assets/_Project/Resources/loc.txt` (`>= 180` key sạch, UTF-8 không BOM, đủ 3 cột VI/EN/ZH), `Localization.T(string key)`, `Localization.F(string key, params object[] args)`, `Localization.HasKey(string key)`.

**Dependency:** Task 1.  
**Người phụ trách:** Worker Helium High (L10n Engineer).  
**Thời gian ước tính:** 2–3 giờ.  
**Phạm vi cấm:** Không xóa key đang được `GoldenSeasonView.cs` dùng khi chưa chuyển giao xong cho UI plan; không để chuỗi tiếng Việt không dấu hoặc `\n` hiển thị chữ thường.

- [ ] **Step 1: Xác nhận `Loc_ProjectFileValid` hiện đang FAIL**

Đã xác nhận ở Task 1, Step 4 (số lỗi > 0).

- [ ] **Step 2: Hợp nhất `loc.txt` và bổ sung các key còn thiếu cho `v2.3.0`**

1. Sao chép nền 168 key từ `loc-lab.txt` sang `Assets/_Project/Resources/loc.txt` (UTF-8 không BOM, LF).
2. Bổ sung các key UI/validation/submission còn thiếu: `delay_empty_dash`, `break_even_lots`, `quality_est`, `replay_mode_draft`, `replay_mode_submit`, `version_mismatch`, `legacy_code_notice`, `input_error_empty`, `input_error_too_long`, `input_error_invalid_char`, `history_ok_short`, `history_pnl_short`, `seed_badge_label`, `border_est_detail`, `ledger_cost_detail`, `predict_t1`, `predict_t5`, `predict_t12`, `btn_review_short` (dùng key chuẩn `unsettled` đã có sẵn). Chuẩn hóa LF + newline cuối tệp.
3. Rà soát câu `rank_S`, `rank_A`, `rank_B`, `rank_C`, `rank_F` nêu rõ bất đẳng thức `≥ 4`, `≥ 5`, `≥ 6`, `PHC ≥ 80`, `< 4`, `PHC < 20`.
4. Sửa `Localization.cs`: chỉ chấp nhận `cols.Length == expectedCols` (không nhận dòng dư `|` rồi trượt cột), giải mã `\\n` thành `\n`, thêm `#if UNITY_EDITOR || DEVELOPMENT_BUILD` `Debug.LogWarning` khi thiếu key / lỗi `FormatException`, thêm `HasKey(string key)`.

- [ ] **Step 3: Chạy `Tools/Tests` kiểm tra `LocChecks` PASS**

Run: `dotnet run --project Tools/Tests`  
Expected: `Loc_ProjectFileValid` PASS (`0` lỗi), `ALL <N> TESTS PASSED!`.

- [ ] **Step 4: Ghi biên bản rà thuật ngữ `QA/LocReview.md`**

Liệt kê toàn bộ key thêm/sửa so với `v2.2.1` (`>= 69` dòng), đối chiếu thuật ngữ (PHC, Cadimi, Vàng O, Ký gửi, Trả ngay, Luồng đỏ, Nợ đỉnh, Hàng dạt ngoài cont), đánh dấu rõ `EN/ZH: PENDING NATIVE REVIEW`.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Resources/loc.txt Assets/_Project/Scripts/UI/Localization.cs QA/LocReview.md
git commit -m "feat(l10n): migrate v2.3.0 VI/EN/ZH loc table and harden Localization parser"
```

**Tiêu chí từ chối:** `LocChecks` còn ≥1 lỗi; lưu `loc.txt` có UTF-8 BOM lỗi hoặc `\n` chữ thô; tự nhận EN/ZH đã được người bản ngữ duyệt; còn nhận dòng dư `|` trong `Localization.cs`.  
**Bằng chứng bàn giao:** Số lượng key cuối cùng, log `Loc_ProjectFileValid` PASS, file `QA/LocReview.md`.

---

### Task 3: Cập nhật `LocCharsetExporter.cs`, Nhập Font tĩnh `NotoSansSC-Regular.ttf` + `OFL.txt` — Audit #11

**Brief độc lập:** Sửa `Assets/_Project/Editor/LocCharsetExporter.cs` để trích xuất ký tự từ 3 cột giá trị của `loc.txt`, chuẩn hóa Unicode **NFC**, bổ sung đầy đủ ASCII input + ký hiệu động (`≥`, `≤`, `−`, `✓`, `▲`, `●`, `—`, `·`, `→`, `←`, `|`, `-`, ngoặc, `%`), xuất ra **`Assets/_Project/Editor/Charset.txt`** (không xuất vào `Resources/`). Thêm font tĩnh **`NotoSansSC-Regular.ttf`** (có giấy phép `OFL.txt`, kiểm SHA-256 ghi vào `QA/FontManifest.md`).

**Files:**
- Modify: `Assets/_Project/Editor/LocCharsetExporter.cs`
- Create: `Assets/_Project/Editor/Charset.txt` (sinh bởi MenuItem)
- Create: `Assets/_Project/Fonts/NotoSansSC-Regular.ttf`
- Create: `Assets/_Project/Fonts/OFL.txt`
- Create: `QA/FontManifest.md`
- Delete (nếu từng tạo): `Assets/_Project/Resources/tmp_charset.txt`

**Interfaces:**
- Consumes: `Assets/_Project/Resources/loc.txt` (Task 2), Unity Editor (Env Plan Task 2).
- Produces: `Assets/_Project/Editor/Charset.txt` (tập ký tự NFC duy nhất, `>= 617` ký tự), `Assets/_Project/Fonts/NotoSansSC-Regular.ttf` + `OFL.txt`.

**Dependency:** Task 2 + Env Plan Task 2 (có Unity Editor).  
**Người phụ trách:** Worker Helium High (Unity/Font Engineer).  
**Thời gian ước tính:** 2 giờ.  
**Phạm vi cấm:** Không đóng `Charset.txt` vào `Resources/`; không commit font không rõ nguồn gốc hoặc thiếu `OFL.txt`; không dùng bản variable font `[wght]` làm font sản phẩm nếu chưa xác minh render tĩnh.

- [ ] **Step 1: Kiểm tra trạng thái hiện tại (FAIL: xuất sai vào `Resources/tmp_charset.txt`, chưa có `Fonts/`)**

Run: `Test-Path 'Assets/_Project/Fonts/NotoSansSC-Regular.ttf'; Test-Path 'Assets/_Project/Fonts/OFL.txt'; Select-String -Path 'Assets/_Project/Editor/LocCharsetExporter.cs' -Pattern 'Normalize|Editor/Charset.txt'`  
Expected: `False`, `False`, không có match.

- [ ] **Step 2: Sửa `LocCharsetExporter.cs` và thêm font tĩnh + `OFL.txt`**

1. Tải bản static Regular từ nguồn Google Fonts chính thức (`Noto Sans SC Regular`) kèm `OFL.txt`, ghi rõ URL nguồn, ngày tải, kích thước byte và SHA-256 vào `QA/FontManifest.md` (đối chiếu tham khảo với bản variable SHA-256 `A3041811A78C361B1DE50F953C805E0244951C21C5BD412F7232EF0D899AF0DA` từ audit).
2. Sửa `LocCharsetExporter.cs`: parse đúng cột 1/2/3 (bỏ comment `#`), gọi `.Normalize(NormalizationForm.FormC)`, thêm bộ ký tự động `"0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz.,:;+-*/%()[]{}|?!→←▲●✓−≥≤—·–…'\" "`, xuất sang `Assets/_Project/Editor/Charset.txt`, thêm `[MenuItem]` và public static method `ExportCharset()` cho batchmode `-executeMethod`.

- [ ] **Step 3: Chạy `LocCharsetExporter.ExportCharset` qua Unity batchmode**

Run: `& "<UNITY_EXE>" -batchmode -nographics -quit -projectPath . -executeMethod Game.EditorTools.LocCharsetExporter.ExportCharset -logFile Logs/charset.log`  
Expected: Exit `0`, sinh `Assets/_Project/Editor/Charset.txt` (`>= 617` ký tự duy nhất, UTF-8 không BOM), không tồn tại `Assets/_Project/Resources/tmp_charset.txt`.

- [ ] **Step 4: Xác nhận `Charset.txt` đủ dấu Việt kép, CJK & ký hiệu đặc biệt**

Run: `python -c "s=open('Assets/_Project/Editor/Charset.txt',encoding='utf-8').read(); need='ễựằớộử嫩黄寄售跨境黄金季≥≤−✓▲●—→'; miss=[c for c in need if c not in s]; print('len=',len(s),'miss=',miss); assert not miss"`  
Expected: `len= ... miss= []` (exit `0`).

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Editor/LocCharsetExporter.cs Assets/_Project/Editor/Charset.txt Assets/_Project/Fonts/ QA/FontManifest.md
git commit -m "feat(fonts): bundle static NotoSansSC Regular with OFL and NFC editor charset exporter"
```

**Tiêu chí từ chối:** `Charset.txt` còn nằm trong `Resources/`; thiếu `OFL.txt` hoặc SHA-256 trong `QA/FontManifest.md`; thiếu bất kỳ ký tự nào trong bộ `need`.  
**Bằng chứng bàn giao:** `QA/FontManifest.md`, output `python` xác nhận `miss= []`, `Logs/charset.log`.

---

### Task 4: Tạo TMP Font Asset `MuaVang-SDF.asset` & Trình kiểm `Editor/GlyphCheck.cs` — Audit #11

**Brief độc lập:** Tạo `Assets/_Project/Fonts/MuaVang-SDF.asset` (SDF Static, Characters from File `Assets/_Project/Editor/Charset.txt`, atlas `2048×2048`, padding `6`, mở rộng lên `4096×2048` hoặc tách fallback Latin/VI + CJK nếu atlas đầy). Viết `Assets/_Project/Editor/GlyphCheck.cs` dùng `TMP_FontAssetUtilities.GetCharacterFromFontAsset` quét từng codepoint trong `Charset.txt` + toàn bộ text trong `loc.txt`, fail nếu thiếu `> 0`.

**Files:**
- Create: `Assets/_Project/Fonts/MuaVang-SDF.asset` (và `.meta`)
- Create: `Assets/_Project/Editor/GlyphCheck.cs`
- Test: chạy Unity batchmode `-executeMethod Game.EditorTools.GlyphCheck.RunCli`

**Interfaces:**
- Consumes: Task 3 (`NotoSansSC-Regular.ttf`, `Charset.txt`), `Assets/_Project/Resources/loc.txt`.
- Produces: `Assets/_Project/Fonts/MuaVang-SDF.asset` (dùng trực tiếp bởi UI plan), `Game.EditorTools.GlyphCheck.RunCli()` (exit `0` khi `0` glyph thiếu, exit `1` khi thiếu) và `Game.EditorTools.GlyphCheck.VerifyOrThrow()` (được `BuildScripts` gọi trước khi đóng gói).

**Dependency:** Task 3.  
**Người phụ trách:** Worker Helium High (Unity/Font Engineer).  
**Thời gian ước tính:** 2–3 giờ.  
**Phạm vi cấm:** Không dùng Dynamic Font Asset trỏ OS font; không bỏ qua ký tự fallback missing; không thêm asset font thứ hai dư thừa nếu 1 atlas `2048×2048` hoặc `4096×2048` đủ chỗ.

- [ ] **Step 1: Viết `Assets/_Project/Editor/GlyphCheck.cs` và xác nhận FAIL trước khi tạo SDF asset**

Dùng `AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/MuaVang-SDF.asset")`; đọc từng rune/char NFC từ `Charset.txt` và `loc.txt`, gọi `TMP_FontAssetUtilities.GetCharacterFromFontAsset(cp, font, true, FontStyles.Normal, FontWeight.Regular, out var _)`. Ghi log `[GLYPH_MISSING] U+XXXX 'c' keys=...`. Gọi `EditorApplication.Exit(missing > 0 ? 1 : 0)` khi chạy batchmode.

- [ ] **Step 2: Chạy `GlyphCheck.RunCli` để xác nhận FAIL đỏ**

Run: `& "<UNITY_EXE>" -batchmode -nographics -projectPath . -executeMethod Game.EditorTools.GlyphCheck.RunCli -logFile Logs/glyph-red.log`  
Expected: Exit `1` (`MuaVang-SDF.asset` chưa tồn tại).

- [ ] **Step 3: Tạo `MuaVang-SDF.asset` (SDF Static, Characters from File)**

Mở Unity Font Asset Creator: Source = `NotoSansSC-Regular.ttf`, Padding = `6`, Packing Method = `Optimum`, Atlas = `2048×2048` (nâng `4096×2048` hoặc tách `MuaVang-Latin-SDF` + fallback `MuaVang-CJK-SDF` nếu `Characters Missing` > 0), Character Set = `Characters from File`, Character File = `Assets/_Project/Editor/Charset.txt`, Render Mode = `SDFAA`. Lưu tại `Assets/_Project/Fonts/MuaVang-SDF.asset`.

- [ ] **Step 4: Chạy `GlyphCheck.RunCli` xác nhận PASS xanh (`0` missing)**

Run: `& "<UNITY_EXE>" -batchmode -nographics -projectPath . -executeMethod Game.EditorTools.GlyphCheck.RunCli -logFile Logs/glyph-green.log`  
Expected: Exit `0`, log chứa `GLYPH_CHECK_PASS: 0 missing out of <N> codepoints`.

- [ ] **Step 5: Commit**

```bash
git add Assets/_Project/Fonts/MuaVang-SDF.asset Assets/_Project/Fonts/MuaVang-SDF.asset.meta Assets/_Project/Editor/GlyphCheck.cs Assets/_Project/Editor/GlyphCheck.cs.meta
git commit -m "feat(fonts): add static TMP SDF font asset and automated GlyphCheck gate"
```

**Tiêu chí từ chối:** Missing glyph `> 0`; dùng `TMP_FontAsset` chế độ Dynamic phụ thuộc OS font; bỏ sót mã ký tự từ `loc.txt`.  
**Bằng chứng bàn giao:** Dòng log `GLYPH_CHECK_PASS: 0 missing` + dung lượng atlas trong `Logs/glyph-green.log`.
