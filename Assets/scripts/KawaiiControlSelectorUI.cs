using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ayarlar menüsünde ("KONTROL TÜRÜ" başlığı altında) yan yana Kawaii
/// JOYSTİCK (ControlMode = 2) ve YÖN TUŞLARI (ControlMode = 0) seçim kartlarını,
/// seçili kartın sol üst köşesindeki yıldız rozetini ve alttaki "TAMAM" butonunu kurar.
/// </summary>
public class KawaiiControlSelectorUI : MonoBehaviour
{
    public const int ModeButtons = 0;  // YÖN TUŞLARI
    public const int ModeJoystick = 2; // JOYSTİCK

    private Action<int> onModeSelected;
    private Image panelBgImage;
    private Sprite trPanelBgSprite;
    private RectTransform joystickCardRt;
    private RectTransform dpadCardRt;
    private Image joystickCardImg;
    private Image dpadCardImg;
    private RectTransform starBadgeRt;
    private RectTransform langStarBadgeRt;
    private Image trLangBtnImg;
    private Image enLangBtnImg;
    private RectTransform trLangBtnRt;
    private RectTransform enLangBtnRt;
    private TextMeshProUGUI tamamBtnLabel;

    private static Sprite cachedBgEnSprite;
    private static Sprite cachedJoystickSprite;
    private static Sprite cachedJoystickEnSprite;
    private static Sprite cachedDpadSprite;
    private static Sprite cachedDpadEnSprite;
    private static Sprite cachedStarSprite;
    private static Sprite cachedLangTrSprite;
    private static Sprite cachedLangEnSprite;

    /// <summary>
    /// Kayıtlı kontrol modunu okur; eski jiroskop (1) veya geçersiz değerleri 0 (Yön Tuşları) olarak normalize eder.
    /// </summary>
    public static int GetNormalizedControlMode()
    {
        int raw = PlayerPrefs.GetInt("ControlMode", ModeButtons);
        if (raw != ModeButtons && raw != ModeJoystick)
        {
            raw = ModeButtons;
            PlayerPrefs.SetInt("ControlMode", raw);
            PlayerPrefs.Save();
        }
        return raw;
    }

    public static KawaiiControlSelectorUI Attach(GameObject settingsPanel, Action<int> onModeChanged)
    {
        if (settingsPanel == null) return null;

        KawaiiControlSelectorUI existing = settingsPanel.GetComponent<KawaiiControlSelectorUI>();
        if (existing == null)
        {
            existing = settingsPanel.AddComponent<KawaiiControlSelectorUI>();
            existing.BuildUI(settingsPanel.transform);
        }

        existing.onModeSelected = onModeChanged;
        existing.RefreshVisuals(GetNormalizedControlMode());
        return existing;
    }

    private void OnEnable()
    {
        GameLocalization.OnLanguageChanged += RefreshLanguageVisuals;
        HideLegacyControlButtons(transform);
        RefreshVisuals(GetNormalizedControlMode());
        RefreshLanguageVisuals();
    }

    private void OnDisable()
    {
        GameLocalization.OnLanguageChanged -= RefreshLanguageVisuals;
    }

    private void BuildUI(Transform panelTr)
    {
        panelBgImage = panelTr.GetComponent<Image>();
        if (panelBgImage != null) trPanelBgSprite = panelBgImage.sprite;

        HideLegacyControlButtons(panelTr);
        ConfigureTamamButton(panelTr);

        EnsureSpritesLoaded();

        // Sol Kart Yuvası: JOYSTİCK (Mockup oranlarıyla birebir hizalı)
        GameObject joySlot = CreateUIObject("KawaiiSlot_Joystick", panelTr);
        SetNormalizedRect(joySlot, new Vector2(0.084f, 0.285f), new Vector2(0.476f, 0.468f));

        GameObject joyCardObj = CreateUIObject("Card_Joystick", joySlot.transform);
        SetNormalizedRect(joyCardObj, Vector2.zero, Vector2.one);
        joystickCardRt = joyCardObj.GetComponent<RectTransform>();

        AspectRatioFitter joyArf = joyCardObj.AddComponent<AspectRatioFitter>();
        joyArf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        joyArf.aspectRatio = 176f / 173f;

        joystickCardImg = joyCardObj.AddComponent<Image>();
        joystickCardImg.sprite = cachedJoystickSprite;
        joystickCardImg.preserveAspect = true;
        joystickCardImg.color = Color.white;

        Button joyBtn = joyCardObj.AddComponent<Button>();
        ConfigureCardButtonColors(joyBtn, joystickCardImg);
        joyBtn.onClick.AddListener(() => HandleCardClicked(ModeJoystick));

        // Sağ Kart Yuvası: YÖN TUŞLARI
        GameObject dpadSlot = CreateUIObject("KawaiiSlot_Dpad", panelTr);
        SetNormalizedRect(dpadSlot, new Vector2(0.524f, 0.285f), new Vector2(0.916f, 0.468f));

        GameObject dpadCardObj = CreateUIObject("Card_Dpad", dpadSlot.transform);
        SetNormalizedRect(dpadCardObj, Vector2.zero, Vector2.one);
        dpadCardRt = dpadCardObj.GetComponent<RectTransform>();

        AspectRatioFitter dpadArf = dpadCardObj.AddComponent<AspectRatioFitter>();
        dpadArf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        dpadArf.aspectRatio = 189f / 173f;

        dpadCardImg = dpadCardObj.AddComponent<Image>();
        dpadCardImg.sprite = cachedDpadSprite;
        dpadCardImg.preserveAspect = true;
        dpadCardImg.color = Color.white;

        Button dpadBtn = dpadCardObj.AddComponent<Button>();
        ConfigureCardButtonColors(dpadBtn, dpadCardImg);
        dpadBtn.onClick.AddListener(() => HandleCardClicked(ModeButtons));

        // Seçili Kartın Sol Üst Köşesindeki Altın Yıldız Rozeti
        GameObject starObj = CreateUIObject("SelectedStarBadge", joyCardObj.transform);
        starBadgeRt = starObj.GetComponent<RectTransform>();
        starBadgeRt.anchorMin = new Vector2(0f, 1f);
        starBadgeRt.anchorMax = new Vector2(0f, 1f);
        starBadgeRt.pivot = new Vector2(0.5f, 0.5f);
        starBadgeRt.sizeDelta = new Vector2(38f, 38f);
        starBadgeRt.anchoredPosition = new Vector2(8f, -6f);

        Image starImg = starObj.AddComponent<Image>();
        starImg.sprite = cachedStarSprite;
        starImg.preserveAspect = true;
        starImg.raycastTarget = false;

        // Dil Seçim Çubuğu (TÜRKÇE | ENGLISH) — Kontrol kartları ile TAMAM butonu arasında
        BuildLanguageSelector(panelTr);
        RefreshLanguageVisuals();
    }

    private void BuildLanguageSelector(Transform panelTr)
    {
        // Sol Dil Yuvası: TÜRKÇE (Mockup'ta JOYSTİCK kartının tam altında)
        GameObject trSlot = CreateUIObject("KawaiiSlot_LangTR", panelTr);
        SetNormalizedRect(trSlot, new Vector2(0.084f, 0.194f), new Vector2(0.476f, 0.270f));

        trLangBtnImg = CreateLanguageSpriteButton(
            trSlot.transform,
            "Btn_LangTR",
            cachedLangTrSprite,
            205f / 90f,
            out trLangBtnRt,
            () => GameLocalization.SetLanguage(GameLanguage.Turkish));

        // Sağ Dil Yuvası: ENGLISH (Mockup'ta YÖN TUŞLARI kartının tam altında)
        GameObject enSlot = CreateUIObject("KawaiiSlot_LangEN", panelTr);
        SetNormalizedRect(enSlot, new Vector2(0.524f, 0.194f), new Vector2(0.916f, 0.270f));

        enLangBtnImg = CreateLanguageSpriteButton(
            enSlot.transform,
            "Btn_LangEN",
            cachedLangEnSprite,
            206f / 90f,
            out enLangBtnRt,
            () => GameLocalization.SetLanguage(GameLanguage.English));

        // Seçili dil butonunun sol üst köşesindeki küçük altın yıldız rozeti
        GameObject langStarObj = CreateUIObject("SelectedLangStarBadge", trLangBtnRt);
        langStarBadgeRt = langStarObj.GetComponent<RectTransform>();
        langStarBadgeRt.anchorMin = new Vector2(0f, 1f);
        langStarBadgeRt.anchorMax = new Vector2(0f, 1f);
        langStarBadgeRt.pivot = new Vector2(0.5f, 0.5f);
        langStarBadgeRt.sizeDelta = new Vector2(28f, 28f);
        langStarBadgeRt.anchoredPosition = new Vector2(6f, -4f);

        Image langStarImg = langStarObj.AddComponent<Image>();
        langStarImg.sprite = cachedStarSprite;
        langStarImg.preserveAspect = true;
        langStarImg.raycastTarget = false;
    }

    private static Image CreateLanguageSpriteButton(
        Transform parent,
        string name,
        Sprite btnSprite,
        float aspectRatio,
        out RectTransform btnRt,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = CreateUIObject(name, parent);
        SetNormalizedRect(btnObj, Vector2.zero, Vector2.one);
        btnRt = btnObj.GetComponent<RectTransform>();

        AspectRatioFitter arf = btnObj.AddComponent<AspectRatioFitter>();
        arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        arf.aspectRatio = aspectRatio;

        Image img = btnObj.AddComponent<Image>();
        img.sprite = btnSprite;
        img.preserveAspect = true;
        img.color = Color.white;

        Button btn = btnObj.AddComponent<Button>();
        ConfigureCardButtonColors(btn, img);
        btn.onClick.AddListener(onClick);

        return img;
    }

    private void RefreshLanguageVisuals()
    {
        bool isEn = GameLocalization.IsEnglish;

        // Ayarlar arka planını (AYARLAR/SES DÜZEYİ/KONTROL TÜRÜ <-> SETTINGS/VOLUME/CONTROL TYPE) anında değiştir
        if (panelBgImage != null)
        {
            Sprite targetBg = (isEn && cachedBgEnSprite != null) ? cachedBgEnSprite : trPanelBgSprite;
            if (targetBg != null) panelBgImage.sprite = targetBg;
        }

        // Kontrol kartlarının (JOYSTİCK/YÖN TUŞLARI <-> JOYSTICK/ARROW KEYS) görsellerini anında değiştir
        if (joystickCardImg != null)
        {
            Sprite targetJoy = (isEn && cachedJoystickEnSprite != null) ? cachedJoystickEnSprite : cachedJoystickSprite;
            if (targetJoy != null) joystickCardImg.sprite = targetJoy;
        }
        if (dpadCardImg != null)
        {
            Sprite targetDpad = (isEn && cachedDpadEnSprite != null) ? cachedDpadEnSprite : cachedDpadSprite;
            if (targetDpad != null) dpadCardImg.sprite = targetDpad;
        }

        if (trLangBtnImg != null)
        {
            trLangBtnImg.color = !isEn ? Color.white : new Color(0.93f, 0.90f, 0.95f, 0.86f);
        }
        if (enLangBtnImg != null)
        {
            enLangBtnImg.color = isEn ? Color.white : new Color(0.93f, 0.90f, 0.95f, 0.86f);
        }
        if (trLangBtnRt != null)
        {
            trLangBtnRt.localScale = !isEn ? new Vector3(1.03f, 1.03f, 1f) : new Vector3(0.96f, 0.96f, 1f);
        }
        if (enLangBtnRt != null)
        {
            enLangBtnRt.localScale = isEn ? new Vector3(1.03f, 1.03f, 1f) : new Vector3(0.96f, 0.96f, 1f);
        }

        RectTransform activeLangRt = isEn ? enLangBtnRt : trLangBtnRt;
        if (langStarBadgeRt != null && activeLangRt != null)
        {
            langStarBadgeRt.SetParent(activeLangRt, false);
            langStarBadgeRt.anchorMin = new Vector2(0f, 1f);
            langStarBadgeRt.anchorMax = new Vector2(0f, 1f);
            langStarBadgeRt.pivot = new Vector2(0.5f, 0.5f);
            langStarBadgeRt.sizeDelta = new Vector2(28f, 28f);
            langStarBadgeRt.anchoredPosition = new Vector2(6f, -4f);
            langStarBadgeRt.localScale = Vector3.one;
            langStarBadgeRt.SetAsLastSibling();
            langStarBadgeRt.gameObject.SetActive(true);
        }

        if (tamamBtnLabel != null)
        {
            tamamBtnLabel.textWrappingMode = TextWrappingModes.NoWrap;
            tamamBtnLabel.enableAutoSizing = true;
            tamamBtnLabel.fontSizeMin = 14f;
            tamamBtnLabel.fontSizeMax = 30f;
            tamamBtnLabel.text = GameLocalization.T("TAMAM", "OK");
        }
    }

    private void HandleCardClicked(int selectedMode)
    {
        int normalized = (selectedMode == ModeJoystick) ? ModeJoystick : ModeButtons;
        PlayerPrefs.SetInt("ControlMode", normalized);
        PlayerPrefs.Save();

        RefreshVisuals(normalized);
        onModeSelected?.Invoke(normalized);
    }

    public void RefreshVisuals(int currentMode)
    {
        bool isJoystick = (currentMode == ModeJoystick);

        if (joystickCardImg != null)
        {
            joystickCardImg.color = isJoystick
                ? Color.white
                : new Color(0.93f, 0.90f, 0.95f, 0.90f);
        }
        if (dpadCardImg != null)
        {
            dpadCardImg.color = !isJoystick
                ? Color.white
                : new Color(0.93f, 0.90f, 0.95f, 0.90f);
        }

        if (joystickCardRt != null)
        {
            joystickCardRt.localScale = isJoystick
                ? new Vector3(1.02f, 1.02f, 1f)
                : new Vector3(0.97f, 0.97f, 1f);
        }
        if (dpadCardRt != null)
        {
            dpadCardRt.localScale = !isJoystick
                ? new Vector3(1.02f, 1.02f, 1f)
                : new Vector3(0.97f, 0.97f, 1f);
        }

        RectTransform activeCardRt = isJoystick ? joystickCardRt : dpadCardRt;
        if (starBadgeRt != null && activeCardRt != null)
        {
            starBadgeRt.SetParent(activeCardRt, false);
            starBadgeRt.anchorMin = new Vector2(0f, 1f);
            starBadgeRt.anchorMax = new Vector2(0f, 1f);
            starBadgeRt.pivot = new Vector2(0.5f, 0.5f);
            starBadgeRt.sizeDelta = new Vector2(38f, 38f);
            starBadgeRt.anchoredPosition = new Vector2(8f, -6f);
            starBadgeRt.localScale = Vector3.one;
            starBadgeRt.SetAsLastSibling();
            starBadgeRt.gameObject.SetActive(true);
        }
    }

    private static void HideLegacyControlButtons(Transform panelTr)
    {
        if (panelTr == null) return;
        string[] legacyNames = { "kontrolButton", "KontrolButton", "TusYeriButton", "KontrolLabel" };
        for (int i = 0; i < legacyNames.Length; i++)
        {
            Transform child = panelTr.Find(legacyNames[i]);
            if (child != null && child.gameObject.activeSelf)
            {
                child.gameObject.SetActive(false);
            }
        }
    }

    private void ConfigureTamamButton(Transform panelTr)
    {
        if (panelTr == null) return;

        Transform closeBtnTr = panelTr.Find("Btn_Kapat");
        if (closeBtnTr == null) closeBtnTr = panelTr.Find("Btn_AyarlarKapat");
        if (closeBtnTr == null) return;

        RectTransform rt = closeBtnTr.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.anchorMin = new Vector2(0.195f, 0.102f);
            rt.anchorMax = new Vector2(0.805f, 0.180f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }

        tamamBtnLabel = closeBtnTr.GetComponentInChildren<TextMeshProUGUI>(true);
        if (tamamBtnLabel != null)
        {
            tamamBtnLabel.textWrappingMode = TextWrappingModes.NoWrap;
            tamamBtnLabel.enableAutoSizing = true;
            tamamBtnLabel.fontSizeMin = 14f;
            tamamBtnLabel.fontSizeMax = 30f;
            tamamBtnLabel.text = GameLocalization.T("TAMAM", "OK");
        }
    }

    private static void ConfigureCardButtonColors(Button btn, Graphic targetGraphic)
    {
        btn.targetGraphic = targetGraphic;
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.03f, 1.03f, 1.03f, 1f);
        cb.pressedColor = new Color(0.90f, 0.88f, 0.92f, 1f);
        cb.selectedColor = Color.white;
        cb.fadeDuration = 0.08f;
        btn.colors = cb;
    }

    private static void EnsureSpritesLoaded()
    {
        if (cachedBgEnSprite == null)
            cachedBgEnSprite = LoadResourceSprite("UI/bg_settings_kawaii_en");
        if (cachedJoystickSprite == null)
            cachedJoystickSprite = LoadResourceSprite("UI/settings_card_joystick");
        if (cachedJoystickEnSprite == null)
            cachedJoystickEnSprite = LoadResourceSprite("UI/settings_card_joystick_en");
        if (cachedDpadSprite == null)
            cachedDpadSprite = LoadResourceSprite("UI/settings_card_dpad");
        if (cachedDpadEnSprite == null)
            cachedDpadEnSprite = LoadResourceSprite("UI/settings_card_dpad_en");
        if (cachedStarSprite == null)
            cachedStarSprite = LoadResourceSprite("UI/settings_kawaii_star");
        if (cachedLangTrSprite == null)
            cachedLangTrSprite = LoadResourceSprite("UI/settings_btn_lang_tr");
        if (cachedLangEnSprite == null)
            cachedLangEnSprite = LoadResourceSprite("UI/settings_btn_lang_en");
    }

    private static Sprite LoadResourceSprite(string resourcePath)
    {
        Sprite s = Resources.Load<Sprite>(resourcePath);
        if (s != null) return s;

        Texture2D tex = Resources.Load<Texture2D>(resourcePath);
        if (tex != null)
        {
            tex.filterMode = FilterMode.Point;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
        return null;
    }

    private static GameObject CreateUIObject(string objName, Transform parent)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one;
        return go;
    }

    private static void SetNormalizedRect(GameObject go, Vector2 min, Vector2 max)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
    }
}
