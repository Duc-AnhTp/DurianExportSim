using System;
using System.Collections.Generic;

namespace Game.PortTrip.Core
{
    public enum TurnDirection
    {
        Straight = 0,
        TurnLeft = 1,
        TurnRight = 2,
        UTurn = 3,
        Arrive = 4
    }

    public enum MapLandmark
    {
        None = 0,
        CompanyHQ = 1,     // 公司与城镇
        Orchard1 = 2,      // 平原果园
        Orchard2 = 3,      // 山地果园
        PackingPlant = 4,  // 分级、包装和单证中心
        SeaportA = 5,      // 买方甲的海港
        LandBorderB = 6    // 买方乙的陆路口岸
    }

    public static class PortTripRoadGraph
    {
        public static float SignedAngleDeg(float inX, float inZ, float outX, float outZ)
        {
            float l1 = (float)Math.Sqrt(inX * inX + inZ * inZ);
            float l2 = (float)Math.Sqrt(outX * outX + outZ * outZ);
            if (l1 < 1e-4f || l2 < 1e-4f) return 0f;
            float ax = inX / l1, az = inZ / l1;
            float bx = outX / l2, bz = outZ / l2;
            float dot = Math.Max(-1f, Math.Min(1f, ax * bx + az * bz));
            // 水平面上叉积为正表示右转。
            float cross = az * bx - ax * bz;
            return (float)(Math.Atan2(cross, dot) * (180.0 / Math.PI));
        }
    }
}
