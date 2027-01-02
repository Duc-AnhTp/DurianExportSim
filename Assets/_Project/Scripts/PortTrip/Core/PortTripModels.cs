using System;

namespace Game.PortTrip.Core
{
    public enum BuyerDemand
    {
        StandardOnly = 0,
        PremiumOnly = 1,
        Both = 2
    }

    public enum ContractId
    {
        A = 0, // 买方甲
        B = 1  // 买方乙
    }

    public enum PaymentScenario
    {
        OnTimeDay30 = 0, // 第三十天按时付款
        LateDay60 = 1    // 第六十天延期付款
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

    public enum LangCode
    {
        ZH = 0, // 默认简体中文
        EN = 2  // 可切换至英语
    }
}
