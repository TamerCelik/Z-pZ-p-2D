using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Skybound Geliştirilmiş Kenar Bayrağı (Rival Marker — SampleScene):
/// Ekranın sağ kenarına sabitlenmiş, görüşü engellemeyen 3 aşamalı kompakt rakip göstergesi:
/// 1) NORMAL TAKİP (KOMPAKT): Sağ kenarda ufak bayrak — avatar + "#14" + kalan skor ("86 ▲") + ince yeşil bar.
/// 2) YAKLAŞINCA (< 15 puan): Bayrak genişleyip rakibin tam adını ("#14 TURBOKURBAGA71  12 ▲") gösterir,
///    altın çerçeve + taç parıltısı yanar ve ekran boyunca ince kesikli hedef çizgisi belirir.
/// 3) GEÇİLDİĞİNDE (ANLIK BİLDİRİM): Yeşil kutlama bayrağı ("GEÇTİN! #14 İSİM ✓") + parıltı efektleri,
///    1.5 saniye sonra otomatik olarak sağdan kayarak gizlenir.
/// </summary>
public class RivalScoreChaseHUD : MonoBehaviour
{
    private const float MaxApproachDistance = 60f;
    private const float MinScoreToRevealFirstRival = 5f;
    private const float CloseGlowThreshold = 15f;
    private const float PassedBannerDuration = 1.5f;

    // Ekranın üst-sağ kenarına yaslı konum (COIN yazısının hemen altı, oynanış alanından uzak!)
    private const float FlagAnchorYMin = 0.785f;
    private const float FlagAnchorYMax = 0.831f;

    // 3 durumun genişlik oranları (hepsi sağ kenara flush: anchorMax.x = 1.00f)
    private const float CompactAnchorXMin = 0.715f;  // %28.5 genişlik (ultra kompakt)
    private const float ExpandedAnchorXMin = 0.540f; // %46 genişlik (<15 puan: tam isim + altın parıltı)
    private const float PassedAnchorXMin = 0.625f;   // %37.5 genişlik (kompakt yeşil "GEÇTİN! #14 İSİM ✓")

    private const float SlideHiddenOffsetX = 620f;

    // Opaklık (hepsi daha saydam — arkasındaki platformlar asla kapanmaz!)
    private const float CompactAlpha = 0.56f;
    private const float CloseAlpha = 0.68f;
    private const float PassedAlpha = 0.74f;

    public static RivalScoreChaseHUD Instance { get; private set; }

    private struct RivalTarget
    {
        public int Rank;
        public string Username;
        public int Score;
        public string CharacterId;
    }

    private enum MarkerState
    {
        Hidden,
        CompactChase,
        CloseGlow,
        Passed
    }

    private Canvas rootCanvas;
    private CharacterShopConfig shopConfig;
    private TMP_FontAsset arcadeFont;
    private Material crispTextMaterial;
    private GameManager cachedGm;

    private GameObject hudRootObj;
    private RectTransform flagRt;
    private CanvasGroup flagCanvasGroup;
    private Image flagOuterBorderImg;
    private Image flagInnerFillImg;

    // Normal & Yaklaşınca içeriği
    private GameObject chaseContentObj;
    private Image avatarImg;
    private TextMeshProUGUI rankAndNameText;
    private TextMeshProUGUI remainNumberText;
    private Image upTriangleImg;
    private Image progressFillImg;
    private GameObject goldCrownObj;
    private GameObject goldSparkleLeftObj;
    private GameObject goldSparkleRightObj;

    // Geçildi (Yeşil Kutlama) içeriği
    private GameObject passedContentObj;
    private Image passedAvatarImg;
    private TextMeshProUGUI passedMainText;
    private Image passedCheckImg;
    private RectTransform passedSheenRt;
    private readonly List<RectTransform> celebrationSparkles = new List<RectTransform>();
    private readonly List<Vector2> celebrationSparkleDirs = new List<Vector2>();

    private static Sprite cachedRightFlushTabSprite;
    private static Sprite cachedBeveledBodySprite;
    private static Sprite cachedSquareFrameSprite;
    private static Sprite cachedSolidSprite;
    private static Sprite cachedUpTriangleSprite;
    private static Sprite cachedSparkleSprite;
    private static Sprite cachedCheckSprite;
    private static Sprite cachedSheenSprite;

    private readonly List<RivalTarget> rivals = new List<RivalTarget>();
    private int nextRivalIndex;
    private MarkerState currentState = MarkerState.Hidden;
    private float passedTimer;
    private RivalTarget lastPassedRival;
    private float currentSlideX = SlideHiddenOffsetX;
    private float currentAnchorXMin = CompactAnchorXMin;
    private float cardPopTimer;
    private int lastShownScoreInt = -1;
    private bool isSampleSceneActive;

    // Tema Renkleri (Zengin 16-bit piksel paleti)
    private static readonly Color CompactBorderCol = new Color(0.06f, 0.28f, 0.42f, 0.98f);
    private static readonly Color CompactFillCol = new Color(0.14f, 0.48f, 0.64f, 0.94f);

    private static readonly Color CloseBorderCol = new Color(0.74f, 0.44f, 0.04f, 1.00f);
    private static readonly Color CloseFillCol = new Color(0.98f, 0.78f, 0.18f, 0.96f);

    private static readonly Color PassedBorderCol = new Color(0.08f, 0.42f, 0.18f, 1.00f);
    private static readonly Color PassedFillCol = new Color(0.20f, 0.78f, 0.36f, 0.96f);

    private static readonly Color LeaderBorderCol = new Color(0.98f, 0.76f, 0.14f, 1.00f);
    private static readonly Color LeaderFillCol = new Color(0.22f, 0.74f, 0.34f, 0.98f);

    // Zengin arcade yazı gradyanları
    private static readonly VertexGradient GradSnowCyan = new VertexGradient(
        new Color(1.00f, 1.00f, 1.00f, 1f), new Color(1.00f, 1.00f, 1.00f, 1f),
        new Color(0.76f, 0.94f, 1.00f, 1f), new Color(0.76f, 0.94f, 1.00f, 1f));

    private static readonly VertexGradient GradGoldGlow = new VertexGradient(
        new Color(1.00f, 0.99f, 0.76f, 1f), new Color(1.00f, 0.99f, 0.76f, 1f),
        new Color(1.00f, 0.74f, 0.16f, 1f), new Color(1.00f, 0.74f, 0.16f, 1f));

    private static readonly VertexGradient GradNeonMint = new VertexGradient(
        new Color(0.84f, 1.00f, 0.76f, 1f), new Color(0.84f, 1.00f, 0.76f, 1f),
        new Color(0.26f, 0.92f, 0.44f, 1f), new Color(0.26f, 0.92f, 0.44f, 1f));

    private static readonly VertexGradient GradVictoryGold = new VertexGradient(
        new Color(1.00f, 1.00f, 0.88f, 1f), new Color(1.00f, 1.00f, 0.88f, 1f),
        new Color(0.88f, 1.00f, 0.64f, 1f), new Color(0.88f, 1.00f, 0.64f, 1f));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        EnsureInstance();
        if (Instance != null)
        {
            Instance.AttachToCurrentScene();
        }
    }

    public static RivalScoreChaseHUD EnsureInstance()
    {
        if (Instance != null) return Instance;

        GameObject go = new GameObject("RivalScoreChaseHUDManager");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<RivalScoreChaseHUD>();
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
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        GameLocalization.OnLanguageChanged -= HandleLanguageChanged;
        if (LeaderboardService.Instance != null)
        {
            LeaderboardService.Instance.OnDualLeaderboardUpdated -= HandleDualLeaderboardUpdated;
        }
        if (crispTextMaterial != null) Destroy(crispTextMaterial);
        if (Instance == this) Instance = null;
    }

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachToCurrentScene();
    }

    private void HandleLanguageChanged()
    {
        if (!isSampleSceneActive || hudRootObj == null) return;
        lastShownScoreInt = -1;
        if (currentState == MarkerState.Passed)
        {
            RefreshPassedTexts(lastPassedRival);
        }
    }

    private void AttachToCurrentScene()
    {
        string sceneName = SceneManager.GetActiveScene().name;
        isSampleSceneActive = sceneName != "MenuScene";

        rivals.Clear();
        nextRivalIndex = 0;
        currentState = MarkerState.Hidden;
        passedTimer = 0f;
        currentSlideX = SlideHiddenOffsetX;
        currentAnchorXMin = CompactAnchorXMin;
        cardPopTimer = 0f;
        lastShownScoreInt = -1;
        hudRootObj = null;
        celebrationSparkles.Clear();
        celebrationSparkleDirs.Clear();

        if (!isSampleSceneActive) return;

        rootCanvas = FindPrimaryCanvas();
        if (rootCanvas == null) return;

        cachedGm = GameManager.Instance != null ? GameManager.Instance : Object.FindFirstObjectByType<GameManager>();
        shopConfig = CharacterShopConfig.Load();
        arcadeFont = ResolveArcadeFont();

        Transform old = rootCanvas.transform.Find("RivalScoreChaseHUD");
        if (old != null) Destroy(old.gameObject);

        BuildEdgeFlagUI(rootCanvas.transform);

        LeaderboardService svc = LeaderboardService.EnsureInstance();
        if (svc != null)
        {
            svc.OnDualLeaderboardUpdated -= HandleDualLeaderboardUpdated;
            svc.OnDualLeaderboardUpdated += HandleDualLeaderboardUpdated;

            if (svc.CachedDualLeaderboard != null)
            {
                RebuildRivalList(svc.CachedDualLeaderboard);
            }

            svc.FetchDualLeaderboard(100, null);
        }
    }

    private void HandleDualLeaderboardUpdated(LeaderboardService.DualLeaderboardResponse data)
    {
        if (!isSampleSceneActive || data == null) return;
        RebuildRivalList(data);
    }

    private void RebuildRivalList(LeaderboardService.DualLeaderboardResponse data)
    {
        if (data == null) return;

        LeaderboardService.LeaderboardEntry[] source = GameManager.IsEasyMode
            ? data.easy_entries
            : data.hard_entries;

        if (source == null || source.Length == 0) return;

        string myName = LeaderboardService.Instance != null ? LeaderboardService.Instance.CurrentUsername : string.Empty;

        rivals.Clear();
        for (int i = 0; i < source.Length; i++)
        {
            LeaderboardService.LeaderboardEntry e = source[i];
            if (e == null) continue;
            if (e.is_me) continue;
            if (!string.IsNullOrEmpty(myName) && string.Equals(e.username, myName, System.StringComparison.OrdinalIgnoreCase))
                continue;
            if (e.best_score <= 0) continue;

            rivals.Add(new RivalTarget
            {
                Rank = e.rank > 0 ? e.rank : (i + 1),
                Username = string.IsNullOrEmpty(e.username) ? ("#" + (i + 1)) : e.username,
                Score = e.best_score,
                CharacterId = string.IsNullOrEmpty(e.character_id) ? CharacterShopData.PinkManId : e.character_id
            });
        }

        rivals.Sort((a, b) =>
        {
            int cmp = a.Score.CompareTo(b.Score);
            if (cmp != 0) return cmp;
            return b.Rank.CompareTo(a.Rank);
        });

        int currentScoreInt = Mathf.FloorToInt(GameManager.currentScore);
        nextRivalIndex = 0;
        while (nextRivalIndex < rivals.Count && rivals[nextRivalIndex].Score <= currentScoreInt)
        {
            nextRivalIndex++;
        }
        lastShownScoreInt = -1;
    }

    // =========================================================================
    // SAĞ KENARA SABİTLENMİŞ KOMPAKT BAYRAK UI'SI
    // =========================================================================
    private void BuildEdgeFlagUI(Transform canvasTr)
    {
        Sprite tabSprite = GetRightFlushTabSprite();
        Sprite sqSprite = GetSquareFrameSprite();
        Sprite solidSprite = GetSolidSprite();

        hudRootObj = CreateUIObject("RivalScoreChaseHUD", canvasTr);
        SetAnchors(hudRootObj, Vector2.zero, Vector2.one);
        hudRootObj.transform.SetAsFirstSibling();

        // Sağ Kenara Yapışık Ana Bayrak Kartı
        GameObject flagObj = CreateUIObject("RivalEdgeFlag", hudRootObj.transform);
        flagRt = flagObj.GetComponent<RectTransform>();
        flagRt.anchorMin = new Vector2(CompactAnchorXMin, FlagAnchorYMin);
        flagRt.anchorMax = new Vector2(1.000f, FlagAnchorYMax);
        flagRt.offsetMin = Vector2.zero;
        flagRt.offsetMax = Vector2.zero;
        flagRt.anchoredPosition = new Vector2(SlideHiddenOffsetX, 0f);

        flagCanvasGroup = flagObj.AddComponent<CanvasGroup>();
        flagCanvasGroup.alpha = 0f;
        flagCanvasGroup.blocksRaycasts = false;
        flagCanvasGroup.interactable = false;

        // Dış piksel çerçeve (solu yuvarlatılmış, sağı ekran kenarına düz!)
        flagOuterBorderImg = flagObj.AddComponent<Image>();
        flagOuterBorderImg.sprite = tabSprite;
        flagOuterBorderImg.type = Image.Type.Sliced;
        flagOuterBorderImg.color = CompactBorderCol;
        flagOuterBorderImg.raycastTarget = false;

        // İç gövde dolgu (üstten parıltılı, alttan derinlikli 16-bit piksel bevel!)
        GameObject innerObj = CreateUIObject("InnerBody", flagObj.transform);
        SetAnchors(innerObj, new Vector2(0.018f, 0.08f), new Vector2(1.000f, 0.92f));
        flagInnerFillImg = innerObj.AddComponent<Image>();
        flagInnerFillImg.sprite = GetBeveledBodySprite();
        flagInnerFillImg.type = Image.Type.Sliced;
        flagInnerFillImg.color = CompactFillCol;
        flagInnerFillImg.raycastTarget = false;

        // --- A) TAKİP & YAKLAŞMA İÇERİĞİ ---
        chaseContentObj = CreateUIObject("ChaseContent", innerObj.transform);
        SetAnchors(chaseContentObj, Vector2.zero, Vector2.one);

        // Sol: Kare karakter avatar çerçevesi (asla esnemez!)
        GameObject avSlot = CreateUIObject("AvatarSlot", chaseContentObj.transform);
        SetAnchors(avSlot, new Vector2(0.04f, 0.12f), new Vector2(0.24f, 0.88f));

        GameObject avFrame = CreateUIObject("AvatarFrame", avSlot.transform);
        SetAnchors(avFrame, Vector2.zero, Vector2.one);
        AspectRatioFitter avArf = avFrame.AddComponent<AspectRatioFitter>();
        avArf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        avArf.aspectRatio = 1f;

        Image avFrameImg = avFrame.AddComponent<Image>();
        avFrameImg.sprite = sqSprite;
        avFrameImg.type = Image.Type.Sliced;
        avFrameImg.color = new Color(0.98f, 0.96f, 0.90f, 0.96f);
        avFrameImg.raycastTarget = false;

        GameObject avObj = CreateUIObject("Avatar", avFrame.transform);
        SetAnchors(avObj, new Vector2(0.09f, 0.08f), new Vector2(0.91f, 0.92f));
        avatarImg = avObj.AddComponent<Image>();
        avatarImg.preserveAspect = true;
        avatarImg.raycastTarget = false;

        // Üst Satır Sol: Normalde "#14", yaklaşınca "#14 TURBOKURBAGA71"
        rankAndNameText = CreateLabel(chaseContentObj.transform, "RankAndName", "#14",
            new Vector2(0.25f, 0.44f), new Vector2(0.71f, 0.92f),
            8.5f, 14f, TextAlignmentOptions.Left, Color.white, true);

        // Üst Satır Sağ: Kalan Puan ("86" / "12") + yukarı üçgen piksel ikonu (▲)
        remainNumberText = CreateLabel(chaseContentObj.transform, "RemainScore", "86",
            new Vector2(0.71f, 0.44f), new Vector2(0.89f, 0.92f),
            8.5f, 14.5f, TextAlignmentOptions.Right, new Color(0.46f, 0.96f, 0.56f, 1f), true);

        GameObject triObj = CreateUIObject("UpTriangle", chaseContentObj.transform);
        SetAnchors(triObj, new Vector2(0.90f, 0.52f), new Vector2(0.97f, 0.84f));
        upTriangleImg = triObj.AddComponent<Image>();
        upTriangleImg.sprite = GetUpTriangleSprite();
        upTriangleImg.preserveAspect = true;
        upTriangleImg.color = new Color(0.46f, 0.96f, 0.56f, 1f);
        upTriangleImg.raycastTarget = false;

        // Alt Satır: İnce yeşil ilerleme barı
        GameObject trackObj = CreateUIObject("ProgressTrack", chaseContentObj.transform);
        SetAnchors(trackObj, new Vector2(0.25f, 0.14f), new Vector2(0.95f, 0.34f));
        Image trackImg = trackObj.AddComponent<Image>();
        trackImg.sprite = solidSprite;
        trackImg.color = new Color(0.05f, 0.15f, 0.22f, 0.82f);
        trackImg.raycastTarget = false;

        GameObject fillObj = CreateUIObject("ProgressFill", trackObj.transform);
        SetAnchors(fillObj, new Vector2(0.01f, 0.16f), new Vector2(0.99f, 0.84f));
        progressFillImg = fillObj.AddComponent<Image>();
        progressFillImg.sprite = solidSprite;
        progressFillImg.type = Image.Type.Filled;
        progressFillImg.fillMethod = Image.FillMethod.Horizontal;
        progressFillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
        progressFillImg.color = new Color(0.44f, 0.94f, 0.48f, 1f);
        progressFillImg.fillAmount = 0.2f;
        progressFillImg.raycastTarget = false;

        // Yaklaşınca (< 15 puan) beliren üst-sağ altın taç + parıltı yıldızları!
        goldCrownObj = CreateUIObject("GoldCrown", flagObj.transform);
        SetAnchors(goldCrownObj, new Vector2(0.80f, 0.78f), new Vector2(0.94f, 1.38f));
        Image crownImg = goldCrownObj.AddComponent<Image>();
        Sprite loadedCrown = Resources.Load<Sprite>("UI/duel_crown_pixel");
        crownImg.sprite = loadedCrown != null ? loadedCrown : GetSparkleSprite();
        crownImg.preserveAspect = true;
        crownImg.raycastTarget = false;
        goldCrownObj.SetActive(false);

        goldSparkleLeftObj = CreateUIObject("GoldSparkleL", flagObj.transform);
        SetAnchors(goldSparkleLeftObj, new Vector2(-0.04f, 0.62f), new Vector2(0.05f, 1.18f));
        Image spL = goldSparkleLeftObj.AddComponent<Image>();
        spL.sprite = GetSparkleSprite();
        spL.preserveAspect = true;
        spL.color = new Color(1f, 0.94f, 0.46f, 1f);
        spL.raycastTarget = false;
        goldSparkleLeftObj.SetActive(false);

        goldSparkleRightObj = CreateUIObject("GoldSparkleR", flagObj.transform);
        SetAnchors(goldSparkleRightObj, new Vector2(0.92f, -0.18f), new Vector2(1.01f, 0.34f));
        Image spR = goldSparkleRightObj.AddComponent<Image>();
        spR.sprite = GetSparkleSprite();
        spR.preserveAspect = true;
        spR.color = new Color(1f, 0.94f, 0.46f, 1f);
        spR.raycastTarget = false;
        goldSparkleRightObj.SetActive(false);

        // --- B) GEÇİLDİ (YEŞİL DİKDÖRTGEN KUTLAMA — Parlak 3D Bevel + Avatar + Parıltı Geçişi) ---
        passedContentObj = CreateUIObject("PassedContent", innerObj.transform);
        SetAnchors(passedContentObj, Vector2.zero, Vector2.one);

        // Maskeli ışık tarama (sheen sweep) katmanı — dikdörtgenin üstünden zarif parıltı kayar!
        GameObject sheenMaskObj = CreateUIObject("SheenMask", passedContentObj.transform);
        SetAnchors(sheenMaskObj, Vector2.zero, Vector2.one);
        Image sheenMaskImg = sheenMaskObj.AddComponent<Image>();
        sheenMaskImg.sprite = tabSprite;
        sheenMaskImg.type = Image.Type.Sliced;
        sheenMaskImg.raycastTarget = false;
        Mask sheenMask = sheenMaskObj.AddComponent<Mask>();
        sheenMask.showMaskGraphic = false;

        GameObject sheenObj = CreateUIObject("SheenBar", sheenMaskObj.transform);
        passedSheenRt = sheenObj.GetComponent<RectTransform>();
        passedSheenRt.anchorMin = new Vector2(-0.30f, 0f);
        passedSheenRt.anchorMax = new Vector2(-0.08f, 1f);
        passedSheenRt.offsetMin = Vector2.zero;
        passedSheenRt.offsetMax = Vector2.zero;
        Image sheenImg = sheenObj.AddComponent<Image>();
        sheenImg.sprite = GetSheenSprite();
        sheenImg.color = new Color(1f, 1f, 0.85f, 0.34f);
        sheenImg.raycastTarget = false;

        // Solda geçilen rakibin mini kare avatarı
        GameObject passAvSlot = CreateUIObject("PassAvatarSlot", passedContentObj.transform);
        SetAnchors(passAvSlot, new Vector2(0.03f, 0.14f), new Vector2(0.18f, 0.86f));
        GameObject passAvFrame = CreateUIObject("PassAvatarFrame", passAvSlot.transform);
        SetAnchors(passAvFrame, Vector2.zero, Vector2.one);
        AspectRatioFitter passAvArf = passAvFrame.AddComponent<AspectRatioFitter>();
        passAvArf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        passAvArf.aspectRatio = 1f;
        Image passAvFrameImg = passAvFrame.AddComponent<Image>();
        passAvFrameImg.sprite = sqSprite;
        passAvFrameImg.type = Image.Type.Sliced;
        passAvFrameImg.color = new Color(0.96f, 1.00f, 0.88f, 0.96f);
        passAvFrameImg.raycastTarget = false;

        GameObject passAvObj = CreateUIObject("PassAvatar", passAvFrame.transform);
        SetAnchors(passAvObj, new Vector2(0.09f, 0.08f), new Vector2(0.91f, 0.92f));
        passedAvatarImg = passAvObj.AddComponent<Image>();
        passedAvatarImg.preserveAspect = true;
        passedAvatarImg.raycastTarget = false;

        // Ortada zengin altın-beyaz gradyanlı kutlama metni
        passedMainText = CreateLabel(passedContentObj.transform, "PassedText", "",
            new Vector2(0.19f, 0.08f), new Vector2(0.84f, 0.92f),
            9.5f, 15.5f, TextAlignmentOptions.Center, Color.white, true);
        passedMainText.enableVertexGradient = true;
        passedMainText.colorGradient = GradVictoryGold;

        // Sağda parlak tik rozeti
        GameObject chkObj = CreateUIObject("PassedCheck", passedContentObj.transform);
        SetAnchors(chkObj, new Vector2(0.85f, 0.16f), new Vector2(0.96f, 0.84f));
        passedCheckImg = chkObj.AddComponent<Image>();
        passedCheckImg.sprite = GetCheckSprite();
        passedCheckImg.preserveAspect = true;
        passedCheckImg.raycastTarget = false;

        // Kutlama anında etrafa saçılan mini parıltılar
        Vector2[] burstDirs =
        {
            new Vector2(-0.9f, 0.8f), new Vector2(-0.3f, 1.0f), new Vector2(0.5f, 0.9f),
            new Vector2(-0.8f, -0.8f), new Vector2(0.1f, -0.9f), new Vector2(0.7f, -0.7f)
        };
        Color[] burstCols =
        {
            new Color(1f, 0.92f, 0.34f, 1f), new Color(0.52f, 1f, 0.62f, 1f), new Color(0.42f, 0.88f, 1f, 1f),
            new Color(1f, 0.56f, 0.72f, 1f), new Color(1f, 0.96f, 0.56f, 1f), new Color(0.62f, 1f, 0.48f, 1f)
        };
        for (int i = 0; i < burstDirs.Length; i++)
        {
            GameObject sp = CreateUIObject("BurstSparkle_" + i, flagObj.transform);
            RectTransform srt = sp.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.5f, 0.5f);
            srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.sizeDelta = new Vector2(18f, 18f);
            Image simg = sp.AddComponent<Image>();
            simg.sprite = GetSparkleSprite();
            simg.color = burstCols[i];
            simg.raycastTarget = false;
            sp.SetActive(false);
            celebrationSparkles.Add(srt);
            celebrationSparkleDirs.Add(burstDirs[i]);
        }

        passedContentObj.SetActive(false);
    }

    private void Update()
    {
        if (!isSampleSceneActive || hudRootObj == null || flagRt == null) return;

        bool shouldSuppress =
            MultiplayerManager.IsDuelActive ||
            Time.timeScale <= 0.01f ||
            (cachedGm != null && ((cachedGm.pausePanel != null && cachedGm.pausePanel.activeSelf) ||
                                  (cachedGm.gameOverPanel != null && cachedGm.gameOverPanel.activeSelf)));

        if (hudRootObj.activeSelf == shouldSuppress)
        {
            hudRootObj.SetActive(!shouldSuppress);
        }

        if (shouldSuppress) return;

        int currentScoreInt = Mathf.FloorToInt(GameManager.currentScore);

        // 1) Rakip geçildi mi kontrol et (Roketle birden fazla geçilse bile en yüksek sıradakini kutla!)
        if (rivals.Count > 0 && nextRivalIndex < rivals.Count)
        {
            bool passedAny = false;
            RivalTarget highestPassed = default;

            while (nextRivalIndex < rivals.Count && currentScoreInt > rivals[nextRivalIndex].Score)
            {
                highestPassed = rivals[nextRivalIndex];
                nextRivalIndex++;
                passedAny = true;
            }

            if (passedAny)
            {
                EnterPassedState(highestPassed);
            }
        }

        // 2) Mevcut durumu belirle & güncelle
        MarkerState desiredState = MarkerState.Hidden;
        float desiredAnchorXMin = CompactAnchorXMin;
        float desiredAlpha = 0f;

        if (currentState == MarkerState.Passed)
        {
            passedTimer -= Time.deltaTime;
            if (passedTimer <= 0f)
            {
                currentState = MarkerState.Hidden;
                lastShownScoreInt = -1;
                SetCelebrationSparklesActive(false);
            }
            else
            {
                desiredState = MarkerState.Passed;
                desiredAnchorXMin = PassedAnchorXMin;
                desiredAlpha = PassedAlpha;
                AnimateCelebrationSparkles(1f - Mathf.Clamp01(passedTimer / PassedBannerDuration));
            }
        }

        if (currentState != MarkerState.Passed && nextRivalIndex < rivals.Count)
        {
            RivalTarget target = rivals[nextRivalIndex];
            int remaining = Mathf.Max(1, target.Score - currentScoreInt);
            float approachDist = ComputeApproachDistance(target.Score);

            if (currentScoreInt >= MinScoreToRevealFirstRival && remaining <= approachDist)
            {
                bool isClose = remaining <= CloseGlowThreshold;
                desiredState = isClose ? MarkerState.CloseGlow : MarkerState.CompactChase;
                desiredAnchorXMin = isClose ? ExpandedAnchorXMin : CompactAnchorXMin;
                desiredAlpha = isClose ? CloseAlpha : CompactAlpha;

                if (currentState != desiredState || lastShownScoreInt != currentScoreInt)
                {
                    bool stateChanged = currentState != desiredState;
                    currentState = desiredState;
                    lastShownScoreInt = currentScoreInt;
                    ApplyChaseVisuals(target, remaining, isClose, stateChanged);
                }

                if (progressFillImg != null)
                {
                    float prog = 1f - Mathf.Clamp01(remaining / Mathf.Max(1f, approachDist));
                    progressFillImg.fillAmount = Mathf.Lerp(progressFillImg.fillAmount, Mathf.Clamp(prog, 0.08f, 0.98f), Time.deltaTime * 11f);
                }
            }
            else
            {
                currentState = MarkerState.Hidden;
            }
        }

        // 3) Genişlik + Kayma + Opaklık animasyonları
        bool visible = desiredState != MarkerState.Hidden;

        currentAnchorXMin = Mathf.Lerp(currentAnchorXMin, desiredAnchorXMin, Time.deltaTime * 11f);
        flagRt.anchorMin = new Vector2(currentAnchorXMin, FlagAnchorYMin);
        flagRt.anchorMax = new Vector2(1.000f, FlagAnchorYMax);

        float targetSlideX = visible ? 0f : SlideHiddenOffsetX;
        currentSlideX = Mathf.Lerp(currentSlideX, targetSlideX, Time.deltaTime * (visible ? 12f : 9f));
        if (Mathf.Abs(currentSlideX - targetSlideX) < 0.5f) currentSlideX = targetSlideX;
        flagRt.offsetMin = new Vector2(currentSlideX, 0f);
        flagRt.offsetMax = new Vector2(currentSlideX, 0f);

        if (flagCanvasGroup != null)
        {
            flagCanvasGroup.alpha = Mathf.Lerp(flagCanvasGroup.alpha, desiredAlpha, Time.deltaTime * 11f);
        }

        // Altın parıltı yıldızlarının nabzı (< 15 puan)
        if (desiredState == MarkerState.CloseGlow)
        {
            float spScale = 0.85f + Mathf.Sin(Time.time * 10f) * 0.25f;
            if (goldSparkleLeftObj != null) goldSparkleLeftObj.transform.localScale = Vector3.one * spScale;
            if (goldSparkleRightObj != null) goldSparkleRightObj.transform.localScale = Vector3.one * (1.7f - spScale);
        }

        // Pop-in / hafif nabız
        if (cardPopTimer > 0f)
        {
            cardPopTimer -= Time.unscaledDeltaTime;
            float t = 1f - Mathf.Clamp01(cardPopTimer / 0.26f);
            float s = 1f + Mathf.Sin(t * Mathf.PI) * 0.08f;
            flagRt.localScale = new Vector3(s, s, 1f);
        }
        else if (flagRt.localScale != Vector3.one)
        {
            flagRt.localScale = Vector3.one;
        }
    }

    private static float ComputeApproachDistance(int targetScore)
    {
        return MaxApproachDistance;
    }

    private void ApplyChaseVisuals(RivalTarget target, int remaining, bool isClose, bool stateChanged)
    {
        if (chaseContentObj != null && !chaseContentObj.activeSelf) chaseContentObj.SetActive(true);
        if (passedContentObj != null && passedContentObj.activeSelf) passedContentObj.SetActive(false);

        if (flagOuterBorderImg != null) flagOuterBorderImg.color = isClose ? CloseBorderCol : CompactBorderCol;
        if (flagInnerFillImg != null) flagInnerFillImg.color = isClose ? CloseFillCol : CompactFillCol;

        if (avatarImg != null) avatarImg.sprite = GetCharacterSprite(target.CharacterId);

        if (goldCrownObj != null) goldCrownObj.SetActive(isClose);
        if (goldSparkleLeftObj != null) goldSparkleLeftObj.SetActive(isClose);
        if (goldSparkleRightObj != null) goldSparkleRightObj.SetActive(isClose);

        // Son 15 puanda sarı bar üzerinde yüksek kontrastlı beyaz + açık altın yazı; 60-16 arası mavi barda altın sıra + neon yeşil puan!
        if (rankAndNameText != null)
        {
            rankAndNameText.text = isClose
                ? $"#{target.Rank} {target.Username}"
                : $"<color=#FFE45C>#{target.Rank}</color>";
            rankAndNameText.color = Color.white;
            rankAndNameText.enableVertexGradient = true;
            rankAndNameText.colorGradient = isClose ? GradVictoryGold : GradGoldGlow;
        }

        Color triColor = isClose
            ? new Color(1.00f, 0.98f, 0.82f, 1f)
            : new Color(0.48f, 0.98f, 0.56f, 1f);

        if (remainNumberText != null)
        {
            remainNumberText.text = remaining.ToString();
            remainNumberText.color = Color.white;
            remainNumberText.enableVertexGradient = true;
            remainNumberText.colorGradient = isClose ? GradSnowCyan : GradNeonMint;
        }

        if (upTriangleImg != null) upTriangleImg.color = triColor;

        if (progressFillImg != null)
        {
            progressFillImg.color = isClose
                ? new Color(1.00f, 0.96f, 0.72f, 1f)
                : new Color(0.44f, 0.94f, 0.48f, 1f);
        }

        if (stateChanged && isClose)
        {
            cardPopTimer = 0.22f;
        }
    }

    private void EnterPassedState(RivalTarget passed)
    {
        lastPassedRival = passed;
        currentState = MarkerState.Passed;
        passedTimer = PassedBannerDuration;
        cardPopTimer = 0.26f;

        bool beatLeader = passed.Rank <= 1;

        if (chaseContentObj != null) chaseContentObj.SetActive(false);
        if (passedContentObj != null) passedContentObj.SetActive(true);
        if (goldCrownObj != null) goldCrownObj.SetActive(beatLeader);
        if (goldSparkleLeftObj != null) goldSparkleLeftObj.SetActive(false);
        if (goldSparkleRightObj != null) goldSparkleRightObj.SetActive(false);

        if (flagOuterBorderImg != null) flagOuterBorderImg.color = beatLeader ? LeaderBorderCol : PassedBorderCol;
        if (flagInnerFillImg != null) flagInnerFillImg.color = beatLeader ? LeaderFillCol : PassedFillCol;
        if (passedAvatarImg != null) passedAvatarImg.sprite = GetCharacterSprite(passed.CharacterId);

        RefreshPassedTexts(passed);
        SetCelebrationSparklesActive(true);

        if (beatLeader) GameAudioManager.PlayWinJingle();
        else GameAudioManager.PlayStageTransition();
    }

    private void RefreshPassedTexts(RivalTarget passed)
    {
        if (passedMainText == null) return;
        bool beatLeader = passed.Rank <= 1;
        passedMainText.color = Color.white;
        passedMainText.enableVertexGradient = true;
        passedMainText.colorGradient = beatLeader ? GradGoldGlow : GradVictoryGold;
        passedMainText.text = beatLeader
            ? GameLocalization.T($"<color=#FFE966>GEÇTİN!</color> #1 {passed.Username}", $"<color=#FFE966>PASSED!</color> #1 {passed.Username}")
            : GameLocalization.T($"<color=#FFE966>GEÇTİN!</color> #{passed.Rank} {passed.Username}", $"<color=#FFE966>PASSED!</color> #{passed.Rank} {passed.Username}");
    }

    private void SetCelebrationSparklesActive(bool active)
    {
        for (int i = 0; i < celebrationSparkles.Count; i++)
        {
            if (celebrationSparkles[i] != null)
            {
                celebrationSparkles[i].gameObject.SetActive(active);
                celebrationSparkles[i].anchoredPosition = Vector2.zero;
            }
        }
    }

    private void AnimateCelebrationSparkles(float normTime)
    {
        // Dikdörtgen barın üstünden geçen çapraz ışık parıltısı (sheen sweep)
        if (passedSheenRt != null)
        {
            float sweepX = Mathf.Lerp(-0.32f, 1.25f, Mathf.Clamp01(normTime * 1.45f));
            passedSheenRt.anchorMin = new Vector2(sweepX, 0f);
            passedSheenRt.anchorMax = new Vector2(sweepX + 0.22f, 1f);
        }

        float spread = Mathf.Sin(Mathf.Clamp01(normTime * 1.4f) * Mathf.PI * 0.5f) * 58f;
        float alpha = Mathf.Clamp01(1f - normTime * 1.15f);
        for (int i = 0; i < celebrationSparkles.Count; i++)
        {
            RectTransform rt = celebrationSparkles[i];
            if (rt == null || !rt.gameObject.activeSelf) continue;
            rt.anchoredPosition = celebrationSparkleDirs[i] * spread;
            rt.localScale = Vector3.one * (0.65f + alpha * 0.65f);
            Image img = rt.GetComponent<Image>();
            if (img != null)
            {
                Color c = img.color;
                c.a = alpha;
                img.color = c;
            }
        }
    }

    // =========================================================================
    // PİKSEL-ART SPRITE ÜRETİCİLERİ (Sağ Kenara Düz Bayrak, Kare Çerçeve, ▲, Çizgi)
    // =========================================================================
    private static Sprite GetRightFlushTabSprite()
    {
        if (cachedRightFlushTabSprite != null) return cachedRightFlushTabSprite;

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
                // Sadece SOL üst ve SOL alt köşeleri piksel yuvarlat; SAĞ kenar ekran çerçevesine tam düz!
                bool leftCornerCut =
                    (x == 0 && (y <= 2 || y >= s - 3)) ||
                    (x == 1 && (y == 0 || y == s - 1)) ||
                    (x == 2 && (y == 0 || y == s - 1));
                px[y * s + x] = leftCornerCut ? clear : white;
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        cachedRightFlushTabSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(6, 5, 2, 5));
        return cachedRightFlushTabSprite;
    }

    /// <summary>
    /// Üstte parlak 16-bit şerit, ortada yumuşak dikey geçiş ve altta derin gölge taşıyan
    /// sağ kenara düz piksel dikdörtgen gövde sprite'ı (renk çarpımı ile her temaya şık derinlik verir).
    /// </summary>
    private static Sprite GetBeveledBodySprite()
    {
        if (cachedBeveledBodySprite != null) return cachedBeveledBodySprite;

        const int w = 24;
        const int h = 24;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        Color32[] px = new Color32[w * h];
        Color32 clear = new Color32(0, 0, 0, 0);

        for (int y = 0; y < h; y++)
        {
            float ny = y / (float)(h - 1);
            byte shade;
            if (y == h - 1 || y == h - 2) shade = 255;       // Üst parlak kenar şeridi
            else if (y == h - 3) shade = 242;                // Üst yumuşak parlama
            else if (y <= 1) shade = 158;                    // Alt derin gölge
            else if (y == 2) shade = 186;                    // Alt geçiş
            else shade = (byte)Mathf.RoundToInt(Mathf.Lerp(196f, 246f, ny));

            Color32 rowCol = new Color32(shade, shade, shade, 255);
            for (int x = 0; x < w; x++)
            {
                bool leftCornerCut =
                    (x == 0 && (y <= 1 || y >= h - 2)) ||
                    (x == 1 && (y == 0 || y == h - 1));
                if (leftCornerCut)
                {
                    px[y * w + x] = clear;
                }
                else if (x == 0 && y >= 2 && y <= h - 3)
                {
                    px[y * w + x] = new Color32(252, 252, 252, 255); // Sol kenar ince ışık
                }
                else
                {
                    px[y * w + x] = rowCol;
                }
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        cachedBeveledBodySprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(6, 5, 2, 5));
        return cachedBeveledBodySprite;
    }

    private static Sprite GetSheenSprite()
    {
        if (cachedSheenSprite != null) return cachedSheenSprite;

        const int w = 24;
        const int h = 24;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color32[] px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float diag = (x + y * 0.45f) - 14f;
                bool inBand = Mathf.Abs(diag) < 5.5f;
                byte a = inBand ? (byte)(Mathf.Abs(diag) < 2.2f ? 220 : 120) : (byte)0;
                px[y * w + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        cachedSheenSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return cachedSheenSprite;
    }

    private static Sprite GetSquareFrameSprite()
    {
        if (cachedSquareFrameSprite != null) return cachedSquareFrameSprite;

        const int s = 18;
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
                bool cut = (x == 0 || x == s - 1) && (y == 0 || y == s - 1);
                px[y * s + x] = cut ? clear : white;
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        cachedSquareFrameSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(3, 3, 3, 3));
        return cachedSquareFrameSprite;
    }

    private static Sprite GetSolidSprite()
    {
        if (cachedSolidSprite != null) return cachedSolidSprite;
        Texture2D tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color32[] px = new Color32[16];
        for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
        tex.SetPixels32(px);
        tex.Apply();
        cachedSolidSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 100f);
        return cachedSolidSprite;
    }

    private static Sprite GetUpTriangleSprite()
    {
        if (cachedUpTriangleSprite != null) return cachedUpTriangleSprite;

        string[] rows =
        {
            ".....##.....",
            "....####....",
            "...######...",
            "..########..",
            ".##########.",
            "############",
            "............"
        };
        int h = rows.Length;
        int w = rows[0].Length;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color32[] px = new Color32[w * h];
        Color32 white = new Color32(255, 255, 255, 255);
        Color32 clear = new Color32(0, 0, 0, 0);
        for (int r = 0; r < h; r++)
        {
            int y = h - 1 - r;
            for (int x = 0; x < w; x++)
            {
                px[y * w + x] = rows[r][x] == '#' ? white : clear;
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        cachedUpTriangleSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
        return cachedUpTriangleSprite;
    }

    private static Sprite GetSparkleSprite()
    {
        if (cachedSparkleSprite != null) return cachedSparkleSprite;

        string[] rows =
        {
            "....#....",
            "....#....",
            "...###...",
            "..#####..",
            "#########",
            "..#####..",
            "...###...",
            "....#....",
            "....#...."
        };
        int h = rows.Length;
        int w = rows[0].Length;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        Color32[] px = new Color32[w * h];
        Color32 white = new Color32(255, 255, 255, 255);
        Color32 clear = new Color32(0, 0, 0, 0);
        for (int r = 0; r < h; r++)
        {
            int y = h - 1 - r;
            for (int x = 0; x < w; x++)
            {
                px[y * w + x] = rows[r][x] == '#' ? white : clear;
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        cachedSparkleSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 16f);
        return cachedSparkleSprite;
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

    // =========================================================================
    // YARDIMCI METODLAR
    // =========================================================================
    private Sprite GetCharacterSprite(string charId)
    {
        if (shopConfig == null) shopConfig = CharacterShopConfig.Load();
        if (shopConfig == null) return null;

        CharacterShopConfig.CharacterVisualEntry entry = shopConfig.GetVisualEntry(charId);
        if (entry != null && entry.idleFrames != null && entry.idleFrames.Length > 0)
        {
            return entry.idleFrames[0];
        }
        return null;
    }

    private static Canvas FindPrimaryCanvas()
    {
        Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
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
        string[] probeNames = { "ScoreText", "FinalScoreText", "RestartButton" };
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

        if (resolved == null)
        {
            TextMeshProUGUI[] texts = Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null && texts[i].font != null)
                {
                    resolved = texts[i].font;
                    break;
                }
            }
        }

        if (resolved == null && shopConfig != null && shopConfig.uiFont != null) resolved = shopConfig.uiFont;
        if (resolved == null) resolved = TMP_Settings.defaultFontAsset;

        // ScoreText'in pembe dış çizgisini devralmak yerine kendi net koyu lacivert SDF dış çizgili materyalimizi üret!
        if (resolved != null && resolved.material != null)
        {
            if (crispTextMaterial != null) Destroy(crispTextMaterial);
            crispTextMaterial = new Material(resolved.material);
            crispTextMaterial.name = "RivalMarkerCrispTextMat";
            crispTextMaterial.EnableKeyword("OUTLINE_ON");
            crispTextMaterial.EnableKeyword("UNDERLAY_ON");
            if (crispTextMaterial.HasProperty(ShaderUtilities.ID_OutlineWidth))
                crispTextMaterial.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.24f);
            if (crispTextMaterial.HasProperty(ShaderUtilities.ID_OutlineColor))
                crispTextMaterial.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(8, 20, 38, 255));
            if (crispTextMaterial.HasProperty(ShaderUtilities.ID_FaceDilate))
                crispTextMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, 0.08f);
            if (crispTextMaterial.HasProperty(ShaderUtilities.ID_UnderlayColor))
                crispTextMaterial.SetColor(ShaderUtilities.ID_UnderlayColor, new Color32(4, 10, 22, 220));
            if (crispTextMaterial.HasProperty(ShaderUtilities.ID_UnderlayOffsetX))
                crispTextMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.35f);
            if (crispTextMaterial.HasProperty(ShaderUtilities.ID_UnderlayOffsetY))
                crispTextMaterial.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.55f);
            if (crispTextMaterial.HasProperty(ShaderUtilities.ID_UnderlayDilate))
                crispTextMaterial.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.20f);
            if (crispTextMaterial.HasProperty(ShaderUtilities.ID_UnderlaySoftness))
                crispTextMaterial.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.08f);
        }

        return resolved;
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
        bool addOutline)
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
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.raycastTarget = false;

        if (arcadeFont != null)
        {
            tmp.font = arcadeFont;
            if (addOutline && crispTextMaterial != null)
            {
                tmp.fontSharedMaterial = crispTextMaterial;
            }
        }

        return tmp;
    }
}
