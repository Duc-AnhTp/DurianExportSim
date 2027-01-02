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
        CompanyHQ = 1,     // Công ty & thị trấn (0, -70)
        Orchard1 = 2,      // Vườn sầu riêng đồng bằng (-145, -20)
        Orchard2 = 3,      // Vườn sầu riêng đồi cao (140, -25)
        PackingPlant = 4,  // Cơ sở phân loại & đóng gói / kiểm tra chứng từ (0, 15)
        SeaportA = 5,      // Cảng biển - Khách A (-155, 95)
        LandBorderB = 6    // Cửa khẩu đường bộ - Khách B (165, 95)
    }

    public readonly struct RoadNode
    {
        public readonly string Id;
        public readonly float X;
        public readonly float Z;
        public readonly MapLandmark Landmark;
        public readonly bool IsBridgeApproach;

        public RoadNode(string id, float x, float z, MapLandmark landmark = MapLandmark.None, bool isBridgeApproach = false)
        {
            Id = id;
            X = x;
            Z = z;
            Landmark = landmark;
            IsBridgeApproach = isBridgeApproach;
        }
    }

    public readonly struct RoadEdge
    {
        public readonly int A;
        public readonly int B;
        public readonly float Length;
        public readonly bool IsBridge;

        public RoadEdge(int a, int b, float length, bool isBridge)
        {
            A = a;
            B = b;
            Length = length;
            IsBridge = isBridge;
        }
    }

    public struct GpsGuidance
    {
        public bool Valid;
        public string TargetNodeId;
        public MapLandmark TargetLandmark;
        public float TotalRoadDistanceMeters;
        public TurnDirection NextTurn;
        public float DistanceToTurnMeters;
        public List<int> NodePath;
        public float NearestRoadX;
        public float NearestRoadZ;
        public float OffRoadDistanceMeters;
    }

    /// <summary>
    /// Mạng đường liên vùng r6 (440x280m, 123,200 m², gấp 10.6 lần diện tích r5).
    /// Thuần C# (không phụ thuộc UnityEngine) để tái sử dụng cho 3D World, GPS dẫn đường, Minimap & QA unit tests.
    /// </summary>
    public sealed class PortTripRoadGraph
    {
        public const float MapMinX = -220f;
        public const float MapMaxX = 220f;
        public const float MapMinZ = -140f;
        public const float MapMaxZ = 140f;
        public const float RoadWidth = 14f;
        public const float RiverCenterZ = 56f;
        public const float RiverWidth = 22f;

        public readonly List<RoadNode> Nodes = new List<RoadNode>();
        public readonly List<RoadEdge> Edges = new List<RoadEdge>();
        readonly Dictionary<string, int> _idToIdx = new Dictionary<string, int>();
        readonly List<List<(int to, float len)>> _adj = new List<List<(int, float)>>();

        public PortTripRoadGraph()
        {
            // South Highway (z = -70): Orchard 1 approach <-> HQ Town <-> Orchard 2 approach
            AddNode("SW", -145f, -70f);
            AddNode("W_S", -95f, -70f);
            AddNode("HQ", 0f, -70f, MapLandmark.CompanyHQ);
            AddNode("E_S", 105f, -70f);
            AddNode("SE", 140f, -70f);

            // Two Durian Orchards
            AddNode("ORCH1", -145f, -20f, MapLandmark.Orchard1);
            AddNode("ORCH2", 140f, -25f, MapLandmark.Orchard2);

            // Mid-Valley Highway (z = 15): West <-> Packing/Inspection Hub <-> East
            AddNode("MW", -145f, 15f);
            AddNode("W_M", -95f, 15f, MapLandmark.None, true);
            AddNode("PACK", 0f, 15f, MapLandmark.PackingPlant, true);
            AddNode("E_M", 105f, 15f, MapLandmark.None, true);
            AddNode("ME", 140f, 15f);

            // North Coastal / Border Highway (z = 95): Seaport A <-> Bridges <-> Land Border B
            AddNode("PORT", -155f, 95f, MapLandmark.SeaportA);
            AddNode("W_N", -95f, 95f, MapLandmark.None, true);
            AddNode("C_N", 0f, 95f, MapLandmark.None, true);
            AddNode("E_N", 105f, 95f, MapLandmark.None, true);
            AddNode("BORDER", 165f, 95f, MapLandmark.LandBorderB);

            // South E-W
            AddEdge("SW", "W_S");
            AddEdge("W_S", "HQ");
            AddEdge("HQ", "E_S");
            AddEdge("E_S", "SE");

            // Mid E-W
            AddEdge("MW", "W_M");
            AddEdge("W_M", "PACK");
            AddEdge("PACK", "E_M");
            AddEdge("E_M", "ME");

            // North E-W
            AddEdge("PORT", "W_N");
            AddEdge("W_N", "C_N");
            AddEdge("C_N", "E_N");
            AddEdge("E_N", "BORDER");

            // West Loop N-S (through Orchard 1)
            AddEdge("SW", "ORCH1");
            AddEdge("ORCH1", "MW");

            // Inner West Corridor + West Bridge
            AddEdge("W_S", "W_M");
            AddEdge("W_M", "W_N", isBridge: true);

            // Central Spine (HQ -> Packing -> Central Bridge)
            AddEdge("HQ", "PACK");
            AddEdge("PACK", "C_N", isBridge: true);

            // Inner East Corridor + East Bridge
            AddEdge("E_S", "E_M");
            AddEdge("E_M", "E_N", isBridge: true);

            // East Loop N-S (through Orchard 2)
            AddEdge("SE", "ORCH2");
            AddEdge("ORCH2", "ME");
        }

        int AddNode(string id, float x, float z, MapLandmark lm = MapLandmark.None, bool bridge = false)
        {
            int idx = Nodes.Count;
            Nodes.Add(new RoadNode(id, x, z, lm, bridge));
            _idToIdx[id] = idx;
            _adj.Add(new List<(int, float)>());
            return idx;
        }

        void AddEdge(string idA, string idB, bool isBridge = false)
        {
            int a = _idToIdx[idA];
            int b = _idToIdx[idB];
            float dx = Nodes[b].X - Nodes[a].X;
            float dz = Nodes[b].Z - Nodes[a].Z;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            Edges.Add(new RoadEdge(a, b, len, isBridge));
            _adj[a].Add((b, len));
            _adj[b].Add((a, len));
        }

        public int GetNodeIndex(string id) => _idToIdx.TryGetValue(id, out int idx) ? idx : -1;

        public RoadNode GetNode(string id) => Nodes[_idToIdx[id]];

        public static string NodeIdForLandmark(MapLandmark lm)
        {
            switch (lm)
            {
                case MapLandmark.CompanyHQ: return "HQ";
                case MapLandmark.Orchard1: return "ORCH1";
                case MapLandmark.Orchard2: return "ORCH2";
                case MapLandmark.PackingPlant: return "PACK";
                case MapLandmark.SeaportA: return "PORT";
                case MapLandmark.LandBorderB: return "BORDER";
                default: return "HQ";
            }
        }

        public (float x, float z, float dist, int edgeIdx, float t) ProjectOntoNearestEdge(float px, float pz)
        {
            float bestDist = float.MaxValue;
            float bx = 0f, bz = 0f, bt = 0f;
            int bEdge = 0;

            for (int i = 0; i < Edges.Count; i++)
            {
                var e = Edges[i];
                var a = Nodes[e.A];
                var b = Nodes[e.B];
                float dx = b.X - a.X;
                float dz = b.Z - a.Z;
                float lenSq = dx * dx + dz * dz;
                float t = lenSq > 1e-4f ? Clamp01(((px - a.X) * dx + (pz - a.Z) * dz) / lenSq) : 0f;
                float cx = a.X + dx * t;
                float cz = a.Z + dz * t;
                float d = (float)Math.Sqrt((px - cx) * (px - cx) + (pz - cz) * (pz - cz));
                if (d < bestDist)
                {
                    bestDist = d;
                    bx = cx;
                    bz = cz;
                    bEdge = i;
                    bt = t;
                }
            }
            return (bx, bz, bestDist, bEdge, bt);
        }

        public GpsGuidance ComputeGuidance(float px, float pz, float fwdX, float fwdZ, string targetNodeId)
        {
            var g = new GpsGuidance
            {
                TargetNodeId = targetNodeId,
                NodePath = new List<int>()
            };

            int targetIdx = GetNodeIndex(targetNodeId);
            if (targetIdx < 0) return g;

            var targetNode = Nodes[targetIdx];
            g.TargetLandmark = targetNode.Landmark;

            var proj = ProjectOntoNearestEdge(px, pz);
            g.NearestRoadX = proj.x;
            g.NearestRoadZ = proj.z;
            g.OffRoadDistanceMeters = proj.dist;

            var e = Edges[proj.edgeIdx];
            var pathFromA = FindShortestPath(e.A, targetIdx, out float distFromA);
            var pathFromB = FindShortestPath(e.B, targetIdx, out float distFromB);

            float dToA = Dist(proj.x, proj.z, Nodes[e.A].X, Nodes[e.A].Z);
            float dToB = Dist(proj.x, proj.z, Nodes[e.B].X, Nodes[e.B].Z);

            float totalA = dToA + distFromA;
            float totalB = dToB + distFromB;

            // Slight preference for continuing forward along current edge if nearly tied
            float fwdLen = (float)Math.Sqrt(fwdX * fwdX + fwdZ * fwdZ);
            if (fwdLen > 0.01f)
            {
                float fx = fwdX / fwdLen, fz = fwdZ / fwdLen;
                float dotA = DotUnit(fx, fz, Nodes[e.A].X - px, Nodes[e.A].Z - pz);
                float dotB = DotUnit(fx, fz, Nodes[e.B].X - px, Nodes[e.B].Z - pz);
                if (Math.Abs(totalA - totalB) < 25f)
                {
                    if (dotA > dotB + 0.3f) totalA -= 12f;
                    else if (dotB > dotA + 0.3f) totalB -= 12f;
                }
            }

            bool useA = totalA <= totalB;
            g.NodePath = useA ? pathFromA : pathFromB;
            g.TotalRoadDistanceMeters = useA ? (dToA + distFromA) : (dToB + distFromB);
            g.Valid = g.NodePath.Count > 0;

            float directDist = Dist(px, pz, targetNode.X, targetNode.Z);
            if (directDist < 12f)
            {
                g.NextTurn = TurnDirection.Arrive;
                g.DistanceToTurnMeters = directDist;
                return g;
            }

            // Compute next meaningful turn along the road graph path!
            g.NextTurn = TurnDirection.Straight;
            g.DistanceToTurnMeters = g.TotalRoadDistanceMeters;

            if (g.NodePath.Count >= 1)
            {
                // First check if truck is facing opposite the first node (U-turn warning!)
                var n0 = Nodes[g.NodePath[0]];
                if (fwdLen > 0.01f && Dist(px, pz, n0.X, n0.Z) > 8f)
                {
                    float dot0 = DotUnit(fwdX / fwdLen, fwdZ / fwdLen, n0.X - px, n0.Z - pz);
                    if (dot0 < -0.55f)
                    {
                        g.NextTurn = TurnDirection.UTurn;
                        g.DistanceToTurnMeters = 0f;
                        return g;
                    }
                }

                // Look ahead for the first non-collinear junction (> 25 deg angle change)
                float curX = proj.x, curZ = proj.z;
                float accumDist = 0f;
                for (int i = 0; i < g.NodePath.Count - 1; i++)
                {
                    var pNode = Nodes[g.NodePath[i]];
                    var nextNode = Nodes[g.NodePath[i + 1]];
                    float inDx = pNode.X - curX, inDz = pNode.Z - curZ;
                    float segLen = (float)Math.Sqrt(inDx * inDx + inDz * inDz);
                    accumDist += segLen;

                    if (segLen > 1f)
                    {
                        float outDx = nextNode.X - pNode.X, outDz = nextNode.Z - pNode.Z;
                        float ang = SignedAngleDeg(inDx, inDz, outDx, outDz);
                        if (Math.Abs(ang) > 28f)
                        {
                            // In Unity XZ (+Y up), positive clockwise angle = Right, negative = Left!
                            g.NextTurn = ang > 0f ? TurnDirection.TurnRight : TurnDirection.TurnLeft;
                            g.DistanceToTurnMeters = accumDist;
                            break;
                        }
                    }
                    curX = pNode.X;
                    curZ = pNode.Z;
                }
            }

            return g;
        }

        public List<int> FindShortestPath(int startIdx, int targetIdx, out float totalCost)
        {
            int n = Nodes.Count;
            var dist = new float[n];
            var prev = new int[n];
            var visited = new bool[n];
            for (int i = 0; i < n; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
            dist[startIdx] = 0f;

            for (int iter = 0; iter < n; iter++)
            {
                int u = -1;
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                    if (!visited[i] && dist[i] < best) { best = dist[i]; u = i; }
                if (u < 0 || u == targetIdx) break;
                visited[u] = true;

                foreach (var (to, len) in _adj[u])
                {
                    float nd = dist[u] + len;
                    if (nd < dist[to])
                    {
                        dist[to] = nd;
                        prev[to] = u;
                    }
                }
            }

            totalCost = dist[targetIdx];
            var path = new List<int>();
            if (totalCost >= float.MaxValue * 0.5f) return path;
            for (int cur = targetIdx; cur >= 0; cur = prev[cur]) path.Add(cur);
            path.Reverse();
            return path;
        }

        public float ComputeShortestRoadDistance(string idA, string idB)
        {
            int a = GetNodeIndex(idA);
            int b = GetNodeIndex(idB);
            if (a < 0 || b < 0) return -1f;
            FindShortestPath(a, b, out float cost);
            return cost;
        }

        static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
        static float Dist(float ax, float az, float bx, float bz) => (float)Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
        static float DotUnit(float fx, float fz, float dx, float dz)
        {
            float l = (float)Math.Sqrt(dx * dx + dz * dz);
            return l > 1e-4f ? (fx * dx + fz * dz) / l : 1f;
        }

        /// <summary>
        /// Signed turn angle on XZ plane viewed from +Y sky: > 0 = Turn Right (CW), < 0 = Turn Left (CCW).
        /// </summary>
        public static float SignedAngleDeg(float inX, float inZ, float outX, float outZ)
        {
            float l1 = (float)Math.Sqrt(inX * inX + inZ * inZ);
            float l2 = (float)Math.Sqrt(outX * outX + outZ * outZ);
            if (l1 < 1e-4f || l2 < 1e-4f) return 0f;
            float ax = inX / l1, az = inZ / l1;
            float bx = outX / l2, bz = outZ / l2;
            float dot = Math.Max(-1f, Math.Min(1f, ax * bx + az * bz));
            // In XZ (+X right, +Z forward): cross = az*bx - ax*bz > 0 means turning RIGHT!
            float cross = az * bx - ax * bz;
            return (float)(Math.Atan2(cross, dot) * (180.0 / Math.PI));
        }
    }
}
