#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    // Trích xuất tập ký tự NFC duy nhất từ 3 cột giá trị trong loc.txt sang Editor/Charset.txt (không đóng kèm vào Player)
    public static class LocCharsetExporter
    {
        public const string CharsetPath = "Assets/_Project/Editor/Charset.txt";

        [MenuItem("Tools/Mua Vang/Export TMP Charset from loc.txt")]
        public static void ExportCharset()
        {
            string src = Path.Combine(Application.dataPath, "_Project/Resources/loc.txt");
            if (!File.Exists(src))
            {
                Debug.LogError("Không tìm thấy Assets/_Project/Resources/loc.txt");
                return;
            }

            var chars = new HashSet<char>("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz.,:;+-*/%()[]{}|?!→←▲●✓−≥≤—·–…'\" _×▶▼ễựằớộử");
            string text = File.ReadAllText(src, Encoding.UTF8).TrimStart('\uFEFF').Replace("\r\n", "\n");
            foreach (var rawLine in text.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var cols = line.Split('|');
                if (cols.Length != 4) continue;
                for (int i = 1; i < 4; i++)
                {
                    string normalized = cols[i].Replace("\\n", "\n").Normalize(NormalizationForm.FormC);
                    foreach (char c in normalized)
                        if (!char.IsControl(c)) chars.Add(c);
                }
            }

            string ordered = new string(chars.OrderBy(c => c).ToArray());
            string dst = Path.Combine(Application.dataPath, "_Project/Editor/Charset.txt");
            File.WriteAllText(dst, ordered, new UTF8Encoding(false));

            string oldDst = Path.Combine(Application.dataPath, "_Project/Resources/tmp_charset.txt");
            if (File.Exists(oldDst)) File.Delete(oldDst);

            AssetDatabase.Refresh();
            Debug.Log($"Đã xuất {ordered.Length} ký tự NFC duy nhất sang {CharsetPath}");
        }
    }
}
#endif
