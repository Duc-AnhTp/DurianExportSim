using System;

namespace Game.Core
{
    public enum TestTiming { AtFarm, AfterPacking }
    public enum Payment { Upfront, Consignment }
    public enum Outcome { Playing, Completed, Bankrupt, LicenseRevoked }

    public sealed class Decision
    {
        public int Containers = 4;
        public float LinkedShare = 0.5f;   // 0..1 (chuẩn hóa bước 10% trong Core)
        public float RoadShare = 0.5f;     // 0..1 (chuẩn hóa bước 10% trong Core)
        public TestTiming Testing = TestTiming.AtFarm;
        public Payment Payment = Payment.Upfront;
        public bool BuyColdStorage, ExpandPlant;

        public Decision Clone() => (Decision)MemberwiseClone();
    }

    // Trạng thái nội bộ do Core sở hữu (tiền tính bằng tỷ VNĐ)
    public sealed class GameState
    {
        public int Month = 1;
        public double Cash = Balance.StartCash, Debt, Receivables, Profit;
        public int Compliance = 80, FarmerTrust = 75, BuyerTrust = 75;
        public int Quality = 85, Load;
        public int ExpandReadyMonth;       // 0 = chưa đầu tư
        public int ColdStorageReadyMonth;  // 0 = chưa đầu tư
        public Outcome Outcome = Outcome.Playing;

        public int Capacity => ExpandReadyMonth > 0 && Month >= ExpandReadyMonth
            ? Balance.ExpandedCapacity
            : Balance.BaseCapacity;

        public bool IsColdStorageReady => ColdStorageReadyMonth > 0 && Month >= ColdStorageReadyMonth;
        public bool CanInvestColdStorage => ColdStorageReadyMonth == 0 && Month + Balance.ColdDelayMonths <= Balance.Months;
        public bool CanInvestExpandPlant => ExpandReadyMonth == 0 && Month + Balance.ExpandDelayMonths <= Balance.Months;
        public int MaxContainers => (int)(Capacity * Balance.MaxLoad);

        public GameStateSnapshot ToSnapshot() => new GameStateSnapshot(this);
    }

    // Bản chụp bất biến phơi bày cho View (ngăn sửa trạng thái từ ngoài Core)
    public sealed class GameStateSnapshot
    {
        public int Month { get; }
        public double Cash { get; }
        public double Debt { get; }
        public double Receivables { get; }
        public double Profit { get; }
        public int Compliance { get; }
        public int FarmerTrust { get; }
        public int BuyerTrust { get; }
        public int Quality { get; }
        public int Load { get; }
        public int Capacity { get; }
        public int MaxContainers { get; }
        public int ExpandReadyMonth { get; }
        public int ColdStorageReadyMonth { get; }
        public bool IsColdStorageReady { get; }
        public bool CanInvestColdStorage { get; }
        public bool CanInvestExpandPlant { get; }
        public Outcome Outcome { get; }

        public GameStateSnapshot(GameState s)
        {
            Month = s.Month;
            Cash = s.Cash;
            Debt = s.Debt;
            Receivables = s.Receivables;
            Profit = s.Profit;
            Compliance = s.Compliance;
            FarmerTrust = s.FarmerTrust;
            BuyerTrust = s.BuyerTrust;
            Quality = s.Quality;
            Load = s.Load;
            Capacity = s.Capacity;
            MaxContainers = s.MaxContainers;
            ExpandReadyMonth = s.ExpandReadyMonth;
            ColdStorageReadyMonth = s.ColdStorageReadyMonth;
            IsColdStorageReady = s.IsColdStorageReady;
            CanInvestColdStorage = s.CanInvestColdStorage;
            CanInvestExpandPlant = s.CanInvestExpandPlant;
            Outcome = s.Outcome;
        }
    }

    // Chi tiết trung gian của tháng nội bộ trong EconomyEngine (không đổi RNG/công thức)
    public sealed class MonthBreakdown
    {
        public double GoodsCost, TestCost, TransportCost, FixedCost;
        public double BaseBuyPrice, BaseSellPrice, EventBuyMult, EventSellMult, LinkedFactor, BuyPrice, SellPrice, PayModifier;
        public double CadmiumRisk, YellowORisk, EffectiveRisk, BreachChance;
        public double RoadShareUsed, LinkedShareUsed;
        public int ContainersOrdered;
        public double UnitRoadFreight, UnitSeaFreight, RoadDelayDays, SeaDelayDays, RoadLoss, SeaLoss;
        public double OffGradeUnitRevenue, SalvageRate;
        public int Capacity;
        public bool WasRedLane, WasOverload, ColdStorageActive, TestingAtFarm, PaymentConsignment;
        public int ComplianceBefore, QualityBefore, FarmerTrustBefore, FarmerTrustAfter, BuyerTrustBefore, BuyerTrustAfter, LoadAfter, ComplianceDelta;

        public MonthBreakdownSnapshot ToSnapshot() => new MonthBreakdownSnapshot(this);
    }

    // Bản chụp bất biến chi tiết phép tính tháng phơi bày cho View (UI không tự tính lại kinh tế)
    public sealed class MonthBreakdownSnapshot
    {
        public double GoodsCost { get; }
        public double TestCost { get; }
        public double TransportCost { get; }
        public double FixedCost { get; }
        public double BaseBuyPrice { get; }
        public double BaseSellPrice { get; }
        public double EventBuyMult { get; }
        public double EventSellMult { get; }
        public double LinkedFactor { get; }
        public double BuyPrice { get; }
        public double SellPrice { get; }
        public double PayModifier { get; }
        public double CadmiumRisk { get; }
        public double YellowORisk { get; }
        public double EffectiveRisk { get; }
        public double BreachChance { get; }
        public double RoadShareUsed { get; }
        public double LinkedShareUsed { get; }
        public int ContainersOrdered { get; }
        public double UnitRoadFreight { get; }
        public double UnitSeaFreight { get; }
        public double RoadDelayDays { get; }
        public double SeaDelayDays { get; }
        public double RoadLoss { get; }
        public double SeaLoss { get; }
        public double OffGradeUnitRevenue { get; }
        public double SalvageRate { get; }
        public int Capacity { get; }
        public bool WasRedLane { get; }
        public bool WasOverload { get; }
        public bool ColdStorageActive { get; }
        public bool TestingAtFarm { get; }
        public bool PaymentConsignment { get; }
        public int ComplianceBefore { get; }
        public int QualityBefore { get; }
        public int FarmerTrustBefore { get; }
        public int FarmerTrustAfter { get; }
        public int BuyerTrustBefore { get; }
        public int BuyerTrustAfter { get; }
        public int LoadAfter { get; }
        public int ComplianceDelta { get; }

        public MonthBreakdownSnapshot(MonthBreakdown b)
        {
            GoodsCost = b.GoodsCost;
            TestCost = b.TestCost;
            TransportCost = b.TransportCost;
            FixedCost = b.FixedCost;
            BaseBuyPrice = b.BaseBuyPrice;
            BaseSellPrice = b.BaseSellPrice;
            EventBuyMult = b.EventBuyMult;
            EventSellMult = b.EventSellMult;
            LinkedFactor = b.LinkedFactor;
            BuyPrice = b.BuyPrice;
            SellPrice = b.SellPrice;
            PayModifier = b.PayModifier;
            CadmiumRisk = b.CadmiumRisk;
            YellowORisk = b.YellowORisk;
            EffectiveRisk = b.EffectiveRisk;
            BreachChance = b.BreachChance;
            RoadShareUsed = b.RoadShareUsed;
            LinkedShareUsed = b.LinkedShareUsed;
            ContainersOrdered = b.ContainersOrdered;
            UnitRoadFreight = b.UnitRoadFreight;
            UnitSeaFreight = b.UnitSeaFreight;
            RoadDelayDays = b.RoadDelayDays;
            SeaDelayDays = b.SeaDelayDays;
            RoadLoss = b.RoadLoss;
            SeaLoss = b.SeaLoss;
            OffGradeUnitRevenue = b.OffGradeUnitRevenue;
            SalvageRate = b.SalvageRate;
            Capacity = b.Capacity;
            WasRedLane = b.WasRedLane;
            WasOverload = b.WasOverload;
            ColdStorageActive = b.ColdStorageActive;
            TestingAtFarm = b.TestingAtFarm;
            PaymentConsignment = b.PaymentConsignment;
            ComplianceBefore = b.ComplianceBefore;
            QualityBefore = b.QualityBefore;
            FarmerTrustBefore = b.FarmerTrustBefore;
            FarmerTrustAfter = b.FarmerTrustAfter;
            BuyerTrustBefore = b.BuyerTrustBefore;
            BuyerTrustAfter = b.BuyerTrustAfter;
            LoadAfter = b.LoadAfter;
            ComplianceDelta = b.ComplianceDelta;
        }
    }

    // Báo cáo tháng nội bộ trong quá trình tính toán của EconomyEngine (đã bỏ trường Notes rỗng theo ponytail audit #19)
    public sealed class MonthReport
    {
        public int Month, Accepted, Rejected, Destroyed, OffGrade, OffGradeKg, DelayDays;
        public double DelayDaysExact;
        public double OpeningCash, PriorReceivablesCollected, NewDebt, PeakDebt;
        public double ExportSales, SalvageRecovery, OffGradeRevenue;
        public double Revenue, Costs, Capex, Interest, Profit;
        public double CollectedThisMonth, Repaid;
        public double CashAfter, DebtAfter, ReceivablesAfter, TotalProfitAfter;
        public int QualityAfter, ComplianceAfter;
        public bool ForcedConsignment, Unsettled;
        public string EventKey; // null = không có biến cố
        public MonthBreakdown Breakdown = new MonthBreakdown();

        public MonthReportSnapshot ToSnapshot() => new MonthReportSnapshot(this);
    }

    // Bản chụp báo cáo tháng hoàn toàn bất biến phơi bày cho View
    public sealed class MonthReportSnapshot
    {
        public int Month { get; }
        public int Accepted { get; }
        public int Rejected { get; }
        public int Destroyed { get; }
        public int OffGrade { get; }
        public int OffGradeKg { get; }
        public int DelayDays { get; }
        public double DelayDaysExact { get; }
        public double OpeningCash { get; }
        public double PriorReceivablesCollected { get; }
        public double NewDebt { get; }
        public double PeakDebt { get; }
        public double ExportSales { get; }
        public double SalvageRecovery { get; }
        public double OffGradeRevenue { get; }
        public double Revenue { get; }
        public double Costs { get; }
        public double Capex { get; }
        public double Interest { get; }
        public double Profit { get; }
        public double CollectedThisMonth { get; }
        public double Repaid { get; }
        public double CashAfter { get; }
        public double DebtAfter { get; }
        public double ReceivablesAfter { get; }
        public double TotalProfitAfter { get; }
        public int QualityAfter { get; }
        public int ComplianceAfter { get; }
        public bool ForcedConsignment { get; }
        public bool Unsettled { get; }
        public string EventKey { get; }
        public MonthBreakdownSnapshot Breakdown { get; }

        public MonthReportSnapshot(MonthReport r)
        {
            Month = r.Month;
            Accepted = r.Accepted;
            Rejected = r.Rejected;
            Destroyed = r.Destroyed;
            OffGrade = r.OffGrade;
            OffGradeKg = r.OffGradeKg;
            DelayDays = r.DelayDays;
            DelayDaysExact = r.DelayDaysExact;
            OpeningCash = r.OpeningCash;
            PriorReceivablesCollected = r.PriorReceivablesCollected;
            NewDebt = r.NewDebt;
            PeakDebt = r.PeakDebt;
            ExportSales = r.ExportSales;
            SalvageRecovery = r.SalvageRecovery;
            OffGradeRevenue = r.OffGradeRevenue;
            Revenue = r.Revenue;
            Costs = r.Costs;
            Capex = r.Capex;
            Interest = r.Interest;
            Profit = r.Profit;
            CollectedThisMonth = r.CollectedThisMonth;
            Repaid = r.Repaid;
            CashAfter = r.CashAfter;
            DebtAfter = r.DebtAfter;
            ReceivablesAfter = r.ReceivablesAfter;
            TotalProfitAfter = r.TotalProfitAfter;
            QualityAfter = r.QualityAfter;
            ComplianceAfter = r.ComplianceAfter;
            ForcedConsignment = r.ForcedConsignment;
            Unsettled = r.Unsettled;
            EventKey = r.EventKey;
            Breakdown = (r.Breakdown ?? new MonthBreakdown()).ToSnapshot();
        }
    }

    public sealed class CostEstimate
    {
        public double EstimatedOutflow { get; }
        public double AvailableCash { get; }
        public double ProjectedDebt { get; }
        public double StressOutflow { get; }
        public double StressPeakDebt { get; }
        public double EstimatedRisk { get; }
        public int ProjectedQuality { get; }
        public int PlannedLoadPercent { get; }
        public int BreakEvenLots { get; }
        public bool LiquidityWarning { get; }
        public bool StressLiquidityWarning { get; }
        public bool OverloadWarning { get; }

        public CostEstimate(
            double outflow,
            double available,
            double projDebt,
            double stressOutflow,
            double stressPeakDebt,
            double estRisk,
            int projQuality,
            int plannedLoadPct,
            int breakEvenLots,
            bool liqWarn,
            bool stressLiqWarn,
            bool loadWarn)
        {
            EstimatedOutflow = outflow;
            AvailableCash = available;
            ProjectedDebt = projDebt;
            StressOutflow = stressOutflow;
            StressPeakDebt = stressPeakDebt;
            EstimatedRisk = estRisk;
            ProjectedQuality = projQuality;
            PlannedLoadPercent = plannedLoadPct;
            BreakEvenLots = breakEvenLots;
            LiquidityWarning = liqWarn;
            StressLiquidityWarning = stressLiqWarn;
            OverloadWarning = loadWarn;
        }
    }
}
