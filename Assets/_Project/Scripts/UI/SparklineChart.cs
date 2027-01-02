using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    // Biểu đồ đường 2 chuỗi phân biệt mù màu:
    // Tiền mặt = nét liền Emerald + chấm tròn; Lợi nhuận = nét đứt Gold + chấm hình thoi; trục 0.0 rõ + mốc tháng
    public sealed class SparklineChart : MaskableGraphic
    {
        readonly List<float> _cash = new List<float>();
        readonly List<float> _profit = new List<float>();
        public int RebuildVersion { get; private set; }
        public float CurrentMin { get; private set; } = -1f;
        public float CurrentMax { get; private set; } = 7f;
        public Action<float, float> OnRangeChanged;
        public Action<Vector2, Vector2, int> OnEndPointsUpdated; // (cashNorm, profitNorm, count)

        public void SetData(IReadOnlyList<float> cash, IReadOnlyList<float> profit)
        {
            if (ListEquals(_cash, cash) && ListEquals(_profit, profit)) return;

            _cash.Clear();
            _profit.Clear();
            if (cash != null) _cash.AddRange(cash);
            if (profit != null) _profit.AddRange(profit);

            float minV = -1f, maxV = 7f;
            for (int i = 0; i < _cash.Count; i++) { if (_cash[i] < minV) minV = _cash[i]; if (_cash[i] > maxV) maxV = _cash[i]; }
            for (int i = 0; i < _profit.Count; i++) { if (_profit[i] < minV) minV = _profit[i]; if (_profit[i] > maxV) maxV = _profit[i]; }
            CurrentMin = minV;
            CurrentMax = maxV;
            OnRangeChanged?.Invoke(minV, maxV);

            float span = Mathf.Max(1f, maxV - minV);
            if (_cash.Count >= 2 && _profit.Count >= 2)
            {
                float cNorm = (_cash[_cash.Count - 1] - minV) / span;
                float pNorm = (_profit[_profit.Count - 1] - minV) / span;
                OnEndPointsUpdated?.Invoke(new Vector2(1f, cNorm), new Vector2(1f, pNorm), _cash.Count);
            }
            else
            {
                OnEndPointsUpdated?.Invoke(Vector2.zero, Vector2.zero, _cash.Count);
            }

            RebuildVersion++;
            SetVerticesDirty();
        }

        static bool ListEquals(List<float> a, IReadOnlyList<float> b)
        {
            int countB = b == null ? 0 : b.Count;
            if (a.Count != countB) return false;
            for (int i = 0; i < a.Count; i++)
                if (!Mathf.Approximately(a[i], b[i])) return false;
            return true;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            if (r.width < 10 || r.height < 10) return;

            float padX = 12f, padY = 14f;
            float w = r.width - padX * 2f;
            float h = r.height - padY * 2f;

            float minV = CurrentMin, maxV = CurrentMax;
            float span = Mathf.Max(1f, maxV - minV);

            // Grid ticks (0.0 axis emphasized + vertical month ticks)
            float zeroY = r.yMin + padY + (0f - minV) / span * h;
            AddSegment(vh, new Vector2(r.xMin + padX, zeroY), new Vector2(r.xMax - padX, zeroY), 1.8f, new Color(1f, 1f, 1f, 0.34f));

            int tickCount = Mathf.Max(2, _cash.Count);
            float tickStep = w / Mathf.Max(1, tickCount - 1);
            for (int i = 0; i < tickCount; i++)
            {
                float tx = r.xMin + padX + i * tickStep;
                AddSegment(vh, new Vector2(tx, zeroY - 3.5f), new Vector2(tx, zeroY + 3.5f), 1.0f, new Color(1f, 1f, 1f, 0.22f));
            }

            DrawSolidWithCircles(vh, _cash, r, padX, padY, w, h, minV, span, UITheme.Emerald, 2.8f);
            DrawDashedWithDiamonds(vh, _profit, r, padX, padY, w, h, minV, span, UITheme.Gold, 2.8f);
        }

        static void DrawSolidWithCircles(VertexHelper vh, List<float> data, Rect r, float padX, float padY, float w, float h, float minV, float span, Color col, float thickness)
        {
            if (data.Count < 2) return;
            float stepX = w / Mathf.Max(1, data.Count - 1);
            var prev = new Vector2(r.xMin + padX, r.yMin + padY + (data[0] - minV) / span * h);
            AddOctagonDot(vh, prev, 3.6f, col);
            for (int i = 1; i < data.Count; i++)
            {
                var curr = new Vector2(r.xMin + padX + i * stepX, r.yMin + padY + (data[i] - minV) / span * h);
                AddSegment(vh, prev, curr, thickness, col);
                AddOctagonDot(vh, curr, i == data.Count - 1 ? 5.0f : 3.2f, col);
                prev = curr;
            }
        }

        static void DrawDashedWithDiamonds(VertexHelper vh, List<float> data, Rect r, float padX, float padY, float w, float h, float minV, float span, Color col, float thickness)
        {
            if (data.Count < 2) return;
            float stepX = w / Mathf.Max(1, data.Count - 1);
            var prev = new Vector2(r.xMin + padX, r.yMin + padY + (data[0] - minV) / span * h);
            AddDiamond(vh, prev, 4.2f, col);
            for (int i = 1; i < data.Count; i++)
            {
                var curr = new Vector2(r.xMin + padX + i * stepX, r.yMin + padY + (data[i] - minV) / span * h);
                AddDashedSegment(vh, prev, curr, thickness, 7f, 4.5f, col);
                AddDiamond(vh, curr, i == data.Count - 1 ? 5.8f : 3.8f, col);
                prev = curr;
            }
        }

        static void AddDashedSegment(VertexHelper vh, Vector2 a, Vector2 b, float thickness, float dashLen, float gapLen, Color col)
        {
            Vector2 delta = b - a;
            float len = delta.magnitude;
            if (len < 0.01f) return;
            Vector2 dir = delta / len;
            float dist = 0f;
            while (dist < len)
            {
                float end = Mathf.Min(len, dist + dashLen);
                AddSegment(vh, a + dir * dist, a + dir * end, thickness, col);
                dist = end + gapLen;
            }
        }

        static void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, float thickness, Color col)
        {
            var dir = (b - a).normalized;
            var perp = new Vector2(-dir.y, dir.x) * (thickness * 0.5f);
            int idx = vh.currentVertCount;
            vh.AddVert(a - perp, col, Vector2.zero);
            vh.AddVert(a + perp, col, Vector2.zero);
            vh.AddVert(b + perp, col, Vector2.zero);
            vh.AddVert(b - perp, col, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        static void AddDiamond(VertexHelper vh, Vector2 c, float radius, Color col)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(c + new Vector2(0f, radius), col, Vector2.zero);
            vh.AddVert(c + new Vector2(radius, 0f), col, Vector2.zero);
            vh.AddVert(c + new Vector2(0f, -radius), col, Vector2.zero);
            vh.AddVert(c + new Vector2(-radius, 0f), col, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }

        static void AddOctagonDot(VertexHelper vh, Vector2 c, float radius, Color col)
        {
            const int segs = 8;
            int center = vh.currentVertCount;
            vh.AddVert(c, col, Vector2.zero);
            for (int i = 0; i < segs; i++)
            {
                float ang = i * (Mathf.PI * 2f / segs);
                vh.AddVert(c + new Vector2(Mathf.Cos(ang) * radius, Mathf.Sin(ang) * radius), col, Vector2.zero);
            }
            for (int i = 0; i < segs; i++)
            {
                int next = (i + 1) % segs;
                vh.AddTriangle(center, center + 1 + i, center + 1 + next);
            }
        }
    }
}
