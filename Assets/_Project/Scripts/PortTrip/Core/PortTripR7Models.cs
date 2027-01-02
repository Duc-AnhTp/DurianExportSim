using System;
using System.Collections.Generic;

namespace Game.PortTrip.Core
{
    public enum R7HubId
    {
        None = 0,
        HQ = 1,       // International Export HQ
        Bank = 2,     // Cold-Chain & Trade Bank Hub
        AgroA = 3,    // Standard Agro-Zone A ($280,000)
        AgroB = 4,    // Premium Agro-Zone B ($310,000)
        Packing = 5,  // Packing & QC Center ($20,000 + optional $6,000 MRL lab)
        Customs = 6,  // Customs & C/O Clearance Hall ($4,000 C/O FTA)
        SeaportA = 7, // International Seaport A (Buyer A)
        LandPortB = 8 // Cross-Border Land Port B (Buyer B)
    }

    public enum R7Grade
    {
        Standard = 0, // $280,000
        Premium = 1   // $310,000
    }

    public enum R7Incoterm
    {
        FOB = 0,
        CIF = 1,
        DDP = 2
    }

    public enum R7PayTerm
    {
        TTSight = 0, // -3% discount, 10d loan interest
        LC30 = 1,    // $2,200 fee, 1.2%/30d interest, 30d guaranteed
        Net30 = 2    // Highest price, 1.8%/30d interest, 30d or hidden 60d late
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
        CoScrutinyMfn12 = 1,   // Strict C/O checks & 12% MFN tariff enforcement
        MrlResidueTight = 2,   // Tight MRL residue testing (buy $6k lab or risk quality/retest)
        FxFreightSurge = 3,    // USD FX & ocean freight surcharge (+$9k unhedged CIF/DDP)
        OrchardStorm = 4,      // Heavy rain at agro-zones (+$15k procurement)
        HolidayRush = 5        // +$22k buyer price ceiling, -20% SLA time
    }

    public enum R7CustomsEvent
    {
        None = 0,
        RedChannelInspect = 6, // +10s free OR $5,500 overtime (+2s)
        ExtraColdCert = 7      // $4,000 express OR +8s hold
    }

    public enum R7RouteEvent
    {
        None = 0,
        ReeferTempSpike = 8,   // Free if deep-freeze bought; else $7,000 nitrogen OR quality -> 80%
        PortCongestion = 9     // +12s queue OR $6,000 fast-track (+2s)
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
        public R7RouteEvent RouteEvent; // May be None for 2-event light chains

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
        public string BuyerCode = "A"; // "A", "B", or "BROKER"
        public R7Grade Grade;
        public R7Incoterm Incoterm;
        public R7PayTerm PayTerm;
        public int PaymentDays; // 10, 30, or 60
        public bool UsedBroker;
        public bool UsedCoFta;
        public bool UsedMrlLab;
        public bool UsedDeepFreeze;
        public bool UsedFxHedge;
        public bool UsedAutoDrive; // Sticky assist badge — ranked together by NetProfit (Q14)
        public bool DrivingLate;
        public double ElapsedSeconds;
        public double DeadlineSeconds;
        public int QualityPct; // 100 default, may drop below 85 on unmitigated events
        public int LoanPrincipal;
        public int OverdraftPrincipal;
        public int EmergencyOverdraftCount;

        // Exact USD ERP Monthly P&L Lines (all non-negative magnitudes except NetProfit)
        public int GrossSalesRevenue;
        public int EarlyPaymentDiscount;      // T/T Sight 3%
        public int ProcurementCost;           // $280k or $310k + $15k storm
        public int PackingCost;               // $20k mandatory
        public int ColdChainCost;             // $8k deep freeze
        public int FreightCost;               // $12k on CIF/DDP + $9k FX unhedged
        public int MrlAndHedgeCost;           // $6k MRL + $3.5k hedge
        public int CoFilingFee;               // $4k C/O FTA
        public int MfnTariffCost;             // 12% of Gross on DDP if C/O skipped
        public int IncidentFees;              // Red channel / Cold cert / Nitrogen / Congestion / Retest
        public int SlaPenalty;                // $9k once if late
        public int QualityClaimDeduction;     // Proportional claim if quality < 85%
        public int LoanInterest;              // Standard 1.8%/30d or L/C 1.2%/30d
        public int LcFee;                     // $2,200 if L/C 30d
        public int OverdraftInterest;         // 3.5%/30d penalty interest
        public int OverdraftFee;              // $2,000 arrangement fee if overdraft used

        // Rollup lines matching exact ERP statement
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
        public bool UsedAutoDrive; // Optional in legacy JSON (defaults false)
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

        // 108-113s measured with the articulated rig, plus room for manual parking. Rush keeps 80%.
        public const double BaseSlaSeconds = 150.0;
        public const double HolidayRushSlaMultiplier = 0.80;

        public const int MinOfferUsd = 380000;
        public const int MaxOfferUsd = 455000;
        public const int MaxHistoryRecords = 50;

        public const int BrokerStandardPrice = 355000;
        public const int BrokerPremiumPrice = 380000;
    }
}
