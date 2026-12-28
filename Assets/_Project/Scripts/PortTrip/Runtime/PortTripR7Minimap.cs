using System.Collections.Generic;
using Game.PortTrip.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// 7-Hub interactive minimap and full-screen M overview map driven strictly by PortTripR7RoadGraph.
    /// Compact driving mode rotates Heading-Up synchronized with the truck's nose direction (never flips
    /// when reversing/stopped) while keeping all hub text labels horizontal and upright!
    /// Full M overview map stays North-Up for clear strategic orientation.
    /// </summary>
    public sealed class PortTripR7Minimap : MaskableGraphic
    {
        public PortTripR7RoadGraph Graph;
        public R7GpsGuidance Guidance;
        public Vector3 TruckPos;
        public Vector3 TruckForward = Vector3.forward;
        public bool IsCompact = true;
        public bool HeadingUp = true; // Supports Heading-Up on BOTH compact minimap and full M overview map!

        TMP_FontAsset _font;
        readonly List<TextMeshProUGUI> _labels = new List<TextMeshProUGUI>();

        // Compact heading-up zoom radius in world meters
        const float CompactWorldRadius = 155f;

        public void SetState(PortTripR7RoadGraph graph, R7GpsGuidance guidance, Vector3 truckPos, Vector3 truckFwd, TMP_FontAsset font, bool compact, bool headingUp = true)
        {
            Graph = graph;
            Guidance = guidance;
            TruckPos = truckPos;
            TruckForward = truckFwd;
            _font = font;
            IsCompact = compact;
            HeadingUp = headingUp;
            SetVerticesDirty();
            RefreshLabels();
        }

        Vector2 HeadingForward2D()
        {
            Vector2 f = new Vector2(TruckForward.x, TruckForward.z);
            if (f.sqrMagnitude < 0.001f) return Vector2.up;
            return f.normalized;
        }

        Vector2 MapWorld(float wx, float wz, Rect r)
        {
            if (HeadingUp)
            {
                // Rotate around TruckPos (compact) or map center (full M) so truck heading ALWAYS points straight UP!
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
                    // Full M Heading-Up keeps ALL 7 hubs visible inside the frame while rotating by truck heading!
                    Vector2 mapCenter = new Vector2(0f, 10f);
                    Vector2 d = new Vector2(wx - mapCenter.x, wz - mapCenter.y);
                    float localRight = Vector2.Dot(d, rt);
                    float localFwd = Vector2.Dot(d, f);
                    float scale = Mathf.Min(r.width - 130f, r.height - 96f) / 520f;
                    return new Vector2(r.center.x + localRight * scale, r.center.y + localFwd * scale);
                }
            }
            float pad = 38f;
            float u = Mathf.InverseLerp(PortTripR7RoadGraph.MapMinX, PortTripR7RoadGraph.MapMaxX, wx);
            float v = Mathf.InverseLerp(PortTripR7RoadGraph.MapMinZ, PortTripR7RoadGraph.MapMaxZ, wz);
            return new Vector2(r.xMin + pad + u * (r.width - pad * 2f), r.yMin + pad + v * (r.height - pad * 2f));
        }

        static Vector2 ClampToRect(Vector2 p, Rect r, float m)
        {
            return new Vector2(Mathf.Clamp(p.x, r.xMin + m, r.xMax - m), Mathf.Clamp(p.y, r.yMin + m, r.yMax - m));
        }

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
            }

            // Hub markers (always clamped cleanly onto rim if outside compact radius so player knows direction!)
            float dotR = IsCompact ? 5.2f : 10.5f;
            foreach (var node in Graph.Nodes)
            {
                if (node.Hub == R7HubId.None) continue;
                Vector2 p = MapWorld(node.X, node.Z, r);
                if (IsCompact && !r.Contains(p))
                {
                    if (node.Hub != Guidance.TargetHub) continue;
                    p = ClampToRect(p, r, 10f);
                }
                Color col = node.Hub switch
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
                if (node.Hub == Guidance.TargetHub)
                    AddDot(vh, p, dotR + (IsCompact ? 3.2f : 5.5f), new Color(1.0f, 0.86f, 0.16f, 0.96f));
                AddDot(vh, p, dotR, col);
            }

            // Player truck directional triangle: ALWAYS straight UP when HeadingUp is active!
            Vector2 tp = MapWorld(TruckPos.x, TruckPos.z, r);
            Vector2 tf = HeadingUp ? Vector2.up : HeadingForward2D();
            Vector2 tr = new Vector2(tf.y, -tf.x);
            float sz = IsCompact ? 8.2f : 14f;
            AddTri(vh, tp + tf * sz, tp - tf * (sz * 0.65f) - tr * (sz * 0.65f), tp - tf * (sz * 0.65f) + tr * (sz * 0.65f), new Color(0.96f, 0.22f, 0.16f));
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
                Vector2 raw = MapWorld(node.X, node.Z, r);
                bool inside = r.Contains(raw);
                if (IsCompact && !inside && node.Hub != Guidance.TargetHub) continue;

                Vector2 p = IsCompact ? ClampToRect(raw, r, 28f) : raw;
                string txt = PortTripR7Loc.HubName(node.Hub, shortName: IsCompact);

                float xOff = 0f, yOff = IsCompact ? 12f : 0f;
                if (!IsCompact)
                {
                    if (HeadingUp) { yOff = p.y > r.yMax - 28f ? -18f : 18f; }
                    else
                    {
                        switch (node.Hub)
                        {
                            case R7HubId.HQ: yOff = -26f; break;
                            case R7HubId.Bank: yOff = -26f; break;
                            case R7HubId.AgroA: xOff = 90f; yOff = -18f; break;
                            case R7HubId.AgroB: xOff = -90f; yOff = -18f; break;
                            case R7HubId.Packing: xOff = 92f; yOff = -24f; break;
                            case R7HubId.Customs: xOff = 92f; yOff = 24f; break;
                            case R7HubId.SeaportA: xOff = 42f; yOff = -26f; break;
                            case R7HubId.LandPortB: xOff = -42f; yOff = -26f; break;
                        }
                    }
                }
                else
                {
                    // Keep upright label comfortably inside compact minimap frame
                    if (p.y > r.yMax - 18f) yOff = -13f;
                    else yOff = 12f;
                }

                var bgCol = node.Hub == Guidance.TargetHub
                    ? new Color(1f, 0.94f, 0.65f, 0.96f)
                    : new Color(1f, 0.99f, 0.95f, 0.92f);
                var pill = PortTripUiTheme.Panel(transform, $"Pill_{node.Id}", bgCol, false, false);
                var prt = pill.GetComponent<RectTransform>();
                prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
                prt.sizeDelta = new Vector2(IsCompact ? 62f : 172f, IsCompact ? 15f : 24f);
                prt.anchoredPosition = ClampToRect(new Vector2(p.x + xOff, p.y + yOff), r, IsCompact ? 32f : 86f);
                var lbl = PortTripUiTheme.Label(pill.transform, _font, txt, IsCompact ? 8.2f : 11.8f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
                lbl.enableAutoSizing = true; lbl.fontSizeMin = IsCompact ? 6.5f : 9f; lbl.fontSizeMax = IsCompact ? 8.5f : 12f;
                PortTripUiTheme.Stretch(lbl.gameObject, 1f);
                _labels.Add(lbl);
            }

            // Upright "N" compass pill on Heading-Up minimap & full map so player keeps global awareness!
            if (HeadingUp)
            {
                Vector2 f = HeadingForward2D();
                Vector2 rt = new Vector2(f.y, -f.x);
                Vector2 northDir = new Vector2(Vector2.Dot(Vector2.up, rt), Vector2.Dot(Vector2.up, f));
                Vector2 np = r.center + northDir.normalized * (Mathf.Min(r.width, r.height) * 0.42f);
                var npill = PortTripUiTheme.Panel(transform, "NorthIndicator", new Color(0.08f, 0.25f, 0.52f, 0.92f), false, false);
                var nrt = npill.GetComponent<RectTransform>();
                nrt.anchorMin = nrt.anchorMax = new Vector2(0.5f, 0.5f);
                float ns = IsCompact ? 16f : 26f;
                nrt.sizeDelta = new Vector2(ns, ns);
                nrt.anchoredPosition = ClampToRect(np, r, IsCompact ? 10f : 18f);
                PortTripUiTheme.Stretch(PortTripUiTheme.Label(npill.transform, _font, "N", IsCompact ? 9.5f : 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, false).gameObject, 0f);
                _labels.Add(npill.GetComponentInChildren<TextMeshProUGUI>());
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
