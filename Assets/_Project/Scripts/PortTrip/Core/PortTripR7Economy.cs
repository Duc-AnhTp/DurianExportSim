using System;

namespace Game.PortTrip.Core
{
    public static class PortTripR7Economy
    {
        public static R7MarketSnapshot CreateMarket(R7DemoPreset preset, int seed)
        {
            var rng = new Random(seed);
            switch (preset)
            {
                case R7DemoPreset.FtaZeroTariff:
                    return new R7MarketSnapshot
                    {
                        Preset = preset,
                        Seed = seed,
                        DemandA = BuyerDemand.Both,
                        DemandB = BuyerDemand.Both,
                        HiddenPayA = PaymentScenario.OnTimeDay30,
                        HiddenPayB = PaymentScenario.OnTimeDay30,
                        MacroEvent = R7MacroEvent.CoScrutinyMfn12,
                        CustomsEvent = R7CustomsEvent.RedChannelInspect,
                        RouteEvent = R7RouteEvent.None // 2-event light showcase
                    };

                case R7DemoPreset.MfnRedChannelStorm:
                    return new R7MarketSnapshot
                    {
                        Preset = preset,
                        Seed = seed,
                        DemandA = BuyerDemand.Both,
                        DemandB = BuyerDemand.Both,
                        HiddenPayA = PaymentScenario.OnTimeDay30,
                        HiddenPayB = PaymentScenario.OnTimeDay30,
                        MacroEvent = R7MacroEvent.FxFreightSurge,
                        CustomsEvent = R7CustomsEvent.RedChannelInspect,
                        RouteEvent = R7RouteEvent.ReeferTempSpike
                    };

                case R7DemoPreset.Net30LateCashCrunch:
                    return new R7MarketSnapshot
                    {
                        Preset = preset,
                        Seed = seed,
                        DemandA = BuyerDemand.Both,
                        DemandB = BuyerDemand.Both,
                        HiddenPayA = PaymentScenario.LateDay60,
                        HiddenPayB = PaymentScenario.LateDay60,
                        MacroEvent = R7MacroEvent.MrlResidueTight,
                        CustomsEvent = R7CustomsEvent.ExtraColdCert,
                        RouteEvent = R7RouteEvent.PortCongestion
                    };

                default:
                {
                    var m = new R7MarketSnapshot
                    {
                        Preset = R7DemoPreset.RandomMarket,
                        Seed = seed,
                        DemandA = (BuyerDemand)rng.Next(0, 3),
                        DemandB = (BuyerDemand)rng.Next(0, 3),
                        HiddenPayA = rng.Next(0, 100) < 65 ? PaymentScenario.OnTimeDay30 : PaymentScenario.LateDay60,
                        HiddenPayB = rng.Next(0, 100) < 65 ? PaymentScenario.OnTimeDay30 : PaymentScenario.LateDay60,
                        MacroEvent = (R7MacroEvent)rng.Next(1, 6),
                        CustomsEvent = rng.Next(0, 2) == 0 ? R7CustomsEvent.RedChannelInspect : R7CustomsEvent.ExtraColdCert,
                        RouteEvent = (R7RouteEvent)(rng.Next(0, 3) == 0 ? 0 : (rng.Next(0, 2) == 0 ? 8 : 9))
                    };
                    return m;
                }
            }
        }

        // Compare at the same precision serialized in R7DecisionTrace.
        public static bool IsDeliveryLate(double seconds, double deadline) => Math.Round(seconds, 3) > deadline;

        public static double GetSlaDeadlineSeconds(R7MarketSnapshot market)
        {
            double mult = market != null && market.MacroEvent == R7MacroEvent.HolidayRush
                ? R7Constants.HolidayRushSlaMultiplier
                : 1.0;
            return R7Constants.BaseSlaSeconds * mult;
        }

        public static int GetProcurementCost(R7Grade grade, R7MarketSnapshot market)
        {
            int baseCost = grade == R7Grade.Premium ? R7Constants.PremiumAgroCost : R7Constants.StandardAgroCost;
            if (market != null && market.MacroEvent == R7MacroEvent.OrchardStorm)
                baseCost += R7Constants.OrchardStormAdd;
            return baseCost;
        }

        /// <summary>
        /// Maximum price a buyer will accept for the given 3-axis combination.
        /// Keeps negotiation intuitive, fair, and clearly responsive to Grade + Incoterms + PayTerm + Macro Event.
        /// </summary>
        public static int GetBuyerCeilingUsd(R7MarketSnapshot market, ContractId buyer, R7Grade grade, R7Incoterm incoterm, R7PayTerm payTerm)
        {
            int c = grade == R7Grade.Premium ? 422000 : 395000;
            // Slight natural buyer differentiation (Buyer A seaport slightly favors DDP/volume, Buyer B land port slightly favors fast turnover)
            if (buyer == ContractId.A) c += 3000;
            else c += 1000;

            if (incoterm == R7Incoterm.CIF) c += 14000;
            else if (incoterm == R7Incoterm.DDP) c += 28000;

            if (payTerm == R7PayTerm.TTSight) c -= 6000; // Seller trades price for fast 10d cash
            else if (payTerm == R7PayTerm.LC30) c += 0;
            else if (payTerm == R7PayTerm.Net30) c += 6000; // Highest headline price, late risk!

            if (market != null && market.MacroEvent == R7MacroEvent.HolidayRush)
                c += R7Constants.HolidayRushCeilingBonus;

            // Clamp smoothly within spec bounds
            if (c < R7Constants.MinOfferUsd) c = R7Constants.MinOfferUsd;
            if (c > R7Constants.MaxOfferUsd + (market != null && market.MacroEvent == R7MacroEvent.HolidayRush ? R7Constants.HolidayRushCeilingBonus : 0))
                c = R7Constants.MaxOfferUsd + (market != null && market.MacroEvent == R7MacroEvent.HolidayRush ? R7Constants.HolidayRushCeilingBonus : 0);
            return c;
        }

        public static R7ContractTerms GetSuggestedOffer(R7MarketSnapshot market, ContractId buyer, R7Grade grade)
        {
            var inc = buyer == ContractId.A ? R7Incoterm.DDP : R7Incoterm.CIF;
            var pay = buyer == ContractId.A ? R7PayTerm.LC30 : R7PayTerm.Net30;
            int ceil = GetBuyerCeilingUsd(market, buyer, grade, inc, pay);
            int price = RoundTo5k(ceil - 5000);
            if (price < R7Constants.MinOfferUsd) price = R7Constants.MinOfferUsd;
            return new R7ContractTerms { Grade = grade, PriceUsd = price, Incoterm = inc, PayTerm = pay };
        }

        public static R7NegotiationResult EvaluateNegotiation(
            R7MarketSnapshot market,
            ContractId buyer,
            R7ContractTerms offer,
            int roundOneBased)
        {
            int ceil = GetBuyerCeilingUsd(market, buyer, offer.Grade, offer.Incoterm, offer.PayTerm);
            var res = new R7NegotiationResult
            {
                CeilingUsd = ceil,
                EffectiveOfferUsd = offer.PriceUsd
            };

            if (!market.Accepts(buyer, offer.Grade))
            {
                res.Outcome = R7NegotiationOutcome.WalkedAway;
                res.ReasonKey = offer.Grade == R7Grade.Standard ? "r7_neg_reject_need_prem" : "r7_neg_reject_need_std";
                return res;
            }

            if (offer.PriceUsd <= ceil)
            {
                res.Outcome = R7NegotiationOutcome.Accepted;
                res.ReasonKey = "r7_neg_accepted";
                return res;
            }

            if (roundOneBased <= 1)
            {
                // Round 1: structured Counter-offer on all 3 axes!
                var counter = offer.Clone();
                counter.PriceUsd = RoundTo5k(ceil);
                if (counter.PriceUsd > ceil) counter.PriceUsd -= 5000;
                if (counter.PriceUsd < R7Constants.MinOfferUsd) counter.PriceUsd = R7Constants.MinOfferUsd;
                if (offer.PriceUsd - ceil >= 20000 && offer.Incoterm == R7Incoterm.FOB)
                    counter.Incoterm = R7Incoterm.CIF;
                if (offer.PayTerm == R7PayTerm.Net30 && offer.PriceUsd - ceil >= 15000)
                    counter.PayTerm = R7PayTerm.LC30;

                res.Outcome = R7NegotiationOutcome.CounterOffer;
                res.CounterOffer = counter;
                res.ReasonKey = "r7_neg_counter";
                return res;
            }

            res.Outcome = R7NegotiationOutcome.WalkedAway;
            res.ReasonKey = "r7_neg_walked";
            return res;
        }

        public static int GetPaymentDays(R7PayTerm term, bool isLateNet30)
        {
            if (term == R7PayTerm.TTSight) return 10;
            if (term == R7PayTerm.LC30) return 30;
            return isLateNet30 ? 60 : 30;
        }

        public static int CalculateInterest(int principal, double ratePer30Days, int days)
        {
            if (principal <= 0 || days <= 0 || ratePer30Days <= 0.0) return 0;
            return (int)Math.Round(principal * ratePer30Days * (days / 30.0), MidpointRounding.AwayFromZero);
        }

        public static R7ErpBreakdown BuildErpBreakdown(
            R7MarketSnapshot market,
            string buyerCode,
            bool usedBroker,
            R7ContractTerms contract,
            bool usedCoFta,
            bool usedMrlLab,
            bool usedDeepFreeze,
            bool usedFxHedge,
            int loanPrincipal,
            int overdraftPrincipal,
            int overdraftCount,
            int incidentFees,
            int qualityPct,
            bool drivingLate,
            double elapsedSeconds,
            double deadlineSeconds,
            bool usedAutoDrive = false)
        {
            int payDays = usedBroker
                ? 10
                : GetPaymentDays(contract.PayTerm, market != null && market.IsLateNet30(buyerCode == "B" ? ContractId.B : ContractId.A));

            int gross = contract.PriceUsd;
            int ttDisc = contract.PayTerm == R7PayTerm.TTSight
                ? (int)Math.Round(gross * R7Constants.TtDiscountRate, MidpointRounding.AwayFromZero)
                : 0;

            int procCost = GetProcurementCost(contract.Grade, market);
            int packCost = R7Constants.PackingCost;
            int coldCost = usedDeepFreeze ? R7Constants.DeepFreezeCost : 0;

            int freight = 0;
            if (contract.Incoterm == R7Incoterm.CIF || contract.Incoterm == R7Incoterm.DDP)
            {
                freight += R7Constants.OceanFreightCost;
                if (market != null && market.MacroEvent == R7MacroEvent.FxFreightSurge && !usedFxHedge)
                    freight += R7Constants.FxSurchargeUnhedged;
            }

            int mrlHedge = (usedMrlLab ? R7Constants.MrlLabCost : 0) + (usedFxHedge ? R7Constants.FxHedgeCost : 0);
            int coFee = usedCoFta ? R7Constants.CoFilingCost : 0;

            int mfnTariff = 0;
            if (contract.Incoterm == R7Incoterm.DDP && !usedCoFta)
                mfnTariff = (int)Math.Round(gross * R7Constants.MfnTariffRate, MidpointRounding.AwayFromZero);

            int slaPen = drivingLate ? R7Constants.SlaLatePenaltyUsd : 0;
            int qClamped = Math.Max(40, Math.Min(100, qualityPct));
            int qualClaim = 0;
            if (qClamped < 85)
            {
                // Proportional claim deduction below 85% quality threshold (e.g. 80% -> 5% deficit -> 3.5% of gross)
                double claimRate = (85 - qClamped) * 0.007;
                qualClaim = (int)Math.Round(gross * claimRate, MidpointRounding.AwayFromZero);
            }

            double loanRate = contract.PayTerm == R7PayTerm.LC30
                ? R7Constants.LcLoanRatePer30d
                : R7Constants.StandardLoanRatePer30d;
            int loanInt = CalculateInterest(loanPrincipal, loanRate, payDays);
            int lcFee = contract.PayTerm == R7PayTerm.LC30 ? R7Constants.LcFeeUsd : 0;
            int odInt = CalculateInterest(overdraftPrincipal, R7Constants.OverdraftRatePer30d, payDays);
            int odFee = overdraftPrincipal > 0 ? R7Constants.OverdraftArrangementFee : 0;

            return new R7ErpBreakdown
            {
                BuyerCode = buyerCode,
                Grade = contract.Grade,
                Incoterm = contract.Incoterm,
                PayTerm = contract.PayTerm,
                PaymentDays = payDays,
                UsedBroker = usedBroker,
                UsedCoFta = usedCoFta,
                UsedMrlLab = usedMrlLab,
                UsedDeepFreeze = usedDeepFreeze,
                UsedFxHedge = usedFxHedge,
                UsedAutoDrive = usedAutoDrive,
                DrivingLate = drivingLate,
                ElapsedSeconds = elapsedSeconds,
                DeadlineSeconds = deadlineSeconds,
                QualityPct = qClamped,
                LoanPrincipal = loanPrincipal,
                OverdraftPrincipal = overdraftPrincipal,
                EmergencyOverdraftCount = overdraftCount,
                GrossSalesRevenue = gross,
                EarlyPaymentDiscount = ttDisc,
                ProcurementCost = procCost,
                PackingCost = packCost,
                ColdChainCost = coldCost,
                FreightCost = freight,
                MrlAndHedgeCost = mrlHedge,
                CoFilingFee = coFee,
                MfnTariffCost = mfnTariff,
                IncidentFees = incidentFees,
                SlaPenalty = slaPen,
                QualityClaimDeduction = qualClaim,
                LoanInterest = loanInt,
                LcFee = lcFee,
                OverdraftInterest = odInt,
                OverdraftFee = odFee
            };
        }

        public static string FormatUsd(int amount)
        {
            if (amount < 0) return "-$" + (-amount).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            return "$" + amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }

        public static int RoundTo5k(int value)
        {
            return (int)(Math.Round(value / 5000.0, MidpointRounding.AwayFromZero) * 5000.0);
        }

        public static string GenerateSessionCode(DateTime utcNow, int rng)
        {
            const string alpha = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            char[] tail = new char[4];
            int v = Math.Abs(rng);
            for (int i = 0; i < 4; i++) { tail[i] = alpha[v % alpha.Length]; v /= alpha.Length; }
            return $"R7-{utcNow:yyyyMMdd}-{new string(tail)}";
        }
    }
}
