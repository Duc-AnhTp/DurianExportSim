using System;

namespace Game.PortTrip.Core
{
    public enum RegionTradeStage
    {
        ChooseSource = 0,          // Tại HQ: xem báo giá tham khảo A/B (chưa khóa khách), chọn nguồn Vườn 1 hoặc Vườn 2
        DriveToOrchard = 1,        // Lái tới vườn đã chọn
        OrchardBuyModal = 2,       // Đang đọc & xác nhận mua lô thật tại vườn (đồng hồ đóng băng)
        DriveToPacking = 3,        // Chở sầu riêng tươi tới Đóng gói & Kiểm tra (bắt buộc, miễn phí)
        PackingNegotiateModal = 4, // Đóng gói/chứng từ + so sánh A/B + đúng 1 lượt thương lượng + ký A/B (đồng hồ đóng băng)
        DriveToCustomer = 5,       // Lái theo đơn tới Cảng biển (A) hoặc Cửa khẩu đường bộ (B)
        Delivering = 6,            // Cảnh toàn cảnh giao hàng (~2.2s, khóa điểm 1 lần)
        Completed = 7              // Tổng kết & bảng dòng tiền 0/30/60
    }

    public enum OrchardId
    {
        None = 0,
        Orchard1Plain = 1,     // Vườn 1: Đồng bằng phía Tây
        Orchard2Highland = 2   // Vườn 2: Đồi cao phía Đông
    }

    /// <summary>
    /// Luồng kinh doanh r6 (giữ các tham số giá có thể cấu hình dễ dàng khi chủ chốt bảng giá cuối!).
    /// KHÔNG thu phí qua kiểm dịch; bắt buộc mua lô tại vườn -> đóng gói/kiểm tra -> 1 lượt thương lượng -> ký A/B -> giao đúng đích.
    /// </summary>
    public sealed class PortTripRegionState
    {
        public RegionTradeStage Stage { get; private set; } = RegionTradeStage.ChooseSource;
        public OrchardId SelectedOrchard { get; private set; } = OrchardId.None;
        public bool LotPurchased { get; private set; }
        public bool PackingDone { get; private set; }
        public bool NegotiationUsed { get; private set; }
        public int NegotiatedBonusA { get; private set; }
        public int NegotiatedBonusB { get; private set; }
        public bool CustomerSigned { get; private set; }
        public ContractId SignedCustomer { get; private set; } = ContractId.A;
        public MapLandmark SignedDestination => SignedCustomer == ContractId.A ? MapLandmark.SeaportA : MapLandmark.LandBorderB;

        // Configurable trade parameters (defaults match r5 until owner sends finalized r6 pricing!)
        public int LotCostOrchard1 = 900;
        public int LotCostOrchard2 = 900;
        public int BasePriceA = 1015;
        public int BasePriceB = 1000;
        public int CapitalFeePer30Days = 10;
        public int LatePenalty = 5;
        public int NegotiationBonusStep = 0; // Set when owner finalizes negotiation rules!

        public int ActiveLotCost => SelectedOrchard == OrchardId.Orchard2Highland ? LotCostOrchard2 : LotCostOrchard1;
        public int EffectivePriceA => BasePriceA + NegotiatedBonusA;
        public int EffectivePriceB => BasePriceB + NegotiatedBonusB;

        public MapLandmark CurrentTargetLandmark
        {
            get
            {
                switch (Stage)
                {
                    case RegionTradeStage.DriveToOrchard:
                    case RegionTradeStage.OrchardBuyModal:
                        return SelectedOrchard == OrchardId.Orchard2Highland ? MapLandmark.Orchard2 : MapLandmark.Orchard1;
                    case RegionTradeStage.DriveToPacking:
                    case RegionTradeStage.PackingNegotiateModal:
                        return MapLandmark.PackingPlant;
                    case RegionTradeStage.DriveToCustomer:
                        return SignedDestination;
                    default:
                        return MapLandmark.None;
                }
            }
        }

        public void Reset()
        {
            Stage = RegionTradeStage.ChooseSource;
            SelectedOrchard = OrchardId.None;
            LotPurchased = false;
            PackingDone = false;
            NegotiationUsed = false;
            NegotiatedBonusA = 0;
            NegotiatedBonusB = 0;
            CustomerSigned = false;
            SignedCustomer = ContractId.A;
        }

        public void ChooseOrchard(OrchardId orchard)
        {
            if (orchard == OrchardId.None) return;
            SelectedOrchard = orchard;
            Stage = RegionTradeStage.DriveToOrchard;
        }

        public bool TryEnterLandmark(MapLandmark lm, out string warningKey)
        {
            warningKey = null;
            switch (Stage)
            {
                case RegionTradeStage.DriveToOrchard:
                    if (lm == CurrentTargetLandmark)
                    {
                        Stage = RegionTradeStage.OrchardBuyModal;
                        return true;
                    }
                    warningKey = "r6_toast_need_orch";
                    return false;

                case RegionTradeStage.DriveToPacking:
                    if (lm == MapLandmark.PackingPlant)
                    {
                        PackingDone = true;
                        Stage = RegionTradeStage.PackingNegotiateModal;
                        return true;
                    }
                    warningKey = "r6_toast_need_pack";
                    return false;

                case RegionTradeStage.DriveToCustomer:
                    if (!CustomerSigned)
                    {
                        warningKey = "r6_toast_need_sign";
                        return false;
                    }
                    if (lm == SignedDestination)
                    {
                        Stage = RegionTradeStage.Delivering;
                        return true;
                    }
                    warningKey = "r6_toast_wrong_dest";
                    return false;

                default:
                    return false;
            }
        }

        public bool ConfirmBuyLot()
        {
            if (Stage != RegionTradeStage.OrchardBuyModal || LotPurchased) return false;
            LotPurchased = true;
            Stage = RegionTradeStage.DriveToPacking;
            return true;
        }

        public bool TryNegotiateOnce(ContractId target)
        {
            if (Stage != RegionTradeStage.PackingNegotiateModal || NegotiationUsed) return false;
            NegotiationUsed = true;
            if (target == ContractId.A) NegotiatedBonusA = NegotiationBonusStep;
            else NegotiatedBonusB = NegotiationBonusStep;
            return true;
        }

        public bool ConfirmSignCustomer(ContractId customer)
        {
            if (Stage != RegionTradeStage.PackingNegotiateModal || !PackingDone || CustomerSigned) return false;
            CustomerSigned = true;
            SignedCustomer = customer;
            Stage = RegionTradeStage.DriveToCustomer;
            return true;
        }

        public void FinalizeSummary()
        {
            Stage = RegionTradeStage.Completed;
        }
    }
}
