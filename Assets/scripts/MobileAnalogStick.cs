using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Analog kontrol modu (ControlMode == 2) için sol altta yer alan kawaii piksel-art dairesel analog çubuk.
/// - Sadece sağa ve sola yatay hareketi kontrol eder (zıplama sağ alttaki pembe zıplama tuşuyla yapılır).
/// </summary>
public class MobileAnalogStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("Analog Ayarları")]
    public float maxRadius = 40f;
    public float horizontalDeadZone = 0.08f;
    public float fullSpeedThreshold = 0.65f;
    public float returnSmoothSpeed = 18f;

    private RectTransform touchZoneRect;
    private RectTransform ringRect;
    private RectTransform knobRect;
    private Image ringImage;
    private Image knobImage;

    private PlayerController player;
    private bool isDragging = false;
    private int activePointerId = -999;
    private Vector2 currentKnobPos = Vector2.zero;
    private float normalizedX = 0f;

    private static Sprite cachedRingSprite;
    private static Sprite cachedKnobSprite;

    public static Sprite LoadCrispPixelUISprite(string resourcePath)
    {
        Sprite sp = Resources.Load<Sprite>(resourcePath);
        if (sp != null)
        {
            if (sp.texture != null) sp.texture.filterMode = FilterMode.Point;
            return sp;
        }

        Texture2D tex = Resources.Load<Texture2D>(resourcePath);
        if (tex != null)
        {
            tex.filterMode = FilterMode.Point;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
        return null;
    }

    public static MobileAnalogStick CreateUnderCanvas(Transform canvasTransform, int desiredSiblingIndex)
    {
        GameObject rootObj = new GameObject("MobileAnalogStickRoot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        rootObj.transform.SetParent(canvasTransform, false);
        if (desiredSiblingIndex >= 0 && desiredSiblingIndex < canvasTransform.childCount)
        {
            rootObj.transform.SetSiblingIndex(desiredSiblingIndex);
        }

        // Parmağın rahatça yakalaması için geniş görünmez dokunma alanı (sol altta başparmak hizasında)
        RectTransform rootRt = rootObj.GetComponent<RectTransform>();
        rootRt.anchorMin = new Vector2(0f, 0f);
        rootRt.anchorMax = new Vector2(0f, 0f);
        rootRt.pivot = new Vector2(0.5f, 0.5f);
        rootRt.anchoredPosition = new Vector2(94f, 92f);
        rootRt.sizeDelta = new Vector2(192f, 186f);

        Image hitImg = rootObj.GetComponent<Image>();
        hitImg.color = new Color(0f, 0f, 0f, 0f);
        hitImg.raycastTarget = true;

        // Dış kawaii lavanta piksel halka (1. referans görsel)
        GameObject ringObj = new GameObject("AnalogOuterRing", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        ringObj.transform.SetParent(rootObj.transform, false);
        RectTransform ringRt = ringObj.GetComponent<RectTransform>();
        ringRt.anchorMin = new Vector2(0.5f, 0.5f);
        ringRt.anchorMax = new Vector2(0.5f, 0.5f);
        ringRt.pivot = new Vector2(0.5f, 0.5f);
        ringRt.anchoredPosition = Vector2.zero;
        ringRt.sizeDelta = new Vector2(148f, 148f);

        Image rImg = ringObj.GetComponent<Image>();
        rImg.sprite = GetOrCreateRingSprite();
        rImg.preserveAspect = true;
        rImg.raycastTarget = false;
        rImg.color = new Color(1f, 1f, 1f, 0.94f);

        // İç parlak pembe piksel analog topuzu (1. referans görsel)
        GameObject knobObj = new GameObject("AnalogThumbKnob", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        knobObj.transform.SetParent(ringObj.transform, false);
        RectTransform knobRt = knobObj.GetComponent<RectTransform>();
        knobRt.anchorMin = new Vector2(0.5f, 0.5f);
        knobRt.anchorMax = new Vector2(0.5f, 0.5f);
        knobRt.pivot = new Vector2(0.5f, 0.5f);
        knobRt.anchoredPosition = Vector2.zero;
        knobRt.sizeDelta = new Vector2(72f, 72f);

        Image kImg = knobObj.GetComponent<Image>();
        kImg.sprite = GetOrCreateKnobSprite();
        kImg.preserveAspect = true;
        kImg.raycastTarget = false;
        kImg.color = Color.white;

        MobileAnalogStick stick = rootObj.AddComponent<MobileAnalogStick>();
        stick.touchZoneRect = rootRt;
        stick.ringRect = ringRt;
        stick.knobRect = knobRt;
        stick.ringImage = rImg;
        stick.knobImage = kImg;
        return stick;
    }

    private void EnsurePlayer()
    {
        if (player == null)
        {
            player = Object.FindFirstObjectByType<PlayerController>();
        }
    }

    private void OnDisable()
    {
        ResetStickImmediate();
    }

    public void ResetStickImmediate()
    {
        isDragging = false;
        activePointerId = -999;
        currentKnobPos = Vector2.zero;
        normalizedX = 0f;

        if (knobRect != null) knobRect.anchoredPosition = Vector2.zero;
        if (ringImage != null) ringImage.color = new Color(1f, 1f, 1f, 0.94f);

        if (player != null)
        {
            player.SetMobileMoveInput(0f);
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        EnsurePlayer();
        isDragging = true;
        activePointerId = eventData.pointerId;
        if (ringImage != null) ringImage.color = Color.white;
        UpdateStickFromEvent(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging || eventData.pointerId != activePointerId) return;
        UpdateStickFromEvent(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId != activePointerId) return;
        isDragging = false;
        activePointerId = -999;
        normalizedX = 0f;
        if (ringImage != null) ringImage.color = new Color(1f, 1f, 1f, 0.94f);

        EnsurePlayer();
        if (player != null)
        {
            player.SetMobileMoveInput(0f);
        }
    }

    private void UpdateStickFromEvent(PointerEventData eventData)
    {
        if (ringRect == null) return;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                ringRect,
                eventData.position,
                eventData.pressEventCamera,
                out Vector2 localPoint))
        {
            return;
        }

        // Topuz daire içinde yukarı/aşağı/sağa/sola 360° serbestçe hareket eder;
        // ancak oynanışta SADECE sağ ve sol yatay hareketi kontrol eder (zıplama sağdaki tuştadır).
        Vector2 clamped = Vector2.ClampMagnitude(localPoint, maxRadius);
        currentKnobPos = clamped;
        if (knobRect != null)
        {
            knobRect.anchoredPosition = currentKnobPos;
        }

        normalizedX = Mathf.Clamp(localPoint.x / Mathf.Max(1f, maxRadius), -1f, 1f);
        ApplyStickToPlayer();
    }

    private void ApplyStickToPlayer()
    {
        EnsurePlayer();
        if (player == null) return;

        float absX = Mathf.Abs(normalizedX);
        float moveX = 0f;
        if (absX > horizontalDeadZone)
        {
            float t = Mathf.InverseLerp(horizontalDeadZone, fullSpeedThreshold, absX);
            moveX = Mathf.Sign(normalizedX) * t;
        }
        player.SetMobileMoveInput(moveX);
    }

    private void Update()
    {
        if (!isDragging)
        {
            if (currentKnobPos.sqrMagnitude > 0.05f)
            {
                currentKnobPos = Vector2.Lerp(currentKnobPos, Vector2.zero, Mathf.Clamp01(Time.unscaledDeltaTime * returnSmoothSpeed));
                if (knobRect != null) knobRect.anchoredPosition = currentKnobPos;
            }
            else if (currentKnobPos != Vector2.zero)
            {
                currentKnobPos = Vector2.zero;
                if (knobRect != null) knobRect.anchoredPosition = Vector2.zero;
            }
        }
    }

    private static Sprite GetOrCreateRingSprite()
    {
        if (cachedRingSprite != null) return cachedRingSprite;

        cachedRingSprite = LoadCrispPixelUISprite("UI/analog_ring_kawaii");
        if (cachedRingSprite != null) return cachedRingSprite;

        const int size = 84;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] cols = new Color[size * size];
        float half = (size - 1) * 0.5f;
        Color cOuter = new Color(0.596f, 0.592f, 0.808f, 0.96f);
        Color cRim   = new Color(0.91f, 0.905f, 0.98f, 0.98f);
        Color cMid   = new Color(0.718f, 0.718f, 0.894f, 0.91f);
        Color cDish  = new Color(0.796f, 0.804f, 0.937f, 0.84f);

        for (int y = 0; y < size; y++)
        {
            float dy = Mathf.Abs(y - half);
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - half);
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > 40.6f) { cols[y * size + x] = Color.clear; continue; }

                bool tick = (dx <= 1.1f || dy <= 1.1f) && r >= 35.2f && r <= 39.5f;
                if (r >= 38.8f) cols[y * size + x] = cOuter;
                else if (r >= 35.4f) cols[y * size + x] = tick ? cOuter : Color.clear;
                else if (r >= 33.6f) cols[y * size + x] = cRim;
                else if (r >= 29.8f) cols[y * size + x] = cMid;
                else cols[y * size + x] = cDish;
            }
        }

        tex.SetPixels(cols);
        tex.Apply(false);
        cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return cachedRingSprite;
    }

    private static Sprite GetOrCreateKnobSprite()
    {
        if (cachedKnobSprite != null) return cachedKnobSprite;

        cachedKnobSprite = LoadCrispPixelUISprite("UI/analog_knob_kawaii");
        if (cachedKnobSprite != null) return cachedKnobSprite;

        const int size = 46;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] cols = new Color[size * size];
        float half = (size - 1) * 0.5f;
        Color cBorder = new Color(0.11f, 0.08f, 0.14f, 1f);
        Color cPink   = new Color(0.965f, 0.64f, 0.70f, 1f);
        Color cShade  = new Color(0.88f, 0.49f, 0.57f, 1f);

        for (int y = 0; y < size; y++)
        {
            float dy = half - y; // top positive in image coords
            for (int x = 0; x < size; x++)
            {
                float dx = x - half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > 21.2f) { cols[y * size + x] = Color.clear; continue; }
                if (r >= 19.6f) cols[y * size + x] = cBorder;
                else cols[y * size + x] = (dx - dy > 10f) ? cShade : cPink;
            }
        }

        tex.SetPixels(cols);
        tex.Apply(false);
        cachedKnobSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return cachedKnobSprite;
    }
}
