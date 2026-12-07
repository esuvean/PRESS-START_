using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// 업적(트로피) 버튼을 화면마다 같은 자리(오른쪽 위)에 놓는다.
//  - 메인 화면       : 씬에 있는 버튼 그대로 (수빈님이 직접 옮긴 자리)
//  - 챕터 선택 화면   : 챕터1~4 / 챕터5 화면 둘 다 (톱니바퀴 바로 왼쪽)
//  - 설정 화면       : 메인 화면과 같은 자리
// 씬 파일은 건드리지 않고, 씬이 열릴 때 코드가 자동으로 배치한다.
public static class AchievementCornerButton
{
    // 메인 화면 트로피와 같은 자리 (1920x1080 화면 가운데 기준)
    public static readonly Vector2 MainCornerPos = new Vector2(810.6f, 424.3f);
    // 챕터 선택 화면: 오른쪽 위 톱니바퀴(853, 449) 바로 왼쪽
    public static readonly Vector2 ChapterSelectPos = new Vector2(773f, 449f); // 톱니바퀴와 간격 넉넉하게
    public static readonly Vector2 ButtonSize = new Vector2(54f, 54f); // 톱니바퀴(설정) 아이콘과 같은 크기
    // 설정 화면: 오른쪽 위에 X(닫기) + 그 왼쪽에 트로피 (챕터 선택 화면의 트로피·톱니바퀴와 같은 크기/자리)
    public static readonly Vector2 SettingsClosePos = new Vector2(853f, 449f);
    public static readonly Vector2 SettingsTrophyPos = new Vector2(773f, 449f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Setup(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Setup(scene);
    }

    private static void Setup(Scene scene)
    {
        if (!scene.IsValid()) return;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.Trim();

                // 챕터 선택 화면 (챕터1~4 / 챕터5 같은 패널)
                if (n == "CheckProgressPanel")
                {
                    Transform existing = t.Find("AchievementCornerButton");
                    if (existing == null)
                        CreateButton(t, ChapterSelectPos, 1f);
                }

                // 설정 화면 (메인 씬 설정 / 챕터 씬 설정 둘 다)
                if (n == "SettingsPanel" && t.GetComponent<SettingsController>() != null)
                {
                    Transform btn = t.Find("AchievementOpenButton");
                    if (btn == null) btn = t.Find("ACHIEVEMENTS");

                    if (btn == null) btn = t.Find("AchievementCornerButton");
                    if (btn != null)
                        StyleAsTrophy(btn as RectTransform, SettingsTrophyPos, 1f);
                    else
                        CreateButton(t, SettingsTrophyPos, 1f);

                    if (t.Find("SettingsCloseX") == null)
                        CreateCloseX(t);
                }
            }
        }
    }

    private static void CreateButton(Transform parent, Vector2 pos, float scale)
    {
        GameObject go = new GameObject("AchievementCornerButton",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        go.transform.SetAsLastSibling();

        RectTransform rt = (RectTransform)go.transform;
        StyleAsTrophy(rt, pos, scale);

        Button b = go.GetComponent<Button>();
        b.onClick.AddListener(() => Open(go.transform));
    }

    // 설정 닫기 X : 누르면 BACK 버튼과 똑같이 동작
    private static void CreateCloseX(Transform settingsPanel)
    {
        Button back = null;
        foreach (Button b in settingsPanel.GetComponentsInChildren<Button>(true))
        {
            if (b.name.Trim() == "BackButton") { back = b; break; }
        }

        GameObject go = new GameObject("SettingsCloseX",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.layer = settingsPanel.gameObject.layer;
        go.transform.SetParent(settingsPanel, false);
        go.transform.SetAsLastSibling();

        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = ButtonSize * 0.9f; // 트로피보다 살짝 작게
        rt.anchoredPosition = SettingsClosePos;

        Image img = go.GetComponent<Image>();
        AchievementResources res = AchievementResources.Get();
        if (res != null && res.closeSprite != null) img.sprite = res.closeSprite;
        img.preserveAspect = true;
        img.color = Color.white;

        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1f, 0.85f, 0.5f, 1f); // 마우스 올리면 트로피처럼 진해짐
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        cb.selectedColor = Color.white;
        btn.colors = cb;

        btn.onClick.AddListener(() =>
        {
            // BACK을 못 누르게 막아둔 상태(interactable 꺼짐)면 X도 동작하지 않게
            if (back != null && back.interactable) back.onClick.Invoke();
        });
    }

    private static void StyleAsTrophy(RectTransform rt, Vector2 pos, float scale)
    {
        if (rt == null) return;

        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.localScale = new Vector3(scale, scale, 1f);
        rt.localRotation = Quaternion.identity;
        rt.sizeDelta = ButtonSize;
        rt.anchoredPosition = pos;

        Image img = rt.GetComponent<Image>();
        if (img != null)
        {
            AchievementResources res = AchievementResources.Get();
            if (res != null && res.trophySprite != null) img.sprite = res.trophySprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = true;
        }

        // 글자(ACHIEVEMENTS)는 숨김
        foreach (TMP_Text t in rt.GetComponentsInChildren<TMP_Text>(true))
            t.gameObject.SetActive(false);
        foreach (Text t in rt.GetComponentsInChildren<Text>(true))
            t.gameObject.SetActive(false);

        // 마우스를 올리면 메인 화면처럼 색이 진해짐
        Button b = rt.GetComponent<Button>();
        if (b != null)
        {
            b.transition = Selectable.Transition.ColorTint;
            if (img != null) b.targetGraphic = img;
            ColorBlock cb = b.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 0.85f, 0.5f, 1f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            cb.selectedColor = Color.white;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.1f;
            b.colors = cb;
        }
    }

    /// <summary>
    /// 업적 기록 창 열기. 씬에 업적 창이 없으면 프리팹으로 만들어서 연다.
    /// </summary>
    public static void Open(Transform from)
    {
        AchievementUI selected = null;
        AchievementUI[] all = Object.FindObjectsByType<AchievementUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        foreach (AchievementUI ui in all)
        {
            if (ui != null && ui.achievementPanel != null && ui.gameObject.activeInHierarchy &&
                (from == null || ui.gameObject.scene == from.gameObject.scene))
            {
                selected = ui;
                break;
            }
        }

        if (selected == null)
        {
            foreach (AchievementUI ui in all)
            {
                if (ui != null && ui.achievementPanel != null && ui.gameObject.activeInHierarchy)
                {
                    selected = ui;
                    break;
                }
            }
        }

        if (selected == null)
        {
            AchievementResources res = AchievementResources.Get();
            if (res != null && res.achievementUIPrefab != null)
            {
                Canvas canvas = from != null ? from.GetComponentInParent<Canvas>() : null;
                Transform parent = canvas != null ? canvas.rootCanvas.transform : null;
                GameObject go = Object.Instantiate(res.achievementUIPrefab, parent, false);
                selected = go.GetComponent<AchievementUI>();
            }
        }

        if (selected == null)
        {
            Debug.LogError("[Achievement] 업적 창(AchievementUIController)을 찾지 못했습니다.");
            return;
        }

        selected.Open();
    }
}
