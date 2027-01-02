using System;
using System.Collections.Generic;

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

        // Tính động theo tháng để UI và EconomyEngine luôn đồng bộ ở tháng hoàn thành mở rộng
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

    // Báo cáo tháng nội bộ trong quá trình tính toán của EconomyEngine
    public sealed class MonthReport
    {
        public int Month, Accepted, Rejected, Destroyed, OffGrade, DelayDays;
        public double Revenue, Costs, Capex, Interest, Profit;
        public double CashAfter, DebtAfter, ReceivablesAfter, TotalProfitAfter;
        public int QualityAfter, ComplianceAfter;
        public bool ForcedConsignment;
        public string EventKey; // null = không có biến cố
        public readonly List<string> Notes = new List<string>();

        public MonthReportSnapshot ToSnapshot() => new MonthReportSnapshot(this);
    }

    // Bản chụp báo cáo tháng hoàn toàn bất biến phơi bày cho View (P1.1)
    public sealed class MonthReportSnapshot
    {
        public int Month { get; }
        public int Accepted { get; }
        public int Rejected { get; }
        public int Destroyed { get; }
        public int OffGrade { get; }
        public int DelayDays { get; }
        public double Revenue { get; }
        public double Costs { get; }
        public double Capex { get; }
        public double Interest { get; }
        public double Profit { get; }
        public double CashAfter { get; }
        public double DebtAfter { get; }
        public double ReceivablesAfter { get; }
        public double TotalProfitAfter { get; }
        public int QualityAfter { get; }
        public int ComplianceAfter { get; }
        public bool ForcedConsignment { get; }
        public string EventKey { get; }
        public IReadOnlyList<string> Notes { get; }

        public MonthReportSnapshot(MonthReport r)
        {
            Month = r.Month;
            Accepted = r.Accepted;
            Rejected = r.Rejected;
            Destroyed = r.Destroyed;
            OffGrade = r.OffGrade;
            DelayDays = r.DelayDays;
            Revenue = r.Revenue;
            Costs = r.Costs;
            Capex = r.Capex;
            Interest = r.Interest;
            Profit = r.Profit;
            CashAfter = r.CashAfter;
            DebtAfter = r.DebtAfter;
            ReceivablesAfter = r.ReceivablesAfter;
            TotalProfitAfter = r.TotalProfitAfter;
            QualityAfter = r.QualityAfter;
            ComplianceAfter = r.ComplianceAfter;
            ForcedConsignment = r.ForcedConsignment;
            EventKey = r.EventKey;
            Notes = Array.AsReadOnly(r.Notes.ToArray());
        }
    }

    public sealed class CostEstimate
    {
        public double EstimatedOutflow { get; }
        public double AvailableCash { get; }
        public double ProjectedDebt { get; }
        public bool LiquidityWarning { get; }
        public bool OverloadWarning { get; }

        public CostEstimate(double outflow, double available, double projDebt, bool liqWarn, bool loadWarn)
        {
            EstimatedOutflow = outflow;
            AvailableCash = available;
            ProjectedDebt = projDebt;
            LiquidityWarning = liqWarn;
            OverloadWarning = loadWarn;
        }
    }
}
