
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using CRTFilter;

public class StartMenuController : MonoBehaviour
{
    [Header("기존 패널")]
    public GameObject titlePanel;
    public GameObject chapterSelectPanel;
    public GameObject settingsPanel;

    [Header("인트로 연출 패널")]
    public GameObject noiseBackgroundPanel;
    public GameObject systemCheckPanel;
    public GameObject rebootPanel;

    [Header("인트로 텍스트")]
    public TMP_Text systemCheckTitle;
    public TMP_Text systemCheckText;
    public TMP_Text rebootText;

    [Header("타이핑 속도")]
    public float titleTypingSpeed = 0.08f;
    public float typingSpeed = 0.05f;

    [Header("초반 연출 소리 크기 (배경음악은 따로)")]
    [Tooltip("초반 지지직 노이즈 소리 크기 (예전 0.55)")]
    [Range(0f, 1f)] public float introNoiseVolume = 0.25f;
    [Tooltip("초반 타이핑 소리 크기 배율 (1 = 예전 크기)")]
    [Range(0f, 1f)] public float introTypingVolume = 0.5f;

    [Header("CRT 노이즈 시간")]
    public float firstNoiseDuration = 3f;
    public float secondNoiseBeforeText = 0.5f;
    public float finalNoiseDuration = 1.5f;

    public ChapterProgressUI chapterProgressUI;

    [Header("모니터 화면 (비워 두면 기존과 동일하게 동작)")]
    public MonitorViewController monitorView;

    [Header("챕터 씬 이름")]
    public string chapter1SceneName = "Chapter1";
    public string chapter2SceneName = "Chapter2";
    public string chapter3SceneName = "Chapter3";
    public string chapter4SceneName = "Chapter4";
    public string chapter5SceneName = "Chapter5";

    private bool introFinished = false;
    private bool sequencePlaying = false;

    // 최적화: 중복 씬 로딩 방지
    private bool chapterSceneLoading = false;

    // CRT Filter
    private CRTRendererFeature crtFilter;

    // 모니터 오른쪽 아래 버튼 3개 중 왼쪽 첫 번째 = 초반 연출 건너뛰기
    // (moniter.png 1920x1080 기준 첫 번째 버튼 위치: x 1216~1253, y 751~785 / 위에서부터)
    private static readonly Vector2 SkipButtonMin = new Vector2(1210f / 1920f, 1f - 791f / 1080f);
    private static readonly Vector2 SkipButtonMax = new Vector2(1259f / 1920f, 1f - 745f / 1080f);
    private RectTransform skipButtonArea;
    private Image skipButtonFlash;
    private bool zoomStarted = false;

    private void Start()
    {
        // 기존 CRT Renderer Feature 검색 유지
        crtFilter = Resources
            .FindObjectsOfTypeAll<CRTRendererFeature>()
            .FirstOrDefault(x => x.name == "CRT Filter");

        if (crtFilter == null)
        {
            Debug.LogWarning("CRT Filter를 찾지 못했습니다.");
        }
        else
        {
            TurnNoiseOff();
        }

        // 인트로 패널 초기화
        if (noiseBackgroundPanel != null)
            noiseBackgroundPanel.SetActive(false);

        if (systemCheckPanel != null)
            systemCheckPanel.SetActive(false);

        if (rebootPanel != null)
            rebootPanel.SetActive(false);

        CreateSkipButton();

        // 챕터 클리어 후 복귀
        if (SessionProgress.openChapterSelectOnLoad)
        {
            ShowChapterSelect();

            SessionProgress.openChapterSelectOnLoad = false;
        }
        // New Game으로 복귀한 경우
        else if (SessionProgress.skipIntroOnLoad)
        {
            ShowTitle();

            introFinished = true;
            SessionProgress.skipIntroOnLoad = false;
        }
        else
        {
            ShowTitle();
        }
    }

    // =========================================
    // 화면 전환
    // =========================================

    private void ShowTitle()
    {
        if (titlePanel != null)
            titlePanel.SetActive(true);

        if (chapterSelectPanel != null)
            chapterSelectPanel.SetActive(false);

        if (settingsPanel != null)
            settingsPanel.SetActive(false);
    }

    private void ShowChapterSelect()
    {
        if (titlePanel != null)
            titlePanel.SetActive(false);

        if (chapterSelectPanel != null)
            chapterSelectPanel.SetActive(true);

        if (settingsPanel != null)
            settingsPanel.SetActive(false);

        if (chapterProgressUI != null)
            chapterProgressUI.RefreshProgress();
    }

    // =========================================
    // START 버튼
    // =========================================

    public void OnClickStart()
    {
        if (sequencePlaying)
            return;

        GameSfx.PlayGameStart();

        if (!introFinished)
        {
            StartCoroutine(PlayIntroSequence());
        }
        else
        {
            ShowChapterSelect();
        }
    }

    // =========================================
    // 모니터 첫 번째 버튼 = 인트로 건너뛰기
    // =========================================

    private void CreateSkipButton()
    {
        if (monitorView == null || monitorView.monitorFrame == null)
            return;

        GameObject go = new GameObject("IntroSkipButton", typeof(RectTransform));
        go.layer = monitorView.monitorFrame.gameObject.layer;
        go.transform.SetParent(monitorView.monitorFrame, false);

        skipButtonArea = (RectTransform)go.transform;
        skipButtonArea.anchorMin = SkipButtonMin;
        skipButtonArea.anchorMax = SkipButtonMax;
        skipButtonArea.offsetMin = Vector2.zero;
        skipButtonArea.offsetMax = Vector2.zero;

        // 누를 때 살짝 어두워지는 효과 (평소엔 안 보임)
        skipButtonFlash = go.AddComponent<Image>();
        skipButtonFlash.color = new Color(0f, 0f, 0f, 0f);
        skipButtonFlash.raycastTarget = false;
    }

    private void Update()
    {
        if (skipButtonArea == null || !skipButtonArea.gameObject.activeInHierarchy)
            return;

        // 이미 연출이 끝났거나, 확대가 시작됐으면 무시
        if (introFinished || zoomStarted)
            return;

        if (!ClickedThisFrame(out Vector2 mouse))
            return;

        Canvas canvas = skipButtonArea.GetComponentInParent<Canvas>();
        Camera cam = (canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? canvas.rootCanvas.worldCamera
            : null;

        if (RectTransformUtility.RectangleContainsScreenPoint(skipButtonArea, mouse, cam))
            SkipIntro();
    }

    private static bool ClickedThisFrame(out Vector2 position)
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            position = Mouse.current.position.ReadValue();
            return true;
        }
        position = Vector2.zero;
        return false;
#else
        position = Input.mousePosition;
        return Input.GetMouseButtonDown(0);
#endif
    }

    // 인트로(노이즈 / SYSTEM CHECK / 정상화 메시지)를 바로 끝내고 모니터 확대로 넘어감
    private void SkipIntro()
    {
        // 진행 중인 인트로와 타이핑을 모두 멈춤
        StopAllCoroutines();

        TurnNoiseOff();

        if (noiseBackgroundPanel != null)
            noiseBackgroundPanel.SetActive(false);

        if (systemCheckPanel != null)
            systemCheckPanel.SetActive(false);

        if (rebootPanel != null)
            rebootPanel.SetActive(false);

        ShowTitle();

        sequencePlaying = true;
        StartCoroutine(FinishIntroAfterSkip());

        Debug.Log("[Intro] 모니터 버튼으로 초반 연출 건너뜀");
    }

    private IEnumerator FinishIntroAfterSkip()
    {
        zoomStarted = true;

        GameSfx.PlayGameStart();

        // 버튼이 눌린 느낌
        if (skipButtonFlash != null)
        {
            skipButtonFlash.color = new Color(0f, 0f, 0f, 0.35f);
            yield return new WaitForSecondsRealtime(0.12f);
            skipButtonFlash.color = new Color(0f, 0f, 0f, 0f);
        }

        if (monitorView != null)
        {
            yield return StartCoroutine(
                monitorView.PlayZoom()
            );
        }

        GameBgm.PlayMain();

        introFinished = true;
        sequencePlaying = false;
    }

    // =========================================
    // 기존 인트로 연출
    // 연출 시간 및 진행 순서 변경 없음
    // =========================================

    private IEnumerator PlayIntroSequence()
    {
        sequencePlaying = true;

        if (titlePanel != null)
            titlePanel.SetActive(false);

        // 첫 번째 노이즈
        if (noiseBackgroundPanel != null)
            noiseBackgroundPanel.SetActive(true);

        TurnNoiseOn();

        yield return new WaitForSeconds(2f);

        TurnNoiseOff();

        if (noiseBackgroundPanel != null)
            noiseBackgroundPanel.SetActive(false);

        yield return new WaitForSeconds(0.2f);

        // SYSTEM CHECK
        if (systemCheckPanel != null)
            systemCheckPanel.SetActive(true);

        if (systemCheckTitle != null)
            systemCheckTitle.text = "";

        if (systemCheckText != null)
            systemCheckText.text = "";

        if (systemCheckTitle != null)
        {
            yield return StartCoroutine(
                TypeText(
                    systemCheckTitle,
                    "SYSTEM CHECK",
                    titleTypingSpeed
                )
            );
        }

        yield return new WaitForSeconds(0.5f);

        if (systemCheckText != null)
        {
            yield return StartCoroutine(
                AppendText(
                    systemCheckText,
                    "게임을 시작할 수 없습니다.",
                    typingSpeed
                )
            );
        }

        yield return new WaitForSeconds(0.7f);

        if (systemCheckText != null)
        {
            yield return StartCoroutine(
                AppendText(
                    systemCheckText,
                    "\n\nSTART 명령이 정상적으로 인식되지 않습니다.",
                    typingSpeed
                )
            );
        }

        yield return new WaitForSeconds(2f);

        if (systemCheckPanel != null)
            systemCheckPanel.SetActive(false);

        // 두 번째 노이즈
        if (noiseBackgroundPanel != null)
            noiseBackgroundPanel.SetActive(true);

        TurnNoiseOn();

        yield return new WaitForSeconds(1.5f);

        TurnNoiseOff();

        if (noiseBackgroundPanel != null)
            noiseBackgroundPanel.SetActive(false);

        yield return new WaitForSeconds(0.2f);

        // 정상화 메시지
        if (rebootPanel != null)
            rebootPanel.SetActive(true);

        if (rebootText != null)
            rebootText.text = "";

        if (rebootText != null)
        {
            yield return StartCoroutine(
                AppendText(
                    rebootText,
                    "게임이 정상화되었습니다.",
                    0.06f
                )
            );
        }

        yield return new WaitForSeconds(0.5f);

        if (rebootText != null)
        {
            yield return StartCoroutine(
                AppendText(
                    rebootText,
                    "\n다시 시작합니다.",
                    0.06f
                )
            );
        }

        yield return new WaitForSeconds(1.5f);

        if (rebootPanel != null)
            rebootPanel.SetActive(false);

        // PRESS START 복귀
        ShowTitle();

        zoomStarted = true;   // 확대가 시작되면 건너뛰기 버튼은 더 이상 동작 안 함

        if (monitorView != null)
        {
            yield return StartCoroutine(
                monitorView.PlayZoom()
            );
        }

        GameBgm.PlayMain();

        introFinished = true;
        sequencePlaying = false;
    }

    // =========================================
    // CRT 노이즈 ON
    // =========================================

    private void TurnNoiseOn()
    {
        GameSfx.StartNoise(introNoiseVolume);

        if (crtFilter == null)
            return;

        crtFilter.SetActive(
            SettingsController.ScreenEffectsOn
        );

        crtFilter.noiseSize = 25f;
        crtFilter.noiseSpeed = 10f;
        crtFilter.noiseAlpha = 1f;

        crtFilter.glitchFrequency = 1f;
        crtFilter.glitchBands = 6;
        crtFilter.glitchPosition = 0f;
        crtFilter.glitchPositionFlicker = 0.45f;
        crtFilter.glitchMovementSpeed = 0f;
        crtFilter.glitchStrength = 0.7f;
        crtFilter.glitchNoise = 1.45f;
        crtFilter.glitchNoiseSpeed = 6f;
    }

    // =========================================
    // CRT 노이즈 OFF
    // =========================================

    private void TurnNoiseOff()
    {
        GameSfx.StopNoise();

        if (crtFilter == null)
            return;

        crtFilter.SetActive(false);
    }

    // =========================================
    // 타이핑 함수
    // =========================================

    private IEnumerator TypeText(
        TMP_Text target,
        string message,
        float speed
    )
    {
        target.text = "";

        foreach (char letter in message)
        {
            target.text += letter;

            GameSfx.PlayTyping(letter, introTypingVolume);

            yield return new WaitForSeconds(
                speed * Random.Range(0.6f, 1.4f)
            );
        }
    }

    private IEnumerator AppendText(
        TMP_Text target,
        string message,
        float speed
    )
    {
        foreach (char letter in message)
        {
            target.text += letter;

            GameSfx.PlayTyping(letter, introTypingVolume);

            yield return new WaitForSeconds(
                speed * Random.Range(0.6f, 1.4f)
            );
        }
    }

    // =========================================
    // 챕터 버튼
    // 기존 OnClick 함수명 전부 유지
    // =========================================

    public void OnClickChapter1()
    {
        Debug.Log("Chapter1 Scene으로 이동");

        RequestChapterSceneLoad(chapter1SceneName);
    }

    public void OnClickChapter2()
    {
        Debug.Log("Chapter2 Scene으로 이동");

        RequestChapterSceneLoad(chapter2SceneName);
    }

    public void OnClickChapter3()
    {
        Debug.Log("Chapter3 Scene으로 이동");

        RequestChapterSceneLoad(chapter3SceneName);
    }

    public void OnClickChapter4()
    {
        Debug.Log("Chapter4 Scene으로 이동");

        RequestChapterSceneLoad(chapter4SceneName);
    }

    // Chapter5SelectController에서 연결하는 함수 유지
    public void OnClickChapter5()
    {
        Debug.Log("Chapter5 Scene으로 이동");

        RequestChapterSceneLoad(chapter5SceneName);
    }

    // =========================================
    // 최적화: 챕터 씬 비동기 로딩
    // =========================================

    private void RequestChapterSceneLoad(string sceneName)
    {
        // 이미 다른 챕터를 로딩하고 있다면 무시
        if (chapterSceneLoading)
            return;

        chapterSceneLoading = true;

        StartCoroutine(
            LoadChapterSceneAsync(sceneName)
        );
    }

    private IEnumerator LoadChapterSceneAsync(
        string sceneName
    )
    {
        // 기존 LoadScene 대신 비동기 씬 로딩
        AsyncOperation operation =
            SceneManager.LoadSceneAsync(
                sceneName,
                LoadSceneMode.Single
            );

        if (operation == null)
        {
            Debug.LogError(
                "[StartMenuController] 씬 로딩 실패: " +
                sceneName
            );

            chapterSceneLoading = false;
            yield break;
        }

        // 씬 로딩이 완료될 때까지 프레임 양보
        while (!operation.isDone)
        {
            yield return null;
        }

        // 정상 로딩 시 기존 MainScene은 교체됨
    }

    // =========================================
    // 설정
    // =========================================

    public void OnClickSettings()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(true);
    }

    public void OnClickCloseSettings()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(false);
    }

    // =========================================
    // 종료
    // =========================================

    public void OnClickQuit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // =========================================
    // 설정 > EXIT > CONTINUE
    // =========================================

    public void ContinueFromSave()
    {
        if (sequencePlaying)
            return;

        ShowChapterSelect();

        if (!introFinished)
        {
            StartCoroutine(
                FinishIntroWithoutSequence()
            );
        }
    }

    private IEnumerator FinishIntroWithoutSequence()
    {
        sequencePlaying = true;

        if (monitorView != null)
        {
            yield return StartCoroutine(
                monitorView.PlayZoom()
            );
        }

        GameBgm.PlayMain();

        introFinished = true;
        sequencePlaying = false;
    }
}
