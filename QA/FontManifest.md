# Font Manifest — `NotoSansSC-Regular.otf` Subset (`QA/FontManifest.md`)

**Ngày tải & subset:** 2026-12-23  
**Công cụ subset:** Python `fontTools.subset` (`layout_features: kern, liga, mark, mkmk, ccmp, locl`, `notdef_glyph: True`, `symbol_cmap: True`)  
**Trạng thái Unity TMP SDF:** **PENDING UNITY** (đã sẵn font tĩnh subset + `Charset.txt` + `TmpFontSetupUtility.cs` + `GlyphCheck.cs`, nhưng chưa có Unity Editor để sinh `Assets/_Project/Fonts/MuaVang-SDF.asset` và chạy `GlyphCheck.VerifyOrThrow()`).

## 1. Nguồn chính thức & Checksum SHA-256

| Tệp | Nguồn / Đường dẫn | Dung lượng | SHA-256 |
|---|---|---:|---|
| Nguồn gốc `NotoSansSC-Regular.otf` (full SC subset) | `https://raw.githubusercontent.com/notofonts/noto-cjk/main/Sans/SubsetOTF/SC/NotoSansSC-Regular.otf` (`30,890` cmap codepoints) | `8,331,336` bytes | `FAA6C9DF652116DDE789D351359F3D7E5D2285A2B2A1F04A2D7244DF706D5EA9` |
| Font đóng gói repo `Assets/_Project/Fonts/NotoSansSC-Regular.otf` | Subset từ nguồn trên theo `Assets/_Project/Editor/Charset.txt` (`656` cmap codepoints) | `126,428` bytes | `B5A9FEBF88AB0361D88E36067C0EF2F260BD265CB049F271025BA70C172A9DCB` |
| Giấy phép `Assets/_Project/Fonts/OFL.txt` | `https://raw.githubusercontent.com/google/fonts/main/ofl/notosanssc/OFL.txt` | `4,388` bytes | `1C05C68C34F9708415AADA51F17E1B0092D2CEA709BF4A94CD38114F9E73D7D9` |
| Giấy phép `Assets/_Project/Fonts/NOTO-CJK-LICENSE.txt` | `https://raw.githubusercontent.com/notofonts/noto-cjk/main/Sans/LICENSE` | `4,301` bytes | `6A73F9541C2DE74158C0E7CF6B0A58EF774F5A780BF191F2D7EC9CC53EFE2BF2` |
| Charset `Assets/_Project/Editor/Charset.txt` | Trích xuất NFC từ `loc.txt` (`203` key, VI/EN/ZH) + ASCII + ký hiệu động + `ễựằớộử` (`656` ký tự) | `1,760` bytes | Kiểm bằng `LocCharsetExporter.ExportCharset()` trong Unity |

## 2. Kiểm tra độ phủ Glyph (bằng `fontTools`, ngoài Unity)
- Full `NotoSansSC-Regular.otf`: `656 / 656` codepoints, **`0` missing**.
- Subset `Assets/_Project/Fonts/NotoSansSC-Regular.otf`: `656 / 656` codepoints, **`0` missing**.
- Bộ ký tự kiểm mắt bắt buộc (`ễựằớộử嫩黄寄售跨境黄金季≥≤−✓▲●—→`): **`[]` (0 missing)**.

> **Lưu ý:** Kiểm tra trên bằng `fontTools` xác nhận bảng `cmap` OpenType đầy đủ; **chưa thay thế** bước `TmpFontSetupUtility.BuildOrUpdateSdfAsset()` và `GlyphCheck.VerifyOrThrow()` trong Unity Editor (cần kiểm rendering SDFAA thực tế).
