# Mùa Vàng Xuyên Biên Giới (v2.2.1 – Stability & Verification)

## Thay đổi trong v2.2.1
- **Sửa lỗi biên dịch UI (P0)**: Khắc phục toàn bộ ký tự xuống dòng chưa escape (`\n`) trong `Localization.cs` và `GoldenSeasonView.cs`.
- **Bảo vệ hoàn toàn báo cáo tháng (P1.1)**: Thêm `MonthReportSnapshot` bất biến; `GameSession.Play()` trả snapshot và `GameSession.Reports` trả `ReadOnlyCollection` trên bản sao mảng (không thể ép kiểu về `List<>` hay sửa đối tượng nội bộ).
- **Hoàn thiện `RulesetHash` & bất biến dữ liệu (P1.2)**:
  - Nâng cấp `RulesetHash` lên **SHA-256** (12 ký tự hex) và đưa đầy đủ `FarmerBreachHighTrust`, `FarmerBreachLowTrust` cùng toàn bộ `Balance`, `Calendar`, `Events` vào chuỗi băm.
  - Chuyển `Balance.Calendar`, `Events.All` và toàn bộ thuộc tính `GameEvent` sang bất biến (chỉ đọc).
- **Mở rộng kiểm thử hồi quy (P1.3)**: `AssertReplayMatches` trong `Tools/Sim` và `Tools/Tests` kiểm tra toàn bộ trường của `GameStateSnapshot` và mọi `MonthReportSnapshot` theo từng tháng, bao phủ đủ 8 nhóm (RNG, CashFlow, Bankruptcy, Investment, Events, Revenue, Replay, Immutability).
- **Gia cố `EventSystem` & Font đa nền tảng (P2)**: `EnsureEventSystem()` kiểm tra cả Input Module hiện có (tự đồng bộ với New Input System); `GoldenSeasonView` bổ sung trường `bundledFont` trên Inspector để gắn font `.ttf/.otf` VI–EN–ZH cho bản build WebGL/cross-platform.

## Kiến trúc (phụ thuộc một chiều)
`View (GoldenSeasonView / DebugGameView)` → `GameSession` → `EconomyEngine` → `Models, Balance, Events, Rng`
- `Core/` không tham chiếu `UnityEngine` (`Game.Core.asmdef` có `noEngineReferences: true`).

## Chạy thử trong Unity 2022.3 LTS+
1. Chép thư mục `Assets/` vào project Unity 2D URP (hoặc 2D Built-in).
2. Tạo scene `Gameplay`, thêm 1 GameObject rỗng, gắn script **`GoldenSeasonView`** (tùy chọn kéo thả font hỗ trợ VI–EN–ZH vào trường `Bundled Font` nếu build WebGL).
3. Nhấn **Play** — Canvas uGUI và EventSystem sẽ tự khởi tạo.

## Chạy Unit Test & Mô phỏng cân bằng (.NET 8)
- Unit tests (8 nhóm kiểm thử): `dotnet run --project Tools/Tests`
- Mô phỏng 480 chiến thuật × 200 seed + chiến thuật thích ứng & kiểm chứng replay toàn trạng thái/báo cáo:
  `dotnet run -c Release --project Tools/Sim`
