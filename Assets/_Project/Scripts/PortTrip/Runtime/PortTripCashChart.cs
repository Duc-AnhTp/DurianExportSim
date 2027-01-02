using Game.PortTrip.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// Biểu đồ dòng tiền mặt ròng lũy kế Ngày 0 / Ngày 30 / Ngày 60 cho A(30), A(60), B(0).
    /// Tự vẽ crisp quads bằng MaskableGraphic (0 asset ngoài, rõ nét trên máy chiếu 1280x720 & 1920x1080).
    /// </summary>
    public sealed class PortTripCashChart : MaskableGraphic
    {
        public TripComparison Data;
        public bool HasData;
        public bool ShowA30 = true;
        public bool ShowA60 = true;
        public bool ShowB = true;

        // Logical Y domain: -1020 .. +220 triệu VND (hiển thị rõ cú âm -900 của A và mức +95/+100/+105!)
        const float MinY = -1020f;
        const float MaxY = 220f;

        readonly System.Collections.Generic.List<TextMeshProUGUI> _labels = new System.Collections.Generic.List<TextMeshProUGUI>();
        TMP_FontAsset _font;

        public void SetData(TripComparison comp, TMP_FontAsset font, bool showA30 = true, bool showA60 = true, bool showB = true)
        {
            Data = comp;
            HasData = true;
            ShowA30 = showA30;
            ShowA60 = showA60;
            ShowB = showB;
            _font = font;
            SetVerticesDirty();
            RefreshLabels();
        }

        Vector2 MapPoint(float dayIndex01, float value, Rect r)
        {
            float padL = 70f, padR = 108f, padT = 30f, padB = 34f;
            float x = r.xMin + padL + dayIndex01 * (r.width - padL - padR);
            float t = Mathf.InverseLerp(MinY, MaxY, value);
            float y = r.yMin + padB + t * (r.height - padT - padB);
            return new Vector2(x, y);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!HasData) return;
            var r = rectTransform.rect;

            // Grid lines: +100, 0, -450, -900
            float[] ticks = { 100f, 0f, -450f, -900f };
            foreach (float val in ticks)
            {
                Vector2 a = MapPoint(0f, val, r);
                Vector2 b = MapPoint(1f, val, r);
                bool isZero = Mathf.Approximately(val, 0f);
                Color col = isZero ? new Color(0.05f, 0.21f, 0.16f, 0.65f) : new Color(0.35f, 0.45f, 0.40f, 0.22f);
                AddLine(vh, a, b, isZero ? 2.4f : 1.2f, col);
            }

            // Plot B (Day 0 -> 30 -> 60)
            Color colB = PortTripUiTheme.HighlightB;
            Color colA30 = PortTripUiTheme.HighlightA;
            Color colA60 = PortTripUiTheme.HighlightA60;

            bool bChosen = Data.ChosenContract == ContractId.B;
            bool a30Chosen = Data.ChosenContract == ContractId.A && Data.ActiveScenario == PaymentScenario.OnTimeDay30;
            bool a60Chosen = Data.ChosenContract == ContractId.A && Data.ActiveScenario == PaymentScenario.LateDay60;

            if (ShowB) PlotSeries(vh, r, Data.B_Day0, colB, bChosen ? 4.8f : 3.0f, bChosen ? 7.5f : 5.5f);
            if (ShowA30) PlotSeries(vh, r, Data.A_Day30, colA30, a30Chosen ? 4.8f : 3.0f, a30Chosen ? 7.5f : 5.5f);
            if (ShowA60) PlotSeries(vh, r, Data.A_Day60, colA60, a60Chosen ? 4.8f : 3.0f, a60Chosen ? 7.5f : 5.5f);
        }

        void PlotSeries(VertexHelper vh, Rect r, ContractOutcome o, Color col, float thickness, float dotR)
        {
            // Đường bậc thang (STEP CHART): giữ nguyên số dư tiền mặt cho tới ĐÚNG ngày thu tiền rồi nhảy thẳng đứng 1 lần!
            Vector2 p0 = MapPoint(0f, o.Day0.CumulativeCash, r);
            Vector2 p30Pre = MapPoint(0.5f, o.Day0.CumulativeCash, r);
            Vector2 p30Post = MapPoint(0.5f, o.Day30.CumulativeCash, r);
            Vector2 p60Pre = MapPoint(1f, o.Day30.CumulativeCash, r);
            Vector2 p60Post = MapPoint(1f, o.Day60.CumulativeCash, r);

            // Segment Day 0 -> Day 30 (flat!)
            AddLine(vh, p0, p30Pre, thickness, col);
            // Jump at Day 30 if cash changed (A Day 30 collects here!)
            if (o.Day30.CumulativeCash != o.Day0.CumulativeCash)
                AddLine(vh, p30Pre, p30Post, thickness, col);
            // Segment Day 30 -> Day 60 (flat!)
            AddLine(vh, p30Post, p60Pre, thickness, col);
            // Jump at Day 60 if cash changed (A Day 60 collects here!)
            if (o.Day60.CumulativeCash != o.Day30.CumulativeCash)
                AddLine(vh, p60Pre, p60Post, thickness, col);

            AddDot(vh, p0, dotR, col);
            AddDot(vh, p30Post, dotR, col);
            if (o.Day30.CumulativeCash != o.Day0.CumulativeCash)
                AddDot(vh, p30Pre, dotR * 0.72f, col);
            if (o.Day60.CumulativeCash != o.Day30.CumulativeCash)
                AddDot(vh, p60Pre, dotR * 0.72f, col);
            AddDot(vh, p60Post, dotR, col);
        }

        static void AddLine(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color c)
        {
            Vector2 dir = (b - a).normalized;
            Vector2 n = new Vector2(-dir.y, dir.x) * (thickness * 0.5f);
            int idx = vh.currentVertCount;
            vh.AddVert(a - n, c, Vector2.zero);
            vh.AddVert(a + n, c, Vector2.zero);
            vh.AddVert(b + n, c, Vector2.zero);
            vh.AddVert(b - n, c, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        static void AddDot(VertexHelper vh, Vector2 center, float radius, Color c)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(center + new Vector2(-radius, -radius), c, Vector2.zero);
            vh.AddVert(center + new Vector2(-radius, radius), c, Vector2.zero);
            vh.AddVert(center + new Vector2(radius, radius), c, Vector2.zero);
            vh.AddVert(center + new Vector2(radius, -radius), c, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        void RefreshLabels()
        {
            foreach (var l in _labels)
                if (l != null) Destroy(l.gameObject);
            _labels.Clear();
            if (!HasData) return;

            var r = rectTransform.rect;
            if (r.width < 100f || r.height < 80f) return;

            // Y ticks cleanly in left margin (ZERO overlap with Day 0 dot/lines!)
            float[] ticks = { 100f, 0f, -450f, -900f };
            foreach (float val in ticks)
            {
                Vector2 p = MapPoint(0f, val, r);
                SpawnText($"{val:0}", new Vector2(r.xMin + 28f, p.y), new Vector2(54f, 22f), PortTripUiTheme.InkMuted, 12.5f, TextAlignmentOptions.MidlineRight);
            }

            // X ticks
            string d0 = PortTripLoc.Current == LangCode.VI ? "Ngày 0" : "第0天";
            string d30 = PortTripLoc.Current == LangCode.VI ? "Ngày 30" : "第30天";
            string d60 = PortTripLoc.Current == LangCode.VI ? "Ngày 60" : "第60天";
            SpawnText(d0, new Vector2(MapPoint(0f, MinY, r).x, r.yMin + 14f), new Vector2(88f, 22f), PortTripUiTheme.Ink, 13.5f, TextAlignmentOptions.Center, true);
            SpawnText(d30, new Vector2(MapPoint(0.5f, MinY, r).x, r.yMin + 14f), new Vector2(88f, 22f), PortTripUiTheme.Ink, 13.5f, TextAlignmentOptions.Center, true);
            SpawnText(d60, new Vector2(MapPoint(1f, MinY, r).x, r.yMin + 14f), new Vector2(88f, 22f), PortTripUiTheme.Ink, 13.5f, TextAlignmentOptions.Center, true);

            // End value tags cleanly placed in right margin (ONLY for accepted buyers!)
            float xEnd = MapPoint(1f, 0f, r).x + 56f;
            float baseTop = MapPoint(1f, ShowA30 ? Data.A_Day30.Day60.CumulativeCash : (ShowB ? Data.B_Day0.Day60.CumulativeCash : Data.A_Day60.Day60.CumulativeCash), r).y;
            if (ShowA30) SpawnText($"A30: {Data.A_Day30.FinalProfit:+#;-#;0}", new Vector2(xEnd, baseTop + 20f), new Vector2(96f, 20f), PortTripUiTheme.HighlightA, 12.5f, TextAlignmentOptions.MidlineLeft, true);
            if (ShowB) SpawnText($"B: {Data.B_Day0.FinalProfit:+#;-#;0}", new Vector2(xEnd, baseTop), new Vector2(96f, 20f), PortTripUiTheme.HighlightB, 12.5f, TextAlignmentOptions.MidlineLeft, true);
            if (ShowA60) SpawnText($"A60: {Data.A_Day60.FinalProfit:+#;-#;0}", new Vector2(xEnd, baseTop - 20f), new Vector2(96f, 20f), PortTripUiTheme.HighlightA60, 12.5f, TextAlignmentOptions.MidlineLeft, true);

            // Day 0 dip label cleanly BELOW the point ONLY when A is plotted!
            if (ShowA30 || ShowA60)
            {
                var srcA = ShowA30 ? Data.A_Day30 : Data.A_Day60;
                Vector2 pDip = MapPoint(0f, srcA.Day0.CumulativeCash, r);
                string tag = "";
                if (Data.ExpressFee > 0 && Data.DrivingLate) tag = $" (−{Data.ExpressFee}−5)";
                else if (Data.ExpressFee > 0) tag = $" (−{Data.ExpressFee})";
                else if (Data.DrivingLate) tag = " (−5)";
                string dipTxt = $"A: {srcA.Day0.CumulativeCash}{tag}";
                SpawnText(dipTxt, new Vector2(pDip.x + 30f, pDip.y - 18f), new Vector2(126f, 20f), PortTripUiTheme.HighlightA60, 11.8f, TextAlignmentOptions.Center, true);
            }
        }

        void SpawnText(string text, Vector2 anchoredPos, Vector2 size, Color col, float fs, TextAlignmentOptions align, bool bold = false)
        {
            var t = PortTripUiTheme.Label(transform, _font, text, fs, bold ? FontStyles.Bold : FontStyles.Normal, col, align, false);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;
            _labels.Add(t);
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            if (HasData)
            {
                SetVerticesDirty();
                RefreshLabels();
            }
        }
    }
}
