using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    // Biểu đồ đường 2 chuỗi (Tiền mặt & Lợi nhuận tích lũy) vẽ trực tiếp trên uGUI
    public sealed class SparklineChart : MaskableGraphic
    {
        readonly List<float> _cash = new List<float>();
        readonly List<float> _profit = new List<float>();
        public int RebuildVersion { get; private set; }
        public float CurrentMin { get; private set; } = -1f;
        public float CurrentMax { get; private set; } = 7f;
        public System.Action<float, float> OnRangeChanged;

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

            float padX = 12f, padY = 12f;
            float w = r.width - padX * 2f;
            float h = r.height - padY * 2f;

            float minV = -1f, maxV = 7f;
            foreach (var v in _cash) { if (v < minV) minV = v; if (v > maxV) maxV = v; }
            foreach (var v in _profit) { if (v < minV) minV = v; if (v > maxV) maxV = v; }
            float span = Mathf.Max(1f, maxV - minV);

            float zeroY = r.yMin + padY + (0f - minV) / span * h;
            AddSegment(vh, new Vector2(r.xMin + padX, zeroY), new Vector2(r.xMax - padX, zeroY), 1.2f, new Color(1f, 1f, 1f, 0.16f));

            DrawSeries(vh, _cash, r, padX, padY, w, h, minV, span, UITheme.Emerald, 2.8f);
            DrawSeries(vh, _profit, r, padX, padY, w, h, minV, span, UITheme.Gold, 3.0f);
        }

        static void DrawSeries(VertexHelper vh, List<float> data, Rect r, float padX, float padY, float w, float h, float minV, float span, Color col, float thickness)
        {
            if (data.Count < 2) return;
            float stepX = w / Mathf.Max(1, data.Count - 1);
            var prev = new Vector2(r.xMin + padX, r.yMin + padY + (data[0] - minV) / span * h);
            for (int i = 1; i < data.Count; i++)
            {
                var curr = new Vector2(r.xMin + padX + i * stepX, r.yMin + padY + (data[i] - minV) / span * h);
                AddSegment(vh, prev, curr, thickness, col);
                prev = curr;
            }
            AddDot(vh, prev, 4.5f, col);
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

        static void AddDot(VertexHelper vh, Vector2 c, float radius, Color col)
        {
            int idx = vh.currentVertCount;
            vh.AddVert(c + new Vector2(-radius, -radius), col, Vector2.zero);
            vh.AddVert(c + new Vector2(-radius, radius), col, Vector2.zero);
            vh.AddVert(c + new Vector2(radius, radius), col, Vector2.zero);
            vh.AddVert(c + new Vector2(radius, -radius), col, Vector2.zero);
            vh.AddTriangle(idx, idx + 1, idx + 2);
            vh.AddTriangle(idx, idx + 2, idx + 3);
        }
    }
}
