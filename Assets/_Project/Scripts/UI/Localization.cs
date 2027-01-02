using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.UI
{
    public enum Lang { VI = 0, EN = 1, ZH = 2 }

    // Resources/loc.txt: key|vi|en|zh (UTF-8, không nhận dòng sai số cột, giải mã \\n -> newline thật)
    public static class Localization
    {
        public const string LangPrefKey = "MuaVang_Lang";
        public const Lang DefaultLang = Lang.ZH;

        static bool _langLoaded;
        static Lang _current = DefaultLang;

        public static Lang Current
        {
            get
            {
                if (!_langLoaded) LoadSavedLang();
                return _current;
            }
            set
            {
                _langLoaded = true;
                _current = Enum.IsDefined(typeof(Lang), value) ? value : DefaultLang;
                PlayerPrefs.SetInt(LangPrefKey, (int)_current);
                PlayerPrefs.Save();
            }
        }

        public static void LoadSavedLang()
        {
            _langLoaded = true;
            int raw = PlayerPrefs.GetInt(LangPrefKey, (int)DefaultLang);
            _current = Enum.IsDefined(typeof(Lang), raw) ? (Lang)raw : DefaultLang;
        }

        static Dictionary<string, string[]> _table;

        public static void Reload() => _table = null;

        public static bool HasKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return false;
            EnsureLoaded();
            return _table.ContainsKey(key);
        }

        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            EnsureLoaded();
            if (!_table.TryGetValue(key, out var row))
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.LogWarning($"[Localization] Missing key: {key}");
#endif
                return key;
            }
            int idx = (int)Current + 1;
            return idx < row.Length && !string.IsNullOrEmpty(row[idx]) ? row[idx] : row[1];
        }

        // Culture xác định theo ngôn ngữ game (hiện dùng InvariantCulture để khớp dấu '.' của loc.txt/KPI/CLI trên mọi OS)
        public static System.Globalization.CultureInfo FormatCulture => Current switch
        {
            Lang.VI => System.Globalization.CultureInfo.InvariantCulture,
            Lang.EN => System.Globalization.CultureInfo.InvariantCulture,
            Lang.ZH => System.Globalization.CultureInfo.InvariantCulture,
            _ => System.Globalization.CultureInfo.InvariantCulture
        };

        public static string F(string key, params object[] args)
        {
            string pattern = T(key);
            try { return string.Format(FormatCulture, pattern, args); }
            catch (FormatException ex)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.LogWarning($"[Localization] FormatException for key '{key}': {ex.Message}");
#endif
                return pattern;
            }
        }

        static void EnsureLoaded()
        {
            if (_table != null) return;
            _table = new Dictionary<string, string[]>(StringComparer.Ordinal);
            var asset = Resources.Load<TextAsset>("loc");
            if (asset == null || string.IsNullOrEmpty(asset.text))
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.LogWarning("[Localization] Missing Resources/loc.txt");
#endif
                return;
            }

            int expectedCols = Enum.GetValues(typeof(Lang)).Length + 1;
            string text = asset.text.TrimStart('\uFEFF').Replace("\r\n", "\n");
            foreach (var rawLine in text.Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var cols = line.Split('|');
                if (cols.Length != expectedCols || string.IsNullOrWhiteSpace(cols[0]))
                {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                    Debug.LogWarning($"[Localization] Skipped malformed line (cols={cols.Length}): {line}");
#endif
                    continue;
                }
                for (int i = 1; i < cols.Length; i++)
                    cols[i] = cols[i].Replace("\\n", "\n");

                string key = cols[0].Trim();
                if (!_table.ContainsKey(key))
                    _table[key] = cols;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                else
                    Debug.LogWarning($"[Localization] Duplicate key ignored: {key}");
#endif
            }
        }
    }
}
