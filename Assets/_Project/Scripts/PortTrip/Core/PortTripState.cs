using System;

namespace Game.PortTrip.Core
{
    public enum CheckpointResult
    {
        Ignored = 0,          // Không ở trạng thái lái hoặc đã hoàn thành
        WrongOrder = 1,       // Đến sai thứ tự (bỏ qua trạm trước)
        AlreadyVisited = 2,   // Đã xử lý trạm này rồi (chống nhân đôi sự kiện)
        AdvancedWarehouse = 3,
        AdvancedQuarantine = 4,
        CompletedPort = 5
    }

    /// <summary>
    /// Quản lý trạng thái một chuyến hàng qua cảng: thứ tự trạm, chống bỏ qua, chống nhân đôi,
    /// đồng hồ tạm dừng không cộng trễ, chống tính lặp va chạm khi tì tường, và reset đầy đủ.
    /// </summary>
    public sealed class PortTripState
    {
        public TripPhase Phase { get; private set; } = TripPhase.ContractSelect;
        public ContractId ChosenContract { get; private set; } = ContractId.A;
        public PaymentMode Mode { get; private set; } = PaymentMode.UncertainPlay;
        public PaymentScenario Scenario { get; private set; } = PaymentScenario.OnTimeDay30;
        public TripKind Kind { get; private set; } = TripKind.Standard;
        public QuarantineLane SelectedLane { get; private set; } = QuarantineLane.None;
        public double QuarantineWaitSeconds { get; private set; }
        public int ExpressFee { get; private set; }
        public bool RushLaneDecided { get; private set; }
        public bool ScenarioLocked { get; private set; }
        public CargoStage Cargo { get; private set; } = CargoStage.Empty;
        public CheckpointId NextCheckpoint { get; private set; } = CheckpointId.Warehouse;

        public double ElapsedSeconds { get; private set; }
        public double DeadlineSeconds { get; private set; } = PortTripConstants.DeadlineSeconds;
        public int CollisionCount { get; private set; }
        public double CollisionTimeLostSeconds { get; private set; }
        public int WrongStationCount { get; private set; }
        public bool WarehouseDone { get; private set; }
        public bool QuarantineDone { get; private set; }
        public bool PortDone { get; private set; }

        double _lastCollisionRealTime = -1000.0;
        double _lastWrongStationTime = -1000.0;
        bool _completed;
        bool _inWallContact;
        string _activeWallName = "";

        public double RemainingSeconds => DeadlineSeconds - ElapsedSeconds;
        public bool IsOverDeadline => PortTripCalculator.IsDrivingLate(ElapsedSeconds, DeadlineSeconds);
        public bool IsPaused => Phase == TripPhase.Paused;
        public bool IsDriving => Phase == TripPhase.Driving;

        public void StartTrip(ContractId contract, PaymentScenario scenario, double deadlineSeconds = PortTripConstants.DeadlineSeconds)
        {
            StartTrip(contract, scenario == PaymentScenario.LateDay60 ? PaymentMode.DemoDay60 : PaymentMode.DemoDay30, scenario, deadlineSeconds, TripKind.Standard);
        }

        public void StartTrip(ContractId contract, PaymentMode mode, PaymentScenario resolvedScenario, double deadlineSeconds = PortTripConstants.DeadlineSeconds, TripKind kind = TripKind.Standard)
        {
            ResetToSelect();
            ChosenContract = contract;
            Mode = mode;
            Kind = kind;
            Scenario = resolvedScenario;
            ScenarioLocked = true;
            DeadlineSeconds = deadlineSeconds > 0 ? deadlineSeconds : (kind == TripKind.Rush ? PortTripConstants.RushDeadlineSeconds : PortTripConstants.DeadlineSeconds);
            Phase = TripPhase.Driving;
            Cargo = CargoStage.Empty;
            NextCheckpoint = CheckpointId.Warehouse;
        }

        /// <summary>
        /// Chạy lại cùng chuyến: GIỮ NGUYÊN hợp đồng, chế độ, loại chuyến và ngày thanh toán đã ấn định lúc ký;
        /// đặt lại làn kiểm dịch, phí làn ưu tiên và thời gian chờ để chọn lại từ đầu!
        /// </summary>
        public void RestartCurrentTrip()
        {
            StartTrip(ChosenContract, Mode, Scenario, DeadlineSeconds, Kind);
        }

        public void ResetToSelect()
        {
            Phase = TripPhase.ContractSelect;
            Cargo = CargoStage.Empty;
            NextCheckpoint = CheckpointId.Warehouse;
            ElapsedSeconds = 0.0;
            CollisionCount = 0;
            CollisionTimeLostSeconds = 0.0;
            WrongStationCount = 0;
            WarehouseDone = false;
            QuarantineDone = false;
            PortDone = false;
            _lastCollisionRealTime = -1000.0;
            _lastWrongStationTime = -1000.0;
            _completed = false;
            _inWallContact = false;
            _activeWallName = "";
            ScenarioLocked = false;
            SelectedLane = QuarantineLane.None;
            QuarantineWaitSeconds = 0.0;
            ExpressFee = 0;
            RushLaneDecided = false;
        }

        public void SetMode(PaymentMode mode)
        {
            Mode = mode;
        }

        public void SetKind(TripKind kind)
        {
            Kind = kind;
        }

        public void BeginQuarantineChoice()
        {
            if (Kind == TripKind.Rush && WarehouseDone && !QuarantineDone && !RushLaneDecided)
                Phase = TripPhase.QuarantineChoice;
        }

        /// <summary>
        /// Áp dụng lựa chọn làn kiểm dịch ở Chuyến gấp ĐÚNG MỘT LẦN (chống nhân đôi 12s hoặc 2 triệu!).
        /// </summary>
        public bool TryChooseQuarantineLane(QuarantineLane lane)
        {
            if (RushLaneDecided || Kind != TripKind.Rush || lane == QuarantineLane.None)
                return false;

            RushLaneDecided = true;
            SelectedLane = lane;
            if (lane == QuarantineLane.Regular)
            {
                QuarantineWaitSeconds = PortTripConstants.RushRegularWaitSeconds;
                ExpressFee = 0;
                ElapsedSeconds += PortTripConstants.RushRegularWaitSeconds;
            }
            else
            {
                QuarantineWaitSeconds = 0.0;
                ExpressFee = PortTripConstants.RushPriorityFee;
            }

            QuarantineDone = true;
            Cargo = CargoStage.QuarantineSealed;
            NextCheckpoint = CheckpointId.Port;
            Phase = TripPhase.Driving;
            return true;
        }

        public void EnterDeliveringPhase()
        {
            if (Phase == TripPhase.Driving)
            {
                Phase = TripPhase.Delivering;
            }
        }

        public void FinalizeCompletedPhase()
        {
            Phase = TripPhase.Completed;
        }

        public void SetScenario(PaymentScenario scenario)
        {
            Scenario = scenario;
        }

        public void SetPaused(bool paused)
        {
            if (paused && (Phase == TripPhase.Driving || Phase == TripPhase.QuarantineChoice))
            {
                _phaseBeforePause = Phase;
                Phase = TripPhase.Paused;
            }
            else if (!paused && Phase == TripPhase.Paused)
            {
                Phase = _phaseBeforePause == TripPhase.QuarantineChoice ? TripPhase.QuarantineChoice : TripPhase.Driving;
            }
        }

        TripPhase _phaseBeforePause = TripPhase.Driving;

        public void Tick(double deltaSeconds)
        {
            if (Phase != TripPhase.Driving || deltaSeconds <= 0.0) return;
            ElapsedSeconds += deltaSeconds;
        }

        /// <summary>
        /// Ghi nhận va chạm vật lý 3D. KHÔNG phạt tiền thêm; chống tính lặp cả theo cooldown
        /// LẪN giữ nguyên không đếm lặp cho tới khi xe tách rào thực sự (NotifyWallSeparated).
        /// </summary>
        public bool TryRegisterCollision(double realClockSeconds, double cooldownSeconds = PortTripConstants.CollisionCooldownSeconds, double timeLossSeconds = PortTripConstants.CollisionTimePenaltySeconds)
        {
            return TryRegisterWallCollision(realClockSeconds, "__wall__", cooldownSeconds, timeLossSeconds);
        }

        public bool TryRegisterWallCollision(double realClockSeconds, string wallName, double cooldownSeconds = PortTripConstants.CollisionCooldownSeconds, double timeLossSeconds = PortTripConstants.CollisionTimePenaltySeconds)
        {
            if (Phase != TripPhase.Driving) return false;
            string norm = string.IsNullOrEmpty(wallName) ? "__wall__" : wallName;

            // Đang tì liên tục vào cùng 1 rào -> KHÔNG bao giờ tính lặp cho tới khi tách rào thật!
            if (_inWallContact && _activeWallName == norm) return false;

            if (realClockSeconds - _lastCollisionRealTime < cooldownSeconds) return false;

            _lastCollisionRealTime = realClockSeconds;
            _inWallContact = true;
            _activeWallName = norm;
            CollisionCount++;
            if (timeLossSeconds > 0.0)
            {
                CollisionTimeLostSeconds += timeLossSeconds;
                ElapsedSeconds += timeLossSeconds;
            }
            return true;
        }

        public void NotifyWallSeparated(string wallName)
        {
            if (!_inWallContact) return;
            if (string.IsNullOrEmpty(wallName) || wallName == _activeWallName)
            {
                _inWallContact = false;
                _activeWallName = "";
            }
        }

        public CheckpointResult TryEnterCheckpoint(CheckpointId checkpoint, double realClockSeconds = 0.0)
        {
            if (Phase != TripPhase.Driving || _completed)
                return CheckpointResult.Ignored;

            switch (checkpoint)
            {
                case CheckpointId.Warehouse:
                    if (WarehouseDone) return CheckpointResult.AlreadyVisited;
                    WarehouseDone = true;
                    Cargo = CargoStage.LoadedDurian;
                    NextCheckpoint = CheckpointId.Quarantine;
                    return CheckpointResult.AdvancedWarehouse;

                case CheckpointId.Quarantine:
                    if (QuarantineDone) return CheckpointResult.AlreadyVisited;
                    if (!WarehouseDone)
                    {
                        RegisterWrongStation(realClockSeconds);
                        return CheckpointResult.WrongOrder;
                    }
                    QuarantineDone = true;
                    Cargo = CargoStage.QuarantineSealed;
                    NextCheckpoint = CheckpointId.Port;
                    return CheckpointResult.AdvancedQuarantine;

                case CheckpointId.Port:
                    if (PortDone) return CheckpointResult.AlreadyVisited;
                    if (!WarehouseDone || !QuarantineDone)
                    {
                        RegisterWrongStation(realClockSeconds);
                        return CheckpointResult.WrongOrder;
                    }
                    PortDone = true;
                    _completed = true;
                    Cargo = CargoStage.Delivered;
                    NextCheckpoint = CheckpointId.None;
                    Phase = TripPhase.Completed;
                    return CheckpointResult.CompletedPort;

                default:
                    return CheckpointResult.Ignored;
            }
        }

        void RegisterWrongStation(double realClockSeconds)
        {
            if (realClockSeconds - _lastWrongStationTime >= 1.5)
            {
                WrongStationCount++;
                _lastWrongStationTime = realClockSeconds;
            }
        }

        public TripComparison BuildComparison()
        {
            return PortTripCalculator.CompareTrip(
                ChosenContract,
                Scenario,
                ElapsedSeconds,
                DeadlineSeconds,
                CollisionCount,
                WrongStationCount,
                CollisionTimeLostSeconds,
                Kind,
                SelectedLane,
                QuarantineWaitSeconds,
                ExpressFee);
        }

        public static string GenerateSessionCode(DateTime utcNow, int randomSuffix)
        {
            int suffix = Math.Abs(randomSuffix) % 1679616; // 36^4
            const string alphabet = "0123456789ABCDEFGHJKLMNPQRSTUVWXYZ";
            char[] code = new char[4];
            for (int i = 3; i >= 0; i--)
            {
                code[i] = alphabet[suffix % alphabet.Length];
                suffix /= alphabet.Length;
            }
            return $"MV-{utcNow:yyyyMMdd}-{new string(code)}";
        }
    }
}
