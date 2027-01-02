# Thiết kế & Kiểm toán Kỹ thuật: PortTrip Harbor Town (Mục 76)

## 1. Xác minh baseline v6 (`8510f81`)
- **Unity Editor**: `2022.3.62f2 (7670c08855a9)` (`ProjectSettings/ProjectVersion.txt`), **Built-in Render Pipeline** (`customRenderPipeline: {fileID: 0}` trên `GraphicsSettings.asset` và `QualitySettings.asset`; package URP có sẵn nhưng chưa kích hoạt), **Input System `1.14.2`** (`activeInputHandler: 1`), **TMP `3.0.9`**.
- **Nhánh làm việc**: `Duc-AnhTp/PortTrip-Harbor-Town` (mốc khôi phục v6: `8510f81`, mốc nâng cấp vật lý + đô thị: `83258fc`).
- **Tài liệu kỹ năng đã đọc**: `craft-game-floors/SKILL.md`, `art-direction.md`, `scene-lighting.md`, `camera-rigs.md`, `game-feel.md`. Không nâng Unity, không dùng API cần Unity 6.3 (`fix-3d-physics-collisions`).
- **Tôn trọng phạm vi & dữ liệu**: Không đổi hợp đồng, D1, P&L, SLA (`95s` / Rush `76s`), không phạt tiền mới (kể cả vượt đèn đỏ), không triển khai 60 tình huống mục 75.

## 2. Chẩn đoán lỗi thật trên v6 (kèm bằng chứng & mức độ)

| Mức độ | Lỗi thật trên v6 | Bằng chứng trong mã / ảnh | Hướng xử lý gốc |
|---|---|---|---|
| **Critical** | Gia tốc/phanh arcade phi thực tế (`accel=24 m/s²`, `brake=30 m/s²`, `coast=9.5 m/s²`) | `PortTripTruckController.cs` + `PortTripR7App.cs:205` — tăng `0→75.6 km/h` mất `0.88s` (`2.45G`), phanh dừng `7.14m/0.70s` (`3.06G`), nhả ga khựng như phanh (`0.97G`). | Tách `PortTripTruckPhysics.cs` (mô hình động học xe đạp): `accel=9.5 m/s²` giảm theo tốc độ, `brake=13.5 m/s²`, `coast=2.4 m/s² + 0.004·v²`. |
| **Critical** | Tốc độ quay cố định `112°/s`, không theo tốc độ / chiều dài cơ sở | Ở `2 m/s`, bán kính cua `1.07m` (gần quay tại chỗ!); ở `21 m/s`, gia tốc ngang `4.18G`. | Công thức Ackermann `ω = (v/L)·tan(δ)` (`L=3.0m`), góc lái tối đa giảm từ `34°` (`R=5.3m @ 10km/h`) về `10.5°` (`R=16.1m @ 79km/h`), tự trả lái. |
| **High** | Số lùi chuyển tức thì, va chạm bị ghi đè ngay frame sau | `fwdVel > 0.5f` đã cho lùi ngay; `rb.drag = 1.4f` xung đột `rb.velocity = desiredVel` và xóa sạch lực bật `n * 1.4f` từ `OnCollisionEnter`. | Thêm ngưỡng dừng `0.25 m/s` + trễ sang số `0.16s`, `drag=0`, cửa sổ nhả xung va chạm `0.06–0.14s`, giữ trượt tiếp tuyến `72%` khi cọ hông. |
| **High** | **60/60 tòa nhà** không có collider | `PortTripR7WorldBuilder.cs`: `Office`, `Townhouse`, `Warehouse`, `SawtoothFactory`, `AgroBarn` đều gọi `Box(..., col: false)`. Chỉ có rào biên, bờ sông và khối chính HQ/Bank/Pack/Customs. | Gắn đúng 1 static `BoxCollider` đơn giản theo footprint thân công trình (0 Rigidbody), thêm collider trụ cầu/vách hầm/cổng/kho cảng. |
| **High** | Ô dừng HQ/Pack/Customs nằm ngay miệng ngã tư | `after-v6-driving-chase.png`: ô xanh HQ nằm chắn ngay miệng giao lộ; `Trigger_*` dùng đúng tâm nút giao nên xe đi ngang/chờ đèn cũng có thể mở modal (`Speed <= 2.8 m/s`, `0.20s`). | Tách 6 bãi đỗ/bốc xếp sát lề đường có bó vỉa hạ (`GetHubBay`), spawn xe ở làn phải (`-21.0, -96.8`), chỉ mở 1 lần mỗi lượt vào bãi khi `v <= 1.25 m/s` trong `0.28s`. |
| **High** | Đô thị rải nhà trên nền cỏ chói, thiếu hạ tầng giao thông | `after-v6-driving-chase.png` & `after-v6-driving-turn.png`: không vỉa hè, không vạch dừng/qua đường, không đèn tín hiệu, không phố chợ, biển `jct_south` bị minimap góc phải che. | Xây vỉa hè liên tục, hạ bó vỉa tại bãi đỗ, vạch dừng + qua đường, 4 nút đèn 3 pha (`16` trụ), phố chợ `鲜果市场` `10` sạp mái bạt, đưa biển về phía trái, thêm camera chống che khuất. |
| **Medium** | Xe nền chạy vòng ngoài tách biệt, thiếu người đi bộ an toàn | `BuildAmbientOuterTraffic` chỉ chạy 2 xe vòng chữ nhật ngoài cùng không tương tác đèn. | `PortTripR7HarborTown`: `5` xe làn phải dừng/đi đúng đèn + giữ khoảng cách (van chống kẹt `18s`) và `18` người đi bộ/người bán an toàn trên vỉa hè. |

## 3. Sơ đồ thị trấn Harbor Town (`500m × 340m`, 1 nguồn tọa độ)

```mermaid
flowchart TD
    subgraph NORTH["Bờ Bắc: Hải quan & Hai Cửa khẩu (z = 55 .. 115)"]
        PORTA["Seaport A (-185, 115)\nHải đăng · Cần cẩu · Tàu hàng · OBJ Hub"]
        NW["NW (-95, 115)"]
        CN["CN (0, 115)"]
        NE["NE (105, 115)"]
        BORDERB["Land Port B (190, 115)\nTháp cổng · Hầm núi · Làn chờ xe"]
        WN["W_N (-95, 55)"]
        CUST["CUSTOMS (0, 55) + Bãi đỗ (23, 65.5)\nĐèn 3 pha · Barrier · Văn phòng"]
        EN["E_N (105, 55)"]
    end

    subgraph RIVER["Kênh sông (z = 11 .. 33, lan can & kè đá có collider)"]
        BR_W["Cầu Tây (-95)"]
        BR_C["Cầu dây văng giữa (0)"]
        BR_E["Cầu Đông (105)"]
    end

    subgraph SOUTH["Bờ Nam: Trung tâm Tài chính, Phố chợ & 2 Vùng Nông sản"]
        AGROA["Agro-Zone A (-180, -35)\nCổng vườn · Bãi (-190.5, -35)"]
        AGROB["Agro-Zone B (175, -35)\nCổng vườn · Bãi (185.5, -35)"]
        PACK["PACK (0, -10) + Bãi (-24.5, -20.5)\nĐèn 3 pha · Sân đóng gói"]
        MKT["Phố chợ 鲜果市场 (x=0, z=-78..-38)\n10 sạp mái bạt · Sọt quả · Người bán · Vỉa hè"]
        BANK["BANK (-95, -100) + Bãi (-95, -111.2)\nĐèn 3 pha · Tháp kính + Kho lạnh"]
        HQ["HQ (0, -100) + Bãi (0, -111.5)\nSpawn làn phải (-21, -96.8) · Tháp kính & Đài phun"]
    end

    PORTA --- NW --- CN --- NE --- BORDERB
    NW --- WN --- BR_W
    CN --- CUST --- BR_C
    NE --- EN --- BR_E
    BR_C --- PACK --- MKT --- HQ
    BANK --- HQ
    AGROA --- BANK
    PACK --- AGROB
```

## 4. Bảng tọa độ bãi dừng tách rời luồng xe (`PortTripR7RoadGraph.GetHubBay`)

| Hub | Nút giao cũ | Bãi dừng mới (x, z) | Kích thước (m) | Cách tim đường |
|---|---|---|---|---|
| `HQ` | `(0, -100)` | `(0, -111.5)` | `16 × 7.5` | `11.5m` (lề Nam) |
| `Bank` | `(-95, -100)` | `(-95, -111.2)` | `18 × 9.0` | `11.2m` (lề Nam) |
| `AgroA` | `(-180, -35)` | `(-190.5, -35)` | `9.0 × 16` | `10.5m` (lề Tây) |
| `AgroB` | `(175, -35)` | `(185.5, -35)` | `9.0 × 16` | `10.5m` (lề Đông) |
| `Packing` | `(0, -10)` | `(-24.5, -20.5)` | `16 × 9.0` | `10.5m` (lề Nam) |
| `Customs` | `(0, 55)` | `(23.0, 65.5)` | `18 × 9.0` | `10.5m` (lề Bắc) |
| `SeaportA` | `(-185, 115)` | `(-185, 115)` | `14 × 12` | Cuối nhánh cảng |
| `LandPortB` | `(190, 115)` | `(190, 115)` | `14 × 12` | Cuối nhánh cửa khẩu |

## 5. Chu kỳ đèn tín hiệu 3 pha (`PortTripSignalController`)
- Pha mỗi nút (`26.4s`): **NS Xanh `10.0s`** → **NS Vàng `2.2s`** → **Đỏ toàn phần `1.0s`** → **EW Xanh `10.0s`** → **EW Vàng `2.2s`** → **Đỏ toàn phần `1.0s`**.
- Độ lệch pha sóng xanh: `HQ=0.0s`, `BANK=4.5s`, `PACK=13.5s`, `CUSTOMS=18.0s`.
- Đã chứng minh bất biến: **0 xung đột xanh/vàng** qua `5.000` bước (`1.000s`).

## 6. Kết quả đo vật lý trước (v6) vs sau (v8)
| Chỉ số | v6 baseline | v8 Harbor Town (`30/50/60 FPS`) |
|---|---|---|
| Tốc độ tối đa | `21.0 m/s` (`75.6 km/h`) | `22.0 m/s` (`79.2 km/h`) |
| Tăng tốc `0 → gần max` | `0.88s` (`9.5m`) | `3.60s / 3.58s / 3.58s` (`47.4 / 46.7 / 46.8m`) |
| Phanh tối đa `max → 0` | `7.14m` (`0.70s`, `3.06G`) | `16.35 / 16.51 / 16.55m` (`1.57 / 1.54 / 1.55s`) |
| Nhả trôi `50 → 1.8 km/h` | `~9.5 m/s²` (gần phanh) | `34.54 / 34.64 / 34.67m` (`5.07 / 5.06 / 5.07s`) |
| Bán kính cua thấp (`3 m/s`) | `~1.07m` (gần xoay tại chỗ) | `5.34m @ 10 km/h` (`0` xoay tại `v=0`) |
| Bán kính cua cao (`max`) | `10.74m` (`4.18G`) | `16.11m @ 79 km/h` (`3.05G`) |
