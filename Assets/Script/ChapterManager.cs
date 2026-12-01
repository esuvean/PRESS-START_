
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using System.Collections;
using System.Collections.Generic;

public class ChapterManager : MonoBehaviour
{
    public Transform canvasTransform;

    public GameObject loadingPanel;
    public Image loadingBar;
    public TMP_Text loadingPercentText;

    public float loadingDuration = 0.35f;

    [System.Serializable]
    public class ChapterData
    {
        public string chapterName;
        public List<GameObject> minigamePrefabs;
    }

    public List<ChapterData> chapters;

    [Tooltip("Chapter1 Scene = 1 / Chapter2 Scene = 2 / Chapter3 Scene = 3")]
    public int chapterNumber = 1;

    [Header("Scene Settings")]
    public string mainSceneName = "MainScene";

    private int currentChapterIndex = 0;
    private int currentMinigameIndex = 0;

    private GameObject currentActiveGameInstance;
    private bool isTransitioning = false;

    // 최적화: 반복 생성하지 않고 재사용
    private static readonly WaitForSeconds MinigameLoadingWait =
        new WaitForSeconds(0.05f);

    private static readonly WaitForSeconds MainSceneLoadingWait =
        new WaitForSeconds(0.1f);

    private void OnEnable()
    {
        MinigameBase.OnGameSuccess += HandleMinigameSuccess;
        MinigameBase.OnGameFailure += HandleMinigameFailure;
    }

    private void OnDisable()
    {
        MinigameBase.OnGameSuccess -= HandleMinigameSuccess;
        MinigameBase.OnGameFailure -= HandleMinigameFailure;
    }

    private void Start()
    {
        // 기존 업적 이벤트 수신기 유지
        if (GetComponent<AchievementRunMonitor>() == null)
        {
            gameObject.AddComponent<AchievementRunMonitor>();
        }

        if (loadingPanel != null)
        {
            loadingPanel.SetActive(false);
        }

        ResetLoadingUI();

        // 저장된 진행도부터 시작
        ResumeFromSavedProgress();

        StartCurrentMinigame();
    }

    // 저장된 진행도 복구
    private void ResumeFromSavedProgress()
    {
        int done = SessionProgress.GetProgress(chapterNumber);

        if (done <= 0 ||
            done >= GetTotalMinigameCount() ||
            SessionProgress.IsChapterCompleted(chapterNumber))
        {
            return;
        }

        currentChapterIndex = 0;
        currentMinigameIndex = done;

        while (currentChapterIndex < chapters.Count &&
               chapters[currentChapterIndex] != null &&
               currentMinigameIndex >=
               chapters[currentChapterIndex].minigamePrefabs.Count)
        {
            currentMinigameIndex -=
                chapters[currentChapterIndex].minigamePrefabs.Count;

            currentChapterIndex++;
        }

        Debug.Log(
            $"Chapter {chapterNumber} - {done}번째 미니게임부터 이어서 시작"
        );
    }

    // 실패 화면 RETRY 버튼
    public void RestartCurrentMinigame()
    {
        if (isTransitioning)
            return;

        if (currentActiveGameInstance != null)
        {
            Destroy(currentActiveGameInstance);
            currentActiveGameInstance = null;
        }

        StartCurrentMinigame();
    }

    // 실패 화면 EXIT 버튼
    public void ExitToMainScene()
    {
        SessionProgress.openChapterSelectOnLoad = true;
        SceneManager.LoadScene(mainSceneName);
    }

    // 현재 미니게임 시작
    private void StartCurrentMinigame()
    {
        if (isTransitioning)
            return;

        if (currentChapterIndex >= chapters.Count)
        {
            CompleteChapter();
            return;
        }

        ChapterData activeChapter =
            chapters[currentChapterIndex];

        if (activeChapter == null)
        {
            Debug.LogError("ChapterData가 없습니다.");
            return;
        }

        if (currentMinigameIndex >=
            activeChapter.minigamePrefabs.Count)
        {
            Debug.Log(
                $"{activeChapter.chapterName} 완료!"
            );

            currentChapterIndex++;
            currentMinigameIndex = 0;

            StartCurrentMinigame();
            return;
        }

        GameObject gamePrefab =
            activeChapter.minigamePrefabs[currentMinigameIndex];

        if (gamePrefab == null)
        {
            Debug.LogError(
                $"Chapter {chapterNumber}의 " +
                $"{currentMinigameIndex}번 " +
                "미니게임 Prefab이 비어 있습니다."
            );

            return;
        }

        // 기존 프리팹 생성 방식 유지
        currentActiveGameInstance =
            Instantiate(gamePrefab, canvasTransform);

        MinigameBase gameScript =
            currentActiveGameInstance.GetComponent<MinigameBase>();

        if (gameScript != null)
        {
            // 업적 측정은 게임 시작 전에 실행해야 함
            AchievementRunMonitor.Begin(gameScript);

            gameScript.StartMinigame();
        }
        else
        {
            Debug.LogError(
                $"{gamePrefab.name}에 " +
                "MinigameBase 상속 스크립트가 없습니다."
            );
        }
    }

    // 미니게임 성공
    private void HandleMinigameSuccess()
    {
        if (isTransitioning)
            return;

        Debug.Log(
            $"Chapter {chapterNumber} - 미니게임 성공!"
        );

        if (currentActiveGameInstance != null)
        {
            Destroy(currentActiveGameInstance);
            currentActiveGameInstance = null;
        }

        currentMinigameIndex++;

        // 기존 진행도 계산 유지
        int completedGames = currentMinigameIndex;

        for (int i = 0; i < currentChapterIndex; i++)
        {
            if (chapters[i] != null &&
                chapters[i].minigamePrefabs != null)
            {
                completedGames +=
                    chapters[i].minigamePrefabs.Count;
            }
        }

        SessionProgress.SetProgress(
            chapterNumber,
            completedGames
        );

        Debug.Log(
            $"Chapter {chapterNumber} 진행도 : " +
            $"{SessionProgress.GetProgress(chapterNumber)}/" +
            $"{GetTotalMinigameCount()}"
        );

        StartCoroutine(LoadNextMinigame());
    }

    // 다음 미니게임 로딩
    private IEnumerator LoadNextMinigame()
    {
        isTransitioning = true;

        if (loadingPanel != null)
        {
            loadingPanel.SetActive(true);
        }

        ResetLoadingUI();

        float timer = 0f;

        // 최적화: 같은 퍼센트를 반복해서 쓰지 않음
        int lastDisplayedPercent = -1;

        while (timer < loadingDuration)
        {
            timer += Time.deltaTime;

            float progress = Mathf.Clamp01(
                timer / loadingDuration
            );

            // 로딩바는 부드럽게 계속 갱신
            if (loadingBar != null)
            {
                loadingBar.fillAmount = progress;
            }

            if (loadingPercentText != null)
            {
                int percent = Mathf.RoundToInt(
                    progress * 100f
                );

                if (percent != lastDisplayedPercent)
                {
                    loadingPercentText.text = percent + "%";
                    lastDisplayedPercent = percent;
                }
            }

            yield return null;
        }

        if (loadingBar != null)
        {
            loadingBar.fillAmount = 1f;
        }

        if (loadingPercentText != null)
        {
            loadingPercentText.text = "100%";
        }

        // 기존 0.05초 유지
        yield return MinigameLoadingWait;

        if (loadingPanel != null)
        {
            loadingPanel.SetActive(false);
        }

        isTransitioning = false;

        StartCurrentMinigame();
    }

    // 챕터 완료
    private void CompleteChapter()
    {
        if (isTransitioning)
            return;

        int totalGames = GetTotalMinigameCount();

        if (totalGames <= 0)
        {
            Debug.LogError(
                "[ChapterManager] 미니게임 프리팹이 없어 " +
                "챕터 완료를 처리하지 않습니다."
            );

            return;
        }

        // 기존 진행도 저장
        SessionProgress.SetProgress(
            chapterNumber,
            totalGames
        );

        SessionProgress.CompleteChapter(
            chapterNumber
        );

        // 챕터 클리어 업적 지급 유지
        if (AchievementManager.Instance != null)
        {
            AchievementManager.Instance.ReportChapterClear(
                chapterNumber
            );
        }
        else
        {
            Debug.LogWarning(
                "[Achievements] MainScene에서 시작해 " +
                "AchievementManager를 유지해야 합니다."
            );
        }

        Debug.Log(
            $"Chapter {chapterNumber} 최종 완료 : " +
            $"{SessionProgress.GetProgress(chapterNumber)}/" +
            $"{totalGames}"
        );

        // Chapter 1~5 완료 확인
        bool allCleared = true;

        for (
            int i = 1;
            i <= Mathf.Max(5, SessionProgress.TotalChapters);
            i++
        )
        {
            if (!SessionProgress.IsChapterCompleted(i))
            {
                allCleared = false;
            }
        }

        SessionProgress.openChapterSelectOnLoad =
            !allCleared;

        // All chapters cleared -> ending (EndingSequence.cs)
        if (allCleared)
        {
            isTransitioning = true;
            EndingSequence.Play(true);
            return;
        }

        StartCoroutine(ReturnToMainScene());
    }

    // 전체 미니게임 개수 계산
    private int GetTotalMinigameCount()
    {
        int total = 0;

        if (chapters == null)
            return 0;

        foreach (ChapterData chapter in chapters)
        {
            if (chapter != null &&
                chapter.minigamePrefabs != null)
            {
                total += chapter.minigamePrefabs.Count;
            }
        }

        return total;
    }

    // MainScene 복귀
    private IEnumerator ReturnToMainScene()
    {
        isTransitioning = true;

        if (loadingPanel != null)
        {
            loadingPanel.SetActive(true);
        }

        ResetLoadingUI();

        float timer = 0f;
        int lastDisplayedPercent = -1;

        while (timer < loadingDuration)
        {
            timer += Time.deltaTime;

            float progress = Mathf.Clamp01(
                timer / loadingDuration
            );

            if (loadingBar != null)
            {
                loadingBar.fillAmount = progress;
            }

            if (loadingPercentText != null)
            {
                int percent = Mathf.RoundToInt(
                    progress * 100f
                );

                if (percent != lastDisplayedPercent)
                {
                    loadingPercentText.text = percent + "%";
                    lastDisplayedPercent = percent;
                }
            }

            yield return null;
        }

        if (loadingBar != null)
        {
            loadingBar.fillAmount = 1f;
        }

        if (loadingPercentText != null)
        {
            loadingPercentText.text = "100%";
        }

        // 기존 0.1초 유지
        yield return MainSceneLoadingWait;

        SceneManager.LoadScene(mainSceneName);
    }

    // 미니게임 실패
    private void HandleMinigameFailure()
    {
        Debug.Log(
            $"Chapter {chapterNumber} - 미니게임 실패"
        );
    }

    // 로딩 UI 초기화
    private void ResetLoadingUI()
    {
        if (loadingBar != null)
        {
            loadingBar.fillAmount = 0f;
        }

        if (loadingPercentText != null)
        {
            loadingPercentText.text = "0%";
        }
    }
}
