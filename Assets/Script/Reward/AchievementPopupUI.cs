using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// PRESS START - 게임 중 업적 획득 알림
// 왼쪽 아래 구석에 작게 뜨고, 종류별 색 + 약간의 노이즈(지지직)가 있다.
//   기본 = 흰색 / 도전 = 민트 / 히든 = 빨강
// 모양은 실행할 때 코드가 자동으로 만든다. (씬마다 위치가 달라도 항상 같은 모양)

public class AchievementPopupUI : MonoBehaviour
{
    public static AchievementPopupUI Instance { get; private set; }

    [Header("Popup UI")]
    public RectTransform popupPanel;
    public Image popupBackground;
    public Image popupIcon;

    public TMP_Text popupHeaderText;
    public TMP_Text popupCategoryText;
    public TMP_Text popupNameText;
    public TMP_Text popupDescriptionText;

    [Header("ART - Popup Backgrounds (안 쓰면 비워두기)")]
    public Sprite basicPopupSprite;
    public Sprite challengePopupSprite;
    public Sprite hiddenPopupSprite;

    [Header("ART - Optional Fallback Icon")]
    public Sprite fallbackIcon;

    [Header("ART - 트로피 / 업적 아이콘 01~30")]
    public Sprite trophySprite;
    [Tooltip("0번 칸 = 업적 01, 29번 칸 = 업적 30")]
    public Sprite[] achievementIcons = new Sprite[30];

    [Header("Font")]
    public TMP_FontAsset regularFont;
    public TMP_FontAsset boldFont;

    [Header("위치 / 크기 (1920x1080 기준)")]
    [Tooltip("화면 왼쪽 아래 구석에서 얼마나 떨어질지")]
    public Vector2 screenMargin = new Vector2(24f, 24f);
    public Vector2 popupSize = new Vector2(440f, 128f);
    [Tooltip("알림 전체 크기 배율 (1 = 기본, 1.1 = 10% 크게)")]
    public float popupScale = 1.1f;

    [Header("Animation")]
    public float displaySeconds = 3f;
    public float fadeSeconds = 0.25f;
    public float slideDistance = 60f;

    [Header("Noise")]
    [Range(0f, 1f)] public float noiseAmount = 0.5f;

    // 종류별 색
    private static readonly Color BasicColor = new Color32(236, 242, 255, 255);
    private static readonly Color ChallengeColor = new Color32(70, 240, 205, 255);
    private static readonly Color HiddenColor = new Color32(253, 88, 127, 255); // 히든 아이콘의 X 색
    private static readonly Color FillColor = new Color32(7, 11, 26, 238);
    private static readonly Color DescColor = new Color32(184, 196, 222, 255);
    private static readonly Color NoisePink = new Color32(255, 60, 200, 255);
    private static readonly Color NoiseCyan = new Color32(40, 230, 255, 255);

    private CanvasGroup popupGroup;
    private AchievementManager subscribedManager;
    private readonly Queue<AchievementInfo> pendingPopups = new Queue<AchievementInfo>();
    private Coroutine popupRoutine;
    private Vector2 normalPosition;

    // 직접 만든 화면 요소
    private RectTransform contentRoot;
    private readonly List<Image> accentGraphics = new List<Image>();
    private Image iconImage;
    private TMP_Text headerText;
    private TMP_Text arrowText;
    private TMP_Text titleText;
    private TMP_Text descText;
    private readonly List<Image> glitchBars = new List<Image>();
    private float nextNoiseTime;
    private Color currentAccent = Color.white;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        Canvas canvas = GetComponent<Canvas>();
        if (canvas != null)
        {
            canvas.overrideSorting = true;
            canvas.sortingOrder = 6000; // 엔딩 화면(5000)보다도 위에 뜨게
        }

        // 1920x1080 기준으로 크기 계산
        CanvasScaler scaler = GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        if (popupPanel == null)
        {
            Debug.LogError("[AchievementPopupUI] Popup Panel 연결 필요", this);
            return;
        }

        BuildPopup();

        popupGroup = popupPanel.GetComponent<CanvasGroup>();
        if (popupGroup == null) popupGroup = popupPanel.gameObject.AddComponent<CanvasGroup>();

        popupGroup.alpha = 0f;
        popupGroup.interactable = false;
        popupGroup.blocksRaycasts = false;

        popupPanel.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        if (Instance == this) ConnectAchievementManager();
    }

    private void Start()
    {
        ConnectAchievementManager();
    }

    private void Update()
    {
        if (Instance != this) return;

        if (subscribedManager != AchievementManager.Instance)
            ConnectAchievementManager();

        if (popupPanel != null && popupPanel.gameObject.activeInHierarchy)
            UpdateNoise();
    }

    private void OnDisable() { DisconnectAchievementManager(); }

    private void OnDestroy()
    {
        DisconnectAchievementManager();
        if (Instance == this) Instance = null;
    }

    // =====================================
    // AchievementManager 이벤트 연결
    // =====================================

    private void ConnectAchievementManager()
    {
        AchievementManager manager = AchievementManager.Instance;
        if (subscribedManager == manager) return;

        DisconnectAchievementManager();
        if (manager == null) return;

        subscribedManager = manager;
        subscribedManager.OnAchievementUnlocked += OnAchievementUnlocked;
    }

    private void DisconnectAchievementManager()
    {
        if (subscribedManager == null) return;
        subscribedManager.OnAchievementUnlocked -= OnAchievementUnlocked;
        subscribedManager = null;
    }

    private void OnAchievementUnlocked(AchievementInfo achievement)
    {
        if (achievement == null) return;

        pendingPopups.Enqueue(achievement);

        if (popupRoutine == null && isActiveAndEnabled)
            popupRoutine = StartCoroutine(ShowPopupQueue());
    }

    // =====================================
    // 알림 모양 만들기 (처음 한 번)
    // =====================================

    private void BuildPopup()
    {
        // 예전 자식들은 숨김 (새로 만든 걸로 표시)
        foreach (Transform child in popupPanel)
            child.gameObject.SetActive(false);

        // 왼쪽 아래 구석
        popupPanel.anchorMin = Vector2.zero;
        popupPanel.anchorMax = Vector2.zero;
        popupPanel.pivot = Vector2.zero;
        popupPanel.sizeDelta = popupSize;
        popupPanel.localScale = Vector3.one * popupScale;
        popupPanel.anchoredPosition = screenMargin;
        normalPosition = screenMargin;

        if (popupBackground != null)
        {
            popupBackground.sprite = null;
            popupBackground.color = Color.clear;
            popupBackground.raycastTarget = false;
        }

        float w = popupSize.x;
        float h = popupSize.y;
        const float headerH = 34f;
        const float border = 3f;

        contentRoot = NewRect("PopupContent", popupPanel);
        Stretch(contentRoot);

        // 바탕
        Image fill = NewImage("Fill", contentRoot, FillColor);
        Stretch(fill.rectTransform, border, border, border, border);

        // 테두리 (네 변)
        AddAccent(Bar("BorderTop", contentRoot, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(-12f, border)));
        AddAccent(Bar("BorderBottom", contentRoot, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(-12f, border)));
        AddAccent(Bar("BorderLeft", contentRoot, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(border, -12f)));
        AddAccent(Bar("BorderRight", contentRoot, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(border, -12f)));

        // 픽셀 모서리 (깎인 느낌)
        Vector2[] corners = { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        foreach (Vector2 c in corners)
        {
            Vector2 inward = new Vector2(c.x == 0 ? 3f : -3f, c.y == 0 ? 3f : -3f);
            AddAccent(Bar("Corner", contentRoot, c, c, c, inward, new Vector2(border, border)));
        }

        // 헤더: 트로피 + ACHIEVEMENT UNLOCKED! + >>
        Image trophy = NewImage("Trophy", contentRoot, Color.white);
        Place(trophy.rectTransform, new Vector2(0f, 1f), new Vector2(26f, -headerH * 0.5f - 1f), new Vector2(23f, 20f));
        trophy.sprite = trophySprite;
        trophy.preserveAspect = true;
        if (trophySprite == null) trophy.color = new Color32(255, 214, 40, 255);

        AddAccent(Bar("HeaderSep", contentRoot, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(46f, -headerH * 0.5f - 1f), new Vector2(2f, 16f)));

        headerText = NewText("Header", contentRoot, "ACHIEVEMENT UNLOCKED!", 17f, true);
        PlaceStretchX(headerText.rectTransform, 56f, 44f, -headerH, 0f);

        arrowText = NewText(">>", contentRoot, ">>", 17f, true);
        PlaceStretchX(arrowText.rectTransform, w - 42f, 12f, -headerH, 0f);
        arrowText.alignment = TextAlignmentOptions.MidlineRight;

        Image headerLine = Bar("HeaderLine", contentRoot, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -headerH), new Vector2(-20f, 2f));
        AddAccent(headerLine, 0.55f);

        // 본문: 아이콘 | 제목 / 설명
        float bodyCenter = (h - headerH) * 0.5f;

        iconImage = NewImage("Icon", contentRoot, Color.white);
        Place(iconImage.rectTransform, Vector2.zero, new Vector2(50f, bodyCenter), new Vector2(64f, 66f));
        iconImage.preserveAspect = true;

        AddAccent(Bar("BodySep", contentRoot, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f),
            new Vector2(94f, bodyCenter), new Vector2(2f, 60f)), 0.8f);

        titleText = NewText("Title", contentRoot, "", 25f, true);
        titleText.color = Color.white;
        PlaceStretchY(titleText.rectTransform, 106f, 12f, bodyCenter + 1f, bodyCenter + 33f);

        descText = NewText("Desc", contentRoot, "", 16f, false);
        descText.color = DescColor;
        PlaceStretchY(descText.rectTransform, 106f, 12f, bodyCenter - 29f, bodyCenter - 1f);

        // 노이즈 조각들
        for (int i = 0; i < 6; i++)
        {
            Image g = NewImage("Glitch" + i, contentRoot, NoisePink);
            g.rectTransform.anchorMin = Vector2.zero;
            g.rectTransform.anchorMax = Vector2.zero;
            g.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            g.enabled = false;
            glitchBars.Add(g);
        }
    }

    // =====================================
    // 종류별 내용 / 색
    // =====================================

    private void ApplyPopupContent(AchievementInfo achievement)
    {
        Color accent = BasicColor;

        switch (achievement.category)
        {
            case AchievementCategory.Challenge: accent = ChallengeColor; break;
            case AchievementCategory.Hidden: accent = HiddenColor; break;
        }

        currentAccent = accent;

        foreach (Image img in accentGraphics)
        {
            float a = img.color.a;
            img.color = new Color(accent.r, accent.g, accent.b, a);
        }

        if (headerText != null) headerText.color = accent;
        if (arrowText != null) arrowText.color = accent;

        Sprite icon = GetIcon(achievement.id);
        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.color = icon != null ? Color.white : accent;
        }

        if (titleText != null) titleText.text = achievement.title;
        if (descText != null) descText.text = achievement.condition;

        // 예전 텍스트 필드도 값은 맞춰둠 (다른 스크립트가 읽을 수 있으니)
        if (popupNameText != null) popupNameText.text = achievement.title;
        if (popupDescriptionText != null) popupDescriptionText.text = achievement.condition;
        if (popupCategoryText != null) popupCategoryText.text = achievement.category.ToString().ToUpper();
    }

    private Sprite GetIcon(int id)
    {
        if (achievementIcons != null && id >= 1 && id <= achievementIcons.Length && achievementIcons[id - 1] != null)
            return achievementIcons[id - 1];

        Sprite icon = AchievementManager.Instance != null ? AchievementManager.Instance.GetIcon(id) : null;
        if (icon == null) icon = fallbackIcon;
        return icon;
    }

    // =====================================
    // 노이즈 (지지직)
    // =====================================

    private void UpdateNoise()
    {
        if (Time.unscaledTime < nextNoiseTime) return;
        nextNoiseTime = Time.unscaledTime + Random.Range(0.05f, 0.16f);

        float w = popupSize.x;
        float h = popupSize.y;

        foreach (Image g in glitchBars)
        {
            bool on = Random.value < 0.35f * noiseAmount * 2f;
            g.enabled = on;
            if (!on) continue;

            g.color = Random.value < 0.55f ? NoisePink : NoiseCyan;

            bool horizontal = Random.value < 0.8f;
            Vector2 size = horizontal
                ? new Vector2(Random.Range(10f, 42f), Random.Range(2f, 4f))
                : new Vector2(Random.Range(2f, 3f), Random.Range(8f, 22f));

            // 테두리 근처에 붙어서 깜빡임
            Vector2 pos;
            int side = Random.Range(0, 4);
            switch (side)
            {
                case 0: pos = new Vector2(Random.Range(-14f, w + 14f), h + Random.Range(-2f, 7f)); break;
                case 1: pos = new Vector2(Random.Range(-14f, w + 14f), Random.Range(-7f, 2f)); break;
                case 2: pos = new Vector2(Random.Range(-14f, 4f), Random.Range(0f, h)); break;
                default: pos = new Vector2(w + Random.Range(-4f, 14f), Random.Range(0f, h)); break;
            }

            g.rectTransform.sizeDelta = size;
            g.rectTransform.anchoredPosition = pos;
        }

        // 가끔 전체가 살짝 흔들림
        if (contentRoot != null)
        {
            bool jitter = Random.value < 0.18f * noiseAmount * 2f;
            contentRoot.anchoredPosition = jitter ? new Vector2(Random.Range(-3f, 3f), 0f) : Vector2.zero;
        }

        // 가끔 헤더 글자가 깜빡임
        if (headerText != null)
        {
            bool flick = Random.value < 0.12f * noiseAmount * 2f;
            Color c = currentAccent;
            headerText.color = flick ? new Color(c.r, c.g, c.b, 0.45f) : c;
        }
    }

    // =====================================
    // 알림 순서대로 표시
    // =====================================

    private IEnumerator ShowPopupQueue()
    {
        if (popupPanel == null || popupGroup == null)
        {
            popupRoutine = null;
            yield break;
        }

        while (pendingPopups.Count > 0)
        {
            AchievementInfo achievement = pendingPopups.Dequeue();

            ApplyPopupContent(achievement);

            popupPanel.gameObject.SetActive(true);
            popupPanel.SetAsLastSibling();

            popupGroup.alpha = 0f;
            popupGroup.blocksRaycasts = false;
            popupGroup.interactable = false;

            popupPanel.anchoredPosition = normalPosition + new Vector2(-slideDistance, 0f);

            yield return StartCoroutine(AnimatePopup(true));
            yield return new WaitForSecondsRealtime(Mathf.Max(0.1f, displaySeconds));
            yield return StartCoroutine(AnimatePopup(false));

            popupPanel.gameObject.SetActive(false);

            if (pendingPopups.Count > 0)
                yield return new WaitForSecondsRealtime(0.15f);
        }

        popupRoutine = null;
    }

    private IEnumerator AnimatePopup(bool appearing)
    {
        float duration = Mathf.Max(0.01f, fadeSeconds);
        float elapsed = 0f;

        Vector2 hiddenPosition = normalPosition + new Vector2(-slideDistance, 0f);
        Vector2 startPosition = appearing ? hiddenPosition : normalPosition;
        Vector2 endPosition = appearing ? normalPosition : hiddenPosition;

        float startAlpha = appearing ? 0f : 1f;
        float endAlpha = appearing ? 1f : 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float smoothT = t * t * (3f - 2f * t);

            popupPanel.anchoredPosition = Vector2.Lerp(startPosition, endPosition, smoothT);
            popupGroup.alpha = Mathf.Lerp(startAlpha, endAlpha, smoothT);
            yield return null;
        }

        popupPanel.anchoredPosition = endPosition;
        popupGroup.alpha = endAlpha;
    }

    // =====================================
    // 만들기 도우미
    // =====================================

    private void AddAccent(Image img, float alpha = 1f)
    {
        img.color = new Color(1f, 1f, 1f, alpha);
        accentGraphics.Add(img);
    }

    private RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private Image NewImage(string name, Transform parent, Color color)
    {
        RectTransform rt = NewRect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private Image Bar(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        Image img = NewImage(name, parent, Color.white);
        RectTransform rt = img.rectTransform;
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        return img;
    }

    private TMP_Text NewText(string name, Transform parent, string value, float size, bool bold)
    {
        RectTransform rt = NewRect(name, parent);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();

        TMP_FontAsset f = bold && boldFont != null ? boldFont : regularFont;
        if (f == null && popupNameText != null) f = popupNameText.font;
        if (f != null) t.font = f;

        t.text = value;
        t.fontSize = size;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.enableWordWrapping = false;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        return t;
    }

    private static void Stretch(RectTransform rt, float l = 0f, float r = 0f, float b = 0f, float t = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    // 가로로 늘어나는 줄 (위쪽 기준: bottom/top 은 위에서부터의 음수 좌표)
    private static void PlaceStretchX(RectTransform rt, float left, float right, float bottom, float top)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, top);
    }

    // 가로로 늘어나는 줄 (아래쪽 기준)
    private static void PlaceStretchY(RectTransform rt, float left, float right, float bottom, float top)
    {
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, top);
    }

    // =====================================
    // 테스트 전용 (실제 업적 기록은 바뀌지 않음)
    // =====================================

    [ContextMenu("TEST - Basic Achievement Popup")]
    public void TestBasicPopup() { TestPopup(1, AchievementCategory.Basic); }

    [ContextMenu("TEST - Challenge Achievement Popup")]
    public void TestChallengePopup() { TestPopup(7, AchievementCategory.Challenge); }

    [ContextMenu("TEST - Hidden Achievement Popup")]
    public void TestHiddenPopup() { TestPopup(29, AchievementCategory.Hidden); }

    private void TestPopup(int achievementId, AchievementCategory category)
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[AchievementPopupUI] Play 모드에서 테스트하세요.");
            return;
        }

        AchievementInfo info = null;
        if (AchievementManager.Instance != null)
            info = AchievementManager.Instance.GetAchievement(achievementId);

        if (info == null)
            info = new AchievementInfo(achievementId, "TEST ACHIEVEMENT", "팝업 표시 테스트", category);

        OnAchievementUnlocked(info);
    }
}
