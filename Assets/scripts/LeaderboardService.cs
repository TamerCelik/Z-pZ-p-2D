using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

/// <summary>
/// Supabase REST/RPC üzerinden benzersiz kullanıcı adı, rastgele oyun temalı başlangıç adı,
/// Kolay / Zor mod ayrı skor senkronizasyonu ve ikili global liderlik tablosunu yöneten servis.
/// Ekstra SDK gerektirmez; saf UnityWebRequest ile hem PC hem Android'de çalışır.
/// </summary>
public class LeaderboardService : MonoBehaviour
{
    private const string SupabaseUrl = "https://bgnjapojaevoqhwbndye.supabase.co";
    private const string SupabasePublishableKey = "sb_publishable_UGQr2dJjLeF3Yw_OPpFD7w_xQ4Ja3B1";

    private const string DeviceSecretKey = "LB_DeviceSecret_v1";
    private const string UsernameKey = "LB_Username_v1";
    private const string IsGuestKey = "LB_IsGuest_v1";
    private const string BestScoreKey = "HighScore";
    private const string EasyBestScoreKey = "HighScore_Easy";
    private const string HardBestScoreKey = "HighScore_Hard";
    private const string RankKey = "LB_Rank_v1";
    private const string EasyRankKey = "LB_Rank_Easy_v1";
    private const string HardRankKey = "LB_Rank_Hard_v1";
    private const string TotalPlayersKey = "LB_TotalPlayers_v1";
    private const string LastSyncedCoinsKey = "LB_LastSyncedCoins_v1";
    private const string HasAccountOnServerKey = "LB_HasAccountOnServer_v1";

    [Serializable]
    private class SyncRequestPayload
    {
        public string p_device_secret;
        public string p_default_username;
        public int p_score;
        public string p_character_id;
    }

    [Serializable]
    private class DualSyncRequestPayload
    {
        public string p_device_secret;
        public string p_default_username;
        public int p_easy_score;
        public int p_hard_score;
        public string p_character_id;
    }

    [Serializable]
    private class V3SyncRequestPayload
    {
        public string p_device_secret;
        public string p_default_username;
        public int p_easy_score;
        public int p_hard_score;
        public string p_character_id;
        public int p_local_coins;
        public int p_last_synced_coins;
        public bool p_had_account;
    }

    [Serializable]
    public class SyncPlayerResponse
    {
        public string username;
        public bool is_guest;
        public int best_score;
        public int easy_best_score;
        public int hard_best_score;
        public string character_id;
        public int coins;
        public bool was_reset;
        public int rank;
        public int easy_rank;
        public int hard_rank;
        public int total_players;
    }

    [Serializable]
    private class ChangeUsernamePayload
    {
        public string p_device_secret;
        public string p_new_username;
    }

    [Serializable]
    public class ChangeUsernameResponse
    {
        public bool success;
        public string error;
        public string message;
        public string username;
        public bool is_guest;
    }

    [Serializable]
    private class GetLeaderboardPayload
    {
        public string p_device_secret;
        public int p_limit;
    }

    [Serializable]
    public class LeaderboardEntry
    {
        public int rank;
        public string username;
        public bool is_guest;
        public int best_score;
        public string character_id;
        public bool is_me;
    }

    [Serializable]
    public class DualMeInfo
    {
        public string username;
        public bool is_guest;
        public int easy_best_score;
        public int hard_best_score;
        public int easy_rank;
        public int hard_rank;
        public string character_id;
    }

    [Serializable]
    public class LeaderboardResponse
    {
        public LeaderboardEntry[] entries;
        public LeaderboardEntry me;
    }

    [Serializable]
    public class DualLeaderboardResponse
    {
        public LeaderboardEntry[] easy_entries;
        public LeaderboardEntry[] hard_entries;
        public DualMeInfo me;
        public bool usedLegacyFallback;
    }

    public static LeaderboardService Instance { get; private set; }

    public event Action OnProfileUpdated;
    public event Action<LeaderboardResponse> OnLeaderboardUpdated;
    public event Action<DualLeaderboardResponse> OnDualLeaderboardUpdated;

    public string CurrentUsername { get; private set; }
    public bool IsGuest { get; private set; } = true;
    public int BestScore { get; private set; }
    public int EasyBestScore { get; private set; }
    public int HardBestScore { get; private set; }
    public int CurrentRank { get; private set; }
    public int EasyRank { get; private set; }
    public int HardRank { get; private set; }
    public int TotalPlayers { get; private set; }
    public bool IsSyncing { get; private set; }
    public LeaderboardResponse CachedLeaderboard { get; private set; }
    public DualLeaderboardResponse CachedDualLeaderboard { get; private set; }

    private string deviceSecret;
    private bool suppressShopSyncCallback;
    private bool pendingResync;
    private float lastFocusSyncTime = -10f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        EnsureInstance();
    }

    public static LeaderboardService EnsureInstance()
    {
        if (Instance != null) return Instance;

        GameObject go = new GameObject("LeaderboardService");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<LeaderboardService>();
        return Instance;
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

        LoadLocalIdentity();
        CharacterShopData.OnShopStateChanged += HandleShopStateChanged;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void Start()
    {
        SyncPlayerScore(BestScore, null);
        LeaderboardAndProfileUI.AttachToCurrentScene();
    }

    private void OnDestroy()
    {
        CharacterShopData.OnShopStateChanged -= HandleShopStateChanged;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (Instance == this) Instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        LeaderboardAndProfileUI.AttachToCurrentScene();
        SyncPlayerScore(BestScore, null);
    }

    private void HandleShopStateChanged()
    {
        if (suppressShopSyncCallback) return;
        SyncPlayerScore(BestScore, null);
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && (Time.unscaledTime - lastFocusSyncTime) > 2f)
        {
            lastFocusSyncTime = Time.unscaledTime;
            SyncPlayerScore(BestScore, null);
        }
    }

    private void LoadLocalIdentity()
    {
        deviceSecret = PlayerPrefs.GetString(DeviceSecretKey, string.Empty);
        if (string.IsNullOrEmpty(deviceSecret))
        {
            deviceSecret = Guid.NewGuid().ToString("N") + "_" + UnityEngine.Random.Range(100000, 999999);
            PlayerPrefs.SetString(DeviceSecretKey, deviceSecret);
        }

        CurrentUsername = PlayerPrefs.GetString(UsernameKey, string.Empty);
        if (string.IsNullOrEmpty(CurrentUsername) || CurrentUsername.StartsWith("Guest_", StringComparison.OrdinalIgnoreCase))
        {
            CurrentUsername = GenerateRandomGameUsername();
            PlayerPrefs.SetString(UsernameKey, CurrentUsername);
            PlayerPrefs.SetInt(IsGuestKey, 1);
        }

        IsGuest = PlayerPrefs.GetInt(IsGuestKey, 1) == 1;
        int legacyBest = PlayerPrefs.GetInt(BestScoreKey, 0);
        EasyBestScore = PlayerPrefs.GetInt(EasyBestScoreKey, 0);
        HardBestScore = PlayerPrefs.GetInt(HardBestScoreKey, legacyBest);
        BestScore = Mathf.Max(legacyBest, Mathf.Max(EasyBestScore, HardBestScore));

        CurrentRank = PlayerPrefs.GetInt(RankKey, 0);
        EasyRank = PlayerPrefs.GetInt(EasyRankKey, 0);
        HardRank = PlayerPrefs.GetInt(HardRankKey, CurrentRank);
        TotalPlayers = PlayerPrefs.GetInt(TotalPlayersKey, 0);
        PlayerPrefs.Save();
    }

    public static string GenerateRandomGameUsername()
    {
        string[] prefixes =
        {
            "Sky", "Bulut", "Yildiz", "Uzay", "Mochi", "Roket", "Pembe", "Piksel",
            "Turbo", "Galaksi", "Seker", "Kiraz", "Ananas", "Pofuduk", "Yayli", "Minik"
        };
        string[] nouns =
        {
            "Pati", "Kurbaga", "Ziplak", "Kedi", "Tavsan", "Ninja",
            "Kalkan", "Astronot", "Civciv", "Maske", "Kus", "Avci"
        };

        string prefix = prefixes[UnityEngine.Random.Range(0, prefixes.Length)];
        string noun = nouns[UnityEngine.Random.Range(0, nouns.Length)];
        string combined = prefix + noun;
        if (combined.Length > 13)
        {
            combined = combined.Substring(0, 13);
        }
        return combined + UnityEngine.Random.Range(10, 99);
    }

    public void SubmitScore(int score, Action<SyncPlayerResponse> onComplete = null)
    {
        SubmitScore(score, GameManager.IsEasyMode, onComplete);
    }

    public void SubmitScore(int score, bool isEasyMode, Action<SyncPlayerResponse> onComplete = null)
    {
        int clamped = Mathf.Max(0, score);
        if (isEasyMode)
        {
            if (clamped > EasyBestScore)
            {
                EasyBestScore = clamped;
                PlayerPrefs.SetInt(EasyBestScoreKey, EasyBestScore);
            }
        }
        else
        {
            if (clamped > HardBestScore)
            {
                HardBestScore = clamped;
                PlayerPrefs.SetInt(HardBestScoreKey, HardBestScore);
            }
        }

        BestScore = Mathf.Max(BestScore, Mathf.Max(EasyBestScore, HardBestScore));
        PlayerPrefs.SetInt(BestScoreKey, BestScore);
        PlayerPrefs.Save();

        StartCoroutine(SyncPlayerRoutine(EasyBestScore, HardBestScore, onComplete));
    }

    public void SyncPlayerScore(int score, Action<SyncPlayerResponse> onComplete)
    {
        int easy = Mathf.Max(EasyBestScore, PlayerPrefs.GetInt(EasyBestScoreKey, 0));
        int hard = Mathf.Max(HardBestScore, PlayerPrefs.GetInt(HardBestScoreKey, 0));
        if (score > Mathf.Max(easy, hard))
        {
            if (GameManager.IsEasyMode) easy = Mathf.Max(easy, score);
            else hard = Mathf.Max(hard, score);
        }

        if (IsSyncing && onComplete == null)
        {
            pendingResync = true;
            return;
        }

        StartCoroutine(SyncPlayerRoutine(easy, hard, onComplete));
    }

    public void ChangeUsername(string newUsername, Action<bool, string> onComplete)
    {
        StartCoroutine(ChangeUsernameRoutine(newUsername, onComplete));
    }

    public void FetchLeaderboard(int limit = 50, Action<bool, LeaderboardResponse> onComplete = null)
    {
        StartCoroutine(FetchDualLeaderboardRoutine(limit, (ok, dual) =>
        {
            if (ok && dual != null)
            {
                LeaderboardResponse legacyView = new LeaderboardResponse
                {
                    entries = dual.hard_entries != null && dual.hard_entries.Length > 0 ? dual.hard_entries : dual.easy_entries
                };
                CachedLeaderboard = legacyView;
                OnLeaderboardUpdated?.Invoke(legacyView);
                onComplete?.Invoke(true, legacyView);
            }
            else
            {
                onComplete?.Invoke(false, null);
            }
        }));
    }

    public void FetchDualLeaderboard(int limit = 50, Action<bool, DualLeaderboardResponse> onComplete = null)
    {
        StartCoroutine(FetchDualLeaderboardRoutine(limit, onComplete));
    }

    private IEnumerator SyncPlayerRoutine(int easyScore, int hardScore, Action<SyncPlayerResponse> onComplete)
    {
        IsSyncing = true;

        bool hadAccount = PlayerPrefs.GetInt(HasAccountOnServerKey, 0) == 1;
        int localCoins = CharacterShopData.GetCoins();
        int lastSyncedCoins = PlayerPrefs.GetInt(LastSyncedCoinsKey, -1);
        // Eğer kullanıcı sunucudan silindiyse eski adını tekrar göndermeyip yeni rastgele isim öner
        string defaultNameCandidate = hadAccount ? GenerateRandomGameUsername() : CurrentUsername;

        // 1) En yeni v3 RPC: İkili skor + Delta-güvenli Coin eşitleme + Silinen kullanıcı sıfırlama
        V3SyncRequestPayload v3Payload = new V3SyncRequestPayload
        {
            p_device_secret = deviceSecret,
            p_default_username = defaultNameCandidate,
            p_easy_score = Mathf.Max(0, easyScore),
            p_hard_score = Mathf.Max(0, hardScore),
            p_character_id = CharacterShopData.GetSelectedCharacterId(),
            p_local_coins = localCoins,
            p_last_synced_coins = lastSyncedCoins,
            p_had_account = hadAccount
        };

        using (UnityWebRequest reqV3 = CreateRpcRequest("rpc_sync_player_v3", JsonUtility.ToJson(v3Payload)))
        {
            yield return reqV3.SendWebRequest();
            if (reqV3.result == UnityWebRequest.Result.Success)
            {
                IsSyncing = false;
                SyncPlayerResponse resp = JsonUtility.FromJson<SyncPlayerResponse>(reqV3.downloadHandler.text);
                if (resp != null && !string.IsNullOrEmpty(resp.username))
                {
                    ApplySyncResponse(resp, isDual: true, isV3: true);
                    onComplete?.Invoke(resp);
                    TriggerPendingResyncIfNeeded();
                    yield break;
                }
            }
        }

        // 2) Eski ikili (Kolay + Zor) RPC yedeği
        DualSyncRequestPayload dualPayload = new DualSyncRequestPayload
        {
            p_device_secret = deviceSecret,
            p_default_username = defaultNameCandidate,
            p_easy_score = Mathf.Max(0, easyScore),
            p_hard_score = Mathf.Max(0, hardScore),
            p_character_id = CharacterShopData.GetSelectedCharacterId()
        };

        using (UnityWebRequest reqV2 = CreateRpcRequest("rpc_sync_player_v2", JsonUtility.ToJson(dualPayload)))
        {
            yield return reqV2.SendWebRequest();
            if (reqV2.result == UnityWebRequest.Result.Success)
            {
                IsSyncing = false;
                SyncPlayerResponse resp = JsonUtility.FromJson<SyncPlayerResponse>(reqV2.downloadHandler.text);
                if (resp != null && !string.IsNullOrEmpty(resp.username))
                {
                    ApplySyncResponse(resp, isDual: true, isV3: false);
                    onComplete?.Invoke(resp);
                    yield break;
                }
            }
        }

        // 3) Eski tekli RPC yedeği
        SyncRequestPayload payload = new SyncRequestPayload
        {
            p_device_secret = deviceSecret,
            p_default_username = defaultNameCandidate,
            p_score = Mathf.Max(0, Mathf.Max(easyScore, hardScore)),
            p_character_id = CharacterShopData.GetSelectedCharacterId()
        };

        using (UnityWebRequest req = CreateRpcRequest("rpc_sync_player", JsonUtility.ToJson(payload)))
        {
            yield return req.SendWebRequest();
            IsSyncing = false;

            if (req.result == UnityWebRequest.Result.Success)
            {
                SyncPlayerResponse resp = JsonUtility.FromJson<SyncPlayerResponse>(req.downloadHandler.text);
                if (resp != null && !string.IsNullOrEmpty(resp.username))
                {
                    ApplySyncResponse(resp, isDual: false, isV3: false);
                    onComplete?.Invoke(resp);
                    yield break;
                }
            }
            onComplete?.Invoke(null);
            TriggerPendingResyncIfNeeded();
        }
    }

    private void TriggerPendingResyncIfNeeded()
    {
        if (!pendingResync || IsSyncing) return;
        pendingResync = false;
        StartCoroutine(SyncPlayerRoutine(EasyBestScore, HardBestScore, null));
    }

    private void ApplySyncResponse(SyncPlayerResponse resp, bool isDual, bool isV3)
    {
        CurrentUsername = resp.username;
        IsGuest = resp.is_guest;

        if (isV3 && resp.was_reset)
        {
            // Yönetici bu kullanıcıyı veritabanından sildi: yeni rastgele isim, 0 skor ve 0 coin ile tertemiz başlat!
            EasyBestScore = Mathf.Max(0, resp.easy_best_score);
            HardBestScore = Mathf.Max(0, resp.hard_best_score);
            BestScore = Mathf.Max(EasyBestScore, HardBestScore);
            EasyRank = resp.easy_rank;
            HardRank = resp.hard_rank;
            CurrentRank = HardRank > 0 ? HardRank : EasyRank;
        }
        else if (isDual)
        {
            EasyBestScore = Mathf.Max(EasyBestScore, resp.easy_best_score);
            HardBestScore = Mathf.Max(HardBestScore, resp.hard_best_score);
            EasyRank = resp.easy_rank;
            HardRank = resp.hard_rank;
            BestScore = Mathf.Max(EasyBestScore, HardBestScore);
            CurrentRank = HardRank > 0 ? HardRank : EasyRank;
        }
        else
        {
            HardBestScore = Mathf.Max(HardBestScore, resp.best_score);
            BestScore = Mathf.Max(BestScore, Mathf.Max(EasyBestScore, HardBestScore));
            CurrentRank = resp.rank;
            HardRank = resp.rank;
        }

        TotalPlayers = resp.total_players;

        PlayerPrefs.SetString(UsernameKey, CurrentUsername);
        PlayerPrefs.SetInt(IsGuestKey, IsGuest ? 1 : 0);
        PlayerPrefs.SetInt(EasyBestScoreKey, EasyBestScore);
        PlayerPrefs.SetInt(HardBestScoreKey, HardBestScore);
        PlayerPrefs.SetInt(BestScoreKey, BestScore);
        PlayerPrefs.SetInt(EasyRankKey, EasyRank);
        PlayerPrefs.SetInt(HardRankKey, HardRank);
        PlayerPrefs.SetInt(RankKey, CurrentRank);
        PlayerPrefs.SetInt(TotalPlayersKey, TotalPlayers);
        PlayerPrefs.SetInt(HasAccountOnServerKey, 1);

        if (isV3)
        {
            int serverCoins = Mathf.Max(0, resp.coins);
            PlayerPrefs.SetInt(LastSyncedCoinsKey, serverCoins);
            PlayerPrefs.Save();

            if (CharacterShopData.GetCoins() != serverCoins)
            {
                suppressShopSyncCallback = true;
                try
                {
                    CharacterShopData.SetCoins(serverCoins);
                }
                finally
                {
                    suppressShopSyncCallback = false;
                }
            }
        }
        else
        {
            PlayerPrefs.Save();
        }

        OnProfileUpdated?.Invoke();
    }

    private IEnumerator ChangeUsernameRoutine(string newUsername, Action<bool, string> onComplete)
    {
        string trimmed = newUsername != null ? newUsername.Trim() : string.Empty;
        if (trimmed.Length < 3 || trimmed.Length > 16)
        {
            onComplete?.Invoke(false, GameLocalization.T(
                "Kullanıcı adı 3 ile 16 karakter arasında olmalı!",
                "Username must be 3 to 16 characters!"));
            yield break;
        }

        // İlk olarak oyuncunun sunucuda kaydı olduğundan emin ol
        yield return SyncPlayerRoutine(EasyBestScore, HardBestScore, null);

        ChangeUsernamePayload payload = new ChangeUsernamePayload
        {
            p_device_secret = deviceSecret,
            p_new_username = trimmed
        };

        string json = JsonUtility.ToJson(payload);
        using (UnityWebRequest req = CreateRpcRequest("rpc_change_username", json))
        {
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                onComplete?.Invoke(false, GameLocalization.T(
                    "Bağlantı hatası! İnternetini kontrol et.",
                    "Connection error! Check your internet."));
                yield break;
            }

            ChangeUsernameResponse resp = JsonUtility.FromJson<ChangeUsernameResponse>(req.downloadHandler.text);
            if (resp != null && resp.success)
            {
                CurrentUsername = resp.username;
                IsGuest = resp.is_guest;
                PlayerPrefs.SetString(UsernameKey, CurrentUsername);
                PlayerPrefs.SetInt(IsGuestKey, IsGuest ? 1 : 0);
                PlayerPrefs.Save();

                OnProfileUpdated?.Invoke();
                FetchDualLeaderboard(50, null);
                onComplete?.Invoke(true, GameLocalization.T(
                    $"Kullanıcı adın '{CurrentUsername}' olarak kaydedildi!",
                    $"Username saved as '{CurrentUsername}'!"));
            }
            else
            {
                string msg = GameLocalization.IsEnglish
                    ? (resp != null && resp.error == "length"
                        ? "Username must be 3 to 16 characters!"
                        : "This username is already taken!")
                    : ((resp != null && !string.IsNullOrEmpty(resp.message))
                        ? resp.message
                        : "Bu kullanıcı adı zaten alınmış!");
                onComplete?.Invoke(false, msg);
            }
        }
    }

    private IEnumerator FetchDualLeaderboardRoutine(int limit, Action<bool, DualLeaderboardResponse> onComplete)
    {
        // Tabloyu çekmeden önce oyuncunun güncel Kolay & Zor skorlarını eşitle
        yield return SyncPlayerRoutine(EasyBestScore, HardBestScore, null);

        GetLeaderboardPayload payload = new GetLeaderboardPayload
        {
            p_device_secret = deviceSecret,
            p_limit = Mathf.Clamp(limit, 1, 100)
        };
        string json = JsonUtility.ToJson(payload);

        // 1) Yeni ikili (Kolay + Zor) liderlik tablosu RPC'sini dene
        using (UnityWebRequest reqV2 = CreateRpcRequest("rpc_get_leaderboard_v2", json))
        {
            yield return reqV2.SendWebRequest();

            if (reqV2.result == UnityWebRequest.Result.Success)
            {
                DualLeaderboardResponse dual = JsonUtility.FromJson<DualLeaderboardResponse>(reqV2.downloadHandler.text);
                if (dual != null)
                {
                    if (dual.easy_entries == null) dual.easy_entries = Array.Empty<LeaderboardEntry>();
                    if (dual.hard_entries == null) dual.hard_entries = Array.Empty<LeaderboardEntry>();
                    dual.usedLegacyFallback = false;

                    if (dual.me != null && !string.IsNullOrEmpty(dual.me.username))
                    {
                        CurrentUsername = dual.me.username;
                        IsGuest = dual.me.is_guest;
                        EasyBestScore = Mathf.Max(EasyBestScore, dual.me.easy_best_score);
                        HardBestScore = Mathf.Max(HardBestScore, dual.me.hard_best_score);
                        BestScore = Mathf.Max(EasyBestScore, HardBestScore);
                        EasyRank = dual.me.easy_rank;
                        HardRank = dual.me.hard_rank;
                        CurrentRank = HardRank > 0 ? HardRank : EasyRank;

                        PlayerPrefs.SetString(UsernameKey, CurrentUsername);
                        PlayerPrefs.SetInt(IsGuestKey, IsGuest ? 1 : 0);
                        PlayerPrefs.SetInt(EasyBestScoreKey, EasyBestScore);
                        PlayerPrefs.SetInt(HardBestScoreKey, HardBestScore);
                        PlayerPrefs.SetInt(BestScoreKey, BestScore);
                        PlayerPrefs.SetInt(EasyRankKey, EasyRank);
                        PlayerPrefs.SetInt(HardRankKey, HardRank);
                        PlayerPrefs.SetInt(RankKey, CurrentRank);
                        PlayerPrefs.Save();
                        OnProfileUpdated?.Invoke();
                    }

                    CachedDualLeaderboard = dual;
                    OnDualLeaderboardUpdated?.Invoke(dual);
                    onComplete?.Invoke(true, dual);
                    yield break;
                }
            }
        }

        // 2) Yedek: Eski tekli liderlik RPC'si (v2 SQL henüz kurulmadıysa Zor sütununa aktar)
        using (UnityWebRequest req = CreateRpcRequest("rpc_get_leaderboard", json))
        {
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                onComplete?.Invoke(false, null);
                yield break;
            }

            LeaderboardResponse legacy = JsonUtility.FromJson<LeaderboardResponse>(req.downloadHandler.text);
            if (legacy != null)
            {
                if (legacy.entries == null) legacy.entries = Array.Empty<LeaderboardEntry>();
                if (legacy.me != null && !string.IsNullOrEmpty(legacy.me.username))
                {
                    CurrentUsername = legacy.me.username;
                    IsGuest = legacy.me.is_guest;
                    CurrentRank = legacy.me.rank;
                    HardRank = legacy.me.rank;
                    HardBestScore = Mathf.Max(HardBestScore, legacy.me.best_score);
                    BestScore = Mathf.Max(BestScore, HardBestScore);

                    PlayerPrefs.SetString(UsernameKey, CurrentUsername);
                    PlayerPrefs.SetInt(IsGuestKey, IsGuest ? 1 : 0);
                    PlayerPrefs.SetInt(RankKey, CurrentRank);
                    PlayerPrefs.SetInt(HardRankKey, HardRank);
                    PlayerPrefs.SetInt(HardBestScoreKey, HardBestScore);
                    PlayerPrefs.SetInt(BestScoreKey, BestScore);
                    PlayerPrefs.Save();
                    OnProfileUpdated?.Invoke();
                }

                DualLeaderboardResponse wrapped = new DualLeaderboardResponse
                {
                    easy_entries = Array.Empty<LeaderboardEntry>(),
                    hard_entries = legacy.entries,
                    usedLegacyFallback = true
                };

                CachedLeaderboard = legacy;
                CachedDualLeaderboard = wrapped;
                OnLeaderboardUpdated?.Invoke(legacy);
                OnDualLeaderboardUpdated?.Invoke(wrapped);
                onComplete?.Invoke(true, wrapped);
            }
            else
            {
                onComplete?.Invoke(false, null);
            }
        }
    }

    private static UnityWebRequest CreateRpcRequest(string rpcName, string jsonBody)
    {
        string url = $"{SupabaseUrl}/rest/v1/rpc/{rpcName}";
        UnityWebRequest req = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
        byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
        req.uploadHandler = new UploadHandlerRaw(bodyRaw);
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        req.SetRequestHeader("apikey", SupabasePublishableKey);
        req.SetRequestHeader("Authorization", "Bearer " + SupabasePublishableKey);
        req.timeout = 10;
        return req;
    }
}
