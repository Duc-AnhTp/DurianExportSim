using System;
using Game.Core;

namespace Game.Sim
{
    public static class Policies
    {
        public static Decision ChooseRandom(GameStateSnapshot s, DeterministicRandom decideRng, bool safe)
        {
            int n = (int)(decideRng.Next() * (s.Capacity + 2));
            int lnk = (int)(decideRng.Next() * 11);
            bool atFarm = decideRng.Next() < 0.5;
            int road = (int)(decideRng.Next() * 11);
            bool upfront = decideRng.Next() < 0.5;
            bool buyCold = decideRng.Next() < 0.5 && s.CanInvestColdStorage;
            bool expand = decideRng.Next() < 0.5 && s.CanInvestExpandPlant;

            var d = new Decision
            {
                Containers = n,
                LinkedShare = lnk / 10f,
                RoadShare = road / 10f,
                Testing = atFarm ? TestTiming.AtFarm : TestTiming.AfterPacking,
                Payment = upfront ? Payment.Upfront : Payment.Consignment,
                BuyColdStorage = buyCold,
                ExpandPlant = expand
            };

            if (safe)
            {
                d.Containers = Math.Min(d.Containers, s.Capacity);
                while (d.Containers > 0 && EconomyEngine.EstimateCosts(s, d).ProjectedDebt > 2.8)
                    d.Containers--;
            }
            return d;
        }

        public static Decision ChooseAdaptiveOld(GameStateSnapshot s)
        {
            var m = Balance.Calendar[s.Month - 1];
            bool atFarm = m.Risk >= 0.16;
            return new Decision
            {
                Containers = m.Buy <= 1.5 ? s.Capacity : Math.Min(s.Capacity, 3),
                LinkedShare = 1f,
                RoadShare = (m.BorderDays >= 4 || atFarm) ? 0f : 1f,
                Testing = atFarm ? TestTiming.AtFarm : TestTiming.AfterPacking,
                Payment = (s.Cash + s.Receivables < 3.5) ? Payment.Upfront : Payment.Consignment,
                BuyColdStorage = s.Month == 3 && s.CanInvestColdStorage,
                ExpandPlant = s.Month == 4 && s.CanInvestExpandPlant && (s.Cash + s.Receivables >= 4.0)
            };
        }

        public static Decision ChooseAdaptive(GameStateSnapshot s, bool allowCold = true, bool allowExpand = true)
        {
            var m = Balance.Calendar[s.Month - 1];
            bool atFarm = m.Risk >= 0.16;
            var d = new Decision
            {
                Containers = s.Capacity,
                LinkedShare = 1f,
                RoadShare = atFarm ? 0f : 1f,
                Testing = atFarm ? TestTiming.AtFarm : TestTiming.AfterPacking,
                Payment = s.BuyerTrust < Balance.BuyerTrustConsignPenalty ? Payment.Upfront : Payment.Consignment,
                BuyColdStorage = allowCold && s.Month == 3 && s.CanInvestColdStorage,
                ExpandPlant = allowExpand && s.Month == 4 && s.CanInvestExpandPlant && (s.Cash + s.Receivables >= 5.5)
            };

            while (d.Containers > 0 && EconomyEngine.EstimateCosts(s, d).ProjectedDebt > 2.8)
                d.Containers--;
            return d;
        }
    }
}
