using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.UI
{
    public enum Lang { VI = 0, EN = 1, ZH = 2 }

    // Resources/loc.txt: key|vi|en|zh (hỗ trợ mở rộng thêm cột ngôn ngữ tự động)
    public static class Localization
    {
        public static Lang Current = Lang.VI;
        static Dictionary<string, string[]> _table;

        public static void Reload() => _table = null;

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            EnsureLoaded();
            if (!_table.TryGetValue(key, out var row)) return key;
            int idx = (int)Current + 1;
            return idx < row.Length && !string.IsNullOrEmpty(row[idx]) ? row[idx] : row[1];
        }

        public static string F(string key, params object[] args)
        {
            string pattern = T(key);
            try { return string.Format(pattern, args); }
            catch (FormatException) { return pattern; }
        }

        static void EnsureLoaded()
        {
            if (_table != null) return;
            _table = new Dictionary<string, string[]>(StringComparer.Ordinal);
            var asset = Resources.Load<TextAsset>("loc");
            if (asset == null || string.IsNullOrEmpty(asset.text)) return;

            int expectedCols = Enum.GetValues(typeof(Lang)).Length + 1;
            string text = asset.text.TrimStart('\uFEFF'); // xử lý UTF-8 BOM nếu có
            foreach (var rawLine in text.Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var cols = line.Split('|');
                if (cols.Length >= expectedCols && !string.IsNullOrEmpty(cols[0]))
                    _table[cols[0].Trim()] = cols;
            }
        }
    }
}
