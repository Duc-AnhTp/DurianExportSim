#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    // Trích xuất tập ký tự duy nhất từ Resources/loc.txt để tạo TextMeshPro Font Asset tối ưu dung lượng (VI-EN-ZH)
    public static class LocCharsetExporter
    {
        [MenuItem("Tools/Mua Vang/Export TMP Charset from loc.txt")]
        public static void ExportCharset()
        {
            string src = Path.Combine(Application.dataPath, "_Project/Resources/loc.txt");
            if (!File.Exists(src))
            {
                Debug.LogError("Không tìm thấy Assets/_Project/Resources/loc.txt");
                return;
            }
            var chars = new HashSet<char>("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz.,:;+-*/%()[]|?!→←▲●✓− ");
            foreach (char c in File.ReadAllText(src, Encoding.UTF8))
                if (!char.IsControl(c)) chars.Add(c);

            string ordered = new string(chars.OrderBy(c => c).ToArray());
            string dst = Path.Combine(Application.dataPath, "_Project/Resources/tmp_charset.txt");
            File.WriteAllText(dst, ordered, new UTF8Encoding(false));
            AssetDatabase.Refresh();
            Debug.Log($"Đã xuất {ordered.Length} ký tự duy nhất sang Assets/_Project/Resources/tmp_charset.txt");
        }
    }
}
#endif
