using System;
using System.Collections.Generic;

namespace Game.Core
{
    public static class EconomyEngine
    {
        const int Slots = 8; // >= số container tối đa (7)

        public static MonthReport Resolve(GameState s, Decision d, DeterministicRandom rng)
        {
            // Rút trước cố định 19 số ngẫu nhiên mỗi tháng (3 cho biến cố + 16 cho 8 slot container)
            double farmerRoll = rng.Next(), eventRoll = rng.Next(), pickRoll = rng.Next();
            var riskRoll = new double[Slots];
            var gradeRoll = new double[Slots]; // giữ chỗ để nhịp RNG ổn định
            for (int i = 0; i < Slots; i++)
            {
                riskRoll[i] = rng.Next();
                gradeRoll[i] = rng.Next();
            }

            var m = Balance.Calendar[s.Month - 1];
            var r = new MonthReport { Month = s.Month };
            int complianceBefore = s.Compliance;
            int qualityBefore = s.Quality;
            int farmerTrustBefore = s.FarmerTrust;
            int buyerTrustBefore = s.BuyerTrust;
            double breachChance = s.FarmerTrust < Balance.FarmerTrustLowThreshold ? Balance.FarmerBreachLowTrust : Balance.FarmerBreachHighTrust;
            var e = PickEvent(s, farmerRoll, eventRoll, pickRoll);
            r.EventKey = e.Key;

            // 1. Mở tháng: thu toàn bộ công nợ cũ trước khi tính chi phí và CAPEX
            r.OpeningCash = s.Cash;
            r.PriorReceivablesCollected = s.Receivables;
            double availableCash = s.Cash + s.Receivables;
            s.Cash = availableCash;
            s.Receivables = 0;

            double capex = Invest(s, d);
            r.Capex = capex;

            int capacity = s.Capacity;
            int n = Math.Max(0, Math.Min(d.Containers, s.MaxContainers));
            s.Load = n * 100 / capacity;
            bool overload = s.Load > 100;
            bool redLane = s.Compliance < Balance.RedLaneCompliance;
            double linked = Clamp01(d.LinkedShare);
            double road = Clamp01(d.RoadShare);
            bool atFarm = d.Testing == TestTiming.AtFarm;

            bool forcedConsign = s.BuyerTrust < Balance.BuyerTrustForcedConsign && d.Payment == Payment.Upfront;
            r.ForcedConsignment = forcedConsign;
            var pay = s.BuyerTrust < Balance.BuyerTrustForcedConsign ? Payment.Consignment : d.Payment;
            bool frozen = s.IsColdStorageReady;

            double delayExact, roadDelayDays, seaDelayDays, roadLoss, seaLoss;
            int quality = ComputeQuality(m, e, redLane, atFarm, overload, frozen, road, out delayExact, out roadDelayDays, out seaDelayDays, out roadLoss, out seaLoss);
            s.Quality = quality;
            r.DelayDaysExact = n > 0 ? delayExact : 0.0;
            r.DelayDays = n > 0 ? (int)Math.Round(delayExact, MidpointRounding.ToEven) : 0;

            double cadmiRisk, yellowORisk;
            double risk = ComputeRisk(m, e, linked, overload, out cadmiRisk, out yellowORisk);
            double linkedFactor = 0.98 + 0.04 * linked;
            double buy = BuyPrice(m, e, linked);
            double payMod = PaymentModifier(pay, s.BuyerTrust);
            double sell = m.Sell * e.SellMult * payMod * s.Quality / Balance.ReferenceFreshness;
            double unitRoadFreight = Balance.RoadCost * e.RoadCostMult;
            double unitSeaFreight = Balance.SeaCost * e.SeaCostMult;
            double transport = TransportCost(e, road);
            double unitTest = atFarm ? Balance.FarmTest : Balance.PackTest;
            double unitOffGrade = frozen ? Balance.OffGradeFrozen : Balance.OffGradeDump;

            double goods = 0, ops = 0, testCost = 0, transportCost = 0, sales = 0, salvage = 0, offGradeRev = 0;
            for (int i = 0; i < n; i++)
            {
                ops += unitTest;
                testCost += unitTest;
                bool bad = riskRoll[i] < risk;
                if (bad && atFarm) { r.Rejected++; continue; } // không mua, không mua bù
                goods += buy;
                if (bad)
                {
                    r.Destroyed++;
                    salvage += buy * Balance.PackSalvage;
                    continue;
                }
                r.Accepted++;
                ops += transport;
                transportCost += transport;
                sales += sell;
                offGradeRev += unitOffGrade;
            }
            r.OffGrade = (int)Math.Round(r.Accepted * Balance.OffGradeShare, MidpointRounding.ToEven);
            r.OffGradeKg = r.Accepted * Balance.OffGradeKgPerContainer;

            // 2. Chi trước & kiểm tra phá sản trước khi ghi doanh thu
            double fixedCost = capacity > Balance.BaseCapacity ? Balance.FixedCostExpanded : Balance.FixedCost;
            double interest = s.Debt * Balance.Interest;
            r.Interest = interest;
            r.Costs = goods + ops + fixedCost + interest;
            double totalOutflow = r.Costs + capex;
            double newDebt = Math.Max(0, totalOutflow - availableCash);
            r.NewDebt = newDebt;
            double peakDebt = s.Debt + newDebt;
            r.PeakDebt = peakDebt;
            double cashBeforeSales = Math.Max(0, availableCash - totalOutflow);

            s.Cash = cashBeforeSales;
            s.Debt = peakDebt;

            UpdateScores(s, n, r.Accepted, linked, overload, r.Destroyed);

            if (s.Debt > Balance.DebtLimit)
            {
                // Dừng ở bước chi: chưa bán hàng, không thu hồi, không trả gốc (khớp đặc tả v2.3.0 / final.py)
                r.Unsettled = true;
                r.ExportSales = 0;
                r.SalvageRecovery = 0;
                r.OffGradeRevenue = 0;
                r.Revenue = 0;
                r.Profit = -r.Costs - 0.5 * capex;
                r.CollectedThisMonth = 0;
                r.Repaid = 0;
                s.Profit += r.Profit;
                s.Receivables = 0;
                s.Outcome = Outcome.Bankrupt;
            }
            else
            {
                // 3. Ghi doanh thu & treo công nợ ký gửi (chỉ treo phần xuất khẩu)
                r.ExportSales = sales;
                r.SalvageRecovery = salvage;
                r.OffGradeRevenue = offGradeRev;
                r.Revenue = sales + salvage + offGradeRev;
                r.Profit = r.Revenue - r.Costs - 0.5 * capex; // ghi nhận 50% CAPEX vào lãi tháng đầu tư
                s.Profit += r.Profit;

                double defer = pay == Payment.Consignment ? Balance.ConsignDefer + e.ExtraDefer : 0;
                double deferred = sales * Math.Min(1.0, defer);
                double collected = r.Revenue - deferred;
                r.CollectedThisMonth = collected;
                s.Cash += collected;
                s.Receivables = deferred;

                // 4. Tự động trả gốc phần tiền mặt vượt ngưỡng dự phòng 2 tỷ
                double repay = Math.Min(s.Debt, Math.Max(0, s.Cash - Balance.RepayAbove));
                r.Repaid = repay;
                s.Cash -= repay;
                s.Debt -= repay;

                if (s.Compliance < Balance.ComplianceMin) s.Outcome = Outcome.LicenseRevoked;
                else if (s.Month == Balance.Months) s.Outcome = Outcome.Completed;
                else s.Month++;
            }

            r.CashAfter = s.Cash;
            r.DebtAfter = s.Debt;
            r.ReceivablesAfter = s.Receivables;
            r.TotalProfitAfter = s.Profit;
            r.QualityAfter = s.Quality;
            r.ComplianceAfter = s.Compliance;
            r.Breakdown = new MonthBreakdown
            {
                GoodsCost = goods,
                TestCost = testCost,
                TransportCost = transportCost,
                FixedCost = fixedCost,
                BaseBuyPrice = m.Buy,
                BaseSellPrice = m.Sell,
                EventBuyMult = e.BuyMult,
                EventSellMult = e.SellMult,
                LinkedFactor = linkedFactor,
                BuyPrice = buy,
                SellPrice = sell,
                PayModifier = payMod,
                CadmiumRisk = cadmiRisk,
                YellowORisk = yellowORisk,
                EffectiveRisk = risk,
                BreachChance = breachChance,
                RoadShareUsed = road,
                LinkedShareUsed = linked,
                ContainersOrdered = n,
                UnitRoadFreight = unitRoadFreight,
                UnitSeaFreight = unitSeaFreight,
                RoadDelayDays = roadDelayDays,
                SeaDelayDays = seaDelayDays,
                RoadLoss = roadLoss,
                SeaLoss = seaLoss,
                OffGradeUnitRevenue = unitOffGrade,
                SalvageRate = Balance.PackSalvage,
                Capacity = capacity,
                WasRedLane = redLane,
                WasOverload = overload,
                ColdStorageActive = frozen,
                TestingAtFarm = atFarm,
                PaymentConsignment = pay == Payment.Consignment,
                ComplianceBefore = complianceBefore,
                QualityBefore = qualityBefore,
                FarmerTrustBefore = farmerTrustBefore,
                FarmerTrustAfter = s.FarmerTrust,
                BuyerTrustBefore = buyerTrustBefore,
                BuyerTrustAfter = s.BuyerTrust,
                LoadAfter = s.Load,
                ComplianceDelta = s.Compliance - complianceBefore
            };
            return r;
        }

        public static CostEstimate EstimateCosts(GameStateSnapshot s, Decision d)
        {
            int monthIdx = Math.Max(0, Math.Min(Balance.Months - 1, s.Month - 1));
            var m = Balance.Calendar[monthIdx];
            int n = Math.Max(0, Math.Min(d.Containers, s.MaxContainers));
            int plannedLoadPct = n * 100 / s.Capacity;
            bool overload = n > s.Capacity;
            bool redLane = s.Compliance < Balance.RedLaneCompliance;
            double linked = Clamp01(ReplayCodec.Snap(d.LinkedShare));
            double road = Clamp01(ReplayCodec.Snap(d.RoadShare));
            bool atFarm = d.Testing == TestTiming.AtFarm;
            var pay = s.BuyerTrust < Balance.BuyerTrustForcedConsign ? Payment.Consignment : d.Payment;

            double fixedCost = s.Capacity > Balance.BaseCapacity ? Balance.FixedCostExpanded : Balance.FixedCost;
            double interest = s.Debt * Balance.Interest;
            double test = atFarm ? Balance.FarmTest : Balance.PackTest;

            double capex = 0;
            if (d.ExpandPlant && s.CanInvestExpandPlant) capex += Balance.ExpandCost;
            if (d.BuyColdStorage && s.CanInvestColdStorage) capex += Balance.ColdCost;

            double baseBuy = BuyPrice(m, GameEvent.None, linked);
            double baseTransport = TransportCost(GameEvent.None, road);
            double outflow = n * (baseBuy + baseTransport + test) + fixedCost + interest + capex;
            double available = s.Cash + s.Receivables;
            double projDebt = s.Debt + Math.Max(0, outflow - available);

            // Kịch bản xấu nhất trong các sự kiện hợp lệ đơn lẻ của tháng hiện tại (mỗi tháng tối đa 1 sự kiện)
            double stressOutflow = outflow;
            for (int i = 0; i < Events.All.Count; i++)
            {
                var ev = Events.All[i];
                if (s.Month < ev.FirstMonth || s.Month > ev.LastMonth) continue;
                double evOutflow = n * (BuyPrice(m, ev, linked) + TransportCost(ev, road) + test) + fixedCost + interest + capex;
                if (evOutflow > stressOutflow) stressOutflow = evOutflow;
            }
            double stressPeakDebt = s.Debt + Math.Max(0, stressOutflow - available);

            double estRisk = ComputeRisk(m, GameEvent.None, linked, overload);
            int projQuality = ComputeQuality(m, GameEvent.None, redLane, atFarm, overload, s.IsColdStorageReady, road, out _);

            // Số lô đạt tối thiểu để bù chi phí cố định + lãi vay (trước biến cố)
            double payMod = PaymentModifier(pay, s.BuyerTrust);
            double unitSell = m.Sell * payMod * projQuality / Balance.ReferenceFreshness;
            double unitOffGrade = s.IsColdStorageReady ? Balance.OffGradeFrozen : Balance.OffGradeDump;
            double unitMargin = (1.0 - estRisk) * (unitSell + unitOffGrade - baseBuy - baseTransport)
                                - test
                                - (atFarm ? 0.0 : estRisk * (1.0 - Balance.PackSalvage) * baseBuy);
            int breakEven = unitMargin > 1e-9
                ? (int)Math.Ceiling((fixedCost + interest) / unitMargin)
                : -1;

            return new CostEstimate(
                outflow,
                available,
                projDebt,
                stressOutflow,
                stressPeakDebt,
                estRisk,
                projQuality,
                plannedLoadPct,
                breakEven,
                projDebt > Balance.DebtLimit * Balance.LiquidityWarnRatio,
                stressPeakDebt > Balance.DebtLimit,
                overload);
        }

        static double BuyPrice(MonthData m, GameEvent e, double linked) =>
            m.Buy * e.BuyMult * (0.98 + 0.04 * linked);

        static double TransportCost(GameEvent e, double road) =>
            road * Balance.RoadCost * e.RoadCostMult + (1.0 - road) * Balance.SeaCost * e.SeaCostMult;

        static double PaymentModifier(Payment pay, int buyerTrust) =>
            pay == Payment.Upfront
                ? Balance.PayUpfront
                : Balance.PayConsign - (buyerTrust < Balance.BuyerTrustConsignPenalty ? Balance.LowTrustPenalty : 0.0);

        static double ComputeRisk(MonthData m, GameEvent e, double linked, bool overload) =>
            ComputeRisk(m, e, linked, overload, out _, out _);

        static double ComputeRisk(MonthData m, GameEvent e, double linked, bool overload, out double cadmi, out double vangO)
        {
            cadmi = Clamp01((m.Risk + e.RiskAdd) * (1.4 - 0.8 * linked));
            vangO = (1.0 - linked) * 0.08 + (overload ? 0.06 : 0.0);
            return 1.0 - (1.0 - cadmi) * (1.0 - vangO);
        }

        static int ComputeQuality(MonthData m, GameEvent e, bool redLane, bool atFarm, bool overload, bool frozen, double road, out double delayExact) =>
            ComputeQuality(m, e, redLane, atFarm, overload, frozen, road, out delayExact, out _, out _, out _, out _);

        static int ComputeQuality(MonthData m, GameEvent e, bool redLane, bool atFarm, bool overload, bool frozen, double road, out double delayExact, out double roadDelay, out double seaDelay, out double roadLoss, out double seaLoss)
        {
            roadDelay = m.BorderDays + e.ExtraDays + (redLane ? 4 : 0) + (atFarm ? 3 : 0);
            seaDelay = 1 + (redLane ? 4 : 0) + (atFarm ? 3 : 0);
            delayExact = road * roadDelay + (1.0 - road) * seaDelay;

            roadLoss = Math.Max(0, roadDelay - 3) * 5 * (frozen ? Balance.ColdRoadLossFactor : 1.0);
            seaLoss = 5 + 3 * (1 + (redLane ? 4 : 0)) + 2 * (atFarm ? 3 : 0);
            double raw = 92 - (overload ? 15 : 0) - e.QualityPenalty - (road * roadLoss + (1.0 - road) * seaLoss);
            return (int)Math.Round(Math.Max(30, Math.Min(100, raw)), MidpointRounding.ToEven);
        }

        static double Invest(GameState s, Decision d)
        {
            double capex = 0;
            if (d.ExpandPlant && s.CanInvestExpandPlant)
            {
                s.ExpandReadyMonth = s.Month + Balance.ExpandDelayMonths;
                capex += Balance.ExpandCost;
            }
            if (d.BuyColdStorage && s.CanInvestColdStorage)
            {
                s.ColdStorageReadyMonth = s.Month + Balance.ColdDelayMonths;
                capex += Balance.ColdCost;
            }
            return capex;
        }

        static GameEvent PickEvent(GameState s, double farmerRoll, double chanceRoll, double pickRoll)
        {
            double breachChance = s.FarmerTrust < Balance.FarmerTrustLowThreshold ? Balance.FarmerBreachLowTrust : Balance.FarmerBreachHighTrust;
            if (farmerRoll < breachChance) return Events.GetByKey(Events.FarmerBreachKey);

            if (chanceRoll >= Balance.MarketEventChance) return GameEvent.None;

            var pool = new List<GameEvent>();
            for (int i = 0; i < Events.All.Count; i++)
            {
                var x = Events.All[i];
                if (!string.Equals(x.Key, Events.FarmerBreachKey, StringComparison.Ordinal)
                    && s.Month >= x.FirstMonth && s.Month <= x.LastMonth)
                    pool.Add(x);
            }
            return pool.Count == 0 ? GameEvent.None : pool[(int)(pickRoll * pool.Count)];
        }

        static void UpdateScores(GameState s, int plannedContainers, int acceptedContainers, double linked, bool overload, int destroyed)
        {
            if (plannedContainers > 0)
            {
                int delta = -12 * destroyed - (overload ? 3 : 0);
                if (delta == 0) delta = 1;
                s.Compliance = Clamp100(s.Compliance + delta);
                s.FarmerTrust = Clamp100(s.FarmerTrust + (linked >= 0.5 ? 3 : -4));
            }
            if (acceptedContainers > 0)
            {
                s.BuyerTrust = Clamp100(s.BuyerTrust + (s.Quality >= Balance.FreshnessTrustThreshold ? 3 : -6));
            }
        }

        static double Clamp01(double v) => Math.Max(0, Math.Min(1, v));
        static int Clamp100(int v) => Math.Max(0, Math.Min(100, v));
    }
}
