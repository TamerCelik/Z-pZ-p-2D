using UnityEngine;

/// <summary>
/// Platformların dengeli, erişilebilir ve asla üst üste binmeyecek şekilde
/// dinamik olarak üretilmesini sağlayan spawner sınıfı.
/// </summary>
public class PlatformSpawner : MonoBehaviour
{
    [Header("Genel / Yedek Platform Prefabları")]
    public GameObject[] platformPrefabs;

    [Header("Döngüye Göre Platform Prefabları (Sabah / Öğle / Akşam / Gece / Uzay)")]
    [Tooltip("0 - 280 skor arası Sabah (Çimenli & Papatyalı) platformları")]
    public GameObject[] sabahPrefabs;
    [Tooltip("280 - 520 skor arası Öğle (Altın Çayır & Bal Köprü) platformları")]
    public GameObject[] oglePrefabs;
    [Tooltip("520 - 760 skor arası Akşam / Gün Batımı (Pembe Bulut & Kehribar) platformları")]
    public GameObject[] aksamPrefabs;
    [Tooltip("760 - 1200 skor arası Gece (Parlayan Mantarlı Ay Taşı & Gece Bulutu) platformları")]
    public GameObject[] gecePrefabs;
    [Tooltip("1200+ skor Uzay & Galaksi (Nebula Kristal & Yıldız Geçidi) platformları")]
    public GameObject[] uzayPrefabs;

    private SkyCycleManager skyCycleManager;

    [Header("Mesafe Ayarları (Çakışmayı Önleyen Güvenli Aralık)")]
    [Tooltip("Platformlar arası minimum dikey mesafe (üst üste binmeyi engeller)")]
    public float minDistance = 1.6f;

    [Tooltip("Platformlar arası maksimum dikey mesafe (ulaşılabilir zıplama sınırı)")]
    public float maxDistance = 2.1f;

    [Tooltip("Ekranın sağ ve sol kenar sınırları (Ekran boyutuna göre otomatik ayarlanır)")]
    public float xLimit = 2.0f;

    [Header("Yatay Dağılım ve Ayrım")]
    [Tooltip("Platformların yatayda birbirinden en az ne kadar uzakta olması gerektiği")]
    public float minHorizontalStep = 1.0f;

    [Tooltip("Platformların yatayda bir sonraki adımda maksimum sapma mesafesi")]
    public float maxHorizontalStep = 2.2f;

    [Header("Dinamik Zorluk (Hareketli Platformlar)")]
    [Tooltip("Oyun başında hareketli platform şansı (%10)")]
    public float baslangicHareketSans = 0.10f;
    [Tooltip("1000 puanda ulaşılan maksimum hareketli platform şansı (%60)")]
    public float maksimumHareketSans = 0.60f;

    [Header("Özel Platform Çeşitleri (Trambolin & Kırılan)")]
    [Tooltip("Platform üzerinde trambolin/yay belirme şansı (%15)")]
    [Range(0f, 1f)]
    public float springSpawnChance = 0.15f;

    [Tooltip("Kırılan/çatlak platform çıkma şansı (%20)")]
    [Range(0f, 1f)]
    public float breakableSpawnChance = 0.20f;

    [Tooltip("Trambolin boşta durma sprite'ı")]
    public Sprite trampolineIdleSprite;

    [Tooltip("Trambolin zıplama sprite'ı")]
    public Sprite trampolineJumpSprite;

    [Tooltip("Kırılan platform çatlak sprite'ı (opsiyonel)")]
    public Sprite breakableHitSprite;

    [Tooltip("Kırılan platform parçalanma sprite'ı (opsiyonel)")]
    public Sprite breakableBrokenSprite;

    private bool lastWasBreakable = false;

    [Header("Nadir Can İkonu (1000+ Skor Ödülü)")]
    [Tooltip("Can ikonu sprite'ı")]
    public Sprite heartSprite;
    [Range(0f, 1f)]
    [Tooltip("1000 skordan sonra platformda can çıkma olasılığı (%1.5)")]
    public float heartSpawnChance = 0.015f;
    [Tooltip("İki can arasında minimum platform sayısı")]
    public int minPlatformsBetweenHearts = 20;
    private int platformsSinceLastHeart = 20;

    private GameObject lastSpawnedPlatform;
    private GameObject firstSpawnedPlatform;
    private bool hasSpawnedFirstPlatform = false;
    private float nextSpawnDistance = 1.7f;
    private int consecutiveSameSideCount = 0;
    private float lastDirection = 0f;
    private System.Random duelLayoutRng;
    private System.Random duelItemRng;
    private int spawnedPlatformCounter = 0;

    private float NextItemValue()
    {
        if (MultiplayerManager.IsDuelActive && duelItemRng != null)
            return (float)duelItemRng.NextDouble();
        return Random.value;
    }

    private float NextItemRange(float min, float max)
    {
        if (MultiplayerManager.IsDuelActive && duelItemRng != null)
            return min + (float)duelItemRng.NextDouble() * (max - min);
        return Random.Range(min, max);
    }

    private float NextLayoutValue()
    {
        if (MultiplayerManager.IsDuelActive && duelLayoutRng != null)
            return (float)duelLayoutRng.NextDouble();
        return Random.value;
    }

    private float NextLayoutRange(float min, float max)
    {
        if (MultiplayerManager.IsDuelActive && duelLayoutRng != null)
            return min + (float)duelLayoutRng.NextDouble() * (max - min);
        return Random.Range(min, max);
    }

    private int NextLayoutInt(int min, int maxExclusive)
    {
        if (MultiplayerManager.IsDuelActive && duelLayoutRng != null)
            return duelLayoutRng.Next(min, maxExclusive);
        return Random.Range(min, maxExclusive);
    }

    void Start()
    {
        EnsureFirstPlatformSpawned();
    }

    /// <summary>
    /// Oyun başında ilk platformun yalnızca bir kez üretilmesini garantiler ve referansını döndürür.
    /// GameManager.Start veya PlatformSpawner.Start hangisi önce çalışırsa çalışsın güvenle çağrılabilir.
    /// </summary>
    public GameObject EnsureFirstPlatformSpawned()
    {
        if (hasSpawnedFirstPlatform)
        {
            return firstSpawnedPlatform;
        }

        if (MultiplayerManager.IsDuelActive && MultiplayerManager.Instance != null)
        {
            int seed = MultiplayerManager.Instance.SharedSeed;
            duelLayoutRng = new System.Random(seed);
            duelItemRng = new System.Random(seed ^ 0x5A3C7E19);
            spawnedPlatformCounter = 0;
        }
        else
        {
            duelLayoutRng = null;
            duelItemRng = null;
            spawnedPlatformCounter = 0;
        }

        if (skyCycleManager == null)
        {
            skyCycleManager = Object.FindAnyObjectByType<SkyCycleManager>();
        }

        CalculateLimits();
        nextSpawnDistance = NextLayoutRange(minDistance, maxDistance);
        SpawnPlatform(isFirstPlatform: true);
        firstSpawnedPlatform = lastSpawnedPlatform;
        hasSpawnedFirstPlatform = true;
        return firstSpawnedPlatform;
    }

    /// <summary>
    /// Ekranın en-boy oranına göre platformların geniş ve güvenli sınırlarını hesaplar.
    /// </summary>
    private void CalculateLimits()
    {
        if (MultiplayerManager.IsDuelActive)
        {
            // Farklı ekran oranlı iki telefonda platform X konumlarının birebir aynı olması için sabit güvenli sınır
            xLimit = 1.55f;
            return;
        }

        Camera cam = Camera.main;
        if (cam != null)
        {
            float camHalfWidth = cam.orthographicSize * cam.aspect;
            // Platform yarım genişliği payı düşülerek TAMAMI ekranda kalacak şekilde sınır
            xLimit = Mathf.Clamp(camHalfWidth - 0.75f, 1.2f, 2.3f);
        }
    }

    void Update()
    {
        if (lastSpawnedPlatform == null ||
            transform.position.y - lastSpawnedPlatform.transform.position.y >= nextSpawnDistance)
        {
            SpawnPlatform();
        }
    }

    void SpawnPlatform(bool isFirstPlatform = false)
    {
        CalculateLimits();

        float chosenX = 0f;
        bool foundSafePosition = false;

        // Doğal ve Çeşitli Konumlandırma (Monoton Çaprazlığı Önler):
        // Bazen düz tırmanış, bazen orta şerit, bazen hafif adımlar, bazen geniş geçişler
        if (lastSpawnedPlatform != null)
        {
            float prevX = lastSpawnedPlatform.transform.position.x;
            
            PlatformMovement prevPm = lastSpawnedPlatform.GetComponent<PlatformMovement>();
            float movingMargin = (prevPm != null && prevPm.isMovingHorizontal) ? prevPm.horizontalDistance : 0f;

            for (int attempt = 0; attempt < 12; attempt++)
            {
                float candidateX = 0f;
                // Formasyon Tipleri:
                // 0: Düz / Hafif kayık tırmanış (çaprazlığı kesin olarak kırar!)
                // 1: Orta hat (ekranın merkezine dönüş)
                // 2: Dengeli yatay adım (rastgele sol ya da sağ)
                // 3: Çapraz atlayış (ters tarafa geçiş)
                int patternType = NextLayoutInt(0, 4);

                // Eğer son 2 platform üst üste aynı kenardaysa 3. platformu ortaya veya ters tarafa yönlendir
                if (consecutiveSameSideCount >= 2)
                {
                    patternType = (NextLayoutValue() > 0.4f) ? 1 : 3;
                }

                switch (patternType)
                {
                    case 0: // Düz tırmanış / minik sapma (-0.55f ile +0.55f arası)
                        candidateX = prevX + NextLayoutRange(-0.55f, 0.55f);
                        break;
                    case 1: // Ekran ortası (-0.45f ile +0.45f)
                        candidateX = NextLayoutRange(-0.45f, 0.45f);
                        break;
                    case 2: // Orta boy adım (rastgele sağ veya sol)
                        float stepDir = (NextLayoutValue() > 0.5f) ? 1f : -1f;
                        candidateX = prevX + (NextLayoutRange(0.85f + movingMargin, 1.55f) * stepDir);
                        break;
                    case 3: // Geniş geçiş (karşı tarafa)
                    default:
                        float crossDir = (prevX >= 0) ? -1f : 1f;
                        candidateX = prevX + (NextLayoutRange(1.35f + movingMargin, maxHorizontalStep) * crossDir);
                        break;
                }

                // Sınır dışına taşarsa duvardan içeriye doğru sektir
                if (candidateX > xLimit)
                {
                    candidateX = xLimit - (candidateX - xLimit);
                }
                else if (candidateX < -xLimit)
                {
                    candidateX = -xLimit + (-xLimit - candidateX);
                }

                candidateX = Mathf.Clamp(candidateX, -xLimit, xLimit);

                // Düello modunda her iki cihazda RNG sırasının %100 aynı kalması için fizik sorgusundan bağımsız deterministik seç;
                // tek oyunculuda ise platform çakışma kontrolünü koru.
                if (MultiplayerManager.IsDuelActive && duelLayoutRng != null)
                {
                    chosenX = candidateX;
                    foundSafePosition = true;
                    break;
                }

                // Fiziksel çakışma kontrolü (sadece platform katmanı 1<<6 ile kontrol et ki zıplayan karakter bozmasın)
                Collider2D hit = Physics2D.OverlapBox(new Vector2(candidateX, transform.position.y), new Vector2(2.1f, 1.2f), 0f, 1 << 6);
                if (hit == null)
                {
                    chosenX = candidateX;
                    foundSafePosition = true;
                    break;
                }
            }
        }

        // Eğer hiçbir güvenli konum bulunamazsa dengeli rastgele dağıt
        if (!foundSafePosition)
        {
            float[] possibleSlots = new float[] { -xLimit * 0.7f, 0f, xLimit * 0.7f, NextLayoutRange(-xLimit, xLimit) };
            chosenX = possibleSlots[NextLayoutInt(0, possibleSlots.Length)];
        }

        // Aynı kenarda kalma takibi (duvara sıkışmayı engeller)
        if (Mathf.Abs(chosenX) > 0.6f)
        {
            float side = Mathf.Sign(chosenX);
            if (side == lastDirection) consecutiveSameSideCount++;
            else
            {
                lastDirection = side;
                consecutiveSameSideCount = 1;
            }
        }
        else
        {
            consecutiveSameSideCount = 0;
            lastDirection = 0f;
        }

        int currentPlatformIndex = spawnedPlatformCounter++;
        bool isDuelDeterministic = MultiplayerManager.IsDuelActive && duelLayoutRng != null;
        // Ortalama 1.55 birim platform aralığında ~7.6 skor/platform ile SkyCycleManager gökyüzü evresiyle birebir hizalı kalır
        float deterministicScore = isDuelDeterministic ? (currentPlatformIndex * 7.6f) : GameManager.currentScore;

        Vector2 spawnPos = new Vector2(chosenX, transform.position.y);
        GameObject selectedPrefab = isDuelDeterministic
            ? SelectDeterministicDuelPrefab(deterministicScore)
            : SelectPlatformPrefabForCurrentCycle();
        if (selectedPrefab == null) return;

        lastSpawnedPlatform = Instantiate(selectedPrefab, spawnPos, Quaternion.identity);

        // Skor arttıkça hareketli platform oranı %10'dan %60'a kadar kademeli artar
        float progress = Mathf.Clamp01(deterministicScore / 1000f);
        float currentMovingChance = Mathf.Lerp(baslangicHareketSans, maksimumHareketSans, progress);

        PlatformMovement pm = lastSpawnedPlatform.GetComponent<PlatformMovement>();
        bool isMoving = false;
        if (pm != null)
        {
            if (isDuelDeterministic)
            {
                pm.AssignDuelDeterministicData(currentPlatformIndex, NextLayoutRange(0f, 6.28f));
            }
            else
            {
                pm.SetPlatformIndex(currentPlatformIndex);
            }

            if (!isFirstPlatform && NextLayoutValue() < currentMovingChance)
            {
                isMoving = true;
                float randomSpeed = NextLayoutRange(1.6f, 2.3f);
                float randomDist = NextLayoutRange(0.6f, 1.0f);
                pm.SetupMovement(true, randomSpeed, randomDist);
            }
        }

        // 1000 skordan sonra nadir olarak platform üzerinde can ikonu üret
        bool spawnedHeart = false;
        float itemScoreRef = isDuelDeterministic ? deterministicScore : GameManager.currentScore;
        if (!isFirstPlatform && itemScoreRef >= 1000f && platformsSinceLastHeart >= minPlatformsBetweenHearts)
        {
            if (NextItemValue() < heartSpawnChance)
            {
                SpawnHeartPickup(lastSpawnedPlatform, isDuelDeterministic ? currentPlatformIndex : -1);
                platformsSinceLastHeart = 0;
                spawnedHeart = true;
            }
            else
            {
                platformsSinceLastHeart++;
            }
        }
        else
        {
            platformsSinceLastHeart++;
        }

        // İlk doğuş platformu dışında güçlendirme (Kalkan / Roket / Kuş Ayağı) veya coin meyvesi üret
        bool spawnedPowerUp = false;
        if (!isFirstPlatform)
        {
            int duelItemId = isDuelDeterministic ? currentPlatformIndex : -1;
            spawnedPowerUp = TrySpawnPlatformPowerUp(lastSpawnedPlatform, spawnedHeart, isDuelDeterministic, itemScoreRef, duelItemId);
            TrySpawnPlatformCoin(lastSpawnedPlatform, spawnedHeart || spawnedPowerUp, isDuelDeterministic, itemScoreRef, duelItemId);
        }

        // Özel Platform Türleri Belirleme (İlk 3 platform her zaman sabit ve güvenlidir)
        if (!isFirstPlatform && currentPlatformIndex >= 3)
        {
            // 1. Kırılan Platform: İki kırılan platform üst üste gelemez, hareketli olanlar kırılan yapılmaz
            if (!isMoving && !lastWasBreakable && !spawnedHeart && !spawnedPowerUp && NextLayoutValue() < breakableSpawnChance)
            {
                MakePlatformBreakable(lastSpawnedPlatform);
                lastWasBreakable = true;
            }
            else
            {
                lastWasBreakable = false;

                // 2. Trambolin / Yay Platformu: Kırılan veya üzerinde item olan platforma konmaz
                if (!spawnedHeart && !spawnedPowerUp && NextLayoutValue() < springSpawnChance)
                {
                    SpawnTrampoline(lastSpawnedPlatform);
                }
            }
        }
        else
        {
            lastWasBreakable = false;
        }

        // Bir sonraki platform için güvenli ve rahat dikey mesafe belirle (1.6f - 2.1f)
        nextSpawnDistance = NextLayoutRange(minDistance, maxDistance);
    }

    private GameObject SelectDeterministicDuelPrefab(float deterministicScore)
    {
        if (skyCycleManager == null)
        {
            skyCycleManager = Object.FindAnyObjectByType<SkyCycleManager>();
        }

        bool loopEnabled = skyCycleManager != null && skyCycleManager.useContinuousLoop;
        float evalScore = loopEnabled ? (deterministicScore % 2000f) : deterministicScore;

        GameObject[] pool = null;
        if (evalScore < 280f) pool = HasValidItem(sabahPrefabs) ? sabahPrefabs : platformPrefabs;
        else if (evalScore < 520f) pool = HasValidItem(oglePrefabs) ? oglePrefabs : platformPrefabs;
        else if (evalScore < 760f) pool = HasValidItem(aksamPrefabs) ? aksamPrefabs : platformPrefabs;
        else if (evalScore < 1200f) pool = HasValidItem(gecePrefabs) ? gecePrefabs : platformPrefabs;
        else pool = HasValidItem(uzayPrefabs) ? uzayPrefabs : platformPrefabs;

        if (!HasValidItem(pool)) pool = platformPrefabs;
        if (!HasValidItem(pool)) return null;

        int idx = NextLayoutInt(0, pool.Length);
        if (pool[idx] != null) return pool[idx];
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i] != null) return pool[i];
        }
        return null;
    }

    /// <summary>
    /// Mevcut gökyüzü döngüsü skoruna göre Sabah / Öğle / Akşam / Gece / Uzay prefab havuzundan
    /// uygun platformu seçer (geçiş eşiklerinde yumuşak olasılık karışımı uygular).
    /// </summary>
    public GameObject SelectPlatformPrefabForCurrentCycle()
    {
        if (skyCycleManager == null)
        {
            skyCycleManager = Object.FindAnyObjectByType<SkyCycleManager>();
        }

        float cycleScore = skyCycleManager != null
            ? skyCycleManager.GetCurrentMappedScore()
            : GameManager.currentScore;

        GameObject[] primaryPool = GetPhasePool(cycleScore);
        GameObject chosen = PickRandomFromPool(primaryPool);
        if (chosen != null) return chosen;

        return PickRandomFromPool(platformPrefabs);
    }

    private GameObject[] GetPhasePool(float score)
    {
        // Geçiş bölgelerinde (±25 skor) iki evre arasında yumuşak geçiş
        if (score < 280f)
        {
            if (score > 255f && Random.value < Mathf.InverseLerp(255f, 280f, score) && HasValidItem(oglePrefabs))
                return oglePrefabs;
            return HasValidItem(sabahPrefabs) ? sabahPrefabs : platformPrefabs;
        }
        if (score < 520f)
        {
            if (score > 495f && Random.value < Mathf.InverseLerp(495f, 520f, score) && HasValidItem(aksamPrefabs))
                return aksamPrefabs;
            return HasValidItem(oglePrefabs) ? oglePrefabs : platformPrefabs;
        }
        if (score < 760f)
        {
            if (score > 735f && Random.value < Mathf.InverseLerp(735f, 760f, score) && HasValidItem(gecePrefabs))
                return gecePrefabs;
            return HasValidItem(aksamPrefabs) ? aksamPrefabs : platformPrefabs;
        }
        if (score < 1200f)
        {
            if (score > 1170f && Random.value < Mathf.InverseLerp(1170f, 1200f, score) && HasValidItem(uzayPrefabs))
                return uzayPrefabs;
            return HasValidItem(gecePrefabs) ? gecePrefabs : platformPrefabs;
        }

        // Sürekli döngü aktifse 1760-2000 şafak evresinde tekrar sabaha karışır
        if (skyCycleManager != null && skyCycleManager.useContinuousLoop && score >= 1760f)
        {
            if (Random.value < Mathf.InverseLerp(1760f, 1980f, score) && HasValidItem(sabahPrefabs))
                return sabahPrefabs;
        }

        if (HasValidItem(uzayPrefabs)) return uzayPrefabs;
        if (HasValidItem(gecePrefabs)) return gecePrefabs;
        return platformPrefabs;
    }

    private static bool HasValidItem(GameObject[] pool)
    {
        if (pool == null || pool.Length == 0) return false;
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i] != null) return true;
        }
        return false;
    }

    private static GameObject PickRandomFromPool(GameObject[] pool)
    {
        if (!HasValidItem(pool)) return null;
        for (int attempt = 0; attempt < 6; attempt++)
        {
            GameObject candidate = pool[Random.Range(0, pool.Length)];
            if (candidate != null) return candidate;
        }
        for (int i = 0; i < pool.Length; i++)
        {
            if (pool[i] != null) return pool[i];
        }
        return null;
    }

    [Header("Güçlendirmeler (Kalkan & Roket)")]
    [SerializeField] private float rocketSpawnChance = 0.036f;
    [SerializeField] private int minPlatformsBetweenRockets = 22;
    [SerializeField] private float rocketMinScore = 120f;
    private int platformsSinceLastRocket = 10;

    [SerializeField] private float shieldSpawnChance = 0.018f;
    [SerializeField] private int minPlatformsBetweenShields = 38;
    [SerializeField] private float shieldMinScore = 180f;
    private int platformsSinceLastShield = 10;

    [SerializeField] private float superFeetSpawnChance = 0.032f;
    [SerializeField] private int minPlatformsBetweenSuperFeet = 28;
    [SerializeField] private float superFeetMinScore = 120f;
    private int platformsSinceLastSuperFeet = 10;

    private bool TrySpawnPlatformPowerUp(GameObject platform, bool platformHasHeart, bool isDuelDeterministic, float effectiveScore, int duelItemId)
    {
        if (platform == null || platformHasHeart)
        {
            platformsSinceLastRocket++;
            platformsSinceLastShield++;
            platformsSinceLastSuperFeet++;
            return false;
        }

        // Düello modunda iki cihazda birebir aynı güçlendirmelerin doğması için yerel aktif güçlendirme durumuna bakılmaz!
        bool isRocketBoosting = !isDuelDeterministic && GameManager.Instance != null && GameManager.Instance.IsRocketBoosting;
        bool playerHasShield = !isDuelDeterministic && GameManager.Instance != null && GameManager.Instance.HasShield;
        bool hasSuperFeet = !isDuelDeterministic && GameManager.Instance != null && GameManager.Instance.IsSuperFeetActive;

        // 1. Kuş Ayağı (2 Platform Zıplama + İçinden Geçme)
        if (!hasSuperFeet
            && effectiveScore >= superFeetMinScore
            && platformsSinceLastSuperFeet >= minPlatformsBetweenSuperFeet
            && NextItemValue() < superFeetSpawnChance)
        {
            platformsSinceLastSuperFeet = 0;
            platformsSinceLastRocket++;
            platformsSinceLastShield++;
            SpawnPowerUpOnPlatform(platform, PowerUpType.SuperFeet, duelItemId);
            return true;
        }
        platformsSinceLastSuperFeet++;

        // 2. Roket kontrolü
        if (!isRocketBoosting
            && effectiveScore >= rocketMinScore
            && platformsSinceLastRocket >= minPlatformsBetweenRockets
            && NextItemValue() < rocketSpawnChance)
        {
            platformsSinceLastRocket = 0;
            platformsSinceLastShield++;
            SpawnPowerUpOnPlatform(platform, PowerUpType.Rocket, duelItemId);
            return true;
        }
        platformsSinceLastRocket++;

        // 3. Kalkan kontrolü
        if (!playerHasShield
            && effectiveScore >= shieldMinScore
            && platformsSinceLastShield >= minPlatformsBetweenShields
            && NextItemValue() < shieldSpawnChance)
        {
            platformsSinceLastShield = 0;
            SpawnPowerUpOnPlatform(platform, PowerUpType.Shield, duelItemId);
            return true;
        }
        platformsSinceLastShield++;

        return false;
    }

    private void SpawnPowerUpOnPlatform(GameObject platform, PowerUpType chosenType, int duelItemId)
    {
        Vector3 pScale = platform.transform.lossyScale;
        float worldX = NextItemRange(-0.26f, 0.26f);
        float worldY = 0.72f;

        if (duelItemId >= 0 && MultiplayerManager.Instance != null && MultiplayerManager.Instance.IsDuelItemCollected(duelItemId))
        {
            return;
        }

        Vector3 localOffset = new Vector3(
            worldX / Mathf.Max(0.01f, Mathf.Abs(pScale.x)),
            worldY / Mathf.Max(0.01f, Mathf.Abs(pScale.y)),
            0f);

        string goName = chosenType == PowerUpType.Shield
            ? "PowerUp_Shield"
            : (chosenType == PowerUpType.SuperFeet ? "PowerUp_SuperFeet" : "PowerUp_Rocket");
        GameObject puObj = new GameObject(goName);
        PowerUpPickup pickup = puObj.AddComponent<PowerUpPickup>();
        pickup.DuelItemId = duelItemId;
        pickup.Configure(chosenType, platform.transform, localOffset);

        if (duelItemId >= 0 && MultiplayerManager.Instance != null)
        {
            MultiplayerManager.Instance.RegisterDuelItem(duelItemId, puObj);
        }
    }

    [Header("Coin Meyve Ayarları")]
    [SerializeField] private float coinSpawnChance = 0.25f;
    [SerializeField] private int minPlatformsBetweenCoins = 6;
    [SerializeField] private float rareFruitScoreThreshold = 1000f;
    [SerializeField] private float rareFruitChance = 0.14f;
    private int platformsSinceLastCoin = 3;

    private void TrySpawnPlatformCoin(GameObject platform, bool platformHasHeart, bool isDuelDeterministic, float effectiveScore, int duelItemId)
    {
        if (platform == null || platformHasHeart)
        {
            platformsSinceLastCoin++;
            return;
        }

        if (platformsSinceLastCoin < minPlatformsBetweenCoins)
        {
            platformsSinceLastCoin++;
            return;
        }

        if (NextItemValue() >= coinSpawnChance)
        {
            platformsSinceLastCoin++;
            return;
        }

        platformsSinceLastCoin = 0;

        bool isRare = effectiveScore >= rareFruitScoreThreshold && NextItemValue() < rareFruitChance;
        int value = isRare ? 3 : 1;

        // %40 olasılıkla risk-ödül konumu: kenara kaydırılmış ve biraz daha yüksekte
        bool riskReward = NextItemValue() < 0.40f;
        float worldX = riskReward
            ? (NextItemValue() < 0.5f ? -1f : 1f) * NextItemRange(0.28f, 0.46f)
            : NextItemRange(-0.32f, 0.32f);
        float worldY = riskReward
            ? NextItemRange(0.88f, 1.12f)
            : NextItemRange(0.62f, 0.78f);

        if (duelItemId >= 0 && MultiplayerManager.Instance != null && MultiplayerManager.Instance.IsDuelItemCollected(duelItemId))
        {
            return;
        }

        Vector3 pScale = platform.transform.lossyScale;
        Vector3 localOffset = new Vector3(
            worldX / Mathf.Max(0.01f, Mathf.Abs(pScale.x)),
            worldY / Mathf.Max(0.01f, Mathf.Abs(pScale.y)),
            0f);

        GameObject coinGo = new GameObject(isRare ? "Coin_Pineapple_3" : "Coin_Cherries_1");
        CoinPickup pickup = coinGo.AddComponent<CoinPickup>();
        pickup.DuelItemId = duelItemId;
        pickup.Configure(value, isRare, platform.transform, localOffset);

        if (duelItemId >= 0 && MultiplayerManager.Instance != null)
        {
            MultiplayerManager.Instance.RegisterDuelItem(duelItemId, coinGo);
        }
    }

    /// <summary>
    /// Platformun üzerine toplanabilir bir can ikonu yerleştirir.
    /// </summary>
    void SpawnHeartPickup(GameObject platform, int duelItemId)
    {
        if (duelItemId >= 0 && MultiplayerManager.Instance != null && MultiplayerManager.Instance.IsDuelItemCollected(duelItemId))
        {
            return;
        }

        GameObject heartObj = new GameObject("HealthPickup");
        heartObj.transform.position = new Vector3(platform.transform.position.x, platform.transform.position.y + 0.65f, 0f);

        SpriteRenderer sr = heartObj.AddComponent<SpriteRenderer>();
        if (heartSprite != null)
        {
            sr.sprite = heartSprite;
        }
        sr.sortingOrder = 5;
        heartObj.transform.localScale = new Vector3(0.55f, 0.55f, 1f);

        CircleCollider2D col = heartObj.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.5f;

        HealthPickup hp = heartObj.AddComponent<HealthPickup>();
        hp.DuelItemId = duelItemId;

        heartObj.transform.SetParent(platform.transform);

        if (duelItemId >= 0 && MultiplayerManager.Instance != null)
        {
            MultiplayerManager.Instance.RegisterDuelItem(duelItemId, heartObj);
        }
    }

    /// <summary>
    /// Platformu kırılan / çatlak platform haline getirir.
    /// Karakter bastığında hafif titrer ve kısa süre sonra kırılarak düşer.
    /// </summary>
    void MakePlatformBreakable(GameObject platform)
    {
        if (platform == null) return;

        BreakablePlatform bp = platform.AddComponent<BreakablePlatform>();
        bp.brokenSprite = breakableBrokenSprite;

        SpriteRenderer sr = platform.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            if (breakableHitSprite != null)
            {
                sr.sprite = breakableHitSprite;
            }
            else
            {
                // Görsel olarak oyuncunun kırılabilir olduğunu anlayabilmesi için sıcak çatlak/ahşap tonu
                sr.color = new Color(1f, 0.78f, 0.65f, 1f);
            }
        }
    }

    /// <summary>
    /// Platformun üzerine trambolin / yay yerleştirir.
    /// Karakter üzerine bastığında süper zıplama ile fırlar.
    /// </summary>
    void SpawnTrampoline(GameObject platform)
    {
        if (platform == null) return;

        GameObject trampObj = new GameObject("Trampoline");

        // Platformun üst yüzeyini hesapla
        Collider2D col = platform.GetComponent<Collider2D>();
        float surfaceY = (col != null) ? col.bounds.max.y : (platform.transform.position.y + 0.35f);

        // Platformun tam ortasında ve üst yüzeyinde dursun
        trampObj.transform.position = new Vector3(platform.transform.position.x, surfaceY + 0.15f, 0f);

        SpriteRenderer sr = trampObj.AddComponent<SpriteRenderer>();
        if (trampolineIdleSprite != null)
        {
            sr.sprite = trampolineIdleSprite;
        }
        sr.sortingOrder = 4; // Platformun üstünde net görünsün

        // Trambolin bileşeni
        SpringTrampoline spring = trampObj.AddComponent<SpringTrampoline>();
        spring.idleSprite = trampolineIdleSprite;
        spring.jumpSprite = trampolineJumpSprite;
        spring.bounceMultiplier = 1.95f;

        // Tetikleyici (Trigger) Collider
        BoxCollider2D boxCol = trampObj.AddComponent<BoxCollider2D>();
        boxCol.isTrigger = true;
        boxCol.size = new Vector2(0.28f, 0.22f);
        boxCol.offset = new Vector2(0f, 0.05f);

        // Trambolini platforma bağla (Platform hareket ederse onunla gitsin)
        trampObj.transform.SetParent(platform.transform, true);

        // Dünyada uygun boyutta görünmesi için (~0.65 birim genişlik)
        Vector3 parentScale = platform.transform.lossyScale;
        float targetWidth = 0.65f;
        float targetHeight = 0.65f;
        trampObj.transform.localScale = new Vector3(
            targetWidth / Mathf.Max(0.01f, Mathf.Abs(parentScale.x)),
            targetHeight / Mathf.Max(0.01f, Mathf.Abs(parentScale.y)),
            1f
        );
    }
}
