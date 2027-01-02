using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game.PortTrip.Core;
using UnityEngine;

namespace Game.PortTrip.Runtime
{
    /// <summary>
    /// Isolated r7 anonymous history storage (never touches r1..r6 PortTripHistory.json!).
    /// Uses file storage on Win64/Desktop and PlayerPrefs with try/catch on WebGL.
    /// </summary>
    public static class PortTripR7HistoryService
    {
        public const string WebPrefsKey = "PortTripR7_History_v1";
        public static string CustomPathOverride;

        public static string FilePath => !string.IsNullOrEmpty(CustomPathOverride)
            ? CustomPathOverride
            : Path.Combine(Application.persistentDataPath, "PortTripR7History.json");

        public static List<R7SessionRecord> Load()
        {
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                if (!PlayerPrefs.HasKey(WebPrefsKey)) return new List<R7SessionRecord>();
                string json = PlayerPrefs.GetString(WebPrefsKey, "");
                return PortTripR7HistoryCodec.Deserialize(json);
#else
                string path = FilePath;
                if (!File.Exists(path)) return new List<R7SessionRecord>();
                string json = File.ReadAllText(path, Encoding.UTF8);
                return PortTripR7HistoryCodec.Deserialize(json);
#endif
            }
            catch
            {
                return new List<R7SessionRecord>();
            }
        }

        public static string SaveNew(R7ErpBreakdown erp, R7DemoPreset preset, LangCode lang)
        {
            var list = Load();
            int rng = UnityEngine.Random.Range(1000, 1679000);
            string code = PortTripR7Economy.GenerateSessionCode(DateTime.UtcNow, rng);
            var rec = new R7SessionRecord
            {
                SessionCode = code,
                SavedAtIso = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Preset = preset.ToString(),
                Buyer = erp.BuyerCode,
                Grade = erp.Grade.ToString(),
                Incoterm = erp.Incoterm.ToString(),
                PayTerm = erp.PayTerm.ToString(),
                PaymentDays = erp.PaymentDays,
                UsedCoFta = erp.UsedCoFta,
                UsedAutoDrive = erp.UsedAutoDrive,
                DrivingLate = erp.DrivingLate,
                ElapsedSeconds = erp.ElapsedSeconds,
                DeadlineSeconds = erp.DeadlineSeconds,
                GrossRevenue = erp.GrossSalesRevenue,
                NetProfit = erp.NetProfit,
                Rank = erp.RankGrade,
                Lang = lang == LangCode.EN ? "EN" : "ZH"
            };
            list.Insert(0, rec);
            while (list.Count > R7Constants.MaxHistoryRecords)
                list.RemoveAt(list.Count - 1);

            string json = PortTripR7HistoryCodec.Serialize(list);
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                PlayerPrefs.SetString(WebPrefsKey, json);
                PlayerPrefs.Save();
            }
            catch { }
#else
            WriteAtomic(json);
#endif
            return code;
        }

        public static void Clear()
        {
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                PlayerPrefs.DeleteKey(WebPrefsKey);
                PlayerPrefs.Save();
#else
                if (File.Exists(FilePath)) File.Delete(FilePath);
#endif
            }
            catch { }
        }

        static void WriteAtomic(string json)
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            try
            {
                string path = FilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, json, Encoding.UTF8);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PortTripR7History] Save warning: " + ex.Message);
            }
#endif
        }
    }
}
