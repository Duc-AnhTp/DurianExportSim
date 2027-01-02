# Báo cáo Cân bằng & Đánh giá `noExpand` — `v2.3.0` (`QA/BalanceReport-v2.3.0.md`)

> **Nguồn số liệu hiện tại:** Mô phỏng **Python IEEE-754 mirror độc lập** đối chiếu đặc tả `v2.3.0` (`RulesetHash = 42FC9702BF39`). **KHÔNG thay thế bằng chứng thực thi C# `.NET 8`**. Cần chạy lại qua GitHub Actions workflow `.github/workflows/dotnet-ci.yml` (`Tools/Sim --assert-targets`) khi push/mở CI.

## 1. Kết quả chính (so với mục tiêu `core-balance-spec.md`)

### Tập `0..199` (`480` chiến thuật cố định × `200` seed)
| Chiến thuật | Thắng (`≥4.00 tỷ`) | Phá sản (`B`) | Mất PHC | Hạng `S` | Hạng `A` | Hạng `B` | Hạng `C` | Trung vị lãi |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `BestFixed480` `(3, 1.0, P, 1.0, C, Cold, NoExp)` | `85/200` (`42.50%`) | — | — | — | — | — | — | `+3.429` |
| `Random` | `0/200` (`0.00%`) | `200` | `0` | `0` | `0` | `0` | `0` | `-11.030` |
| `RandomSafe` | `0/200` (`0.00%`) | `4` | `0` | `0` | `0` | `0` | `196` | `-5.644` |
| `Adaptive` | `143/200` (`71.50%`) | `0` | `2` | **`9`** | `111` | `23` | `55` | **`+6.066`** |
| `noCold` | `112/200` (`56.00%`) | `0` | `3` | `9` | `74` | `29` | `85` | `+4.395` |
| `noExpand` | `143/200` (`71.50%`) | `0` | `1` | **`18`** | `97` | `28` | `56` | `+5.380` |

*Số chiến thuật cố định thắng `≥ 50%`: **`0/480`**.*

### Tập `20000..21999` (`2.000` seed mới)
| Chiến thuật | Thắng (`≥4.00 tỷ`) | Phá sản (`B`) | Mất PHC | Hạng `S` | Hạng `A` | Hạng `B` | Hạng `C` | Trung vị lãi |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `Random` | `0/2000` (`0.00%`) | `1994` | `3` | `0` | `0` | `0` | `3` | `-10.801` |
| `RandomSafe` | `0/2000` (`0.00%`) | `50` | `2` | `0` | `0` | `0` | `1948` | `-5.541` |
| `Adaptive` | `1429/2000` (`71.45%`) | `0` | `11` | **`139`** | **`1102`** | `188` | `560` | **`+6.115`** |
| `noCold` | `1106/2000` (`55.30%`) | `0` | `19` | `120` | `735` | `251` | `875` | `+4.406` |
| `noExpand` | `1435/2000` (`71.75%`) | `0` | `10` | **`220`** | `907` | `308` | `555` | `+5.315` |

## 2. Đánh giá chuyên sâu: Vì sao `noExpand` có hạng `S` cao hơn `Adaptive` và nguy cơ áp đảo?

Phân rã điều kiện hạng `S` (`Profit ≥ 6.00` **VÀ** `Compliance ≥ 80`) trên `2.000` seed (`20000..21999`):

| Chỉ số | `Adaptive` (`expTaken=1753`) | `noExpand` | Chênh lệch |
|---|---:|---:|---:|
| Số ván đạt `Profit ≥ 6.00` | **`1012 / 2000` (`50.6%`)** | `721 / 2000` (`36.1%`) | **`+291` cho `Adaptive`** |
| Số ván đạt `PHC ≥ 80` | `142 / 2000` (`7.1%`) | **`235 / 2000` (`11.8%`)** | `-93` cho `Adaptive` |
| Đạt `Profit ≥ 6.00` **nhưng trượt `PHC < 80`** (rơi từ `S` xuống `A`) | **`873`** | `501` | **`+372`** |
| Tổng số container đưa qua kiểm | **`114,528`** | `93,307` | `+21,221` (`+22.7%`) |
| Tổng số lô bị hủy sau đóng (`-12 PHC/lô`) | **`4,564`** | `3,939` | **`+625` lô hủy** |
| Trung vị lợi nhuận | **`+6.115 tỷ`** | `+5.315 tỷ` | **`+0.800 tỷ`** |
| Hạng `S` | `139` (`6.95%`) | **`220` (`11.00%`)** | `-81` |

### Kết luận cân bằng & nguy cơ áp đảo
1. **Không có chiến thuật cố định áp đảo (`≥ 50%`):** `BestFixed480 = 42.50%` (nằm gọn trong mục tiêu `35%–50%`), `0/480` chiến thuật đạt `≥ 50%`.
2. **`noExpand` KHÔNG áp đảo `Adaptive` về lợi nhuận hoặc tỷ lệ thắng:**
   - Tỷ lệ thắng tương đương trong khoảng sai số (`71.75%` vs `71.45%` trên `2000` seed; `71.50%` vs `71.50%` trên `200` seed).
   - `Adaptive` (có mở xưởng) vượt trội rõ về **lợi nhuận** (`+0.800 tỷ` trung vị, `1012` vs `721` ván đạt `≥ 6.00 tỷ`, `1102` vs `907` ván hạng `A`).
3. **Bản chất sư phạm của chênh lệch hạng `S` (`220` vs `139`):**
   - `ExpandPlant` tăng sản lượng `+22.7%` nhưng chiến thuật `Adaptive` vẫn kiểm **sau đóng (`AfterPacking`)** ở các tháng rủi ro `< 16%`, làm phát sinh thêm `+625` lô hủy (`-12 PHC` mỗi lô). Do đó `873` ván lãi cao (`≥ 6.00`) bị kéo xuống hạng `A` vì `PHC < 80`.
   - **Quyết định thiết kế cho `v2.3.0`:** Giữ nguyên luật `v2.3.0` (đây là đánh đổi thực tế *quy mô vs rủi ro tuân thủ PHC*, không phải lỗi toán học). Giảng viên **không** nên hướng dẫn *"mở xưởng luôn tăng hạng S"*; ngược lại nên nhấn mạnh bài học: *muốn đạt hạng S khi mở rộng quy mô phải kiểm soát tỷ lệ lô hủy/PHC*.
   - **Cải tiến tùy chọn hậu `v2.3.0`:** Nếu muốn đánh giá biến thể chiến thuật `Adaptive` mới (chuyển sang kiểm tại vườn khi `PHC` gần `80`), thực hiện ở bản riêng sau khi hoàn tất bằng chứng CI `.NET 8` cho `v2.3.0`.
