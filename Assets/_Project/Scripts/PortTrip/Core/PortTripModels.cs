using System;

namespace Game.PortTrip.Core
{
    public enum ContractId
    {
        A = 0, // Trả chậm: giá 1015, thu ngày 30 hoặc trễ ngày 60, phí vốn 10/30 ngày
        B = 1  // Nhận ngay: giá 1000, thu ngày 0, phí vốn 0
    }

    public enum PaymentScenario
    {
        OnTimeDay30 = 0, // Hợp đồng A thanh toán đúng hạn ngày 30
        LateDay60 = 1    // Hợp đồng A thanh toán trễ hạn ngày 60
    }

    public enum PaymentMode
    {
        UncertainPlay = 0, // Mặc định: tự chơi, chưa biết trước ngày khách A trả (70% N30 / 30% N60 khi ký)
        DemoDay30 = 1,     // Demo cố định: A trả đúng hạn ngày 30
        DemoDay60 = 2      // Demo cố định: A trả trễ hạn ngày 60
    }

    public enum TripKind
    {
        Standard = 0, // Chuyến thường 90s (giữ nguyên mặc định thuyết trình)
        Rush = 1      // Thử thách tùy chọn Chuyến gấp 45s + quyết định 2 làn kiểm dịch
    }

    public enum QuarantineLane
    {
        None = 0,
        Regular = 1,  // Làn thường: miễn phí 0, chờ mô phỏng +12s
        Priority = 2  // Làn ưu tiên: phí 2 triệu VND (trừ Ngày 0), qua ngay +0s
    }

    public enum CheckpointId
    {
        None = 0,
        Warehouse = 1,   // Kho nhận hàng
        Quarantine = 2,  // Kiểm dịch
        Port = 3         // Cảng giao
    }

    public enum CargoStage
    {
        Empty = 0,
        LoadedDurian = 1,
        QuarantineSealed = 2,
        Delivered = 3
    }

    public static class CargoVisuals
    {
        public static bool FinishOnDeparture(float speed, bool animating) => speed > 0.08f && animating;

        public static (bool crates, bool seal, float doorAngle) Final(CargoStage stage) =>
            (stage != CargoStage.Empty, stage == CargoStage.QuarantineSealed || stage == CargoStage.Delivered, 0f);
    }

    public enum TripPhase
    {
        ContractSelect = 0,
        Driving = 1,
        Paused = 2,
        Completed = 3,
        QuarantineChoice = 4, // Chuyến gấp: đang đọc & chọn làn kiểm dịch (đồng hồ đóng băng)
        Delivering = 5        // Dừng xe ở cảng xem bốc dỡ ngắn trước khi vào Tổng kết (đã chốt điểm 1 lần!)
    }

    public enum LangCode
    {
        ZH = 0, // Default: Simplified Chinese
        VI = 1, // Legacy r5/r6 compatibility only (not exposed in r7)
        EN = 2  // English (r7 default toggle)
    }

    public static class PortTripConstants
    {
        // Đơn vị: triệu VND
        public const int LotCost = 900;
        public const int ContractAPrice = 1015;
        public const int ContractBPrice = 1000;
        public const int CapitalFeePer30Days = 10;
        public const int DrivingLatePenalty = 5;

        // Thời gian chuyến demo (giây)
        public const double DeadlineSeconds = 90.0;
        public const double RushDeadlineSeconds = 45.0;
        public const double RushRegularWaitSeconds = 12.0;
        public const int RushPriorityFee = 2;
        public const double CollisionCooldownSeconds = 1.2;
        public const double CollisionTimePenaltySeconds = 2.0;
        public const int MaxHistoryRecords = 50;

        // Thông tin lịch sử thanh toán CHỈ ĐỂ THAM KHẢO (không quyết định kết quả lần này)
        public const string ContractAHistoryOnTimeRate = "7/10";
        public const string ContractBHistoryOnTimeRate = "10/10";
    }

    [Serializable]
    public struct CashSnapshot
    {
        public int Day;            // 0, 30, hoặc 60
        public int CashIn;         // Tiền thực thu trong mốc này
        public int CashOut;        // Chi phí thực chi (vốn lô + phạt xe ở ngày 0, phí vốn ở ngày thu)
        public int Receivable;     // Khoản phải thu còn treo cuối mốc
        public int AccruedCapFee;  // Phí vốn lũy kế đã phát sinh tới mốc này
        public int CumulativeCash; // Tiền mặt ròng lũy kế (có thể âm khi chờ thu A)

        public CashSnapshot(int day, int cashIn, int cashOut, int receivable, int accruedCapFee, int cumulativeCash)
        {
            Day = day;
            CashIn = cashIn;
            CashOut = cashOut;
            Receivable = receivable;
            AccruedCapFee = accruedCapFee;
            CumulativeCash = cumulativeCash;
        }
    }

    [Serializable]
    public struct ContractOutcome
    {
        public ContractId Contract;
        public PaymentScenario Scenario;      // Chỉ ý nghĩa với A; với B luôn lưu scenario chung của chuyến
        public int PaymentDay;                // A: 30 hoặc 60; B: 0
        public int SalePrice;                 // A: 1015; B: 1000
        public int LotCost;                   // 900
        public int CapitalFeeTotal;           // A30: 10; A60: 20; B: 0
        public int DrivingLatePenalty;        // 0 nếu đúng/sát hạn; 5 nếu quá hạn
        public int ExpressFee;                // 0 (thường / làn thường); 2 (chuyến gấp + làn ưu tiên, trừ Ngày 0)
        public int NetCashAtDelivery;         // Dòng tiền ròng tại giao (Ngày 0)
        public int FinalProfit;               // Lãi cuối sau phí vốn và phạt trễ xe
        public int ReceivableAtDelivery;      // A: 1015; B: 0
        public CashSnapshot Day0;
        public CashSnapshot Day30;
        public CashSnapshot Day60;

        public bool IsDrivingLate => DrivingLatePenalty > 0;
        public int ProfitBeforeDrivingPenalty => SalePrice - LotCost - CapitalFeeTotal - ExpressFee;
    }

    [Serializable]
    public struct TripComparison
    {
        public ContractId ChosenContract;
        public PaymentScenario ActiveScenario;
        public TripKind TripKind;
        public QuarantineLane QuarantineLane;
        public double QuarantineWaitSeconds;
        public int ExpressFee;
        public bool DrivingLate;
        public double ElapsedSeconds;
        public double DeadlineSeconds;
        public int CollisionCount;
        public int WrongStationCount;
        public double CollisionTimeLostSeconds;

        public ContractOutcome A_Day30;
        public ContractOutcome A_Day60;
        public ContractOutcome B_Day0;

        public ContractOutcome ActualOutcome => ChosenContract == ContractId.B
            ? B_Day0
            : (ActiveScenario == PaymentScenario.OnTimeDay30 ? A_Day30 : A_Day60);

        public ContractOutcome AlternativeOutcome => ChosenContract == ContractId.B
            ? (ActiveScenario == PaymentScenario.OnTimeDay30 ? A_Day30 : A_Day60)
            : B_Day0;

        public int Score => ActualOutcome.FinalProfit;
        public bool RankingReversed => ActiveScenario == PaymentScenario.LateDay60;
    }

    [Serializable]
    public sealed class TripSessionRecord
    {
        public string SessionCode = "";
        public string SavedAtIso = "";
        public string Contract = "A";           // "A" | "B"
        public string PaymentScenario = "D30";  // "D30" | "D60"
        public bool DrivingLate;
        public double ElapsedSeconds;
        public double DeadlineSeconds;
        public int CollisionCount;
        public int WrongStationCount;
        public double CollisionTimeLostSeconds;
        public int CashAtDelivery;
        public int ReceivableAtDelivery;
        public int CapitalFee;
        public int DrivingLatePenalty;
        public int ExpressFee;
        public string TripKind = "STD";         // "STD" | "RUSH"
        public string QuarantineLane = "NONE";  // "NONE" | "REG" | "PRI"
        public double QuarantineWaitSeconds;
        public int FinalProfit;
        public int Score;
        public string Lang = "ZH";
    }
}
