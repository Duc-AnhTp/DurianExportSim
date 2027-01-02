# Đặc tả Nội dung, Đa ngôn ngữ, Font TMP & Giao diện Gameplay — Mùa Vàng Xuyên Biên Giới (v2.3.0)

**Thuộc đặc tả tổng thể:** [2026-12-23-mua-vang-release-spec.md](2026-12-23-mua-vang-release-spec.md)  
**Áp dụng cho:** `Assets/_Project/Resources/loc.txt`, `Assets/_Project/Scripts/UI/*`, `Assets/_Project/Editor/*`, `Assets/_Project/Fonts/*`, `Assets/_Project/Scenes/Gameplay.unity`  
**Framework UX:** *Mekong Export Terminal* (`durian-sim-unity/references/ui-visual.md`) + `ux-heuristics` (Krug's Laws, Nielsen's 10 Heuristics, Severity 0–4, WCAG 2.1 AA, Cultural UX VI/EN/ZH).

---

## 1. Nội dung & Bảng dịch `loc.txt` (VI / EN / ZH) — Sửa Audit #15

- **Nguồn dữ liệu khởi điểm:** `D:/User/HUCE/HK1_2627/MuaVang-Audit-d5dcc73a/loc-lab.txt` (**168 key** = 99 giữ nguyên + 12 sửa + 57 mới so với 111 key ở `v2.2.1`), chuyển vào `Assets/_Project/Resources/loc.txt` (UTF-8 không BOM, newline LF thống nhất).
- **Cập nhật bắt buộc khi đưa vào `v2.3.0`:**
  - Sửa `rank_S`, `rank_A`, `rank_B`, `rank_C`, `rank_F` nêu rõ bất đẳng thức và tách hoàn tất chưa đạt vs dừng sớm.
  - Đảm bảo 8 khóa `ev_desc_*` khớp 100% hằng số `v2.3.0` (`farmer_breach` 9%, `rain_damage` −12 điểm, `late_payment` 80%, v.v.).
  - Bổ sung key mới còn thiếu cho cảnh báo đồng thời, trạng thái `unsettled` (thống nhất duy nhất 1 key, bỏ `unsettled_Lots`/`unsettled_lots`), `replay_mode_draft`/`replay_mode_submit`, `version_mismatch`, `legacy_code_notice`, `input_error_empty`/`too_long`/`invalid_char`, `break_even_lots`, `quality_est`, `delay_empty_dash` (`"—"`), và `selected` thay chữ cứng `SELECTED`, `OK`, `P&L`, `Seed`.
  - Mọi xuống dòng dùng `\n` escape đúng format (`Localization.cs` giải mã `\\n` → `\n` khi nạp), cấm hiển thị chữ `\n` thô.
- **Kiểm chứng build-time (`Tools/Tests/LocChecks.cs`):**
  - Chặn build/test fail nếu: trùng key, khác đúng 4 cột `key|vi|en|zh`, cột rỗng, dư dấu `|` làm trượt ngôn ngữ, placeholder `{0}`..`{k}` không khớp giữa 3 cột hoặc lỗi cú pháp `string.Format`, thiếu key động bắt buộc (`news_m1..12`, `ev_desc_<Events.All>`, `<Outcome>`, `rank_S/A/B/C/F`, `how_1..4`, `lesson_*`), BOM lỗi, hoặc số hằng ghi trong text lệch khỏi `Balance.cs` (ví dụ `2,40`, `1 tỷ`, `9%`, `12 điểm`, `80%`, `18 tấn`, `2,7 tấn`).
- **Hành vi runtime (`Localization.cs`):**
  - Giữ fallback sang cột VI nếu một ô trống (đề phòng bất ngờ), **nhưng** không nuốt lỗi trong test/build.
  - Tách ngôn ngữ hiển thị số của UI khỏi `CultureInfo.InvariantCulture` của Core/ReplayCodec.

---

## 2. Font tĩnh TextMeshPro SDF & Glyph Coverage — Sửa Audit #11

- **Nguồn font mục tiêu:** `Noto Sans SC Regular` tĩnh (từ Google Fonts, giấy phép `OFL.txt` đóng gói kèm trong `Assets/_Project/Fonts/`). Ghi rõ hash nguồn tham chiếu đã kiểm ở audit: `NotoSansSC[wght].ttf` SHA-256 `A3041811A78C361B1DE50F953C805E0244951C21C5BD412F7232EF0D899AF0DA` (không phân phối bản variable làm font sản phẩm — chọn tệp **static Regular** có giấy phép đi kèm và lưu SHA-256 thực khi thêm vào repo).
- **Cải tiến `Assets/_Project/Editor/LocCharsetExporter.cs`:**
  - Đọc giá trị từ 3 cột nội dung `loc.txt`, chuẩn hóa Unicode **NFC**.
  - Gộp ASCII chữ/số dùng cho input & replay (`0-9 A-Z a-z`), dấu câu, ngoặc, `%`, `→`, `←`, `▲`, `●`, `✓`, `−`, `≥`, `≤`, `—`, `·`, `|`, `-`, và khoảng trắng thường.
  - Xuất sang **`Assets/_Project/Editor/Charset.txt`** (không xuất vào `Resources/` để tránh đóng kèm file phụ vào Player).
- **TMP Font Asset:** Tạo `Assets/_Project/Fonts/MuaVang-SDF.asset` (SDF Static, Characters from File = `Assets/_Project/Editor/Charset.txt`, atlas khởi đầu `2048×2048`, padding `6`; nếu thiếu chỗ, tách Latin/VI và CJK fallback asset hoặc nâng atlas lên `4096×2048`/`4096×4096`). Gán làm default font / reference trực tiếp trong `UITheme` & scene (không phụ thuộc OS font trên Windows sạch/WebGL/Mac).
- **Kiểm tự động `Assets/_Project/Editor/GlyphCheck.cs`:**
  - Dùng `TMP_FontAssetUtilities.GetCharacterFromFontAsset` quét từng Unicode codepoint trong `Charset.txt` kèm chuỗi dài nhất VI/EN/ZH.
  - In danh sách ký tự thiếu + key nguồn. **Fail (`BuildFailedException`/exit 1)** nếu thiếu `> 0` glyph.
  - Danh sách kiểm mắt bắt buộc: dấu Việt kép (`ễ`, `ự`, `ằ`, `ớ`, `ộ`, `ử`), chữ Hán (`跨境黄金季`, `嫩黄`, `寄售`), ký hiệu (`≥`, `−`, `✓`, `▲`, `—`, `→`), và mã replay 12 lượt.

---

## 3. Thiết kế 1 Scene `Gameplay.unity` & 4 Panel uGUI — Sửa Audit #8, #10, #11, #18, #19

### Cây đối tượng duy nhất (không dựng Canvas thứ hai trong `BuildUI`)
```text
Gameplay (Assets/_Project/Scenes/Gameplay.unity)
├── EventSystem [đúng 1 module khớp Active Input Handling]
├── GameRoot [GoldenSeasonView, chủ sở hữu GameSession]
└── Canvas [ScreenSpaceOverlay, CanvasScaler 1920×1080 match 0.5, GraphicRaycaster]
    ├── Background [BgDeep]
    ├── Dashboard (4 vùng chính)
    │   ├── TopHUD [12 mốc tháng, Cash, Debt/Peak, Receivables, Profit, 5 thanh KPI, Badges]
    │   ├── MarketPanel [Tin tháng, Giá 18t/Q=90, Tắc biên, Rủi ro nền, Kỳ biến cố gần nhất, SparklineChart]
    │   ├── DecisionPanel (ScrollRect ở giữa + nút Chốt tháng ghim đáy cố định)
    │   │   ├── Containers (- / value / +), LinkedSlider (0..10), RoadSlider (0..10)
    │   │   ├── TestToggle (AtFarm/AfterPacking), PayToggle (Upfront/Consign + cảnh báo ép ký gửi)
    │   │   ├── InvestButtons (Kho 2.4 tỷ / Xưởng 1.0 tỷ), ForecastBox (đồng thời Load + Debt + Stress + BreakEven)
    │   │   └── CloseMonthButton (Primary Gold CTA)
    │   └── LedgerPanel (ScrollRect bên phải: Tóm tắt kỳ trước + Lịch sử 12 tháng có nút Xem lại)
    ├── MonthReportView [overlay riêng: kỳ, chọn → thị trường → kết quả, 4 bước dòng tiền, bài học, Next]
    ├── EndGameView [thẻ nộp bài KHÔNG cuộn, rich text OFF, ReplayReadOnly, Copy + chọn tay, Restart]
    ├── HelpPopup [4 thẻ hướng dẫn + RiskConfirm + InvalidInput + RestartConfirm + Blocker]
    └── LanguageBar [VI | EN | ZH — nằm LỚP CAO NHẤT, không bao giờ bị Start/End/Popup che]
```

### Sửa lỗi cụ thể từ Audit
1. **Rect cảnh báo ép ký gửi (audit #10):** Sửa offset âm (`offsetMin.y = 0, offsetMax.y = -434` cùng neo trên) về cùng neo và chiều cao dương như `_payLabel`.
2. **Tràn ở 21:9 và laptop nhỏ (audit #10):** Dùng `ScrollRect` cho `DecisionPanel` (trừ footer `ForecastBox` + nút `CloseMonthButton` ghim đáy) và `LedgerPanel`. Kiểm đủ **5 tỷ lệ/kích thước**: `1280×720`, `1366×768`, `1920×1080`, `2560×1080` (21:9), và `16:10` (`1440×900` / `1920×1200`).
3. **Khóa double-submit & nhầm kỳ (audit #8):**
   - `OnCloseMonth()` kiểm cờ `_isSubmitting`; vô hiệu nút ngay khi click hoặc nhấn Enter; nếu `StressLiquidityWarning` bật → mở `RiskConfirm` popup (giữ quyền hủy/xác nhận, không dùng dialog mặc định).
   - Mở `MonthReportView` ghi rõ **"Báo cáo tháng k"** và **"Biến cố tháng k"** tách biệt hẳn tin tháng `k+1` trên Dashboard. Chỉ chuyển sang tháng `k+1` (hoặc `EndGameView`) sau thao tác bấm nút `Tiếp tục` riêng.
4. **Cảnh báo đồng thời (audit #9):** Hiển thị song song: tải dự kiến kỳ này, nợ dự kiến cơ sở, nợ đỉnh kịch bản xấu nhất, số lô hòa vốn; bỏ nhánh `else if` ẩn cảnh báo quá tải.
5. **Đổi ngôn ngữ không phá draft (audit #10):** Một hàm `RefreshLocalization()` render lại tất cả lớp đang mở + lớp nền + lịch sử + tooltip + thông báo copy. Không gọi `Play`, không reset `TMP_InputField`, slider, toggle hay focus.
6. **Chống giật & dọn code thừa (audit #18, #19):**
   - Tách `RefreshForecastOnly()` (chỉ cập nhật ô dự toán, slider, nút, badge tải dự kiến khi kéo thanh) khỏi `RefreshHistoryAndChart()` (chỉ chạy khi chốt tháng hoặc đổi ngôn ngữ).
   - Bọc `DebugGameView.cs` trong `#if UNITY_EDITOR || DEVELOPMENT_BUILD` và không gắn vào `Gameplay.unity`.
7. **EventSystem (audit #11):** Cấu hình 1 `EventSystem` cố định trong `Gameplay.unity` theo Active Input Handling của project; `EnsureEventSystem()` không xóa/thay sai module khi chạy Input cũ hoặc song song. Ưu tiên gán tham chiếu Inspector thay vì reflection `Type.GetType`/`FindObjectOfType`.

---

## 4. Áp dụng UX Heuristics & Accessibility (WCAG 2.1 AA)

| Nguyên tắc | Ứng dụng cụ thể trong Mùa Vàng | Tiêu chí kiểm |
|---|---|---|
| **Krug #1 — Không bắt nghĩ** | Nhãn tự giải thích ("Xuất chuẩn 18 tấn", "Nợ đỉnh khi giá tăng"), 1 CTA chính màu Gold mỗi màn (`Chốt tháng X` / `Tiếp tục` / `Bắt đầu`). | Không có chữ viết tắt khó hiểu chưa giải thích (`PHC`, `CAPEX` có mô tả ngắn/tooltip). |
| **Krug #3 — Giảm nửa chữ** | Xóa câu chào rườm rà; mỗi thẻ hướng dẫn `how_1..4` tối đa 2 dòng; thông báo lỗi 3 phần (chuyện gì, vì sao, cách sửa). | Rà độ dài ZH/EN/VI trên 1280×720 không tràn, không quá 2 dòng/thẻ. |
| **Krug #4 — Trunk Test** | Luôn hiện: tên game, đang ở tháng `X/12`, chế độ (`Chơi thử`/`Ván nộp`), đang ở lớp nào (`Dashboard`/`Báo cáo T{k}`/`Tổng kết`), nút ngôn ngữ cố định góc trên phải. | Chụp ngẫu nhiên 1 màn hình bất kỳ trả lời được 5/5 câu hỏi định hướng. |
| **Nielsen #1 — Trạng thái hệ thống** | Pill tiến độ 12 tháng, nhãn `"Đã sao chép!"` có phản hồi rõ, trạng thái nút bình thường/hover/pressed/selected/disabled phân biệt rõ. | Không còn thao tác im lặng hay nhầm kỳ. |
| **Nielsen #5 — Ngăn lỗi** | Chặn ký tự sai ngay trên `TMP_InputField` (`onValidateInput`), cảnh báo `RiskConfirm` trước khi chốt nếu nợ kịch bản xấu >4 tỷ, khóa nút khi đang xử lý. | Test gõ ký tự đặc biệt, double-click, Enter liên tục. |
| **Nielsen #6 — Nhận diện thay ghi nhớ** | Hiện song song số lô, % liên kết, % bộ/biển, dự báo rủi ro/độ tươi/nợ ngay cạnh điều khiển; lịch sử 12 tháng bấm `Xem lại` chỉ đọc. | Không phải tự nhớ biến cố/tỷ lệ kỳ trước. |
| **WCAG AA — Tương phản & màu** | Mọi cặp chữ/nền đạt `≥ 4.5:1` (`TextPrimary #F1F7F4` trên `CardBg #162C25` >11:1; kiểm riêng `TextMuted #8FAEA3` trên `CardBg` = `6.16:1`, `TextDark #0A1512` trên `Gold #F2B830` = `10.34:1`/`Emerald #2BD980` = `10.04:1`, và dùng token **`CrimsonText #F87171`** trên `CrimsonBg #3B161A` thay cho `Crimson #EF4444` vì `#EF4444/#3B161A` chỉ đạt `4.24:1`!). Luôn có nhãn chữ/ký hiệu (`▲`, `●`, `✓`) đi kèm màu cho người mù màu. | Đo tỷ lệ tương phản bằng bảng tính hoặc công cụ audit. |
| **Kích thước vùng bấm & bàn phím** | Mọi nút/toggle tối thiểu **`44×44` px** trên 1920×1080 (và không dưới 36–40 px quy đổi ở 1280×720). Hỗ trợ điều hướng `Tab` / `Shift+Tab` / `Enter` / `Esc`, focus đầu khi mở popup và trả focus về nút mở khi đóng; `CanvasGroup.blocksRaycasts` chặn click xuyên nền. | Kiểm đi hết 1 ván bằng bàn phím. |
| **An toàn hiển thị & Copy** | Tắt `richText = false` trên `TMP_InputField`, thẻ MSSV/Seed và ô `ReplayCode`. Thẻ nộp bài **không cuộn**, tự xuống dòng thị giác, chứa đủ tên game, MSSV (giữ `0` đầu), Seed, version/hash, tháng dừng, đạt/chưa đạt, rank, lãi, tiền, phải thu, nợ cuối & đỉnh, PHC, lý do dừng, mã replay đầy đủ. Nút `Copy` có fallback bôi đen chọn tay khi clipboard thất bại (đặc biệt WebGL). | Copy dán vào Notepad khớp từng byte, thử chuỗi `<color=red>X</color>`. |

---

## 5. Kịch bản sư phạm 5–10 phút (330–540 giây)

- **45 giây đầu (Start):** Chọn ngôn ngữ, chọn `Chơi thử` hoặc `Ván nộp`, nhập MSSV & Seed, xem mục tiêu thắng/thua + 4 thẻ `how_1..4` (có `Bỏ qua`). Gợi ý nhẹ T1 kéo từ 3 lên 5 cont để thấy nợ đỉnh nhảy (chưa tiêu RNG).
- **Mỗi tháng (20–35 giây × 12):** Xem tin công khai, chỉnh gói quyết định, đọc `ForecastBox`. Tại **T1, T5, T12** hiện **một câu hỏi dự đoán ngắn** (inline, không popup chặn luồng), sau khi chốt hiện giải thích tương ứng trong `MonthReportView`. Ví dụ T5: *"Kiểm vườn bảo vệ khoản nào, mất gì khi đi biển?"*.
- **Sau mỗi tháng (`MonthReportView`):** Cấu trúc 3 dòng: **Lựa chọn → Điều kiện thị trường → Kết quả** + bảng dòng tiền **4 bước** + tách riêng sai lệch dự toán cơ sở / hiệu ứng biến cố / lỗi ngẫu nhiên. Hỗ trợ nút "Thử phương án khác (bản sao)" chỉ đọc bản sao cùng tiền tố và RNG, đổi đúng 1 biến, không sửa phiên gốc và không hé lộ lượt sau (tách thành mục nhỏ optional nếu quá giờ — ưu tiên ổn định luồng chính).
- **45–75 giây cuối (`EndGameView`):** Hiện tháng nợ đỉnh, tháng lỗ nhất, tổng lô loại, số tháng dùng kho/xưởng, 2 bài học chọn từ số liệu (`lesson_*`), câu hỏi nộp: *"Nếu chơi lại, đổi quyết định nào ở tháng nào, dựa vào con số gì?"*.
- **Chấm điểm giảng viên (tách khỏi hạng game):** Đề xuất **4 điểm tái lập đúng + 3 điểm giải thích nhân quả + 3 điểm so sánh phương án có số**.
