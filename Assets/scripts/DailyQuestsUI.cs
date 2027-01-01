using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Skybound Günlük Görevler Arayüzü:
/// - Ana Menüde (MenuScene): 5 butonlu arka plan üzerine tek satır taşmayan "GÜNLÜK GÖREVLER" mor butonunu
///   (bildirim rozetli) ekler, AYARLAR ve ÇIKIŞ butonlarını tam çizim konumlarına hizalar.
/// - Tam ekran opak Kozmik Piksel-Art "GÜNLÜK GÖREVLER" panelini (parşömenli mor kurdele, kronometreli
///   yenilenme sayacı, 4 aşamalı sandık ilerleme barı, 4 görev kartı, AL / OYNA / ALINDI butonları,
///   Büyük Sandık ödülü ve pembe ANA MENÜ butonu) kurar.
/// - Oyun içinde (SampleScene) bir görev tamamlandığında üstte zarif yarı-saydam bildirim bandı gösterir.
/// </summary>
public class DailyQuestsUI : MonoBehaviour
{
    public static DailyQuestsUI Instance { get; private set; }
    public static bool IsModalOpen => Instance != null && Instance.modalObj != null && Instance.modalObj.activeInHierarchy;

    private Canvas rootCanvas;
    private CharacterShopConfig shopConfig;
    private TMP_FontAsset arcadeFont;
    private Material crispOutlineMat;
    private Material titleOutlineMat;

    // Asset sprites
    private Sprite ribbonSprite;
    private Sprite scrollSprite;
    private Sprite stopwatchSprite;
    private Sprite rowCardSprite;
    private Sprite crateSprite;
    private Sprite chestSprite;
    private Sprite btnGreenSprite;
    private Sprite btnGoldSprite;
    private Sprite btnPinkSprite;
    private Sprite iconClimbSprite;
    private Sprite iconFeetSprite;
    private Sprite iconDuelSprite;
    private Sprite iconRocketSprite;
    private Sprite cherrySprite;
    private Sprite starDotSprite;
    private Sprite starSparkleSprite;
    private Sprite nebulaSprite;

    private static Sprite cachedBoxSprite;
    private static Sprite cachedPillSprite;
    private static Sprite cachedFillSprite;
    private static Sprite cachedCheckSprite;
    private static Sprite cachedDotSprite;
    private static Sprite cachedSoftGlowSprite;
    private static Sprite cachedAlertBadgeSprite;

    // Ana Menü Butonu & Bildirim Rozeti
    private GameObject menuQuestBtnObj;
    private TextMeshProUGUI menuQuestBtnLabel;
    private GameObject menuBadgeObj;

    // Günlük Görevler Modalı
    private GameObject modalObj;
    private TextMeshProUGUI headerRibbonText;
    private TextMeshProUGUI timerLabelText;
    private TextMeshProUGUI timerValueText;
    private TextMeshProUGUI progressHeaderText;
    private TextMeshProUGUI progressSubText;
    private Image milestoneBarFillImg;
    private readonly Image[] crateImgs = new Image[3];
    private readonly TextMeshProUGUI[] crateLabels = new TextMeshProUGUI[3];
    private readonly Image[] crateChecks = new Image[3];
    private Button grandChestBtn;
    private RectTransform grandChestRt;
    private Image grandChestGlowImg;
    private TextMeshProUGUI grandChestLabel;
    private GameObject grandChestClaimedBadge;
    private TextMeshProUGUI toastFeedbackText;
    private Coroutine toastFeedbackCoroutine;

    private class QuestRowRefs
    {
        public Image IconImg;
        public TextMeshProUGUI TitleText;
        public Image BarFillImg;
        public TextMeshProUGUI BarCountText;
        public TextMeshProUGUI BarPctText;
        public Image BarCheckImg;
        public TextMeshProUGUI RewardText;
        public Button ActionBtn;
        public Image ActionBtnImg;
        public TextMeshProUGUI ActionBtnText;
    }

    private readonly List<QuestRowRefs> rowRefs = new List<QuestRowRefs>();

    private float timerRefreshAccum;
    private string lastTimerString = string.Empty;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        EnsureInstance();
        if (Instance != null)
        {
            Instance.AttachToCurrentScene();
        }
    }

    public static DailyQuestsUI EnsureInstance()
    {
        if (Instance != null) return Instance;

        GameObject go = new GameObject("DailyQuestsUIManager");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<DailyQuestsUI>();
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

        SceneManager.sceneLoaded += HandleSceneLoaded;
        GameLocalization.OnLanguageChanged += HandleLanguageChanged;
        DailyQuestManager.OnQuestsChanged += HandleQuestsChanged;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        GameLocalization.OnLanguageChanged -= HandleLanguageChanged;
        DailyQuestManager.OnQuestsChanged -= HandleQuestsChanged;
        if (crispOutlineMat != null) Destroy(crispOutlineMat);
        if (titleOutlineMat != null) Destroy(titleOutlineMat);
        if (Instance == this) Instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachToCurrentScene();
    }

    private void HandleLanguageChanged()
    {
        bool wasOpen = IsModalOpen;
        if (menuQuestBtnLabel != null)
        {
            menuQuestBtnLabel.text = GameLocalization.T("GÜNLÜK GÖREVLER", "DAILY QUESTS");
        }
        if (modalObj != null)
        {
            Destroy(modalObj);
            modalObj = null;
            rowRefs.Clear();
            if (rootCanvas != null)
            {
                Transform host = rootCanvas.transform.Find("DailyQuestsUI");
                if (host != null) BuildQuestsModal(host);
            }
            if (wasOpen) OpenModal();
        }
    }

    private void HandleQuestsChanged()
    {
        RefreshMenuBadge();
        if (IsModalOpen) RefreshModalContents();
    }

    public static void OpenModalStatic()
    {
        EnsureInstance()?.OpenModal();
    }

    public void OpenModal()
    {
        if (MultiplayerManager.Instance != null)
        {
            MultiplayerManager.Instance.HideMenuSelectors();
        }

        DailyQuestManager.EnsureToday();

        if (modalObj == null && rootCanvas != null)
        {
            Transform host = rootCanvas.transform.Find("DailyQuestsUI");
            if (host != null) BuildQuestsModal(host);
        }

        if (modalObj != null)
        {
            if (modalObj.transform.parent != null)
            {
                modalObj.transform.parent.SetAsLastSibling();
            }
            modalObj.SetActive(true);
            RefreshModalContents();
            UpdateResetTimerText(force: true);
            GameAudioManager.PlayButtonClick();
        }
    }

    public void CloseModal()
    {
        if (modalObj != null)
        {
            modalObj.SetActive(false);
            GameAudioManager.PlayButtonClick();
        }
    }

    private void AttachToCurrentScene()
    {
        DailyQuestManager.EnsureToday();

        rootCanvas = FindPrimaryCanvas();
        if (rootCanvas == null) return;

        shopConfig = CharacterShopConfig.Load();
        arcadeFont = ResolveArcadeFont();
        LoadSprites();

        menuQuestBtnObj = null;
        menuQuestBtnLabel = null;
        menuBadgeObj = null;
        modalObj = null;
        rowRefs.Clear();

        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName != "MenuScene")
        {
            return;
        }

        Transform oldHost = rootCanvas.transform.Find("DailyQuestsUI");
        if (oldHost != null) Destroy(oldHost.gameObject);

        GameObject host = CreateUIObject("DailyQuestsUI", rootCanvas.transform);
        SetAnchors(host, Vector2.zero, Vector2.one);

        SetupMainMenu5ButtonLayout();
        BuildQuestsModal(host.transform);
        RefreshMenuBadge();
    }

    private void LoadSprites()
    {
        ribbonSprite = Resources.Load<Sprite>("UI/DailyQuests/dq_ribbon");
        scrollSprite = Resources.Load<Sprite>("UI/DailyQuests/dq_scroll");
        stopwatchSprite = Resources.Load<Sprite>("UI/DailyQuests/dq_stopwatch");
        rowCardSprite = Resources.Load<Sprite>("UI/DailyQuests/dq_row_card");
        crateSprite = Resources.Load<Sprite>("UI/DailyQuests/dq_crate");
        chestSprite = Resources.Load<Sprite>("UI/DailyQuests/dq_chest");

        btnGreenSprite = Resources.Load<Sprite>("UI/DailyQuests/dq_btn_green") ?? Resources.Load<Sprite>("UI/menu_btn_green");
        btnGoldSprite = Resources.Load<Sprite>("UI/DailyQuests/dq_btn_gold") ?? Resources.Load<Sprite>("UI/menu_btn_gold");
        btnPinkSprite = Resources.Load<Sprite>("UI/DailyQuests/dq_btn_pink") ?? Resources.Load<Sprite>("UI/menu_btn_pink");

        iconClimbSprite = Resources.Load<Sprite>("UI/DailyQuests/dq_icon_climb");
        iconFeetSprite = Resources.Load<Sprite>("UI/DailyQuests/dq_icon_feet");
        iconDuelSprite = Resources.Load<Sprite>("UI/DailyQuests/dq_icon_duel");
        iconRocketSprite = Resources.Load<Sprite>("UI/DailyQuests/dq_icon_rocket");

        starDotSprite = Resources.Load<Sprite>("Sky/sky_star_dot");
        starSparkleSprite = Resources.Load<Sprite>("Sky/sky_star_sparkle");
        nebulaSprite = Resources.Load<Sprite>("Sky/sky_galaxy_nebula");

        if (shopConfig != null && shopConfig.cherryFrames != null && shopConfig.cherryFrames.Length > 0)
        {
            cherrySprite = shopConfig.cherryFrames[0];
        }
    }

    // =========================================================================
    // 1. ANA MENÜ 5 BUTON HİZALAMA & TEK SATIR TAŞMAYAN "GÜNLÜK GÖREVLER" BUTONU
    // =========================================================================
    private void SetupMainMenu5ButtonLayout()
    {
        GameObject playBtn = GameObject.Find("PlayButton");
        GameObject shopBtn = GameObject.Find("Kostumler Button");
        GameObject settingsBtn = GameObject.Find("Ayarlar Button");
        GameObject exitBtn = GameObject.Find("cikis");

        if (playBtn == null || settingsBtn == null) return;

        Transform menuParent = playBtn.transform.parent;

        // 5 butonun yeni menu_bg_zipzip.jpg üzerindeki birebir anchor koordinatları
        SetAnchors(settingsBtn, new Vector2(0.2135f, 0.2549f), new Vector2(0.7865f, 0.3066f));
        if (exitBtn != null)
        {
            SetAnchors(exitBtn, new Vector2(0.2135f, 0.1787f), new Vector2(0.7865f, 0.2304f));
        }

        Transform existingDq = menuParent.Find("DailyQuestsButton");
        if (existingDq != null) Destroy(existingDq.gameObject);

        menuQuestBtnObj = Instantiate(settingsBtn, menuParent);
        menuQuestBtnObj.name = "DailyQuestsButton";
        SetAnchors(menuQuestBtnObj, new Vector2(0.2135f, 0.3311f), new Vector2(0.7865f, 0.3828f));

        int siblingIdx = shopBtn != null ? shopBtn.transform.GetSiblingIndex() + 1 : settingsBtn.transform.GetSiblingIndex();
        menuQuestBtnObj.transform.SetSiblingIndex(siblingIdx);

        Button btn = menuQuestBtnObj.GetComponent<Button>();
        if (btn != null)
        {
            btn.onClick = new Button.ButtonClickedEvent();
            btn.onClick.AddListener(OpenModal);
        }

        menuQuestBtnLabel = menuQuestBtnObj.GetComponentInChildren<TextMeshProUGUI>(true);
        if (menuQuestBtnLabel != null)
        {
            // Tek satır (NoWrap) + konforlu iç boşluk -> mor butonun dışına kesinlikle taşmaz!
            RectTransform lblRt = menuQuestBtnLabel.GetComponent<RectTransform>();
            lblRt.anchorMin = new Vector2(0.22f, 0.14f);
            lblRt.anchorMax = new Vector2(0.95f, 0.86f);
            lblRt.offsetMin = Vector2.zero;
            lblRt.offsetMax = Vector2.zero;

            menuQuestBtnLabel.text = GameLocalization.T("GÜNLÜK GÖREVLER", "DAILY QUESTS");
            menuQuestBtnLabel.alignment = TextAlignmentOptions.Center;
            menuQuestBtnLabel.textWrappingMode = TextWrappingModes.NoWrap;
            menuQuestBtnLabel.overflowMode = TextOverflowModes.Overflow;
            menuQuestBtnLabel.enableAutoSizing = true;
            menuQuestBtnLabel.fontSizeMin = 9f;
            menuQuestBtnLabel.fontSizeMax = 18.5f;
        }

        // Sağ üst köşede toplanabilir ödül varsa referans 2'deki gibi küçük, sağ üst köşeye sabit sarı "!" rozeti
        menuBadgeObj = CreateUIObject("ClaimableBadge", menuQuestBtnObj.transform);
        RectTransform badgeRt = menuBadgeObj.GetComponent<RectTransform>();
        badgeRt.anchorMin = new Vector2(1f, 1f);
        badgeRt.anchorMax = new Vector2(1f, 1f);
        badgeRt.pivot = new Vector2(0.5f, 0.5f);
        badgeRt.anchoredPosition = new Vector2(-2f, -1f);
        badgeRt.sizeDelta = new Vector2(21f, 21f);

        Image badgeBg = menuBadgeObj.AddComponent<Image>();
        badgeBg.sprite = GetAlertBadgeSprite();
        badgeBg.preserveAspect = true;
        badgeBg.color = Color.white;
        badgeBg.raycastTarget = false;

        menuBadgeObj.SetActive(false);
    }

    private void RefreshMenuBadge()
    {
        if (menuBadgeObj != null)
        {
            menuBadgeObj.SetActive(DailyQuestManager.HasClaimable);
        }
    }

    // =========================================================================
    // 2. TAM EKRAN OPAK KOZMİK "GÜNLÜK GÖREVLER" EKRANI (Referans Görselle Birebir!)
    // =========================================================================
    private void BuildQuestsModal(Transform hostTr)
    {
        Sprite boxSp = GetPixelBoxSprite();
        Sprite pillSp = GetPillSprite();
        Sprite fillSp = GetSolidSprite();

        modalObj = CreateUIObject("DailyQuestsModal", hostTr);
        SetAnchors(modalObj, Vector2.zero, Vector2.one);

        // A) %100 OPAK Derin Kozmik Gece Arka Planı (Ana menü asla arkadan sızmaz!)
        Image bg = modalObj.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.07f, 0.18f, 1.00f);

        if (nebulaSprite != null)
        {
            GameObject nebTop = CreateUIObject("NebulaTopRight", modalObj.transform);
            SetAnchors(nebTop, new Vector2(0.25f, 0.62f), new Vector2(1.20f, 1.06f));
            Image ntImg = nebTop.AddComponent<Image>();
            ntImg.sprite = nebulaSprite;
            ntImg.color = new Color(0.62f, 0.26f, 0.82f, 0.36f);
            ntImg.raycastTarget = false;

            GameObject nebBot = CreateUIObject("NebulaBottomLeft", modalObj.transform);
            SetAnchors(nebBot, new Vector2(-0.20f, -0.06f), new Vector2(0.75f, 0.38f));
            Image nbImg = nebBot.AddComponent<Image>();
            nbImg.sprite = nebulaSprite;
            nbImg.color = new Color(0.42f, 0.22f, 0.76f, 0.34f);
            nbImg.raycastTarget = false;
        }

        SpawnDecorativeStars(modalObj.transform);

        // B) Sağ Üst Tam Kare Lavanta Piksel "X" Kapatma Butonu
        GameObject closeSlot = CreateUIObject("CloseXSlot", modalObj.transform);
        SetAnchors(closeSlot, new Vector2(0.855f, 0.930f), new Vector2(0.955f, 0.976f));

        GameObject closeObj = CreateUIObject("CloseXBtn", closeSlot.transform);
        SetAnchors(closeObj, Vector2.zero, Vector2.one);
        AspectRatioFitter closeArf = closeObj.AddComponent<AspectRatioFitter>();
        closeArf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        closeArf.aspectRatio = 1f;

        Image closeBorder = closeObj.AddComponent<Image>();
        closeBorder.sprite = boxSp;
        closeBorder.type = Image.Type.Sliced;
        closeBorder.color = new Color(0.16f, 0.14f, 0.32f, 1f);

        GameObject closeFillObj = CreateUIObject("Fill", closeObj.transform);
        SetAnchors(closeFillObj, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f));
        Image closeFill = closeFillObj.AddComponent<Image>();
        closeFill.sprite = boxSp;
        closeFill.type = Image.Type.Sliced;
        closeFill.color = new Color(0.56f, 0.54f, 0.78f, 1f);
        closeFill.raycastTarget = false;

        Button closeBtn = closeObj.AddComponent<Button>();
        closeBtn.onClick.AddListener(CloseModal);
        CreateLabel(closeObj.transform, "X", "X", new Vector2(0.12f, 0.10f), new Vector2(0.88f, 0.90f),
            14f, 22f, TextAlignmentOptions.Center, Color.white, true);

        // C) Ana Koyu İndigo-Mor Kart Çerçevesi
        GameObject cardOuter = CreateUIObject("MainQuestCard", modalObj.transform);
        SetAnchors(cardOuter, new Vector2(0.052f, 0.112f), new Vector2(0.948f, 0.878f));
        Image cardOuterImg = cardOuter.AddComponent<Image>();
        cardOuterImg.sprite = boxSp;
        cardOuterImg.type = Image.Type.Sliced;
        cardOuterImg.color = new Color(0.62f, 0.59f, 0.84f, 1f);

        GameObject cardInner = CreateUIObject("CardInner", cardOuter.transform);
        SetAnchors(cardInner, new Vector2(0.011f, 0.007f), new Vector2(0.989f, 0.993f));
        Image cardInnerImg = cardInner.AddComponent<Image>();
        cardInnerImg.sprite = boxSp;
        cardInnerImg.type = Image.Type.Sliced;
        cardInnerImg.color = new Color(0.24f, 0.23f, 0.43f, 1f);

        // 4 köşede altın piksel parıltılar
        AddCornerSparkle(cardOuter.transform, new Vector2(-0.025f, 0.968f), new Vector2(0.045f, 1.018f));
        AddCornerSparkle(cardOuter.transform, new Vector2(0.955f, 0.968f), new Vector2(1.025f, 1.018f));
        AddCornerSparkle(cardOuter.transform, new Vector2(-0.025f, -0.018f), new Vector2(0.045f, 0.032f));
        AddCornerSparkle(cardOuter.transform, new Vector2(0.955f, -0.018f), new Vector2(1.025f, 0.032f));

        // D) Üst Mor Kurdele Başlık ("GÜNLÜK GÖREVLER") + Sağ Üstte Parşömen İkonu!
        GameObject ribbonObj = CreateUIObject("PurpleHeaderRibbon", modalObj.transform);
        SetAnchors(ribbonObj, new Vector2(0.075f, 0.822f), new Vector2(0.925f, 0.946f));
        Image ribImg = ribbonObj.AddComponent<Image>();
        ribImg.sprite = ribbonSprite != null ? ribbonSprite : boxSp;
        ribImg.preserveAspect = true;
        ribImg.color = ribbonSprite != null ? Color.white : new Color(0.48f, 0.30f, 0.78f, 1f);
        ribImg.raycastTarget = false;

        // Yazı kurdelenin altın çizgilerinin tam içinde kalır (asla yukarı taşmaz!)
        headerRibbonText = CreateLabel(ribbonObj.transform, "HeaderTitle",
            GameLocalization.T("GÜNLÜK\nGÖREVLER", "DAILY\nQUESTS"),
            new Vector2(0.20f, 0.22f), new Vector2(0.80f, 0.78f),
            14f, 25f, TextAlignmentOptions.Center, Color.white, true, useStrongTitleMat: true);
        headerRibbonText.lineSpacing = -10f;

        if (scrollSprite != null)
        {
            GameObject scrollObj = CreateUIObject("HeaderScrollIcon", ribbonObj.transform);
            SetAnchors(scrollObj, new Vector2(0.70f, 0.56f), new Vector2(0.87f, 1.12f));
            Image scImg = scrollObj.AddComponent<Image>();
            scImg.sprite = scrollSprite;
            scImg.preserveAspect = true;
            scImg.raycastTarget = false;
        }

        // E) Yenilenme Süresi Satırı: "YENİLENME SÜRESİ: [⏱] 14s 32dk"
        GameObject timerRow = CreateUIObject("ResetTimerRow", cardInner.transform);
        SetAnchors(timerRow, new Vector2(0.08f, 0.880f), new Vector2(0.92f, 0.924f));

        timerLabelText = CreateLabel(timerRow.transform, "TimerLbl",
            GameLocalization.T("YENİLENME SÜRESİ:", "RESETS IN:"),
            new Vector2(0.02f, 0.05f), new Vector2(0.57f, 0.95f),
            9.5f, 14f, TextAlignmentOptions.Right, new Color(0.88f, 0.88f, 0.98f, 1f), true);

        if (stopwatchSprite != null)
        {
            GameObject swObj = CreateUIObject("StopwatchIcon", timerRow.transform);
            SetAnchors(swObj, new Vector2(0.585f, 0.12f), new Vector2(0.655f, 0.88f));
            Image swImg = swObj.AddComponent<Image>();
            swImg.sprite = stopwatchSprite;
            swImg.preserveAspect = true;
            swImg.raycastTarget = false;
        }

        timerValueText = CreateLabel(timerRow.transform, "TimerVal", "14s 32dk",
            new Vector2(0.665f, 0.05f), new Vector2(0.98f, 0.95f),
            9.5f, 14.5f, TextAlignmentOptions.Left, new Color(1.00f, 0.88f, 0.44f, 1f), true);

        // F) GÜNLÜK ÖDÜL İLERLEMESİ KUTUSU (Referans 3'teki ferah oranlar!)
        BuildDailyRewardProgressBox(cardInner.transform, boxSp, pillSp, fillSp);

        // G) 4 LAVANTA GÖREV KARTI (y = 0.022 .. 0.652)
        float topY = 0.652f;
        float rowHeight = 0.146f;
        float rowGap = 0.014f;

        rowRefs.Clear();
        for (int i = 0; i < DailyQuestManager.QuestsPerDay; i++)
        {
            float yMax = topY - i * (rowHeight + rowGap);
            float yMin = yMax - rowHeight;
            BuildQuestRow(cardInner.transform, i, yMin, yMax, boxSp, pillSp, fillSp);
        }

        // H) Ödül alındı geri bildirim mesajı
        toastFeedbackText = CreateLabel(modalObj.transform, "ClaimToast", "",
            new Vector2(0.14f, 0.094f), new Vector2(0.86f, 0.126f),
            11f, 16f, TextAlignmentOptions.Center, new Color(1f, 0.94f, 0.44f, 1f), true);
        toastFeedbackText.gameObject.SetActive(false);

        // I) Alt Pembe "ANA MENÜ" Butonu (Referanstaki temiz pembe piksel buton!)
        GameObject mainMenuBtnObj = CreateUIObject("BackToMainMenuBtn", modalObj.transform);
        SetAnchors(mainMenuBtnObj, new Vector2(0.285f, 0.026f), new Vector2(0.715f, 0.086f));
        Image mmImg = mainMenuBtnObj.AddComponent<Image>();
        mmImg.sprite = btnPinkSprite != null ? btnPinkSprite : boxSp;
        mmImg.type = Image.Type.Sliced;
        mmImg.color = Color.white;
        Button mmBtn = mainMenuBtnObj.AddComponent<Button>();
        mmBtn.onClick.AddListener(CloseModal);
        CreateLabel(mainMenuBtnObj.transform, "Label",
            GameLocalization.T("ANA MENÜ", "MAIN MENU"),
            new Vector2(0.08f, 0.12f), new Vector2(0.92f, 0.88f),
            13f, 21f, TextAlignmentOptions.Center, Color.white, true, useStrongTitleMat: true);

        modalObj.SetActive(false);
    }

    private void BuildDailyRewardProgressBox(Transform cardInnerTr, Sprite boxSp, Sprite pillSp, Sprite fillSp)
    {
        GameObject boxOuter = CreateUIObject("ProgressBoxOuter", cardInnerTr);
        SetAnchors(boxOuter, new Vector2(0.036f, 0.674f), new Vector2(0.964f, 0.872f));
        Image outerImg = boxOuter.AddComponent<Image>();
        outerImg.sprite = boxSp;
        outerImg.type = Image.Type.Sliced;
        outerImg.color = new Color(0.48f, 0.46f, 0.74f, 1f);

        GameObject boxInner = CreateUIObject("ProgressBoxInner", boxOuter.transform);
        SetAnchors(boxInner, new Vector2(0.008f, 0.020f), new Vector2(0.992f, 0.980f));
        Image innerImg = boxInner.AddComponent<Image>();
        innerImg.sprite = boxSp;
        innerImg.type = Image.Type.Sliced;
        innerImg.color = new Color(0.18f, 0.17f, 0.35f, 1f);

        progressHeaderText = CreateLabel(boxInner.transform, "ProgTitle",
            GameLocalization.T("GÜNLÜK ÖDÜL İLERLEMESİ", "DAILY REWARD PROGRESS"),
            new Vector2(0.06f, 0.76f), new Vector2(0.94f, 0.95f),
            11f, 16.5f, TextAlignmentOptions.Center, Color.white, true);

        progressSubText = CreateLabel(boxInner.transform, "ProgSub", "",
            new Vector2(0.06f, 0.60f), new Vector2(0.94f, 0.76f),
            9.5f, 13.5f, TextAlignmentOptions.Center, Color.white, true);

        // Yatay İlerleme Çubuğu (Açık lavanta kenarlı, yeşil dolgulu!)
        GameObject trackBorder = CreateUIObject("MilestoneTrackBorder", boxInner.transform);
        SetAnchors(trackBorder, new Vector2(0.055f, 0.36f), new Vector2(0.845f, 0.45f));
        Image tbImg = trackBorder.AddComponent<Image>();
        tbImg.sprite = pillSp;
        tbImg.type = Image.Type.Sliced;
        tbImg.color = new Color(0.54f, 0.52f, 0.80f, 1f);

        GameObject trackObj = CreateUIObject("MilestoneTrack", trackBorder.transform);
        SetAnchors(trackObj, new Vector2(0.006f, 0.12f), new Vector2(0.994f, 0.88f));
        Image trackImg = trackObj.AddComponent<Image>();
        trackImg.sprite = pillSp;
        trackImg.type = Image.Type.Sliced;
        trackImg.color = new Color(0.13f, 0.13f, 0.28f, 1f);
        Mask msMask = trackObj.AddComponent<Mask>();
        msMask.showMaskGraphic = true;

        GameObject fillObj = CreateUIObject("MilestoneFill", trackObj.transform);
        SetAnchors(fillObj, Vector2.zero, Vector2.one);
        milestoneBarFillImg = fillObj.AddComponent<Image>();
        milestoneBarFillImg.sprite = fillSp;
        milestoneBarFillImg.type = Image.Type.Filled;
        milestoneBarFillImg.fillMethod = Image.FillMethod.Horizontal;
        milestoneBarFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        milestoneBarFillImg.color = new Color(0.32f, 0.88f, 0.46f, 1f);
        milestoneBarFillImg.fillAmount = 0f;

        // 3 Ahşap Kutu Aşaması (dengeli boyutta ve ferah aralıklı!)
        float[] crateXs = { 0.22f, 0.43f, 0.64f };
        for (int i = 0; i < 3; i++)
        {
            float cx = crateXs[i];
            GameObject cObj = CreateUIObject("Crate_" + (i + 1), boxInner.transform);
            SetAnchors(cObj, new Vector2(cx - 0.052f, 0.28f), new Vector2(cx + 0.052f, 0.56f));
            crateImgs[i] = cObj.AddComponent<Image>();
            crateImgs[i].sprite = crateSprite != null ? crateSprite : boxSp;
            crateImgs[i].preserveAspect = true;

            crateLabels[i] = CreateLabel(boxInner.transform, "CrateLbl_" + (i + 1),
                GameLocalization.T($"{i + 1} Görev", $"{i + 1} Quest" + (i > 0 ? "s" : "")),
                new Vector2(cx - 0.095f, 0.07f), new Vector2(cx + 0.075f, 0.25f),
                8f, 11.5f, TextAlignmentOptions.Center, Color.white, true);

            GameObject chkObj = CreateUIObject("CrateCheck_" + (i + 1), boxInner.transform);
            SetAnchors(chkObj, new Vector2(cx + 0.058f, 0.09f), new Vector2(cx + 0.098f, 0.23f));
            crateChecks[i] = chkObj.AddComponent<Image>();
            crateChecks[i].sprite = GetCheckSprite();
            crateChecks[i].preserveAspect = true;
            crateChecks[i].raycastTarget = false;
            chkObj.SetActive(false);
        }

        // 4. Aşama: GÜNLÜK BÜYÜK SANDIK (+150 COIN — ferah sağ konum!)
        GameObject chestSlot = CreateUIObject("GrandChestSlot", boxInner.transform);
        SetAnchors(chestSlot, new Vector2(0.79f, 0.27f), new Vector2(0.945f, 0.64f));
        grandChestRt = chestSlot.GetComponent<RectTransform>();

        GameObject glowObj = CreateUIObject("ChestGlow", chestSlot.transform);
        SetAnchors(glowObj, new Vector2(-0.34f, -0.34f), new Vector2(1.34f, 1.34f));
        grandChestGlowImg = glowObj.AddComponent<Image>();
        grandChestGlowImg.sprite = GetSoftGlowSprite();
        grandChestGlowImg.color = new Color(1.00f, 0.86f, 0.28f, 0.55f);
        grandChestGlowImg.raycastTarget = false;

        GameObject chestIconObj = CreateUIObject("ChestIcon", chestSlot.transform);
        SetAnchors(chestIconObj, Vector2.zero, Vector2.one);
        Image chestImg = chestIconObj.AddComponent<Image>();
        chestImg.sprite = chestSprite != null ? chestSprite : boxSp;
        chestImg.preserveAspect = true;

        grandChestBtn = chestSlot.AddComponent<Button>();
        grandChestBtn.onClick.AddListener(OnGrandChestClicked);

        grandChestClaimedBadge = CreateUIObject("ClaimedCheck", chestSlot.transform);
        SetAnchors(grandChestClaimedBadge, new Vector2(0.58f, 0.58f), new Vector2(1.04f, 1.04f));
        Image chk = grandChestClaimedBadge.AddComponent<Image>();
        chk.sprite = GetCheckSprite();
        chk.preserveAspect = true;
        chk.raycastTarget = false;
        grandChestClaimedBadge.SetActive(false);

        grandChestLabel = CreateLabel(boxInner.transform, "GrandChestLbl",
            GameLocalization.T("GÜNLÜK\nBÜYÜK SANDIK", "GRAND\nDAILY CHEST"),
            new Vector2(0.755f, 0.03f), new Vector2(0.985f, 0.26f),
            7.5f, 10.5f, TextAlignmentOptions.Center, Color.white, true);
        grandChestLabel.lineSpacing = -7f;
    }

    private void BuildQuestRow(Transform cardInnerTr, int index, float yMin, float yMax, Sprite boxSp, Sprite pillSp, Sprite fillSp)
    {
        GameObject rowObj = CreateUIObject("QuestRow_" + index, cardInnerTr);
        SetAnchors(rowObj, new Vector2(0.036f, yMin), new Vector2(0.964f, yMax));

        Image rowBg = rowObj.AddComponent<Image>();
        rowBg.sprite = rowCardSprite != null ? rowCardSprite : boxSp;
        rowBg.type = Image.Type.Sliced;
        rowBg.color = Color.white;

        QuestRowRefs r = new QuestRowRefs();

        // Sol: Görev İkonu (Referans 3'teki net piksel ikonlar!)
        GameObject iconObj = CreateUIObject("MainIcon", rowObj.transform);
        SetAnchors(iconObj, new Vector2(0.032f, 0.13f), new Vector2(0.215f, 0.87f));
        r.IconImg = iconObj.AddComponent<Image>();
        r.IconImg.preserveAspect = true;
        r.IconImg.raycastTarget = false;

        // Orta Üst: Görev Başlığı (Üst kenardan ferah boşluklu, net koyu dış çizgili beyaz!)
        r.TitleText = CreateLabel(rowObj.transform, "Title", "",
            new Vector2(0.235f, 0.45f), new Vector2(0.670f, 0.86f),
            10.5f, 16f, TextAlignmentOptions.Left, Color.white, true, useStrongTitleMat: true);
        r.TitleText.textWrappingMode = TextWrappingModes.Normal;
        r.TitleText.lineSpacing = -6f;

        // Orta Alt: Yuvarlatılmış Kapsül İlerleme Barı (Ortada "1 / 3", Sağda "33%" veya Tik!)
        GameObject barBorder = CreateUIObject("BarBorder", rowObj.transform);
        SetAnchors(barBorder, new Vector2(0.235f, 0.14f), new Vector2(0.670f, 0.37f));
        Image bbImg = barBorder.AddComponent<Image>();
        bbImg.sprite = pillSp;
        bbImg.type = Image.Type.Sliced;
        bbImg.color = new Color(0.14f, 0.12f, 0.28f, 1f);

        GameObject barTrack = CreateUIObject("BarTrack", barBorder.transform);
        SetAnchors(barTrack, new Vector2(0.012f, 0.10f), new Vector2(0.988f, 0.90f));
        Image trackImg = barTrack.AddComponent<Image>();
        trackImg.sprite = pillSp;
        trackImg.type = Image.Type.Sliced;
        trackImg.color = new Color(0.22f, 0.21f, 0.42f, 1f);
        Mask barMask = barTrack.AddComponent<Mask>();
        barMask.showMaskGraphic = true;

        GameObject barFill = CreateUIObject("BarFill", barTrack.transform);
        SetAnchors(barFill, Vector2.zero, Vector2.one);
        r.BarFillImg = barFill.AddComponent<Image>();
        r.BarFillImg.sprite = fillSp;
        r.BarFillImg.type = Image.Type.Filled;
        r.BarFillImg.fillMethod = Image.FillMethod.Horizontal;
        r.BarFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        r.BarFillImg.color = new Color(0.20f, 0.80f, 0.88f, 1f);

        r.BarCountText = CreateLabel(barBorder.transform, "BarCount", "0 / 1",
            new Vector2(0.06f, 0.08f), new Vector2(0.76f, 0.92f),
            8.5f, 12.5f, TextAlignmentOptions.Center, Color.white, true);

        r.BarPctText = CreateLabel(barBorder.transform, "BarPct", "0%",
            new Vector2(0.70f, 0.08f), new Vector2(0.94f, 0.92f),
            8f, 11.5f, TextAlignmentOptions.Right, new Color(0.88f, 0.90f, 1f, 0.96f), true);

        GameObject barChkObj = CreateUIObject("BarCheck", barBorder.transform);
        SetAnchors(barChkObj, new Vector2(0.82f, 0.14f), new Vector2(0.95f, 0.86f));
        r.BarCheckImg = barChkObj.AddComponent<Image>();
        r.BarCheckImg.sprite = GetCheckSprite();
        r.BarCheckImg.preserveAspect = true;
        r.BarCheckImg.raycastTarget = false;
        barChkObj.SetActive(false);

        // Sağ Üst: Ödül Kutusu (Büyük net Kiraz İkonu + x30 / x40 / x60)
        GameObject rewardPill = CreateUIObject("RewardPill", rowObj.transform);
        SetAnchors(rewardPill, new Vector2(0.695f, 0.54f), new Vector2(0.962f, 0.87f));
        Image rewBg = rewardPill.AddComponent<Image>();
        rewBg.sprite = boxSp;
        rewBg.type = Image.Type.Sliced;
        rewBg.color = new Color(0.42f, 0.40f, 0.64f, 0.98f);

        GameObject cherryObj = CreateUIObject("CherryIcon", rewardPill.transform);
        SetAnchors(cherryObj, new Vector2(0.08f, 0.08f), new Vector2(0.44f, 0.92f));
        Image chImg = cherryObj.AddComponent<Image>();
        chImg.sprite = cherrySprite != null ? cherrySprite : GetCircleDotSprite();
        chImg.preserveAspect = true;
        chImg.raycastTarget = false;

        r.RewardText = CreateLabel(rewardPill.transform, "RewardAmt", "x30",
            new Vector2(0.42f, 0.06f), new Vector2(0.94f, 0.94f),
            10.5f, 16.5f, TextAlignmentOptions.Center, Color.white, true);

        // Sağ Alt: Aksiyon Butonu (Yeşil AL / Sarı OYNA / Gri ALINDI)
        GameObject actObj = CreateUIObject("ActionBtn", rowObj.transform);
        SetAnchors(actObj, new Vector2(0.695f, 0.11f), new Vector2(0.962f, 0.49f));
        r.ActionBtnImg = actObj.AddComponent<Image>();
        r.ActionBtnImg.sprite = btnGoldSprite != null ? btnGoldSprite : boxSp;
        r.ActionBtnImg.type = Image.Type.Sliced;
        r.ActionBtn = actObj.AddComponent<Button>();

        int capturedIndex = index;
        r.ActionBtn.onClick.AddListener(() => OnQuestRowButtonClicked(capturedIndex));

        r.ActionBtnText = CreateLabel(actObj.transform, "BtnLabel", "OYNA",
            new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.92f),
            10.5f, 17f, TextAlignmentOptions.Center, Color.white, true, useStrongTitleMat: true);

        rowRefs.Add(r);
    }

    private void RefreshModalContents()
    {
        DailyQuestManager.EnsureToday();
        IReadOnlyList<DailyQuestDef> quests = DailyQuestManager.TodayQuests;
        int completed = DailyQuestManager.CompletedCount;

        if (progressSubText != null)
        {
            progressSubText.text = GameLocalization.T(
                $"{completed} / {DailyQuestManager.QuestsPerDay} GÖREV TAMAMLANDI",
                $"{completed} / {DailyQuestManager.QuestsPerDay} QUESTS COMPLETED");
        }

        if (milestoneBarFillImg != null)
        {
            float fillTarget = completed / (float)DailyQuestManager.QuestsPerDay;
            milestoneBarFillImg.fillAmount = Mathf.Clamp01(fillTarget);
        }

        for (int i = 0; i < 3; i++)
        {
            bool reached = completed >= (i + 1);
            if (crateLabels[i] != null)
            {
                crateLabels[i].color = reached ? new Color(0.54f, 0.98f, 0.62f, 1f) : Color.white;
                crateLabels[i].text = GameLocalization.T(
                    $"{i + 1} Görev",
                    $"{i + 1} Quest" + (i > 0 ? "s" : ""));
            }
            if (crateChecks[i] != null)
            {
                crateChecks[i].gameObject.SetActive(reached);
            }
            if (crateImgs[i] != null)
            {
                crateImgs[i].color = reached ? Color.white : new Color(0.82f, 0.82f, 0.88f, 0.96f);
            }
        }

        bool canClaimChest = DailyQuestManager.CanClaimChest;
        bool chestClaimed = DailyQuestManager.IsChestClaimed;
        if (grandChestGlowImg != null)
        {
            grandChestGlowImg.color = canClaimChest
                ? new Color(1.00f, 0.88f, 0.24f, 0.72f)
                : (chestClaimed ? new Color(0.38f, 0.94f, 0.48f, 0.26f) : new Color(1.00f, 0.84f, 0.24f, 0.30f));
        }
        if (grandChestClaimedBadge != null) grandChestClaimedBadge.SetActive(chestClaimed);
        if (grandChestLabel != null)
        {
            grandChestLabel.text = chestClaimed
                ? GameLocalization.T("SANDIK\nALINDI!", "CHEST\nCLAIMED!")
                : (canClaimChest
                    ? GameLocalization.T($"AÇ!\n+{DailyQuestManager.ChestReward}", $"OPEN!\n+{DailyQuestManager.ChestReward}")
                    : GameLocalization.T("GÜNLÜK\nBÜYÜK SANDIK", "GRAND\nDAILY CHEST"));
            grandChestLabel.color = chestClaimed
                ? new Color(0.54f, 0.98f, 0.62f, 1f)
                : (canClaimChest ? new Color(1.00f, 0.92f, 0.44f, 1f) : Color.white);
        }

        for (int i = 0; i < rowRefs.Count && i < quests.Count; i++)
        {
            DailyQuestDef def = quests[i];
            QuestRowRefs r = rowRefs[i];

            int prog = DailyQuestManager.GetProgress(def);
            bool done = prog >= def.Target;
            bool claimed = DailyQuestManager.IsClaimed(def);
            float ratio = Mathf.Clamp01(prog / (float)Mathf.Max(1, def.Target));

            ApplyQuestIcon(def.Type, r);

            r.TitleText.text = def.Title;
            r.RewardText.text = "x" + def.Reward;

            r.BarFillImg.fillAmount = done ? 1f : (prog > 0 ? Mathf.Max(0.12f, ratio) : 0f);
            r.BarFillImg.color = done
                ? new Color(0.30f, 0.86f, 0.42f, 1f)
                : new Color(0.20f, 0.80f, 0.88f, 1f);

            int pct = Mathf.RoundToInt(ratio * 100f);
            r.BarCountText.text = $"{prog} / {def.Target}";
            r.BarPctText.gameObject.SetActive(!done);
            r.BarPctText.text = pct + "%";
            r.BarCheckImg.gameObject.SetActive(done);

            if (claimed)
            {
                r.ActionBtn.interactable = false;
                r.ActionBtnImg.sprite = GetPixelBoxSprite();
                r.ActionBtnImg.color = new Color(0.42f, 0.42f, 0.56f, 0.92f);
                r.ActionBtnText.text = GameLocalization.T("ALINDI", "CLAIMED");
                r.ActionBtnText.color = new Color(0.86f, 0.88f, 0.95f, 1f);
            }
            else if (done)
            {
                r.ActionBtn.interactable = true;
                r.ActionBtnImg.sprite = btnGreenSprite != null ? btnGreenSprite : GetPixelBoxSprite();
                r.ActionBtnImg.color = Color.white;
                r.ActionBtnText.text = GameLocalization.T("AL", "CLAIM");
                r.ActionBtnText.color = Color.white;
            }
            else
            {
                r.ActionBtn.interactable = true;
                r.ActionBtnImg.sprite = btnGoldSprite != null ? btnGoldSprite : GetPixelBoxSprite();
                r.ActionBtnImg.color = Color.white;
                r.ActionBtnText.text = GameLocalization.T("OYNA", "PLAY");
                r.ActionBtnText.color = Color.white;
            }
        }
    }

    private void ApplyQuestIcon(DailyQuestType type, QuestRowRefs r)
    {
        switch (type)
        {
            case DailyQuestType.ClimbPlatforms:
                r.IconImg.sprite = iconClimbSprite != null ? iconClimbSprite : GetCharacterSprite(CharacterShopData.PinkManId);
                break;

            case DailyQuestType.SuperFeetJump:
                r.IconImg.sprite = iconFeetSprite != null ? iconFeetSprite : PowerUpPickup.GetSuperFeetSprite();
                break;

            case DailyQuestType.DuelWin:
                r.IconImg.sprite = iconDuelSprite != null ? iconDuelSprite : GetCharacterSprite(CharacterShopData.NinjaFrogId);
                break;

            case DailyQuestType.RocketBoost:
                r.IconImg.sprite = iconRocketSprite != null ? iconRocketSprite : PowerUpPickup.GetRocketPickupSprite();
                break;

            case DailyQuestType.CollectFruit:
                r.IconImg.sprite = cherrySprite != null ? cherrySprite : GetCircleDotSprite();
                break;

            case DailyQuestType.ReachScore:
                Sprite trophy = Resources.Load<Sprite>("UI/icon_trophy_pixel");
                r.IconImg.sprite = trophy != null ? trophy : GetCharacterSprite(CharacterShopData.VirtualGuyId);
                break;
        }
    }

    private void OnQuestRowButtonClicked(int index)
    {
        IReadOnlyList<DailyQuestDef> quests = DailyQuestManager.TodayQuests;
        if (index < 0 || index >= quests.Count) return;

        DailyQuestDef def = quests[index];
        bool done = DailyQuestManager.IsCompleted(def);
        bool claimed = DailyQuestManager.IsClaimed(def);

        if (done && !claimed)
        {
            if (DailyQuestManager.Claim(def))
            {
                GameAudioManager.PlayShopPurchase();
                ShowModalToast(GameLocalization.T(
                    $"+{def.Reward} COİN KAZANDIN!",
                    $"+{def.Reward} COINS CLAIMED!"));
                RefreshModalContents();
                RefreshMenuBadge();
            }
            return;
        }

        if (!done)
        {
            CloseModal();
            MultiplayerManager mp = MultiplayerManager.EnsureInstance();
            if (mp != null)
            {
                mp.TogglePlayModeSelector();
            }
        }
    }

    private void OnGrandChestClicked()
    {
        if (DailyQuestManager.CanClaimChest)
        {
            if (DailyQuestManager.ClaimChest())
            {
                GameAudioManager.PlayWinJingle();
                ShowModalToast(GameLocalization.T(
                    $"BÜYÜK SANDIK AÇILDI! +{DailyQuestManager.ChestReward} COİN!",
                    $"GRAND CHEST OPENED! +{DailyQuestManager.ChestReward} COINS!"));
                RefreshModalContents();
                RefreshMenuBadge();
            }
        }
        else if (!DailyQuestManager.IsChestClaimed)
        {
            GameAudioManager.PlayButtonClick();
            ShowModalToast(GameLocalization.T(
                $"4 görevi tamamla -> +{DailyQuestManager.ChestReward} Coin!",
                $"Complete all 4 quests -> +{DailyQuestManager.ChestReward} Coins!"));
        }
    }

    private void ShowModalToast(string msg)
    {
        if (toastFeedbackText == null) return;
        if (toastFeedbackCoroutine != null) StopCoroutine(toastFeedbackCoroutine);
        toastFeedbackCoroutine = StartCoroutine(ModalToastRoutine(msg));
    }

    private IEnumerator ModalToastRoutine(string msg)
    {
        toastFeedbackText.text = msg;
        toastFeedbackText.gameObject.SetActive(true);
        yield return new WaitForSecondsRealtime(2.0f);
        if (toastFeedbackText != null) toastFeedbackText.gameObject.SetActive(false);
        toastFeedbackCoroutine = null;
    }

    private void Update()
    {
        if (menuBadgeObj != null && menuBadgeObj.activeInHierarchy)
        {
            float s = 1f + Mathf.Sin(Time.unscaledTime * 6f) * 0.12f;
            menuBadgeObj.transform.localScale = new Vector3(s, s, 1f);
        }

        if (!IsModalOpen) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CloseModal();
            return;
        }

        timerRefreshAccum += Time.unscaledDeltaTime;
        if (timerRefreshAccum >= 1f)
        {
            timerRefreshAccum = 0f;
            UpdateResetTimerText(force: false);
        }

        if (grandChestRt != null)
        {
            if (DailyQuestManager.CanClaimChest)
            {
                float s = 1.04f + Mathf.Sin(Time.unscaledTime * 7f) * 0.08f;
                float rot = Mathf.Sin(Time.unscaledTime * 11f) * 6f;
                grandChestRt.localScale = new Vector3(s, s, 1f);
                grandChestRt.localRotation = Quaternion.Euler(0f, 0f, rot);
            }
            else if (grandChestRt.localScale != Vector3.one || grandChestRt.localRotation != Quaternion.identity)
            {
                grandChestRt.localScale = Vector3.one;
                grandChestRt.localRotation = Quaternion.identity;
            }
        }
    }

    private void UpdateResetTimerText(bool force)
    {
        if (timerValueText == null) return;

        double secs = DailyQuestManager.SecondsUntilReset;
        if (secs <= 1.0)
        {
            DailyQuestManager.EnsureToday();
            RefreshModalContents();
        }

        TimeSpan ts = TimeSpan.FromSeconds(secs);
        string formatted = GameLocalization.IsEnglish
            ? $"{ts.Hours}h {ts.Minutes:D2}m"
            : $"{ts.Hours}s {ts.Minutes:D2}dk";

        if (force || formatted != lastTimerString)
        {
            lastTimerString = formatted;
            timerValueText.text = formatted;
        }
    }

    // =========================================================================
    // DEKORATİF YILDIZLAR & YARDIMCI METODLAR
    // =========================================================================
    private void SpawnDecorativeStars(Transform parent)
    {
        Vector2[] positions =
        {
            new Vector2(0.08f, 0.94f), new Vector2(0.24f, 0.96f), new Vector2(0.73f, 0.95f),
            new Vector2(0.16f, 0.91f), new Vector2(0.03f, 0.72f), new Vector2(0.97f, 0.64f),
            new Vector2(0.03f, 0.36f), new Vector2(0.97f, 0.28f), new Vector2(0.12f, 0.06f),
            new Vector2(0.86f, 0.07f), new Vector2(0.20f, 0.03f), new Vector2(0.80f, 0.03f)
        };
        for (int i = 0; i < positions.Length; i++)
        {
            GameObject st = CreateUIObject("BgStar_" + i, parent);
            float sz = (i % 3 == 0) ? 0.017f : 0.009f;
            SetAnchors(st,
                new Vector2(positions[i].x - sz, positions[i].y - sz * 0.52f),
                new Vector2(positions[i].x + sz, positions[i].y + sz * 0.52f));
            Image img = st.AddComponent<Image>();
            img.sprite = (i % 3 == 0 && starSparkleSprite != null) ? starSparkleSprite : (starDotSprite != null ? starDotSprite : GetCircleDotSprite());
            img.preserveAspect = true;
            img.color = new Color(1f, 0.96f, 0.80f, (i % 2 == 0) ? 0.75f : 0.42f);
            img.raycastTarget = false;
        }
    }

    private void AddCornerSparkle(Transform parent, Vector2 min, Vector2 max)
    {
        GameObject sp = CreateUIObject("CornerSparkle", parent);
        SetAnchors(sp, min, max);
        Image img = sp.AddComponent<Image>();
        img.sprite = starSparkleSprite != null ? starSparkleSprite : GetCircleDotSprite();
        img.preserveAspect = true;
        img.color = new Color(1f, 0.90f, 0.42f, 1f);
        img.raycastTarget = false;
    }

    private Sprite GetCharacterSprite(string charId)
    {
        if (shopConfig == null) shopConfig = CharacterShopConfig.Load();
        if (shopConfig == null) return null;
        CharacterShopConfig.CharacterVisualEntry entry = shopConfig.GetVisualEntry(charId);
        if (entry != null && entry.idleFrames != null && entry.idleFrames.Length > 0)
            return entry.idleFrames[0];
        return null;
    }

    private static Canvas FindPrimaryCanvas()
    {
        Canvas[] canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        Canvas best = null;
        for (int i = 0; i < canvases.Length; i++)
        {
            if (canvases[i] == null || !canvases[i].isRootCanvas) continue;
            if (canvases[i].name == "Canvas") return canvases[i];
            if (best == null) best = canvases[i];
        }
        return best;
    }

    private TMP_FontAsset ResolveArcadeFont()
    {
        TMP_FontAsset resolved = null;
        string[] probeNames = { "PlayButton", "Kostumler Button", "Ayarlar Button", "ScoreText", "RestartButton" };
        for (int i = 0; i < probeNames.Length; i++)
        {
            GameObject go = GameObject.Find(probeNames[i]);
            if (go != null)
            {
                TextMeshProUGUI tmp = go.GetComponentInChildren<TextMeshProUGUI>(true);
                if (tmp != null && tmp.font != null)
                {
                    resolved = tmp.font;
                    break;
                }
            }
        }
        if (resolved == null && shopConfig != null && shopConfig.uiFont != null) resolved = shopConfig.uiFont;
        if (resolved == null) resolved = TMP_Settings.defaultFontAsset;

        if (resolved != null && resolved.material != null)
        {
            if (crispOutlineMat != null) Destroy(crispOutlineMat);
            crispOutlineMat = BuildOutlineMaterial(resolved.material, "DailyQuestsCrispMat", 0.19f, 0.04f, new Color32(24, 18, 52, 255));

            if (titleOutlineMat != null) Destroy(titleOutlineMat);
            titleOutlineMat = BuildOutlineMaterial(resolved.material, "DailyQuestsTitleMat", 0.25f, 0.06f, new Color32(24, 16, 48, 255));
        }

        return resolved;
    }

    private static Material BuildOutlineMaterial(Material source, string matName, float outlineWidth, float dilate, Color32 outlineCol)
    {
        Material m = new Material(source);
        m.name = matName;
        m.EnableKeyword("OUTLINE_ON");
        m.EnableKeyword("UNDERLAY_ON");
        if (m.HasProperty(ShaderUtilities.ID_OutlineWidth)) m.SetFloat(ShaderUtilities.ID_OutlineWidth, outlineWidth);
        if (m.HasProperty(ShaderUtilities.ID_OutlineColor)) m.SetColor(ShaderUtilities.ID_OutlineColor, outlineCol);
        if (m.HasProperty(ShaderUtilities.ID_FaceDilate)) m.SetFloat(ShaderUtilities.ID_FaceDilate, dilate);
        if (m.HasProperty(ShaderUtilities.ID_UnderlayColor)) m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color32(12, 8, 28, 200));
        if (m.HasProperty(ShaderUtilities.ID_UnderlayOffsetX)) m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.25f);
        if (m.HasProperty(ShaderUtilities.ID_UnderlayOffsetY)) m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.45f);
        return m;
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one;
        return go;
    }

    private static void SetAnchors(GameObject go, Vector2 min, Vector2 max)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private TextMeshProUGUI CreateLabel(
        Transform parent,
        string name,
        string text,
        Vector2 anchorMin,
        Vector2 anchorMax,
        float minFontSize,
        float maxFontSize,
        TextAlignmentOptions align,
        Color color,
        bool addOutline,
        bool useStrongTitleMat = false)
    {
        GameObject obj = CreateUIObject(name, parent);
        SetAnchors(obj, anchorMin, anchorMax);

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.alignment = align;
        tmp.color = color;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = minFontSize;
        tmp.fontSizeMax = maxFontSize;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;

        if (arcadeFont != null)
        {
            tmp.font = arcadeFont;
            if (addOutline)
            {
                Material mat = useStrongTitleMat ? titleOutlineMat : crispOutlineMat;
                if (mat != null) tmp.fontSharedMaterial = mat;
            }
        }

        return tmp;
    }

    private static Sprite GetPixelBoxSprite()
    {
        if (cachedBoxSprite != null) return cachedBoxSprite;

        const int s = 24;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        Color32[] px = new Color32[s * s];
        Color32 white = new Color32(255, 255, 255, 255);
        Color32 clear = new Color32(0, 0, 0, 0);

        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                bool cut =
                    (x == 0 && (y <= 2 || y >= s - 3)) ||
                    (x == s - 1 && (y <= 2 || y >= s - 3)) ||
                    (y == 0 && (x <= 2 || x >= s - 3)) ||
                    (y == s - 1 && (x <= 2 || x >= s - 3)) ||
                    ((x == 1 || x == s - 2) && (y == 1 || y == s - 2));
                px[y * s + x] = cut ? clear : white;
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        cachedBoxSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(6, 6, 6, 6));
        return cachedBoxSprite;
    }

    private static Sprite GetPillSprite()
    {
        if (cachedPillSprite != null) return cachedPillSprite;

        const int s = 24;
        const float r = 11f;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        Color32[] px = new Color32[s * s];
        float c = (s - 1) * 0.5f;
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                byte a = (byte)(Mathf.Clamp01(r - d + 0.5f) * 255f);
                px[y * s + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        cachedPillSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(10, 10, 10, 10));
        return cachedPillSprite;
    }

    private static Sprite GetSolidSprite()
    {
        if (cachedFillSprite != null) return cachedFillSprite;
        Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color32[] px = new Color32[16];
        for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
        tex.SetPixels32(px);
        tex.Apply();
        cachedFillSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
        return cachedFillSprite;
    }

    private static Sprite GetCircleDotSprite()
    {
        if (cachedDotSprite != null) return cachedDotSprite;
        const int s = 24;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color32[] px = new Color32[s * s];
        float c = (s - 1) * 0.5f;
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                byte a = (byte)(Mathf.Clamp01(c - d + 0.5f) * 255f);
                px[y * s + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        cachedDotSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        return cachedDotSprite;
    }

    private static Sprite GetSoftGlowSprite()
    {
        if (cachedSoftGlowSprite != null) return cachedSoftGlowSprite;
        const int s = 64;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color32[] px = new Color32[s * s];
        float c = (s - 1) * 0.5f;
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float falloff = Mathf.Clamp01(1f - d);
                byte a = (byte)(falloff * falloff * 255f);
                px[y * s + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        cachedSoftGlowSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        return cachedSoftGlowSprite;
    }

    /// <summary>
    /// Referans 2'deki koyu kahve çerçeveli, parlak altın-sarı dolgulu ve koyu kırmızı "!" ünlemli bildirim rozeti.
    /// </summary>
    private static Sprite GetAlertBadgeSprite()
    {
        if (cachedAlertBadgeSprite != null) return cachedAlertBadgeSprite;

        const int s = 32;
        Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color32[] px = new Color32[s * s];
        float c = (s - 1) * 0.5f;
        Color32 borderCol = new Color32(96, 42, 16, 255);
        Color32 topGold = new Color32(255, 232, 74, 255);
        Color32 botGold = new Color32(246, 186, 28, 255);
        Color32 shineCol = new Color32(255, 248, 168, 255);
        Color32 bangCol = new Color32(168, 22, 24, 255);
        Color32 clear = new Color32(0, 0, 0, 0);

        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                float dx = x - c;
                float dy = y - c;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                if (dist > 15.2f)
                {
                    px[y * s + x] = clear;
                    continue;
                }

                if (dist >= 12.8f)
                {
                    px[y * s + x] = borderCol;
                    continue;
                }

                // "!" gövdesi ve noktası (Unity texture y=0 alt, y=31 üst)
                bool isBangStem = Mathf.Abs(dx) <= 1.85f && y >= 12 && y <= 24;
                bool isBangDot = (dx * dx + (y - 8.2f) * (y - 8.2f)) <= 4.4f;
                if (isBangStem || isBangDot)
                {
                    px[y * s + x] = bangCol;
                    continue;
                }

                float ny = y / (float)(s - 1);
                Color32 col = Color32.Lerp(botGold, topGold, ny);
                if (dist >= 10.6f && dy > 4.5f) col = Color32.Lerp(col, shineCol, 0.65f);
                px[y * s + x] = col;
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        cachedAlertBadgeSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        return cachedAlertBadgeSprite;
    }

    private static Sprite GetCheckSprite()
    {
        if (cachedCheckSprite != null) return cachedCheckSprite;
        string[] rows =
        {
            "................",
            ".............##.",
            "............#XX#",
            "...........#XXX#",
            "..........#XXX#.",
            ".........#XXX#..",
            ".##.....#XXX#...",
            "#XX#...#XXX#....",
            "#XXX#.#XXX#.....",
            ".#XXX#XXX#......",
            "..#XXXXX#.......",
            "...#XXX#........",
            "....#X#.........",
            ".....#..........",
            "................",
            "................"
        };
        int h = rows.Length;
        int w = rows[0].Length;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color32[] px = new Color32[w * h];
        Color32 border = new Color32(14, 62, 22, 255);
        Color32 fill = new Color32(132, 250, 108, 255);
        Color32 clear = new Color32(0, 0, 0, 0);
        for (int r = 0; r < h; r++)
        {
            int y = h - 1 - r;
            for (int x = 0; x < w; x++)
            {
                char ch = rows[r][x];
                px[y * w + x] = ch == '#' ? border : (ch == 'X' ? fill : clear);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        cachedCheckSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
        return cachedCheckSprite;
    }
}
