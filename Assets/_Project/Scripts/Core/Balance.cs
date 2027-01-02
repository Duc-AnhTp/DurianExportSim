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
        // Quy định: bắt buộc tăng RulesetVersion mỗi khi thay đổi logic xử lý kinh tế hoặc format replay
        public const string RulesetVersion = "v2.3.0";
        public const string RuleFormulaId = "core-v2.3.0-4step-q90-unsettled";

        public const double StartCash = 6.0, DebtLimit = 4.0, Interest = 0.01, RepayAbove = 2.0;
        public const double FixedCost = 0.30, FixedCostExpanded = 0.39;
        public const double RoadCost = 0.16, SeaCost = 0.12, FarmTest = 0.04, PackTest = 0.015, PackSalvage = 0.45;
        public const double ColdCost = 2.4, ExpandCost = 1.0;

        // 1 container đạt chuẩn = 18.000 kg; 15% hàng dạt ngoài cont = 2.700 kg/lô (thu hồi OffGradeDump / OffGradeFrozen)
        public const int ExportKgPerContainer = 18000, OffGradeKgPerContainer = 2700;
        public const double OffGradeShare = 0.15, OffGradeDump = 0.04, OffGradeFrozen = 0.115;
        public const double ReferenceFreshness = 90.0;

        public const double PayUpfront = 0.98, PayConsign = 1.03, LowTrustPenalty = 0.07, ConsignDefer = 0.60;
        public const int BaseCapacity = 4, ExpandedCapacity = 6, ColdDelayMonths = 2, ExpandDelayMonths = 1, Months = 12;
        public const double MaxLoad = 1.3;

        // Ngưỡng chấm hạng & cảnh báo (đưa vào Balance và RulesetHash để chống trôi luật âm thầm)
        public const double WinProfitThreshold = 4.0, RankAProfit = 5.0, RankSProfit = 6.0;
        public const int RankSCompliance = 80, ComplianceMin = 20, RedLaneCompliance = 50;
        public const int BuyerTrustConsignPenalty = 60, BuyerTrustForcedConsign = 40;
        public const int FarmerTrustLowThreshold = 75, FreshnessTrustThreshold = 75;
        public const double LiquidityWarnRatio = 0.85;
        public const double ColdRoadLossFactor = 0.8;

        // Xác suất biến cố bẻ kèo (15%/35%) và biến cố thị trường (35% khi không bẻ kèo -> tổng ~44.75%/57.75%)
        public const double FarmerBreachHighTrust = 0.15, FarmerBreachLowTrust = 0.35;
        public const double MarketEventChance = 0.35;

        // Bảng 12 tháng v2.3.0 (giá bán ứng với độ tươi Q=90%, bất biến)
        public static readonly IReadOnlyList<MonthData> Calendar = Array.AsReadOnly(new[]
        {
            new MonthData(1.90, 2.328, 2, .08), new MonthData(2.00, 2.465, 3, .08),
            new MonthData(1.50, 1.872, 2, .10), new MonthData(1.10, 1.415, 2, .12),
            new MonthData(0.90, 1.233, 3, .16), new MonthData(0.85, 1.187, 4, .18),
            new MonthData(0.95, 1.324, 4, .20), new MonthData(1.05, 1.415, 5, .22),
            new MonthData(1.10, 1.506, 2, .12), new MonthData(1.25, 1.689, 3, .12),
            new MonthData(1.75, 2.191, 3, .10), new MonthData(2.10, 2.648, 4, .10),
        });

        // Mã nhận diện bộ luật SHA-256 (12 ký tự hex viết hoa) bao phủ toàn bộ Balance + Thresholds + Calendar + Events
        public static string RulesetHash { get; } = ComputeRulesetHash();

        static string ComputeRulesetHash()
        {
            var c = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            sb.Append(RulesetVersion).Append('|').Append(RuleFormulaId).Append('|')
              .Append(StartCash.ToString("R", c)).Append('|').Append(DebtLimit.ToString("R", c)).Append('|')
              .Append(Interest.ToString("R", c)).Append('|').Append(RepayAbove.ToString("R", c)).Append('|')
              .Append(FixedCost.ToString("R", c)).Append('|').Append(FixedCostExpanded.ToString("R", c)).Append('|')
              .Append(RoadCost.ToString("R", c)).Append('|').Append(SeaCost.ToString("R", c)).Append('|')
              .Append(FarmTest.ToString("R", c)).Append('|').Append(PackTest.ToString("R", c)).Append('|')
              .Append(PackSalvage.ToString("R", c)).Append('|').Append(ColdCost.ToString("R", c)).Append('|')
              .Append(ExpandCost.ToString("R", c)).Append('|')
              .Append(ExportKgPerContainer).Append('|').Append(OffGradeKgPerContainer).Append('|')
              .Append(OffGradeShare.ToString("R", c)).Append('|').Append(OffGradeDump.ToString("R", c)).Append('|')
              .Append(OffGradeFrozen.ToString("R", c)).Append('|').Append(ReferenceFreshness.ToString("R", c)).Append('|')
              .Append(PayUpfront.ToString("R", c)).Append('|').Append(PayConsign.ToString("R", c)).Append('|')
              .Append(LowTrustPenalty.ToString("R", c)).Append('|').Append(ConsignDefer.ToString("R", c)).Append('|')
              .Append(BaseCapacity).Append('|').Append(ExpandedCapacity).Append('|')
              .Append(ColdDelayMonths).Append('|').Append(ExpandDelayMonths).Append('|').Append(Months).Append('|')
              .Append(MaxLoad.ToString("R", c)).Append('|')
              .Append(WinProfitThreshold.ToString("R", c)).Append('|').Append(RankAProfit.ToString("R", c)).Append('|')
              .Append(RankSProfit.ToString("R", c)).Append('|').Append(RankSCompliance).Append('|')
              .Append(ComplianceMin).Append('|').Append(RedLaneCompliance).Append('|')
              .Append(BuyerTrustConsignPenalty).Append('|').Append(BuyerTrustForcedConsign).Append('|')
              .Append(FarmerTrustLowThreshold).Append('|').Append(FreshnessTrustThreshold).Append('|')
              .Append(LiquidityWarnRatio.ToString("R", c)).Append('|')
              .Append(ColdRoadLossFactor.ToString("R", c)).Append('|')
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
