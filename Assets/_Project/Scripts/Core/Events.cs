using System;
using System.Collections.Generic;

namespace Game.Core
{
    // Dữ liệu biến cố hoàn toàn bất biến để bảo vệ RulesetHash và tính tái lập
    public sealed class GameEvent
    {
        public static readonly GameEvent None = new GameEvent(null);

        public string Key { get; }
        public int FirstMonth { get; }
        public int LastMonth { get; }
        public double BuyMult { get; }
        public double SellMult { get; }
        public double RoadCostMult { get; }
        public double SeaCostMult { get; }
        public double RiskAdd { get; }
        public double ExtraDefer { get; }
        public int ExtraDays { get; }
        public int QualityPenalty { get; }

        public GameEvent(
            string key,
            int firstMonth = 1,
            int lastMonth = 12,
            double buyMult = 1.0,
            double sellMult = 1.0,
            double roadCostMult = 1.0,
            double seaCostMult = 1.0,
            double riskAdd = 0.0,
            double extraDefer = 0.0,
            int extraDays = 0,
            int qualityPenalty = 0)
        {
            Key = key;
            FirstMonth = firstMonth;
            LastMonth = lastMonth;
            BuyMult = buyMult;
            SellMult = sellMult;
            RoadCostMult = roadCostMult;
            SeaCostMult = seaCostMult;
            RiskAdd = riskAdd;
            ExtraDefer = extraDefer;
            ExtraDays = extraDays;
            QualityPenalty = qualityPenalty;
        }
    }

    // Toàn bộ hiệu ứng và thời điểm biến cố v2.3.0 (giữ nguyên thứ tự để bảo vệ nhịp RNG/replay)
    public static class Events
    {
        public const string FarmerBreachKey = "farmer_breach";

        public static readonly IReadOnlyList<GameEvent> All = Array.AsReadOnly(new[]
        {
            new GameEvent(FarmerBreachKey, buyMult: 1.09),
            new GameEvent("cny_drop", sellMult: 0.95),
            new GameEvent("border_jam", firstMonth: 5, extraDays: 3),
            new GameEvent("gacc_crackdown", firstMonth: 7, riskAdd: 0.08),
            new GameEvent("rain_damage", firstMonth: 5, lastMonth: 8, qualityPenalty: 12),
            new GameEvent("market_crash", firstMonth: 9, sellMult: 0.88),
            new GameEvent("late_payment", extraDefer: 0.2),
            new GameEvent("reefer_surge", firstMonth: 7, roadCostMult: 1.2, seaCostMult: 1.5),
        });

        public static GameEvent GetByKey(string key)
        {
            for (int i = 0; i < All.Count; i++)
                if (string.Equals(All[i].Key, key, StringComparison.Ordinal))
                    return All[i];
            throw new InvalidOperationException("Không tìm thấy biến cố: " + key);
        }
    }
}
