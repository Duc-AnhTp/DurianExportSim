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

    /// <summary>港口城镇的三相位信号灯协调控制器。</summary>
    public sealed class PortTripSignalController
    {
        public readonly List<IntersectionSignalDef> Intersections = new List<IntersectionSignalDef>();
        public readonly IntersectionSignalState[] States;
        public float Clock { get; private set; }

        public const float StopLineOffsetFromCenter = 9.2f; // 停止线位于半幅路宽加人行横道宽度处

        public PortTripSignalController()
        {
            // 按每小时七十二公里同步绿灯相位。
            Intersections.Add(new IntersectionSignalDef("HQ", 0f, -100f, phaseOffset: 0.0f));
            Intersections.Add(new IntersectionSignalDef("BANK", -95f, -100f, phaseOffset: 14.0f));
            Intersections.Add(new IntersectionSignalDef("PACK", 0f, -10f, phaseOffset: 2.0f));
            Intersections.Add(new IntersectionSignalDef("CUSTOMS", 0f, 55f, phaseOffset: 14.0f));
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

        /// <summary>判断驶近路口的背景车辆是否需要停车。</summary>
        public bool ShouldAmbientVehicleStop(
            float px, float pz, float fwdX, float fwdZ,
            float speed, float brakingLookahead = 18f,
            float stopBarOffset = StopLineOffsetFromCenter)
        {
            bool isNs = Math.Abs(fwdZ) >= Math.Abs(fwdX);
            for (int i = 0; i < Intersections.Count; i++)
            {
                var def = Intersections[i];
                // 只检查同一道路范围内的车辆。
                float latErr = isNs ? Math.Abs(px - def.X) : Math.Abs(pz - def.Z);
                if (latErr > 8.0f) continue;

                float distToCenter = (def.X - px) * fwdX + (def.Z - pz) * fwdZ;
                float distToStopBar = distToCenter - stopBarOffset;

                // 停车区从停止线内侧零点二米延伸至预判制动位置。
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
