using System;
using System.Collections.Generic;

namespace Game.PortTrip.Core
{
    public struct R7RoadNode
    {
        public readonly string Id;
        public readonly float X;
        public readonly float Z;
        public readonly R7HubId Hub;
        public readonly bool IsBridgeApproach;

        public R7RoadNode(string id, float x, float z, R7HubId hub = R7HubId.None, bool isBridgeApproach = false)
        {
            Id = id;
            X = x;
            Z = z;
            Hub = hub;
            IsBridgeApproach = isBridgeApproach;
        }
    }

    public struct R7RoadEdge
    {
        public readonly int A;
        public readonly int B;
        public readonly float Length;
        public readonly bool IsBridge;

        public R7RoadEdge(int a, int b, float length, bool isBridge)
        {
            A = a;
            B = b;
            Length = length;
            IsBridge = isBridge;
        }
    }

    public struct R7HubBay
    {
        public readonly R7HubId Hub;
        public readonly float CenterX;
        public readonly float CenterZ;
        public readonly float SizeX;
        public readonly float SizeZ;
        public readonly bool IsOffRoadBay;

        public R7HubBay(R7HubId hub, float cx, float cz, float sx, float sz, bool offRoad)
        {
            Hub = hub;
            CenterX = cx;
            CenterZ = cz;
            SizeX = sx;
            SizeZ = sz;
            IsOffRoadBay = offRoad;
        }
    }

    public struct R7GpsGuidance
    {
        public bool Valid;
        public string TargetNodeId;
        public R7HubId TargetHub;
        public float TargetBayX;
        public float TargetBayZ;
        public float TotalRoadDistanceMeters;
        public TurnDirection NextTurn;
        public float DistanceToTurnMeters;
        public List<int> NodePath;
        public float NearestRoadX;
        public float NearestRoadZ;
        public float OffRoadDistanceMeters;
    }

    /// <summary>
    /// 7-Hub international export regional road network (500m x 340m, river + 3 bridges).
    /// Pure C# shared across 3D World, GPS ribbon, Truck bounds clamping, Minimap and QA.
    /// </summary>
    public sealed class PortTripR7RoadGraph
    {
        public const float MapMinX = -250f;
        public const float MapMaxX = 250f;
        public const float MapMinZ = -170f;
        public const float MapMaxZ = 170f;
        public const float RoadWidth = 14f;
        public const float RiverCenterZ = 22f;
        public const float RiverWidth = 22f;

        public readonly List<R7RoadNode> Nodes = new List<R7RoadNode>();
        public readonly List<R7RoadEdge> Edges = new List<R7RoadEdge>();
        public readonly HashSet<int> BlockedEdges = new HashSet<int>();
        readonly Dictionary<string, int> _idToIdx = new Dictionary<string, int>();
        readonly List<List<(int to, float len, int edgeIdx)>> _adj = new List<List<(int, float, int)>>();

        public PortTripR7RoadGraph()
        {
            // South Trade Highway (z = -100): West -> Bank -> HQ -> East
            AddNode("SW", -180f, -100f);
            AddNode("BANK", -95f, -100f, R7HubId.Bank);
            AddNode("HQ", 0f, -100f, R7HubId.HQ);
            AddNode("E_S", 105f, -100f);
            AddNode("SE", 175f, -100f);

            // Agro-Zones & Mid-South Processing Highway (z = -10)
            AddNode("AGRO_A", -180f, -35f, R7HubId.AgroA);
            AddNode("AGRO_B", 175f, -35f, R7HubId.AgroB);

            AddNode("MW", -180f, -10f);
            AddNode("W_M", -95f, -10f, R7HubId.None, true);
            AddNode("PACK", 0f, -10f, R7HubId.Packing, true);
            AddNode("E_M", 105f, -10f, R7HubId.None, true);
            AddNode("ME", 175f, -10f);

            // River sits at z = 11 .. 33 (center = 22, width = 22m)
            // North Bank Customs Highway (z = 55)
            AddNode("W_N", -95f, 55f, R7HubId.None, true);
            AddNode("CUSTOMS", 0f, 55f, R7HubId.Customs, true);
            AddNode("E_N", 105f, 55f, R7HubId.None, true);

            // Far North International Port & Border Corridor (z = 115)
            AddNode("PORT_A", -185f, 115f, R7HubId.SeaportA);
            AddNode("NW", -95f, 115f);
            AddNode("CN", 0f, 115f);
            AddNode("NE", 105f, 115f);
            AddNode("BORDER_B", 190f, 115f, R7HubId.LandPortB);

            // South E-W
            AddEdge("SW", "BANK");
            AddEdge("BANK", "HQ");
            AddEdge("HQ", "E_S");
            AddEdge("E_S", "SE");

            // Mid-South E-W
            AddEdge("MW", "W_M");
            AddEdge("W_M", "PACK");
            AddEdge("PACK", "E_M");
            AddEdge("E_M", "ME");

            // North Bank E-W (Customs row)
            AddEdge("W_N", "CUSTOMS");
            AddEdge("CUSTOMS", "E_N");

            // Far North E-W (Port A <-> Land Port B)
            AddEdge("PORT_A", "NW");
            AddEdge("NW", "CN");
            AddEdge("CN", "NE");
            AddEdge("NE", "BORDER_B");

            // West outer loop through Agro A
            AddEdge("SW", "AGRO_A");
            AddEdge("AGRO_A", "MW");

            // West bridge spine (Bank -> W_M -> Bridge -> W_N -> NW)
            AddEdge("BANK", "W_M");
            AddEdge("W_M", "W_N", isBridge: true);
            AddEdge("W_N", "NW");

            // Central cable-stayed bridge spine (HQ -> Pack -> Bridge -> Customs -> CN)
            AddEdge("HQ", "PACK");
            AddEdge("PACK", "CUSTOMS", isBridge: true);
            AddEdge("CUSTOMS", "CN");

            // East bridge spine (E_S -> E_M -> Bridge -> E_N -> NE)
            AddEdge("E_S", "E_M");
            AddEdge("E_M", "E_N", isBridge: true);
            AddEdge("E_N", "NE");

            // East outer loop through Agro B
            AddEdge("SE", "AGRO_B");
            AddEdge("AGRO_B", "ME");
        }

        int AddNode(string id, float x, float z, R7HubId hub = R7HubId.None, bool bridge = false)
        {
            int idx = Nodes.Count;
            Nodes.Add(new R7RoadNode(id, x, z, hub, bridge));
            _idToIdx[id] = idx;
            _adj.Add(new List<(int, float, int)>());
            return idx;
        }

        void AddEdge(string idA, string idB, bool isBridge = false)
        {
            int a = _idToIdx[idA];
            int b = _idToIdx[idB];
            float dx = Nodes[b].X - Nodes[a].X;
            float dz = Nodes[b].Z - Nodes[a].Z;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            int edgeIdx = Edges.Count;
            Edges.Add(new R7RoadEdge(a, b, len, isBridge));
            _adj[a].Add((b, len, edgeIdx));
            _adj[b].Add((a, len, edgeIdx));
        }

        public int FindEdgeIndex(string idA, string idB)
        {
            int a = GetNodeIndex(idA);
            int b = GetNodeIndex(idB);
            if (a < 0 || b < 0) return -1;
            for (int i = 0; i < Edges.Count; i++)
            {
                var e = Edges[i];
                if ((e.A == a && e.B == b) || (e.A == b && e.B == a)) return i;
            }
            return -1;
        }

        public bool SetEdgeBlocked(string idA, string idB, bool blocked)
        {
            int idx = FindEdgeIndex(idA, idB);
            if (idx < 0) return false;
            if (blocked) BlockedEdges.Add(idx);
            else BlockedEdges.Remove(idx);
            return true;
        }

        public void ClearBlockedEdges() => BlockedEdges.Clear();

        public int GetNodeIndex(string id) => _idToIdx.TryGetValue(id, out int idx) ? idx : -1;
        public R7RoadNode GetNode(string id) => Nodes[_idToIdx[id]];

        public static string NodeIdForHub(R7HubId hub)
        {
            switch (hub)
            {
                case R7HubId.HQ: return "HQ";
                case R7HubId.Bank: return "BANK";
                case R7HubId.AgroA: return "AGRO_A";
                case R7HubId.AgroB: return "AGRO_B";
                case R7HubId.Packing: return "PACK";
                case R7HubId.Customs: return "CUSTOMS";
                case R7HubId.SeaportA: return "PORT_A";
                case R7HubId.LandPortB: return "BORDER_B";
                default: return "HQ";
            }
        }

        public static R7HubBay GetHubBay(R7HubId hub)
        {
            switch (hub)
            {
                case R7HubId.HQ: return new R7HubBay(R7HubId.HQ, 0f, -111.5f, 16f, 7.5f, true);
                case R7HubId.Bank: return new R7HubBay(R7HubId.Bank, -95f, -111.2f, 18f, 9.0f, true);
                case R7HubId.AgroA: return new R7HubBay(R7HubId.AgroA, -190.5f, -35f, 9.0f, 16f, true);
                case R7HubId.AgroB: return new R7HubBay(R7HubId.AgroB, 185.5f, -35f, 9.0f, 16f, true);
                case R7HubId.Packing: return new R7HubBay(R7HubId.Packing, -24.5f, -20.5f, 16f, 9.0f, true);
                case R7HubId.Customs: return new R7HubBay(R7HubId.Customs, 23.0f, 65.5f, 18f, 9.0f, true);
                case R7HubId.SeaportA: return new R7HubBay(R7HubId.SeaportA, -185f, 115f, 14f, 12f, false);
                case R7HubId.LandPortB: return new R7HubBay(R7HubId.LandPortB, 190f, 115f, 14f, 12f, false);
                default: return new R7HubBay(R7HubId.HQ, 0f, -111.5f, 16f, 7.5f, true);
            }
        }

        public static (float x, float z, float yawDeg) GetDefaultSpawnPose() => (-21.0f, -96.8f, -90.0f);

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

        public R7GpsGuidance ComputeGuidance(float px, float pz, float fwdX, float fwdZ, string targetNodeId)
        {
            var g = new R7GpsGuidance { TargetNodeId = targetNodeId, NodePath = new List<int>() };
            int targetIdx = GetNodeIndex(targetNodeId);
            if (targetIdx < 0) return g;

            var targetNode = Nodes[targetIdx];
            g.TargetHub = targetNode.Hub;
            var bay = GetHubBay(targetNode.Hub);
            g.TargetBayX = bay.CenterX;
            g.TargetBayZ = bay.CenterZ;

            var proj = ProjectOntoNearestEdge(px, pz);
            g.NearestRoadX = proj.x;
            g.NearestRoadZ = proj.z;
            g.OffRoadDistanceMeters = proj.dist;

            var e = Edges[proj.edgeIdx];
            bool edgeBlocked = BlockedEdges.Contains(proj.edgeIdx);
            var pathFromA = FindShortestPath(e.A, targetIdx, out float distFromA, BlockedEdges);
            var pathFromB = FindShortestPath(e.B, targetIdx, out float distFromB, BlockedEdges);

            float dToA = edgeBlocked ? float.MaxValue * 0.25f : Dist(proj.x, proj.z, Nodes[e.A].X, Nodes[e.A].Z);
            float dToB = edgeBlocked ? float.MaxValue * 0.25f : Dist(proj.x, proj.z, Nodes[e.B].X, Nodes[e.B].Z);
            if (edgeBlocked)
            {
                // Allow escaping off the currently occupied blocked edge back to the nearer end node
                dToA = Dist(proj.x, proj.z, Nodes[e.A].X, Nodes[e.A].Z);
                dToB = Dist(proj.x, proj.z, Nodes[e.B].X, Nodes[e.B].Z);
            }

            bool reachableA = pathFromA.Count > 0;
            bool reachableB = pathFromB.Count > 0;
            if (!reachableA && !reachableB)
            {
                g.Valid = false;
                g.NodePath = new List<int>();
                g.TotalRoadDistanceMeters = -1f;
                return g;
            }

            float totalA = reachableA ? (dToA + distFromA) : float.MaxValue;
            float totalB = reachableB ? (dToB + distFromB) : float.MaxValue;

            float fwdLen = (float)Math.Sqrt(fwdX * fwdX + fwdZ * fwdZ);
            if (fwdLen > 0.01f && reachableA && reachableB)
            {
                float fx = fwdX / fwdLen, fz = fwdZ / fwdLen;
                float dotA = DotUnit(fx, fz, Nodes[e.A].X - px, Nodes[e.A].Z - pz);
                float dotB = DotUnit(fx, fz, Nodes[e.B].X - px, Nodes[e.B].Z - pz);
                if (Math.Abs(totalA - totalB) < 28f)
                {
                    if (dotA > dotB + 0.3f) totalA -= 12f;
                    else if (dotB > dotA + 0.3f) totalB -= 12f;
                }
            }

            bool useA = totalA <= totalB;
            g.NodePath = useA ? pathFromA : pathFromB;
            g.TotalRoadDistanceMeters = useA ? (dToA + distFromA) : (dToB + distFromB);
            g.Valid = g.NodePath.Count > 0;

            float directDist = Dist(px, pz, bay.CenterX, bay.CenterZ);
            if (directDist < 12f)
            {
                g.NextTurn = TurnDirection.Arrive;
                g.DistanceToTurnMeters = directDist;
                return g;
            }

            g.NextTurn = TurnDirection.Straight;
            g.DistanceToTurnMeters = g.TotalRoadDistanceMeters;

            if (g.NodePath.Count >= 1)
            {
                var n0 = Nodes[g.NodePath[0]];
                if (fwdLen > 0.01f && Dist(px, pz, n0.X, n0.Z) > 9f)
                {
                    float dot0 = DotUnit(fwdX / fwdLen, fwdZ / fwdLen, n0.X - px, n0.Z - pz);
                    if (dot0 < -0.55f)
                    {
                        g.NextTurn = TurnDirection.UTurn;
                        g.DistanceToTurnMeters = 0f;
                        return g;
                    }
                }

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
                        float ang = PortTripRoadGraph.SignedAngleDeg(inDx, inDz, outDx, outDz);
                        if (Math.Abs(ang) > 28f)
                        {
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
            return FindShortestPath(startIdx, targetIdx, out totalCost, BlockedEdges);
        }

        public List<int> FindShortestPath(int startIdx, int targetIdx, out float totalCost, ISet<int> blockedEdges)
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

                foreach (var (to, len, edgeIdx) in _adj[u])
                {
                    if (blockedEdges != null && blockedEdges.Contains(edgeIdx)) continue;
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
    }
}
