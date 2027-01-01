using System;
using System.Collections.Generic;
using UnityEngine;

public enum DailyQuestType
{
    ClimbPlatforms = 0,
    SuperFeetJump = 1,
    DuelWin = 2,
    RocketBoost = 3,
    CollectFruit = 4,
    ReachScore = 5
}

public class DailyQuestDef
{
    public DailyQuestType Type;
    public string TitleTr;
    public string TitleEn;
    public int Target;
    public int Reward;

    public string Title => GameLocalization.T(TitleTr, TitleEn);
}

/// <summary>
/// Günlük görevlerin (her gün yerel gece yarısı yenilenen 4 görev) veri, ilerleme ve ödül yöneticisi.
/// İlerleme PlayerPrefs'te tutulur. Oyun olayları (platform inişi, roket, süper ayak, düello, meyve, skor)
/// Report / ReportMax çağrılarıyla buraya bildirilir.
/// </summary>
public static class DailyQuestManager
{
    public const int QuestsPerDay = 4;
    public const int ChestReward = 35;

    private const string DateKey = "DQ_Date_v1";
    private const string SetKey = "DQ_Set_v1";
    private const string ChestKey = "DQ_Chest_v1";
    private const string ProgressPrefix = "DQ_P_v1_";
    private const string ClaimedPrefix = "DQ_C_v1_";

    public static event Action OnQuestsChanged;
    public static event Action<DailyQuestDef> OnQuestCompleted;

    private static readonly DailyQuestDef[] Pool =
    {
        new DailyQuestDef { Type = DailyQuestType.ClimbPlatforms, TitleTr = "50 Platform Tırman", TitleEn = "Climb 50 Platforms", Target = 50, Reward = 10 },
        new DailyQuestDef { Type = DailyQuestType.SuperFeetJump, TitleTr = "Ayak ile 2 Basamak Birden Zıpla", TitleEn = "Super Jump 2 Steps at Once", Target = 3, Reward = 15 },
        new DailyQuestDef { Type = DailyQuestType.DuelWin, TitleTr = "1v1 Düello Kazan", TitleEn = "Win a 1v1 Duel", Target = 1, Reward = 20 },
        new DailyQuestDef { Type = DailyQuestType.RocketBoost, TitleTr = "Rocket Boost Kullan (2 Kez)", TitleEn = "Use Rocket Boost (2 Times)", Target = 2, Reward = 15 },
        new DailyQuestDef { Type = DailyQuestType.CollectFruit, TitleTr = "15 Meyve Topla", TitleEn = "Collect 15 Fruits", Target = 15, Reward = 10 },
        new DailyQuestDef { Type = DailyQuestType.ReachScore, TitleTr = "Tek Oyunda 600 Skor Yap", TitleEn = "Score 600 in One Run", Target = 600, Reward = 15 }
    };

    private static readonly List<DailyQuestDef> today = new List<DailyQuestDef>();
    private static string loadedDateKey = string.Empty;
    private static float lastSaveTime;

    public static IReadOnlyList<DailyQuestDef> TodayQuests
    {
        get
        {
            EnsureToday();
            return today;
        }
    }

    private static string CurrentDateKey()
    {
        return DateTime.Now.ToString("yyyyMMdd");
    }

    /// <summary>Gün değiştiyse yeni 4 görev seçer ve ilerlemeyi sıfırlar; aksi halde kayıtlı seti yükler.</summary>
    public static void EnsureToday()
    {
        string nowKey = CurrentDateKey();
        if (loadedDateKey == nowKey && today.Count > 0) return;

        today.Clear();
        string storedDate = PlayerPrefs.GetString(DateKey, string.Empty);

        if (storedDate != nowKey)
        {
            ResetProgressKeys();

            int seed = 0;
            int.TryParse(nowKey, out seed);
            System.Random rng = new System.Random(seed);
            List<int> idx = new List<int>();
            for (int i = 0; i < Pool.Length; i++) idx.Add(i);
            for (int i = idx.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int tmp = idx[i]; idx[i] = idx[j]; idx[j] = tmp;
            }

            List<string> picked = new List<string>();
            for (int i = 0; i < QuestsPerDay; i++)
            {
                today.Add(Pool[idx[i]]);
                picked.Add(((int)Pool[idx[i]].Type).ToString());
            }

            PlayerPrefs.SetString(SetKey, string.Join(",", picked));
            PlayerPrefs.SetString(DateKey, nowKey);
            PlayerPrefs.SetInt(ChestKey, 0);
            PlayerPrefs.Save();
        }
        else
        {
            string csv = PlayerPrefs.GetString(SetKey, string.Empty);
            string[] parts = csv.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                int t;
                if (int.TryParse(parts[i], out t))
                {
                    DailyQuestDef def = FindDef((DailyQuestType)t);
                    if (def != null) today.Add(def);
                }
            }
            if (today.Count < QuestsPerDay)
            {
                // Bozuk kayıt: temiz başla
                PlayerPrefs.SetString(DateKey, string.Empty);
                loadedDateKey = string.Empty;
                EnsureToday();
                return;
            }
        }

        loadedDateKey = nowKey;
    }

    private static void ResetProgressKeys()
    {
        for (int i = 0; i < Pool.Length; i++)
        {
            PlayerPrefs.DeleteKey(ProgressPrefix + (int)Pool[i].Type);
            PlayerPrefs.DeleteKey(ClaimedPrefix + (int)Pool[i].Type);
        }
    }

    private static DailyQuestDef FindDef(DailyQuestType type)
    {
        for (int i = 0; i < Pool.Length; i++)
        {
            if (Pool[i].Type == type) return Pool[i];
        }
        return null;
    }

    private static DailyQuestDef FindToday(DailyQuestType type)
    {
        for (int i = 0; i < today.Count; i++)
        {
            if (today[i].Type == type) return today[i];
        }
        return null;
    }

    public static int GetProgress(DailyQuestDef def)
    {
        EnsureToday();
        return Mathf.Clamp(PlayerPrefs.GetInt(ProgressPrefix + (int)def.Type, 0), 0, def.Target);
    }

    public static bool IsCompleted(DailyQuestDef def)
    {
        return GetProgress(def) >= def.Target;
    }

    public static bool IsClaimed(DailyQuestDef def)
    {
        EnsureToday();
        return PlayerPrefs.GetInt(ClaimedPrefix + (int)def.Type, 0) == 1;
    }

    public static int CompletedCount
    {
        get
        {
            EnsureToday();
            int c = 0;
            for (int i = 0; i < today.Count; i++)
            {
                if (IsCompleted(today[i])) c++;
            }
            return c;
        }
    }

    public static bool IsChestClaimed
    {
        get
        {
            EnsureToday();
            return PlayerPrefs.GetInt(ChestKey, 0) == 1;
        }
    }

    public static bool CanClaimChest => CompletedCount >= QuestsPerDay && !IsChestClaimed;

    public static bool HasClaimable
    {
        get
        {
            EnsureToday();
            for (int i = 0; i < today.Count; i++)
            {
                if (IsCompleted(today[i]) && !IsClaimed(today[i])) return true;
            }
            return CanClaimChest;
        }
    }

    public static double SecondsUntilReset
    {
        get
        {
            DateTime now = DateTime.Now;
            return Math.Max(0.0, (now.Date.AddDays(1) - now).TotalSeconds);
        }
    }

    /// <summary>Oyun olayı bildirimi (ör. +1 platform). Bugünün görevlerinde yoksa yok sayılır.</summary>
    public static void Report(DailyQuestType type, int amount = 1)
    {
        if (amount <= 0) return;
        EnsureToday();
        DailyQuestDef def = FindToday(type);
        if (def == null) return;

        int before = PlayerPrefs.GetInt(ProgressPrefix + (int)type, 0);
        if (before >= def.Target) return;

        SetProgress(def, Mathf.Min(def.Target, before + amount), before);
    }

    /// <summary>En yüksek değer takibi (ör. tek oyunda skor).</summary>
    public static void ReportMax(DailyQuestType type, int value)
    {
        EnsureToday();
        DailyQuestDef def = FindToday(type);
        if (def == null) return;

        int before = PlayerPrefs.GetInt(ProgressPrefix + (int)type, 0);
        if (value <= before || before >= def.Target) return;

        SetProgress(def, Mathf.Min(def.Target, value), before);
    }

    private static void SetProgress(DailyQuestDef def, int value, int before)
    {
        PlayerPrefs.SetInt(ProgressPrefix + (int)def.Type, value);

        bool justCompleted = before < def.Target && value >= def.Target;
        if (justCompleted || Time.unscaledTime - lastSaveTime > 3f)
        {
            PlayerPrefs.Save();
            lastSaveTime = Time.unscaledTime;
        }

        OnQuestsChanged?.Invoke();
        if (justCompleted) OnQuestCompleted?.Invoke(def);
    }

    public static bool Claim(DailyQuestDef def)
    {
        EnsureToday();
        if (!IsCompleted(def) || IsClaimed(def)) return false;

        PlayerPrefs.SetInt(ClaimedPrefix + (int)def.Type, 1);
        PlayerPrefs.Save();
        CharacterShopData.AddCoins(def.Reward);
        OnQuestsChanged?.Invoke();
        return true;
    }

    public static bool ClaimChest()
    {
        if (!CanClaimChest) return false;

        PlayerPrefs.SetInt(ChestKey, 1);
        PlayerPrefs.Save();
        CharacterShopData.AddCoins(ChestReward);
        OnQuestsChanged?.Invoke();
        return true;
    }
}
