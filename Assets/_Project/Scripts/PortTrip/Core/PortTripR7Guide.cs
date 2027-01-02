using System;
using System.Collections.Generic;

namespace Game.PortTrip.Core
{
    public enum GuideTab
    {
        Overview = 0,
        Controls = 1,
        Business = 2
    }

    public enum GuideNodeId
    {
        HQ = 0,
        Bank = 1,
        Agro = 2,
        Packing = 3,
        Customs = 4,
        PortA = 5,
        BorderB = 6,
        Erp = 7
    }

    public enum GuideNodeStatus
    {
        Pending = 0,
        Next = 1,
        Done = 2,
        Dimmed = 3
    }

    public struct GuideNodeState
    {
        public GuideNodeId Id;
        public GuideNodeStatus Status;
        public string LabelKey;
        public string ShortReasonKey;
    }

    /// <summary>
    /// Pure C# model for Item 81 (3-tab guide, route progress with A/B fork dimming,
    /// first-run & contextual hint persistence with QA isolation).
    /// </summary>
    public static class PortTripR7Guide
    {
        public const string SeenPrefsKey = "PortTripAutoDrive_GuideSeen_v1";
        public const string HintsPrefsKey = "PortTripAutoDrive_GuideHints_v1";

        /// <summary>
        /// When true (set by QA driver), reads/writes stay in memory so QA NEVER alters normal player prefs.
        /// </summary>
        public static bool UseMemoryOverride;
        static bool _memSeen;
        static bool _memHints = true;

        public static void ResetMemoryOverride(bool seen, bool hintsEnabled)
        {
            UseMemoryOverride = true;
            _memSeen = seen;
            _memHints = hintsEnabled;
        }

        public static void ClearMemoryOverride()
        {
            UseMemoryOverride = false;
        }

        public static bool GetSeen(Func<string, int, int> getInt)
        {
            if (UseMemoryOverride) return _memSeen;
            return getInt != null && getInt(SeenPrefsKey, 0) != 0;
        }

        public static void SetSeen(bool seen, Action<string, int> setInt)
        {
            if (UseMemoryOverride) { _memSeen = seen; return; }
            setInt?.Invoke(SeenPrefsKey, seen ? 1 : 0);
        }

        public static bool GetHintsEnabled(Func<string, int, int> getInt)
        {
            if (UseMemoryOverride) return _memHints;
            return getInt == null || getInt(HintsPrefsKey, 1) != 0;
        }

        public static void SetHintsEnabled(bool enabled, Action<string, int> setInt)
        {
            if (UseMemoryOverride) { _memHints = enabled; return; }
            setInt?.Invoke(HintsPrefsKey, enabled ? 1 : 0);
        }

        public static string ContextualHintKey(R7Stage stage, R7HubId activeTargetHub, R7Grade? signedGrade)
        {
            if (stage == R7Stage.StartMenu || stage == R7Stage.NegotiateHQ)
                return "guide_hint_hq";
            return activeTargetHub switch
            {
                R7HubId.Bank => "guide_hint_bank",
                R7HubId.AgroA => "guide_hint_agro_a",
                R7HubId.AgroB => "guide_hint_agro_b",
                R7HubId.Packing => "guide_hint_pack",
                R7HubId.Customs => "guide_hint_cust",
                R7HubId.SeaportA => "guide_hint_porta",
                R7HubId.LandPortB => "guide_hint_portb",
                _ => signedGrade == R7Grade.Premium ? "guide_hint_agro_b" : "guide_hint_hq"
            };
        }

        /// <summary>
        /// Evaluates status (Done / Next / Pending / Dimmed) for all 8 route nodes,
        /// highlighting the active next stop and dimming the unselected Buyer A/B branch after signing.
        /// </summary>
        public static List<GuideNodeState> EvaluateRouteProgress(
            R7Stage stage,
            R7HubId activeTargetHub,
            bool hasSignedContract,
            string signedBuyerCode,
            bool packingDone,
            bool customsDone,
            bool agroLotBought,
            R7Grade? signedGrade = null)
        {
            bool chooseB = hasSignedContract && signedBuyerCode == "B";
            bool chooseA = hasSignedContract && !chooseB;
            bool useAgroB = hasSignedContract && (signedGrade == R7Grade.Premium || (!signedGrade.HasValue && chooseB));
            string agroLabelKey = !hasSignedContract ? "guide_agro_ab" : (useAgroB ? "hub_s_agro_b" : "hub_s_agro_a");

            GuideNodeStatus hq = GuideNodeStatus.Pending;
            GuideNodeStatus bank = GuideNodeStatus.Pending;
            GuideNodeStatus agro = GuideNodeStatus.Pending;
            GuideNodeStatus pack = GuideNodeStatus.Pending;
            GuideNodeStatus cust = GuideNodeStatus.Pending;
            GuideNodeStatus portA = chooseB ? GuideNodeStatus.Dimmed : GuideNodeStatus.Pending;
            GuideNodeStatus portB = chooseA ? GuideNodeStatus.Dimmed : GuideNodeStatus.Pending;
            GuideNodeStatus erp = GuideNodeStatus.Pending;

            if (!hasSignedContract || stage == R7Stage.StartMenu || stage == R7Stage.NegotiateHQ)
            {
                hq = GuideNodeStatus.Next;
            }
            else if (stage == R7Stage.Summary)
            {
                hq = bank = agro = pack = cust = GuideNodeStatus.Done;
                if (chooseB) portB = GuideNodeStatus.Done;
                else portA = GuideNodeStatus.Done;
                erp = GuideNodeStatus.Done;
            }
            else if (stage == R7Stage.Delivering)
            {
                hq = bank = agro = pack = cust = GuideNodeStatus.Done;
                if (chooseB) portB = GuideNodeStatus.Done;
                else portA = GuideNodeStatus.Done;
                erp = GuideNodeStatus.Next;
            }
            else
            {
                hq = GuideNodeStatus.Done;
                switch (stage)
                {
                    case R7Stage.DriveToBank:
                        bank = GuideNodeStatus.Next;
                        if (agroLotBought) agro = GuideNodeStatus.Done;
                        break;
                    case R7Stage.DriveToAgro:
                        bank = GuideNodeStatus.Done;
                        agro = GuideNodeStatus.Next;
                        break;
                    case R7Stage.DriveToPacking:
                        bank = GuideNodeStatus.Done;
                        agro = GuideNodeStatus.Done;
                        pack = GuideNodeStatus.Next;
                        break;
                    case R7Stage.DriveToCustoms:
                        bank = GuideNodeStatus.Done;
                        agro = GuideNodeStatus.Done;
                        pack = GuideNodeStatus.Done;
                        cust = GuideNodeStatus.Next;
                        break;
                    case R7Stage.DriveToDest:
                        bank = GuideNodeStatus.Done;
                        agro = GuideNodeStatus.Done;
                        pack = packingDone ? GuideNodeStatus.Done : GuideNodeStatus.Pending;
                        cust = customsDone ? GuideNodeStatus.Done : GuideNodeStatus.Pending;
                        if (activeTargetHub == R7HubId.LandPortB || chooseB)
                            portB = GuideNodeStatus.Next;
                        else
                            portA = GuideNodeStatus.Next;
                        break;
                }
            }

            return new List<GuideNodeState>(8)
            {
                new GuideNodeState { Id = GuideNodeId.HQ, Status = hq, LabelKey = "hub_s_hq", ShortReasonKey = "guide_st_hq" },
                new GuideNodeState { Id = GuideNodeId.Bank, Status = bank, LabelKey = "hub_s_bank", ShortReasonKey = "guide_st_bank" },
                new GuideNodeState { Id = GuideNodeId.Agro, Status = agro, LabelKey = agroLabelKey, ShortReasonKey = "guide_st_agro" },
                new GuideNodeState { Id = GuideNodeId.Packing, Status = pack, LabelKey = "hub_s_pack", ShortReasonKey = "guide_st_pack" },
                new GuideNodeState { Id = GuideNodeId.Customs, Status = cust, LabelKey = "hub_s_customs", ShortReasonKey = "guide_st_cust" },
                new GuideNodeState { Id = GuideNodeId.PortA, Status = portA, LabelKey = "hub_s_port_a", ShortReasonKey = "guide_st_porta" },
                new GuideNodeState { Id = GuideNodeId.BorderB, Status = portB, LabelKey = "hub_s_border_b", ShortReasonKey = "guide_st_portb" },
                new GuideNodeState { Id = GuideNodeId.Erp, Status = erp, LabelKey = "guide_erp_short", ShortReasonKey = "guide_st_erp" },
            };
        }
    }
}
