using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameLanguage
{
    Turkish = 0,
    English = 1
}

/// <summary>
/// Tüm oyun için merkezi Türkçe / İngilizce (TR / EN) yerelleştirme yöneticisi.
/// - İlk açılışta cihaz dilini algılar (Türkçe -> TR, diğer tüm diller -> EN).
/// - Ayarlar menüsünden tek dokunuşla anında (sahne yenilemeden) dil değiştirilebilir.
/// - Hem sahnedeki statik TMP metinlerini hem de tüm dinamik UI scriptlerini otomatik günceller.
/// </summary>
public static class GameLocalization
{
    private const string LanguagePrefKey = "GameLanguage_v1";

    private static bool initialized;
    private static GameLanguage currentLanguage = GameLanguage.Turkish;

    public static event Action OnLanguageChanged;

    public static GameLanguage CurrentLanguage
    {
        get
        {
            EnsureInitialized();
            return currentLanguage;
        }
    }

    public static bool IsEnglish => CurrentLanguage == GameLanguage.English;
    public static bool IsTurkish => CurrentLanguage == GameLanguage.Turkish;

    public static void EnsureInitialized()
    {
        if (initialized) return;
        initialized = true;

        if (PlayerPrefs.HasKey(LanguagePrefKey))
        {
            int saved = PlayerPrefs.GetInt(LanguagePrefKey, 0);
            currentLanguage = (saved == (int)GameLanguage.English) ? GameLanguage.English : GameLanguage.Turkish;
        }
        else
        {
            currentLanguage = (Application.systemLanguage == SystemLanguage.Turkish)
                ? GameLanguage.Turkish
                : GameLanguage.English;
        }
    }

    public static void SetLanguage(GameLanguage language)
    {
        EnsureInitialized();
        bool changed = currentLanguage != language;
        currentLanguage = language;
        if (changed)
        {
            PlayerPrefs.SetInt(LanguagePrefKey, (int)language);
            PlayerPrefs.Save();
        }

        GameLocalizationBootstrap.ApplyNow();
        OnLanguageChanged?.Invoke();
    }

    public static string T(string tr, string en)
    {
        return IsEnglish ? en : tr;
    }
}

/// <summary>
/// Sahne yüklendiğinde ve dil değiştiğinde MenuScene & SampleScene içindeki
/// statik TextMeshProUGUI metinlerini otomatik olarak TR <-> EN çevirir.
/// </summary>
public class GameLocalizationBootstrap : MonoBehaviour
{
    private static GameLocalizationBootstrap instance;
    private readonly Dictionary<TextMeshProUGUI, string> originalTexts = new Dictionary<TextMeshProUGUI, string>();

    private static readonly Dictionary<string, string> ExactTrToEn = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "OYNA", "PLAY" },
        { "KOSTUMLER", "SKINS" },
        { "KOSTÜMLER", "SKINS" },
        { "AYARLAR", "SETTINGS" },
        { "CIKIS", "EXIT" },
        { "ÇIKIŞ", "EXIT" },
        { "ANA MENU", "MAIN MENU" },
        { "ANA MENÜ", "MAIN MENU" },
        { "SES DÜZEYİ", "VOLUME" },
        { "SES DUZEYI", "VOLUME" },
        { "Ses Seviyesi:", "Volume:" },
        { "KONTROL TÜ RÜ", "CONTROLS" },
        { "KONTROL TÜRÜ", "CONTROLS" },
        { "KONTROL TURU", "CONTROLS" },
        { "TAMAM", "OK" },
        { "KOSTUM DUKKANI", "SKIN SHOP" },
        { "KOSTÜM DÜKKANI", "SKIN SHOP" },
        { "KOSTUMUNU SEC", "CHOOSE SKIN" },
        { "DURAKLATILDI", "PAUSED" },
        { "DEVAM ET", "RESUME" },
        { "TEKRAR OYNA", "PLAY AGAIN" },
        { "zıpla", "JUMP" },
        { "ZIPLA", "JUMP" },
        { "sol", "LEFT" },
        { "sag", "RIGHT" },
        { "TUŞ", "KEY" },
        { "TUS", "KEY" },
        { "SECILI", "EQUIPPED" },
        { "SEÇİLİ", "EQUIPPED" },
        { "jıroskop", "GYRO" }
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        GameLocalization.EnsureInitialized();
        EnsureInstance();
        ApplyNow();
    }

    private static void EnsureInstance()
    {
        if (instance != null) return;
        GameObject go = new GameObject("GameLocalizationBootstrap");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameLocalizationBootstrap>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        if (instance == this) instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        originalTexts.Clear();
        ApplyToScene();
    }

    public static void ApplyNow()
    {
        EnsureInstance();
        if (instance != null) instance.ApplyToScene();
    }

    private void ApplyToScene()
    {
        bool toEnglish = GameLocalization.IsEnglish;
        TextMeshProUGUI[] allTmps = FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        for (int i = 0; i < allTmps.Length; i++)
        {
            TextMeshProUGUI tmp = allTmps[i];
            if (tmp == null) continue;

            // Ayarlar panelindeki TAMAM / OK butonu KawaiiControlSelectorUI tarafından yönetilir (ANA MENU yazısına dönmesin!)
            Transform p = tmp.transform.parent;
            if (p != null && (p.name == "Btn_Kapat" || p.name == "Btn_AyarlarKapat"))
                continue;

            string rawText = tmp.text ?? string.Empty;
            string trimmed = rawText.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;

            if (!originalTexts.TryGetValue(tmp, out string baseTr))
            {
                if (IsKnownStaticTurkishText(trimmed))
                {
                    baseTr = trimmed;
                    originalTexts[tmp] = baseTr;
                }
                else
                {
                    continue;
                }
            }

            tmp.text = toEnglish ? TranslateStaticText(baseTr) : baseTr;
        }
    }

    private static bool IsKnownStaticTurkishText(string trimmed)
    {
        if (ExactTrToEn.ContainsKey(trimmed)) return true;
        if (trimmed.StartsWith("EN İYİ SKOR:", StringComparison.OrdinalIgnoreCase)) return true;
        if (trimmed.StartsWith("SKORUN:", StringComparison.OrdinalIgnoreCase)) return true;
        if (trimmed.StartsWith("SKOR:", StringComparison.OrdinalIgnoreCase)) return true;
        if (trimmed.StartsWith("CAN:", StringComparison.OrdinalIgnoreCase)) return true;
        if (trimmed.StartsWith("BAKIYE:", StringComparison.OrdinalIgnoreCase)) return true;
        if (trimmed.StartsWith("YON TUSLARI:", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static string TranslateStaticText(string baseTr)
    {
        if (ExactTrToEn.TryGetValue(baseTr, out string exactEn))
        {
            return exactEn;
        }
        if (baseTr.StartsWith("EN İYİ SKOR:", StringComparison.OrdinalIgnoreCase))
        {
            return "BEST SCORE:" + baseTr.Substring("EN İYİ SKOR:".Length);
        }
        if (baseTr.StartsWith("SKORUN:", StringComparison.OrdinalIgnoreCase))
        {
            return "SCORE:" + baseTr.Substring("SKORUN:".Length);
        }
        if (baseTr.StartsWith("SKOR:", StringComparison.OrdinalIgnoreCase))
        {
            return "SCORE:" + baseTr.Substring("SKOR:".Length);
        }
        if (baseTr.StartsWith("CAN:", StringComparison.OrdinalIgnoreCase))
        {
            return "HP:" + baseTr.Substring("CAN:".Length);
        }
        if (baseTr.StartsWith("BAKIYE:", StringComparison.OrdinalIgnoreCase))
        {
            return "BALANCE:" + baseTr.Substring("BAKIYE:".Length);
        }
        if (baseTr.StartsWith("YON TUSLARI:", StringComparison.OrdinalIgnoreCase))
        {
            bool right = baseTr.IndexOf("SAG", StringComparison.OrdinalIgnoreCase) >= 0;
            return right ? "BUTTONS: RIGHT" : "BUTTONS: LEFT";
        }
        return baseTr;
    }
}
