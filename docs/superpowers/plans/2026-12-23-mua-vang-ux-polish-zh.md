# Mùa Vàng Xuyên Biên Giới — UX/UI Polish, `Lang.ZH` Default & Game Feel Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use `superpowers:executing-plans` (hoặc từng đợt worker nối tiếp) và tuân thủ `durian-sim-unity`, `game-ui-polish`, `ux-heuristics`, `ui-ux-pro-max`, `design-system`, `create-ui`, `writing-guidelines`, `humanizer`, `web-design-guidelines`. Steps use checkbox (`- [ ]`) syntax.

**Goal:** Biến giao diện `UX-Illustrated-Yard` (`v2.3.0`, `f5f1c5c`) từ *dark-mode SaaS phẳng* thành trò chơi mô phỏng xuất khẩu có chiều sâu (*Tropical Export Ledger*), mặc định **Tiếng Trung (`Lang.ZH`)**, sửa sạch toàn bộ lỗi **M-P1-01..09** và **M-P2-01..08** từ 2 bản audit độc lập, tích hợp `UIEffect 5.15.2` + `PrimeTween 1.5.3` + Micro-SFX Kenney CC0 + Telemetry JSON (`Chơi thử`) + ma trận chụp hồi quy **54 ảnh** (`ZH/VI/EN` × `1920×1080` & `1366×768`) mà **KHÔNG chạm `Core/` hay `RulesetHash = 42FC9702BF39`**.

**Architecture:** Giữ nguyên kiến trúc 1 chiều của kế hoạch gốc (`UI -> GameSession -> EconomyEngine`), `Game.Core.asmdef` (`noEngineReferences: true`), và mọi cổng phát hành của kế hoạch `v2.3.0` (Item 34). Toàn bộ thay đổi chỉ nằm ở `Assets/_Project/Scripts/UI/`, `Assets/_Project/Resources/{loc.txt,Art/,Audio/SFX/}`, `Assets/_Project/Editor/`, `Assets/_Project/Fonts/`, `Assets/_Project/Tests/PlayMode/`, `Packages/`, `ProjectSettings/`, và `docs/superpowers/plans/`.

**Tech Stack:** Unity `2022.3.62f2` LTS (uGUI + TextMeshPro `3.0.9`), `UIEffect 5.15.2` (`com.coffee.ui-effect`), `PrimeTween 1.5.3` (`com.kyrylokuzyk.primetween`, MIT, 0 GC, WebGL-safe), Kenney CC0 Audio (`Tools/Assets-Inbox/Kenney/`, 151 WAV → chọn lọc 6–8 clip ≤ 300 KB vào `Resources/Audio/SFX/`), `com.unity.modules.uielements 1.0.0` (giữ sẵn cho tool/dự án mới, KHÔNG migrate uGUI hiện tại).

**Spec & Nguồn kế hoạch cũ:**
- `docs/superpowers/specs/2026-12-23-mua-vang-ui-l10n-spec.md`
- `docs/superpowers/plans/2026-12-23-mua-vang-ui-gameplay.md`
- `docs/superpowers/plans/2026-12-23-mua-vang-l10n-font.md`
- `docs/superpowers/plans/2026-12-23-mua-vang-qa-release.md`
- Skills: `durian-sim-unity` + `game-ui-polish` (`SKILL.md` + `references/{aesthetic-ledger-rules,screenshot-audit-protocol,telemetry-sus-ueqs}.md`)

## Global Constraints

- **CẤM** sửa bất kỳ file nào trong `Assets/_Project/Scripts/Core/`, `Tools/Tests/Fixtures/replays.txt`, hoặc xóa `Releases/`. `Balance.RulesetVersion` giữ `"v2.3.0"`, `RulesetHash` giữ `"42FC9702BF39"`.
- Ngôn ngữ mặc định lúc khởi động lần đầu = **`Lang.ZH`** (lưu lựa chọn user vào `PlayerPrefs` `MuaVang_Lang`).
- Mọi chuỗi hiển thị đi qua `Localization.T/F` trong `Assets/_Project/Resources/loc.txt` (UTF-8 không BOM, đủ 4 cột `key|vi|en|zh`, 0 chuỗi hardcode như `"UNSET"`, `"Cap 4"`, `"-12 PHC"`).
- `loc.txt` thay đổi ⇒ **bắt buộc** chạy `LocCharsetExporter` → `TmpFontSetupUtility` → `GlyphCheck` (`0 missing`) và kiểm `Player.log` sạch `The character used for Underline is not available`.
- **Không** commit 151 WAV thô trong `Tools/Assets-Inbox/Kenney/` vào Git (đưa subfolder audio vào `.gitignore`, chỉ copy 6–8 file chọn lọc ≤ 300 KB vào `Assets/_Project/Resources/Audio/SFX/`).
- Tôn trọng `UIAssets.ReducedMotion` ở **mọi** tween (`PrimeTween`), ánh kim (`UIEffect`), rung lắc và floating tag; thêm nút `Mute` toàn cục lưu `PlayerPrefs`.
- Telemetry JSON **CHỈ** bật khi `!_isGradedMode` (`Chơi thử`), UI-only cục bộ, không gửi mạng, không chạm RNG/Replay.
- Mọi tuyên bố "đạt" phải có bằng chứng log/ảnh thật; gate người thật (2 máy Windows sạch, Mac HTTPS WebGL, playtest ≥ 8 sinh viên thu Telemetry + SUS/UEQ-S) giữ `PENDING` cho đến khi test thật.

## Review Focus

1. **Mặc định `Lang.ZH` với đơn vị `"十亿越南盾"` dài**: không được tràn KPI card, `_estText`, nút `test_farm`/`test_pack`, hay co xuống `< 10 px` ở `1366×768` / `1280×720`. → Pin ở **Task 1**.
2. **Đứt gãy minh bạch tiền kiểm & nhầm mốc thời gian**: `_estFormulaPopover` phải hiện phép tính thật có dấu `=` khớp `EstimateCosts`, và mưa/nón/cảnh báo của tháng `t-1` **không** được hiển thị trong pha lập kế hoạch tháng `t`. → Pin ở **Task 1**.
3. **Đua trạng thái khi chốt tháng & phá sản T1**: không lộ HUD Tháng 2 trong hoạt cảnh xuất bãi Tháng 1; `SkipHintPill` không đè `"3 / 5"`; `EndGameView._chkProfit` tách khỏi `won`; không khuyên `lesson_cold`/`lesson_expand` khi `ActiveMonths == 0`; `Chơi thử` không thúc nộp bài. → Pin ở **Task 1**.
4. **Rác WebGL & giật khung hình**: tách Canvas con động (`YardStripView` + popup tween), `UIFactory` mặc định `raycastTarget = false`, không lạm dụng `UIShiny`/blur đại trà, tổng SFX trong `Resources/Audio/SFX/` **≤ 300 KB**, không để `PrimeTween`/`UIEffect` rò GC hay kẹt khi bật `ReducedMotion`. → Pin ở **Task 2**.
5. **Chấm nhầm ảnh cũ & rò Telemetry vào `Ván nộp`**: bộ chụp 54 ảnh phải xuất file metadata `<commit>_<lang>_<res>.txt` kèm `RulesetHash`; `PracticeTelemetry` phải tắt cứng khi `_isGradedMode == true` và không ghi file trong `Ván nộp`. → Pin ở **Task 3 & 4**.

---

## File Map (không đụng `Core/`)

- **Toolkit & config**: `.gitignore`, `Packages/manifest.json`, `Packages/packages-lock.json`, `ProjectSettings/ProjectSettings.asset`, `Assets/ProjectSettings/UIEffectProjectSettings.asset`, `Tools/Assets-Inbox/Kenney/README.md`
- **Localization & Font**: `Assets/_Project/Scripts/UI/Localization.cs`, `Assets/_Project/Resources/loc.txt`, `Assets/_Project/Editor/LocCharsetExporter.cs`, `Assets/_Project/Editor/Charset.txt`, `Assets/_Project/Fonts/MuaVang-SDF.asset`
- **UI Logic & Layout**: `Assets/_Project/Scripts/UI/{UIFactory,UITheme,UIMotion,GoldenSeasonView,YardStripView,MonthReportView,EndGameView,HelpPopup,RiskConfirmPopup,SparklineChart}.cs`
- **New UI-only Modules (Task 2–3)**: `Assets/_Project/Scripts/UI/SoundManager.cs`, `Assets/_Project/Scripts/UI/PracticeTelemetry.cs`, `Assets/_Project/Plugins/WebGL/ClipboardHelper.jslib`
- **Assets mới nhẹ**: `Assets/_Project/Resources/Audio/SFX/*.wav` (6–8 clip Kenney CC0 ≤ 300 KB), `Assets/_Project/Resources/Art/icon_lock.png` (và khung 9-slice procedural trong `UITheme` hoặc PNG gọn nếu cần)
- **Tests & Audit**: `Assets/_Project/Tests/PlayMode/GoldenSeasonPlayModeTests.cs`, `Assets/_Project/Editor/UxScreenshotAudit.cs` (hoặc PlayMode test driver)

---

### Task 1 (Đợt 1): Checkpoint toolkit, Mặc định `Lang.ZH`, Font SDF sạch log & Sửa lõi `M-P1-01..09`

**Files:**
- Modify: `.gitignore` (loại trừ `Tools/Assets-Inbox/Kenney/interface-sounds/`, `Tools/Assets-Inbox/Kenney/ui-audio/`, `Tools/Assets-Inbox/Kenney/ui-pack/`, `Artifacts/UIAudit/`)
- Modify: `Assets/_Project/Scripts/UI/Localization.cs` (`Current = Lang.ZH`, lưu/nạp `PlayerPrefs` `MuaVang_Lang`)
- Modify: `Assets/_Project/Resources/loc.txt` (sửa ZH/VI, rút `unit_bil` ZH → `十亿盾`, thêm key mới đủ 3 cột, đồng bộ tên chặng HelpPopup, thêm bẫy thanh khoản Thẻ 6 + `2.7t` Thẻ 2)
- Modify: `Assets/_Project/Editor/LocCharsetExporter.cs` (thêm `_`, `×`, `▸`, `▾` + chữ Hán mới dùng)
- Modify: `Assets/_Project/Scripts/UI/{GoldenSeasonView,YardStripView,MonthReportView,EndGameView,HelpPopup}.cs`
- Test: `Assets/_Project/Tests/PlayMode/GoldenSeasonPlayModeTests.cs`

**Checklist:**
- [ ] **Step 1:** Commit checkpoint riêng `chore(toolkit): pin UIEffect 5.15.2, PrimeTween 1.5.3 and Kenney CC0 SFX inbox README` (chỉ `manifest.json`, `packages-lock.json`, `ProjectSettings`, `Assets/ProjectSettings*`, `Tools/Assets-Inbox/Kenney/README.md`, `.gitignore`, và file plan này). Không đụng `Releases/` hay WAV thô.
- [ ] **Step 2:** Viết/bổ sung PlayMode test đỏ cho: mặc định `Lang.ZH` khi chưa có `PlayerPrefs`, `SkipHintPill` không giao cắt `_yardCountBadge`, `_estFormulaPopover` chứa dấu `=` và thành phần chi phí, `RefreshHistoryAndChart` chưa nhảy Tháng 2 giữa hoạt cảnh, `YardStripView` không hiện mưa/nón của tháng trước ở pha planning, `activeWorkers == 0` khi `Containers == 0`, `EndGameView._chkProfit` `✓` khi `Profit >= 4.00` dù phá sản T11, `EndGameView` không khuyên `lesson_cold` khi `coldActiveMonths == 0`, `Chơi thử` không hiện nhắc nộp bài, `NoteBox` không tràn dòng khi mở `note_bridge`/`note_rev`, không còn `"UNSET"`/`"Cap 4"` cứng.
- [ ] **Step 3:** Cài đặt các bản sửa `M-P1-01..07` + `M-P1-09` (tất cả ở lớp UI/loc):
  - `Localization.cs`: mặc định `Lang.ZH`, `SaveLang(Lang)`/`LoadLang()` qua `PlayerPrefs` (chú ý test reset key).
  - `loc.txt`: sửa `glossary_title` (`术语表：`), `reduced_motion` (`减少动效`), `yard_skip_hint` (`点击跳过`), `forced_lock_short` & `yard_locked_slot` (`已锁定`), `gl_desc_offgrade` (`冷库使次果增至0.115`), `note_buy`/`note_sell` (`事件系数`/`结算系数`), `mr_tab_overview` (`总览与收支图`), `unit_bil` ZH (`十亿盾` + giải thích `1 十亿盾 = 10亿越南盾` trong `goal`/`help_c1_body`), `stress` VI (`Nợ đỉnh kịch bản xấu nhất: {0} tỷ`), `lesson_cash` VI (`Có lãi trên giấy vẫn phá sản nếu hụt tiền đầu tháng. Xem nợ đỉnh tháng {0}.`), thêm `mr_pipe_unset`, `yard_cap_fmt`, `yard_destroy_chip_fmt`, `stamp_cleared_loss`, `mr_est_formula_fmt`, `end_practice_notice`, `gl_*`/`help_c2..6` đồng bộ tên `YardStripView`, `fmt_formula_bridge` có nhãn ngắn 7 khoản, `mr_formula_delay` xử lý `n==0` & nối `→ Tươi {x}%`, bỏ khoảng trắng `45 %`, `0.5 × {2:0.00}`, `Đường bộ · Đường biển`.
  - `LocCharsetExporter.cs`: thêm `_`, `×`, `▸`, `▾` vào seed charset; chạy `LocCharsetExporter` → `TmpFontSetupUtility` → `GlyphCheck` (`0 missing`).
  - `GoldenSeasonView.cs`: `autoSize` cho `_kpi*Val` (`12..20`), hoãn `RefreshHistoryAndChart()` đến `onComplete` của dispatch (giữ `_game.Play(_d)` trước hoạt cảnh), đổ công thức thật vào `_estFormulaPopover`, không truyền `_lastReport?.EventKey` vào hiệu ứng thời tiết/nón khi lập kế hoạch tháng mới (chỉ giữ `Luồng đỏ` & `Uy tín ND < 75`), đổi thẻ Cột trái sang tông trung tính *"Kết quả biến cố kỳ trước (T{n})"*, đóng khoảng trống 40 px khi ẩn checklist T1, mở rộng `_accordionBackdrop`, bỏ tự tích T1 khi mới mở accordion, dời tự mở `HelpPopup` sau khi bấm Bắt đầu lần đầu.
  - `YardStripView.cs`: dời `SkipHintPill` xuống cạnh dưới giữa sân bãi, `activeWorkers = 0` khi `Containers == 0`, nhuộm đỏ + nhãn xe `destroyed` & lùi xám `rejected`, đặt lớp xe xuất ra ngoài `RectMask2D` để lướt tới gần Cửa khẩu, cho 1–2 công nhân đi xuống hàng dưới khi `>5` xe, thêm `(6)(7)` trên ô mở xưởng.
  - `MonthReportView.cs`: `NoteBox` thêm `ContentSizeFitter` (hoặc `minHeight = 54`), Waterfall cộng dồn thật (`anchorMin.x`, sprite vuông), tem hổ phách/trung tính khi lỗ & thụt 4–6 px, `EstVsActCard` tô màu + lý do lệch, đổi `▸/▾` khi đóng/mở công thức, `icon_coin` cho stage 7 khi lãi.
  - `EndGameView.cs`: `_chkProfit` theo `s.Profit >= Balance.WinProfitThreshold`, tách hiển thị `Nợ đỉnh` vs `PHC`, chỉ khuyên `lesson_cold`/`lesson_expand` khi `ActiveMonths > 0`, tách nhánh Thắng vs Thua/Hạng C, đổi khung mã + lời nhắc khi `Chơi thử`, đếm ngược `0.6s` cho `BtnRestart`, `EndRev_M*` cao `44 px` + dấu `+`/`−`/`!`, tách `ClipboardHelper.jslib` cho WebGL (fallback `copy_manual`).
  - `HelpPopup.cs`: nền `DontShowToggle` `#1D3830` + viền `TextMuted`/`Gold` (`> 5:1`), gắn `Button` cho 6 chấm `_dots`, truyền đúng `glossaryKey` theo từng thẻ (và sửa `?` của `Tiền mặt`/`Nợ vay`/`Lợi nhuận`).
- [ ] **Step 4:** Chạy `LocCharsetExporter` → `TmpFontSetupUtility` → `GlyphCheck` → Unity PlayMode Tests (`failed="0"`) → `FixtureVerifier 10/10` (`42FC9702BF39`) → kiểm `git diff --stat Assets/_Project/Scripts/Core/` rỗng.
- [ ] **Step 5:** Commit `fix(ui,l10n): default ZH, fix audit P1 UX/math transparency and SDF underline warnings`.

---

### Task 2 (Đợt 2): Tách Canvas WebGL, Accessibility & Lột xác *Tropical Export Ledger* (`UIEffect` + `PrimeTween` + Kenney Micro-SFX)

**Files:**
- Modify: `Assets/_Project/Scripts/UI/{UIFactory,UITheme,UIMotion,SparklineChart,GoldenSeasonView,YardStripView,MonthReportView,EndGameView,RiskConfirmPopup}.cs`
- Create: `Assets/_Project/Scripts/UI/SoundManager.cs`
- Create: `Assets/_Project/Resources/Audio/SFX/` (6–8 WAV Kenney CC0 tuyển chọn từ `Tools/Assets-Inbox/Kenney/`, tổng **≤ 300 KB**, import mono/compressed phù hợp WebGL)
- Create: `Assets/_Project/Resources/Art/icon_lock.png` (hoặc tạo sprite ổ khóa rõ ràng + cập nhật `crate_linked`/`crate_spot` & `truck_road`/`truck_sea` có ký hiệu hình dáng phân biệt mù màu)

**Checklist:**
- [ ] **Step 1:** Tách **Canvas con riêng** cho `YardStripView` (và overlay animation) + mặc định `raycastTarget = false` trên `UIFactory.Panel`/`Tmp` (chỉ bật cho control tương tác) — **M-P1-08**.
- [ ] **Step 2:** Gom ~20+ màu `new Color(...)` về `UITheme` token; tạo **≥ 3 sprite 9-slice procedural** (khung panel viền nổi + mép dưới tối + highlight trên, thẻ chìm/nổi, tem đóng dấu); nâng `BorderSubtle` & thanh `EmeraldDark` đạt `≥ 3:1`; thêm **vạch mốc ngưỡng nguy hiểm + `%` + căn màu khớp `Balance`** cho 5 thanh chỉ số (`PHC 20/50/80`, `Tươi 75/90`, `ND 75`, `KH 40/60`, `Tải 100%`).
- [ ] **Step 3:** Mở rộng hit-area nút `?`/`X` lên `28–32 px`, sàn `fontSizeMin ≥ 10.5–11`, `ColorBlock` rõ normal/hover/pressed/selected/disabled (hết cảnh vàng tint ô-liu bùn!), focus-visible + `SetSelectedGameObject` trên `EndGameView` & `ConfirmRestartOverlay`, chú thích MSSV + nháy cảnh báo khi `onValidateInput` chặn ký tự, phân biệt màu `Chơi thử` vs `Ván nộp` trên Start screen, `SparklineChart` nét liền/đứt + chấm tròn/thoi + trục `0.0` & `T1..T12`.
- [ ] **Step 4:** Tích hợp **`UIEffect 5.15.2`** tiết chế: `UIShiny` chậm duy nhất trên CTA chính `CHỐT SỔ`/`结算本月` & huy hiệu Hạng `S/A`; `UIShadow` mềm cho card/modal; grayscale/tone + `icon_lock` cho nút bị khóa (`Trả ngay` ép ký gửi, CAPEX hết hạn). Kiểm shader/URP build không lỗi & không nở shader variant quá mức trên WebGL.
- [ ] **Step 5:** Tích hợp **`PrimeTween 1.5.3`**: thay `Mathf.Lerp` trong `UIMotion.cs` bằng `Ease.OutBack`/`OutCubic`, punch `1.0 → 1.08 → 1.0` khi tăng/giảm container, counter roll `0.45s` số `Lãi/Lỗ` ở `MonthReportView`, shake nhẹ thẻ nợ khi vượt ngưỡng, đóng dấu nảy thực. Mọi tween kiểm `UIAssets.ReducedMotion` trước khi chạy.
- [ ] **Step 6:** Viết `SoundManager.cs` (UI-only, copy 6–8 file Kenney CC0 ≤ 300 KB vào `Resources/Audio/SFX/`, nạp sau click đầu tiên cho WebGL, có nút `Mute` toàn cục ở `TopHUD`/`Utilities` lưu `PlayerPrefs`). Nối đúng bảng ánh xạ Game Juice 3 lớp trong `game-ui-polish/references/aesthetic-ledger-rules.md`.
- [ ] **Step 7:** Chạy Unity PlayMode Tests (thêm test `SoundManager` mute persist, `ReducedMotion` bỏ tween, không tạo rác/null trong `UIEffect`/`PrimeTween`) + kiểm dung lượng `Resources/Audio/SFX/` ≤ 300 KB + commit `feat(ui-polish): integrate UIEffect, PrimeTween, Kenney micro-SFX, multi-canvas and ledger styling`.

---

### Task 3 (Đợt 3): Telemetry JSON (`Chơi thử`) & Ma trận chụp hồi quy tự động 54 ảnh

**Files:**
- Create: `Assets/_Project/Scripts/UI/PracticeTelemetry.cs`
- Create: `Assets/_Project/Editor/UxScreenshotAudit.cs` (hoặc PlayMode runner)
- Modify: `Assets/_Project/Scripts/UI/GoldenSeasonView.cs`, `MonthReportView.cs`, `EndGameView.cs`, `HelpPopup.cs` (gắn hook UI-only)

**Checklist:**
- [ ] **Step 1:** Implement `PracticeTelemetry.cs` đúng schema `muavang-telemetry-v1` (5 chỉ số: `screen_dwell_ms`, `help_clicks`, `skip_anim_rate`, `early_fail_summary`, `decision_revisions` + `risk_confirm_cancels`), **tắt cứng** khi `_isGradedMode == true`, ghi `Application.persistentDataPath/playtest_telemetry_<timestamp>.json` cục bộ (0 gọi mạng, 0 đụng `Core/`).
- [ ] **Step 2:** Viết PlayMode test chứng minh `PracticeTelemetry` không ghi file khi `Ván nộp` và ghi đủ 5 trường khi `Chơi thử`.
- [ ] **Step 3:** Viết script chụp tự động **9 màn × 3 ngôn ngữ (`ZH`, `VI`, `EN`) × 2 độ phân giải (`1920×1080`, `1366×768`) = 54 ảnh** (+ ảnh #10 `EndGame 12/12 tháng` cho `ZH`) vào `Artifacts/UIAudit/<commit>/` kèm `<commit>_<lang>_<res>.txt` (`RulesetHash`, timestamp, `UIEffect`/`PrimeTween` versions).
- [ ] **Step 4:** Commit `feat(qa): add practice-only UX telemetry and 54-shot screenshot audit harness`.

---

### Task 4 (Đợt 4): Kiểm định ảnh thật 5 trục, Build Win64 Mono + WebGL & Đối chiếu cổng phát hành `item 34`

- [ ] **Step 1:** Chạy `LocCharsetExporter` → `TmpFontSetupUtility` → `GlyphCheck`, `GoldenSeasonPlayModeTests` (`failed="0"`), `FixtureVerifier 10/10` (`42FC9702BF39`), chụp đủ 54 ảnh mới và xác nhận `Player.log` **0 dòng `Underline` warning**.
- [ ] **Step 2:** Mở kiểm tra trực quan bộ ảnh thật **ZH (mặc định)**, **VI**, **EN** ở `1920×1080` và `1366×768`; chấm 5 trục theo `game-ui-polish/references/screenshot-audit-protocol.md` + checklist Game Juice 3 lớp. Nếu còn điểm tràn/đè/lệch → sửa ngay và chụp lại đúng màn đó.
- [ ] **Step 3:** Chạy build `BuildWin64Mono` + `BuildWebGL` (kiểm exit code `0`, đối chiếu dung lượng với baseline `84.04 MiB` Win64 / `10.46 MB` WebGL / `8.35 MiB` `MuaVang-SDF.asset` / `≤ 300 KB` SFX). Test nhanh bản Win64 FreshExtract lấy `Player.log` mới.
- [ ] **Step 4:** Báo cáo tổng hợp bằng chứng (chưa sửa/merge lên `main` nếu chưa duyệt) và liệt kê trung thực các gate còn `PENDING` của `item 34`: 2 máy Windows sạch offline/SmartScreen/đường dẫn tiếng Việt, WebGL HTTPS Mac thật (Safari/Chrome + clipboard), playtest ≥ 8 sinh viên (thu Telemetry JSON + phiếu SUS/UEQ-S song ngữ từ `game-ui-polish/references/telemetry-sus-ueqs.md`).
