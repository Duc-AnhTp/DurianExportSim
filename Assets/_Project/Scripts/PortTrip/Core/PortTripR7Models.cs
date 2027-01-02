using System;
using System.Collections.Generic;

namespace Game.PortTrip.Core
{
    public enum R7HubId
    {
        None = 0,
        HQ = 1,       // 出口总部
        Bank = 2,     // 冷链与贸易银行
        AgroA = 3,    // 标准产区，采购价二十八万美元
        AgroB = 4,    // 优质产区，采购价三十一万美元
        Packing = 5,  // 包装质检两万美元，选做农残检测另付六千美元
        Customs = 6,  // 海关大厅，优惠原产地证书四千美元
        SeaportA = 7, // 买方甲所在的国际海港
        LandPortB = 8 // 买方乙所在的陆路口岸
    }

    public enum R7Grade
    {
        Standard = 0, // 二十八万美元
        Premium = 1   // 三十一万美元
    }

    public enum R7Incoterm
    {
        FOB = 0,
        CIF = 1,
        DDP = 2
    }

    public enum R7PayTerm
    {
        TTSight = 0, // 折让百分之三，计息十天
        LC30 = 1,    // 手续费二千二百美元，月息百分之一点二，三十天保证回款
        Net30 = 2    // 报价最高，月息百分之一点八，可能延期至六十天
    }

    public enum R7DemoPreset
    {
        RandomMarket = 0,
        FtaZeroTariff = 1,
        MfnRedChannelStorm = 2,
        Net30LateCashCrunch = 3
    }

    public enum R7MacroEvent
    {
        None = 0,
        CoScrutinyMfn12 = 1,   // 严格查验证书并征收百分之十二的最惠国关税
        MrlResidueTight = 2,   // 加强农残检测，未送检可能被索赔
        FxFreightSurge = 3,    // 未对冲汇率时到岸价和完税交货加收九千美元
        OrchardStorm = 4,      // 暴雨使采购成本增加一万五千美元
        HolidayRush = 5        // 报价上限增加二万二千美元，交付时限缩短两成
    }

    public enum R7CustomsEvent
    {
        None = 0,
        RedChannelInspect = 6, // 免费等待十秒或付五千五百美元加班两秒
        ExtraColdCert = 7      // 加急四千美元或等待八秒
    }

    public enum R7RouteEvent
    {
        None = 0,
        ReeferTempSpike = 8,   // 已深冷则免费，否则可付七千美元充氮以保护品质
        PortCongestion = 9     // 排队十二秒或付六千美元快速通行两秒
    }

    public enum R7Stage
    {
        StartMenu = 0,
        NegotiateHQ = 1,
        DriveToBank = 2,
        DriveToAgro = 3,
        DriveToPacking = 4,
        DriveToCustoms = 5,
        DriveToDest = 6,
        Delivering = 7,
        Summary = 8
    }

    public sealed class R7ContractTerms
    {
        public R7Grade Grade;
        public int PriceUsd;
        public R7Incoterm Incoterm;
        public R7PayTerm PayTerm;

        public R7ContractTerms Clone() => new R7ContractTerms
        {
            Grade = Grade,
            PriceUsd = PriceUsd,
            Incoterm = Incoterm,
            PayTerm = PayTerm
        };
    }

    public enum R7NegotiationOutcome
    {
        Accepted = 0,
        CounterOffer = 1,
        WalkedAway = 2
    }

    public sealed class R7NegotiationResult
    {
        public R7NegotiationOutcome Outcome;
        public R7ContractTerms CounterOffer;
        public int CeilingUsd;
        public int EffectiveOfferUsd;
        public string ReasonKey;
    }

    public sealed class R7MarketSnapshot
    {
        public R7DemoPreset Preset;
        public int Seed;
        public BuyerDemand DemandA;
        public BuyerDemand DemandB;
        public PaymentScenario HiddenPayA;
        public PaymentScenario HiddenPayB;
        public R7MacroEvent MacroEvent;
        public R7CustomsEvent CustomsEvent;
        public R7RouteEvent RouteEvent; // 仅两个事件时可为空

        public bool Accepts(ContractId buyer, R7Grade grade)
        {
            var d = buyer == ContractId.A ? DemandA : DemandB;
            if (d == BuyerDemand.Both) return true;
            return (d == BuyerDemand.StandardOnly && grade == R7Grade.Standard)
                || (d == BuyerDemand.PremiumOnly && grade == R7Grade.Premium);
        }

        public bool BuyerAcceptsAny(ContractId buyer) => true;

        public bool IsLateNet30(ContractId buyer)
        {
            var s = buyer == ContractId.A ? HiddenPayA : HiddenPayB;
            return s == PaymentScenario.LateDay60;
        }

        public R7MarketSnapshot Clone() => new R7MarketSnapshot
        {
            Preset = Preset,
            Seed = Seed,
            DemandA = DemandA,
            DemandB = DemandB,
            HiddenPayA = HiddenPayA,
            HiddenPayB = HiddenPayB,
            MacroEvent = MacroEvent,
            CustomsEvent = CustomsEvent,
            RouteEvent = RouteEvent
        };
    }

    public sealed class R7ErpBreakdown
    {
        public string BuyerCode = "A"; // 买方甲、买方乙或经纪人
        public R7Grade Grade;
        public R7Incoterm Incoterm;
        public R7PayTerm PayTerm;
        public int PaymentDays; // 回款天数为十、三十或六十天
        public bool UsedBroker;
        public bool UsedCoFta;
        public bool UsedMrlLab;
        public bool UsedDeepFreeze;
        public bool UsedFxHedge;
        public bool UsedAutoDrive; // 保留辅助驾驶标记，统一按净利润排名。
        public bool DrivingLate;
        public double ElapsedSeconds;
        public double DeadlineSeconds;
        public int QualityPct; // 初始品质为一百，未处理事件可能使品质低于八十五。
        public int LoanPrincipal;
        public int OverdraftPrincipal;
        public int EmergencyOverdraftCount;

        // 月度美元损益表各项按非负金额记录。
        public int GrossSalesRevenue;
        public int EarlyPaymentDiscount;      // 即期电汇折让百分之三
        public int ProcurementCost;           // 采购成本含暴雨附加费
        public int PackingCost;               // 固定包装费两万美元
        public int ColdChainCost;             // 深冷费八千美元
        public int FreightCost;               // 海运一万二千美元，未对冲时可能加收九千美元
        public int MrlAndHedgeCost;           // 农残检测六千美元，对冲三千五百美元
        public int CoFilingFee;               // 优惠原产地证书四千美元
        public int MfnTariffCost;             // 完税交货未办证时按毛收入的百分之十二计税
        public int IncidentFees;              // 查验、冷链证书、充氮、拥堵等附加费
        public int SlaPenalty;                // 逾期一次性扣九千美元
        public int QualityClaimDeduction;     // 品质低于八十五时按比例索赔
        public int LoanInterest;              // 普通贷款月息百分之一点八，信用证月息百分之一点二
        public int LcFee;                     // 三十天信用证手续费二千二百美元
        public int OverdraftInterest;         // 透支罚息每三十天百分之三点五
        public int OverdraftFee;              // 使用透支时收取二千美元安排费

        // 与损益表对应的汇总金额
        public int ProcurementAndPackingCogs => ProcurementCost + PackingCost;
        public int ColdChainFreightMrlHedge => ColdChainCost + FreightCost + MrlAndHedgeCost;
        public int CustomsTariffAndCoFiling => CoFilingFee + MfnTariffCost;
        public int IncidentSlaAndQualityClaim => IncidentFees + SlaPenalty + QualityClaimDeduction;
        public int BankLoanLcAndOverdraftCost => LoanInterest + LcFee + OverdraftInterest + OverdraftFee;

        public int NetProfit =>
            GrossSalesRevenue
            - EarlyPaymentDiscount
            - ProcurementAndPackingCogs
            - ColdChainFreightMrlHedge
            - CustomsTariffAndCoFiling
            - IncidentSlaAndQualityClaim
            - BankLoanLcAndOverdraftCost;

        public double NetMarginPct => GrossSalesRevenue > 0 ? (NetProfit * 100.0 / GrossSalesRevenue) : 0.0;
        public double RoePct => NetProfit * 100.0 / R7Constants.OwnEquityUsd;
        public string RankGrade =>
            NetProfit >= 75000 ? "S" :
            NetProfit >= 45000 ? "A" :
            NetProfit >= 20000 ? "B" :
            NetProfit >= 0     ? "C" :
            NetProfit >= -30000 ? "D" : "F";
    }

    public sealed class R7SessionRecord
    {
        public string SessionCode = "";
        public string SavedAtIso = "";
        public string Preset = "RandomMarket";
        public string Buyer = "A";
        public string Grade = "Standard";
        public string Incoterm = "DDP";
        public string PayTerm = "LC30";
        public int PaymentDays = 30;
        public bool UsedCoFta;
        public bool UsedAutoDrive; // 旧记录缺少该字段时默认为未使用
        public bool DrivingLate;
        public double ElapsedSeconds;
        public double DeadlineSeconds;
        public int GrossRevenue;
        public int NetProfit;
        public string Rank = "B";
        public string Lang = "ZH";
    }

    public static class R7Constants
    {
        public const int OwnEquityUsd = 180000;
        public const int StandardAgroCost = 280000;
        public const int PremiumAgroCost = 310000;
        public const int PackingCost = 20000;
        public const int MrlLabCost = 6000;
        public const int DeepFreezeCost = 8000;
        public const int FxHedgeCost = 3500;
        public const int CoFilingCost = 4000;
        public const int OceanFreightCost = 12000;
        public const int FxSurchargeUnhedged = 9000;
        public const int OrchardStormAdd = 15000;
        public const int HolidayRushCeilingBonus = 22000;

        public const int RedChannelOvertimeCost = 5500;
        public const int ColdCertExpressCost = 4000;
        public const int NitrogenEmergencyCost = 7000;
        public const int PortFastTrackCost = 6000;
        public const int MrlRetestFineCost = 9000;

        public const double TtDiscountRate = 0.03;
        public const double MfnTariffRate = 0.12;
        public const double StandardLoanRatePer30d = 0.018;
        public const double LcLoanRatePer30d = 0.012;
        public const int LcFeeUsd = 2200;
        public const double OverdraftRatePer30d = 0.035;
        public const int OverdraftArrangementFee = 2000;
        public const int SlaLatePenaltyUsd = 9000;

        // 根据铰接车辆实测的一百零八至一百一十三秒车程预留余量。
        public const double BaseSlaSeconds = 150.0;
        public const double HolidayRushSlaMultiplier = 0.80;

        public const int MinOfferUsd = 380000;
        public const int MaxOfferUsd = 455000;
        public const int MaxHistoryRecords = 50;

        public const int BrokerStandardPrice = 355000;
        public const int BrokerPremiumPrice = 380000;
    }
}
