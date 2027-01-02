using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Game.PortTrip.Core;
using UnityEngine;
using UnityEngine.Networking;

namespace Game.PortTrip.Runtime
{
    /// <summary>在客户端与云端之间同步运输记录，使用持久化队列、幂等键和指数退避避免重复提交。</summary>
    public sealed class PortTripR7CloudService : MonoBehaviour
    {
        public const string DefaultCloudOrigin = "https://porttrip-cloud-erp.porttrip-cloud-erp-worker.workers.dev";
        public const string NickPrefsKey = "PortTripR7_CloudNickname_v1";
        public const string QueuePrefsKey = "PortTripR7_CloudQueue_v1";
        public const string ConfigFileName = "PortTripCloudConfig.json";
        public const int MaxQueueItems = 50;

        /// <summary>启用离线开关后禁止发送网络请求。</summary>
        public static bool OfflineOnlyOverride;
        public static string CustomQueuePathOverride;

        public bool LocalOnly { get; private set; }
        public bool IsOfflineOnly { get; private set; }
        public string ApiBaseUrl { get; private set; } = "";
        public string Nickname { get; private set; } = "PortTrader";
        public R7CloudSyncState State { get; private set; } = R7CloudSyncState.Idle;
        public string LastStatusDetail { get; private set; } = "";
        public int PendingCount => _queue.Count;
        public int LastLeaderboardRank { get; private set; }
        public int TotalCloudSessions { get; private set; }

        public event Action OnStatusChanged;

        readonly List<R7DecisionTrace> _queue = new List<R7DecisionTrace>();
        bool _isFlushing, _compatibleServer;
        float _nextRetryTime;
        float _retryDelaySec = 6f;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string PortTripCloud_GetOrigin();
        [DllImport("__Internal")] internal static extern string PortTripCloud_GetQueryParam(string name);
        [DllImport("__Internal")] static extern void PortTripCloud_NotifySynced(string sessionCode, int netProfit);
#endif

        string QueueFilePath => !string.IsNullOrEmpty(CustomQueuePathOverride)
            ? CustomQueuePathOverride
            : Path.Combine(Application.persistentDataPath, "PortTripR7CloudQueue.json");

        public string ClientPlatformTag
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return "webgl";
#else
                return "win64";
#endif
            }
        }

        void Awake()
        {
            LoadApiBaseUrl();
            LoadNickname();
            if (!LocalOnly) LoadQueue();
        }

        void Start()
        {
            if (LocalOnly) { SetState(R7CloudSyncState.LocalOnly, ""); return; }
            if (IsOfflineOnly)
            {
                SetState(R7CloudSyncState.OfflineQueued, "Offline mode (no network)");
                return;
            }
            StartCoroutine(ProbeHealthCoroutine());
            if (_queue.Count > 0)
            {
                _nextRetryTime = Time.realtimeSinceStartup + 2.5f;
            }
        }

        void Update()
        {
            if (IsOfflineOnly) return;
            if (!_isFlushing && _queue.Count > 0 && !string.IsNullOrEmpty(ApiBaseUrl) && Time.realtimeSinceStartup >= _nextRetryTime)
            {
                StartCoroutine(FlushQueueCoroutine());
            }
        }

        void LoadApiBaseUrl()
        {
            IsOfflineOnly = OfflineOnlyOverride;
            // 优先读取命令行传入的离线或服务地址选项。
            try
            {
                var args = Environment.GetCommandLineArgs();
                for (int i = 0; i < args.Length; i++)
                {
                    if (args[i] == "-cloud-offline")
                    {
                        IsOfflineOnly = true;
                        ApiBaseUrl = "";
                        return;
                    }
                    if (args[i] == "-cloud-api" && i + 1 < args.Length && IsSafeHttpUrl(args[i + 1]))
                    {
                        string u = args[i + 1].TrimEnd('/');
                        IsOfflineOnly = false;
                        ApiBaseUrl = u;
                        return;
                    }
                }
            }
            catch { }

            if (IsOfflineOnly)
            {
                ApiBaseUrl = "";
                return;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            // 网页端使用查询参数或同源服务。
            try
            {
                string origin = PortTripCloud_GetOrigin();
                // 本地网页只在本机保存历史记录，不向正式环境提交。
                if (Uri.TryCreate(origin, UriKind.Absolute, out var localUri) && localUri.IsLoopback)
                {
                    LocalOnly = IsOfflineOnly = true;
                    return;
                }
                string qApi = PortTripCloud_GetQueryParam("api");
                if (IsSafeHttpUrl(qApi))
                {
                    ApiBaseUrl = qApi.TrimEnd('/');
                    return;
                }
                if (IsSafeHttpUrl(origin))
                {
                    ApiBaseUrl = origin.TrimEnd('/');
                    return;
                }
            }
            catch { }
#else
            // 桌面端可在可执行文件旁读取可选的服务配置。
            try
            {
                string appDir = Path.GetDirectoryName(Application.dataPath);
                if (!string.IsNullOrEmpty(appDir))
                {
                    string cfg = Path.Combine(appDir, ConfigFileName);
                    if (File.Exists(cfg))
                    {
                        string text = File.ReadAllText(cfg, Encoding.UTF8);
                        string parsed = ExtractJsonString(text, "apiBaseUrl");
                        if (IsSafeHttpUrl(parsed))
                        {
                            ApiBaseUrl = parsed.TrimEnd('/');
                            return;
                        }
                    }
                }
            }
            catch { }
#endif
            if (IsSafeHttpUrl(DefaultCloudOrigin))
                ApiBaseUrl = DefaultCloudOrigin.TrimEnd('/');
            else
                ApiBaseUrl = "";
        }

        void LoadNickname()
        {
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                string qNick = PortTripCloud_GetQueryParam("nick");
                if (!string.IsNullOrEmpty(qNick))
                {
                    string cleaned = R7NicknameValidator.Normalize(qNick);
                    if (R7NicknameValidator.IsValid(cleaned))
                    {
                        Nickname = cleaned;
                        PlayerPrefs.SetString(NickPrefsKey, Nickname);
                        PlayerPrefs.Save();
                        return;
                    }
                }
#endif
                string saved = PlayerPrefs.GetString(NickPrefsKey, "PortTrader");
                Nickname = R7NicknameValidator.SanitizeOrDefault(saved, "PortTrader");
            }
            catch
            {
                Nickname = "PortTrader";
            }
        }

        public bool TrySetNickname(string raw)
        {
            string norm = R7NicknameValidator.Normalize(raw);
            if (!R7NicknameValidator.IsValid(norm)) return false;
            Nickname = norm;
            try
            {
                PlayerPrefs.SetString(NickPrefsKey, Nickname);
                PlayerPrefs.Save();
            }
            catch { }
            OnStatusChanged?.Invoke();
            return true;
        }

        public void TriggerManualSync()
        {
            if (LocalOnly) return;
            if (IsOfflineOnly) { SetState(R7CloudSyncState.OfflineQueued, "Offline mode"); return; }
            if (_isFlushing) return;
            if (_queue.Count > 0) StartCoroutine(FlushQueueCoroutine());
            else StartCoroutine(ProbeHealthCoroutine());
        }

        public void EnqueueAndSubmit(R7DecisionTrace trace)
        {
            if (LocalOnly || trace == null || string.IsNullOrEmpty(trace.IdempotencyKey)) return;
            trace.Nickname = R7NicknameValidator.SanitizeOrDefault(Nickname, "PortTrader");
            trace.ClientPlatform = ClientPlatformTag;
            trace.CreatedAtIso = DateTime.UtcNow.ToString("o");

            // 同一条记录只入队一次。
            if (!_queue.Exists(q => q.IdempotencyKey == trace.IdempotencyKey))
            {
                _queue.Add(trace);
                while (_queue.Count > MaxQueueItems)
                    _queue.RemoveAt(0);
                SaveQueue();
            }

            if (IsOfflineOnly || string.IsNullOrEmpty(ApiBaseUrl))
            {
                SetState(R7CloudSyncState.OfflineQueued, IsOfflineOnly ? "Offline mode" : "No API URL configured");
                return;
            }

            _nextRetryTime = Time.realtimeSinceStartup;
            if (!_isFlushing) StartCoroutine(FlushQueueCoroutine());
        }

        public IEnumerator ProbeHealthCoroutine()
        {
            if (IsOfflineOnly || string.IsNullOrEmpty(ApiBaseUrl))
            {
                SetState(R7CloudSyncState.OfflineQueued, IsOfflineOnly ? "Offline mode" : "API URL empty");
                yield break;
            }
            if (State == R7CloudSyncState.Checking) yield break;
            _compatibleServer = false;
            SetState(R7CloudSyncState.Checking, "");
            using (var req = UnityWebRequest.Get(ApiBaseUrl + "/api/health"))
            {
                req.timeout = 8;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                {
                    string body = req.downloadHandler != null ? req.downloadHandler.text : "";
                    if (ExtractJsonString(body, "db") != "connected")
                    {
                        SetState(R7CloudSyncState.Error, "No SQL connection");
                        yield break;
                    }
                    if (ExtractJsonInt(body, "baseSlaSeconds") != R7Constants.BaseSlaSeconds)
                    {
                        SetState(R7CloudSyncState.Error, "Server deadline differs");
                        yield break;
                    }
                    _compatibleServer = true;
                    int total = ExtractJsonInt(body, "totalSessions");
                    if (total >= 0) TotalCloudSessions = total;
                    if (_queue.Count > 0)
                        SetState(R7CloudSyncState.OfflineQueued, $"Pending: {_queue.Count}");
                    else
                        SetState(R7CloudSyncState.Online, "");
                }
                else
                {
                    SetState(_queue.Count > 0 ? R7CloudSyncState.OfflineQueued : R7CloudSyncState.Error, req.error ?? $"HTTP {req.responseCode}");
                }
            }
        }

        IEnumerator FlushQueueCoroutine()
        {
            if (_isFlushing || _queue.Count == 0 || string.IsNullOrEmpty(ApiBaseUrl)) yield break;
            // 服务器尚未支持新计分规则时在本地保留记录。
            if (!_compatibleServer)
            {
                _nextRetryTime = Time.realtimeSinceStartup + 60f;
                if (State == R7CloudSyncState.Checking) yield break;
                yield return ProbeHealthCoroutine();
                if (!_compatibleServer || _isFlushing || _queue.Count == 0) yield break;
            }
            _isFlushing = true;
            SetState(R7CloudSyncState.Syncing, "");

            while (_queue.Count > 0)
            {
                var item = _queue[0];
                item.Attempts++;
                string payload = item.ToApiJson();
                byte[] bytes = Encoding.UTF8.GetBytes(payload);

                using (var req = new UnityWebRequest(ApiBaseUrl + "/api/sessions", "POST"))
                {
                    req.uploadHandler = new UploadHandlerRaw(bytes);
                    req.downloadHandler = new DownloadHandlerBuffer();
                    req.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
                    req.SetRequestHeader("X-Idempotency-Key", item.IdempotencyKey);
                    req.timeout = 12;

                    yield return req.SendWebRequest();

                    long code = req.responseCode;
                    string resp = req.downloadHandler != null ? req.downloadHandler.text : "";

                    if (req.result == UnityWebRequest.Result.Success && (code == 200 || code == 201))
                    {
                        // 首次写入和幂等重试均返回已保存的记录。
                        if (ExtractJsonString(resp, "session_code") != item.SessionCode)
                        {
                            _nextRetryTime = Time.realtimeSinceStartup + 60f;
                            SetState(R7CloudSyncState.OfflineQueued, "No matching session receipt");
                            break;
                        }
                        int rank = ExtractJsonInt(resp, "leaderboardRank");
                        if (rank > 0) LastLeaderboardRank = rank;
                        _queue.RemoveAt(0);
                        SaveQueue();
                        _retryDelaySec = 6f;
                        if (code == 201) TotalCloudSessions++;

#if UNITY_WEBGL && !UNITY_EDITOR
                        try { PortTripCloud_NotifySynced(item.SessionCode, item.ClientReportedNetProfit); } catch { }
#endif
                        if (_queue.Count == 0)
                        {
                            SetState(R7CloudSyncState.Synced, LastLeaderboardRank > 0 ? $"#{LastLeaderboardRank}" : "");
                        }
                    }
                    else if (code == 400 || code == 409 || code == 422)
                    {
                        // 服务器明确拒绝无效记录时停止重试。
                        string errTag = ExtractJsonString(resp, "reason");
                        if (string.IsNullOrEmpty(errTag)) errTag = ExtractJsonString(resp, "error");
                        _queue.RemoveAt(0);
                        SaveQueue();
                        SetState(R7CloudSyncState.Rejected, string.IsNullOrEmpty(errTag) ? $"HTTP {code}" : errTag);
                        break;
                    }
                    else
                    {
                        // 遇到限流、网络或临时服务错误时保留队列记录。
                        SaveQueue();
                        _nextRetryTime = Time.realtimeSinceStartup + _retryDelaySec;
                        _retryDelaySec = Mathf.Min(120f, _retryDelaySec * 2f);
                        SetState(R7CloudSyncState.OfflineQueued, req.error ?? $"HTTP {code}");
                        break;
                    }
                }
            }

            _isFlushing = false;
        }

        void SetState(R7CloudSyncState st, string detail)
        {
            State = st;
            LastStatusDetail = detail ?? "";
            OnStatusChanged?.Invoke();
        }

        void LoadQueue()
        {
            _queue.Clear();
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                if (!PlayerPrefs.HasKey(QueuePrefsKey)) return;
                string json = PlayerPrefs.GetString(QueuePrefsKey, "");
                _queue.AddRange(R7CloudQueueCodec.DeserializeQueue(json));
#else
                if (!File.Exists(QueueFilePath)) return;
                string json = File.ReadAllText(QueueFilePath, Encoding.UTF8);
                _queue.AddRange(R7CloudQueueCodec.DeserializeQueue(json));
#endif
            }
            catch { }
        }

        void SaveQueue()
        {
            string json = R7CloudQueueCodec.SerializeQueue(_queue);
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                PlayerPrefs.SetString(QueuePrefsKey, json);
                PlayerPrefs.Save();
            }
            catch { }
#else
            try
            {
                string dir = Path.GetDirectoryName(QueueFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                string tmp = QueueFilePath + ".tmp";
                File.WriteAllText(tmp, json, Encoding.UTF8);
                if (File.Exists(QueueFilePath)) File.Delete(QueueFilePath);
                File.Move(tmp, QueueFilePath);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PortTripR7Cloud] Queue save failed: " + ex.Message);
            }
#endif
        }

        static bool IsSafeHttpUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            return url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("http://localhost", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase);
        }

        static string ExtractJsonString(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return "";
            string pat = "\"" + key + "\"";
            int i = json.IndexOf(pat, StringComparison.Ordinal);
            if (i < 0) return "";
            int c = json.IndexOf(':', i + pat.Length);
            if (c < 0) return "";
            int q1 = json.IndexOf('"', c + 1);
            if (q1 < 0) return "";
            int q2 = json.IndexOf('"', q1 + 1);
            if (q2 < 0) return "";
            return json.Substring(q1 + 1, q2 - q1 - 1);
        }

        static int ExtractJsonInt(string json, string key)
        {
            if (string.IsNullOrEmpty(json)) return -1;
            string pat = "\"" + key + "\"";
            int i = json.IndexOf(pat, StringComparison.Ordinal);
            if (i < 0) return -1;
            int c = json.IndexOf(':', i + pat.Length);
            if (c < 0) return -1;
            int start = c + 1;
            while (start < json.Length && char.IsWhiteSpace(json[start])) start++;
            int end = start;
            while (end < json.Length && (char.IsDigit(json[end]) || json[end] == '-')) end++;
            if (end <= start) return -1;
            return int.TryParse(json.Substring(start, end - start), out int v) ? v : -1;
        }
    }
}
