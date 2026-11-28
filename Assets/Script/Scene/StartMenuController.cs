
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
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
        GameSfx.StartNoise(0.55f);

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

            GameSfx.PlayTyping(letter);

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

            GameSfx.PlayTyping(letter);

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
