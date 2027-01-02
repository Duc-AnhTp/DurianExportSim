using System.Collections.Generic;
using Game.PortTrip.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// 7-Hub interactive minimap and full-screen M overview map driven strictly by PortTripR7RoadGraph.
    /// 100% pure ZH / EN labels.
    /// </summary>
    public sealed class PortTripR7Minimap : MaskableGraphic
    {
        public PortTripR7RoadGraph Graph;
        public R7GpsGuidance Guidance;
        public Vector3 TruckPos;
        public Vector3 TruckForward = Vector3.forward;
        public bool IsCompact = true;

        TMP_FontAsset _font;
        readonly List<TextMeshProUGUI> _labels = new List<TextMeshProUGUI>();

        public void SetState(PortTripR7RoadGraph graph, R7GpsGuidance guidance, Vector3 truckPos, Vector3 truckFwd, TMP_FontAsset font, bool compact)
        {
            Graph = graph;
            Guidance = guidance;
            TruckPos = truckPos;
            TruckForward = truckFwd;
            _font = font;
            IsCompact = compact;
            SetVerticesDirty();
            RefreshLabels();
        }

        Vector2 MapWorld(float wx, float wz, Rect r)
        {
            float pad = IsCompact ? 10f : 38f;
            float u = Mathf.InverseLerp(PortTripR7RoadGraph.MapMinX, PortTripR7RoadGraph.MapMaxX, wx);
            float v = Mathf.InverseLerp(PortTripR7RoadGraph.MapMinZ, PortTripR7RoadGraph.MapMaxZ, wz);
            return new Vector2(r.xMin + pad + u * (r.width - pad * 2f), r.yMin + pad + v * (r.height - pad * 2f));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (Graph == null) return;
            var r = rectTransform.rect;

            // Land backdrop
            AddRect(vh, r.xMin, r.yMin, r.xMax, r.yMax, new Color(0.84f, 0.88f, 0.77f, 0.96f));

            // Northern Ocean (z > 128, full width edge-to-edge)
            Vector2 seaMin = MapWorld(PortTripR7RoadGraph.MapMinX, 128f, r);
            Vector2 seaMax = MapWorld(PortTripR7RoadGraph.MapMaxX, PortTripR7RoadGraph.MapMaxZ, r);
            AddRect(vh, r.xMin, seaMin.y, r.xMax, r.yMax, new Color(0.18f, 0.62f, 0.75f, 0.95f));

            // East-West River (z = 11..33, full width edge-to-edge)
            Vector2 rivMin = MapWorld(PortTripR7RoadGraph.MapMinX, PortTripR7RoadGraph.RiverCenterZ - PortTripR7RoadGraph.RiverWidth * 0.5f, r);
            Vector2 rivMax = MapWorld(PortTripR7RoadGraph.MapMaxX, PortTripR7RoadGraph.RiverCenterZ + PortTripR7RoadGraph.RiverWidth * 0.5f, r);
            AddRect(vh, r.xMin, rivMin.y, r.xMax, rivMax.y, new Color(0.20f, 0.67f, 0.79f, 0.95f));

            // Limestone hills NE behind Land Port B
            Vector2 mMin = MapWorld(145f, 126f, r);
            AddRect(vh, mMin.x, mMin.y, r.xMax, r.yMax, new Color(0.45f, 0.53f, 0.47f, 0.92f));

            // Road network
            float roadThick = IsCompact ? 4.2f : 11f;
            float bridgeThick = IsCompact ? 6.0f : 15f;
            foreach (var e in Graph.Edges)
            {
                var na = Graph.Nodes[e.A];
                var nb = Graph.Nodes[e.B];
                Vector2 a = MapWorld(na.X, na.Z, r);
                Vector2 b = MapWorld(nb.X, nb.Z, r);
                if (e.IsBridge) AddLine(vh, a, b, bridgeThick, new Color(0.76f, 0.68f, 0.50f, 1f));
                AddLine(vh, a, b, roadThick, new Color(0.25f, 0.28f, 0.31f, 1f));
            }

            // Active GPS route ribbon
            if (Guidance.Valid && Guidance.NodePath != null && Guidance.NodePath.Count > 0)
            {
                Color routeCol = new Color(1.0f, 0.80f, 0.12f, 0.98f);
                float routeThick = IsCompact ? 2.8f : 6.0f;
                Vector2 prev = MapWorld(TruckPos.x, TruckPos.z, r);
                Vector2 snap = MapWorld(Guidance.NearestRoadX, Guidance.NearestRoadZ, r);
                if (Vector2.Distance(prev, snap) > 2f)
                    AddLine(vh, prev, snap, routeThick * 0.7f, new Color(1f, 0.45f, 0.15f, 0.85f));
                prev = snap;
                foreach (int ni in Guidance.NodePath)
                {
                    var nn = Graph.Nodes[ni];
                    Vector2 p = MapWorld(nn.X, nn.Z, r);
                    AddLine(vh, prev, p, routeThick, routeCol);
                    prev = p;
                }
            }

            // Hub markers (7 business destinations + HQ)
            float dotR = IsCompact ? 4.8f : 10.5f;
            foreach (var node in Graph.Nodes)
            {
                if (node.Hub == R7HubId.None) continue;
                Vector2 p = MapWorld(node.X, node.Z, r);
                Color col = node.Hub switch
                {
                    R7HubId.HQ => new Color(0.10f, 0.44f, 0.78f),
                    R7HubId.Bank => new Color(0.38f, 0.28f, 0.72f),
                    R7HubId.AgroA => new Color(0.92f, 0.68f, 0.12f),
                    R7HubId.AgroB => new Color(0.84f, 0.46f, 0.12f),
                    R7HubId.Packing => new Color(0.08f, 0.62f, 0.54f),
                    R7HubId.Customs => new Color(0.30f, 0.34f, 0.44f),
                    R7HubId.SeaportA => new Color(0.12f, 0.56f, 0.36f),
                    R7HubId.LandPortB => new Color(0.82f, 0.24f, 0.20f),
                    _ => Color.white
                };
                if (node.Hub == Guidance.TargetHub)
                    AddDot(vh, p, dotR + (IsCompact ? 3f : 5.5f), new Color(1.0f, 0.86f, 0.16f, 0.96f));
                AddDot(vh, p, dotR, col);
            }

            // Player truck directional triangle
            Vector2 tp = MapWorld(TruckPos.x, TruckPos.z, r);
            Vector2 tf = new Vector2(TruckForward.x, TruckForward.z).normalized;
            if (tf.sqrMagnitude < 0.01f) tf = Vector2.up;
            Vector2 tr = new Vector2(tf.y, -tf.x);
            float sz = IsCompact ? 7.0f : 14f;
            AddTri(vh, tp + tf * sz, tp - tf * (sz * 0.65f) - tr * (sz * 0.6f), tp - tf * (sz * 0.65f) + tr * (sz * 0.6f), new Color(0.98f, 0.22f, 0.18f));
        }

        void RefreshLabels()
        {
            foreach (var l in _labels)
                if (l != null && l.transform.parent != null && l.transform.parent != transform)
                    Destroy(l.transform.parent.gameObject);
                else if (l != null)
                    Destroy(l.gameObject);
            _labels.Clear();
            if (Graph == null || _font == null) return;
            var r = rectTransform.rect;
            if (r.width < 80f || r.height < 60f) return;

            foreach (var node in Graph.Nodes)
            {
                if (node.Hub == R7HubId.None) continue;
                Vector2 p = MapWorld(node.X, node.Z, r);
                string txt = PortTripR7Loc.HubName(node.Hub, shortName: IsCompact);

                float xOff = 0f, yOff = 0f;
                switch (node.Hub)
                {
                    case R7HubId.HQ: yOff = IsCompact ? -13f : -26f; break;
                    case R7HubId.Bank: yOff = IsCompact ? -13f : -26f; break;
                    case R7HubId.AgroA: xOff = IsCompact ? 22f : 90f; yOff = IsCompact ? -10f : -18f; break;
                    case R7HubId.AgroB: xOff = IsCompact ? -22f : -90f; yOff = IsCompact ? -10f : -18f; break;
                    case R7HubId.Packing: xOff = IsCompact ? 28f : 92f; yOff = IsCompact ? -12f : -24f; break;
                    case R7HubId.Customs: xOff = IsCompact ? 28f : 92f; yOff = IsCompact ? 12f : 24f; break;
                    case R7HubId.SeaportA: xOff = IsCompact ? 14f : 42f; yOff = IsCompact ? -13f : -26f; break;
                    case R7HubId.LandPortB: xOff = IsCompact ? -14f : -42f; yOff = IsCompact ? -13f : -26f; break;
                }

                var pill = PortTripUiTheme.Panel(transform, $"Pill_{node.Id}", new Color(1f, 0.98f, 0.90f, 0.92f), false, false);
                var prt = pill.GetComponent<RectTransform>();
                prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
                prt.sizeDelta = new Vector2(IsCompact ? 60f : 172f, IsCompact ? 14f : 24f);
                prt.anchoredPosition = new Vector2(p.x + xOff, p.y + yOff);
                var lbl = PortTripUiTheme.Label(pill.transform, _font, txt, IsCompact ? 7.8f : 11.8f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
                lbl.enableAutoSizing = true; lbl.fontSizeMin = IsCompact ? 6.5f : 9f; lbl.fontSizeMax = IsCompact ? 8.2f : 12f;
                PortTripUiTheme.Stretch(lbl.gameObject, 1f);
                _labels.Add(lbl);
            }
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
            Vector2 dir = (b - a).normalized;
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
