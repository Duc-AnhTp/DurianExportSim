# Báo cáo Mục 76 — PortTrip Harbor Town v8 (Vật lý, Chống xuyên tường, Đô thị & Triển khai)

## 1. Mốc phiên bản & Phạm vi
- **Unity Editor**: `2022.3.62f2 (7670c08855a9)` (`ProjectSettings/ProjectVersion.txt`), **Built-in Render Pipeline**, **Input System `1.14.2`**, **TMP `3.0.9`**. Không nâng Unity, không dùng API Unity 6.3 (`fix-3d-physics-collisions`).
- **Tài liệu kỹ năng đã đọc**: `craft-game-floors/SKILL.md`, `references/camera-rigs.md`, `references/game-feel.md`. Dự án không cài Cinemachine nên giữ nguyên `PortTripCameraController` hiện hữu và áp dụng nguyên tắc damping, framing, anti-occlusion.
- **Nhánh & commit khôi phục**:
  - Baseline v6 (60 nhà không collider): `8510f81`
  - Harbor Town ban đầu: `83258fc` (docs `40870d0`)
  - Tích hợp v7 từ `PortTrip-Cloud-ERP`: `783d296` (bản đồ M dưới `GlobalBarR7` + nhãn không đè) & `c5e31cb` (CSS `.game-placeholder[hidden]`)
  - Mốc ổn định v8 (nguồn sạch cho `PortTrip-AutoDrive`): `56d5447a657b57c4cde242254f42d0b7a403b9f3`
  - Mốc v8 chu kỳ đèn xanh `17.6s` (`72 km/h`, `126/126 PASS`): `a3b1da771c759ed3e3b2d62e9f37831c9d4e5464`
  - **Mốc phát hành Preview v8 (`90 km/h`, offsets `[0,17,0,3]`, `127/129 PASS`)**: `6cc81e38506da2a44a7adc8bf21a0478a4aea0dd`
- **Tôn trọng phạm vi**: Không đổi hợp đồng, D1, P&L, SLA (`95s` / Rush `76s`), không phạt tiền mới (kể cả vượt đèn đỏ), không triển khai 60 tình huống mục 75. Trần tốc độ cuối cho bản preview v8 **`90.0 km/h` (`25.0 m/s`, đã được chủ dự án duyệt)**; giữ nguyên độ bám ngang `0.90 g`, gia tốc `6.8 m/s²`, phanh ABS `9.2 m/s²`.

## 2. Chẩn đoán & Số đo vật lý TRƯỚC (`83258fc`) vs SAU (`a3b1da7`) trên xe thật trong Unity
Đo trực tiếp trên `Rigidbody` thật (`fixedDt = 0.0200 s`, `autoSyncTransforms = false`, `mass = 2400 kg`, `drag = 0`), đọc `rb.position` & `rb.rotation` (loại bỏ sai số interpolation):

| Chỉ số | v8 đầu (`83258fc`, `R7QA_Before2`) | v8 sau tinh chỉnh (`a3b1da7`) | Nhận xét |
|---|---|---|---|
| **Tốc độ tối đa** | `22.0 m/s` (`79.2 km/h`) | **`20.0 m/s` (`72.0 km/h`)** | Phù hợp xe tải đông lạnh nội đô cảng |
| **Tăng tốc `0 → 95% Vmax`** | `3.38 s` / `42.49 m` / avg `0.63 g` / peak **`0.97 g`** | **`4.20 s` / `47.58 m` / avg `0.46 g` / peak `0.69 g`** | Hết cảm giác xe thể thao |
| **Phanh tối đa `95% → 0`** | `1.48 s` / `15.06 m` / avg **`1.44 g`** / peak **`1.97 g`** | **`1.94 s` / `17.87 m` / avg `1.00 g`** (peak `1.61 g` do bước ngưỡng dừng `0.25 m/s`) | Dừng êm hơn, ABS kiểm soát tốt |
| **Nhả trôi `50 → 1.8 km/h`** | `5.10 s` / `35.13 m` | **`6.18 s` / `41.72 m`** | Quán tính trôi tự nhiên hơn |
| **Cua `~11 km/h`** | `R=5.43 m`, `a_lat=0.18 g` | **`R=5.94 m`, `a_lat=0.16 g`** | Dễ vào bãi bốc xếp |
| **Cua `~30 km/h`** | `R=7.09 m`, `a_lat=1.01 g` | **`R=7.99 m`, `a_lat=0.89 g`** | An toàn cho ngã tư `14 m` |
| **Cua `~50 km/h`** | `R=9.48 m`, **`a_lat=2.08 g`** | **`R=21.89 m`, `a_lat=0.90 g`** | Giảm mạnh từ `2.08 g` xuống `0.90 g` |
| **Cua ở `Vmax`** | `R=16.13 m`, **`a_lat=3.05 g`** | **`R=45.17 m`, `a_lat=0.90 g`** | **Xóa lỗi cua `3.05 g` phi thực tế** |
| **Phanh trong cua `60 → 0`** | `1.20 s`, yaw `66.2°`, lat `2.23 g`, comb `2.67 g`, steerStep `2.60°/bước` | **`1.72 s`, yaw `47.6°`, lat `0.51 g`, comb `1.78 g`, steerStep `1.27°/bước`** | Không còn giật lái khi phanh trong cua |
| **Tương đồng `30 FPS vs 60 FPS`** | — | Phanh `19.48 m` (`30fps`) vs `19.67 m` (`60fps`), cùng `2.03 s` | Lệch `< 0.2 m` |

## 3. Các lỗi gốc đã sửa (ngoài vật lý)
1. **Console error `Non-convex MeshCollider` trên `TruckContactShadow`** (`PortTripTruckController.cs`): đổi `Destroy` → `DestroyImmediate(shadowGo.GetComponent<Collider>())`.
2. **Trễ hướng vận tốc 1 bước vật lý** (`autoSyncTransforms=false`): dùng quaternion trung điểm `startRot * Euler(0, yawDeg * 0.5f, 0)` trước khi gán `_rb.velocity`.
3. **60 tòa nhà v6/v7 không collider + quầy chợ/nhà nông trại/xe đỗ**: gắn 1 static `BoxCollider` cho từng công trình, `Counter` + `CrateGuard` ở 10 sạp chợ, `Cottage` trong `PopulateFarmBlock`, và xe tải đỗ (`solidParked: true`).
4. **Lỗ hổng 37 m trên tường biển phía Bắc (`z=131`, `x=123..160`)**: gộp `Wall_NW` và `Wall_NE` thành `Wall_N` liền mạch (`x=0`, rộng `486 m`, `col: true`).
5. **Thân xe tải `BoxCollider` hụt cản trước/sau**: mở rộng `BoxCollider` thành `(2.28, 2.2, 5.22)` bọc trọn cản trước (`+2.61`) và cản sau (`-2.59`). Bổ sung `Physics.ComputePenetration` theo phương ngang trong `OnCollisionEnter`/`OnCollisionStay`.
6. **Camera lọt vào tòa nhà 5 tầng `Office_0` khi lùi sát tường**: thêm `PushCameraOutsideSolids` trong `PortTripCameraController.cs` để nâng camera vượt `bounds.max.y + 3.2 m`.
7. **Xe nền `SmartAmbientTraffic` đè làn ở `Central Ave`**: xóa waypoint thừa `(-91.8, -96.8)` ở `loopWest`, sửa chiều đi Nam ở `loopEast` về làn phải `x=-3.2`.
8. **Trigger bãi đỗ lấn nhẹ mặt đường chính**: siết kích thước bãi khớp lề đường (`Bank: 8.2m`, `Packing: 7.0m`, `Customs: 7.0m`), bỏ biên `+0.8m` dư.
9. **Minimap & bản đồ M đồng bộ bãi đỗ + sửa nhãn `N`**: chiếu `N` ra viền ngoài có lề rộng hơn (không chạm `C/O Hall`), nối đoạn cuối đường GPS và đặt chấm hub đúng tâm bãi đỗ tách rời (`GetHubBay`).

## 4. Kết quả ma trận 14/14 ca kiểm chứng chống xuyên tường (xe thật, `R7QA_Final` / `R7QA_GreenWave2`)

| Ca thử | Bề mặt | `maxPen` | Thân xe | Camera trong tường | Lùi thoát |
|---|---|---|---|---|---|
| `Office_NoseFast_60fps` | `Office_0` (`Body`) | `0.000 m` | PASS | `False` | `True` |
| `Office_NoseFast_30fps` | `Office_0` (`Body`) | `0.000 m` | PASS | `False` | `True` |
| `Office_NoseSlow_60fps` | `Office_0` (`Body`) | `0.016 m` | PASS | `False` | `True` |
| `Office_CornerGraze` | `Office_0` (`Body`) | `0.000 m` | PASS | `False` | `True` |
| `Office_RearBedReverse` | `Office_0` (`Body`) | `0.044 m` | PASS | `False` (đã sửa từ `True`!) | — |
| `Office_RearBed_30fps` | `Office_0` (`Body`) | `0.044 m` | PASS | `False` (đã sửa từ `True`!) | — |
| `Warehouse_NoseFast` | `Cold_Store` | `0.000 m` | PASS | `False` | `True` |
| `Warehouse_RearReverse` | `Cold_Store` | `0.064 m` | PASS | `False` | — |
| `MarketStall_NoseSlow` | `CrateGuard` | `0.041 m` | PASS | `False` | `True` |
| `MarketStall_NoseFast` | `CrateGuard` | `0.020 m` | PASS | `False` | `True` |
| `MarketStall_RearRev` | `CrateGuard` | `0.049 m` | PASS | `False` | — |
| `BridgeRail_AngleFast` | `ParW` | `0.053 m` | PASS | `False` | `True` |
| `BridgeRail_RearRev` | `ParW` | `0.000 m` | PASS | `False` | — |
| `NorthWall_Gap_NoseFast` | `Wall_N` (`x=141.5, z=131`) | `0.000 m` | PASS | `False` | `True` |

**Đối chiếu các vị trí đặc biệt**: `BankRail`/`RailW`/`RailE` được đỡ phía dưới bởi kè đá `Bank_*` và lan can bê tông `ParW`/`ParE` (`col: true`). `TunnelL`/`TunnelR` có collider; `TunnelHole` nằm sau tường kín `Wall_E` (`x=242`). `PackArm`, `CustArm`, `BorderArm` giữ không chặn để tránh khóa lối vào bãi/vạch đích hợp lệ. Gương chiếu hậu nhô `0.17 m` thẩm mỹ để tránh mắc mép.

## 5. Phân tích chu kỳ đèn tín hiệu (`17.6 s`) & SLA 2 tuyến
- **Chu kỳ mới (`PortTripSignalController.cs`)**: `GreenNS = 6.5 s`, `GreenEW = 6.5 s`, `Yellow = 1.4 s`, `AllRed = 0.9 s` (tổng **`17.6 s`**), độ lệch sóng xanh `HQ=0, BANK=14, PACK=2, CUSTOMS=14`.
- **Thoát giao lộ**: `Y + AR = 2.3 s` → xe nền chậm nhất (`10.0 m/s`) đi **`23.0 m`**, xóa sạch hộp giao lộ `18.4 m` + thân xe `4.6 m`. 18 người đi bộ/người bán luôn đứng trên vỉa hè cao/trong sạp, không đi xuống lòng đường.
- **Số đo thực tế 2 tuyến (`R7QA_Green` + `R7QA_GreenWave2`)**:
  - Thời gian lái thuần + 4 lần lùi rời bãi (không đèn đỏ, không sự cố): **Tuyến 1 (`Seaport A`) ≈ `76.8 s`**, **Tuyến 2 (`Land Port B`) ≈ `76.5 s`**, độ lệch đường vòng **`0.0–0.4 m`**.
  - **Hạn thường `95 s`** (mô phỏng 400 pha khởi hành trên chu kỳ `17.6 s`):
    - Express ColdCert (`+1 s`, `$4,500`): **100%** đạt (`avg 81.6–82.0 s`, `max 88.7–88.9 s`)
    - Overtime RedCh (`+2 s`, `$5,500`): **100%** đạt (`avg 82.6–83.0 s`, `max 89.7–89.9 s`)
    - Free ColdCert (`+8 s`, `$0`): **94–96%** đạt (`avg 88.6–89.0 s`)
    - Free RedCh (`+10 s`, `$0`): **81–82%** đạt (`avg 90.6–91.0 s`)
    - *(So với chu kỳ cũ `26.4 s` chỉ đạt `48%` với Overtime `+2 s` và `16%` với Free `+10 s`!)*
  - **Lưu ý trung thực về `R7QA_GreenWave2`**: bộ lái tự động QA bò chậm ở góc vào bãi `Pack` (`30.2 s` thay vì `14.2 s` tự nhiên, `+16 s`), khiến đồng hồ thô in `122.4 s / 132.9 s` và làm lệch pha sang đèn đỏ `14.4 s` tại `Customs`.
  - **Hạn gấp `Holiday Rush 76 s` ở `72 km/h`**: **`0%` khả thi** (tối thiểu `77.8 s` Tuyến 2 / `78.6 s` Tuyến 1 kể cả `0 s` đèn đỏ và trả `$4,500` Express `+1 s`). Cần đầu kéo `90 km/h` (mục 79) hoặc điều chỉnh lại hệ số SLA trong bản sau.

## 6. Kiểm chứng tổng thể (`R7QA_GreenWave2`: **`126 PASS / 0 FAIL`**, `QA_EXIT=0`)
- Đủ `60` tòa nhà (`60` collider cứng), `16` trụ đèn 3 pha (`0` xung đột), `10` sạp chợ `鲜果市场`, `18` người đi bộ/bán hàng, `5` xe nền thông minh, `0` lỗi thiếu glyph SDF (`605` glyphs), `0` tiếng Việt lọt UI trực tiếp.
- Cả 2 tuyến chạy liền mạch không dịch chuyển đến quyết toán ERP (`ErpMathExact`: `$0` sai lệch, Drive 1 C/O 0% Rank S `$82,500`, Drive 2 MFN 12% + thấu chi + sự cố nhiệt Rank B `$22,925`) và lưu lịch sử `ZeroPiiSaved`.
- Đồng bộ D1 xác nhận trực tiếp trên UI (`Synced to Cloud #3`).

## 7. Ảnh đối chiếu trước/sau & Bằng chứng
- Trước (v6): `docs/evidence/after-v6-driving-chase.png`, `after-v6-driving-turn.png`, `after-v6-map-heading-up.png`
- Sau (v8): `docs/evidence/after-v8-driving-chase.png`, `after-v8-driving-turn.png`, `after-v8-market-street.png`, `after-v8-aerial-overview.png`, `after-v8-map-zh.png`, `after-v8-map-en.png`, `after-v8-erp-co0-en.png`, `after-v8-erp-mfn-od-en.png`

## 8. Triển khai Preview & Giới hạn còn lại
- **URL Preview HTTPS chơi thử ngay (Workers Free, tách biệt hoàn toàn khỏi prod v7 & D1 chính)**:
  - Game trực tiếp: `https://porttrip-harbor-town-v8-preview.porttrip-cloud-erp-worker.workers.dev/game/`
  - Cổng ERP (query): `https://porttrip-harbor-town-v8-preview.porttrip-cloud-erp-worker.workers.dev/?lang=en`
  - Health: `https://porttrip-harbor-town-v8-preview.porttrip-cloud-erp-worker.workers.dev/api/health` (`version: "r7-cloud-v8-preview"`, `d1: "isolated-none"`)
  - Production v7 **giữ nguyên an toàn**: `https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/api/health` (`version: "r7-cloud-v7"`, `totalSessions: 8`).
  - Version ID preview: `a70ef9f5-b086-4c58-8ced-46b7e2bd8a5b`.
- **Kết quả SLA cuối (`R7QA_90GW`, `90 km/h`, `offsets=[0,17,0,3]`, `127/129 PASS`)**:
  - `Drive1` (`Seaport A`, C/O 0% + Overtime `+2 s`): **`91.8 s / 95.0 s` — `PASS`** (`PACK:EW=8.9 s`, `CUSTOMS:NS=0.3 s`, `detour=0.0 m`).
  - `Drive2` (`Land Port B`, Free RedCh `+10 s`): **`97.7 s / 95.0 s`** (`PACK:EW=7.0 s`, `CUSTOMS:NS=0.3 s`, `detour=0.0 m`; nếu chọn Overtime `+2 s` tại đúng pha đèn đó sẽ về **`~89.7 s`** ≤ `95.0 s`, nhưng xem kiểm chứng đủ 4 pha ở Mục 9!).
  - `Holiday Rush 76 s`: chưa đạt trên pha ngẫu nhiên (`91.8 s` / `97.7 s`).
  - Toàn bộ **`14/14` ca tường đạt** ở `90 km/h` (`maxPen = 0.000–0.134 m`, `CamClear = True`, `ReverseEscape = True`).
- **Giới hạn đã biết**:
  1. Bản preview WebGL không gắn link tải Win64 ZIP trực tiếp; gói Win64 `90 km/h` độc lập đã được đóng gói & kiểm chứng ở Mục 9 (API `/api/sessions` trên preview vẫn trả mock an toàn không ghi vào D1 chính).
  2. Xe nền `AmbientTruck_*` chưa có collider chặn người chơi để tránh kẹt/đẩy bất ngờ khi xe nền di chuyển kinematic.
  3. Chưa kiểm thử cảm ứng trên thiết bị di động thật.
  4. Hạn `Holiday Rush 76 s` chỉ khả thi một phần khi xanh toàn tuyến và giảm thời gian dừng/lùi bãi.
  5. Máy thử cục bộ bị chính sách WDAC chặn chạy `Tools/PortTripTests/bin/.../PortTripTests.dll` (đã xác minh toàn bộ assertion tương đương bên trong Unity `MuaVangR7QA.exe`).
- **Đề xuất ưu tiên tiếp theo**: (1) Xác nhận chơi thử thực tế trên link preview rồi mới phát hành đè production v7 kèm gói Win64 zip; (2) Thêm bãi đỗ đi xuyên (pull-through) tại `Bank`/`Packing`/`Customs` để bớt `~9 s` lùi ra (giúp cả `Holiday Rush 76 s`); (3) Thêm vạch sang đường/đèn đi bộ tại phố chợ và tích hợp đầu kéo mục 79.

## 9. Bàn giao Win64 `90 km/h` Preview & Kiểm chứng đồng hồ thật Route B / Holiday Rush `76 s`

### 9.1 Gói Win64 Preview `90 km/h` độc lập (giữ nguyên dữ liệu & bản cũ)
- **Tệp ZIP**: `Releases/MuaVang-PortTrip-HarborTown-v8-90kmh-Preview-Win64.zip`
- **Kích thước**: `33,090,759` byte (`31.56 MiB`)
- **SHA-256**: `7af2fb2f15c5fae56a544f19bfc32b1ebaaf784f06f3d98b5fdf28e75754a084`
- **Bản cũ được giữ nguyên**: `Builds/PortTrip/Cloud_Win64_72kmh_a3b1da7/` (cùng toàn bộ `R7QA_*` và `PortTrip-Cloud-ERP`).
- **Kiểm tra giải nén → chạy → đóng sạch (`Releases/ExtractTest_v8_90kmh`)**:
  - Đầy đủ `MuaVang.exe`, `MuaVang_Data/`, `MonoBleedingEdge/`, `UnityPlayer.dll`, `UnityCrashHandler64.exe`, `KENNEY-CC0-LICENSE.txt`, `NOTO-CJK-LICENSE.txt`, `OFL.txt`, `README-PORTTRIP-R7-ZH-EN.txt`, `porttrip_reefer_crane_hub.obj/.mtl`.
  - Khởi chạy thật: `RUNNING=True`, `RESPONDING=True`, `TITLE=MuaVang`, `HWND=11798900`, `WS_MB=240.8`.
  - Đóng sạch qua `CloseMainWindow()`: `CLEAN_CLOSE=TRUE`, `EXIT=0`, `CLOSE_MSG=True`.
  - Log `smoke_player.log` (`297` dòng): **`0`** lỗi `Error`/`Exception`/`Missing`/`Shader`/`Failed`/`Assert`.
- **Trạng thái môi trường trực tuyến (đối chiếu ngày 2026-12-29)**:
  - Preview v8 (Workers Free, không gắn D1 chính): `https://porttrip-harbor-town-v8-preview.porttrip-cloud-erp-worker.workers.dev/game/` (`HTTP 200`, `no-store`, `X-PortTrip-Build: r7-cloud-v8-preview`, `/api/health`: `version="r7-cloud-v8-preview"`, `d1="isolated-none"`).
  - Production v7 (**giữ nguyên không đụng**): `https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev/api/health` (`version="r7-cloud-v7"`, `db="connected"`, `totalSessions=8`).

### 9.2 Kiểm chứng thực tế `R7QA_Rush` (`-qa-mode rush`, **`82 PASS / 1 FAIL`**, `RUSH_QA_EXIT=1`)
Chạy trực tiếp trên Unity player `MuaVangR7QA.exe` (`vmax = 25.0 m/s / 90.0 km/h`, chu kỳ đèn `17.6 s`: `G=6.5 s`, `Y=1.4 s`, `AR=0.9 s`, preset `FtaZeroTariff`, `BtnFileCO` + `BtnEvOpt2` Overtime `+2.0 s`, `$5,500`, chấp hành 100% đèn đỏ, `detour = 0.0 m`, lùi ra đủ 4 bãi, không dịch chuyển):

| Kịch bản | Tuyến | Pha xuất phát | Hạn SLA | `BANK:EW` | `PACK:EW` | `CUSTOMS:NS` | Tổng đèn đỏ | Tổng SLA thật | Kết quả |
|---|---|---:|---:|---:|---:|---:|---:|---:|---|
| `BorderB_FastInspect_p0` | `Land Port B` | `0.0 s` | `95.0 s` | `5.4 s` | `10.8 s` | `0.3 s` | `16.5 s` | **`98.4 s`** | **FAIL (`+3.4 s`)** |
| `Rush76_PortA_p0.0` | `Seaport A` | `0.0 s` | `76.0 s` | `5.4 s` | `10.8 s` | `0.3 s` | `16.4 s` | **`98.6 s`** | FAIL (`+22.6 s`) |
| `Rush76_BorderB_p0.0` | `Land Port B` | `0.0 s` | `76.0 s` | `5.4 s` | `10.8 s` | `0.3 s` | `16.4 s` | **`98.4 s`** | FAIL (`+22.4 s`) |
| `Rush76_PortA_p4.4` | `Seaport A` | `4.4 s` | `76.0 s` | `1.0 s` | `11.0 s` | `0.3 s` | `12.3 s` | **`94.1 s`** | FAIL (`+18.1 s`) |
| `Rush76_BorderB_p4.4` | `Land Port B` | `4.4 s` | `76.0 s` | `1.0 s` | `11.0 s` | `0.3 s` | `12.3 s` | **`94.0 s`** | FAIL (`+18.0 s`) |
| `Rush76_PortA_p8.8` | `Seaport A` | `8.8 s` | `76.0 s` | `0.0 s` | `6.9 s` | `0.3 s` | `7.2 s` | **`89.7 s`** | FAIL (`+13.7 s`) |
| `Rush76_BorderB_p8.8` | `Land Port B` | `8.8 s` | `76.0 s` | `0.0 s` | `6.9 s` | `0.3 s` | `7.2 s` | **`89.6 s`** | FAIL (`+13.6 s`) |
| `Rush76_PortA_p13.2` | `Seaport A` | `13.2 s` | `76.0 s` | `9.8 s` | `10.7 s` | `0.3 s` | `20.8 s` | **`103.1 s`** | FAIL (`+27.1 s`) |
| `Rush76_BorderB_p13.2` | `Land Port B` | `13.2 s` | `76.0 s` | `9.8 s` | `10.7 s` | `0.3 s` | `20.8 s` | **`102.9 s`** | FAIL (`+26.9 s`) |

### 9.3 Kết luận trung thực & Giới hạn đo
1. **Route B (`Land Port B`) với Overtime trả phí (`+2 s`, `$5,500`)**: không đạt 100% mọi pha đèn — **`2/4` pha góc tư đạt `<= 95.0 s`** (`p4.4: 94.0 s`, `p8.8: 89.6 s`), **`2/4` pha vượt `95.0 s`** (`p0.0: 98.4 s`, `p13.2: 102.9 s`) do dừng đèn tại `BANK:EW` và `PACK:EW` (`16.5–20.8 s`). (Ghi chú: trong bài đo `BorderB_FastInspect_p0`, giá chào được chỉnh từ `$425,000` về `$420,000` để nằm trong trần `DDP+LC30` của Buyer B là `$424,000`; `CustomsChoice == 1` và `IncidentFeesUsd == $5,500` đều được assert PASS.)
2. **`Holiday Rush 76 s`**: **`PortA: 0/4`**, **`BorderB: 0/4`**. Kể cả khi trừ sạch toàn bộ thời gian chờ đèn đỏ (`totalSla - redWait`), sàn vật lý đo thật trên Unity vẫn là **`81.7–82.5 s`** (**vượt `+5.7–6.5 s` so với `76.0 s`**) vì:
   - `4` lần lùi ra khỏi bãi cụt (`2.1 + 2.1 + 2.1 + 2.6 = 8.9 s`),
   - Thời gian hãm dừng/ổn định trong `4` bãi (`~6–7 s`),
   - `Overtime +2.0 s` bắt buộc tại Hải quan (`RedChannelInspect`).
3. **Phạm vi & giới hạn**: không thay đổi luật chơi, SLA, chu kỳ đèn hay kinh tế; bài đo sử dụng `FtaZeroTariff` (`RouteEvent = None`), chưa bao gồm `PortCongestion` hay kiểm thử cảm ứng di động; máy cục bộ vẫn bị WDAC chặn chạy `Tools/PortTripTests/bin/.../PortTripTests.dll`.
- **Đề xuất ưu tiên tiếp theo**: (1) Xác nhận chơi thử thực tế trên link preview và gói Win64 zip trước khi phát hành đè production v7; (2) Thêm bãi đỗ đi xuyên (pull-through) tại `Bank`/`Packing`/`Customs` để bớt `~9 s` lùi ra (và cân nhắc lại hệ số `Holiday Rush` / phối pha `PACK:EW` nếu muốn đạt `100%` trên Route B); (3) Thêm vạch sang đường/đèn đi bộ tại phố chợ và tích hợp đầu kéo mục 79.
