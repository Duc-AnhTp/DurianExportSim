# Quy trình Dựng Scene TMP, Kiểm Định & Build Unity (`QA/UnitySetupRunbook.md`)

**Phiên bản mục tiêu:** Unity **2022.3.62f2 LTS** (đã vá CVE-2025-59489) hoặc **Unity 6000.x** đã kiểm định, kèm module **Windows Build Support (Mono)** và **WebGL Build Support**.  
**Trạng thái hiện tại:** **CHƯA CHẠY** (máy kiểm tra hiện tại chưa cài Unity Editor).

## 1. Chuẩn bị font tĩnh & giấy phép OFL
1. Đặt font tĩnh subset + giấy phép chính thức (đã có sẵn trong repo, xem [FontManifest.md](FontManifest.md)):
   - `Assets/_Project/Fonts/NotoSansSC-Regular.otf` (`126,428` bytes, `656` glyph subset từ `notofonts/noto-cjk`)
   - `Assets/_Project/Fonts/OFL.txt`
   - `Assets/_Project/Fonts/NOTO-CJK-LICENSE.txt`
2. Checksum SHA-256 thực tế đã được ghi trong `QA/FontManifest.md`.

## 2. Xuất charset & tạo TMP Font Asset tĩnh
1. Mở project trong Unity Editor (2D URP template).
2. **Thiết lập tự động lặp được (1 lệnh):** chạy menu **`Tools/Mua Vang/Run Full Editor Setup (SDF + Scene + Verify)`** (`SceneSetupUtility.FullSetupMenu()`), hoặc batchmode:
   ```powershell
   & "<Unity.exe>" -batchmode -nographics -quit -projectPath . -executeMethod Game.EditorTools.SceneSetupUtility.FullSetupCli -logFile Builds/setup.log
   ```
   Lệnh này tự động: xuất `Assets/_Project/Editor/Charset.txt` (NFC) → tạo static SDF `Assets/_Project/Fonts/MuaVang-SDF.asset` (tự tăng atlas `2048×2048 → 4096×2048 → 4096×4096` nếu cần) → tạo `Assets/_Project/Scenes/Gameplay.unity` (MainCamera, 1 EventSystem khớp `ENABLE_INPUT_SYSTEM`/`ENABLE_LEGACY_INPUT_MANAGER`, GameRoot gán `MuaVang-SDF.asset`, BuildIndex 0) → chạy `ProjectSetupValidator.ValidateBeforeBuild(allowOpenScene: true)` → `GlyphCheck.VerifyOrThrow()` → `FixtureVerifier.VerifyOrThrow()`.
3. *(Tùy chọn thủ công)* Có thể chạy từng menu riêng: **`Export TMP Charset from loc.txt`**, **`Build Static TMP SDF Asset (from Charset.txt)`**, **`Setup Gameplay Scene (SDF + EventSystem + BuildIndex 0)`**, **`Validate Unity 2D URP Project Setup`**, **`Verify TMP Glyphs`**.

## 3. Tạo scene `Gameplay.unity` ở BuildIndex 0
1. Chạy menu: **`Tools/Mua Vang/Setup Gameplay Scene (SDF + EventSystem + BuildIndex 0)`** (`SceneSetupUtility.CreateOrUpdateGameplayScene()`).
2. Xác nhận `Assets/_Project/Scenes/Gameplay.unity` có đúng:
   - 1 `Camera` tagged `MainCamera` (orthographic, có `UniversalAdditionalCameraData` khi dùng URP)
   - 1 `EventSystem` (InputModule khớp Active Input Handling của project)
   - 1 `GameRoot` gắn `GoldenSeasonView` (đã gán `bundledTmpFont = MuaVang-SDF.asset` và `bundledFont = NotoSansSC-Regular.otf`)
   - `EditorBuildSettings` có `Gameplay.unity` duy nhất ở index `0` (enabled)
3. **UI TMP & 4 view P3:** Đã chuyển toàn bộ UI gameplay sang `TextMeshProUGUI`/`TMP_InputField` qua `UIFactory.cs` (`0` `UnityEngine.UI.Text`/`InputField`) và tách `MonthReportView.cs`, `EndGameView.cs`, `HelpPopup.cs`, `RiskConfirmPopup.cs`. Khi chạy Unity, xác nhận `bundledTmpFont` đã trỏ tới `Assets/_Project/Fonts/MuaVang-SDF.asset`.

## 4. Kiểm định tự động trước khi build
1. **`Tools/Mua Vang/Verify 10 Canonical Replay Fixtures`** (`FixtureVerifier.VerifyOrThrow()`): phải pass `10/10` (`<= 1e-9`) khớp `Tools/Tests/Fixtures/replays.txt`.
2. **`Window > General > Test Runner > PlayMode`**: chạy toàn bộ **16** test trong `Assets/_Project/Tests/PlayMode/GoldenSeasonPlayModeTests.cs`:
   - `EventSystem_SingleInstanceWithInputModule_AndNoDebugView`
   - `TopLangBar_HeightAtLeast44_AndAboveAllOverlays_NoDuplicateStartLangs`
   - `InvestCard_WcagContrastAA_SelectedAndReady`
   - `TopHud_BadgesAndHelp_DoNotOverlapTopLangBar`
   - `CloseMonth_DoubleSubmitLocked_OpensMonthReportFirst`
   - `RiskConfirm_TriggersOnStress_CancelPreservesMonth`
   - `EndGameView_NonScrolling_RichTextOff_LiveRelocalization`
   - `HelpPopup_FourCardsAndSkip_StartErrorRelocalizes`
   - `ForecastOnly_ShowsOverloadSimultaneously_NoSparklineRebuild`
   - `ZeroLegacyUiTextOrInputField_InGameplayHierarchy`
   - `LanguageSwitch_PreservesDraftInputsAndContainers`
   - `MonthReport_ZeroLots_ShowsDashForDelay`
   - `EndGameView_CopyButtonFallback_DoesNotThrow`
   - `FormatThreshold_Shows4DecimalsNearBoundary`
   - `EstBox_ThreeWarningsSimultaneous_NoOverlapAndConsistentRounding`
   - `PopupCancel_OnlyClosesTopMost_AndRespectsReviewMode`
3. Kiểm mắt `5×3` (5 độ phân giải `1280×720`, `1366×768`, `1920×1080`, `2560×1080`, `1440×900` × 3 ngôn ngữ `VI`/`EN`/`ZH`), lưu ảnh vào `QA/screenshots/`.

## 5. Build Win64 Mono ZIP & WebGL (batchmode / menu)
```powershell
# Win64 Mono (tự chạy Precheck Scene -> ProjectSetupValidator -> GlyphCheck -> FixtureVerifier trước khi build)
& "<Unity.exe>" -batchmode -nographics -quit -projectPath . -executeMethod Game.EditorTools.BuildScripts.BuildWin64MonoCli -logFile Builds/win64.log

# WebGL (Brotli + decompressionFallback)
& "<Unity.exe>" -batchmode -nographics -quit -projectPath . -executeMethod Game.EditorTools.BuildScripts.BuildWebGLCli -logFile Builds/webgl.log
```
Sau build: đóng gói `MuaVang-v2.3.0-win64-mono.zip` kèm `HUONG-DAN.txt`, `OFL.txt` & `NOTO-CJK-LICENSE.txt`, tạo `SHA256SUMS.txt`, quét Microsoft Defender, kiểm trên 2 máy Windows sạch offline (đường dẫn có khoảng trắng & dấu tiếng Việt).
