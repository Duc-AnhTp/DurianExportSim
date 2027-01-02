using System.Collections.Generic;
using Game.PortTrip.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// Crisp light-theme vector route diagram for Item 81 Guide Tab 1 (Overview):
    /// HQ -> Bank -> Agro -> Packing -> Customs -> (Port A | Land Port B) -> ERP P&L
    /// Features distinct procedural hub icons, arrow connectors, Done check badges,
    /// highlighted Next Stop glow ring, and dimmed unselected buyer fork.
    /// </summary>
    public sealed class PortTripR7RouteDiagram : MaskableGraphic
    {
        List<GuideNodeState> _states = new List<GuideNodeState>();
        TMP_FontAsset _font;

        struct NodeView
        {
            public GameObject Root;
            public Image Frame;
            public Image Fill;
            public Image CheckBg;
            public TextMeshProUGUI CheckTxt;
            public TextMeshProUGUI Title;
            public TextMeshProUGUI Reason;
            public GuideNodeId Id;
            public Vector2 NormPos;
        }

        readonly List<NodeView> _views = new List<NodeView>();
        bool _built;

        static readonly (GuideNodeId id, float nx, float ny)[] Layout =
        {
            (GuideNodeId.HQ,      0.075f, 0.50f),
            (GuideNodeId.Bank,    0.220f, 0.50f),
            (GuideNodeId.Agro,    0.365f, 0.50f),
            (GuideNodeId.Packing, 0.510f, 0.50f),
            (GuideNodeId.Customs, 0.655f, 0.50f),
            (GuideNodeId.PortA,   0.798f, 0.74f),
            (GuideNodeId.BorderB, 0.798f, 0.26f),
            (GuideNodeId.Erp,     0.930f, 0.50f),
        };

        public void SetData(List<GuideNodeState> states, TMP_FontAsset font)
        {
            _states = states ?? new List<GuideNodeState>();
            _font = font;
            if (!_built && _font != null) BuildNodeCards();
            RefreshNodes();
            SetVerticesDirty();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (_built)
            {
                PositionNodeCards();
                SetVerticesDirty();
            }
        }

        void BuildNodeCards()
        {
            _built = true;
            foreach (var l in Layout)
            {
                var root = new GameObject($"RouteNode_{l.id}", typeof(RectTransform), typeof(Image));
                root.transform.SetParent(transform, false);
                var frame = root.GetComponent<Image>();
                frame.sprite = PortTripUiTheme.CardSprite();
                frame.type = Image.Type.Sliced;
                frame.raycastTarget = false;

                var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                fillGo.transform.SetParent(root.transform, false);
                PortTripUiTheme.Stretch(fillGo, 3f);
                var fill = fillGo.GetComponent<Image>();
                fill.sprite = PortTripUiTheme.CardSprite();
                fill.type = Image.Type.Sliced;
                fill.raycastTarget = false;

                // Placeholder top zone (y=0.45..0.95) for procedural vector icon drawn in OnPopulateMesh!
                var chkBg = new GameObject("DoneBadge", typeof(RectTransform), typeof(Image));
                chkBg.transform.SetParent(root.transform, false);
                PortTripUiTheme.Rect(chkBg, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-22, -22), new Vector2(-2, -2));
                var chkImg = chkBg.GetComponent<Image>();
                chkImg.sprite = PortTripUiTheme.CardSprite();
                chkImg.type = Image.Type.Sliced;
                chkImg.color = PortTripUiTheme.Emerald;
                chkImg.raycastTarget = false;
                var chkTxt = PortTripUiTheme.Label(chkBg.transform, _font, "✓", 12f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, false);
                PortTripUiTheme.Stretch(chkTxt.gameObject, 0f);
                chkBg.SetActive(false);

                var title = PortTripUiTheme.Label(root.transform, _font, "", 11.5f, FontStyles.Bold, PortTripUiTheme.Ink, TextAlignmentOptions.Center, false);
                title.enableAutoSizing = true; title.fontSizeMin = 9f; title.fontSizeMax = 12.5f;
                PortTripUiTheme.Rect(title.gameObject, new Vector2(0, 0.25f), new Vector2(1, 0.49f), new Vector2(4, 0), new Vector2(-4, 0));

                var reason = PortTripUiTheme.Label(root.transform, _font, "", 9.5f, FontStyles.Normal, PortTripUiTheme.InkMuted, TextAlignmentOptions.Center, false);
                reason.enableAutoSizing = true; reason.fontSizeMin = 7.5f; reason.fontSizeMax = 10.5f;
                PortTripUiTheme.Rect(reason.gameObject, new Vector2(0, 0.04f), new Vector2(1, 0.26f), new Vector2(3, 0), new Vector2(-3, 0));

                _views.Add(new NodeView
                {
                    Root = root,
                    Frame = frame,
                    Fill = fill,
                    CheckBg = chkImg,
                    CheckTxt = chkTxt,
                    Title = title,
                    Reason = reason,
                    Id = l.id,
                    NormPos = new Vector2(l.nx, l.ny)
                });
            }
            PositionNodeCards();
        }

        void PositionNodeCards()
        {
            var rt = rectTransform;
            float w = Mathf.Max(200f, rt.rect.width);
            float h = Mathf.Max(120f, rt.rect.height);
            float cardW = Mathf.Clamp(w * 0.112f, 76f, 118f);
            float cardH = Mathf.Clamp(h * 0.40f, 72f, 94f);
            foreach (var v in _views)
            {
                var crt = v.Root.GetComponent<RectTransform>();
                crt.anchorMin = crt.anchorMax = new Vector2(v.NormPos.x, v.NormPos.y);
                crt.pivot = new Vector2(0.5f, 0.5f);
                crt.anchoredPosition = Vector2.zero;
                crt.sizeDelta = new Vector2(cardW, cardH);
            }
        }

        void RefreshNodes()
        {
            for (int i = 0; i < _views.Count; i++)
            {
                var v = _views[i];
                var st = FindState(v.Id);
                Color accent = HubAccent(v.Id);
                v.Title.text = PortTripR7Loc.T(st.LabelKey);
                v.Reason.text = PortTripR7Loc.T(st.ShortReasonKey);

                bool isDone = st.Status == GuideNodeStatus.Done;
                bool isNext = st.Status == GuideNodeStatus.Next;
                bool isDim = st.Status == GuideNodeStatus.Dimmed;

                v.CheckBg.gameObject.SetActive(isDone);
                if (isNext)
                {
                    v.Frame.color = PortTripUiTheme.Hex("#D97706");
                    v.Fill.color = PortTripUiTheme.Hex("#FFF7D6");
                    v.Title.color = PortTripUiTheme.Ink;
                    v.Reason.color = PortTripUiTheme.Hex("#92400E");
                }
                else if (isDone)
                {
                    v.Frame.color = PortTripUiTheme.Emerald;
                    v.Fill.color = PortTripUiTheme.Hex("#ECFDF5");
                    v.Title.color = PortTripUiTheme.Emerald;
                    v.Reason.color = PortTripUiTheme.InkMuted;
                }
                else if (isDim)
                {
                    v.Frame.color = new Color(0.75f, 0.78f, 0.76f, 0.55f);
                    v.Fill.color = new Color(0.95f, 0.95f, 0.93f, 0.52f);
                    v.Title.color = new Color(0.45f, 0.50f, 0.48f, 0.65f);
                    v.Reason.color = new Color(0.45f, 0.50f, 0.48f, 0.55f);
                }
                else
                {
                    v.Frame.color = new Color(accent.r, accent.g, accent.b, 0.68f);
                    v.Fill.color = PortTripUiTheme.CreamPaper;
                    v.Title.color = PortTripUiTheme.Ink;
                    v.Reason.color = PortTripUiTheme.InkMuted;
                }
            }
        }

        GuideNodeState FindState(GuideNodeId id)
        {
            for (int i = 0; i < _states.Count; i++)
                if (_states[i].Id == id) return _states[i];
            return new GuideNodeState { Id = id, Status = GuideNodeStatus.Pending, LabelKey = "hub_s_hq", ShortReasonKey = "guide_st_hq" };
        }

        static Color HubAccent(GuideNodeId id) => id switch
        {
            GuideNodeId.HQ => new Color(0.10f, 0.44f, 0.88f),
            GuideNodeId.Bank => new Color(0.38f, 0.28f, 0.78f),
            GuideNodeId.Agro => new Color(0.85f, 0.60f, 0.08f),
            GuideNodeId.Packing => new Color(0.06f, 0.60f, 0.52f),
            GuideNodeId.Customs => new Color(0.28f, 0.34f, 0.44f),
            GuideNodeId.PortA => new Color(0.08f, 0.58f, 0.36f),
            GuideNodeId.BorderB => new Color(0.84f, 0.22f, 0.18f),
            GuideNodeId.Erp => new Color(0.12f, 0.38f, 0.58f),
            _ => Color.gray
        };

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = rectTransform.rect;
            if (r.width < 100f || r.height < 60f) return;

            // Draw connecting arrows BEHIND cards (cards are children rendered on top!)
            DrawEdge(vh, r, GuideNodeId.HQ, GuideNodeId.Bank);
            DrawEdge(vh, r, GuideNodeId.Bank, GuideNodeId.Agro);
            DrawEdge(vh, r, GuideNodeId.Agro, GuideNodeId.Packing);
            DrawEdge(vh, r, GuideNodeId.Packing, GuideNodeId.Customs);
            DrawEdge(vh, r, GuideNodeId.Customs, GuideNodeId.PortA);
            DrawEdge(vh, r, GuideNodeId.Customs, GuideNodeId.BorderB);
            DrawEdge(vh, r, GuideNodeId.PortA, GuideNodeId.Erp);
            DrawEdge(vh, r, GuideNodeId.BorderB, GuideNodeId.Erp);
        }

        // Crisp procedural hub icons rendered in a child graphic so they draw ON TOP of node cards!
        public void AttachIconOverlay()
        {
            if (transform.Find("RouteIconsOverlay") != null) return;
            var go = new GameObject("RouteIconsOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(RouteIconsLayer));
            go.transform.SetParent(transform, false);
            PortTripUiTheme.Stretch(go, 0f);
            var layer = go.GetComponent<RouteIconsLayer>();
            layer.Owner = this;
            layer.raycastTarget = false;
        }

        public void SyncIconsDirty()
        {
            var layer = transform.Find("RouteIconsOverlay")?.GetComponent<RouteIconsLayer>();
            if (layer != null)
            {
                layer.transform.SetAsLastSibling();
                layer.SetVerticesDirty();
            }
        }

        Vector2 NodeCenter(Rect r, GuideNodeId id)
        {
            foreach (var l in Layout)
                if (l.id == id) return new Vector2(r.xMin + r.width * l.nx, r.yMin + r.height * l.ny);
            return r.center;
        }

        void DrawEdge(VertexHelper vh, Rect r, GuideNodeId a, GuideNodeId b)
        {
            var sa = FindState(a).Status;
            var sb = FindState(b).Status;
            Vector2 pa = NodeCenter(r, a);
            Vector2 pb = NodeCenter(r, b);

            bool dim = sa == GuideNodeStatus.Dimmed || sb == GuideNodeStatus.Dimmed;
            bool done = sa == GuideNodeStatus.Done && (sb == GuideNodeStatus.Done || sb == GuideNodeStatus.Next);
            Color col = dim ? new Color(0.70f, 0.74f, 0.72f, 0.35f)
                      : (done ? PortTripUiTheme.Emerald : new Color(0.35f, 0.48f, 0.44f, 0.70f));
            float th = done ? 4.2f : (dim ? 2.2f : 3.2f);
            AddLine(vh, pa, pb, th, col);
        }

        public sealed class RouteIconsLayer : MaskableGraphic
        {
            public PortTripR7RouteDiagram Owner;

            protected override void OnPopulateMesh(VertexHelper vh)
            {
                vh.Clear();
                if (Owner == null || Owner._views.Count == 0) return;
                var r = rectTransform.rect;
                float cardH = Mathf.Clamp(r.height * 0.40f, 72f, 94f);
                foreach (var l in Layout)
                {
                    var st = Owner.FindState(l.id);
                    bool dim = st.Status == GuideNodeStatus.Dimmed;
                    Vector2 c = new Vector2(r.xMin + r.width * l.nx, r.yMin + r.height * l.ny + cardH * 0.22f);
                    Color ic = HubAccent(l.id);
                    if (dim) ic.a = 0.35f;
                    DrawIcon(vh, l.id, c, 13f, ic);
                }
            }

            static void DrawIcon(VertexHelper vh, GuideNodeId id, Vector2 c, float s, Color col)
            {
                switch (id)
                {
                    case GuideNodeId.HQ: // Office tower + roof spire
                        AddBox(vh, c + new Vector2(0, -1), new Vector2(s * 1.15f, s * 1.35f), col);
                        AddBox(vh, c + new Vector2(0, s * 0.75f), new Vector2(s * 0.25f, s * 0.45f), col);
                        AddBox(vh, c + new Vector2(-s * 0.26f, 0.5f), new Vector2(s * 0.24f, s * 0.26f), Color.white);
                        AddBox(vh, c + new Vector2(s * 0.26f, 0.5f), new Vector2(s * 0.24f, s * 0.26f), Color.white);
                        break;
                    case GuideNodeId.Bank: // Classic bank columns + pediment triangle
                        AddTri(vh, c + new Vector2(-s * 0.85f, s * 0.25f), c + new Vector2(s * 0.85f, s * 0.25f), c + new Vector2(0, s * 0.88f), col);
                        AddBox(vh, c + new Vector2(-s * 0.48f, -s * 0.22f), new Vector2(s * 0.24f, s * 0.80f), col);
                        AddBox(vh, c + new Vector2(0, -s * 0.22f), new Vector2(s * 0.24f, s * 0.80f), col);
                        AddBox(vh, c + new Vector2(s * 0.48f, -s * 0.22f), new Vector2(s * 0.24f, s * 0.80f), col);
                        AddBox(vh, c + new Vector2(0, -s * 0.70f), new Vector2(s * 1.72f, s * 0.24f), col);
                        break;
                    case GuideNodeId.Agro: // Golden durian + leaf
                        AddDisc(vh, c + new Vector2(0, -s * 0.14f), s * 0.66f, col);
                        AddTri(vh, c + new Vector2(0, s * 0.35f), c + new Vector2(s * 0.65f, s * 0.80f), c + new Vector2(s * 0.15f, s * 0.85f), PortTripUiTheme.Emerald);
                        break;
                    case GuideNodeId.Packing: // Sealed crate box + tape stripe
                        AddBox(vh, c, new Vector2(s * 1.38f, s * 1.18f), col);
                        AddBox(vh, c, new Vector2(s * 1.40f, s * 0.22f), PortTripUiTheme.Gold);
                        AddBox(vh, c, new Vector2(s * 0.22f, s * 1.18f), new Color(1, 1, 1, 0.8f));
                        break;
                    case GuideNodeId.Customs: // Shield crest
                        AddBox(vh, c + new Vector2(0, s * 0.18f), new Vector2(s * 1.24f, s * 0.92f), col);
                        AddTri(vh, c + new Vector2(-s * 0.62f, -s * 0.28f), c + new Vector2(s * 0.62f, -s * 0.28f), c + new Vector2(0, -s * 0.86f), col);
                        AddBox(vh, c + new Vector2(0, s * 0.05f), new Vector2(s * 0.56f, s * 0.18f), Color.white);
                        break;
                    case GuideNodeId.PortA: // Container ship hull + stacked boxes
                        AddTri(vh, c + new Vector2(-s * 0.92f, -s * 0.18f), c + new Vector2(s * 0.92f, -s * 0.18f), c + new Vector2(s * 0.56f, -s * 0.68f), col);
                        AddTri(vh, c + new Vector2(-s * 0.92f, -s * 0.18f), c + new Vector2(s * 0.56f, -s * 0.68f), c + new Vector2(-s * 0.64f, -s * 0.68f), col);
                        AddBox(vh, c + new Vector2(-s * 0.26f, s * 0.20f), new Vector2(s * 0.46f, s * 0.56f), PortTripUiTheme.Gold);
                        AddBox(vh, c + new Vector2(s * 0.28f, s * 0.20f), new Vector2(s * 0.46f, s * 0.56f), new Color(0.18f, 0.62f, 0.86f));
                        break;
                    case GuideNodeId.BorderB: // Border gate arch
                        AddBox(vh, c + new Vector2(-s * 0.60f, -s * 0.14f), new Vector2(s * 0.30f, s * 1.18f), col);
                        AddBox(vh, c + new Vector2(s * 0.60f, -s * 0.14f), new Vector2(s * 0.30f, s * 1.18f), col);
                        AddBox(vh, c + new Vector2(0, s * 0.50f), new Vector2(s * 1.66f, s * 0.36f), PortTripUiTheme.Gold);
                        break;
                    case GuideNodeId.Erp: // Ascending P&L bar chart
                        AddBox(vh, c + new Vector2(-s * 0.50f, -s * 0.32f), new Vector2(s * 0.30f, s * 0.66f), col);
                        AddBox(vh, c + new Vector2(0f, -s * 0.12f), new Vector2(s * 0.30f, s * 1.06f), PortTripUiTheme.Gold);
                        AddBox(vh, c + new Vector2(s * 0.50f, s * 0.08f), new Vector2(s * 0.30f, s * 1.46f), PortTripUiTheme.Emerald);
                        break;
                }
            }

            static void AddBox(VertexHelper vh, Vector2 c, Vector2 sz, Color col)
            {
                Vector2 h = sz * 0.5f;
                int b = vh.currentVertCount;
                vh.AddVert(new Vector3(c.x - h.x, c.y - h.y), col, Vector2.zero);
                vh.AddVert(new Vector3(c.x - h.x, c.y + h.y), col, Vector2.zero);
                vh.AddVert(new Vector3(c.x + h.x, c.y + h.y), col, Vector2.zero);
                vh.AddVert(new Vector3(c.x + h.x, c.y - h.y), col, Vector2.zero);
                vh.AddTriangle(b, b + 1, b + 2);
                vh.AddTriangle(b, b + 2, b + 3);
            }

            static void AddTri(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color col)
            {
                int i = vh.currentVertCount;
                vh.AddVert(a, col, Vector2.zero);
                vh.AddVert(b, col, Vector2.zero);
                vh.AddVert(c, col, Vector2.zero);
                vh.AddTriangle(i, i + 1, i + 2);
            }

            static void AddDisc(VertexHelper vh, Vector2 c, float r, Color col)
            {
                int seg = 12;
                int center = vh.currentVertCount;
                vh.AddVert(c, col, Vector2.zero);
                for (int i = 0; i <= seg; i++)
                {
                    float a = i * Mathf.PI * 2f / seg;
                    vh.AddVert(new Vector3(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r), col, Vector2.zero);
                }
                for (int i = 0; i < seg; i++) vh.AddTriangle(center, center + 1 + i, center + 2 + i);
            }
        }

        static void AddLine(VertexHelper vh, Vector2 a, Vector2 b, float thick, Color col)
        {
            Vector2 d = (b - a).normalized;
            Vector2 n = new Vector2(-d.y, d.x) * (thick * 0.5f);
            int i = vh.currentVertCount;
            vh.AddVert(a - n, col, Vector2.zero);
            vh.AddVert(a + n, col, Vector2.zero);
            vh.AddVert(b + n, col, Vector2.zero);
            vh.AddVert(b - n, col, Vector2.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
