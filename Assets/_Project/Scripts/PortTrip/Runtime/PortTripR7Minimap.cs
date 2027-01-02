using System.Collections.Generic;
using Game.PortTrip.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// 7-Hub interactive minimap and full-screen M overview map driven strictly by PortTripR7RoadGraph.
    /// Supports Heading-Up and North-Up with upright horizontal collision-free hub labels,
    /// snug dynamic pill widths, subtle leader ticks, and safe obstacle avoidance around dots,
    /// the truck arrow, and the N compass badge at every rotation angle (0/45/90/180/270 deg).
    /// </summary>
    public sealed class PortTripR7Minimap : MaskableGraphic
    {
        public PortTripR7RoadGraph Graph;
        public R7GpsGuidance Guidance;
        public Vector3 TruckPos;
        public Vector3 TruckForward = Vector3.forward;
        public bool IsCompact = true;
        public bool HeadingUp = true;

        TMP_FontAsset _font;
        readonly List<GameObject> _pillPool = new List<GameObject>();
        readonly List<Image> _pillBgPool = new List<Image>();
        readonly List<TextMeshProUGUI> _pillTextPool = new List<TextMeshProUGUI>();
        GameObject _northPill;
        TextMeshProUGUI _northText;

        struct LeaderLine
        {
            public Vector2 DotPos;
            public Vector2 PillCenter;
            public Vector2 PillSize;
            public Color Color;
        }

        readonly List<LeaderLine> _leaders = new List<LeaderLine>();
        bool _refreshingLayout;

        // Compact heading-up zoom radius in world meters
        const float CompactWorldRadius = 155f;

        // Hub label placement priority: tightest central cluster first so they claim clean spots
        static int HubPriority(R7HubId hub) => hub switch
        {
            R7HubId.Packing => 0,
            R7HubId.Customs => 1,
            R7HubId.HQ => 2,
            R7HubId.Bank => 3,
            R7HubId.AgroA => 4,
            R7HubId.AgroB => 5,
            R7HubId.SeaportA => 6,
            R7HubId.LandPortB => 7,
            _ => 9
        };

        public void SetState(PortTripR7RoadGraph graph, R7GpsGuidance guidance, Vector3 truckPos, Vector3 truckFwd, TMP_FontAsset font, bool compact, bool headingUp = true)
        {
            Graph = graph;
            Guidance = guidance;
            TruckPos = truckPos;
            TruckForward = truckFwd;
            _font = font;
            IsCompact = compact;
            HeadingUp = headingUp;
            RefreshLabels();
            SetVerticesDirty();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (_refreshingLayout || Graph == null || _font == null) return;
            RefreshLabels();
            SetVerticesDirty();
        }

        Vector2 HeadingForward2D()
        {
            Vector2 f = new Vector2(TruckForward.x, TruckForward.z);
            if (f.sqrMagnitude < 0.001f) return Vector2.up;
            return f.normalized;
        }

        float ComputeFullHeadingScale(Rect r, Vector2 f, Vector2 rt, Vector2 mapCenter)
        {
            float maxAbsR = 1f, maxAbsF = 1f;
            if (Graph != null)
            {
                foreach (var n in Graph.Nodes)
                {
                    Vector2 d = new Vector2(n.X - mapCenter.x, n.Z - mapCenter.y);
                    maxAbsR = Mathf.Max(maxAbsR, Mathf.Abs(Vector2.Dot(d, rt)));
                    maxAbsF = Mathf.Max(maxAbsF, Mathf.Abs(Vector2.Dot(d, f)));
                }
            }
            float availW = Mathf.Max(140f, r.width - 280f);
            float availH = Mathf.Max(120f, r.height - 140f);
            float s = Mathf.Min(availW / (2f * maxAbsR), availH / (2f * maxAbsF));
            return Mathf.Clamp(s, 0.72f, 2.05f);
        }

        Vector2 MapWorld(float wx, float wz, Rect r)
        {
            if (HeadingUp)
            {
                Vector2 f = HeadingForward2D();
                Vector2 rt = new Vector2(f.y, -f.x);
                if (IsCompact)
                {
                    Vector2 d = new Vector2(wx - TruckPos.x, wz - TruckPos.z);
                    float localRight = Vector2.Dot(d, rt);
                    float localFwd = Vector2.Dot(d, f);
                    float scale = (Mathf.Min(r.width, r.height) * 0.58f) / CompactWorldRadius;
                    Vector2 origin = new Vector2(r.center.x, r.yMin + r.height * 0.34f);
                    return new Vector2(origin.x + localRight * scale, origin.y + localFwd * scale);
                }
                else
                {
                    // Full M Heading-Up dynamically fits all 7 hubs comfortably at any rotation angle!
                    Vector2 mapCenter = new Vector2(2.5f, 7.5f);
                    Vector2 d = new Vector2(wx - mapCenter.x, wz - mapCenter.y);
                    float localRight = Vector2.Dot(d, rt);
                    float localFwd = Vector2.Dot(d, f);
                    float scale = ComputeFullHeadingScale(r, f, rt, mapCenter);
                    return new Vector2(r.center.x + localRight * scale, r.center.y + localFwd * scale);
                }
            }
            float padX = IsCompact ? 26f : 110f;
            float padY = IsCompact ? 22f : 62f;
            float u = Mathf.InverseLerp(PortTripR7RoadGraph.MapMinX, PortTripR7RoadGraph.MapMaxX, wx);
            float v = Mathf.InverseLerp(PortTripR7RoadGraph.MapMinZ, PortTripR7RoadGraph.MapMaxZ, wz);
            return new Vector2(r.xMin + padX + u * (r.width - padX * 2f), r.yMin + padY + v * (r.height - padY * 2f));
        }

        Vector2 ComputeNorthBadgePos(Rect r)
        {
            Vector2 f = HeadingForward2D();
            Vector2 rt = new Vector2(f.y, -f.x);
            Vector2 northDir = new Vector2(Vector2.Dot(Vector2.up, rt), Vector2.Dot(Vector2.up, f));
            if (northDir.sqrMagnitude < 0.001f) northDir = Vector2.up;
            northDir.Normalize();
            if (IsCompact)
            {
                // Project N onto compact minimap rim with generous margin so it never crowds C/O Hall pills
                float rx = (r.width * 0.5f) - 12f;
                float ry = (r.height * 0.5f) - 12f;
                float tx = Mathf.Abs(northDir.x) > 0.001f ? rx / Mathf.Abs(northDir.x) : float.MaxValue;
                float ty = Mathf.Abs(northDir.y) > 0.001f ? ry / Mathf.Abs(northDir.y) : float.MaxValue;
                Vector2 np = r.center + northDir * Mathf.Min(tx, ty);
                return ClampToRect(np, r, 11f, 11f);
            }
            else
            {
                // Place N compass cleanly along top-left/perimeter lane away from center cluster
                float rx = (r.width * 0.5f) - 28f;
                float ry = (r.height * 0.5f) - 26f;
                float tx = Mathf.Abs(northDir.x) > 0.001f ? rx / Mathf.Abs(northDir.x) : float.MaxValue;
                float ty = Mathf.Abs(northDir.y) > 0.001f ? ry / Mathf.Abs(northDir.y) : float.MaxValue;
                Vector2 np = r.center + northDir * Mathf.Min(tx, ty);
                return ClampToRect(np, r, 22f, 22f);
            }
        }

        static Vector2 ClampToRect(Vector2 p, Rect r, float mx, float my)
        {
            return new Vector2(
                Mathf.Clamp(p.x, r.xMin + mx, r.xMax - mx),
                Mathf.Clamp(p.y, r.yMin + my, r.yMax - my));
        }

        static Rect MakeCenteredRect(Vector2 center, float w, float h) =>
            new Rect(center.x - w * 0.5f, center.y - h * 0.5f, w, h);

        static Rect ExpandRect(Rect a, float pad) =>
            new Rect(a.xMin - pad, a.yMin - pad, a.width + pad * 2f, a.height + pad * 2f);

        static float OverlapArea(Rect a, Rect b)
        {
            float ox = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
            float oy = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return (ox > 0f && oy > 0f) ? ox * oy : 0f;
        }

        static Vector2 ClosestPointOnRect(Rect rect, Vector2 p) =>
            new Vector2(Mathf.Clamp(p.x, rect.xMin, rect.xMax), Mathf.Clamp(p.y, rect.yMin, rect.yMax));

        void AddWorldQuad(VertexHelper vh, float x0, float z0, float x1, float z1, Rect r, Color col)
        {
            Vector2 p0 = MapWorld(x0, z0, r);
            Vector2 p1 = MapWorld(x0, z1, r);
            Vector2 p2 = MapWorld(x1, z1, r);
            Vector2 p3 = MapWorld(x1, z0, r);
            int i = vh.currentVertCount;
            vh.AddVert(p0, col, Vector2.zero);
            vh.AddVert(p1, col, Vector2.zero);
            vh.AddVert(p2, col, Vector2.zero);
            vh.AddVert(p3, col, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (Graph == null) return;
            var r = rectTransform.rect;

            // Land backdrop
            AddRect(vh, r.xMin, r.yMin, r.xMax, r.yMax, new Color(0.84f, 0.90f, 0.80f, 0.97f));

            // Northern Ocean (z > 128) — rotates smoothly in Heading-Up mode!
            AddWorldQuad(vh, -460f, 128f, 460f, 420f, r, new Color(0.18f, 0.62f, 0.78f, 0.95f));

            // East-West River (z = 11..33)
            float rz0 = PortTripR7RoadGraph.RiverCenterZ - PortTripR7RoadGraph.RiverWidth * 0.5f;
            float rz1 = PortTripR7RoadGraph.RiverCenterZ + PortTripR7RoadGraph.RiverWidth * 0.5f;
            AddWorldQuad(vh, -460f, rz0, 460f, rz1, r, new Color(0.20f, 0.68f, 0.82f, 0.95f));

            // Limestone hills NE behind Land Port B
            AddWorldQuad(vh, 145f, 126f, 380f, 260f, r, new Color(0.45f, 0.55f, 0.48f, 0.90f));

            // Road network
            float roadThick = IsCompact ? 5.8f : 11f;
            float bridgeThick = IsCompact ? 7.8f : 15f;
            foreach (var e in Graph.Edges)
            {
                var na = Graph.Nodes[e.A];
                var nb = Graph.Nodes[e.B];
                Vector2 a = MapWorld(na.X, na.Z, r);
                Vector2 b = MapWorld(nb.X, nb.Z, r);
                if (e.IsBridge) AddLine(vh, a, b, bridgeThick, new Color(0.76f, 0.68f, 0.50f, 1f));
                AddLine(vh, a, b, roadThick, new Color(0.24f, 0.28f, 0.32f, 1f));
            }

            // Active GPS route ribbon
            if (Guidance.Valid && Guidance.NodePath != null && Guidance.NodePath.Count > 0)
            {
                Color routeCol = new Color(1.0f, 0.76f, 0.10f, 0.98f);
                float routeThick = IsCompact ? 3.8f : 6.0f;
                Vector2 prev = MapWorld(TruckPos.x, TruckPos.z, r);
                Vector2 snap = MapWorld(Guidance.NearestRoadX, Guidance.NearestRoadZ, r);
                if (Vector2.Distance(prev, snap) > 2f)
                    AddLine(vh, prev, snap, routeThick * 0.75f, new Color(1f, 0.42f, 0.14f, 0.9f));
                prev = snap;
                foreach (int ni in Guidance.NodePath)
                {
                    var nn = Graph.Nodes[ni];
                    Vector2 p = MapWorld(nn.X, nn.Z, r);
                    AddLine(vh, prev, p, routeThick, routeCol);
                    prev = p;
                }
                if (Guidance.TargetHub != R7HubId.None)
                {
                    Vector2 bayPt = MapWorld(Guidance.TargetBayX, Guidance.TargetBayZ, r);
                    if (Vector2.Distance(prev, bayPt) > 1.0f)
                        AddLine(vh, prev, bayPt, routeThick, routeCol);
                }
            }

            // Subtle leader ticks linking offset label pills back to their exact hub marker
            float dotR = IsCompact ? 5.2f : 9.5f;
            foreach (var ld in _leaders)
            {
                var pr = MakeCenteredRect(ld.PillCenter, ld.PillSize.x, ld.PillSize.y);
                Vector2 edgePt = ClosestPointOnRect(pr, ld.DotPos);
                if (Vector2.Distance(ld.DotPos, edgePt) > dotR + 5f)
                    AddLine(vh, ld.DotPos, edgePt, IsCompact ? 1.2f : 1.8f, ld.Color);
            }

            // Hub markers anchored to separated off-road loading bays (consistent with 3D beacon & GPS!)
            foreach (var node in Graph.Nodes)
            {
                if (node.Hub == R7HubId.None) continue;
                var bay = PortTripR7RoadGraph.GetHubBay(node.Hub);
                Vector2 p = MapWorld(bay.CenterX, bay.CenterZ, r);
                if (IsCompact && !r.Contains(p))
                {
                    if (node.Hub != Guidance.TargetHub) continue;
                    p = ClampToRect(p, r, 10f, 10f);
                }
                Color col = HubColor(node.Hub);
                if (node.Hub == Guidance.TargetHub)
                    AddDot(vh, p, dotR + (IsCompact ? 3.2f : 5.5f), new Color(1.0f, 0.86f, 0.16f, 0.96f));
                AddDot(vh, p, dotR, col);
            }

            // Player truck directional triangle: ALWAYS straight UP when HeadingUp is active!
            Vector2 tp = MapWorld(TruckPos.x, TruckPos.z, r);
            Vector2 tf = HeadingUp ? Vector2.up : HeadingForward2D();
            Vector2 tr = new Vector2(tf.y, -tf.x);
            float sz = IsCompact ? 8.2f : 13.5f;
            AddTri(vh, tp + tf * sz, tp - tf * (sz * 0.65f) - tr * (sz * 0.65f), tp - tf * (sz * 0.65f) + tr * (sz * 0.65f), new Color(0.96f, 0.22f, 0.16f));
        }

        static Color HubColor(R7HubId hub) => hub switch
        {
            R7HubId.HQ => new Color(0.10f, 0.44f, 0.88f),
            R7HubId.Bank => new Color(0.38f, 0.28f, 0.78f),
            R7HubId.AgroA => new Color(0.92f, 0.68f, 0.12f),
            R7HubId.AgroB => new Color(0.88f, 0.42f, 0.10f),
            R7HubId.Packing => new Color(0.06f, 0.60f, 0.52f),
            R7HubId.Customs => new Color(0.28f, 0.34f, 0.44f),
            R7HubId.SeaportA => new Color(0.08f, 0.58f, 0.36f),
            R7HubId.LandPortB => new Color(0.84f, 0.22f, 0.18f),
            _ => Color.white
        };

        void EnsurePoolSize(int count)
        {
            while (_pillPool.Count < count)
            {
                var pill = PortTripUiTheme.Panel(transform, $"Pill_{_pillPool.Count}", new Color(1f, 0.99f, 0.95f, 0.94f), false, false);
                var prt = pill.GetComponent<RectTransform>();
                prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
                var lbl = PortTripUiTheme.Label(pill.transform, _font, "", 11.5f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
                lbl.enableWordWrapping = false;
                lbl.overflowMode = TextOverflowModes.Overflow;
                PortTripUiTheme.Stretch(lbl.gameObject, 2f);
                _pillPool.Add(pill);
                _pillBgPool.Add(pill.GetComponent<Image>());
                _pillTextPool.Add(lbl);
            }
            for (int i = 0; i < _pillPool.Count; i++)
                _pillPool[i].SetActive(false);
        }

        void EnsureNorthPill()
        {
            if (_northPill != null) return;
            _northPill = PortTripUiTheme.Panel(transform, "NorthIndicator", new Color(0.08f, 0.25f, 0.52f, 0.94f), false, false);
            var nrt = _northPill.GetComponent<RectTransform>();
            nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0.5f);
            _northText = PortTripUiTheme.Label(_northPill.transform, _font, "N", 13f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, false);
            PortTripUiTheme.Stretch(_northText.gameObject, 0f);
        }

        void RefreshLabels()
        {
            if (_refreshingLayout) return;
            _refreshingLayout = true;
            try
            {
                _leaders.Clear();
                if (Graph == null || _font == null)
                {
                    foreach (var p in _pillPool) if (p != null) p.SetActive(false);
                    if (_northPill != null) _northPill.SetActive(false);
                    return;
                }
                var r = rectTransform.rect;
                if (r.width < 80f || r.height < 60f) return;

                // Collect visible hubs (positioned at separated bay centers matching 3D beacon & triggers!)
                var items = new List<(R7RoadNode node, Vector2 dotPos, bool isTarget)>();
                foreach (var node in Graph.Nodes)
                {
                    if (node.Hub == R7HubId.None) continue;
                    var bay = PortTripR7RoadGraph.GetHubBay(node.Hub);
                    Vector2 raw = MapWorld(bay.CenterX, bay.CenterZ, r);
                    bool inside = r.Contains(raw);
                    if (IsCompact && !inside && node.Hub != Guidance.TargetHub) continue;
                    Vector2 p = IsCompact ? ClampToRect(raw, r, 10f, 10f) : raw;
                    items.Add((node, p, node.Hub == Guidance.TargetHub));
                }

                // Order tightest central cluster first so they claim crisp non-overlapping lanes
                items.Sort((a, b) => HubPriority(a.node.Hub).CompareTo(HubPriority(b.node.Hub)));

                EnsurePoolSize(items.Count);

                // Fixed obstacle rects: every hub dot, truck arrow, and N badge
                var fixedObstacles = new List<Rect>();
                float dotClear = IsCompact ? 9f : 15f;
                foreach (var it in items)
                    fixedObstacles.Add(MakeCenteredRect(it.dotPos, dotClear * 2f, dotClear * 2f));

                Vector2 tp = MapWorld(TruckPos.x, TruckPos.z, r);
                if (r.Contains(tp) || !IsCompact)
                {
                    float truckClear = IsCompact ? 13f : 22f;
                    fixedObstacles.Add(MakeCenteredRect(tp, truckClear * 2f, truckClear * 2f));
                }

                // Upright "N" compass pill on Heading-Up minimap & full map
                if (HeadingUp)
                {
                    EnsureNorthPill();
                    _northPill.SetActive(true);
                    float ns = IsCompact ? 16f : 26f;
                    Vector2 np = ComputeNorthBadgePos(r);
                    var nrt = _northPill.GetComponent<RectTransform>();
                    nrt.sizeDelta = new Vector2(ns, ns);
                    nrt.anchoredPosition = np;
                    _northText.font = _font;
                    _northText.fontSize = IsCompact ? 9.5f : 14f;
                    _northPill.transform.SetAsLastSibling();
                    fixedObstacles.Add(MakeCenteredRect(np, ns + (IsCompact ? 9f : 10f), ns + (IsCompact ? 9f : 10f)));
                }
                else if (_northPill != null)
                {
                    _northPill.SetActive(false);
                }

                var placedPillRects = new List<Rect>();
                float fontSize = IsCompact ? 8.2f : 11.4f;
                float pillH = IsCompact ? 15f : 24f;
                float padX = IsCompact ? 8f : 16f;
                float margin = IsCompact ? 3f : 8f;
                float minGap = IsCompact ? 2f : 6f;

                for (int idx = 0; idx < items.Count; idx++)
                {
                    var it = items[idx];
                    string txt = PortTripR7Loc.HubName(it.node.Hub, shortName: IsCompact);
                    var pill = _pillPool[idx];
                    var img = _pillBgPool[idx];
                    var lbl = _pillTextPool[idx];
                    pill.name = $"Pill_{it.node.Id}";
                    pill.SetActive(true);

                    img.color = it.isTarget
                        ? new Color(1f, 0.94f, 0.65f, 0.97f)
                        : new Color(1f, 0.99f, 0.95f, 0.94f);

                    lbl.font = _font;
                    lbl.fontStyle = FontStyles.Bold;
                    lbl.fontSize = fontSize;
                    lbl.text = txt;
                    lbl.enableAutoSizing = true;
                    lbl.fontSizeMin = IsCompact ? 6.5f : 9.2f;
                    lbl.fontSizeMax = IsCompact ? 8.5f : 11.6f;

                    float maxW = IsCompact ? 66f : 196f;
                    float minW = IsCompact ? 34f : 68f;
                    Vector2 pref = lbl.GetPreferredValues(txt, maxW - padX, pillH);
                    float pillW = Mathf.Clamp(pref.x + padX, minW, maxW);

                    var prt = pill.GetComponent<RectTransform>();
                    prt.sizeDelta = new Vector2(pillW, pillH);

                    // Compute outward radial bias from map center
                    Vector2 outward = it.dotPos - r.center;
                    if (outward.sqrMagnitude < 4f) outward = Vector2.left;
                    outward.Normalize();

                    Vector2 bestCenter = ChooseBestPillPos(it.dotPos, pillW, pillH, outward, r, margin, minGap, fixedObstacles, placedPillRects, it.node.Hub);
                    prt.anchoredPosition = bestCenter;

                    var chosenRect = MakeCenteredRect(bestCenter, pillW, pillH);
                    placedPillRects.Add(chosenRect);

                    if (!IsCompact)
                    {
                        Color col = HubColor(it.node.Hub);
                        col.a = 0.58f;
                        _leaders.Add(new LeaderLine
                        {
                            DotPos = it.dotPos,
                            PillCenter = bestCenter,
                            PillSize = new Vector2(pillW, pillH),
                            Color = col
                        });
                    }
                }
            }
            finally
            {
                _refreshingLayout = false;
            }
        }

        Vector2 ChooseBestPillPos(
            Vector2 dotPos,
            float pillW,
            float pillH,
            Vector2 outward,
            Rect bounds,
            float margin,
            float minGap,
            List<Rect> fixedObstacles,
            List<Rect> placedPills,
            R7HubId hub)
        {
            float halfW = pillW * 0.5f;
            float halfH = pillH * 0.5f;
            float dxNear = halfW + (IsCompact ? 9f : 17f);
            float dyNear = halfH + (IsCompact ? 9f : 17f);
            float dxFar = dxNear + (IsCompact ? 10f : 44f);
            float dyFar = dyNear + (IsCompact ? 10f : 28f);
            float dxWide = dxNear + (IsCompact ? 18f : 112f);

            // Preferred alternating side for central vertical/diagonal cluster so HQ / Packing / Customs breathe effortlessly
            float sideBias = hub switch
            {
                R7HubId.Packing => 1f,
                R7HubId.Customs => -1f,
                R7HubId.HQ => -1f,
                _ => (outward.x >= 0f ? 1f : -1f)
            };

            Vector2[] offsets = IsCompact
                ? new[]
                {
                    new Vector2(0f, dyNear),
                    new Vector2(0f, -dyNear),
                    new Vector2(dxNear * sideBias, 0f),
                    new Vector2(-dxNear * sideBias, 0f),
                    new Vector2(dxNear * sideBias * 0.8f, dyNear),
                    new Vector2(-dxNear * sideBias * 0.8f, dyNear),
                    new Vector2(dxNear * sideBias * 0.8f, -dyNear),
                    new Vector2(-dxNear * sideBias * 0.8f, -dyNear),
                    new Vector2(0f, dyFar),
                    new Vector2(0f, -dyFar),
                }
                : new[]
                {
                    // Ring 1: crisp close cardinal positions (prefer sideBias for central hubs)
                    new Vector2(dxNear * sideBias, 0f),
                    new Vector2(-dxNear * sideBias, 0f),
                    new Vector2(0f, dyNear),
                    new Vector2(0f, -dyNear),
                    // Ring 2: diagonals
                    new Vector2(dxNear * sideBias * 0.85f, dyNear),
                    new Vector2(-dxNear * sideBias * 0.85f, dyNear),
                    new Vector2(dxNear * sideBias * 0.85f, -dyNear),
                    new Vector2(-dxNear * sideBias * 0.85f, -dyNear),
                    // Ring 3: generous staggered offsets when rotated 90° / 45° packs nodes together
                    new Vector2(dxFar * sideBias, 0f),
                    new Vector2(-dxFar * sideBias, 0f),
                    new Vector2(dxFar * sideBias, dyNear),
                    new Vector2(-dxFar * sideBias, dyNear),
                    new Vector2(dxFar * sideBias, -dyNear),
                    new Vector2(-dxFar * sideBias, -dyNear),
                    new Vector2(0f, dyFar),
                    new Vector2(0f, -dyFar),
                    new Vector2(dxFar * sideBias, dyFar),
                    new Vector2(-dxFar * sideBias, dyFar),
                    new Vector2(dxFar * sideBias, -dyFar),
                    new Vector2(-dxFar * sideBias, -dyFar),
                    // Ring 4: wide outer callout shelves (keeps all 3 middle labels completely clear on narrow 90° maps!)
                    new Vector2(dxWide * sideBias, 0f),
                    new Vector2(-dxWide * sideBias, 0f),
                    new Vector2(dxWide * sideBias, dyNear),
                    new Vector2(-dxWide * sideBias, -dyNear),
                    new Vector2(dxWide * sideBias, -dyNear),
                    new Vector2(-dxWide * sideBias, dyNear),
                    new Vector2(0f, dyFar + 26f),
                    new Vector2(0f, -(dyFar + 26f)),
                };

            Vector2 bestPos = ClampToRect(dotPos + offsets[0], bounds, halfW + margin, halfH + margin);
            float bestScore = float.MaxValue;

            for (int i = 0; i < offsets.Length; i++)
            {
                Vector2 raw = dotPos + offsets[i];
                Vector2 c = ClampToRect(raw, bounds, halfW + margin, halfH + margin);
                Rect testRect = MakeCenteredRect(c, pillW, pillH);
                Rect paddedRect = ExpandRect(testRect, minGap * 0.5f);

                float score = 0f;

                // Heavily penalize overlapping any placed label pill
                foreach (var other in placedPills)
                {
                    float oa = OverlapArea(paddedRect, ExpandRect(other, minGap * 0.5f));
                    if (oa > 0f) score += 100000f + oa * 12f;
                }

                // Strongly penalize covering any hub marker dot, truck arrow, or N badge
                foreach (var obs in fixedObstacles)
                {
                    float oa = OverlapArea(testRect, obs);
                    if (oa > 0f) score += 25000f + oa * 8f;
                }

                // Slightly penalize clamping distortion (keeps pill faithfully beside its anchor)
                score += Vector2.Distance(raw, c) * 4f;

                // Gentle distance preference + outward alignment
                float dist = Vector2.Distance(c, dotPos);
                score += dist * 0.75f + i * 2.5f;

                Vector2 dir = (c - dotPos).normalized;
                if (dir.sqrMagnitude > 0.01f)
                    score -= Vector2.Dot(dir, outward) * 8f;

                if (score < bestScore)
                {
                    bestScore = score;
                    bestPos = c;
                    if (score < 120f) break; // clean close zero-overlap hit
                }
            }

            return bestPos;
        }

        static void AddRect(VertexHelper vh, float x0, float y0, float x1, float y1, Color c)
        {
            int i = vh.currentVertCount;
            vh.AddVert(new Vector2(x0, y0), c, Vector2.zero);
            vh.AddVert(new Vector2(x0, y1), c, Vector2.zero);
            vh.AddVert(new Vector2(x1, y1), c, Vector2.zero);
            vh.AddVert(new Vector2(x1, y0), c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        static void AddLine(VertexHelper vh, Vector2 a, Vector2 b, float thick, Color c)
        {
            Vector2 delta = b - a;
            if (delta.sqrMagnitude < 0.001f) return;
            Vector2 dir = delta.normalized;
            Vector2 n = new Vector2(-dir.y, dir.x) * (thick * 0.5f);
            int i = vh.currentVertCount;
            vh.AddVert(a - n, c, Vector2.zero);
            vh.AddVert(a + n, c, Vector2.zero);
            vh.AddVert(b + n, c, Vector2.zero);
            vh.AddVert(b - n, c, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        static void AddDot(VertexHelper vh, Vector2 c, float r, Color col) => AddRect(vh, c.x - r, c.y - r, c.x + r, c.y + r, col);
        static void AddTri(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color col)
        {
            int i = vh.currentVertCount;
            vh.AddVert(a, col, Vector2.zero);
            vh.AddVert(b, col, Vector2.zero);
            vh.AddVert(c, col, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
        }
    }
}
