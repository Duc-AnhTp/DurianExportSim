using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Game.Core
{
    public sealed class MonthData
    {
        public double Buy { get; }
        public double Sell { get; }
        public double Risk { get; }
        public int BorderDays { get; }

        public MonthData(double buy, double sell, int days, double risk)
        {
            Buy = buy;
            Sell = sell;
            BorderDays = days;
            Risk = risk;
        }
    }

    public static class Balance
    {
        // Quy định: bắt buộc tăng RulesetVersion mỗi khi thay đổi logic xử lý kinh tế
        public const string RulesetVersion = "v2.2.1";

        public const double StartCash = 6, DebtLimit = 4, Interest = 0.01, RepayAbove = 2;
        public const double FixedCost = 0.30, FixedCostExpanded = 0.48;
        public const double RoadCost = 0.16, SeaCost = 0.12, FarmTest = 0.04, PackTest = 0.015, PackSalvage = 0.45;
        public const double ColdCost = 1.6, ExpandCost = 1.8;

        // OffGradeDump (40tr) và OffGradeFrozen (180tr) là doanh thu phần hàng dạt của 1 container đạt chuẩn
        public const double OffGradeShare = 0.15, OffGradeDump = 0.04, OffGradeFrozen = 0.18;

        public const double PayUpfront = 0.98, PayConsign = 1.03, LowTrustPenalty = 0.04, ConsignDefer = 0.60;
        public const int BaseCapacity = 4, ExpandedCapacity = 6, ColdDelayMonths = 2, ExpandDelayMonths = 1, Months = 12;
        public const double MaxLoad = 1.3;

        // ASSUMPTION: Tách rõ xác suất biến cố bẻ kèo (15%/35%) và biến cố thị trường (35% khi không bẻ kèo -> tổng ~44.75%/57.75%)
        public const double FarmerBreachHighTrust = 0.15, FarmerBreachLowTrust = 0.35;
        public const double MarketEventChance = 0.35;

        // ASSUMPTION: chia khoảng giá/rủi ro trong GDD cho từng tháng (chỉ đọc, bất biến)
        public static readonly IReadOnlyList<MonthData> Calendar = Array.AsReadOnly(new[]
        {
            new MonthData(1.90, 2.55, 2, .08), new MonthData(2.00, 2.70, 3, .08),
            new MonthData(1.50, 2.05, 2, .10), new MonthData(1.10, 1.55, 2, .12),
            new MonthData(0.90, 1.35, 3, .16), new MonthData(0.85, 1.30, 4, .18),
            new MonthData(0.95, 1.45, 4, .20), new MonthData(1.05, 1.55, 5, .22),
            new MonthData(1.10, 1.65, 2, .12), new MonthData(1.25, 1.85, 3, .12),
            new MonthData(1.75, 2.40, 3, .10), new MonthData(2.10, 2.90, 4, .10),
        });

        // Mã nhận diện bộ luật SHA-256 (12 ký tự hex = 48-bit) bao phủ toàn bộ thông số Balance + Calendar + Events
        public static string RulesetHash { get; } = ComputeRulesetHash();

        static string ComputeRulesetHash()
        {
            var c = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append(RulesetVersion).Append('|')
              .Append(StartCash.ToString("R", c)).Append('|').Append(DebtLimit.ToString("R", c)).Append('|')
              .Append(Interest.ToString("R", c)).Append('|').Append(RepayAbove.ToString("R", c)).Append('|')
              .Append(FixedCost.ToString("R", c)).Append('|').Append(FixedCostExpanded.ToString("R", c)).Append('|')
              .Append(RoadCost.ToString("R", c)).Append('|').Append(SeaCost.ToString("R", c)).Append('|')
              .Append(FarmTest.ToString("R", c)).Append('|').Append(PackTest.ToString("R", c)).Append('|')
              .Append(PackSalvage.ToString("R", c)).Append('|').Append(ColdCost.ToString("R", c)).Append('|')
              .Append(ExpandCost.ToString("R", c)).Append('|').Append(OffGradeShare.ToString("R", c)).Append('|')
              .Append(OffGradeDump.ToString("R", c)).Append('|').Append(OffGradeFrozen.ToString("R", c)).Append('|')
              .Append(PayUpfront.ToString("R", c)).Append('|').Append(PayConsign.ToString("R", c)).Append('|')
              .Append(LowTrustPenalty.ToString("R", c)).Append('|').Append(ConsignDefer.ToString("R", c)).Append('|')
              .Append(BaseCapacity).Append('|').Append(ExpandedCapacity).Append('|')
              .Append(ColdDelayMonths).Append('|').Append(ExpandDelayMonths).Append('|').Append(Months).Append('|')
              .Append(MaxLoad.ToString("R", c)).Append('|')
              .Append(FarmerBreachHighTrust.ToString("R", c)).Append('|')
              .Append(FarmerBreachLowTrust.ToString("R", c)).Append('|')
              .Append(MarketEventChance.ToString("R", c));

            for (int i = 0; i < Calendar.Count; i++)
            {
                var m = Calendar[i];
                sb.Append(';').Append(m.Buy.ToString("R", c)).Append(',').Append(m.Sell.ToString("R", c))
                  .Append(',').Append(m.BorderDays).Append(',').Append(m.Risk.ToString("R", c));
            }

            for (int i = 0; i < Events.All.Count; i++)
            {
                var e = Events.All[i];
                sb.Append(';').Append(e.Key).Append(',').Append(e.FirstMonth).Append(',').Append(e.LastMonth)
                  .Append(',').Append(e.BuyMult.ToString("R", c)).Append(',').Append(e.SellMult.ToString("R", c))
                  .Append(',').Append(e.RoadCostMult.ToString("R", c)).Append(',').Append(e.SeaCostMult.ToString("R", c))
                  .Append(',').Append(e.RiskAdd.ToString("R", c)).Append(',').Append(e.ExtraDefer.ToString("R", c))
                  .Append(',').Append(e.ExtraDays).Append(',').Append(e.QualityPenalty);
            }

            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
                var hex = new StringBuilder(12);
                for (int i = 0; i < 6; i++) hex.Append(bytes[i].ToString("X2"));
                return hex.ToString();
            }
        }
    }
}
