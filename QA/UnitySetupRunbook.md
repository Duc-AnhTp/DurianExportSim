# Quy trình Dựng Scene TMP, Kiểm Định & Build Unity (`QA/UnitySetupRunbook.md`)

**Phiên bản mục tiêu:** Unity **2022.3.62f2 LTS** (đã vá CVE-2025-59489) hoặc **Unity 6000.x** đã kiểm định, kèm module **Windows Build Support (Mono)** và **WebGL Build Support**.  
**Trạng thái hiện tại:** **CHƯA CHẠY** (máy kiểm tra hiện tại chưa cài Unity Editor).

## 1. Chuẩn bị font tĩnh & giấy phép OFL
1. Tải bản **static** `NotoSansSC-Regular.ttf` (không dùng variable font) kèm tệp giấy phép `OFL.txt` từ Google Fonts.
2. Đặt vào:
   - `Assets/_Project/Fonts/NotoSansSC-Regular.ttf`
   - `Assets/_Project/Fonts/OFL.txt`
3. Ghi lại SHA-256 thực của cả 2 tệp vào `QA/EnvBaseline.md`.

## 2. Xuất charset & tạo TMP Font Asset tĩnh
1. Mở project trong Unity Editor (2D URP template).
2. Chạy menu: **`Tools/Mua Vang/Export TMP Charset from loc.txt`** → sinh `Assets/_Project/Editor/Charset.txt` (UTF-8 NFC, không đóng kèm `Resources/`).
3. Mở **`Window > TextMeshPro > Font Asset Creator`**:
   - Source Font File: `NotoSansSC-Regular.ttf`
   - Sampling Point Size: Auto Sizing (hoặc 36), Padding: `6`, Atlas Resolution: `2048×2048` (tăng lên `4096×2048` hoặc tách fallback nếu thiếu chỗ)
   - Character Set: `Characters from File` → `Assets/_Project/Editor/Charset.txt`
   - Render Mode: `SDFAA` (Static)
   - Save as: `Assets/_Project/Fonts/MuaVang-SDF.asset`
4. Chạy menu: **`Tools/Mua Vang/Verify TMP Glyphs`** (`GlyphCheck.VerifyOrThrow()`):
   - Quét cả `Charset.txt` **lẫn** trực tiếp `Assets/_Project/Resources/loc.txt` (3 cột VI/EN/ZH).
   - Phải log `GLYPH_CHECK_PASS: 0 missing out of ... codepoints`.

## 3. Tạo scene `Gameplay.unity` ở BuildIndex 0
1. Chạy menu: **`Tools/Mua Vang/Setup Gameplay Scene (BuildIndex 0)`** (`SceneSetupUtility.CreateOrUpdateGameplayScene()`).
2. Xác nhận `Assets/_Project/Scenes/Gameplay.unity` có đúng:
   - 1 `EventSystem` (InputModule khớp Active Input Handling của project)
   - 1 `GameRoot` gắn `GoldenSeasonView` (đã gán `bundledFont = NotoSansSC-Regular.ttf`)
   - `EditorBuildSettings` có `Gameplay.unity` ở index `0` (enabled)
3. **Nâng cấp TMP (P2.T3–T4 / P3.T1–T4):**
   - Trước khi phát hành, chuyển các component `UnityEngine.UI.Text` / `InputField` trong `GoldenSeasonView.cs` sang `TextMeshProUGUI` / `TMP_InputField` dùng `MuaVang-SDF.asset` (đã có `UITheme.SetTmpFont` / `GetTmpFont` sẵn sàng).
   - Tách `MonthReportView.cs`, `EndGameView.cs`, `HelpPopup.cs`, và popup `RiskConfirm` khi `StressLiquidityWarning == true`.

## 4. Kiểm định tự động trước khi build
1. **`Tools/Mua Vang/Verify 10 Canonical Replay Fixtures`** (`FixtureVerifier.VerifyOrThrow()`): phải pass `10/10` (`<= 1e-9`) khớp `Tools/Tests/Fixtures/replays.txt`.
2. **`Window > General > Test Runner > PlayMode`**: chạy toàn bộ test trong `Assets/_Project/Tests/PlayMode/GoldenSeasonPlayModeTests.cs`:
   - `EventSystem_SingleInstanceWithInputModule`
   - `TopLangBar_HeightAtLeast44_AndNoDuplicateStartLangs`
   - `InvestCard_WcagContrastAA_SelectedAndReady`
   - `EndModal_ReTranslatesOnLanguageSwitch`
   - `StartError_ReTranslatesOnLanguageSwitch`
   - `ForecastOnly_DoesNotRebuildSparkline`
3. Kiểm mắt `5×3` (5 độ phân giải `1280×720`, `1366×768`, `1920×1080`, `2560×1080`, `1440×900` × 3 ngôn ngữ `VI`/`EN`/`ZH`), lưu ảnh vào `QA/screenshots/`.

## 5. Build Win64 Mono ZIP & WebGL (batchmode / menu)
```powershell
# Win64 Mono (tự chạy Precheck Scene -> GlyphCheck -> FixtureVerifier trước khi build)
& "<Unity.exe>" -batchmode -nographics -quit -projectPath . -executeMethod Game.EditorTools.BuildScripts.BuildWin64Mono -logFile Builds/win64.log

# WebGL (Brotli + decompressionFallback)
& "<Unity.exe>" -batchmode -nographics -quit -projectPath . -executeMethod Game.EditorTools.BuildScripts.BuildWebGL -logFile Builds/webgl.log
```
Sau build: đóng gói `MuaVang-v2.3.0-win64-mono.zip` kèm `HUONG-DAN.txt` & `OFL.txt`, tạo `SHA256SUMS.txt`, quét Microsoft Defender, kiểm trên 2 máy Windows sạch offline (đường dẫn có khoảng trắng & dấu tiếng Việt).
