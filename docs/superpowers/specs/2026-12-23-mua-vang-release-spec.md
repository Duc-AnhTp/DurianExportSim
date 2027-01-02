# Đặc tả Tổng thể — Mùa Vàng Xuyên Biên Giới (v2.3.0 Release Spec)

**Trạng thái:** Đang triển khai theo chỉ đạo tự quyết của Chủ (`msg_58428a586789` & `msg_14958ba0325a`, 2026-12-23) — không push, merge hoặc phát hành công khai  
**Ngày lập:** 2026-12-23  
**Repo nền đối chiếu:** Nhánh gốc `main` @ HEAD `1595fa1b6be7182eca566f65b04088953a06890d` (`v2.2.1`, `RulesetHash = B5647C7D29BA`, 22 tệp theo dõi)  
**Báo cáo kiểm toán gốc:** `D:/User/HUCE/HK1_2627/MuaVang-Audit-d5dcc73a/Bao-cao.md` (cùng `final.py`, `loc-lab.txt`, `charset.txt`, `baseline8.log`, `f1.log`, `f2.log`, `cases-lab.log`, `EGM-preflight.md`)  
**Gói nguồn đối chiếu:** `MuaVang_codebase_v2.2.1.zip` (42.873 byte, SHA-256 `64544CE80FE3F0159CBB476632EFB95D21B5F0C5343281CDAEE470FC27A55D8A`). Không tìm thấy `MuaVang_codebase_2.zip` trong phạm vi máy cục bộ.

---

## 1. Mục tiêu và phạm vi phát hành

Đưa *Mùa Vàng Xuyên Biên Giới* từ gói nguồn `v2.2.1` (chỉ có thư mục `Assets/` và `Tools/`, chưa có Unity project/scene/font/build) lên bản phát hành giáo dục **`v2.3.0`** sẵn sàng cho:
- Một sinh viên điều hành ngoại tuyến **12 tháng** xuất khẩu sầu riêng trong **5–10 phút** (330–540 giây) trên máy phòng thực hành Windows (gói **Windows x86-64 Mono ZIP**) hoặc qua **WebGL HTTPS** cho máy MacBook/phòng máy chặn `.exe`.
- Một giảng viên kiểm mã replay (nháp vs nộp bài), xác minh tái lập từng tháng và chấm theo rubric tách khỏi hạng game may mắn.
- Bộ công cụ dòng lệnh `.NET 8` (`Tools/Tests`, `Tools/Sim`) kiểm chứng determinism, invariants và cân bằng kinh tế thực thụ bằng **C#** (không dùng mô hình Python để tuyên bố đã cân bằng Unity).

### Đặc tả con đi kèm
1. [2026-12-23-mua-vang-core-balance-spec.md](2026-12-23-mua-vang-core-balance-spec.md) — Kiến trúc Core thuần C#, replay/nộp bài, 19 lần rút, tài chính 4 bước, 12 tháng/3 hồi/8 sự kiện/5 KPI/2 đầu tư, bảng cân bằng `v2.3.0`, 6 đánh đổi.
2. [2026-12-23-mua-vang-ui-l10n-spec.md](2026-12-23-mua-vang-ui-l10n-spec.md) — Nội dung & `loc.txt` (168+ key VI/EN/ZH), font tĩnh TMP SDF + `GlyphCheck`, 1 scene `Gameplay.unity` + 4 panel uGUI + 5 lớp màn hình, UX Heuristics & WCAG AA accessibility, luồng sư phạm 5–10 phút.
3. [2026-12-23-mua-vang-qa-release-spec.md](2026-12-23-mua-vang-qa-release-spec.md) — Hạ tầng `.NET 8`/Unity 2D URP, xử lý Application Control hợp lệ, kiểm chéo 10 fixture, playtest người thật ≥8 người mới, QA Windows Mono ZIP & WebGL Mac, đóng gói/checksum/Defender, hướng dẫn và rollback.

---

## 2. Ràng buộc bất biến toàn dự án (Global Constraints)

| Hạng mục | Quy định bắt buộc (không hạ chuẩn) |
|---|---|
| Kiến trúc Core | `Assets/_Project/Scripts/Core/Game.Core.asmdef` giữ `"noEngineReferences": true`. Cấm tuyệt đối `UnityEngine` hoặc API Unity trong `Core/`. |
| Luồng dữ liệu 1 chiều | `UI → GameSession → EconomyEngine → (Balance, Events, Models, DeterministicRandom)`. UI không tự tính tiền/lãi/nợ/rủi ro/độ tươi/ngưỡng hạng. |
| Snapshot bất biến | Core giữ `GameState`/`MonthReport` nội bộ; UI chỉ đọc `GameStateSnapshot`, `MonthReportSnapshot`, `ReadOnlyCollection` trên bản sao mảng (`Array.AsReadOnly(_reports.ToArray())`). |
| Determinism & RNG | Chỉ dùng `DeterministicRandom` (FNV-1a 32-bit UTF-16 char + xorshift32, trạng thái `0 → 1`). Seed RNG = `"{Balance.RulesetVersion}_{Seed}"`, không chứa `StudentId`. Đúng **19 lần rút/tháng** (3 sự kiện + 8 cặp `riskRoll`/`gradeRoll`). |
| Quản lý phiên bản luật | Mọi thay đổi công thức, hằng số, `Calendar`, `Events`, thứ tự resolve, ngưỡng hạng, clamp/snap hoặc format replay bắt buộc nâng `Balance.RulesetVersion = "v2.3.0"` và bảo đảm `RulesetHash` (SHA-256 12 hex viết hoa) bao phủ đầy đủ. |
| Tương thích Replay | Giữ mã hóa 7 ký tự/tháng (`Cont 0-9`, `Linked 0-9A`, `F/P`, `Sea 0-9A`, `D/C`, `Cold 0/1`, `Expand 0/1`, bước `0.1`). Tách rõ chế độ `ReplayMode.Draft` vs `ReplayMode.Submission`; giữ bộ đọc tương thích `v2.2.1` cho lịch sử cũ mà không cho nộp mã cũ vào bài v2.3.0. |
| Chuẩn hóa đầu vào | `StudentId` (1–20 chữ/số ASCII) và `Seed` (1–16 chữ/số ASCII) chuẩn hóa **một lần duy nhất** trước khi khởi tạo RNG; giữ số `0` đầu; từ chối ký tự điều khiển, dấu `|`, `-`, khoảng trắng, rich text tag. |
| Ngôn ngữ & phông | Mọi chuỗi hiển thị đi qua `Localization.T/F` + `Assets/_Project/Resources/loc.txt` đủ 4 cột `key|vi|en|zh` (UTF-8 không lỗi BOM). Cấm hardcode chữ UI. Font đóng gói tĩnh (Noto Sans SC Regular + OFL), 0 glyph thiếu qua `GlyphCheck`. |
| Mục tiêu cân bằng C# | Trên C# .NET 8 (KHÔNG phải Python), với `480 × 200` seed (0–199) và `2.000` seed mới (`20000–21999`): `Random < 15%`, `best fixed` trong **`35–50%`**, `Adaptive` trong **`70–85%`**, không có fixed nào áp đảo (`≥ 50%`). |
| Tải giả định | 1 người chơi ngoại tuyến 5–10 phút; 1 giảng viên kiểm mã; CLI chạy mô phỏng hàng loạt. Không thêm DB, backend tài khoản, hoặc dependency ngoài không cần thiết. |
| An toàn máy thực | **Cấm** tắt Microsoft Defender/Windows Application Control, cấm thêm ngoại lệ bảo mật tùy tiện, cấm bypass chính sách máy trường. Khi bị chặn (`0x800711C7`), dừng và đi theo luồng CNTT/môi trường build hợp lệ. |
| Kiểm thử người thật | Tách bạch kết quả bot (`Tools/Sim`) khỏi playtest người thật. Không tuyên bố "đạt 5–10 phút / dễ hiểu" nếu chưa có ≥8 người mới thực nghiệm. |

---

## 3. Ánh xạ 19 mục Kiểm toán (`Bao-cao.md`) vào phạm vi giải quyết

| Audit # | Mức | Tóm tắt lỗi trong `v2.2.1` | Spec & Plan chịu trách nhiệm |
|---|---|---|---|
| 1 | P0 | Seed bị biến đổi lần hai (`- 0` → ` 0` vs `0`, `SV-01` trùng `SV01`) | `core-balance-spec` §2 → `core-replay` Task 1 |
| 2 | P0 | Replay chưa là bằng chứng nộp hợp lệ (header trống, `9AF0D00` lưu 9 xử 5, mất cờ trễ, exception ngoài FormatException, rich text) | `core-balance-spec` §3 → `core-replay` Task 2 |
| 3 | P1 | Phá sản vẫn ghi doanh thu & lãi dù nợ đỉnh >4 tỷ ở bước 2 | `core-balance-spec` §5 → `core-replay` Task 4 |
| 4 | P1 | Tháng trống `n=0` vẫn tăng PHC, uy tín nông dân/khách và độ tươi | `core-balance-spec` §5 → `core-replay` Task 4 |
| 5 | P1 | Cùng seed chưa chắc cùng biến cố do `FarmerTrust < 75` đổi xác suất bẻ kèo | `core-balance-spec` §4 → `core-replay` Task 4 + `loc` `seed_hint` |
| 6 | P1 | Giá không khớp 18 tấn ở `Q=90`, làm tròn dạt 0, biển báo 0 ngày chờ, kiểm vườn không tính chờ biển | `core-balance-spec` §4 → `core-replay` Task 3 & 4 |
| 7 | P1 | Không thấy cầu nối giữa lãi và tiền (thiếu CAPEX tiền, phí vốn 50%, lãi vay, tiền thực thu, phải thu T12) | `core-balance-spec` §5 + `ui-l10n-spec` §4 → `core-replay` Task 4 + `ui-gameplay` Task 3 |
| 8 | P1 | Chốt hai lần (double-click/Enter lặp) và nhầm kỳ sự kiện/tin tức | `ui-l10n-spec` §4 → `ui-gameplay` Task 2 & 3 |
| 9 | P1 | Cảnh báo che nhau (`else if`), thanh tải lấy kỳ trước, thiếu kịch bản xấu | `core-balance-spec` §6 + `ui-l10n-spec` §4 → `core-replay` Task 5 + `ui-gameplay` Task 2 |
| 10 | P1 | Rect cảnh báo ép ký gửi chiều cao âm (`offsetMin.y=0, offsetMax.y=-434`), tràn 21:9, End che LanguageBar, chuỗi cứng | `ui-l10n-spec` §3–4 → `ui-gameplay` Task 2 & 4 |
| 11 | P1 | EventSystem lệch Active Input Handling; chưa có font bundled & chưa dùng TMP | `ui-l10n-spec` §2 & §5 → `l10n-font` Task 3–4 + `ui-gameplay` Task 1 |
| 12 | P1 | Comparator hồi quy thiếu `TotalProfitAfter`/`Notes`/NaN/tiền tố; T12 có thể bị bỏ qua; `Accepted==0` qua rỗng | `core-balance-spec` §7 → `balance-sim-tests` Task 1 & 2 |
| 13 | P1 | `RulesetHash` chưa bắt thay đổi ngưỡng hạng/công thức; chưa kiểm double `"R"` giữa .NET/Mono/IL2CPP | `core-balance-spec` §2 & §7 → `core-replay` Task 3 + `qa-release` Task 1 |
| 14 | P1 | Biên `3.999 / 4 / 4.001` hiển thị làm tròn khác kết quả chấm | `core-balance-spec` §5 + `ui-l10n-spec` §4 → `core-replay` Task 5 + `ui-gameplay` Task 2 |
| 15 | P2 | `Localization.cs` nuốt lỗi key trùng, thiếu cột, dư `|`, placeholder lỗi | `ui-l10n-spec` §1 → `l10n-font` Task 1 & 2 |
| 16 | P2 | `Tools/Sim` có chiến thuật trùng do clamp 5/6/7, `profits[100]` lệch trung vị chuẩn, `bust` gộp thu hồi PHC | `core-balance-spec` §8 → `balance-sim-tests` Task 3 |
| 17 | P2 | Thiếu thông tin dựng lại Player (`NuGet.config` clear nguồn, thiếu SDK 8, chưa khóa Editor/packages) | `qa-release-spec` §1 → `env-unity-setup` Task 1–3 |
| 18 | P2 | Dựng lại lịch sử & vẽ lại Sparkline mỗi lần kéo slider | `ui-l10n-spec` §4 → `ui-gameplay` Task 5 |
| 19 | P2 | `DebugGameView.cs` lặp luồng & không khóa ép ký gửi; `Notes` rỗng 3 dòng | `core-balance-spec` §1 + `ui-l10n-spec` §5 → `core-replay` Task 3 + `ui-gameplay` Task 5 |

---

## 4. Đánh giá năng lực skill & gate EGM / Ponytail

| Công cụ / Skill | Trạng thái trên máy thực | Cách áp dụng trong bộ kế hoạch |
|---|---|---|
| `durian-sim-unity` | Có sẵn (`SKILL.md` + 3 references) | Áp dụng đầy đủ bất biến Core/UI, Change Playbooks, Output Contract, Mekong Export Terminal uGUI. |
| `writing-plans` | Có sẵn (`superpowers 7.1.0`) | Toàn bộ 1 master + 6 plan con tuân thủ header, Global Constraints, Review Focus 5 ca + test, Task brief độc lập, bước TDD 5 bước. |
| `ponytail` / `ponytail-audit` | Có sẵn (`5.4.0`) | Ưu tiên sửa tối thiểu, xóa `Notes` chết 3 dòng, không thêm dependency/DB/backend, cô lập `DebugGameView`, dùng chung `ReplayAssert`. |
| `ux-heuristics` | Có sẵn (`C:/Users/ducan/.gemini/config/plugins/ux-heuristics/`) | Áp dụng Krug's Laws (giảm nửa chữ, Trunk Test, không bắt nghĩ), Nielsen's 10 Heuristics, Severity 0–4, Quick Diagnostic, WCAG AA ≥4.5:1, nút ≥44×44 px, UX đa văn hóa VI/EN/ZH. |
| `egm` / `egm-review` | Plugin có trên máy (`C:/Users/ducan/.gemini/config/plugins/egm/`), **chưa chạy Goldfish Review** | Kế hoạch hiện dừng ở **intake** như `EGM-preflight.md`. Không giả lập vai reviewer cô lập. Đưa EGM Goldfish Review làm **gate bắt buộc** sau khi chủ duyệt spec & cho phép điều phối reviewer độc lập. |
| Unity Hub / Editor | **Chưa cài** ở đường dẫn mặc định | Được mô tả thành Task 2 & 3 trong `env-unity-setup` (gate dừng chờ cài/cấp máy Unity). |
| `.NET 8` SDK | **Chưa cài** (máy chỉ có `10.0.404`) | Được mô tả thành Task 1 trong `env-unity-setup` (khóa `global.json` khi có SDK 8 hợp lệ). |
| Windows Application Control | **Đang bật cưỡng bức** (CI/UMCI status = `2`) | Xử lý hợp lệ trong `env-unity-setup` Task 1 (ghi nhận lỗi `0x800711C7`, không tắt bảo vệ, xin CNTT/CI/sandbox hợp lệ). |
| MacBook thật / HTTPS host | **Chưa có bằng chứng sẵn sàng** | Tách gate riêng cho đường WebGL trong `qa-release` Task 5. |

---

## 5. Quyết định còn mở cần chủ/giảng viên chốt trước khi thực thi

1. **Tên phiên bản phát hành:** Chốt dùng `v2.3.0` (tách khỏi bản thử `v2.2-lab`) hay tên khác?
2. **Mẫu MSSV và Seed thật của lớp:** Xác nhận regex đề xuất (`ID`: `^[A-Za-z0-9]{1,20}$`, `Seed`: `^[A-Za-z0-9]{1,16}$`) có chứa dấu gạch ngang, gạch dưới, hoặc MSSV chỉ chữ số không?
3. **Chính sách điểm số khi phá sản ở bước 2:** Giữ cập nhật `Compliance`/`FarmerTrust` theo biến cố vật lý (và `BuyerTrust` nếu `Accepted > 0`) để khớp `final.py`, hay đóng băng cả 3 chỉ số ngay khi `Debt > 4`?
4. **Quy ước 15% hàng dạt:** Khóa `15% × 18 tấn = 2,7 tấn/lô` ngoài container (`OffGradeKg = Accepted * 2700`, tổng nguyên liệu ~20,7 tấn/lô) hay `15%` của nguyên liệu thô (`3,176 tấn/lô`)?
5. **Xử lý `Notes` rỗng (3 dòng trong `GameModels.cs`):** Xóa (khuyến nghị ponytail) hay giữ lại để chứa key bài học có cấu trúc?
6. **Cơ chế biến cố theo `FarmerTrust`:** Giữ thiết kế audit (`FarmerTrust < 75` → bẻ kèo 35% vs 15%, giữ 19 lần rút, cập nhật `seed_hint`) hay tách hoàn toàn cú sốc thị trường khỏi trạng thái hợp đồng?
7. **Kênh phát hành chính & dự phòng:** Xác nhận phòng máy Windows dùng **Mono ZIP ngoại tuyến**, có sinh viên dùng MacBook cần **WebGL HTTPS** hay không, và đơn vị nào cấp host HTTPS/chứng nhận IT.
8. **Chấm rubric giảng viên & quyền phát hành font:** Xác nhận rubric đề xuất `4 (tái lập) / 3 (nhân quả) / 3 (so sánh phương án)` tách khỏi hạng game, và xác nhận người bản ngữ rà bản dịch `loc-lab.txt` (EN/ZH) trước khi đóng bản cuối.
9. **Đường thực thi .NET 8 khi WDAC đang bật:** Chọn xin IT ký/cho phép thư mục build, chạy qua máy/CI được cấp phép, hay dùng môi trường build nội bộ khác (tuyệt đối không tắt WDAC).
10. **Cấu hình Unity Editor đích:** Chọn nhánh **Unity 2022.3 LTS** (ưu tiên bản vá đã sửa CVE-2025-59489 như `2022.3.62f2` hoặc mới hơn trong nhánh LTS được phép) hay **Unity 6000.x** đã kiểm định.
