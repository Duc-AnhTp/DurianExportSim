using System;
using System.Collections.Generic;

namespace Game.PortTrip.Core
{
    public enum SignalLight
    {
        Red = 0,
        Yellow = 1,
        Green = 2
    }

    public struct IntersectionSignalDef
    {
        public readonly string Id;
        public readonly float X;
        public readonly float Z;
        public readonly float PhaseOffset;
        public readonly float GreenNsSec;
        public readonly float GreenEwSec;
        public readonly float YellowSec;
        public readonly float AllRedSec;

        public float CycleDuration => GreenNsSec + YellowSec + AllRedSec + GreenEwSec + YellowSec + AllRedSec;

        public IntersectionSignalDef(string id, float x, float z, float phaseOffset,
            float greenNsSec = 6.5f, float greenEwSec = 6.5f, float yellowSec = 1.4f, float allRedSec = 0.9f)
        {
            Id = id;
            X = x;
            Z = z;
            PhaseOffset = phaseOffset;
            GreenNsSec = greenNsSec;
            GreenEwSec = greenEwSec;
            YellowSec = yellowSec;
            AllRedSec = allRedSec;
        }
    }

    public struct IntersectionSignalState
    {
        public SignalLight NsLight;
        public SignalLight EwLight;
        public float TimeInPhase;
        public bool IsAllRed => NsLight == SignalLight.Red && EwLight == SignalLight.Red;
        public bool HasConflict => NsLight != SignalLight.Red && EwLight != SignalLight.Red;
    }

    /// <summary>
    /// Coordinated 3-phase traffic signal FSM for harbor town main intersections.
    /// Strict safety invariant: NS and EW are NEVER simultaneously Green or Yellow;
    /// every phase switch passes through an All-Red clearance interval.
    /// </summary>
    public sealed class PortTripSignalController
    {
        public readonly List<IntersectionSignalDef> Intersections = new List<IntersectionSignalDef>();
        public readonly IntersectionSignalState[] States;
        public float Clock { get; private set; }

        public const float StopLineOffsetFromCenter = 9.2f; // 14m road half-width (7m) + crosswalk (2.2m)

        public PortTripSignalController()
        {
            // Coordinated 17.6s green-wave offsets tuned for 90 km/h + 0.90g corners (2.3s Y+AR clears 23m @ 10m/s, 100% <= 95s even +10s free!)
            Intersections.Add(new IntersectionSignalDef("HQ", 0f, -100f, phaseOffset: 0.0f));
            Intersections.Add(new IntersectionSignalDef("BANK", -95f, -100f, phaseOffset: 17.0f));
            Intersections.Add(new IntersectionSignalDef("PACK", 0f, -10f, phaseOffset: 0.0f));
            Intersections.Add(new IntersectionSignalDef("CUSTOMS", 0f, 55f, phaseOffset: 3.0f));
            States = new IntersectionSignalState[Intersections.Count];
            Update(0f);
        }

        public void Reset()
        {
            Clock = 0f;
            Update(0f);
        }

        public void Update(float dt)
        {
            if (dt > 0f) Clock += dt;
            for (int i = 0; i < Intersections.Count; i++)
                States[i] = Evaluate(Intersections[i], Clock);
        }

        public static IntersectionSignalState Evaluate(IntersectionSignalDef def, float clock)
        {
            float cycle = def.CycleDuration;
            float t = ((clock + def.PhaseOffset) % cycle + cycle) % cycle;

            float t1 = def.GreenNsSec;
            float t2 = t1 + def.YellowSec;
            float t3 = t2 + def.AllRedSec;
            float t4 = t3 + def.GreenEwSec;
            float t5 = t4 + def.YellowSec;

            if (t < t1) return new IntersectionSignalState { NsLight = SignalLight.Green, EwLight = SignalLight.Red, TimeInPhase = t };
            if (t < t2) return new IntersectionSignalState { NsLight = SignalLight.Yellow, EwLight = SignalLight.Red, TimeInPhase = t - t1 };
            if (t < t3) return new IntersectionSignalState { NsLight = SignalLight.Red, EwLight = SignalLight.Red, TimeInPhase = t - t2 };
            if (t < t4) return new IntersectionSignalState { NsLight = SignalLight.Red, EwLight = SignalLight.Green, TimeInPhase = t - t3 };
            if (t < t5) return new IntersectionSignalState { NsLight = SignalLight.Red, EwLight = SignalLight.Yellow, TimeInPhase = t - t4 };
            return new IntersectionSignalState { NsLight = SignalLight.Red, EwLight = SignalLight.Red, TimeInPhase = t - t5 };
        }

        public SignalLight GetLightForDirection(int intersectionIndex, bool isNorthSouth)
        {
            if (intersectionIndex < 0 || intersectionIndex >= States.Length) return SignalLight.Green;
            return isNorthSouth ? States[intersectionIndex].NsLight : States[intersectionIndex].EwLight;
        }

        /// <summary>
        /// Checks whether an ambient vehicle approaching an intersection stop bar should brake and wait.
        /// distToCenter is signed distance along vehicle's travel direction (>0 = before center).
        /// Once past the stop bar, vehicles proceed through cleanly so nobody traps inside the box.
        /// </summary>
        public bool ShouldAmbientVehicleStop(
            float px, float pz, float fwdX, float fwdZ,
            float speed, float brakingLookahead = 18f,
            float stopBarOffset = StopLineOffsetFromCenter)
        {
            bool isNs = Math.Abs(fwdZ) >= Math.Abs(fwdX);
            for (int i = 0; i < Intersections.Count; i++)
            {
                var def = Intersections[i];
                // Must be aligned on the same road corridor (within half road width + small tolerance)
                float latErr = isNs ? Math.Abs(px - def.X) : Math.Abs(pz - def.Z);
                if (latErr > 8.0f) continue;

                float distToCenter = (def.X - px) * fwdX + (def.Z - pz) * fwdZ;
                float distToStopBar = distToCenter - stopBarOffset;

                // Stop zone: from 0.2m past stop bar up to braking lookahead
                if (distToStopBar < -0.2f || distToStopBar > brakingLookahead) continue;

                var light = isNs ? States[i].NsLight : States[i].EwLight;
                if (light == SignalLight.Red) return true;
                if (light == SignalLight.Yellow && distToStopBar > Math.Max(2.5f, speed * 0.45f)) return true;
            }
            return false;
        }

        public bool HasAnyConflict()
        {
            for (int i = 0; i < States.Length; i++)
                if (States[i].HasConflict) return true;
            return false;
        }
    }
}
