namespace Game.PortTrip.Core
{
    public static class PortTripCalculator
    {
        /// <summary>
        /// Mô hình học tập tách biệt cho chế độ Tự chơi (chỉ rút khi ký Hợp đồng A):
        /// roll 0..69 (70%) -> Đúng hạn Ngày 30; roll 70..99 (30%) -> Trễ hạn Ngày 60.
        /// Không dùng RNG của bản 12 tháng.
        /// </summary>
        public static PaymentScenario ResolvePaymentRoll(int roll0To99)
        {
            int r = ((roll0To99 % 100) + 100) % 100;
            return r < 70 ? PaymentScenario.OnTimeDay30 : PaymentScenario.LateDay60;
        }

        public static PaymentScenario ResolveScenarioForMode(PaymentMode mode, int roll0To99)
        {
            switch (mode)
            {
                case PaymentMode.DemoDay30: return PaymentScenario.OnTimeDay30;
                case PaymentMode.DemoDay60: return PaymentScenario.LateDay60;
                default: return ResolvePaymentRoll(roll0To99);
            }
        }

        /// <summary>
        /// Đúng sát hạn (elapsed == deadline) KHÔNG bị phạt. Chỉ phạt đúng 1 lần khi elapsed > deadline.
        /// </summary>
        public static bool IsDrivingLate(double elapsedSeconds, double deadlineSeconds = PortTripConstants.DeadlineSeconds)
        {
            return elapsedSeconds > deadlineSeconds;
        }

        public static ContractOutcome CalculateContract(
            ContractId contract,
            PaymentScenario scenario,
            bool drivingLate)
        {
            int lotCost = PortTripConstants.LotCost;
            int latePenalty = drivingLate ? PortTripConstants.DrivingLatePenalty : 0;

            if (contract == ContractId.B)
            {
                int price = PortTripConstants.ContractBPrice;
                int netDay0 = price - lotCost - latePenalty; // Đúng giờ: +100, trễ: +95
                var d0 = new CashSnapshot(0, price, lotCost + latePenalty, receivable: 0, accruedCapFee: 0, cumulativeCash: netDay0);
                var d30 = new CashSnapshot(30, 0, 0, receivable: 0, accruedCapFee: 0, cumulativeCash: netDay0);
                var d60 = new CashSnapshot(60, 0, 0, receivable: 0, accruedCapFee: 0, cumulativeCash: netDay0);

                return new ContractOutcome
                {
                    Contract = ContractId.B,
                    Scenario = scenario,
                    PaymentDay = 0,
                    SalePrice = price,
                    LotCost = lotCost,
                    CapitalFeeTotal = 0,
                    DrivingLatePenalty = latePenalty,
                    NetCashAtDelivery = netDay0,
                    FinalProfit = netDay0,
                    ReceivableAtDelivery = 0,
                    Day0 = d0,
                    Day30 = d30,
                    Day60 = d60
                };
            }
            else
            {
                int price = PortTripConstants.ContractAPrice;
                int paymentDay = scenario == PaymentScenario.OnTimeDay30 ? 30 : 60;
                int capPeriods = paymentDay / 30; // 1 hoặc 2 kỳ 30 ngày
                int capFeeTotal = capPeriods * PortTripConstants.CapitalFeePer30Days; // 10 hoặc 20

                // Thời điểm khấu trừ rõ ràng:
                // - Ngày 0: chi vốn lô 900 (+ phạt lái trễ 5 nếu có). Chưa thu tiền; khoản phải thu = 1015.
                // - Phí vốn 10/30 ngày phát sinh khi chờ và khấu trừ khi tất toán thu tiền (Ngày 30 hoặc Ngày 60).
                int cashAfterDay0 = -lotCost - latePenalty; // Đúng giờ: -900, trễ: -905

                var d0 = new CashSnapshot(
                    day: 0,
                    cashIn: 0,
                    cashOut: lotCost + latePenalty,
                    receivable: price,
                    accruedCapFee: 0,
                    cumulativeCash: cashAfterDay0);

                CashSnapshot d30;
                CashSnapshot d60;
                int finalProfit = price - lotCost - capFeeTotal - latePenalty;

                if (paymentDay == 30)
                {
                    d30 = new CashSnapshot(
                        day: 30,
                        cashIn: price,
                        cashOut: PortTripConstants.CapitalFeePer30Days,
                        receivable: 0,
                        accruedCapFee: PortTripConstants.CapitalFeePer30Days,
                        cumulativeCash: finalProfit);

                    d60 = new CashSnapshot(
                        day: 60,
                        cashIn: 0,
                        cashOut: 0,
                        receivable: 0,
                        accruedCapFee: PortTripConstants.CapitalFeePer30Days,
                        cumulativeCash: finalProfit);
                }
                else
                {
                    // Ngày 30: vẫn chưa thu, đã phát sinh 10 phí vốn (sẽ trừ khi tất toán Ngày 60)
                    d30 = new CashSnapshot(
                        day: 30,
                        cashIn: 0,
                        cashOut: 0,
                        receivable: price,
                        accruedCapFee: PortTripConstants.CapitalFeePer30Days,
                        cumulativeCash: cashAfterDay0);

                    d60 = new CashSnapshot(
                        day: 60,
                        cashIn: price,
                        cashOut: capFeeTotal,
                        receivable: 0,
                        accruedCapFee: capFeeTotal,
                        cumulativeCash: finalProfit);
                }

                return new ContractOutcome
                {
                    Contract = ContractId.A,
                    Scenario = scenario,
                    PaymentDay = paymentDay,
                    SalePrice = price,
                    LotCost = lotCost,
                    CapitalFeeTotal = capFeeTotal,
                    DrivingLatePenalty = latePenalty,
                    NetCashAtDelivery = cashAfterDay0,
                    FinalProfit = finalProfit,
                    ReceivableAtDelivery = price,
                    Day0 = d0,
                    Day30 = d30,
                    Day60 = d60
                };
            }
        }

        public static TripComparison CompareTrip(
            ContractId chosenContract,
            PaymentScenario activeScenario,
            double elapsedSeconds,
            double deadlineSeconds = PortTripConstants.DeadlineSeconds,
            int collisionCount = 0,
            int wrongStationCount = 0,
            double collisionTimeLostSeconds = 0.0)
        {
            bool late = IsDrivingLate(elapsedSeconds, deadlineSeconds);
            return new TripComparison
            {
                ChosenContract = chosenContract,
                ActiveScenario = activeScenario,
                DrivingLate = late,
                ElapsedSeconds = elapsedSeconds,
                DeadlineSeconds = deadlineSeconds,
                CollisionCount = collisionCount,
                WrongStationCount = wrongStationCount,
                CollisionTimeLostSeconds = collisionTimeLostSeconds,
                A_Day30 = CalculateContract(ContractId.A, PaymentScenario.OnTimeDay30, late),
                A_Day60 = CalculateContract(ContractId.A, PaymentScenario.LateDay60, late),
                B_Day0 = CalculateContract(ContractId.B, activeScenario, late)
            };
        }

        public static TripSessionRecord ToSessionRecord(string sessionCode, string isoTimestamp, TripComparison comp, LangCode lang)
        {
            var actual = comp.ActualOutcome;
            return new TripSessionRecord
            {
                SessionCode = sessionCode ?? "",
                SavedAtIso = isoTimestamp ?? "",
                Contract = comp.ChosenContract == ContractId.A ? "A" : "B",
                PaymentScenario = comp.ActiveScenario == PaymentScenario.OnTimeDay30 ? "D30" : "D60",
                DrivingLate = comp.DrivingLate,
                ElapsedSeconds = System.Math.Round(comp.ElapsedSeconds, 2),
                DeadlineSeconds = System.Math.Round(comp.DeadlineSeconds, 2),
                CollisionCount = comp.CollisionCount,
                WrongStationCount = comp.WrongStationCount,
                CollisionTimeLostSeconds = System.Math.Round(comp.CollisionTimeLostSeconds, 2),
                CashAtDelivery = actual.NetCashAtDelivery,
                ReceivableAtDelivery = actual.ReceivableAtDelivery,
                CapitalFee = actual.CapitalFeeTotal,
                DrivingLatePenalty = actual.DrivingLatePenalty,
                FinalProfit = actual.FinalProfit,
                Score = comp.Score,
                Lang = lang == LangCode.VI ? "VI" : "ZH"
            };
        }

        public static TripComparison FromSessionRecord(TripSessionRecord rec)
        {
            var contract = rec.Contract == "B" ? ContractId.B : ContractId.A;
            var scenario = rec.PaymentScenario == "D60" ? PaymentScenario.LateDay60 : PaymentScenario.OnTimeDay30;
            return CompareTrip(
                contract,
                scenario,
                rec.ElapsedSeconds,
                rec.DeadlineSeconds > 0 ? rec.DeadlineSeconds : PortTripConstants.DeadlineSeconds,
                rec.CollisionCount,
                rec.WrongStationCount,
                rec.CollisionTimeLostSeconds);
        }
    }
}
