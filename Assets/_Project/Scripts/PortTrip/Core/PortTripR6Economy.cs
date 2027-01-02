using System;
using System.Collections.Generic;

namespace Game.PortTrip.Core
{
    public enum DurianGrade
    {
        Standard = 0, // Vườn 1 phía Tây (Đồng bằng): mua 820
        Premium = 1   // Vườn 2 phía Đông (Đồi cao): mua 850
    }

    public enum BuyerDemand
    {
        StandardOnly = 0, // Chỉ nhận hàng tiêu chuẩn
        PremiumOnly = 1,  // Chỉ nhận hàng tuyển
        Both = 2          // Nhận cả hai hạng
    }

    public enum DealTerms
    {
        Base = 0,            // Giữ giá & kỳ hạn gốc
        A_CashNowMinus15 = 1,// Khách A: giảm 15 để thu tiền ngay Ngày 0 (0 phí vốn)
        B_ExpressPlus4 = 2   // Khách B: cam kết giao sớm hơn để nhận +4 (trễ mất +4 & phạt -5 1 lần)
    }

    public sealed class MarketDemandSnapshot
    {
        public BuyerDemand DemandA { get; }
        public BuyerDemand DemandB { get; }
        public PaymentScenario ADeferredScenario { get; } // Rút 1 lần khi tạo thị trường (70% N30 / 30% N60)

        public MarketDemandSnapshot(BuyerDemand demandA, BuyerDemand demandB, PaymentScenario aScenario)
        {
            DemandA = demandA;
            DemandB = demandB;
            ADeferredScenario = aScenario;
        }

        public bool Accepts(ContractId buyer, DurianGrade grade)
        {
            var d = buyer == ContractId.A ? DemandA : DemandB;
            if (d == BuyerDemand.Both) return true;
            return (d == BuyerDemand.StandardOnly && grade == DurianGrade.Standard)
                || (d == BuyerDemand.PremiumOnly && grade == DurianGrade.Premium);
        }

        public bool AnyBuyerAccepts(DurianGrade grade) => Accepts(ContractId.A, grade) || Accepts(ContractId.B, grade);
    }

    public struct R6OfferBreakdown
    {
        public bool Accepted;
        public ContractId Buyer;
        public DurianGrade Grade;
        public DealTerms Terms;
        public int BuyCost;            // Standard: 820, Premium: 850
        public int PackingTransportFee;// Chung mọi lô: 50 (tính đúng 1 lần!)
        public int TotalCost;          // BuyCost + 50
        public int QuotedBasePrice;    // A: 980/1015, B: 970/995
        public int PriceAfterTerms;    // A cash-now: -15; B express on-time: +4 (late: loses +4 -> base)
        public int PaymentDay;         // 0, 30, hoặc 60
        public int CapitalFee;         // 10 mỗi 30 ngày chờ (0 nếu trả ngay Ngày 0)
        public int LatePenalty;        // 5 đúng 1 lần nếu trễ hạn sau khi ký
        public bool DrivingLate;
        public double DeadlineSeconds; // Thường: 45s; B giao sớm: 22s (tính TỪ LÚC KÝ!)
        public int NetCashDay0;
        public int ReceivableDay0;
        public int FinalProfit;
        public CashSnapshot Day0;
        public CashSnapshot Day30;
        public CashSnapshot Day60;
        public string RejectReasonKey; // null nếu được nhận
    }

    public static class PortTripR6Economy
    {
        public const int StandardBuyCost = 820;
        public const int PremiumBuyCost = 850;
        public const int SharedPackingTransportFee = 50; // Phí đóng gói & vận chuyển chung, tính 1 lần

        public const int BuyerAStandardPrice = 980;
        public const int BuyerAPremiumPrice = 1015;
        public const int BuyerBStandardPrice = 970;
        public const int BuyerBPremiumPrice = 995;

        public const int CapitalFeePer30Days = 10;
        public const int LatePenaltyAmount = 5;
        public const int BuyerACashNowDiscount = 15;
        public const int BuyerBExpressBonus = 4;

        // Căn cứ QA lái thật (~19.5 m/s trên 235–245m ≈ 13–16s):
        public const double NormalDeadlineSeconds = 45.0;
        public const double ExpressDeadlineSeconds = 22.0;

        public static int GetBuyCost(DurianGrade grade) => grade == DurianGrade.Premium ? PremiumBuyCost : StandardBuyCost;

        public static int GetBasePrice(ContractId buyer, DurianGrade grade)
        {
            if (buyer == ContractId.A)
                return grade == DurianGrade.Premium ? BuyerAPremiumPrice : BuyerAStandardPrice;
            return grade == DurianGrade.Premium ? BuyerBPremiumPrice : BuyerBStandardPrice;
        }

        public static double GetDeadline(ContractId buyer, DealTerms terms)
        {
            if (buyer == ContractId.B && terms == DealTerms.B_ExpressPlus4)
                return ExpressDeadlineSeconds;
            return NormalDeadlineSeconds;
        }

        public static MarketDemandSnapshot RollMarket(int rollA0to2, int rollB0to2, int rollPay0to99)
        {
            var dA = (BuyerDemand)(((rollA0to2 % 3) + 3) % 3);
            var dB = (BuyerDemand)(((rollB0to2 % 3) + 3) % 3);
            var pay = PortTripCalculator.ResolvePaymentRoll(rollPay0to99);
            return new MarketDemandSnapshot(dA, dB, pay);
        }

        public static string GetRejectReasonKey(MarketDemandSnapshot market, ContractId buyer, DurianGrade grade)
        {
            if (market.Accepts(buyer, grade)) return null;
            return grade == DurianGrade.Standard ? "r6_reject_need_prem" : "r6_reject_need_std";
        }

        public static R6OfferBreakdown EvaluateOffer(
            MarketDemandSnapshot market,
            ContractId buyer,
            DurianGrade grade,
            DealTerms terms,
            bool drivingLate,
            PaymentScenario? forcedAScenario = null)
        {
            var b = new R6OfferBreakdown
            {
                Buyer = buyer,
                Grade = grade,
                Terms = terms,
                BuyCost = GetBuyCost(grade),
                PackingTransportFee = SharedPackingTransportFee,
                TotalCost = GetBuyCost(grade) + SharedPackingTransportFee,
                DeadlineSeconds = GetDeadline(buyer, terms),
                DrivingLate = drivingLate
            };

            if (!market.Accepts(buyer, grade))
            {
                b.Accepted = false;
                b.RejectReasonKey = GetRejectReasonKey(market, buyer, grade);
                return b;
            }

            b.Accepted = true;
            int basePrice = GetBasePrice(buyer, grade);
            b.QuotedBasePrice = basePrice;
            int latePen = drivingLate ? LatePenaltyAmount : 0;
            b.LatePenalty = latePen;

            if (buyer == ContractId.B)
            {
                bool express = (terms == DealTerms.B_ExpressPlus4);
                // B Express: +4 ONLY when delivered on time! If late -> lose +4 AND pay -5 once (never double-stacked!)
                int effectivePrice = (express && !drivingLate) ? (basePrice + BuyerBExpressBonus) : basePrice;
                b.PriceAfterTerms = effectivePrice;
                b.PaymentDay = 0;
                b.CapitalFee = 0;
                b.NetCashDay0 = effectivePrice - b.TotalCost - latePen;
                b.ReceivableDay0 = 0;
                b.FinalProfit = b.NetCashDay0;
                b.Day0 = new CashSnapshot(0, effectivePrice, b.TotalCost + latePen, 0, 0, b.NetCashDay0);
                b.Day30 = new CashSnapshot(30, 0, 0, 0, 0, b.NetCashDay0);
                b.Day60 = new CashSnapshot(60, 0, 0, 0, 0, b.NetCashDay0);
                return b;
            }
            else
            {
                bool cashNow = (terms == DealTerms.A_CashNowMinus15);
                if (cashNow)
                {
                    int effectivePrice = basePrice - BuyerACashNowDiscount;
                    b.PriceAfterTerms = effectivePrice;
                    b.PaymentDay = 0;
                    b.CapitalFee = 0;
                    b.NetCashDay0 = effectivePrice - b.TotalCost - latePen;
                    b.ReceivableDay0 = 0;
                    b.FinalProfit = b.NetCashDay0;
                    b.Day0 = new CashSnapshot(0, effectivePrice, b.TotalCost + latePen, 0, 0, b.NetCashDay0);
                    b.Day30 = new CashSnapshot(30, 0, 0, 0, 0, b.NetCashDay0);
                    b.Day60 = new CashSnapshot(60, 0, 0, 0, 0, b.NetCashDay0);
                    return b;
                }
                else
                {
                    var scen = forcedAScenario ?? market.ADeferredScenario;
                    int payDay = scen == PaymentScenario.LateDay60 ? 60 : 30;
                    int capFee = (payDay / 30) * CapitalFeePer30Days;
                    b.PriceAfterTerms = basePrice;
                    b.PaymentDay = payDay;
                    b.CapitalFee = capFee;
                    b.NetCashDay0 = -b.TotalCost - latePen;
                    b.ReceivableDay0 = basePrice;
                    b.FinalProfit = basePrice - b.TotalCost - capFee - latePen;
                    b.Day0 = new CashSnapshot(0, 0, b.TotalCost + latePen, basePrice, 0, b.NetCashDay0);
                    if (payDay == 30)
                    {
                        b.Day30 = new CashSnapshot(30, basePrice, CapitalFeePer30Days, 0, CapitalFeePer30Days, b.FinalProfit);
                        b.Day60 = new CashSnapshot(60, 0, 0, 0, CapitalFeePer30Days, b.FinalProfit);
                    }
                    else
                    {
                        b.Day30 = new CashSnapshot(30, 0, 0, basePrice, CapitalFeePer30Days, b.NetCashDay0);
                        b.Day60 = new CashSnapshot(60, basePrice, CapitalFeePer30Days, 0, capFee, b.FinalProfit);
                    }
                    return b;
                }
            }
        }
    }
}
