using Game.PortTrip.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// Bản đồ tổng thể tương tác (M hoặc nút cảm ứng) vẽ trực tiếp từ PortTripRoadGraph:
    /// mạng đường, sông & 3 cầu, 6 địa điểm, vị trí & hướng xe thời gian thực, tuyến GPS hợp lệ tới đích!
    /// </summary>
    public sealed class PortTripMinimap : MaskableGraphic
    {
        public PortTripRoadGraph Graph;
        public GpsGuidance Guidance;
        public Vector3 TruckPos;
        public Vector3 TruckForward = Vector3.forward;
        public MapLandmark SelectedSource = MapLandmark.None;
        public MapLandmark SignedDest = MapLandmark.None;

        public bool IsCompact = true;
        TMP_FontAsset _font;
        readonly System.Collections.Generic.List<TextMeshProUGUI> _labels = new System.Collections.Generic.List<TextMeshProUGUI>();

        public void SetState(PortTripRoadGraph graph, GpsGuidance guidance, Vector3 truckPos, Vector3 truckFwd, MapLandmark src, MapLandmark dst, TMP_FontAsset font, bool compact)
        {
            Graph = graph;
            Guidance = guidance;
            TruckPos = truckPos;
            TruckForward = truckFwd;
            SelectedSource = src;
            SignedDest = dst;
            _font = font;
            IsCompact = compact;
            SetVerticesDirty();
            RefreshLabels();
        }

        Vector2 MapWorld(float wx, float wz, Rect r)
        {
            float pad = IsCompact ? 10f : 34f;
            float u = Mathf.InverseLerp(PortTripRoadGraph.MapMinX, PortTripRoadGraph.MapMaxX, wx);
            float v = Mathf.InverseLerp(PortTripRoadGraph.MapMinZ, PortTripRoadGraph.MapMaxZ, wz);
            return new Vector2(r.xMin + pad + u * (r.width - pad * 2f), r.yMin + pad + v * (r.height - pad * 2f));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (Graph == null) return;
            var r = rectTransform.rect;

            // Land backdrop
            AddRect(vh, r.xMin, r.yMin, r.xMax, r.yMax, new Color(0.84f, 0.87f, 0.76f, 0.96f));

            // Northern Ocean (z > 110)
            Vector2 seaMin = MapWorld(PortTripRoadGraph.MapMinX, 108f, r);
            Vector2 seaMax = MapWorld(PortTripRoadGraph.MapMaxX, PortTripRoadGraph.MapMaxZ, r);
            AddRect(vh, seaMin.x, seaMin.y, seaMax.x, seaMax.y, new Color(0.18f, 0.62f, 0.74f, 0.95f));

            // East-West Winding River (z = 45..67)
            Vector2 rivMin = MapWorld(PortTripRoadGraph.MapMinX, PortTripRoadGraph.RiverCenterZ - PortTripRoadGraph.RiverWidth * 0.5f, r);
            Vector2 rivMax = MapWorld(PortTripRoadGraph.MapMaxX, PortTripRoadGraph.RiverCenterZ + PortTripRoadGraph.RiverWidth * 0.5f, r);
            AddRect(vh, rivMin.x, rivMin.y, rivMax.x, rivMax.y, new Color(0.20f, 0.66f, 0.78f, 0.95f));

            // Limestone Mountains patch NE behind Land Border Gate
            Vector2 mMin = MapWorld(125f, 106f, r);
            Vector2 mMax = MapWorld(PortTripRoadGraph.MapMaxX, PortTripRoadGraph.MapMaxZ, r);
            AddRect(vh, mMin.x, mMin.y, mMax.x, mMax.y, new Color(0.46f, 0.52f, 0.48f, 0.90f));

            // Road network
            float roadThick = IsCompact ? 4.5f : 11f;
            float bridgeThick = IsCompact ? 6.5f : 15f;
            foreach (var e in Graph.Edges)
            {
                var na = Graph.Nodes[e.A];
                var nb = Graph.Nodes[e.B];
                Vector2 a = MapWorld(na.X, na.Z, r);
                Vector2 b = MapWorld(nb.X, nb.Z, r);
                if (e.IsBridge)
                    AddLine(vh, a, b, bridgeThick, new Color(0.76f, 0.68f, 0.50f, 1f));
                AddLine(vh, a, b, roadThick, new Color(0.26f, 0.29f, 0.31f, 1f));
            }

            // Active GPS shortest path highlight along ACTUAL roads!
            if (Guidance.Valid && Guidance.NodePath != null && Guidance.NodePath.Count > 0)
            {
                Color routeCol = new Color(1.0f, 0.78f, 0.10f, 0.96f);
                float routeThick = IsCompact ? 3.0f : 6.0f;
                Vector2 prev = MapWorld(TruckPos.x, TruckPos.z, r);
                Vector2 snap = MapWorld(Guidance.NearestRoadX, Guidance.NearestRoadZ, r);
                if (Vector2.Distance(prev, snap) > 2f)
                    AddLine(vh, prev, snap, routeThick * 0.75f, new Color(1f, 0.45f, 0.15f, 0.85f));
                prev = snap;
                foreach (int ni in Guidance.NodePath)
                {
                    var nn = Graph.Nodes[ni];
                    Vector2 p = MapWorld(nn.X, nn.Z, r);
                    AddLine(vh, prev, p, routeThick, routeCol);
                    prev = p;
                }
            }

            // Landmark dots
            float dotR = IsCompact ? 5.2f : 10.5f;
            foreach (var node in Graph.Nodes)
            {
                if (node.Landmark == MapLandmark.None) continue;
                Vector2 p = MapWorld(node.X, node.Z, r);
                Color col = node.Landmark switch
                {
                    MapLandmark.CompanyHQ => new Color(0.10f, 0.44f, 0.78f),
                    MapLandmark.Orchard1 => new Color(0.92f, 0.66f, 0.12f),
                    MapLandmark.Orchard2 => new Color(0.84f, 0.46f, 0.12f),
                    MapLandmark.PackingPlant => new Color(0.08f, 0.62f, 0.54f),
                    MapLandmark.SeaportA => new Color(0.12f, 0.56f, 0.36f),
                    MapLandmark.LandBorderB => new Color(0.82f, 0.24f, 0.20f),
                    _ => Color.white
                };
                if (node.Landmark == Guidance.TargetLandmark)
                    AddDot(vh, p, dotR + (IsCompact ? 3f : 5.5f), new Color(1.0f, 0.86f, 0.16f, 0.95f));
                AddDot(vh, p, dotR, col);
            }

            // Player truck directional arrow!
            Vector2 tp = MapWorld(TruckPos.x, TruckPos.z, r);
            Vector2 tf = new Vector2(TruckForward.x, TruckForward.z).normalized;
            if (tf.sqrMagnitude < 0.01f) tf = Vector2.up;
            Vector2 tr = new Vector2(tf.y, -tf.x);
            float sz = IsCompact ? 7.5f : 14f;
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

            bool isVi = PortTripLoc.Current == LangCode.VI;
            foreach (var node in Graph.Nodes)
            {
                if (node.Landmark == MapLandmark.None) continue;
                Vector2 p = MapWorld(node.X, node.Z, r);
                string txt = node.Landmark switch
                {
                    MapLandmark.CompanyHQ => isVi ? (IsCompact ? "Công ty" : "Công ty HQ · Thị trấn") : (IsCompact ? "公司" : "公司总部 · 小镇"),
                    MapLandmark.Orchard1 => isVi ? (IsCompact ? "Tây" : "Vườn Tây · Tiêu chuẩn") : (IsCompact ? "西园" : "西园 · 标准果"),
                    MapLandmark.Orchard2 => isVi ? (IsCompact ? "Đông" : "Vườn Đông · Hàng tuyển") : (IsCompact ? "东园" : "东园 · 精选果"),
                    MapLandmark.PackingPlant => isVi ? (IsCompact ? "Đóng gói" : "Đóng gói & Kiểm tra") : (IsCompact ? "包装" : "分拣包装 · 查验"),
                    MapLandmark.SeaportA => isVi ? (IsCompact ? "Cảng A" : "Cảng biển (Khách A)") : (IsCompact ? "港A" : "海港码头 (客户A)"),
                    MapLandmark.LandBorderB => isVi ? (IsCompact ? "Cửa khẩu B" : "Cửa khẩu (Khách B)") : (IsCompact ? "口岸B" : "陆路口岸 (客户B)"),
                    _ => ""
                };
                float yOff = node.Landmark == MapLandmark.CompanyHQ ? (IsCompact ? -14f : -26f)
                           : (node.Landmark == MapLandmark.SeaportA || node.Landmark == MapLandmark.LandBorderB ? (IsCompact ? -14f : -26f)
                           : (node.Landmark == MapLandmark.PackingPlant ? (IsCompact ? 16f : 32f) : (IsCompact ? 14f : 26f)));
                float xOff = node.Landmark == MapLandmark.Orchard1 ? (IsCompact ? -22f : -98f)
                           : (node.Landmark == MapLandmark.Orchard2 ? (IsCompact ? 22f : 102f)
                           : (node.Landmark == MapLandmark.PackingPlant ? (IsCompact ? 26f : 96f) : 0f));
                // Subtle crisp cream backing pill so text NEVER clashes with dark roads!
                var pill = PortTripUiTheme.Panel(transform, $"Pill_{node.Id}", new Color(1f, 0.98f, 0.90f, 0.90f), false, false);
                var prt = pill.GetComponent<RectTransform>();
                prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
                prt.sizeDelta = new Vector2(IsCompact ? 54f : 168f, IsCompact ? 16f : 24f);
                prt.anchoredPosition = new Vector2(p.x + xOff, p.y + yOff);
                var lbl = PortTripUiTheme.Label(pill.transform, _font, txt, IsCompact ? 8.8f : 12.8f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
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
