using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game.PortTrip.Core;
using UnityEngine;

namespace Game.PortTrip.Runtime
{
    public static class PortTripHistoryService
    {
        public static string CustomPathOverride;
        public static string FilePath => !string.IsNullOrEmpty(CustomPathOverride)
            ? CustomPathOverride
            : Path.Combine(Application.persistentDataPath, "PortTripHistory.json");

        public static List<TripSessionRecord> Load()
        {
            try
            {
                string path = FilePath;
                if (!File.Exists(path)) return new List<TripSessionRecord>();
                string json = File.ReadAllText(path, Encoding.UTF8);
                return PortTripHistoryCodec.Deserialize(json);
            }
            catch
            {
                return new List<TripSessionRecord>();
            }
        }

        public static string SaveNew(TripComparison comp, LangCode lang)
        {
            var list = Load();
            int rng = UnityEngine.Random.Range(1000, 1679000);
            string code = PortTripState.GenerateSessionCode(DateTime.UtcNow, rng);
            var rec = PortTripCalculator.ToSessionRecord(code, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), comp, lang);
            list.Insert(0, rec);
            while (list.Count > PortTripConstants.MaxHistoryRecords)
                list.RemoveAt(list.Count - 1);

            WriteAtomic(PortTripHistoryCodec.Serialize(list));
            return code;
        }

        public static void Clear()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
            }
            catch { }
        }

        static void WriteAtomic(string json)
        {
            try
            {
                string path = FilePath;
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, json, Encoding.UTF8);
                if (File.Exists(path))
                    File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PortTripHistory] Save warning: " + ex.Message);
            }
        }
    }
}
