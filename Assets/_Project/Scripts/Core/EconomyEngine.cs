using System;
using System.Collections.Generic;

namespace Game.Core
{
    public static class EconomyEngine
    {
        const int Slots = 8; // >= số container tối đa

        public static MonthReport Resolve(GameState s, Decision d, DeterministicRandom rng)
        {
            // Rút trước cố định 19 số ngẫu nhiên mỗi tháng (3 cho biến cố + 16 cho 8 slot container)
            double farmerRoll = rng.Next(), eventRoll = rng.Next(), pickRoll = rng.Next();
            var riskRoll = new double[Slots];
            var gradeRoll = new double[Slots]; // giữ chỗ để chuỗi RNG ổn định
            for (int i = 0; i < Slots; i++)
            {
                riskRoll[i] = rng.Next();
                gradeRoll[i] = rng.Next();
            }

            var m = Balance.Calendar[s.Month - 1];
            var r = new MonthReport { Month = s.Month };
            var e = PickEvent(s, farmerRoll, eventRoll, pickRoll);
            r.EventKey = e.Key;

            // 1. Đầu tháng: thu công nợ cũ
            s.Cash += s.Receivables;
            s.Receivables = 0;

            double capex = Invest(s, d);
            r.Capex = capex;

            int capacity = s.Capacity;
            int n = Math.Max(0, Math.Min(d.Containers, s.MaxContainers));
            s.Load = n * 100 / capacity;
            bool overload = s.Load > 100;
            bool redLane = s.Compliance < 50;
            double linked = Clamp01(d.LinkedShare);
            double road = Clamp01(d.RoadShare);
            bool atFarm = d.Testing == TestTiming.AtFarm;

            bool forcedConsign = s.BuyerTrust < 40 && d.Payment == Payment.Upfront;
            r.ForcedConsignment = forcedConsign;
            var pay = s.BuyerTrust < 40 ? Payment.Consignment : d.Payment;
            bool frozen = s.IsColdStorageReady;

            // Độ tươi (v2.2.1)
            // ASSUMPTION: Kiểm tại vườn (+3 ngày) và kho cấp đông (*0.6) áp dụng cho hao hụt đường bộ
            double roadDelay = m.BorderDays + e.ExtraDays + (redLane ? 4 : 0) + (atFarm ? 3 : 0);
            double roadLoss = Math.Max(0, (roadDelay - 3) * 5) * (frozen ? 0.6 : 1);
            double seaLoss = (1 + (redLane ? 4 : 0)) * 3 + 5;
            double quality = 92 - (overload ? 15 : 0) - e.QualityPenalty - (roadLoss * road + seaLoss * (1 - road));
            s.Quality = (int)Math.Round(Math.Max(30, Math.Min(100, quality)));
            r.DelayDays = (int)Math.Round(road * roadDelay);

            double cadmi = Clamp01((m.Risk + e.RiskAdd) * (1.4 - 0.8 * linked));
            double vangO = (1 - linked) * 0.08 + (overload ? 0.06 : 0);
            double risk = 1 - (1 - cadmi) * (1 - vangO); // ASSUMPTION: hai rủi ro độc lập
            double buy = m.Buy * e.BuyMult * (1 + 0.03 * linked - 0.02 * (1 - linked));
            double payMod = pay == Payment.Upfront
                ? Balance.PayUpfront
                : Balance.PayConsign - (s.BuyerTrust < 60 ? Balance.LowTrustPenalty : 0);
            double sell = m.Sell * e.SellMult * payMod * s.Quality / 100.0;
            double transport = road * Balance.RoadCost * e.RoadCostMult + (1 - road) * Balance.SeaCost * e.SeaCostMult;

            double goods = 0, ops = 0, sales = 0, salvage = 0;
            for (int i = 0; i < n; i++)
            {
                ops += atFarm ? Balance.FarmTest : Balance.PackTest;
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

                // Mỗi container đạt chuẩn gồm phần xuất khẩu (sell) và 15% hàng dạt đi kèm thu hồi OffGradeDump/Frozen
                sales += sell;
                salvage += frozen ? Balance.OffGradeFrozen : Balance.OffGradeDump;
            }
            // OffGrade là số container quy đổi làm tròn để hiển thị tham khảo; tiền hàng dạt luôn được tính liên tục trên từng container đạt chuẩn
            r.OffGrade = (int)Math.Round(r.Accepted * Balance.OffGradeShare);

            // 2. Chi trước (chính sách phá sản theo thanh khoản tức thời - ASSUMPTION)
            double interest = s.Debt * Balance.Interest;
            r.Interest = interest;
            r.Costs = goods + ops + (capacity > Balance.BaseCapacity ? Balance.FixedCostExpanded : Balance.FixedCost) + interest;
            s.Cash -= r.Costs + capex;
            if (s.Cash < 0)
            {
                s.Debt -= s.Cash;
                s.Cash = 0;
            }

            r.Revenue = sales + salvage;
            r.Profit = r.Revenue - r.Costs - 0.5 * capex; // khấu hao 50% CAPEX vào lợi nhuận kỳ đầu tư
            s.Profit += r.Profit;

            UpdateScores(s, linked, overload, r.Destroyed);

            if (s.Debt > Balance.DebtLimit)
            {
                s.Outcome = Outcome.Bankrupt;
            }
            else
            {
                // 3. Cuối tháng: thu doanh thu, treo phần ký gửi
                double defer = pay == Payment.Consignment ? Balance.ConsignDefer + e.ExtraDefer : 0;
                double deferred = sales * Math.Min(1, defer);
                s.Cash += r.Revenue - deferred;
                s.Receivables = deferred;

                // 4. Tự động trả nợ phần tiền mặt vượt ngưỡng dự phòng
                double repay = Math.Min(s.Debt, Math.Max(0, s.Cash - Balance.RepayAbove));
                s.Cash -= repay;
                s.Debt -= repay;

                if (s.Compliance < 20) s.Outcome = Outcome.LicenseRevoked;
                else if (s.Month == Balance.Months) s.Outcome = Outcome.Completed;
                else s.Month++;
            }

            r.CashAfter = s.Cash;
            r.DebtAfter = s.Debt;
            r.ReceivablesAfter = s.Receivables;
            r.TotalProfitAfter = s.Profit;
            r.QualityAfter = s.Quality;
            r.ComplianceAfter = s.Compliance;
            return r;
        }

        public static CostEstimate EstimateCosts(GameStateSnapshot s, Decision d)
        {
            var m = Balance.Calendar[Math.Max(0, Math.Min(Balance.Months - 1, s.Month - 1))];
            int n = Math.Max(0, Math.Min(d.Containers, s.MaxContainers));
            double linked = Clamp01(ReplayCodec.Snap(d.LinkedShare));
            double road = Clamp01(ReplayCodec.Snap(d.RoadShare));
            bool atFarm = d.Testing == TestTiming.AtFarm;

            double buy = m.Buy * (1 + 0.03 * linked - 0.02 * (1 - linked));
            double transport = road * Balance.RoadCost + (1 - road) * Balance.SeaCost;
            double test = atFarm ? Balance.FarmTest : Balance.PackTest;
            double fixedCost = s.Capacity > Balance.BaseCapacity ? Balance.FixedCostExpanded : Balance.FixedCost;
            double interest = s.Debt * Balance.Interest;

            double capex = 0;
            if (d.ExpandPlant && s.CanInvestExpandPlant) capex += Balance.ExpandCost;
            if (d.BuyColdStorage && s.CanInvestColdStorage) capex += Balance.ColdCost;

            double outflow = n * (buy + transport + test) + fixedCost + interest + capex;
            double available = s.Cash + s.Receivables;
            double shortfall = Math.Max(0, outflow - available);
            double projDebt = s.Debt + shortfall;

            return new CostEstimate(outflow, available, projDebt, projDebt > Balance.DebtLimit * 0.85, n > s.Capacity);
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
            double breachChance = s.FarmerTrust < 75 ? Balance.FarmerBreachLowTrust : Balance.FarmerBreachHighTrust;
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

        static void UpdateScores(GameState s, double linked, bool overload, int destroyed)
        {
            int delta = -12 * destroyed - (overload ? 3 : 0);
            if (delta == 0) delta = 1; // ASSUMPTION: tháng sạch hồi 1 điểm tuân thủ
            s.Compliance = Clamp100(s.Compliance + delta);
            s.FarmerTrust = Clamp100(s.FarmerTrust + (linked >= 0.5 ? 3 : -4));
            s.BuyerTrust = Clamp100(s.BuyerTrust + (s.Quality >= 75 ? 3 : -6));
        }

        static double Clamp01(double v) => Math.Max(0, Math.Min(1, v));
        static int Clamp100(int v) => Math.Max(0, Math.Min(100, v));
    }
}
