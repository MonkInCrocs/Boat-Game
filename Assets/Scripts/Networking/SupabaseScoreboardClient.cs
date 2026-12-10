using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace BoatGame.Networking
{
    /// <summary>
    /// Lightweight UnityWebRequest client for Supabase REST API (PostgREST).
    /// Manages unique player UID registration, run submissions, aggregate player stats
    /// (high score, total points, best time, crashes), and top-10 leaderboard queries.
    /// </summary>
    public class SupabaseScoreboardClient : MonoBehaviour
    {
        public static SupabaseScoreboardClient Instance { get; private set; }

        [Header("Supabase Project Configuration")]
        [SerializeField] private string supabaseUrl = "https://kdddsxzcbontuhazpbkp.supabase.co";
        [SerializeField] private string publishableKey = "sb_publishable_hqzauSLQawbMBgHk0kwv4g_h_Kmg1Bw";

        public string PlayerUid { get; private set; }
        public bool IsGuest { get; private set; }
        public bool IsRegistered { get; private set; }

        [Serializable]
        public class PlayerScoreEntry
        {
            public string uid;
            public string display_name;
            public bool is_guest;
            public int high_score;
            public long total_points;
            public float best_time_sec;
            public int total_crashes;
            public int races_completed;
        }

        [Serializable]
        public class RunScoreEntry
        {
            public string player_uid;
            public string course_name;
            public string boat_class;
            public int score;
            public float elapsed_time_sec;
            public int crashes;
            public bool completed;
        }

        [Serializable]
        private class RunListWrapper
        {
            public RunScoreEntry[] items;
        }

        [Serializable]
        private class PlayerListWrapper
        {
            public PlayerScoreEntry[] items;
        }

        [Serializable]
        private class PlayerInsertPayload
        {
            public string uid;
            public string display_name;
            public bool is_guest;
        }

        [Serializable]
        private class PlayerUpdatePayload
        {
            public int high_score;
            public long total_points;
            public float best_time_sec;
            public int total_crashes;
            public int races_completed;
            public string updated_at;
        }

        [Serializable]
        private class RunInsertPayload
        {
            public string player_uid;
            public string course_name;
            public string boat_class;
            public int score;
            public float elapsed_time_sec;
            public int crashes;
            public bool completed;
        }

        public static SupabaseScoreboardClient EnsureExists()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("SupabaseScoreboardClient");
            return go.AddComponent<SupabaseScoreboardClient>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static string GenerateRandomAlphanumericUid()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var sb = new StringBuilder("SKP", 10);
            for (int i = 0; i < 7; i++)
            {
                sb.Append(chars[UnityEngine.Random.Range(0, chars.Length)]);
            }
            return sb.ToString();
        }

        public void RegisterUniquePlayer(string desiredName, Action<bool, string> onComplete)
        {
            StartCoroutine(RegisterPlayerRoutine(desiredName, false, onComplete));
        }

        public void RegisterGuestPlayer(Action<bool, string> onComplete)
        {
            string guestUid = GenerateRandomAlphanumericUid();
            StartCoroutine(RegisterPlayerRoutine(guestUid, true, onComplete));
        }

        public void SubmitRun(string courseName, string boatClass, int score, float elapsedTimeSec, int crashes, bool completed, Action onSubmitted = null)
        {
            if (string.IsNullOrEmpty(PlayerUid))
            {
                onSubmitted?.Invoke();
                return;
            }
            StartCoroutine(SubmitRunRoutine(courseName, boatClass, Mathf.Max(0, score), Mathf.Max(0f, elapsedTimeSec), Mathf.Max(0, crashes), completed, onSubmitted));
        }

        public void FetchLeaderboard(Action<List<PlayerScoreEntry>, string> onComplete)
        {
            StartCoroutine(FetchLeaderboardRoutine(onComplete));
        }

        public void FetchScoreboardRuns(string courseNameOrNull, Action<List<RunScoreEntry>, string> onComplete)
        {
            StartCoroutine(FetchScoreboardRunsRoutine(courseNameOrNull, onComplete));
        }

        private IEnumerator RegisterPlayerRoutine(string rawName, bool isGuest, Action<bool, string> onComplete)
        {
            string uid = (rawName ?? string.Empty).Trim();
            if (!isGuest)
            {
                if (uid.Length < 3 || uid.Length > 20)
                {
                    onComplete?.Invoke(false, "Name must be 3 to 20 characters.");
                    yield break;
                }
                for (int i = 0; i < uid.Length; i++)
                {
                    char c = uid[i];
                    bool valid = char.IsLetterOrDigit(c) || c == '_' || c == '-';
                    if (!valid)
                    {
                        onComplete?.Invoke(false, "Use only letters, numbers, '-' or '_'.");
                        yield break;
                    }
                }
            }

            // 1. Check case-insensitive uniqueness
            string checkUrl = $"{supabaseUrl}/rest/v1/players?uid=ilike.{UnityWebRequest.EscapeURL(uid)}&select=uid";
            using (var checkReq = UnityWebRequest.Get(checkUrl))
            {
                ApplyHeaders(checkReq);
                yield return checkReq.SendWebRequest();

                if (checkReq.result != UnityWebRequest.Result.Success)
                {
                    if (isGuest)
                    {
                        // Offline guest fallback so the player is never blocked
                        PlayerUid = uid;
                        IsGuest = true;
                        IsRegistered = true;
                        onComplete?.Invoke(true, uid);
                        yield break;
                    }
                    onComplete?.Invoke(false, $"Network error: {checkReq.error}");
                    yield break;
                }

                var existing = ParsePlayerList(checkReq.downloadHandler.text);
                if (existing != null && existing.Count > 0)
                {
                    if (isGuest)
                    {
                        // Retry once with a fresh random alphanumeric UID
                        uid = GenerateRandomAlphanumericUid();
                    }
                    else
                    {
                        onComplete?.Invoke(false, $"'{uid}' is already taken. Choose another or Skip.");
                        yield break;
                    }
                }
            }

            // 2. Insert new player record
            var payload = new PlayerInsertPayload
            {
                uid = uid,
                display_name = uid,
                is_guest = isGuest
            };
            string json = JsonUtility.ToJson(payload);
            string insertUrl = $"{supabaseUrl}/rest/v1/players";
            using (var postReq = CreateJsonPostRequest(insertUrl, json))
            {
                yield return postReq.SendWebRequest();
                if (postReq.result != UnityWebRequest.Result.Success)
                {
                    if (postReq.responseCode == 409 && !isGuest)
                    {
                        onComplete?.Invoke(false, $"'{uid}' is already taken. Choose another or Skip.");
                        yield break;
                    }
                    if (isGuest)
                    {
                        PlayerUid = uid;
                        IsGuest = true;
                        IsRegistered = true;
                        onComplete?.Invoke(true, uid);
                        yield break;
                    }
                    onComplete?.Invoke(false, $"Could not register name ({postReq.responseCode}): {postReq.error}");
                    yield break;
                }
            }

            PlayerUid = uid;
            IsGuest = isGuest;
            IsRegistered = true;
            onComplete?.Invoke(true, uid);
        }

        private IEnumerator SubmitRunRoutine(string courseName, string boatClass, int score, float elapsedTimeSec, int crashes, bool completed, Action onSubmitted)
        {
            // 1. Insert run into scoreboard_runs
            var runPayload = new RunInsertPayload
            {
                player_uid = PlayerUid,
                course_name = string.IsNullOrEmpty(courseName) ? "Unknown Course" : courseName,
                boat_class = string.IsNullOrEmpty(boatClass) ? "J/24" : boatClass,
                score = score,
                elapsed_time_sec = elapsedTimeSec,
                crashes = crashes,
                completed = completed
            };
            string runJson = JsonUtility.ToJson(runPayload);
            using (var runReq = CreateJsonPostRequest($"{supabaseUrl}/rest/v1/scoreboard_runs", runJson))
            {
                yield return runReq.SendWebRequest();
                if (runReq.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[Supabase] Failed to insert scoreboard_runs: {runReq.error}");
                    onSubmitted?.Invoke();
                    yield break;
                }
            }

            onSubmitted?.Invoke();

            // 2. Fetch existing player aggregates
            string getUrl = $"{supabaseUrl}/rest/v1/players?uid=eq.{UnityWebRequest.EscapeURL(PlayerUid)}&select=uid,high_score,total_points,best_time_sec,total_crashes,races_completed";
            PlayerScoreEntry current = null;
            using (var getReq = UnityWebRequest.Get(getUrl))
            {
                ApplyHeaders(getReq);
                yield return getReq.SendWebRequest();
                if (getReq.result == UnityWebRequest.Result.Success)
                {
                    var list = ParsePlayerList(getReq.downloadHandler.text);
                    if (list != null && list.Count > 0) current = list[0];
                }
            }

            if (current == null) yield break;

            float newBestTime = current.best_time_sec;
            if (completed && elapsedTimeSec > 0.1f && (newBestTime <= 0f || elapsedTimeSec < newBestTime))
            {
                newBestTime = elapsedTimeSec;
            }

            var updatePayload = new PlayerUpdatePayload
            {
                high_score = Mathf.Max(current.high_score, score),
                total_points = current.total_points + score,
                best_time_sec = newBestTime,
                total_crashes = current.total_crashes + crashes,
                races_completed = current.races_completed + (completed ? 1 : 0),
                updated_at = DateTime.UtcNow.ToString("o")
            };

            string patchJson = JsonUtility.ToJson(updatePayload);
            // If best_time_sec is still 0 (no completed race yet), keep null/0 cleanly
            string patchUrl = $"{supabaseUrl}/rest/v1/players?uid=eq.{UnityWebRequest.EscapeURL(PlayerUid)}";
            using (var patchReq = CreateJsonPatchRequest(patchUrl, patchJson))
            {
                yield return patchReq.SendWebRequest();
                if (patchReq.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning($"[Supabase] Failed to update player stats: {patchReq.error}");
                }
            }
        }

        private IEnumerator FetchLeaderboardRoutine(Action<List<PlayerScoreEntry>, string> onComplete)
        {
            string url = $"{supabaseUrl}/rest/v1/players?select=uid,display_name,is_guest,high_score,total_points,best_time_sec,total_crashes,races_completed&order=high_score.desc,best_time_sec.asc.nullslast&limit=10";
            using (var req = UnityWebRequest.Get(url))
            {
                ApplyHeaders(req);
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    onComplete?.Invoke(null, req.error);
                    yield break;
                }

                var list = ParsePlayerList(req.downloadHandler.text);
                onComplete?.Invoke(list ?? new List<PlayerScoreEntry>(), null);
            }
        }

        private IEnumerator FetchScoreboardRunsRoutine(string courseNameOrNull, Action<List<RunScoreEntry>, string> onComplete)
        {
            string filter = string.IsNullOrEmpty(courseNameOrNull)
                ? ""
                : $"&course_name=eq.{UnityWebRequest.EscapeURL(courseNameOrNull)}";
            string url = $"{supabaseUrl}/rest/v1/scoreboard_runs?select=player_uid,course_name,boat_class,score,elapsed_time_sec,crashes,completed{filter}&order=score.desc,elapsed_time_sec.asc&limit=8";
            using (var req = UnityWebRequest.Get(url))
            {
                ApplyHeaders(req);
                yield return req.SendWebRequest();
                if (req.result != UnityWebRequest.Result.Success)
                {
                    onComplete?.Invoke(null, req.error);
                    yield break;
                }

                string wrapped = "{\"items\":" + req.downloadHandler.text + "}";
                var wrapper = JsonUtility.FromJson<RunListWrapper>(wrapped);
                var list = wrapper != null && wrapper.items != null
                    ? new List<RunScoreEntry>(wrapper.items)
                    : new List<RunScoreEntry>();
                onComplete?.Invoke(list, null);
            }
        }

        private UnityWebRequest CreateJsonPostRequest(string url, string json)
        {
            var req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
            byte[] body = Encoding.UTF8.GetBytes(json);
            req.uploadHandler = new UploadHandlerRaw(body);
            req.downloadHandler = new DownloadHandlerBuffer();
            ApplyHeaders(req);
            req.SetRequestHeader("Prefer", "return=minimal");
            return req;
        }

        private UnityWebRequest CreateJsonPatchRequest(string url, string json)
        {
            var req = new UnityWebRequest(url, "PATCH");
            byte[] body = Encoding.UTF8.GetBytes(json);
            req.uploadHandler = new UploadHandlerRaw(body);
            req.downloadHandler = new DownloadHandlerBuffer();
            ApplyHeaders(req);
            req.SetRequestHeader("Prefer", "return=minimal");
            return req;
        }

        private void ApplyHeaders(UnityWebRequest req)
        {
            req.timeout = 12;
            req.SetRequestHeader("apikey", publishableKey);
            req.SetRequestHeader("Authorization", "Bearer " + publishableKey);
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("Accept", "application/json");
        }

        private static List<PlayerScoreEntry> ParsePlayerList(string rawArrayJson)
        {
            if (string.IsNullOrEmpty(rawArrayJson)) return new List<PlayerScoreEntry>();
            string wrapped = "{\"items\":" + rawArrayJson + "}";
            var wrapper = JsonUtility.FromJson<PlayerListWrapper>(wrapped);
            return wrapper != null && wrapper.items != null
                ? new List<PlayerScoreEntry>(wrapper.items)
                : new List<PlayerScoreEntry>();
        }
    }
}
