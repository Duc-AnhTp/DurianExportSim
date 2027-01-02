# Bảng Kiểm Phát hành Go/No-Go — Mùa Vàng Xuyên Biên Giới (`v2.3.0`)

**Trạng thái hiện tại:** **HOLD (KHÔNG PHÁT HÀNH)** — mã nguồn Core/Sim/L10n/Editor/UI-patch đã sẵn sàng và biên dịch sạch trên `.NET SDK 8.0.428`, nhưng còn các gate môi trường & người thật chưa hoàn tất.

| # | Tiêu chí Go/No-Go | Trạng thái | Bằng chứng / Ghi chú chặn thực tế |
|---:|---|---|---|
| 1 | `Tools/Tests` & `Tools/Sim` biên dịch `.NET 8` 0 Warning / 0 Error | **PASS** | SDK `8.0.428` (`%LOCALAPPDATA%\Temp\MuaAudit-d5dcc73a\sdk`): `TESTS8=0`, `SIM8=0` |
| 2 | `Tools/Tests` C# `.NET 8` thực thi PASS 100% (`LocChecks`, `ReplayAssert`, 8 sự kiện, T12, CLI) | **BLOCKED (WDAC)** | `0x800711C7` chặn chạy `Tests.dll` cục bộ. Cần chạy trên CI/máy được IT cấp phép. |
| 3 | `Tools/Sim` C# `.NET 8` `480×200` + `2.000` seed mới đạt `Random<15%`, `fixed 35–50%`, `Adaptive 70–85%` | **BLOCKED (WDAC)** | Đã sẵn mã + cờ `--assert-targets` + tự tìm seed đảo chiều; chờ chạy trên CI/máy hợp lệ. |
| 4 | `loc.txt` VI/EN/ZH (`187` key, 4 cột, UTF-8 không BOM, trailing newline, regex hằng số) | **PASS (static)** | Xác minh bằng Python mirror `LocChecks` (`errors=0`); chờ chạy thêm `LocChecks` C# trên CI. |
| 5 | Font tĩnh `NotoSansSC-Regular.ttf` + `OFL.txt` + `MuaVang-SDF.asset` + `GlyphCheck` (`0` missing) | **PENDING UNITY** | Đã cập nhật `LocCharsetExporter.cs` & `GlyphCheck.cs`; cần Unity Editor + tải font tĩnh có `OFL.txt`. |
| 6 | Scene `Gameplay.unity` + 4 panel uGUI + TMP + kiểm mắt `5×3` + PlayMode tests | **PENDING UNITY** | Đã sửa trực tiếp `GoldenSeasonView.cs`, `UITheme.cs`, `Localization.cs`, `SparklineChart.cs`, `DebugGameView.cs`. Chưa có Unity Editor để tạo `.unity` / `MonthReportView` / `EndGameView` / `HelpPopup` wired scene / ảnh chụp. |
| 7 | Kiểm chéo 10 fixture (`.NET 8` / Unity Editor / Player) `<= 1e-9` | **PENDING CI + UNITY** | Đã viết `FixtureVerifier.cs` + parser `Program.cs` chuẩn `"R"`; chưa sinh được file `replays.txt` từ C# do WDAC. |
| 8 | QA Windows x86-64 Mono ZIP (2 máy sạch, offline, Defender, path tiếng Việt có dấu) | **PENDING UNITY + HUMAN** | Đã viết `BuildScripts.cs` & `HUONG-DAN.txt`. |
| 9 | QA WebGL HTTPS cho Mac (Safari/Chrome MacBook thật, `application/wasm`) | **PENDING HOST + MAC** | Đã viết `BuildScripts.BuildWebGL()`. |
| 10 | Playtest người thật `≥ 8` người mới (≥6/8 xong 5–10 phút, ≥6/8 giải thích 2 nhân quả, 8/8 nộp ảnh+mã) | **PENDING HUMAN TEST** | Tuyệt đối không thay bằng bot. |
| 11 | EGM Goldfish Review độc lập + Review toàn nhánh cuối | **PENDING COORDINATOR** | Đã xử lý đủ 18 phát hiện từ review đơn `e24698d`; chờ review lại commit triển khai. |
| 12 | Follow-up: đồng bộ `durian-sim-unity/SKILL.md` sau khi phát hành | **DEFERRED (POST-RELEASE)** | Ghi nhận theo review #18. |
