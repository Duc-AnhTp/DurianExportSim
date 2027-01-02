# Báo cáo kiểm thử PortTrip · Đầu kéo lạnh 20ft và Auto Drive

**Nhánh:** `Duc-AnhTp/PortTrip-AutoDrive`  
**Unity:** `2022.3.62f2` (`StandaloneWindows64` Mono2x + `WebGL`)  
**Ngày báo cáo:** `29/12/2026`  
**Commit hoàn chỉnh cuối:** `7166fbb`  
**Tài liệu nghiệm thu:** `PortTrip-79-AutoDrive-e1639.md` (18 quyết định Q1–Q18)

---

## 1. Tóm tắt kết quả

| Hạng mục | Kết quả | Ghi chú |
|---|---|---|
| Kiểm thử đơn vị C# (Mono `csc.exe` + `mono.exe`) | **1600/1600 R7/AutoDrive PASS** | 4 lỗi legacy r5 có sẵn từ trước (`Collision2.AfterCooldown`, `CollisionCount2`, `CollisionTimeLost4s`, `ElapsedIncludesTimeLoss`) |
| Kiểm thử thực tế 3D Unity QA (`7166fbb`, `-cloud-offline`) | **94/94 PASS (`failed=0`)** | 10/10 chặng chạy liên tục bằng AutoDrive thật, **0 va chạm (`hits=0`)**, **0 dịch chuyển tức thời**, **0 lỗi console**, **0 ảnh sai màn hình** |
| Cô lập dữ liệu Cloud trong QA | **PASS (`Cloud.QaIsolatedOffline`)** | Mặc định offline trong `PORT_TRIP_R7_QA` + cờ `-cloud-offline` + tách file queue |
| Font & ngôn ngữ ZH/EN | **PASS (`missing=0`, `0` tiếng Việt)** | `PortTripR7-SDF.asset`: 605 glyphs, atlas `2048x2048` |
| SQLite D1 schema & migration cục bộ | **PASS** | `used_auto_drive DEFAULT 0`, bảng xếp hạng xếp theo `net_profit DESC` |
| Kiểm tra cú pháp JS Portal | **PASS (`node --check`)** | `cloud/public/app.js`, `cloud/public/i18n.js` exit `0` |
| Bản xem thử HTTPS WebGL độc lập | **LIVE (Cloudflare Workers Free)** | `https://porttrip-autodrive-preview.porttrip-cloud-erp-worker.workers.dev/game/` (không D1 thật, build từ `5911b76`) |
| Đóng gói Win64 thử nghiệm riêng | **PASS (`AutoDrive_Win64`)** | `Builds/PortTrip/AutoDrive_Win64/MuaVangAutoDrive/MuaVangAutoDrive.exe` + `RUN-OFFLINE-TEST.bat` (không ghi đè bản cũ) |
| Đóng gói WebGL thử nghiệm riêng | **PASS (`AutoDrive_WebGL`)** | `Builds/PortTrip/AutoDrive_WebGL` (`35.96 MiB`, `.wasm` chia 2 mảnh `<25 MiB` khi stage) |

---

## 2. Trạng thái 18 quyết định (Q1–Q18)

- **Q1–Q5 (Xe & cảm giác lái):** Đạt. Đầu kéo trắng-xanh nhận diện Mùa Vàng, trần tốc độ đường thẳng `90 km/h (25.0 m/s)`, đề pa nhanh giảm dần (`Acceleration=11.5`, `ThrottlePowerTaper=0.65`), đánh lái phản hồi nhanh ở tốc độ thấp, tự trả lái khi thả, giới hạn góc lái theo tốc độ kết hợp trần bám ngang v8 `0.90g`, giảm tốc trước cua tính tới quãng quét của moóc.
- **Q6–Q10 (Container lạnh 20ft):** Đạt. Moóc xoay quanh khớp kéo (`HitchLocalZ=-1.65`, `TrailerKingpinToCenter=2.40`, `TrailerKingpinToAxle=4.65`, `6.06m x 2.44m`, góc giới hạn `72°`), trợ lực lùi nhẹ `0.82x` + cảnh báo gập khớp (`42°`/`58°`). Camera cao sau đuôi mở góc khi cua, góc bãi khi lùi. Minimap Heading-Up theo hướng cabin (v7 không chồng nhãn). Đỗ tiến hoặc lùi đều được; chỉ mở giao dịch **một lần** khi xe dừng hẳn và **thùng moóc** nằm trong ô (`IsTrailerInBay` — kiểm chứng `Bay.CabOnlyNeverTriggers` PASS). Thùng trống mở cửa nhìn thấy bên trong, hoạt cảnh xếp kiện, đóng cửa & gắn niêm phong xanh/vàng trên cửa sau và nóc vẫn rõ khi xe chạy (`after-autodrive-sealed-driving.png`). Bỏ qua hoạt cảnh giữ nguyên hàng và chi phí (`Cargo.SkipPreservesStateAndCost` PASS).
- **Q11–Q14 (Tự lái theo chặng):** Đạt. Bật/tắt bằng nút và phím `G`, theo tuyến Dijkstra, tuân đèn tín hiệu (chung `PortTripSignalController` với xe NPC), tự đỗ vào ô, người chơi quyết định toàn bộ giao dịch, phí hỗ trợ `$0`, tính đủ thời gian chạy & đợi đèn, xếp chung theo lãi ròng và giữ nhãn dính `[自动]` / `[Assist]` kể cả khi đổi về lái tay (`Drive1.StickyAssistBadgePreserved` PASS).
- **Q15–Q18 (Thời gian & quyền điều khiển):** Đạt. Mặc định `×1`, `×2` chỉ bật khi AutoDrive đang chạy, `×4` chỉ bật ở chế độ demo (`-demo-x4`). Đèn, xe NPC, đầu kéo và hạn giao hàng dùng chung thời gian mô phỏng (`×1`/`×2`/`×4` cùng chạm `25.0 m/s = 90.0 km/h`). Người chơi nhấn ga/phanh/lái lập tức trả quyền về `×1`, giữ nguyên vận tốc (`AD.TakeoverPreservesVelocity` PASS). Hộp thoại trạm tiếp theo dừng đồng hồ và chờ bấm **Đi tiếp** (`after-autodrive-next-stop-en.png`), chặng mới luôn về `×1`. Đường bị chặn tự tìm đường thay thế bằng Dijkstra loại cạnh chặn (`AD.LiveGraphReroutesBlockedBridge` PASS); không còn đường thì dừng và hỏi người chơi. Không dịch chuyển tức thời, không tự chọn giao dịch, không bỏ qua trạm bắt buộc.

---

## 3. Các lỗi gốc nghiêm trọng đã phát hiện & sửa

1. **Va chạm nội bộ giữa cabin và moóc (`f528115`):** `BoxCollider` đầu kéo kéo dài về sau tới `z=-2.30`, trong khi `BoxCollider` của `ReeferTrailer20ft` (đối tượng tách rời) tiến tới `z=-1.02` (chồng `1.28m`) mà thiếu `Physics.IgnoreCollision`. Unity PhysX liên tục đẩy đầu kéo về phía trước ở `defaultMaxDepenetrationVelocity = 10.0 m/s` (nhảy `-20.0m / 2.0s` ngay cả khi đèn đỏ/phanh cứng!). Đã thêm `Physics.IgnoreCollision(col, _trailerCol, true)` — giữ nguyên toàn bộ va chạm môi trường bên ngoài.
2. **Đồ trang trí chặn lối vào bãi (`9ba80e6`):** `AgroA_Shed` (decor, `z=-48`) và `AgroB_GH_0` (`z=-48`) chắn ngay lối vào phía nam của `AgroA`/`AgroB`. Đã dời sang bên vườn cây, nới rộng cổng `AgroA/B_Gate` (`z=-24.5/-45.5`), đẩy `Cust_Office` lùi `2.5m` (`z=80.5`), nới rộng cột mái giao lộ `Cust_Col*` và `Pack_Col*` (`±11.2m`, giữ nguyên collider đặc).
3. **Vượt quá cổng cảng A / cửa khẩu B ở tốc độ cao (`e654270`, `7166fbb`):** `SeaportA` và `LandPortB` có `IsOffRoadBay=false` nên AutoDrive lao qua cổng ở `22.2 m/s` rồi mới phanh, vòng lại quẹt `PortA_ArchS` / `BorderB_PN`. Đã tách quy tắc giảm tốc: ô lề đường (`off-road bay`) giữ mức `4.5 / 7.5 / 11.0 m/s` để moóc thẳng trục (`psi ≈ 3–6°`, qua cầu không quẹt `ParE`), còn cổng đích trên đường áp dụng `sqrt(dist * decel)` để dừng chính giữa vạch (`SeaportA psi=0.2°`, `LandPortB psi=0.5°`, `0` va chạm).
4. **Cô lập QA khỏi D1 thật (`e654270`):** Đã thêm `OfflineOnlyOverride`, mặc định offline khi `PORT_TRIP_R7_QA`, `CustomQueuePathOverride` và cờ dòng lệnh `-cloud-offline`. Đồng thời thêm `CaptureIf` kiểm tra đúng màn hình trước khi lưu ảnh bằng chứng.

---

## 4. Kết quả kiểm chứng SLA thực tế & đối chiếu nhịp đèn (`90 km/h`, `0.90g`)

### 4.1 Chạy thật 3D Unity QA (`7166fbb`, nhịp đèn `a3b1da7`: chu kỳ `17.6s`, offset `[0, 14, 2, 14]`)

Đo trực tiếp `signToErpSLA` từ lúc ký hợp đồng đến khi mở bảng ERP (tách biệt hoàn toàn thời gian thiết lập test `setupLeak`):

| Chặng | Seaport A (`×1`) `sim / wall / red / psi` | Land Port B (`×2`) `sim / wall / red / psi` | Va chạm |
|---|---|---|---|
| → Bank | `16.6s / 17.2s / 6.0s / 14.2°` | `16.6s / 8.3s / 6.2s / 14.1°` | **0 / 0** |
| → AgroA | `20.9s / 20.9s / 0.0s / -3.2°` | `21.1s / 10.5s / 0.0s / -3.1°` | **0 / 0** |
| → Packing | `21.4s / 21.4s / 0.0s / 5.6°` | `21.5s / 10.8s / 0.0s / 5.9°` | **0 / 0** |
| → Customs | `21.7s / 21.7s / 6.4s / -4.7°` | `21.8s / 10.9s / 6.6s / -5.1°` | **0 / 0** |
| → Port A / Border B | `25.0s / 25.0s / 0.0s / 0.2°` | `22.2s / 11.1s / 0.0s / 0.5°` | **0 / 0** |
| **Tổng `signToErpSLA`** | **`107.9s`** (`setupLeak=0.03s`, `+2s` tăng ca kênh đỏ) | **`113.2s`** (`setupLeak=0.02s`, `+10s` biến cố nhiệt độ thùng lạnh) | **0 / 0** |
| **Đạt hạn chuẩn `95s`** | **KHÔNG** (`+12.9s`) | **KHÔNG** (`+18.2s`; nếu trừ `10s` biến cố ≈ `103.2s`) | — |
| **Đạt hạn Rush `76s`** | **KHÔNG** (`+31.9s`) | **KHÔNG** (`+37.2s`) | — |

### 4.2 Đối chiếu mô phỏng nhịp đèn `a3b1da7` vs `6cc81e3` (không dùng mock D1)

| Tuyến | `a3b1da7` `[0,14,2,14]` | `6cc81e3` `[0,17,0,3]` | Chênh lệch | `95s` / `76s` |
|---|---|---|---|---|
| **Seaport A** | `112.7s` (`red=13.5s`) | `105.9s` (`red=6.6s`) | **`-6.8s`** | Không / Không |
| **Land Port B** | `109.1s` (`red=13.5s`) | `102.5s` (`red=6.6s`) | **`-6.6s`** | Không / Không |

> **Kết luận kỹ thuật về SLA:** Với đoàn xe đầu kéo + moóc lạnh `9.85m` tuân thủ `90 km/h`, bám ngang `0.90g`, giảm tốc cua an toàn, dừng đèn đỏ đầy đủ và lùi thoát ô bãi thật, tổng thời gian thực tế nằm ở `102.5–113.2s`. Không thể đạt `76s` (Rush) và cũng vượt `95s` nếu không thay đổi độ dài tuyến hoặc quy định SLA (nhánh này **không** tự ý nới SLA theo đúng yêu cầu).

### 4.3 Độ dài quãng thoát giao lộ cho đoàn xe `9.85m` (`Y+AR = 2.3s` ở `a3b1da7`/`6cc81e3`)

Quãng đường cần để đuôi moóc thoát hẳn giao lộ: `D_clear = 18.4m + 9.85m = 28.25m`.
- `7.8 m/s` (28 km/h vào cua): `3.62s` (`-1.32s` thiếu)
- `10.0 m/s` (36 km/h): `2.83s` (`-0.53s` thiếu)
- Ngưỡng hòa vốn: **`12.28 m/s` (`44.2 km/h`)**
- `15.0 m/s` (54 km/h): `1.88s` (`+0.42s` dư)
- `25.0 m/s` (90 km/h): `1.13s` (`+1.17s` dư)

---

## 5. Benchmark vật lý (post-v8 `0.90g`, `9ba80e6`)

| Chỉ số | 30 FPS | 50 FPS | 60 FPS |
|---|---|---|---|
| Tăng tốc `0 → 88.2 km/h` | `4.10s / 65.16m` | `4.12s / 65.40m` | `4.12s / 65.26m` |
| Phanh `90 → 0 km/h` | `1.73s / 20.77m` | `1.74s / 20.96m` | `1.73s / 21.00m` |
| Trôi `50 → 1.8 km/h` | `5.07s / 34.54m` | `5.06s / 34.64m` | `5.07s / 34.67m` |

- Giảm dần gia tốc: `0→45 km/h` mất `1.28s` (`9.74 m/s²`), `45→88.2 km/h` mất `2.83s` (`4.24 m/s²`).
- Bán kính quay (sau `0.90g`): `3 m/s = 5.47m`, `12.5 m/s = 17.70m`, `25 m/s = 70.79m`.
- Cua `90°` kèm moóc: `2.20s`, `yaw = 90.3°`, góc gập tối đa `20.5°`.
- Đồng nhất tua thời gian (`×1 / ×2 / ×4`): đều đạt `simTime = 10.00s`, `maxSpeed = 25.00 m/s (90.0 km/h)` trong `10.00s / 5.00s / 2.50s` thời gian thực.

---

## 6. Minh bạch sự cố đồng bộ D1 trong lượt QA cũ (`f528115`)

- Trước khi thêm khóa cô lập offline (`e654270`), lượt QA `f528115` không có cờ `-cloud-api` nên `PortTripR7CloudService` tự rơi về `DefaultCloudOrigin` (`https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev`) và ghi nhầm **2 bản ghi QA** (`sessionCode=R7-20261228-R2TQ`, `PortTrader`, `SeaportA $82,500` lúc `01:57:55` và `LandPortB $22,925`, `used_auto_drive=1`, **không chứa PII**).
- Đúng theo chỉ đạo: **không xóa hay chỉnh sửa** dữ liệu trên D1 chính.
- Từ `e654270` trở đi, bản QA mặc định khóa offline hoàn toàn (`Cloud.QaIsolatedOffline PASS`, ảnh `16` và `20` hiển thị `Offline Queued (1)` / `排队待发 (1)`).

---

## 7. Gói bàn giao & bản xem thử

- **Bản xem thử HTTPS WebGL (Cloudflare Workers Free, độc lập v7/v8, không D1 thật):**  
  `https://porttrip-autodrive-preview.porttrip-cloud-erp-worker.workers.dev/game/`  
  - `/api/health`: `{"ok":true,"version":"porttrip-autodrive-preview","preview":true,"d1":"isolated-none","totalSessions":0}`
  - `/api/sessions` POST: `{"ok":true,"preview":true,"stored":false}`
  - Đã thử trực tiếp trên Chrome headless: tải 0 lỗi, 0 request sang API production, vào game, ký hợp đồng bằng `Enter`, bấm `G`, xe dừng chờ đèn đỏ tại `Bank` với trạng thái `自动开[G]` / `自动: 红灯等待` (`docs/evidence/autodrive/webgl-preview-autodrive-live.png`).
  - *Lưu ý:* Bản preview WebGL được build từ `5911b76` (chưa chứa tinh chỉnh tách tốc độ vào bãi/cổng đích `7166fbb`).
- **Gói Win64 thử nghiệm riêng (`7166fbb`, không ghi đè `Win64_R7` / `Cloud_Win64`):**  
  `Builds/PortTrip/AutoDrive_Win64/MuaVangAutoDrive/MuaVangAutoDrive.exe` (kèm `RUN-OFFLINE-TEST.bat` truyền `-cloud-offline`)
- **Gói WebGL thử nghiệm riêng (`5911b76`, không ghi đè `WebGL_R7` / `Cloud_WebGL`):**  
  `Builds/PortTrip/AutoDrive_WebGL` (`35.96 MiB`)
- **Bản QA 3D (`7166fbb`):**  
  `Builds/PortTrip/AutoDrive_QA/MuaVangAutoDriveQA/MuaVangAutoDriveQA.exe`
- **Bằng chứng ảnh & log:** `docs/evidence/autodrive/` (`r7qa_report.txt` + 16 ảnh PNG đã kiểm duyệt).

---

## 8. Chuỗi commit trên `Duc-AnhTp/PortTrip-AutoDrive`

- `94bd2bd` — Triển khai cốt lõi AutoDrive, moóc lạnh 20ft, camera, minimap, Next-Stop, reroute Dijkstra, schema `used_auto_drive` tương thích ngược
- `0288806` — Xóa cảnh báo collider bóng xe, dời đồi `HillPeak` sau tường bắc, co giãn nút `Auto Drive [G]`
- `8796198` — Tích hợp Harbor-Town v8 `56d5447` (0.90g grip cap, `Wall_N` liền mạch, minimap v7, đẩy camera khỏi vật cản)
- `7db659a` — Hỗ trợ lùi thoát ô bãi và căn hướng vào bãi E-W theo kích thước ô
- `b2d92da` — Đồng bộ nhịp đèn `a3b1da7` (`17.6s`) và vào bãi song song
- `9ba80e6` — Dời `AgroA_Shed` / `AgroB_GH`, mở cổng `AgroA/B`, lùi `Cust_Office` & nới cột mái `Cust_Col*`
- `f528115` — Sửa lỗi gốc `Physics.IgnoreCollision` giữa đầu kéo và moóc 20ft + thêm `CaptureIf`
- `e654270` — Khóa offline mặc định cho QA, tách SLA `signToErpSLA`, giảm tốc mượt khi vào cổng đích
- `5911b76` — Nới cột mái `Pack_Col*` và cấu hình Worker preview `porttrip-autodrive-preview`
- `7166fbb` — Tách tốc độ tiếp cận cho ô lề đường và cổng cảng/cửa khẩu (**94/94 QA PASS, 0 va chạm**)

---

## 9. Hạn chế còn lại & hạng mục chưa kiểm chứng

1. **4 test legacy r5 lỗi sẵn từ trước:** `Collision2.AfterCooldown`, `CollisionCount2`, `CollisionTimeLost4s`, `ElapsedIncludesTimeLoss` trong `Tools/PortTripTests/Program.cs` (không thuộc phạm vi AutoDrive).
2. **`cloud/worker/node_modules` không có sẵn cục bộ:** chưa chạy được `node Tools/Cloud/run_unit_tests.cjs` (thiếu `typescript`); đã bù bằng `node --check` và kiểm thử SQLite D1 bằng Python.
3. **Chi tiết hình ảnh nhỏ:** cột đèn `SigMast` phía nam tại `Bank` nằm gần góc thảm tím `Bank_Pad` (chỉ hiển thị, không cản xe).
4. **Hạng mục chưa kiểm chứng thực địa:** thiết bị cảm ứng/di động thật, macOS, triển khai production Cloudflare thật, chế độ demo `×4` trong bản chơi chính (đang khóa sau cờ `-demo-x4`).
5. **Chênh lệch phiên bản preview WebGL:** URL `porttrip-autodrive-preview` chạy `5911b76` (đã test tải & khởi chạy AutoDrive tại `Bank`); bản Win64 QA và gói Win64 cuối chạy `7166fbb` (`94/94`, `0` va chạm cả 10 chặng).
