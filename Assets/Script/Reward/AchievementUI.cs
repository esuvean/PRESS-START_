using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

// PRESS START - 업적 기록 UI
// 다원님 아트(Dawon/Achievement)와 영우님 아이콘(Youngwoo/art/icon)으로
// 업적 창을 시안("업적 기록") 모양으로 배치한다.
// 배치는 실행할 때 코드가 자동으로 맞춘다. (씬마다 위치가 달라도 항상 같은 모양)

public class AchievementUI : MonoBehaviour
{
    [Header("Main UI")]
    public GameObject achievementPanel;
    public RectTransform content;

    [Header("Progress UI")]
    public TMP_Text progressText;
    public Image progressBarFill;

    [Header("Buttons")]
    public Button closeButton;
    public Button allButton;
    public Button basicButton;
    public Button challengeButton;
    public Button hiddenButton;

    [Header("ART - List Row Sprites (Achievement_box)")]
    public Sprite unlockedRowSprite;
    public Sprite lockedRowSprite;

    [Header("Optional Font")]
    public TMP_FontAsset listFont;
    public TMP_FontAsset titleFont;

    [Header("List Settings")]
    public float rowHeight = 139f;
    public float titleFontSize = 38f;
    public float descriptionFontSize = 27f;

    [Header("ART - Status (checkbox / lock)")]
    public Sprite unlockedStatusSprite;
    public Sprite lockedStatusSprite;

    [Header("Optional - New Sort Buttons")]
    public Button latestSortButton;
    public Button earnedSortButton;

    [Header("Optional - Category Dropdown")]
    public TMP_Dropdown categoryDropdown;

    [Header("창 크기 (설정 화면 크기에 맞춤)")]
    [Tooltip("업적 창 전체 크기 배율 (1 = 원래 크기)")]
    public float windowScale = 1f;
    [Tooltip("업적 창 위아래 위치 (음수 = 아래로)")]
    public float windowOffsetY = -45f;

    [Header("ART - Window (다원님 폴더)")]
    public Sprite windowSprite;          // outline
    public Sprite trophyBoxSprite;       // trophy_box
    public Sprite trophySprite;          // trophy
    public Sprite latestButtonSprite;    // the_latest_button
    public Sprite earnedButtonSprite;    // By_achievement_button
    public Sprite allButtonSprite;       // all_button
    public Sprite dropdownArrowSprite;   // all_button_arrow
    public Sprite scrollTrackSprite;     // scroll_box
    public Sprite scrollHandleSprite;    // scroll_bar
    public Sprite scrollArrowSprite;     // scroll_arrow
    [Tooltip("닫기(X) 버튼 그림 (현민님 Xbutton)")]
    public Sprite closeSprite;

    [Header("ART - Achievement Icons 01~30 (영우님 폴더)")]
    [Tooltip("0번 칸 = 업적 01, 29번 칸 = 업적 30")]
    public Sprite[] achievementIcons = new Sprite[30];

    private enum ListFilter { All, Basic, Challenge, Hidden }
    private enum SortMode { Default, Latest, Earned }

    private ListFilter currentFilter = ListFilter.All;
    private SortMode currentSort = SortMode.Default;

    private AchievementManager subscribedManager;
    private readonly List<GameObject> generatedRows = new List<GameObject>();

    private bool layoutBuilt;
    private RectTransform windowRect;
    private ScrollRect scrollRect;

    // 색상 (시안 기준)
    private static readonly Color Cyan = new Color32(0, 232, 245, 255);
    private static readonly Color Yellow = new Color32(255, 226, 40, 255);
    private static readonly Color Pink = new Color32(255, 63, 191, 255);
    private static readonly Color LockedRow = new Color32(196, 204, 238, 255);
    private static readonly Color DescColor = new Color32(187, 205, 230, 255);
    private static readonly Color WindowFill = new Color32(4, 12, 28, 240);

    // 창(outline) 크기 = 다원님 outline.png 원본 크기
    private const float WinW = 1477f;
    private const float WinH = 841f;

    // =====================================
    // 초기화
    // =====================================

    private void Awake()
    {
        SetupButtons();

        if (achievementPanel != null)
            achievementPanel.SetActive(false);
    }

    private void Start()
    {
        ConnectManager();

        if (achievementPanel != null && achievementPanel.activeInHierarchy)
        {
            BuildLayout();
            Refresh();
        }
    }

    private void OnEnable() { ConnectManager(); }
    private void OnDisable() { DisconnectManager(); }
    private void OnDestroy() { DisconnectManager(); }

    // =====================================
    // 업적 매니저 연결
    // =====================================

    private void ConnectManager()
    {
        AchievementManager manager = AchievementManager.Instance;
        if (manager == subscribedManager) return;

        DisconnectManager();
        if (manager == null) return;

        subscribedManager = manager;
        subscribedManager.OnAchievementUnlocked += OnAchievementUnlocked;
    }

    private void DisconnectManager()
    {
        if (subscribedManager == null) return;
        subscribedManager.OnAchievementUnlocked -= OnAchievementUnlocked;
        subscribedManager = null;
    }

    private void OnAchievementUnlocked(AchievementInfo achievement)
    {
        if (achievementPanel != null && achievementPanel.activeInHierarchy)
            Refresh();
    }

    // =====================================
    // 버튼 연결
    // =====================================

    private void SetupButtons()
    {
        if (closeButton != null) closeButton.onClick.AddListener(Close);

        if (allButton != null) allButton.onClick.AddListener(() => SetFilter(ListFilter.All));
        if (basicButton != null) basicButton.onClick.AddListener(() => SetFilter(ListFilter.Basic));
        if (challengeButton != null) challengeButton.onClick.AddListener(() => SetFilter(ListFilter.Challenge));
        if (hiddenButton != null) hiddenButton.onClick.AddListener(() => SetFilter(ListFilter.Hidden));

        if (latestSortButton != null) latestSortButton.onClick.AddListener(() => ToggleSort(SortMode.Latest));
        if (earnedSortButton != null) earnedSortButton.onClick.AddListener(() => ToggleSort(SortMode.Earned));

        if (categoryDropdown != null)
        {
            categoryDropdown.ClearOptions();
            categoryDropdown.AddOptions(new List<string> { "전체", "기본", "도전", "히든" });
            categoryDropdown.onValueChanged.AddListener(OnCategoryChanged);
        }
    }

    // =====================================
    // 열기 / 닫기
    // =====================================

    public void Open()
    {
        if (achievementPanel == null)
        {
            Debug.LogError("[AchievementUI] Achievement Panel 연결 필요!", this);
            return;
        }

        ConnectManager();

        achievementPanel.SetActive(true);
        achievementPanel.transform.SetAsLastSibling();

        BuildLayout();
        FitPanelToCanvas();

        // 초반 모니터 장면이면 전체 화면이 아니라 모니터 화면 크기로
        MonitorViewController.ShowInMonitor(achievementPanel.GetComponent<RectTransform>());

        currentSort = SortMode.Default;
        SetFilter(ListFilter.All);

        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;
    }

    public void Close()
    {
        if (achievementPanel != null)
            achievementPanel.SetActive(false);
    }

    // =====================================
    // 필터 / 정렬
    // =====================================

    private void SetFilter(ListFilter filter)
    {
        currentFilter = filter;

        if (categoryDropdown != null)
            categoryDropdown.SetValueWithoutNotify((int)filter);

        Refresh();
    }

    private void OnCategoryChanged(int value)
    {
        if (value < 0 || value > 3) return;
        currentFilter = (ListFilter)value;
        Refresh();
    }

    // 같은 정렬 버튼을 다시 누르면 기본 순서(번호순)로 돌아간다
    private void ToggleSort(SortMode sort)
    {
        currentSort = currentSort == sort ? SortMode.Default : sort;
        Refresh();
    }

    private void UpdateSortButtons()
    {
        TintButton(latestSortButton, currentSort == SortMode.Latest ? Yellow : Cyan);
        TintButton(earnedSortButton, currentSort == SortMode.Earned ? Yellow : Cyan);
        TintButton(categoryDropdown != null ? categoryDropdown.GetComponent<Selectable>() : null,
            currentFilter == ListFilter.All ? Cyan : Yellow);
    }

    private void TintButton(Selectable button, Color color)
    {
        if (button == null) return;

        Image image = button.GetComponent<Image>();
        if (image != null) image.color = color;

        foreach (TMP_Text t in button.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t.transform.parent == button.transform)
                t.color = color;
        }

        Transform arrow = button.transform.Find("Arrow");
        if (arrow != null)
        {
            Image a = arrow.GetComponent<Image>();
            if (a != null) a.color = color;
        }
    }

    // =====================================
    // 목록 새로고침
    // =====================================

    public void Refresh()
    {
        ConnectManager();
        UpdateSortButtons();

        AchievementManager manager = AchievementManager.Instance;

        if (manager == null)
        {
            if (progressText != null) progressText.text = "0 / 30";
            if (progressBarFill != null) progressBarFill.fillAmount = 0f;
            ClearRows();
            return;
        }

        int unlocked = manager.GetUnlockedCount();
        int total = manager.Achievements.Count;

        if (progressText != null)
            progressText.text = unlocked + " / " + total;

        if (progressBarFill != null)
        {
            progressBarFill.type = Image.Type.Filled;
            progressBarFill.fillMethod = Image.FillMethod.Horizontal;
            progressBarFill.fillOrigin = 0;
            progressBarFill.fillAmount = total > 0 ? (float)unlocked / total : 0f;
        }

        if (content == null)
        {
            Debug.LogError("[AchievementUI] Content 연결 필요!", this);
            return;
        }

        ConfigureContent();
        ClearRows();

        List<AchievementInfo> list = new List<AchievementInfo>();
        foreach (AchievementInfo info in manager.Achievements)
        {
            if (ShouldDisplay(info)) list.Add(info);
        }

        if (currentSort == SortMode.Latest)
        {
            list.Sort((a, b) => b.id.CompareTo(a.id));
        }
        else if (currentSort == SortMode.Earned)
        {
            list.Sort((a, b) =>
            {
                bool au = manager.IsUnlocked(a.id);
                bool bu = manager.IsUnlocked(b.id);
                if (au != bu) return au ? -1 : 1;
                return a.id.CompareTo(b.id);
            });
        }
        else
        {
            list.Sort((a, b) => a.id.CompareTo(b.id));
        }

        foreach (AchievementInfo info in list)
            CreateAchievementRow(manager, info);

        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        Canvas.ForceUpdateCanvases();
    }

    private bool ShouldDisplay(AchievementInfo info)
    {
        switch (currentFilter)
        {
            case ListFilter.Basic: return info.category == AchievementCategory.Basic;
            case ListFilter.Challenge: return info.category == AchievementCategory.Challenge;
            case ListFilter.Hidden: return info.category == AchievementCategory.Hidden;
            default: return true;
        }
    }

    // =====================================
    // 창 배치 (시안 모양으로)
    // =====================================

    // 패널을 캔버스 전체(1920x1080)에 맞춘다
    private void FitPanelToCanvas()
    {
        RectTransform panelRT = achievementPanel.GetComponent<RectTransform>();
        Canvas canvas = achievementPanel.GetComponentInParent<Canvas>();
        if (panelRT == null || canvas == null) return;

        RectTransform canvasRT = canvas.rootCanvas.GetComponent<RectTransform>();
        Transform parent = panelRT.parent;
        float parentScale = parent != null ? parent.lossyScale.x : 1f;
        float ratio = parentScale != 0f ? canvasRT.lossyScale.x / parentScale : 1f;

        panelRT.anchorMin = new Vector2(0.5f, 0.5f);
        panelRT.anchorMax = new Vector2(0.5f, 0.5f);
        panelRT.pivot = new Vector2(0.5f, 0.5f);
        panelRT.sizeDelta = canvasRT.rect.size * ratio;
        panelRT.position = canvasRT.position;
        panelRT.localScale = Vector3.one;
    }

    private void BuildLayout()
    {
        if (layoutBuilt || achievementPanel == null) return;
        layoutBuilt = true;

        // ----- 배경 (검정) -----
        Image panelImage = achievementPanel.GetComponent<Image>();
        if (panelImage != null)
        {
            panelImage.sprite = null;
            panelImage.color = Color.black;
            panelImage.raycastTarget = true;
        }

        // 다른 UI(ACHIEVEMENTS 버튼 등)보다 항상 위에 그려지도록
        Canvas overlay = achievementPanel.GetComponent<Canvas>();
        if (overlay == null) overlay = achievementPanel.AddComponent<Canvas>();
        overlay.overrideSorting = true;
        overlay.sortingOrder = 500;
        if (achievementPanel.GetComponent<GraphicRaycaster>() == null)
            achievementPanel.AddComponent<GraphicRaycaster>();

        // ----- 창 (다원님 outline) -----
        Transform win = achievementPanel.transform.Find("AchievementWindow");
        if (win == null && achievementPanel.transform.childCount > 0)
            win = achievementPanel.transform.GetChild(0);
        if (win == null) return;

        windowRect = win as RectTransform;
        SetRect(windowRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, windowOffsetY), new Vector2(WinW, WinH));
        windowRect.localScale = Vector3.one * windowScale;

        Image winImage = win.GetComponent<Image>();
        if (winImage != null)
        {
            winImage.sprite = windowSprite;
            winImage.type = Image.Type.Simple;
            winImage.color = windowSprite != null ? Color.white : Cyan;
            winImage.raycastTarget = true;
        }

        // 창 안쪽 어두운 바탕 (테두리 그림 뒤에 깔림)
        Image fill = MakeImage("WindowFill", achievementPanel.transform, new Vector2(0.5f, 0.5f),
            windowRect.anchoredPosition, new Vector2(WinW - 30f, WinH - 30f), WindowFill);
        fill.rectTransform.localScale = Vector3.one * windowScale;
        fill.transform.SetSiblingIndex(win.GetSiblingIndex());

        // ----- 제목 > 업적 기록 < -----
        Transform titleT = win.Find("WindowTitleText");
        if (titleT != null)
        {
            TMP_Text title = titleT.GetComponent<TMP_Text>();
            SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0f),
                new Vector2(0f, 22f), new Vector2(900f, 100f));
            title.richText = true;
            title.text = "<color=#FF3FBF>></color>  업적 기록  <color=#FF3FBF><</color>";
            title.fontSize = 66f;
            title.color = Color.white;
            title.alignment = TextAlignmentOptions.Center;
            title.enableWordWrapping = false;
            ApplyFont(title, true);
        }

        // ----- 뒤로가기(닫기) 버튼 -----
        if (closeButton != null)
        {
            RectTransform rt = closeButton.GetComponent<RectTransform>();
            // 오른쪽 위 끝 닫기(X) 버튼 (현민님 Xbutton 그림)
            SetRect(rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f),
                new Vector2(50f, 32f), new Vector2(44f, 46f));

            Image img = closeButton.GetComponent<Image>();
            TMP_Text t = closeButton.GetComponentInChildren<TMP_Text>(true);

            if (closeSprite != null && img != null)
            {
                img.sprite = closeSprite;
                img.type = Image.Type.Simple;
                img.preserveAspect = true;
                img.color = Pink;
                if (t != null) t.gameObject.SetActive(false);

                ColorBlock cb = closeButton.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1f, 0.75f, 0.9f, 1f);
                cb.pressedColor = new Color(0.75f, 0.6f, 0.7f, 1f);
                cb.selectedColor = Color.white;
                closeButton.colors = cb;
            }
            else
            {
                // 그림이 없으면 글자 X
                if (img != null) { img.sprite = null; img.color = Color.clear; }
                if (t != null)
                {
                    Stretch(t.rectTransform, 0f, 0f, 0f, 0f);
                    t.text = "X";
                    t.fontSize = 40f;
                    t.color = Pink;
                    t.alignment = TextAlignmentOptions.Center;
                    ApplyFont(t, true);
                }
            }
        }

        // ----- 트로피 박스 + 12 / 30 -----
        Image trophyBox = MakeImage("TrophyBox", win, new Vector2(0f, 1f), Vector2.zero,
            new Vector2(347f, 86f), Color.white);
        SetRect(trophyBox.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(80f, -62f), new Vector2(347f, 86f));
        trophyBox.sprite = trophyBoxSprite;
        if (trophyBoxSprite == null) trophyBox.color = Yellow;

        Image trophy = MakeImage("Trophy", trophyBox.transform, new Vector2(0f, 0.5f),
            new Vector2(58f, 0f), new Vector2(66f, 58f), Color.white);
        trophy.sprite = trophySprite;
        if (trophySprite == null) trophy.enabled = false;

        if (progressText != null)
        {
            progressText.transform.SetParent(trophyBox.transform, false);
            Stretch(progressText.rectTransform, 100f, 16f, 0f, 2f);
            progressText.fontSize = 46f;
            progressText.color = Color.white;
            progressText.alignment = TextAlignmentOptions.Center;
            progressText.enableWordWrapping = false;
            ApplyFont(progressText, true);
        }

        Transform barBG = win.Find("ProgressBarBG");
        if (barBG != null) barBG.gameObject.SetActive(false);

        // ----- 최신순 / 달성순 / 전체 -----
        StyleSortButton(latestSortButton, latestButtonSprite, "최신순", new Vector2(626f, -62f), 229f);
        StyleSortButton(earnedSortButton, earnedButtonSprite, "달성순", new Vector2(886f, -62f), 229f);
        StyleDropdown(new Vector2(1146f, -62f));

        // 예전 버튼(전체/기본/도전/히든)은 시안에 없으므로 숨김
        foreach (Button b in new[] { allButton, basicButton, challengeButton, hiddenButton })
            if (b != null) b.gameObject.SetActive(false);

        // ----- 목록(Scroll View) + 스크롤바 -----
        BuildScroll(win);
    }

    private void StyleSortButton(Button button, Sprite sprite, string label, Vector2 topLeft, float width)
    {
        if (button == null) return;

        RectTransform rt = button.GetComponent<RectTransform>();
        SetRect(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), topLeft, new Vector2(width, 86f));

        Image img = button.GetComponent<Image>();
        if (img != null)
        {
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.color = Cyan;
        }

        ColorBlock cb = button.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1f, 1f, 1f, 0.85f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        cb.selectedColor = Color.white;
        button.colors = cb;

        TMP_Text t = button.GetComponentInChildren<TMP_Text>(true);
        if (t != null)
        {
            Stretch(t.rectTransform, 74f, 14f, 0f, 2f);
            t.text = label;
            t.fontSize = 36f;
            t.alignment = TextAlignmentOptions.Center;
            t.enableWordWrapping = false;
            ApplyFont(t, true);
        }
    }

    private void StyleDropdown(Vector2 topLeft)
    {
        if (categoryDropdown == null) return;

        RectTransform rt = categoryDropdown.GetComponent<RectTransform>();
        SetRect(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), topLeft, new Vector2(245f, 86f));

        Image img = categoryDropdown.GetComponent<Image>();
        if (img != null)
        {
            img.sprite = allButtonSprite;
            img.type = Image.Type.Simple;
            img.color = Cyan;
        }

        if (categoryDropdown.captionText != null)
        {
            TMP_Text cap = categoryDropdown.captionText;
            Stretch(cap.rectTransform, 74f, 52f, 0f, 2f);
            cap.fontSize = 36f;
            cap.alignment = TextAlignmentOptions.Center;
            cap.enableWordWrapping = false;
            ApplyFont(cap, true);
        }

        Transform arrow = categoryDropdown.transform.Find("Arrow");
        if (arrow != null)
        {
            Image a = arrow.GetComponent<Image>();
            a.sprite = dropdownArrowSprite;
            a.preserveAspect = true;
            SetRect(a.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-38f, 0f), new Vector2(33f, 20f));
        }

        // 펼쳐지는 목록 색
        RectTransform template = categoryDropdown.template;
        if (template != null)
        {
            Image tImg = template.GetComponent<Image>();
            if (tImg != null) tImg.color = new Color32(6, 18, 38, 250);

            SetRect(template, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f),
                new Vector2(0f, -6f), new Vector2(0f, 4f * 56f + 12f));

            Toggle item = template.GetComponentInChildren<Toggle>(true);
            if (item != null)
            {
                RectTransform irt = item.GetComponent<RectTransform>();
                irt.sizeDelta = new Vector2(irt.sizeDelta.x, 56f);

                Image bg = item.targetGraphic as Image;
                if (bg != null) bg.color = Color.white;

                ColorBlock cb = item.colors;
                cb.normalColor = new Color32(6, 18, 38, 255);
                cb.highlightedColor = new Color32(12, 80, 100, 255);
                cb.pressedColor = new Color32(12, 102, 121, 255);
                cb.selectedColor = new Color32(12, 80, 100, 255);
                item.colors = cb;

                if (item.graphic != null) item.graphic.color = Yellow;

                TMP_Text label = item.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.color = Color.white;
                    label.fontSize = 34f;
                    label.alignment = TextAlignmentOptions.Center;
                    ApplyFont(label, true);
                }
            }

            Scrollbar sb = template.GetComponentInChildren<Scrollbar>(true);
            if (sb != null) sb.gameObject.SetActive(false);
        }
    }

    private void BuildScroll(Transform win)
    {
        scrollRect = win.GetComponentInChildren<ScrollRect>(true);
        if (scrollRect == null && content != null)
            scrollRect = content.GetComponentInParent<ScrollRect>(true);
        if (scrollRect == null) return;

        // 드롭다운 템플릿 안의 ScrollRect를 잘못 잡지 않도록
        if (categoryDropdown != null && scrollRect.transform.IsChildOf(categoryDropdown.transform) && content != null)
            scrollRect = content.GetComponentInParent<ScrollRect>(true);

        RectTransform svRT = scrollRect.GetComponent<RectTransform>();
        const float listTop = -172f;
        const float listH = 583f;

        SetRect(svRT, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(77f, listTop), new Vector2(1229f, listH));

        Image svImage = scrollRect.GetComponent<Image>();
        if (svImage != null) svImage.color = Color.clear;

        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 45f;
        scrollRect.content = content;

        if (scrollRect.horizontalScrollbar != null)
            scrollRect.horizontalScrollbar.gameObject.SetActive(false);
        scrollRect.horizontalScrollbar = null;

        RectTransform viewport = scrollRect.viewport != null ? scrollRect.viewport : content.parent as RectTransform;
        if (viewport != null)
        {
            scrollRect.viewport = viewport;
            SetRect(viewport, Vector2.zero, Vector2.one, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);

            Image vImg = viewport.GetComponent<Image>();
            if (vImg != null) vImg.color = Color.white;

            Mask mask = viewport.GetComponent<Mask>();
            if (mask != null) mask.showMaskGraphic = false;
        }

        // ----- 오른쪽 스크롤바 (다원님 scroll_box / scroll_bar / scroll_arrow) -----
        Scrollbar bar = scrollRect.verticalScrollbar;
        if (bar != null)
        {
            const float colX = 1333f;
            const float arrowGap = 50.5f;

            bar.transform.SetParent(win, false);
            bar.gameObject.SetActive(true);
            bar.direction = Scrollbar.Direction.BottomToTop;

            RectTransform barRT = bar.GetComponent<RectTransform>();
            SetRect(barRT, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(colX, listTop - arrowGap), new Vector2(59f, 482f));

            Image track = bar.GetComponent<Image>();
            if (track != null)
            {
                track.sprite = scrollTrackSprite;
                track.type = Image.Type.Simple;
                track.color = scrollTrackSprite != null ? Color.white : Cyan;
            }

            if (bar.handleRect != null)
            {
                RectTransform sliding = bar.handleRect.parent as RectTransform;
                if (sliding != null)
                    SetRect(sliding, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24f, -16f));

                bar.handleRect.sizeDelta = Vector2.zero;
                bar.handleRect.anchoredPosition = Vector2.zero;

                Image handle = bar.handleRect.GetComponent<Image>();
                if (handle != null)
                {
                    handle.sprite = scrollHandleSprite;
                    handle.type = Image.Type.Simple;
                    handle.color = scrollHandleSprite != null ? Color.white : Pink;
                }

                ColorBlock cb = bar.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1f, 0.85f, 0.95f, 1f);
                cb.pressedColor = new Color(0.85f, 0.7f, 0.8f, 1f);
                cb.selectedColor = Color.white;
                bar.colors = cb;
            }

            scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

            // 위/아래 화살표
            Image arrows = MakeImage("ScrollArrows", win, new Vector2(0f, 1f), Vector2.zero,
                new Vector2(59f, listH), Color.white);
            SetRect(arrows.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(colX, listTop), new Vector2(59f, listH));
            arrows.sprite = scrollArrowSprite;
            if (scrollArrowSprite == null) arrows.enabled = false;

            MakeArrowButton(win, "ScrollUp", new Vector2(colX, listTop), +1);
            MakeArrowButton(win, "ScrollDown", new Vector2(colX, listTop - listH + 52f), -1);
        }
    }

    private void MakeArrowButton(Transform win, string name, Vector2 topLeft, int dir)
    {
        GameObject go = NewUIObject(name, win, typeof(Image), typeof(Button));
        RectTransform rt = go.GetComponent<RectTransform>();
        SetRect(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), topLeft, new Vector2(59f, 52f));

        Image img = go.GetComponent<Image>();
        img.color = Color.clear;

        go.GetComponent<Button>().onClick.AddListener(() => ScrollByRows(dir));
    }

    private void ScrollByRows(int dir)
    {
        if (scrollRect == null || content == null) return;

        RectTransform vp = scrollRect.viewport;
        float hidden = content.rect.height - (vp != null ? vp.rect.height : 0f);
        if (hidden <= 0f) return;

        float step = (Mathf.Max(110f, rowHeight) + 9f) / hidden;
        scrollRect.verticalNormalizedPosition =
            Mathf.Clamp01(scrollRect.verticalNormalizedPosition + dir * step);
    }

    // =====================================
    // Content 설정
    // =====================================

    private void ConfigureContent()
    {
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = new Vector2(0f, content.sizeDelta.y);

        VerticalLayoutGroup layout = content.GetComponent<VerticalLayoutGroup>();
        if (layout == null) layout = content.gameObject.AddComponent<VerticalLayoutGroup>();

        layout.spacing = 9f;
        layout.padding = new RectOffset(0, 0, 0, 0);
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();
        if (fitter == null) fitter = content.gameObject.AddComponent<ContentSizeFitter>();

        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    // =====================================
    // 업적 한 줄 만들기
    // =====================================

    private void ClearRows()
    {
        foreach (GameObject row in generatedRows)
        {
            if (row == null) continue;
            row.SetActive(false);
            Destroy(row);
        }
        generatedRows.Clear();
    }

    private Sprite GetIcon(AchievementManager manager, int id)
    {
        if (achievementIcons != null && id >= 1 && id <= achievementIcons.Length && achievementIcons[id - 1] != null)
            return achievementIcons[id - 1];

        return manager != null ? manager.GetIcon(id) : null;
    }

    private void CreateAchievementRow(AchievementManager manager, AchievementInfo info)
    {
        bool unlocked = manager.IsUnlocked(info.id);
        bool hidden = info.category == AchievementCategory.Hidden && !unlocked;
        float height = Mathf.Max(110f, rowHeight);

        GameObject row = NewUIObject("Achievement_" + info.id.ToString("00"), content,
            typeof(Image), typeof(LayoutElement));

        LayoutElement element = row.GetComponent<LayoutElement>();
        element.minHeight = height;
        element.preferredHeight = height;
        element.flexibleHeight = 0f;
        element.flexibleWidth = 1f;

        // 줄 테두리 (다원님 Achievement_box)
        Image bg = row.GetComponent<Image>();
        Sprite rowSprite = unlocked ? unlockedRowSprite : (lockedRowSprite != null ? lockedRowSprite : unlockedRowSprite);
        bg.sprite = rowSprite;
        bg.type = Image.Type.Simple;
        bg.color = unlocked ? Cyan : LockedRow;
        bg.raycastTarget = false;

        // 아이콘 (영우님 icon_01~30) - 왼쪽 칸 (0~203px)
        Sprite icon = GetIcon(manager, info.id);
        Image art = MakeImage("AchievementIcon", row.transform, new Vector2(0f, 0.5f),
            new Vector2(103f, 0f), new Vector2(108f, 112f), Color.white);
        art.preserveAspect = true;

        if (hidden)
        {
            // 히든 업적은 아직 못 얻었으면 "?" 로 가린다
            art.sprite = icon;
            art.color = new Color(0.32f, 0.32f, 0.38f, 1f);

            TMP_Text q = MakeText("HiddenMark", art.transform, "?", 72f, Color.white, new Vector2(108f, 112f));
            q.alignment = TextAlignmentOptions.Center;
            ApplyFont(q, true);
        }
        else if (icon != null)
        {
            art.sprite = icon;
            art.color = unlocked ? Color.white : new Color(0.55f, 0.55f, 0.6f, 1f);
        }
        else
        {
            art.color = Color.clear;
            TMP_Text fb = MakeText("FallbackIcon", art.transform, info.id.ToString("00"), 40f, Color.white, new Vector2(108f, 112f));
            fb.alignment = TextAlignmentOptions.Center;
        }

        // 제목 / 획득 조건
        string title = hidden ? "???" : info.title;
        string description = hidden ? "획득 조건: 알 수 없음" : info.condition;

        TMP_Text titleText = MakeStretchText("AchievementTitle", row.transform, title,
            Mathf.Max(15f, titleFontSize), Color.white, 245f, 200f, 2f, 52f);
        ApplyFont(titleText, true);

        TMP_Text descText = MakeStretchText("AchievementCondition", row.transform, description,
            Mathf.Max(12f, descriptionFontSize), DescColor, 245f, 200f, -52f, -6f);
        ApplyFont(descText, false);

        // 오른쪽 체크 / 자물쇠
        Sprite status = unlocked ? unlockedStatusSprite : lockedStatusSprite;
        Image st = MakeImage("AchievementStatus", row.transform, new Vector2(1f, 0.5f),
            new Vector2(-95f, 0f), unlocked ? new Vector2(77f, 74f) : new Vector2(60f, 73f),
            unlocked ? Cyan : Color.white);
        st.sprite = status;
        st.preserveAspect = true;
        if (status == null)
        {
            st.color = Color.clear;
            TMP_Text s = MakeText("StatusText", st.transform, unlocked ? "V" : "X", 40f,
                unlocked ? Cyan : Color.white, new Vector2(77f, 74f));
            s.alignment = TextAlignmentOptions.Center;
        }

        generatedRows.Add(row);
    }

    // =====================================
    // 도우미 함수
    // =====================================

    private void ApplyFont(TMP_Text text, bool bold)
    {
        TMP_FontAsset f = bold && titleFont != null ? titleFont : listFont;
        if (f != null) text.font = f;
        text.fontStyle = FontStyles.Normal;
    }

    private static void SetRect(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        if (rt == null) return;
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = pivot;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
    }

    private static void Stretch(RectTransform rt, float left, float right, float bottom, float top)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
        rt.localScale = Vector3.one;
    }

    private GameObject NewUIObject(string name, Transform parent, params System.Type[] extra)
    {
        System.Type[] types = new System.Type[extra.Length + 2];
        types[0] = typeof(RectTransform);
        types[1] = typeof(CanvasRenderer);
        for (int i = 0; i < extra.Length; i++) types[i + 2] = extra[i];

        GameObject go = new GameObject(name, types);
        go.layer = parent != null ? parent.gameObject.layer : 5;
        go.transform.SetParent(parent, false);
        return go;
    }

    private Image MakeImage(string name, Transform parent, Vector2 anchor, Vector2 offset, Vector2 size, Color color)
    {
        GameObject go = NewUIObject(name, parent, typeof(Image));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = offset;
        rt.sizeDelta = size;

        Image image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private TMP_Text MakeText(string name, Transform parent, string value, float fontSize, Color color, Vector2 size)
    {
        GameObject go = NewUIObject(name, parent, typeof(TextMeshProUGUI));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;

        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        if (listFont != null) text.font = listFont;
        else if (progressText != null && progressText.font != null) text.font = progressText.font;

        text.text = value;
        text.fontSize = fontSize;
        text.color = color;
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
        return text;
    }

    private TMP_Text MakeStretchText(string name, Transform parent, string value, float fontSize, Color color,
        float left, float right, float bottom, float top)
    {
        TMP_Text text = MakeText(name, parent, value, fontSize, color, Vector2.zero);
        RectTransform rt = text.rectTransform;
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, top);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        return text;
    }
}
