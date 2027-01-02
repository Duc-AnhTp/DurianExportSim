# PortTrip r7 Final Verification Report (ZH / EN · USD · Win64 + WebGL)

## 1. Release Packages & Integrity
| Target | Output ZIP | Size | SHA-256 |
|---|---|---|---|
| **Win64 (Mono)** | `Releases/MuaVang-PortTrip-Win64-Mono-20261228-r7.zip` | `33,033,011` bytes (`31.50 MB`) | `7b5e13c561cb57c5484ab130cff5ecab626cb2cbb1d3914a9df2460302545597` |
| **WebGL (Uncompressed + `decompressionFallback`)** | `Releases/MuaVang-PortTrip-WebGL-20261228-r7.zip` | `15,287,077` bytes (`14.58 MB`) | `6c6a10d484cee590476f177e32a10f030f3153f435b7c13a21d0ee3ff4b6abd8` |

- **Preservation check**: All `11` prior ZIP files (`r1..r6` + all CP2 12-month ZIPs) verified against baseline SHA-256 checksums (`OLD_ZIPS_CHECKED=11 MISMATCHES=0`).
- **Clean archive contents**: `BAD_FILES_COUNT=0` (no `*_DoNotShip`, no QA artifacts, no legacy `HUONG-DAN*.txt`). Includes pure ZH/EN `README-PORTTRIP-R7-ZH-EN.txt` and `README-WEBGL-R7-ZH-EN.txt` plus OFL/CC0 licenses.
- **History isolation**: Win64 saves to `PortTripR7History.json`; WebGL uses `PlayerPrefs` key `PortTripR7_History_v1` wrapped in `try/catch`. Zero PII saved (`History.ZeroPiiSaved=PASS`).

## 2. Language, Font & Glyph Verification
- **Default**: `中文` (`ZH`), instant toggle `中文` ↔ `EN` updates Start, Negotiation, Station Modals, HUD, GPS, Map `M`, 3D building signboards, Toasts, and ERP Monthly P&L without reload.
- **Zero Vietnamese scan**: Automated Unicode regex scan across all `14` r7 files (`Core/PortTripR7*.cs`, `Runtime/PortTripR7*.cs`, `Editor/PortTripR7*.cs`, `Assets/WebGLTemplates/PortTripR7/index.html`, `README-PORTTRIP-R7-ZH-EN.txt`, `README-WEBGL-R7-ZH-EN.txt`) -> **`VI_HITS_ALL_14_FILES: []`**.
- **Static embedded SDF font (Win64 + WebGL identical)**: Built OFL subset `Assets/_Project/Fonts/NotoSansSC-R7-Subset.otf` (`149,612` bytes) and baked `Assets/_Project/Fonts/PortTripR7-SDF.asset` -> **`glyphs=605 atlas=2048x2048 missing=0`**. No OS font dependency on WebGL/macOS/HarmonyOS.
- **Identity & Logo**: Original school logo preserved on Start and Summary. Displays `阮陈金银 · 24249004` (`ZH`) / `Nguyen Tran Kim Ngan · 24249004` (`EN`) once on Start and once on Summary; hidden while driving; excluded from history JSON.

## 3. Architecture & Gameplay Highlights (`PortTrip r7`)
- **7-Hub International Neutral 3D World (`500m × 340m`, river + 3 bridges, layered low-poly hills, distant road continuations, outer-loop ambient trucks)**:
  1. `国际外贸总部` / `International Export HQ`
  2. `冷链与贸融银行` / `Cold-Chain & Trade Bank Hub` (animated cold-vapor mist)
  3. `标准农业产区 A` / `Standard Agro-Zone A` (`$280,000`)
  4. `精品农业产区 B` / `Premium Agro-Zone B` (`$310,000`)
  5. `分拣质检中心` / `Packing & QC Center` (`$20,000` mandatory + optional `$6,000` MRL lab; 4-corner open intersection canopy)
  6. `海关与原产地中心` / `Customs & C/O Clearance Hall` (`$4,000` C/O FTA 0% tariff vs 12% MFN; animated Red/Green lamps + barrier; 4-corner open canopy)
  7. `国际海运港 A` / `International Seaport A` (gantry cranes + bobbing container ship) & `跨境陆路口岸 B` / `Cross-Border Land Port B` (barrier + Red/Green lamps + queued trucks + mountain tunnel)
- **3-Axis Negotiation (2 Rounds/Buyer + Counter-offer + Walk-away + Emergency Broker)**, `$180,000` equity, working capital / `L/C 30d` loan interest (`1.8%/30d`, `1.2%/30d + $2,200`, `10d/30d/60d`), Emergency Overdraft (`3.5%/30d + $2,000`), 9-event chain (`2–3` per trip), Quality Claim below `85%`, SLA penalty `$9,000` once.
- **Demo Presets**: `Random Market`, `FTA C/O Zero-Tariff`, `MFN Tariff & Red-Channel Storm`, `Net-30 Late Cash Crunch` + `Replay Same Month` / `New Market Month`.

## 4. Verification Results
- **`R7_FinalQA` (Unity Mono Player)**: **`passed=50 failed=0`, `QA_EXIT=0`**.
  - **2 continuous zero-teleport drives**:
    - Drive #1 (`FtaZeroTariff`, `C/O 0%` + Deep-Freeze + L/C Buffer -> Seaport A): Bank `6.5s` -> Agro A `10.1s` -> Pack `13.3s` -> Customs `4.8s` -> Port A `15.8s`. **ERP Net Profit `$91,500` | Margin `21.5%` | ROE `50.8%` | Rank `S`** (`$0` reconciliation drift).
    - Drive #2 (`MfnRedChannelStorm`, skipped loan & C/O, ignored Reefer spike -> Land Port B): Bank `6.5s` -> Agro A `10.1s` (shortfall warning + Emergency Overdraft) -> Pack `13.3s` -> Customs `4.7s` (MFN `12%` `-$51,000`) -> Reefer spike (`80%` quality claim) -> Land Port B `16.1s`. **ERP Net Profit `$31,925` | Margin `7.5%` | ROE `17.7%` | Rank `B`** (`$0` reconciliation drift).
  - Freeze check: Map `M` freezes BOTH SLA timer and 3D animations (`Freeze.SlaFrozenOnMap`, `Freeze.3DAnimFrozenOnMap`, `Freeze.AmbientTruckFrozen` = PASS).
  - Negotiation check: Round 1 Counter-offer, Round 2 lock, Buyer A walk-away switches to B, Both locked triggers Emergency Broker = PASS.
  - Font & Loc checks: `Font.ZeroMissingGlyphs=PASS`, `Loc.ZeroViInLiveUi=PASS`.
- **Extracted Win64 ZIP smoke**: Launched `MuaVang.exe` without `-screen` flags -> `WIN64_PID=2384 WINDOW=1038x614 CLIENT=1024x576 HAS_TITLEBAR=True`, `WM_CLOSE` exited cleanly (`WIN64_WM_CLOSE_EXITED=True EXIT_CODE=0`), `CLEAN_R7_HISTORY_EXISTS=False`.
- **Extracted WebGL ZIP HTTP + Headless Chrome smoke**:
  - Local Python HTTP server returned `HTTP 200` on all `6` files (`index.html`, `README-WEBGL-R7-ZH-EN.txt`, `Build/WebGL_R7.loader.js`, `Build/WebGL_R7.framework.js`, `Build/WebGL_R7.wasm` with `application/wasm`, `Build/WebGL_R7.data`).
  - Headless Chrome (`SwiftShader`) fetched loader/framework/wasm with `200`, `0` console errors, `0` CORS errors, `0` uncaught JS exceptions (`favicon.ico` 404 only).
- **12-month `Core/` regression check**:
  - `git diff --stat Assets/_Project/Scripts/Core/` is **empty** (zero files modified in the 12-month `Core/`).
  - **Environment limitation**: `dotnet run --project Tools/Tests` could not execute on this machine because `Tools/Tests/Tests.csproj` targets `net8.0` while only `.NET 10.0.15` SDK/runtime is installed (`NU1100`), and Windows Application Control (`0x800711C7`) blocks loading freshly compiled unsigned test DLLs from `scratch/bin/`.

## 5. Key Evidence Screenshots (`Artifacts/PortTripQA/R7_FinalQA/`)
- Start ZH/EN (`1280×720`, `1920×1080`): `01_r7_start_zh_1280x720.png`, `02_r7_start_en_1280x720.png`, `03_r7_start_en_1920x1080.png`, `04_r7_start_zh_1920x1080.png`
- 3-Axis Negotiation Counter-Offer & Broker: `05_r7_neg_counter_zh_1280x720.png`, `06_r7_neg_counter_en_1280x720.png`, `07_r7_neg_broker_en_1280x720.png`
- 7-Hub Map `M` ZH/EN: `08_r7_map_7hubs_zh_1280x720.png`, `09_r7_map_7hubs_en_1280x720.png`
- Bank, Agro Ready/Shortfall, Packing, Customs C/O, Red Channel, Reefer Spike: `10..14_*.png`, `18_r7_agro_shortfall_zh_1280x720.png`, `18b_r7_reefer_spike_zh_1280x720.png`
- Seaport A & Land Port B Panoramas: `15_r7_seaport_a_panorama_1280x720.png`, `19_r7_landport_b_panorama_1280x720.png`
- ERP Monthly P&L (`C/O 0%` vs `MFN 12%` + Overdraft + Claim): `16_r7_erp_co0_en_1280x720.png`, `17_r7_erp_co0_zh_1280x720.png`, `20_r7_erp_mfn_od_zh_1280x720.png`, `21_r7_erp_mfn_od_en_1280x720.png`
- WebGL Chrome loading page: `webgl_chrome_smoke.png`

## 6. Untested Physical Devices / Limitations
- Not yet tested on physical **macOS (Safari/Chrome)** or physical **Huawei HarmonyOS NEXT** phone/tablet touch screens.
- `Tools/Tests` was blocked by missing `.NET 8.0 Ref` and Windows Application Control (`0x800711C7`) on unsigned local DLLs; no 12-month `Core/` files were modified.
- Only `favicon.ico` returned 404 in Chrome smoke test (harmless browser default request).
