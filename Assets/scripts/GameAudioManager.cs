using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Retro Kawaii 8-bit / Chiptune ses efektleri (SFX) ve dinamik sahne müziği (crossfade) yöneticisi.
/// - Tekli oyunda mevcut oyun.mp3 çalmaya devam eder; Uzay evresine geçildiğinde yumuşak geçişle Uzay müziğine geçer.
/// - 1v1 Düelloda savaş müziği, Karakter Mağazasında mağaza müziği, maç sonunda Win/Lose jingle'ları çalar.
/// - Tüm menü ve oyun içi butonlara otomatik kawaii tıklama sesi ekler.
/// - Ayarlar menüsündeki tek ses kaydırıcısına (AudioListener.volume) tam uyumludur.
/// </summary>
public class GameAudioManager : MonoBehaviour
{
    public static GameAudioManager Instance { get; private set; }

    private const int SampleRate = 44100;

    // Dinamik Müzik Kanalları (Çift Deck Gerçek Equal-Power Crossfade - %0 takılma!)
    private AudioSource sceneBgmSource;
    private float sceneBgmBaseVolume = 1f;
    private AudioSource bgmDeckA;
    private AudioSource bgmDeckB;
    private bool activeDeckIsA = true;
    private float deckABlend = 0f;
    private float deckBBlend = 0f;
    private AudioSource sfxSource;
    private AudioSource jingleSource;
    private AudioSource rocketSource;
    private bool rocketPausedByTimeScale = false;
    private SkyCycleManager cachedSkyCycle;

    private AudioClip bgmMenuClip;
    private AudioClip bgmShopClip;
    private AudioClip bgmStage700Clip;
    private AudioClip bgmStage3000Clip;
    private AudioClip jingleWinClip;
    private AudioClip jingleLoseClip;

    private AudioClip currentTargetOverrideClip;
    private float sceneBgmBlend = 1f; // 1 = sahnenin kendi müziği (oyun.mp3), 0 = susturulmuş
    private float duckMultiplier = 1f;
    private float duckTimer = 0f;
    private bool shopMusicActive = false;
    private bool settingsMusicActive = false;
    private int lastStageBucket = 0;

    // Prosedürel Retro Kawaii 8-bit SFX Kütüphanesi
    private AudioClip sfxButtonClick;
    private AudioClip sfxLandSoft;
    private AudioClip sfxSuperJumpBoing;
    private AudioClip sfxRocketLaunch;
    private AudioClip sfxRocketOpponent;
    private AudioClip sfxRocketAlarm;
    private AudioClip sfxShieldPickup;
    private AudioClip sfxShieldBreak;
    private AudioClip sfxSuperFeetPickup;
    private AudioClip sfxMeteorWarning;
    private AudioClip sfxMeteorHit;
    private AudioClip sfxStageTransition;
    private AudioClip sfxShopPurchase;
    private AudioClip sfxErrorBuzz;
    private AudioClip sfxMatchFound;

    private float lastClickTime = -10f;
    private float lastLandTime = -10f;
    private float lastMeteorWarnTime = -10f;
    private float buttonScanTimer = 0f;
    private readonly HashSet<Button> hookedButtons = new HashSet<Button>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrap()
    {
        EnsureInstance();
    }

    public static GameAudioManager EnsureInstance()
    {
        if (Instance != null) return Instance;
        GameObject go = new GameObject("GameAudioManager");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<GameAudioManager>();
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

        bgmDeckA = CreateLoopDeck("DeckA");
        bgmDeckB = CreateLoopDeck("DeckB");

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;

        jingleSource = gameObject.AddComponent<AudioSource>();
        jingleSource.playOnAwake = false;
        jingleSource.loop = false;
        jingleSource.spatialBlend = 0f;

        rocketSource = gameObject.AddComponent<AudioSource>();
        rocketSource.playOnAwake = false;
        rocketSource.loop = false;
        rocketSource.spatialBlend = 0f;

        LoadMusicResources();
        BuildRetroKawaiiSfxLibrary();

        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private AudioSource CreateLoopDeck(string ignored)
    {
        AudioSource deck = gameObject.AddComponent<AudioSource>();
        deck.playOnAwake = false;
        deck.loop = true;
        deck.spatialBlend = 0f;
        deck.volume = 0f;
        return deck;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this) Instance = null;
    }

    private void LoadMusicResources()
    {
        bgmMenuClip      = LoadAndWarmClip("Audio/bgm_menu");
        bgmShopClip      = LoadAndWarmClip("Audio/bgm_shop");
        // 2. şarkı (700+): Secret Passage - Dungeon | 3. şarkı (3000+): Magic Elderwood Forest
        bgmStage700Clip  = LoadAndWarmClip("Audio/bgm_stage_3000");
        bgmStage3000Clip = LoadAndWarmClip("Audio/bgm_stage_700");
        jingleWinClip    = LoadAndWarmClip("Audio/sfx_win");
        jingleLoseClip   = LoadAndWarmClip("Audio/sfx_lose");
    }

    private static AudioClip LoadAndWarmClip(string resourcePath)
    {
        AudioClip clip = Resources.Load<AudioClip>(resourcePath);
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
        return clip;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        shopMusicActive = false;
        settingsMusicActive = false;
        StopRocketSoundInternal();
        lastStageBucket = 0;
        duckTimer = 0f;
        duckMultiplier = 1f;
        hookedButtons.Clear();
        buttonScanTimer = 0.05f;
        cachedSkyCycle = FindFirstObjectByType<SkyCycleManager>();

        FindSceneLoopingBgmSource();
        HookAllSceneButtons();

        // Ana menüde eski sahne müziği hiç sızmadan doğrudan yeni bgm_menu başlasın
        if (scene.name == "MenuScene" && bgmMenuClip != null)
        {
            if (sceneBgmSource != null)
            {
                sceneBgmSource.Stop();
                sceneBgmSource.volume = 0f;
            }
            sceneBgmBlend = 0f;
            StartDeckImmediate(bgmMenuClip);
        }
        else if (scene.name == "SampleScene")
        {
            // Oyun oynama başlangıcında sahnenin kendi oyun.mp3 müziği çalsın (700 ve 3000 skorlarında sıfır takılmayla crossfade yapar)
            StopAllOverrideDecksImmediate();
            sceneBgmBlend = 1f;
            if (sceneBgmSource != null)
            {
                sceneBgmSource.volume = sceneBgmBaseVolume;
            }
        }
    }

    private void StartDeckImmediate(AudioClip clip)
    {
        if (clip == null) return;
        currentTargetOverrideClip = clip;
        activeDeckIsA = true;
        deckABlend = 1f;
        deckBBlend = 0f;

        if (bgmDeckB.isPlaying) bgmDeckB.Stop();
        bgmDeckB.volume = 0f;

        if (bgmDeckA.clip != clip || !bgmDeckA.isPlaying)
        {
            bgmDeckA.clip = clip;
            bgmDeckA.loop = true;
            bgmDeckA.Play();
        }
        bgmDeckA.volume = 0.65f * duckMultiplier;
    }

    private void StopAllOverrideDecksImmediate()
    {
        currentTargetOverrideClip = null;
        deckABlend = 0f;
        deckBBlend = 0f;
        if (bgmDeckA != null) { bgmDeckA.Stop(); bgmDeckA.volume = 0f; }
        if (bgmDeckB != null) { bgmDeckB.Stop(); bgmDeckB.volume = 0f; }
    }

    private void FindSceneLoopingBgmSource()
    {
        sceneBgmSource = null;
        sceneBgmBaseVolume = 1f;

        AudioSource[] sources = FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource src = sources[i];
            if (src == null || src.gameObject == gameObject) continue;
            if (src.loop && src.clip != null)
            {
                sceneBgmSource = src;
                sceneBgmBaseVolume = Mathf.Clamp(src.volume, 0.2f, 1f);
                break;
            }
        }
    }

    private void Update()
    {
        float udt = Time.unscaledDeltaTime;

        // Oyun duraklatıldığında uzun 8-bit roket sesini de duraklat / devam ettir
        if (rocketSource != null)
        {
            if (Time.timeScale <= 0.001f)
            {
                if (rocketSource.isPlaying)
                {
                    rocketSource.Pause();
                    rocketPausedByTimeScale = true;
                }
            }
            else if (rocketPausedByTimeScale)
            {
                rocketPausedByTimeScale = false;
                rocketSource.UnPause();
            }
        }

        // Dinamik olarak sonradan oluşturulan butonlara (Düello lobisi, Pause, Mağaza vb.) da tıklama sesi ekle
        buttonScanTimer -= udt;
        if (buttonScanTimer <= 0f)
        {
            buttonScanTimer = 0.65f;
            HookAllSceneButtons();
        }

        // SampleScene'de evre (Akşam / Gece / Uzay) geçiş melodilerini sıfır-GC ile izle (Düello izleyici modu dahil!)
        string sceneName = SceneManager.GetActiveScene().name;
        if (sceneName == "SampleScene")
        {
            float score = GetActiveMatchScore();
            float effectiveScore = (cachedSkyCycle != null && cachedSkyCycle.useContinuousLoop && cachedSkyCycle.cycleLength > 100f)
                ? (score % cachedSkyCycle.cycleLength)
                : score;

            // Gökyüzü evresi dönüm noktaları (260 Akşam, 440 Gece, 600 Uzay)
            int bucket = 0;
            if (effectiveScore >= 600f) bucket = 3;
            else if (effectiveScore >= 440f) bucket = 2;
            else if (effectiveScore >= 260f) bucket = 1;

            if (bucket > lastStageBucket && score > 10f)
            {
                lastStageBucket = bucket;
                PlayStageTransition();
            }
            else if (bucket < lastStageBucket)
            {
                lastStageBucket = bucket;
            }
        }

        // Jingle çalarken BGM'i hafifçe kıs (ducking)
        if (duckTimer > 0f)
        {
            duckTimer -= udt;
            duckMultiplier = Mathf.MoveTowards(duckMultiplier, 0.16f, udt * 4.5f);
        }
        else
        {
            duckMultiplier = Mathf.MoveTowards(duckMultiplier, 1f, udt * 1.4f);
        }

        // Gerçek Çift-Deck Equal-Power Crossfade (sıfır sessizlik boşluğu, sıfır ana-iş-parçacığı takılması!)
        AudioClip desiredOverride = GetDesiredOverrideClip(sceneName);
        if (desiredOverride != currentTargetOverrideClip)
        {
            currentTargetOverrideClip = desiredOverride;
            if (desiredOverride != null)
            {
                // Boştaki diğer deck üzerinde yeni şarkıyı ses=0 ile hemen başlat, eski deck azalırken yeni deck eşzamanlı yükselsin!
                AudioSource activeDeck = activeDeckIsA ? bgmDeckA : bgmDeckB;
                if (activeDeck.clip != desiredOverride || !activeDeck.isPlaying)
                {
                    activeDeckIsA = !activeDeckIsA;
                    AudioSource incomingDeck = activeDeckIsA ? bgmDeckA : bgmDeckB;
                    incomingDeck.clip = desiredOverride;
                    incomingDeck.loop = true;
                    incomingDeck.volume = 0f;
                    incomingDeck.Play();
                    if (activeDeckIsA) deckABlend = 0f;
                    else deckBBlend = 0f;
                }
            }
        }

        bool wantOverride = currentTargetOverrideClip != null;
        float fadeRate = 0.72f; // ~1.4 saniyelik ipek gibi pürüzsüz geçiş
        sceneBgmBlend = Mathf.MoveTowards(sceneBgmBlend, wantOverride ? 0f : 1f, udt * fadeRate);

        float targetA = (wantOverride && activeDeckIsA) ? 1f : 0f;
        float targetB = (wantOverride && !activeDeckIsA) ? 1f : 0f;
        deckABlend = Mathf.MoveTowards(deckABlend, targetA, udt * fadeRate);
        deckBBlend = Mathf.MoveTowards(deckBBlend, targetB, udt * fadeRate);

        if (deckABlend <= 0.005f && targetA <= 0f && bgmDeckA.isPlaying) bgmDeckA.Stop();
        if (deckBBlend <= 0.005f && targetB <= 0f && bgmDeckB.isPlaying) bgmDeckB.Stop();

        // Equal-Power Sinüs eğrisi (iki şarkı üst üste binerken toplam ses seviyesi sabit ve pürüzsüz kalır)
        float eqA = Mathf.Sin(deckABlend * Mathf.PI * 0.5f);
        float eqB = Mathf.Sin(deckBBlend * Mathf.PI * 0.5f);
        float eqScene = Mathf.Sin(sceneBgmBlend * Mathf.PI * 0.5f);

        bgmDeckA.volume = eqA * 0.65f * duckMultiplier;
        bgmDeckB.volume = eqB * 0.65f * duckMultiplier;

        if (sceneBgmSource != null)
        {
            sceneBgmSource.volume = eqScene * sceneBgmBaseVolume * duckMultiplier;
        }
    }

    private static float GetActiveMatchScore()
    {
        float localScore = GameManager.currentScore;
        if (MultiplayerManager.IsDuelActive && MultiplayerManager.Instance != null)
        {
            return Mathf.Max(localScore, MultiplayerManager.Instance.OpponentScore);
        }
        return localScore;
    }

    private AudioClip GetDesiredOverrideClip(string sceneName)
    {
        if (settingsMusicActive && bgmMenuClip != null)
        {
            return bgmMenuClip;
        }
        if (sceneName == "MenuScene")
        {
            return shopMusicActive ? bgmShopClip : bgmMenuClip;
        }
        if (sceneName == "SampleScene")
        {
            float score = GetActiveMatchScore();
            if (score >= 3000f && bgmStage3000Clip != null)
            {
                return bgmStage3000Clip;
            }
            if (score >= 700f && bgmStage700Clip != null)
            {
                return bgmStage700Clip;
            }
        }
        return null;
    }

    private void HookAllSceneButtons()
    {
        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];
            if (btn == null) continue;
            if (hookedButtons.Add(btn))
            {
                btn.onClick.AddListener(PlayButtonClick);
            }
        }
    }

    // =========================================================================
    // GENEL SES TETİKLEYİCİLERİ (OYNANIŞ, ARAYÜZ, MAĞAZA, DÜELLO)
    // =========================================================================
    public static void SetShopMusicActive(bool active)
    {
        EnsureInstance().shopMusicActive = active;
    }

    public static void SetSettingsMusicActive(bool active)
    {
        EnsureInstance().settingsMusicActive = active;
    }

    public static void PlayButtonClick()
    {
        GameAudioManager m = EnsureInstance();
        if (Time.unscaledTime - m.lastClickTime < 0.04f) return;
        m.lastClickTime = Time.unscaledTime;
        m.PlayClip(m.sfxButtonClick, 0.34f, UnityEngine.Random.Range(0.96f, 1.06f));
    }

    public static void PlayLandSoft(float volumeScale = 1f)
    {
        GameAudioManager m = EnsureInstance();
        if (Time.unscaledTime - m.lastLandTime < 0.08f) return;
        m.lastLandTime = Time.unscaledTime;
        m.PlayClip(m.sfxLandSoft, 0.24f * volumeScale, UnityEngine.Random.Range(0.92f, 1.08f));
    }

    public static void PlaySuperJumpBoing(float volumeScale = 1f)
    {
        GameAudioManager m = EnsureInstance();
        m.PlayClip(m.sfxSuperJumpBoing, 0.48f * volumeScale, UnityEngine.Random.Range(0.97f, 1.05f));
    }

    public static void PlayRocketLaunch(float volumeScale = 1f)
    {
        GameAudioManager m = EnsureInstance();
        if (volumeScale >= 0.9f && m.rocketSource != null && m.sfxRocketLaunch != null)
        {
            m.rocketPausedByTimeScale = false;
            m.rocketSource.Stop();
            m.rocketSource.clip = m.sfxRocketLaunch;
            m.rocketSource.loop = false;
            m.rocketSource.pitch = 1f;
            m.rocketSource.volume = 0.56f * volumeScale;
            m.rocketSource.Play();
        }
        else
        {
            m.PlayClip(m.sfxRocketOpponent != null ? m.sfxRocketOpponent : m.sfxRocketLaunch, 0.50f * volumeScale, 1.0f);
        }
    }

    public static void StopRocketSound()
    {
        if (Instance != null)
        {
            Instance.StopRocketSoundInternal();
        }
    }

    private void StopRocketSoundInternal()
    {
        rocketPausedByTimeScale = false;
        if (rocketSource != null && (rocketSource.isPlaying || rocketSource.time > 0f))
        {
            rocketSource.Stop();
        }
    }

    public static void PlayRocketSabotageAlarm()
    {
        GameAudioManager m = EnsureInstance();
        m.PlayClip(m.sfxRocketAlarm, 0.56f, 1.0f);
    }

    public static void PlayShieldPickup(float volumeScale = 1f)
    {
        GameAudioManager m = EnsureInstance();
        m.PlayClip(m.sfxShieldPickup, 0.46f * volumeScale, 1.0f);
    }

    public static void PlayShieldBreak(float volumeScale = 1f)
    {
        GameAudioManager m = EnsureInstance();
        m.PlayClip(m.sfxShieldBreak, 0.58f * volumeScale, 1.0f);
    }

    public static void PlaySuperFeetPickup(float volumeScale = 1f)
    {
        GameAudioManager m = EnsureInstance();
        m.PlayClip(m.sfxSuperFeetPickup, 0.48f * volumeScale, 1.0f);
    }

    public static void PlayMeteorWarning()
    {
        GameAudioManager m = EnsureInstance();
        if (Time.unscaledTime - m.lastMeteorWarnTime < 0.28f) return;
        m.lastMeteorWarnTime = Time.unscaledTime;
        m.PlayClip(m.sfxMeteorWarning, 0.32f, 1.0f);
    }

    public static void PlayMeteorHit()
    {
        GameAudioManager m = EnsureInstance();
        m.PlayClip(m.sfxMeteorHit, 0.55f, UnityEngine.Random.Range(0.94f, 1.06f));
    }

    public static void PlayStageTransition()
    {
        GameAudioManager m = EnsureInstance();
        m.PlayClip(m.sfxStageTransition, 0.44f, 1.0f);
    }

    public static void PlayShopPurchase()
    {
        GameAudioManager m = EnsureInstance();
        m.PlayClip(m.sfxShopPurchase, 0.52f, 1.0f);
    }

    public static void PlayErrorBuzz()
    {
        GameAudioManager m = EnsureInstance();
        m.PlayClip(m.sfxErrorBuzz, 0.42f, 1.0f);
    }

    public static void PlayMatchFound()
    {
        GameAudioManager m = EnsureInstance();
        m.PlayClip(m.sfxMatchFound, 0.52f, 1.0f);
    }

    public static void PlayWinJingle()
    {
        GameAudioManager m = EnsureInstance();
        m.PlayJingle(m.jingleWinClip, 0.72f, 3.2f);
    }

    public static void PlayLoseJingle()
    {
        GameAudioManager m = EnsureInstance();
        m.PlayJingle(m.jingleLoseClip, 0.68f, 2.8f);
    }

    private void PlayClip(AudioClip clip, float volume, float pitch)
    {
        if (clip == null || sfxSource == null) return;
        sfxSource.pitch = pitch;
        sfxSource.PlayOneShot(clip, volume);
    }

    private void PlayJingle(AudioClip clip, float volume, float duckSeconds)
    {
        if (clip == null || jingleSource == null) return;
        duckTimer = Mathf.Max(duckTimer, duckSeconds);
        jingleSource.Stop();
        jingleSource.pitch = 1f;
        jingleSource.PlayOneShot(clip, volume);
    }

    // =========================================================================
    // RETRO KAWAII 8-BİT / CHIPTUNE PROSEDÜREL SES SENTEZLEYİCİ
    // =========================================================================
    private void BuildRetroKawaiiSfxLibrary()
    {
        // 1. Kawaii Buton Tıklama: kısa tatlı yükselen 8-bit pop
        sfxButtonClick = CreateToneSweep("sfx_btn_click", 0.055f, 520f, 880f, WaveType.Pulse25, 0.55f);

        // 2. Yere İniş Pıtırtısı: çok yumuşak, kulağı yormayan kısa üçgen dalga pıt sesi
        sfxLandSoft = CreateToneSweep("sfx_land_soft", 0.048f, 195f, 92f, WaveType.Triangle, 0.70f);

        // 3. Kuş Ayağı Süper Zıplama: canlı yaylı 8-bit "boing!"
        sfxSuperJumpBoing = CreateToneSweep("sfx_super_boing", 0.21f, 320f, 1140f, WaveType.Pulse25, 0.55f);

        // 4. Roket Ateşleme & Tam Süre (3.2 sn) 8-bit Chiptune İtki + Rakip Kısa Ateşleme
        sfxRocketLaunch = CreateRocketClip();
        sfxRocketOpponent = CreateShortRocketClip();

        // 5. Rakip Roket Sabotaj Alarmı: "bi-bop! bi-bop!"
        sfxRocketAlarm = CreateArpeggio("sfx_rocket_alarm", new float[] { 880f, 622f, 880f, 622f }, 0.085f, WaveType.Pulse50, 0.50f);

        // 6. Kalkan Alma: kristal kawaii 4 nota (C6-E6-G6-C7)
        sfxShieldPickup = CreateArpeggio("sfx_shield_pick", new float[] { 1046.5f, 1318.5f, 1568f, 2093f }, 0.060f, WaveType.Pulse25, 0.45f);

        // 7. Kalkan Kırılma / Kurtarma: baloncuk patlaması + inen parıltı
        sfxShieldBreak = CreateShieldBreakClip();

        // 8. Kuş Ayağı Alma: neşeli 3 notalı zıplama akoru
        sfxSuperFeetPickup = CreateArpeggio("sfx_superfeet_pick", new float[] { 587.3f, 880f, 1174.7f, 1480f }, 0.058f, WaveType.Pulse25, 0.48f);

        // 9. Uzay Meteoru Uyarı: kısa çift radar "bip-bip"
        sfxMeteorWarning = CreateArpeggio("sfx_meteor_warn", new float[] { 1396.9f, 0f, 1396.9f }, 0.055f, WaveType.Pulse25, 0.40f);

        // 10. Meteor Çarpışma / Patlama: 8-bit taş parçalanma
        sfxMeteorHit = CreateExplosionClip();

        // 11. Gökyüzü Evre Geçişi: neşeli 4 nota yükselme melodisi
        sfxStageTransition = CreateArpeggio("sfx_stage_up", new float[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.075f, WaveType.Triangle, 0.60f);

        // 12. Mağaza Satın Alma / Kilit Açma: 5 notalı zafer arpeji
        sfxShopPurchase = CreateArpeggio("sfx_shop_buy", new float[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f }, 0.068f, WaveType.Pulse25, 0.50f);

        // 13. Yetersiz Coin / Hata: kısa alçalan "bzz-bop"
        sfxErrorBuzz = CreateArpeggio("sfx_error_buzz", new float[] { 240f, 175f }, 0.095f, WaveType.Pulse50, 0.45f);

        // 14. 1v1 Eşleşme Bulundu: heyecanlı arena başlangıç çanı
        sfxMatchFound = CreateArpeggio("sfx_match_found", new float[] { 659.25f, 783.99f, 1046.5f, 1318.5f }, 0.072f, WaveType.Pulse25, 0.50f);
    }

    private enum WaveType { Pulse25, Pulse50, Triangle }

    private static float EvalWave(float phase, WaveType type)
    {
        float p = phase - Mathf.Floor(phase);
        switch (type)
        {
            case WaveType.Pulse25: return p < 0.25f ? 1f : -1f;
            case WaveType.Pulse50: return p < 0.50f ? 1f : -1f;
            default: return 1f - 4f * Mathf.Abs(p - 0.5f);
        }
    }

    private static AudioClip CreateToneSweep(string clipName, float duration, float startHz, float endHz, WaveType wave, float amp)
    {
        int count = Mathf.Max(64, Mathf.RoundToInt(duration * SampleRate));
        float[] data = new float[count];
        float phase = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float freq = Mathf.Lerp(startHz, endHz, t * t);
            phase += freq / SampleRate;

            float env = Mathf.Sin(Mathf.Min(1f, t * 14f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - t, 1.35f);
            data[i] = EvalWave(phase, wave) * env * amp;
        }

        AudioClip clip = AudioClip.Create(clipName, count, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateArpeggio(string clipName, float[] notesHz, float noteDur, WaveType wave, float amp)
    {
        int samplesPerNote = Mathf.Max(64, Mathf.RoundToInt(noteDur * SampleRate));
        int total = samplesPerNote * notesHz.Length;
        float[] data = new float[total];
        float phase = 0f;

        for (int n = 0; n < notesHz.Length; n++)
        {
            float freq = notesHz[n];
            int offset = n * samplesPerNote;
            for (int i = 0; i < samplesPerNote; i++)
            {
                if (freq <= 1f)
                {
                    data[offset + i] = 0f;
                    continue;
                }
                float t = (float)i / samplesPerNote;
                phase += freq / SampleRate;
                float attack = Mathf.Clamp01(t * 18f);
                float decay = Mathf.Pow(1f - t, 0.85f);
                data[offset + i] = EvalWave(phase, wave) * attack * decay * amp;
            }
        }

        AudioClip clip = AudioClip.Create(clipName, total, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>
    /// Tam roket süresi (3.20 sn) boyunca süren 3 aşamalı Retro Kawaii 8-bit chiptune roket sesi:
    /// 1) 0.00-0.32 sn: Yükselen 8-bit ateşleme arpeji + patlama
    /// 2) 0.32-2.68 sn: NES tarzı stepped-LFSR itki gürültüsü + üçgen alt motor + neşeli kawaii 8-bit yükseliş parıltısı
    /// 3) 2.68-3.20 sn: Güç kesme / iniş hazırlığı inişli pitch süzülmesi
    /// </summary>
    private static AudioClip CreateRocketClip()
    {
        const float duration = 3.20f;
        int count = Mathf.RoundToInt(duration * SampleRate);
        float[] data = new float[count];

        float arpPhase = 0f;
        float subPhase = 0f;
        float powerDownPhase = 0f;
        uint rng = 2463534242u;
        float heldNoise = 0f;
        float noiseLp = 0f;
        int noiseStep = 0;

        float[] ignitionNotes = { 523.25f, 659.25f, 783.99f, 1046.50f, 1318.51f }; // C5 E5 G5 C6 E6
        float[] cruiseArp = { 783.99f, 1046.50f, 1318.51f, 1567.98f };             // G5 C6 E6 G6

        for (int i = 0; i < count; i++)
        {
            float sec = (float)i / SampleRate;
            float sample = 0f;

            // NES tarzı stepped (bit-crushed) LFSR roket itki gürültüsü (süre boyunca dinamik ritimle)
            int holdLen = sec < 0.32f ? 9 : (sec < 2.68f ? 12 : Mathf.RoundToInt(Mathf.Lerp(12f, 28f, (sec - 2.68f) / 0.52f)));
            if (++noiseStep >= holdLen)
            {
                noiseStep = 0;
                rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                heldNoise = ((rng & 0xFFFF) / 32768f) - 1f;
            }
            float lpRate = sec < 0.32f ? 0.24f : (sec < 2.68f ? 0.14f : 0.09f);
            noiseLp = Mathf.Lerp(noiseLp, heldNoise, lpRate);

            // Organik 8-bit türbin titreşimi (flutter)
            float flutter = 0.80f + 0.20f * Mathf.Sin(sec * Mathf.PI * 2f * 16f);

            if (sec < 0.32f)
            {
                // AŞAMA 1: Ateşleme & Kalkış Arpeji
                float p = sec / 0.32f;
                int idx = Mathf.Min(ignitionNotes.Length - 1, Mathf.FloorToInt(p * ignitionNotes.Length));
                float noteFreq = ignitionNotes[idx];
                arpPhase += noteFreq / SampleRate;

                float attack = Mathf.Clamp01(sec / 0.018f);
                float burstEnv = Mathf.Lerp(1.15f, 0.72f, p);
                float subFreq = Mathf.Lerp(90f, 145f, p);
                subPhase += subFreq / SampleRate;

                float lead = EvalWave(arpPhase, WaveType.Pulse25) * 0.34f;
                float sub = EvalWave(subPhase, WaveType.Triangle) * 0.30f;
                float thrust = noiseLp * 0.48f * burstEnv;
                sample = (lead + sub + thrust) * attack;
            }
            else if (sec < 2.68f)
            {
                // AŞAMA 2: Tam Gaz 8-bit Roket İtkisi + Neşeli Yükseliş Parıltısı
                float c = (sec - 0.32f) / (2.68f - 0.32f);
                float pitchLift = Mathf.Lerp(1.00f, 1.18f, c);

                // Alt üçgen motor uğultusu (112-135 Hz)
                float subFreq = (112f + 16f * Mathf.Sin(sec * 18f)) * pitchLift;
                subPhase += subFreq / SampleRate;
                float sub = EvalWave(subPhase, WaveType.Triangle) * 0.25f * flutter;

                // Hafif kawaii 8-bit yıldız/hız arpeji (saniyede 15 nota, kulağı yormayan dengeli seviye)
                float arpTick = sec * 15f;
                int noteIdx = Mathf.FloorToInt(arpTick) % cruiseArp.Length;
                float noteFrac = arpTick - Mathf.Floor(arpTick);
                float noteEnv = Mathf.Clamp01(noteFrac * 10f) * Mathf.Pow(1f - noteFrac, 1.25f);
                arpPhase += (cruiseArp[noteIdx] * pitchLift) / SampleRate;
                float shimmer = EvalWave(arpPhase, WaveType.Pulse25) * 0.14f * noteEnv;

                // Sıcak NES roket itki sesi
                float thrust = noiseLp * 0.38f * flutter;
                sample = sub + shimmer + thrust;
            }
            else
            {
                // AŞAMA 3: Güç Kesme & Süzülerek İniş Sinyali (2.68 - 3.20 sn)
                float d = Mathf.Clamp01((sec - 2.68f) / (duration - 2.68f));
                float fade = Mathf.Pow(1f - d, 1.35f);

                float downFreq = Mathf.Lerp(820f, 195f, d * d);
                powerDownPhase += downFreq / SampleRate;
                float subFreq = Mathf.Lerp(130f, 65f, d);
                subPhase += subFreq / SampleRate;

                float sputter = 0.72f + 0.28f * Mathf.Sin(sec * Mathf.PI * 2f * 22f);
                float downTone = EvalWave(powerDownPhase, WaveType.Pulse25) * 0.24f;
                float sub = EvalWave(subPhase, WaveType.Triangle) * 0.20f;
                float thrust = noiseLp * 0.30f * sputter;
                sample = (downTone + sub + thrust) * fade;
            }

            data[i] = Mathf.Clamp(sample * 0.85f, -0.95f, 0.95f);
        }

        AudioClip clip = AudioClip.Create("sfx_rocket_launch_8bit_full", count, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateShortRocketClip()
    {
        float duration = 0.50f;
        int count = Mathf.RoundToInt(duration * SampleRate);
        float[] data = new float[count];
        float phase = 0f;
        uint rng = 123456789u;
        float noiseLp = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float freq = Mathf.Lerp(280f, 1280f, t);
            phase += freq / SampleRate;

            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            float rawNoise = ((rng & 0xFFFF) / 32768f) - 1f;
            noiseLp = Mathf.Lerp(noiseLp, rawNoise, 0.15f);

            float env = Mathf.Clamp01(t * 14f) * Mathf.Pow(1f - t, 1.0f);
            float tone = EvalWave(phase, WaveType.Pulse25) * 0.30f;
            data[i] = (tone + noiseLp * 0.36f) * env;
        }

        AudioClip clip = AudioClip.Create("sfx_rocket_opponent", count, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateShieldBreakClip()
    {
        float duration = 0.28f;
        int count = Mathf.RoundToInt(duration * SampleRate);
        float[] data = new float[count];
        float phase = 0f;
        uint rng = 135792468u;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            float freq = Mathf.Lerp(1480f, 340f, t);
            phase += freq / SampleRate;

            rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
            float n = (((rng & 0xFFFF) / 32768f) - 1f) * (t < 0.25f ? 0.35f : 0.10f);

            float env = Mathf.Pow(1f - t, 1.15f);
            data[i] = (EvalWave(phase, WaveType.Pulse25) * 0.42f + n) * env;
        }

        AudioClip clip = AudioClip.Create("sfx_shield_break", count, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static AudioClip CreateExplosionClip()
    {
        float duration = 0.24f;
        int count = Mathf.RoundToInt(duration * SampleRate);
        float[] data = new float[count];
        uint rng = 987654321u;
        float held = 0f;
        int step = 0;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;
            int crushRate = Mathf.RoundToInt(Mathf.Lerp(4f, 22f, t));
            if (++step >= crushRate)
            {
                step = 0;
                rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                held = ((rng & 0xFFFF) / 32768f) - 1f;
            }
            float env = Mathf.Pow(1f - t, 1.4f);
            data[i] = held * env * 0.55f;
        }

        AudioClip clip = AudioClip.Create("sfx_meteor_hit", count, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
