using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class GameManager : MonoBehaviour
{
    public static float globalPlatformSpeed = 1.7f;
    public static float currentScore = 0f;
    public static bool IsEasyMode = false;

    [Header("Mobil Performans ve Optimizasyon")]
    [Tooltip("Mobil cihazlarda sabit FPS hedefi (90 FPS akıcıdır)")]
    public int targetFPS = 90;
    [Tooltip("Hasar alındığında telefonun hafifçe titremesi (Haptic Feedback)")]
    public bool enableVibration = true;

    [Header("Hız Ayarları (Kontrollü ve Dengeli)")]
    public float baslangicHizi = 1.7f;
    public float maksimumHiz = 2.4f;
    [Tooltip("Maksimum hıza ve zorluğa ulaşılacak hedef skor puanı (1000 ve sonrasında 2.4 hızında kalır)")]
    public float maxHizSkoru = 1000f;

    [Header("UI Objeleri")]
    public TextMeshProUGUI scoreText;
    public TextMeshProUGUI healthText;
    public GameObject gameOverPanel;
    public GameObject mobileControlsPanel;
    public TextMeshProUGUI finalScoreText;
    public TextMeshProUGUI highScoreText;

    [Header("Duraklatma (Pause) Menüsü")]
    public GameObject pausePanel;
    public GameObject pauseButton;
    public GameObject ayarlarSubPanel;
    public Slider sesSlider;
    public TextMeshProUGUI kontrolButonText;
    private KawaiiControlSelectorUI kawaiiControlSelector;
    private Image pauseCardBgImage;
    private Sprite pauseCardTrSprite;
    private static Sprite cachedPauseCardEnSprite;
    private Image gameOverRestartBtnImage;
    private Sprite gameOverRestartBtnTrSprite;
    private static Sprite cachedGameOverRestartEnSprite;
    private Image gameOverMenuBtnImage;
    private Sprite gameOverMenuBtnTrSprite;
    private static Sprite cachedGameOverMenuEnSprite;

    [Header("Ses Efektleri")]
    [Tooltip("Can alındığında çalan ses efekti")]
    public AudioClip canKazanmaSesi;
    private AudioSource audioSource;

    [Header("Oyun Ayarları")]
    public int health = 3;
    public Transform respawnPoint;
    public GameObject player;

    [Header("Güvenli Platform Ayarları")]
    public GameObject guvenliPlatformPrefab;
    public float platformMesafeAyari = 0.5f;

    private float score;
    private bool isGameActive = true;
    private bool isPaused = false;

    [Header("Coin Sistemi")]
    public TextMeshProUGUI coinText;
    public TextMeshProUGUI tusYeriButonText;
    public static GameManager Instance { get; private set; }

    private AudioSource coinAudioSource;
    private Coroutine coinPunchCoroutine;

    [Header("Devam Et (Revive) Ayarları")]
    [Tooltip("Ölünce aynı yerden 1 canla devam etme ücreti (Coin)")]
    public int continueCost = 50;

    private Button continueButton;
    private Image continueButtonImage;
    private TextMeshProUGUI continueButtonText;
    private Sprite continueButtonSprite;
    private static Sprite cachedContinueTrSprite;
    private static Sprite cachedContinueEnSprite;
    private readonly System.Collections.Generic.List<GameObject> hiddenMobileButtons = new System.Collections.Generic.List<GameObject>();

    [Header("Güçlendirmeler (Kalkan, Roket & Kuş Ayağı)")]
    [Tooltip("Koruyucu kalkanın aktif kalma süresi (saniye)")]
    public float shieldDuration = 12f;
    [Tooltip("Kuş ayağı (2 platform zıplama + içinden geçme) süresi (saniye)")]
    public float superFeetDuration = 12f;
    [Tooltip("Kuş ayağı aktifken zıplama kuvvet çarpanı (1.82 -> 2 tam platformu dengeli şekilde aşar)")]
    public float superFeetJumpMultiplier = 1.82f;
    public float rocketBoostDuration = 3.2f;
    public float rocketSpeedMultiplier = 3.1f;
    public float rocketTargetY = 1.15f;

    private bool hasShield = false;
    private float shieldTimer = 0f;
    private bool hasSuperFeet = false;
    private float superFeetTimer = 0f;
    private bool isRocketBoosting = false;
    private float rocketTimer = 0f;
    private float postRocketGraceTimer = 0f;
    private GameObject shieldVisualObj;
    private SpriteRenderer shieldVisualRenderer;
    private GameObject superFeetVisualObj;
    private SpriteRenderer superFeetVisualRenderer;
    private GameObject rocketFlameObj;
    private SpriteRenderer rocketFlameRenderer;

    public bool HasShield => hasShield;
    public bool IsSuperFeetActive => hasSuperFeet;
    public bool IsRocketBoosting => isRocketBoosting;
    public bool IsPostRocketGraceActive => postRocketGraceTimer > 0f;

    void Awake()
    {
        Instance = this;
        // Yeni sahne yüklenirken eski maçın (örn. Uzay evresindeki) static skoru PlatformSpawner.Start()'a sızmasın!
        currentScore = 0f;
        globalPlatformSpeed = baslangicHizi;
        QualitySettings.vSyncCount = 0; // vSync kapatılarak targetFrameRate'in mobilde devreye girmesi sağlanır
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnEnable()
    {
        GameLocalization.OnLanguageChanged += RefreshLocalizedHud;
    }

    private void OnDisable()
    {
        GameLocalization.OnLanguageChanged -= RefreshLocalizedHud;
    }

    private void RefreshLocalizedHud()
    {
        if (scoreText != null) scoreText.text = GameLocalization.T("SKOR: ", "SCORE: ") + (int)score;
        UpdateHealthUI();
        UpdateCoinUI();
        GuncelleKontrolText(KawaiiControlSelectorUI.GetNormalizedControlMode());
        GuncelleTusYeriText(PlayerPrefs.GetInt("ButtonLayout", 0));
        RefreshContinueButtonUI();
        RefreshPauseCardLanguage();
        RefreshGameOverButtonsLanguage();
    }

    private void RefreshGameOverButtonsLanguage()
    {
        if (gameOverPanel == null) return;

        if (gameOverRestartBtnImage == null)
        {
            Transform tr = gameOverPanel.transform.Find("RestartButton");
            if (tr != null) gameOverRestartBtnImage = tr.GetComponent<Image>();
            if (gameOverRestartBtnImage == null)
            {
                foreach (Image img in gameOverPanel.GetComponentsInChildren<Image>(true))
                {
                    if (img != null && img.sprite != null && img.sprite.name == "gameover_btn_restart")
                    {
                        gameOverRestartBtnImage = img;
                        break;
                    }
                }
            }
            if (gameOverRestartBtnImage != null) gameOverRestartBtnTrSprite = gameOverRestartBtnImage.sprite;
        }

        if (gameOverMenuBtnImage == null)
        {
            Transform tr = gameOverPanel.transform.Find("MenuButton");
            if (tr != null) gameOverMenuBtnImage = tr.GetComponent<Image>();
            if (gameOverMenuBtnImage == null)
            {
                foreach (Image img in gameOverPanel.GetComponentsInChildren<Image>(true))
                {
                    if (img != null && img.sprite != null && img.sprite.name == "gameover_btn_menu")
                    {
                        gameOverMenuBtnImage = img;
                        break;
                    }
                }
            }
            if (gameOverMenuBtnImage != null) gameOverMenuBtnTrSprite = gameOverMenuBtnImage.sprite;
        }

        if (cachedGameOverRestartEnSprite == null)
        {
            cachedGameOverRestartEnSprite = Resources.Load<Sprite>("UI/gameover_btn_restart_en");
        }
        if (cachedGameOverMenuEnSprite == null)
        {
            cachedGameOverMenuEnSprite = Resources.Load<Sprite>("UI/gameover_btn_menu_en");
        }

        if (gameOverRestartBtnImage != null)
        {
            Sprite targetRestart = (GameLocalization.IsEnglish && cachedGameOverRestartEnSprite != null)
                ? cachedGameOverRestartEnSprite
                : gameOverRestartBtnTrSprite;
            if (targetRestart != null) gameOverRestartBtnImage.sprite = targetRestart;
        }

        if (gameOverMenuBtnImage != null)
        {
            Sprite targetMenu = (GameLocalization.IsEnglish && cachedGameOverMenuEnSprite != null)
                ? cachedGameOverMenuEnSprite
                : gameOverMenuBtnTrSprite;
            if (targetMenu != null) gameOverMenuBtnImage.sprite = targetMenu;
        }
    }

    private void RefreshPauseCardLanguage()
    {
        if (pauseCardBgImage == null && pausePanel != null)
        {
            Transform cardTr = pausePanel.transform.Find("PauseCard");
            if (cardTr != null)
            {
                pauseCardBgImage = cardTr.GetComponent<Image>();
                if (pauseCardBgImage != null) pauseCardTrSprite = pauseCardBgImage.sprite;
            }
        }

        if (pauseCardBgImage == null) return;

        if (cachedPauseCardEnSprite == null)
        {
            cachedPauseCardEnSprite = Resources.Load<Sprite>("UI/pause_card_bg_en");
        }

        Sprite target = (GameLocalization.IsEnglish && cachedPauseCardEnSprite != null)
            ? cachedPauseCardEnSprite
            : pauseCardTrSprite;
        if (target != null)
        {
            pauseCardBgImage.sprite = target;
        }
    }

    void Start()
    {
        Application.targetFrameRate = targetFPS;
        Screen.sleepTimeout = SleepTimeout.NeverSleep; // Oyun esnasında telefon ekranının kararmasını engeller

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();

        coinAudioSource = gameObject.AddComponent<AudioSource>();
        coinAudioSource.playOnAwake = false;

        globalPlatformSpeed = baslangicHizi;
        score = 0;
        currentScore = 0;
        isGameActive = true;
        isPaused = false;
        UpdateHealthUI();
        UpdateCoinUI();
        Time.timeScale = 1;

        SpawnPlayerOnFirstPlatform();

        // Uzay evresi düşen meteor engel spawner'ını otomatik başlat
        if (Object.FindAnyObjectByType<SpaceMeteorSpawner>() == null)
        {
            gameObject.AddComponent<SpaceMeteorSpawner>();
        }

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (ayarlarSubPanel != null)
        {
            kawaiiControlSelector = KawaiiControlSelectorUI.Attach(ayarlarSubPanel, SetControlMode);
            ayarlarSubPanel.SetActive(false);
        }
        if (pauseButton != null) pauseButton.SetActive(true);
        if (mobileControlsPanel != null) mobileControlsPanel.SetActive(true);

        // Ses ayarını başlat
        float kayitliSes = PlayerPrefs.GetFloat("OyunSesi", 1f);
        AudioListener.volume = kayitliSes;
        if (sesSlider != null) sesSlider.value = kayitliSes;

        GuncelleKontrolText(KawaiiControlSelectorUI.GetNormalizedControlMode());
        GuncelleTusYeriText(PlayerPrefs.GetInt("ButtonLayout", 0));
    }

    void Update()
    {
        if (!isGameActive && Input.GetKeyDown(KeyCode.R)) RestartGame();

        // Android geri tuşu veya Escape ile oyunu duraklat / devam ettir
        if (isGameActive && Input.GetKeyDown(KeyCode.Escape))
        {
            if (isPaused) ResumeGame();
            else PauseGame();
        }

        if (isGameActive && !isPaused && !MultiplayerManager.IsOpponentPaused)
        {
            if (postRocketGraceTimer > 0f)
            {
                postRocketGraceTimer -= Time.deltaTime;
            }

            // 1000 puana kadar temel platform hızını pürüzsüzce maksimumHiz'a artır
            float hizOrani = Mathf.Clamp01(score / maxHizSkoru);
            float baseSpeed = Mathf.Lerp(baslangicHizi, maksimumHiz, hizOrani);

            if (isRocketBoosting)
            {
                rocketTimer -= Time.deltaTime;
                float mult = MultiplayerManager.IsDuelActive
                    ? MultiplayerManager.DuelRocketSpeedMultiplier
                    : rocketSpeedMultiplier;
                float scoreRate = MultiplayerManager.IsDuelActive ? 16f : 42f;
                score += Time.deltaTime * scoreRate;
                globalPlatformSpeed = baseSpeed * mult;
                UpdateRocketVisuals();

                if (rocketTimer <= 0f)
                {
                    EndRocketBoost(baseSpeed);
                }
            }
            else if (MultiplayerManager.IsOpponentRocketSabotageActive)
            {
                // Rakip roket aldı! Bizim için oyun 1.38x hızlanır (ulaşılabilir ama heyecanlı sabotaj)
                score += Time.deltaTime * 16f;
                globalPlatformSpeed = baseSpeed * MultiplayerManager.DuelRocketSpeedMultiplier;
            }
            else
            {
                if (!MultiplayerManager.IsSpectating)
                {
                    score += Time.deltaTime * 10f;
                }
                globalPlatformSpeed = baseSpeed;
            }

            currentScore = score;
            DailyQuestManager.ReportMax(DailyQuestType.ReachScore, (int)score);
            if (scoreText != null) scoreText.text = GameLocalization.T("SKOR: ", "SCORE: ") + (int)score;

            if (hasShield)
            {
                shieldTimer -= Time.deltaTime;
                if (shieldTimer <= 0f)
                {
                    hasShield = false;
                    shieldTimer = 0f;
                }
            }
            UpdateShieldVisuals();

            if (hasSuperFeet)
            {
                superFeetTimer -= Time.deltaTime;
                if (superFeetTimer <= 0f)
                {
                    hasSuperFeet = false;
                    superFeetTimer = 0f;
                }
            }
            UpdateSuperFeetVisuals();
        }
    }

    #region Pause Menü Fonksiyonları
    public void PauseGame()
    {
        if (!isGameActive) return;

        isPaused = true;
        Time.timeScale = 0f;

        if (pausePanel != null) pausePanel.SetActive(true);
        RefreshPauseCardLanguage();
        if (pauseButton != null) pauseButton.SetActive(false);
        if (ayarlarSubPanel != null) ayarlarSubPanel.SetActive(false);
        GameAudioManager.SetSettingsMusicActive(false);

        // Ses ve kontrol metinlerini hazırla
        float kayitliSes = PlayerPrefs.GetFloat("OyunSesi", 1f);
        if (sesSlider != null) sesSlider.value = kayitliSes;
        int kayitliMod = KawaiiControlSelectorUI.GetNormalizedControlMode();
        GuncelleKontrolText(kayitliMod);
        GuncelleTusYeriText(PlayerPrefs.GetInt("ButtonLayout", 0));
        if (ayarlarSubPanel != null && kawaiiControlSelector == null)
        {
            kawaiiControlSelector = KawaiiControlSelectorUI.Attach(ayarlarSubPanel, SetControlMode);
        }

        if (MultiplayerManager.IsDuelActive && MultiplayerManager.Instance != null)
        {
            MultiplayerManager.Instance.NotifyLocalPauseChanged(true);
        }
    }

    public void ResumeGame()
    {
        isPaused = false;
        Time.timeScale = MultiplayerManager.IsOpponentPaused ? 0f : 1f;

        if (pausePanel != null) pausePanel.SetActive(false);
        if (ayarlarSubPanel != null) ayarlarSubPanel.SetActive(false);
        GameAudioManager.SetSettingsMusicActive(false);
        if (pauseButton != null && !MultiplayerManager.IsSpectating) pauseButton.SetActive(true);

        // Kontrol moduna göre butonları tazele
        PlayerController pc = Object.FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            pc.controlMode = KawaiiControlSelectorUI.GetNormalizedControlMode();
            pc.SetMobileMoveInput(0f);
            pc.ApplyControlModeUI();
        }

        if (MultiplayerManager.IsDuelActive && MultiplayerManager.Instance != null)
        {
            MultiplayerManager.Instance.NotifyLocalPauseChanged(false);
        }
    }

    public void OpenSettingsSubPanel()
    {
        if (ayarlarSubPanel != null)
        {
            if (kawaiiControlSelector == null)
            {
                kawaiiControlSelector = KawaiiControlSelectorUI.Attach(ayarlarSubPanel, SetControlMode);
            }
            ayarlarSubPanel.SetActive(true);
            kawaiiControlSelector.RefreshVisuals(KawaiiControlSelectorUI.GetNormalizedControlMode());
            GameAudioManager.SetSettingsMusicActive(true);
        }
    }

    public void CloseSettingsSubPanel()
    {
        if (ayarlarSubPanel != null) ayarlarSubPanel.SetActive(false);
        GameAudioManager.SetSettingsMusicActive(false);
    }

    public void SetVolume(float volume)
    {
        AudioListener.volume = volume;
        PlayerPrefs.SetFloat("OyunSesi", volume);
        PlayerPrefs.Save();
    }


    private void GuncelleKontrolText(int mode)
    {
        if (kontrolButonText != null)
        {
            kontrolButonText.text = (mode == KawaiiControlSelectorUI.ModeJoystick)
                ? GameLocalization.T("JOYSTİCK", "JOYSTICK")
                : GameLocalization.T("YÖN TUŞLARI", "BUTTONS");
        }
    }

    private void GuncelleTusYeriText(int layout)
    {
        if (tusYeriButonText != null)
        {
            tusYeriButonText.text = (layout == 1)
                ? GameLocalization.T("YON TUSLARI: SAG", "BUTTONS: RIGHT")
                : GameLocalization.T("YON TUSLARI: SOL", "BUTTONS: LEFT");
        }
    }

    public void TusYeriniDegistir()
    {
        int current = PlayerPrefs.GetInt("ButtonLayout", 0);
        int next = (current == 0) ? 1 : 0;
        PlayerPrefs.SetInt("ButtonLayout", next);
        PlayerPrefs.Save();

        GuncelleTusYeriText(next);

        PlayerController pc = Object.FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            pc.ApplyControlModeUI();
        }
    }
    #endregion

    /// <summary>
    /// Can pickup'ı toplandığında veya ödül kazanıldığında can ekler ve ses efektini çalar.
    /// </summary>
    public void AddHealth(int amount = 1)
    {
        health += amount;
        UpdateHealthUI();

        if (canKazanmaSesi != null)
        {
            if (audioSource == null) audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.PlayOneShot(canKazanmaSesi);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        if (enableVibration) Handheld.Vibrate();
#endif
    }

    public void ActivateShield()
    {
        hasShield = true;
        shieldTimer = shieldDuration;
        GameAudioManager.PlayShieldPickup();

        EnsureShieldVisual();
        if (shieldVisualObj != null) shieldVisualObj.SetActive(true);
    }

    public void ActivateSuperFeet()
    {
        hasSuperFeet = true;
        superFeetTimer = superFeetDuration;
        GameAudioManager.PlaySuperFeetPickup();

        EnsureSuperFeetVisual();
        if (superFeetVisualObj != null) superFeetVisualObj.SetActive(true);
    }

    private void EnsureSuperFeetVisual()
    {
        if (superFeetVisualObj != null || player == null) return;

        superFeetVisualObj = new GameObject("SuperPigeonFeetVisual");
        superFeetVisualObj.transform.SetParent(player.transform, false);
        superFeetVisualObj.transform.localPosition = new Vector3(0f, -0.155f, 0f);

        Vector3 pScale = player.transform.localScale;
        float absX = Mathf.Max(0.01f, Mathf.Abs(pScale.x));
        float absY = Mathf.Max(0.01f, Mathf.Abs(pScale.y));
        const float targetWorldWidth = 0.62f;
        superFeetVisualObj.transform.localScale = new Vector3(
            targetWorldWidth / absX,
            targetWorldWidth / absY,
            1f);

        superFeetVisualRenderer = superFeetVisualObj.AddComponent<SpriteRenderer>();
        superFeetVisualRenderer.sprite = PowerUpPickup.GetSuperFeetSprite();
        SpriteRenderer playerSr = player.GetComponent<SpriteRenderer>();
        if (playerSr != null)
        {
            superFeetVisualRenderer.sortingLayerID = playerSr.sortingLayerID;
            superFeetVisualRenderer.sortingOrder = playerSr.sortingOrder + 1;
        }
        else
        {
            superFeetVisualRenderer.sortingOrder = 11;
        }
    }

    private void UpdateSuperFeetVisuals()
    {
        if (!hasSuperFeet)
        {
            if (superFeetVisualObj != null && superFeetVisualObj.activeSelf)
            {
                superFeetVisualObj.SetActive(false);
            }
            return;
        }

        EnsureSuperFeetVisual();
        if (superFeetVisualObj != null)
        {
            if (!superFeetVisualObj.activeSelf) superFeetVisualObj.SetActive(true);

            // Hafif komik yürüyüş/zıplama paytaklığı
            float waddle = Mathf.Sin(Time.time * 12f) * 6f;
            superFeetVisualObj.transform.localRotation = Quaternion.Euler(0f, 0f, waddle);

            if (superFeetVisualRenderer != null)
            {
                float alpha = (superFeetTimer <= 3f)
                    ? (0.28f + 0.72f * Mathf.Abs(Mathf.Sin(Time.time * 16f)))
                    : 1f;
                superFeetVisualRenderer.color = new Color(1f, 1f, 1f, alpha);
            }
        }
    }

    public void ActivateRocketBoost()
    {
        isRocketBoosting = true;
        rocketTimer = Mathf.Max(rocketTimer, rocketBoostDuration);
        DailyQuestManager.Report(DailyQuestType.RocketBoost, 1);

        if (MultiplayerManager.IsDuelActive && MultiplayerManager.Instance != null)
        {
            MultiplayerManager.Instance.NotifyLocalRocketPickedUp();
        }

        GameAudioManager.PlayRocketLaunch();

        if (player != null)
        {
            player.transform.SetParent(null);
            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            if (rb != null) rb.linearVelocity = Vector2.zero;
        }

        EnsureRocketVisual();
        if (rocketFlameObj != null) rocketFlameObj.SetActive(true);
    }

    private void EndRocketBoost(float baseSpeed)
    {
        isRocketBoosting = false;
        rocketTimer = 0f;
        postRocketGraceTimer = 0.85f;
        globalPlatformSpeed = baseSpeed;
        GameAudioManager.StopRocketSound();

        if (rocketFlameObj != null) rocketFlameObj.SetActive(false);

        // Roket bittiğinde karakterin tam altına güvenli bir iniş platformu oluştur
        if (player != null)
        {
            PlatformSpawner spawner = Object.FindAnyObjectByType<PlatformSpawner>();
            GameObject prefabToSpawn = spawner != null
                ? spawner.SelectPlatformPrefabForCurrentCycle()
                : null;
            if (prefabToSpawn == null) prefabToSpawn = guvenliPlatformPrefab;

            if (prefabToSpawn != null)
            {
                Vector2 landingPos = new Vector2(player.transform.position.x, player.transform.position.y - 0.58f);
                Instantiate(prefabToSpawn, landingPos, Quaternion.identity);
            }

            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, -baseSpeed);
            }
        }
    }

    private void EnsureShieldVisual()
    {
        if (shieldVisualObj != null || player == null) return;

        shieldVisualObj = new GameObject("ShieldBubbleAura");
        shieldVisualObj.transform.SetParent(player.transform, false);
        shieldVisualObj.transform.localPosition = Vector3.zero;
        shieldVisualObj.transform.localScale = new Vector3(0.30f, 0.38f, 1f);

        shieldVisualRenderer = shieldVisualObj.AddComponent<SpriteRenderer>();
        shieldVisualRenderer.sprite = PowerUpPickup.GetShieldAuraSprite();
        SpriteRenderer playerSr = player.GetComponent<SpriteRenderer>();
        shieldVisualRenderer.sortingOrder = playerSr != null ? playerSr.sortingOrder + 2 : 12;
    }

    private void UpdateShieldVisuals()
    {
        if (!hasShield)
        {
            if (shieldVisualObj != null && shieldVisualObj.activeSelf)
            {
                shieldVisualObj.SetActive(false);
            }
            return;
        }

        EnsureShieldVisual();
        if (shieldVisualObj != null)
        {
            if (!shieldVisualObj.activeSelf) shieldVisualObj.SetActive(true);
            float pulse = 1f + Mathf.Sin(Time.time * 4.5f) * 0.05f;
            shieldVisualObj.transform.localScale = new Vector3(0.30f * pulse, 0.38f * pulse, 1f);
            if (shieldVisualRenderer != null)
            {
                float alphaPulse;
                if (shieldTimer <= 3f)
                {
                    // Kalkanın bitmesine son 3 saniye kala hızlı yanıp sönme uyarısı
                    alphaPulse = 0.25f + 0.75f * Mathf.Abs(Mathf.Sin(Time.time * 16f));
                }
                else
                {
                    alphaPulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 6f);
                }
                shieldVisualRenderer.color = new Color(1f, 1f, 1f, alphaPulse);
            }
        }
    }

    private void EnsureRocketVisual()
    {
        if (rocketFlameObj != null || player == null) return;

        rocketFlameObj = new GameObject("RocketExhaustFlame");
        rocketFlameObj.transform.SetParent(player.transform, false);
        rocketFlameObj.transform.localPosition = new Vector3(0f, -0.16f, 0f);
        rocketFlameObj.transform.localScale = new Vector3(0.55f, 0.75f, 1f);

        rocketFlameRenderer = rocketFlameObj.AddComponent<SpriteRenderer>();
        rocketFlameRenderer.sprite = PowerUpPickup.GetRocketFlameSprite();
        SpriteRenderer playerSr = player.GetComponent<SpriteRenderer>();
        rocketFlameRenderer.sortingOrder = playerSr != null ? playerSr.sortingOrder - 1 : 4;
    }

    private void UpdateRocketVisuals()
    {
        EnsureRocketVisual();
        if (rocketFlameObj != null)
        {
            if (!rocketFlameObj.activeSelf) rocketFlameObj.SetActive(true);
            float flickerY = 0.68f + Mathf.Abs(Mathf.Sin(Time.time * 28f)) * 0.34f;
            float flickerX = 0.50f + Mathf.Abs(Mathf.Cos(Time.time * 22f)) * 0.14f;
            rocketFlameObj.transform.localScale = new Vector3(flickerX, flickerY, 1f);
        }
    }

    /// <summary>
    /// Meteor gibi anlık bir tehlike çarptığında kalkan aktifse oyuncuyu ışınlamadan yerinde korur.
    /// </summary>
    public bool TryAbsorbHitWithShield(Vector3 impactPos)
    {
        if (!hasShield) return false;

        hasShield = false;
        shieldTimer = 0f;
        if (shieldVisualObj != null) shieldVisualObj.SetActive(false);
        JumpDustEffect.SpawnJumpDust(impactPos);
        GameAudioManager.PlayShieldBreak();
        return true;
    }

    public void TakeDamage()
    {
        if (!isGameActive) return;

        // Roket uçuşu sırasında veya roket iniş koruması aktifken hasar alınmaz
        if (isRocketBoosting || postRocketGraceTimer > 0f)
        {
            if (player != null && respawnPoint != null && !isRocketBoosting)
            {
                player.transform.position = respawnPoint.position;
                Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
                if (rb != null) rb.linearVelocity = Vector2.zero;
                GuvenliPlatformOlustur();
            }
            return;
        }

        // Koruyucu Kalkan (Baloncuk) aktifse can azaltmadan kalkanı tüket ve karakteri kurtar!
        if (hasShield)
        {
            hasShield = false;
            shieldTimer = 0f;
            if (shieldVisualObj != null) shieldVisualObj.SetActive(false);
            GameAudioManager.PlayShieldBreak();

            if (player != null)
            {
                JumpDustEffect.SpawnJumpDust(player.transform.position);
                if (respawnPoint != null)
                {
                    player.transform.SetParent(null);
                    player.transform.position = respawnPoint.position;
                    Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
                    if (rb != null) rb.linearVelocity = Vector2.zero;
                }
            }
            postRocketGraceTimer = Mathf.Max(postRocketGraceTimer, 0.45f);
            GuvenliPlatformOlustur();
            return;
        }

        health--;
        UpdateHealthUI();

        // Hasar anında hafif mobil titreşim (Haptic Feedback)
        if (enableVibration)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }

        if (health <= 0)
        {
            GameAudioManager.StopRocketSound();
            if (MultiplayerManager.IsDuelActive && MultiplayerManager.Instance != null)
            {
                MultiplayerManager.Instance.OnLocalPlayerEliminated((int)score);
            }
            else
            {
                GameOver();
            }
        }
        else
        {
            postRocketGraceTimer = Mathf.Max(postRocketGraceTimer, 0.45f);
            if (player != null && respawnPoint != null)
            {
                player.transform.position = respawnPoint.position;
                Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
                if (rb != null) rb.linearVelocity = Vector2.zero;
            }
            GuvenliPlatformOlustur();
        }
    }

    /// <summary>
    /// Oyun ilk başladığında spawner'ın ürettiği ilk platformu garantiler ve karakteri doğrudan onun üstüne yerleştirir.
    /// </summary>
    void SpawnPlayerOnFirstPlatform()
    {
        PlatformSpawner spawner = Object.FindAnyObjectByType<PlatformSpawner>();
        GameObject firstPlatform = spawner != null ? spawner.EnsureFirstPlatformSpawned() : null;

        if (firstPlatform == null)
        {
            GuvenliPlatformOlustur();
            return;
        }

        if (player == null) return;

        Physics2D.SyncTransforms();

        Collider2D platformCol = firstPlatform.GetComponentInChildren<Collider2D>();
        float platformTopY = platformCol != null
            ? platformCol.bounds.max.y
            : firstPlatform.transform.position.y + 0.2f;

        Collider2D playerCol = player.GetComponent<Collider2D>();
        float playerBottomOffset = playerCol != null
            ? (player.transform.position.y - playerCol.bounds.min.y)
            : 0.25f;

        player.transform.SetParent(null);
        player.transform.position = new Vector3(
            firstPlatform.transform.position.x,
            platformTopY + playerBottomOffset + 0.04f,
            player.transform.position.z
        );

        Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(0f, -globalPlatformSpeed);
            rb.angularVelocity = 0f;
        }

        Physics2D.SyncTransforms();
    }

    void GuvenliPlatformOlustur()
    {
        if (respawnPoint == null) return;

        PlatformSpawner spawner = Object.FindAnyObjectByType<PlatformSpawner>();
        GameObject prefabToSpawn = spawner != null
            ? spawner.SelectPlatformPrefabForCurrentCycle()
            : null;
        if (prefabToSpawn == null) prefabToSpawn = guvenliPlatformPrefab;

        if (prefabToSpawn != null)
        {
            Vector2 platformKonumu = new Vector2(respawnPoint.position.x, respawnPoint.position.y - platformMesafeAyari);
            Instantiate(prefabToSpawn, platformKonumu, Quaternion.identity);
        }
    }

    void UpdateHealthUI()
    {
        if (healthText != null) healthText.text = GameLocalization.T("CAN: ", "HP: ") + health;
    }

    public void UpdateCoinUI()
    {
        if (coinText != null)
        {
            coinText.text = GameLocalization.T("COIN: ", "COINS: ") + CharacterShopData.GetCoins();
        }
    }

    /// <summary>
    /// Coin toplandığında HUD sayacını günceller, kısa ölçek vurgusu ve pitched ses efekti çalar.
    /// </summary>
    public void NotifyCoinCollected(int amount, AudioClip clip, bool isRare)
    {
        UpdateCoinUI();

        if (clip != null)
        {
            if (coinAudioSource == null)
            {
                coinAudioSource = gameObject.AddComponent<AudioSource>();
                coinAudioSource.playOnAwake = false;
            }

            coinAudioSource.pitch = isRare ? Random.Range(1.42f, 1.52f) : Random.Range(1.24f, 1.34f);
            coinAudioSource.PlayOneShot(clip, isRare ? 0.62f : 0.45f);
        }

        if (coinText != null && gameObject.activeInHierarchy)
        {
            if (coinPunchCoroutine != null) StopCoroutine(coinPunchCoroutine);
            coinPunchCoroutine = StartCoroutine(PunchCoinHudRoutine());
        }
    }

    private System.Collections.IEnumerator PunchCoinHudRoutine()
    {
        Transform target = coinText.transform.parent != null && coinText.transform.parent.name == "CoinBadge"
            ? coinText.transform.parent
            : coinText.transform;

        target.localScale = Vector3.one * 1.18f;
        float elapsed = 0f;
        const float duration = 0.16f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            target.localScale = Vector3.Lerp(Vector3.one * 1.18f, Vector3.one, t);
            yield return null;
        }
        target.localScale = Vector3.one;
        coinPunchCoroutine = null;
    }

    void GameOver()
    {
        isGameActive = false;
        globalPlatformSpeed = 0;
        GameAudioManager.StopRocketSound();
        GameAudioManager.SetSettingsMusicActive(false);
        GameAudioManager.PlayLoseJingle();

        if (gameOverPanel != null) gameOverPanel.SetActive(true);
        if (pauseButton != null) pauseButton.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);

        // Mobil butonları ve analog çubuğu GameOver anında otomatik gizle
        hiddenMobileButtons.Clear();
        PlayerController pcOver = Object.FindFirstObjectByType<PlayerController>();
        if (pcOver != null)
        {
            pcOver.HideAllMobileControls();
        }
        if (mobileControlsPanel != null)
        {
            mobileControlsPanel.SetActive(false);
        }
        else
        {
            MobileButton[] mobileButtons = Object.FindObjectsByType<MobileButton>(FindObjectsSortMode.None);
            foreach (var btn in mobileButtons)
            {
                if (btn != null && btn.gameObject.activeSelf)
                {
                    hiddenMobileButtons.Add(btn.gameObject);
                    btn.gameObject.SetActive(false);
                }
            }
        }

        int currentScoreInt = (int)score;
        string modeKey = IsEasyMode ? "HighScore_Easy" : "HighScore_Hard";
        int modeHighScore = PlayerPrefs.GetInt(modeKey, 0);

        if (currentScoreInt > modeHighScore)
        {
            modeHighScore = currentScoreInt;
            PlayerPrefs.SetInt(modeKey, modeHighScore);
        }

        int overallHighScore = Mathf.Max(PlayerPrefs.GetInt("HighScore", 0), modeHighScore);
        PlayerPrefs.SetInt("HighScore", overallHighScore);
        PlayerPrefs.Save(); // Mobilde skorun anında kalıcı belleğe yazılmasını garantiler

        string modeTag = IsEasyMode
            ? GameLocalization.T("KOLAY", "EASY")
            : GameLocalization.T("ZOR", "HARD");
        if (finalScoreText != null) finalScoreText.text = GameLocalization.T("SKORUN: ", "SCORE: ") + currentScoreInt;
        if (highScoreText != null) highScoreText.text = GameLocalization.T($"EN İYİ ({modeTag}): {modeHighScore}", $"BEST ({modeTag}): {modeHighScore}");

        EnsureContinueButtonUI();
        RefreshContinueButtonUI();
        RefreshGameOverButtonsLanguage();

        // Skoru seçili zorluk moduna göre Supabase global skor tablosuna gönder ve Game Over kupa butonunu hazırla
        LeaderboardService.EnsureInstance().SubmitScore(currentScoreInt, IsEasyMode);
        LeaderboardAndProfileUI.AttachToCurrentScene();

        Time.timeScale = 0;
    }

    private void EnsureContinueButtonUI()
    {
        if (continueButton != null || gameOverPanel == null) return;

        GameObject btnObj = new GameObject("ContinueWithCoinsButton", typeof(RectTransform), typeof(Image), typeof(Button));
        btnObj.transform.SetParent(gameOverPanel.transform, false);

        RectTransform rt = btnObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.102f, 0.147f);
        rt.anchorMax = new Vector2(0.898f, 0.252f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);

        continueButtonSprite = Resources.Load<Sprite>("UI/gameover_btn_continue");
        bool hasCustomSprite = continueButtonSprite != null;
        if (!hasCustomSprite)
        {
            continueButtonSprite = CreateContinuePillSprite();
        }

        continueButtonImage = btnObj.GetComponent<Image>();
        continueButtonImage.sprite = continueButtonSprite;
        continueButtonImage.type = hasCustomSprite ? Image.Type.Simple : Image.Type.Sliced;
        continueButtonImage.preserveAspect = false;
        continueButtonImage.color = Color.white;

        continueButton = btnObj.GetComponent<Button>();
        ColorBlock cb = continueButton.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
        cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        cb.disabledColor = new Color(0.68f, 0.68f, 0.72f, 0.90f);
        continueButton.colors = cb;
        continueButton.onClick.AddListener(ContinueWithCoins);

        GameObject txtObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtObj.transform.SetParent(btnObj.transform, false);

        RectTransform txtRt = txtObj.GetComponent<RectTransform>();
        txtRt.anchorMin = new Vector2(hasCustomSprite ? 0.23f : 0.06f, 0.14f);
        txtRt.anchorMax = new Vector2(0.94f, 0.84f);
        txtRt.offsetMin = Vector2.zero;
        txtRt.offsetMax = Vector2.zero;

        continueButtonText = txtObj.GetComponent<TextMeshProUGUI>();
        if (finalScoreText != null && finalScoreText.font != null)
        {
            continueButtonText.font = finalScoreText.font;
        }
        continueButtonText.alignment = TextAlignmentOptions.Center;
        continueButtonText.textWrappingMode = TextWrappingModes.NoWrap;
        continueButtonText.overflowMode = TextOverflowModes.Overflow;
        continueButtonText.enableAutoSizing = true;
        continueButtonText.fontSizeMin = 12f;
        continueButtonText.fontSizeMax = 28f;
        continueButtonText.fontStyle = FontStyles.Bold;
        continueButtonText.color = Color.white;
        continueButtonText.enableVertexGradient = true;
        continueButtonText.colorGradient = new VertexGradient(
            Color.white,
            Color.white,
            new Color(0.82f, 0.84f, 0.88f, 1f),
            new Color(0.82f, 0.84f, 0.88f, 1f));
        Shadow contShadow = txtObj.AddComponent<Shadow>();
        contShadow.effectColor = new Color(0.06f, 0.04f, 0.03f, 0.90f);
        contShadow.effectDistance = new Vector2(1.5f, -1.5f);
    }

    private void RefreshContinueButtonUI()
    {
        if (continueButton == null || continueButtonText == null || continueButtonImage == null) return;

        int coins = CharacterShopData.GetCoins();
        bool canAfford = coins >= continueCost;
        continueButton.interactable = canAfford;

        if (cachedContinueTrSprite == null)
        {
            cachedContinueTrSprite = Resources.Load<Sprite>("UI/gameover_btn_continue_tr");
        }
        if (cachedContinueEnSprite == null)
        {
            cachedContinueEnSprite = Resources.Load<Sprite>("UI/gameover_btn_continue_en");
        }

        Sprite bakedSprite = (continueCost == 50)
            ? (GameLocalization.IsEnglish ? cachedContinueEnSprite : cachedContinueTrSprite)
            : null;

        if (bakedSprite != null)
        {
            continueButtonImage.sprite = bakedSprite;
            continueButtonImage.type = Image.Type.Simple;
            continueButtonImage.color = canAfford ? Color.white : new Color(0.62f, 0.62f, 0.66f, 0.92f);
            continueButtonText.gameObject.SetActive(false);
            return;
        }

        continueButtonText.gameObject.SetActive(true);
        if (continueButtonSprite != null)
        {
            continueButtonImage.sprite = continueButtonSprite;
        }

        if (canAfford)
        {
            continueButtonImage.color = Color.white;
            continueButtonText.text = GameLocalization.T($"DEVAM ET ({continueCost})", $"CONTINUE ({continueCost})");
            continueButtonText.color = Color.white;
        }
        else
        {
            continueButtonImage.color = new Color(0.62f, 0.62f, 0.66f, 0.92f);
            continueButtonText.text = GameLocalization.T($"{continueCost} COIN ({coins}/{continueCost})", $"{continueCost} COINS ({coins}/{continueCost})");
            continueButtonText.color = new Color(0.88f, 0.88f, 0.90f, 1f);
        }
    }

    /// <summary>
    /// 50 coin karşılığında skoru ve oyun ilerleyişini koruyarak 1 canla aynı yerden devam ettirir.
    /// </summary>
    public void ContinueWithCoins()
    {
        if (isGameActive) return;

        if (!CharacterShopData.TrySpendCoins(continueCost, out _))
        {
            RefreshContinueButtonUI();
            return;
        }

        UpdateCoinUI();

        health = 1;
        UpdateHealthUI();

        isGameActive = true;
        isPaused = false;
        postRocketGraceTimer = 1.6f; // Devam etme anında kısa güvenli koruma süresi

        float hizOrani = Mathf.Clamp01(score / maxHizSkoru);
        globalPlatformSpeed = Mathf.Lerp(baslangicHizi, maksimumHiz, hizOrani);

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (pauseButton != null) pauseButton.SetActive(true);

        if (mobileControlsPanel != null)
        {
            mobileControlsPanel.SetActive(true);
        }
        else
        {
            for (int i = 0; i < hiddenMobileButtons.Count; i++)
            {
                if (hiddenMobileButtons[i] != null) hiddenMobileButtons[i].SetActive(true);
            }
            hiddenMobileButtons.Clear();
        }

        PlayerController pc = Object.FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            pc.SetMobileMoveInput(0f);
            pc.ApplyControlModeUI();
        }

        if (player != null && respawnPoint != null)
        {
            player.transform.SetParent(null);
            player.transform.position = respawnPoint.position;
            Rigidbody2D rb = player.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.angularVelocity = 0f;
            }
            JumpDustEffect.SpawnSuperJumpBurst(player.transform.position);
        }

        GuvenliPlatformOlustur();

        if (audioSource != null && canKazanmaSesi != null)
        {
            audioSource.PlayOneShot(canKazanmaSesi, 1.0f);
        }

        Time.timeScale = 1f;
    }

    private static Sprite CreateContinuePillSprite()
    {
        const int w = 64;
        const int h = 64;
        const int r = 18;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        Color[] cols = new Color[w * h];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(r - x, x - (w - 1 - r)));
                float dy = Mathf.Max(0f, Mathf.Max(r - y, y - (h - 1 - r)));
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(r - dist + 0.5f);

                // Üstte parlak vurgu, altta hafif gölge ve ince kenarlık
                bool isBorder = dist > r - 3.2f;
                float tY = (float)y / (h - 1);
                Color fill = isBorder
                    ? new Color(1.00f, 0.90f, 0.42f, alpha)
                    : Color.Lerp(new Color(0.84f, 0.84f, 0.84f, alpha), new Color(1.06f, 1.06f, 1.06f, alpha), tY);
                cols[y * w + x] = fill;
            }
        }

        tex.SetPixels(cols);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
    }

    /// <summary>
    /// Kontrol modunu Yön Tuşları (0) ve Joystick (2) arasında değiştirir ve anında uygular.
    /// </summary>
    public void KontrolModunuDegistir()
    {
        int current = KawaiiControlSelectorUI.GetNormalizedControlMode();
        int next = (current == KawaiiControlSelectorUI.ModeJoystick)
            ? KawaiiControlSelectorUI.ModeButtons
            : KawaiiControlSelectorUI.ModeJoystick;
        SetControlMode(next);
    }

    public void SetControlMode(int mode)
    {
        int normalized = (mode == KawaiiControlSelectorUI.ModeJoystick)
            ? KawaiiControlSelectorUI.ModeJoystick
            : KawaiiControlSelectorUI.ModeButtons;
        PlayerPrefs.SetInt("ControlMode", normalized);
        PlayerPrefs.Save();

        GuncelleKontrolText(normalized);
        if (kawaiiControlSelector != null)
        {
            kawaiiControlSelector.RefreshVisuals(normalized);
        }

        PlayerController pc = Object.FindFirstObjectByType<PlayerController>();
        if (pc != null)
        {
            pc.controlMode = normalized;
            pc.ApplyControlModeUI();
        }
    }

    public void RestartGame()
    {
        if (MultiplayerManager.IsDuelActive && MultiplayerManager.Instance != null)
        {
            ResumeGame();
            return;
        }
        MultiplayerManager mp = MultiplayerManager.EnsureInstance();
        if (mp != null)
        {
            mp.ShowInGameDifficultyPicker(ReloadCurrentSoloScene);
            return;
        }
        ReloadCurrentSoloScene();
    }

    private void ReloadCurrentSoloScene()
    {
        currentScore = 0f;
        globalPlatformSpeed = baslangicHizi;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void GoToMenu()
    {
        if (MultiplayerManager.IsDuelActive && MultiplayerManager.Instance != null)
        {
            MultiplayerManager.Instance.LeaveDuelAndReturnToMenu();
            return;
        }
        Time.timeScale = 1;
        SceneManager.LoadScene("MenuScene");
    }
}
