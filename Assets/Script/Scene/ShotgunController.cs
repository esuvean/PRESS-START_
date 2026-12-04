using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 챕터 씬에서 미니게임 실수가 일정 횟수 쌓이면
/// 전체 화면 → 책상으로 줌아웃 → 샷건(키보드 내리치기) → 다시 줌인 해서 게임을 이어간다.
/// 기존 미니게임 오브젝트의 부모는 바꾸지 않고, 연출하는 동안만 크기/위치를 조정한 뒤 원래대로 되돌린다.
/// </summary>
public class ShotgunController : MonoBehaviour
{
    [Header("발동 조건")]
    [Tooltip("처음 샷건이 나오는 실수 횟수")]
    public int firstThreshold = 5;
    [Tooltip("그 다음부터는 실수 몇 번마다 나올지")]
    public int repeatThreshold = 7;
    [Tooltip("미니게임을 깨면 실수 횟수를 0으로")]
    public bool resetOnSuccess = true;
    [Tooltip("제한 시간이 다 되면 바로 샷건")]
    public bool shotgunOnTimeOut = false;
    [Tooltip("제한 시간이 다 되면 실패 화면(게임오버) 먼저 보여 주고 그 다음 샷건")]
    public FailPanelController failPanel;
    [Tooltip("게임오버 화면을 보여 준 뒤 샷건이 시작되기까지 기다리는 시간(초)")]
    public float gameOverHoldBeforeShotgun = 1f;

    [Header("연결 (자동 설정 메뉴가 채워 줌)")]
    public Canvas gameCanvas;                 // 미니게임들이 들어가는 기존 Canvas
    public GameObject monitorFrameCanvas;     // Canvas_MonitorFrame
    public RectTransform monitorFrame;        // 책상+모니터 Image
    public RectTransform monitorHole;         // 모니터 화면 영역
    public List<Sprite> shotgunFrames = new List<Sprite>();

    [Header("두 번 내려치기 (실패가 많이 쌓이면)")]
    [Tooltip("(예전 설정, 지금은 안 씀) → 아래 '실패 횟수에 따라 애니메이션 바꾸기' 사용")]
    public int twiceAfterFailures = 15;
    [Tooltip("비워 두면 Resources/ShotgunTwice 폴더의 그림(shotgun_twice_00~17)을 자동 사용")]
    public List<Sprite> shotgunTwiceFrames = new List<Sprite>();
    [Tooltip("두 번 치기 그림에서 주먹이 키보드에 닿는 프레임 번호들 (0부터)")]
    public int[] twiceImpactFrames = { 8, 13 };

    [Header("실패 횟수에 따라 애니메이션 바꾸기")]
    [Tooltip("샷건이 이 횟수째부터는 양손 샷건 (예: 5 = 다섯 번째 실패부터)")]
    public int twiceFromCount = 5;
    [Tooltip("샷건이 이 횟수째에 키보드 밀기를 처음 보여주고, 그 다음부터는 세 가지 중 랜덤")]
    public int swipeFromCount = 10;

    [Header("챕터5 실패 (에러 5번으로 처음부터) 연출")]
    [Tooltip("챕터5 샷건은 평소보다 얼마나 세게 흔들지")]
    public float rageShakeMultiplier = 2.2f;
    [Tooltip("챕터5 샷건 소리 크기 배율 (평소 1)")]
    public float rageVolume = 1.6f;

    [Header("키보드 밀기 (F4 테스트)")]
    [Tooltip("비워 두면 Resources/KeyboardSwipe 폴더의 그림(keyboard_swipe_00~15)을 자동 사용")]
    public List<Sprite> keyboardSwipeFrames = new List<Sprite>();
    [Tooltip("(예전 설정, 지금은 안 씀) → 아래 '스으윽' / '쿵' 프레임 사용")]
    public int swipeImpactFrame = 12;
    [Tooltip("키보드를 잡고 '스으윽' 미는 소리가 시작되는 프레임 (0부터)")]
    public int swipeSlideFrame = 11;
    [Tooltip("키보드가 책상 밖으로 떨어져 '쿵!' 하는 프레임 (0부터, 화면 흔들림)")]
    public int swipeDropFrame = 14;
    [Tooltip("비워 두면 Resources/Sounds/keyboard_slide 자동 사용")]
    public AudioClip swipeSlideSound;
    [Tooltip("비워 두면 Resources/Sounds/keyboard_drop 자동 사용")]
    public AudioClip swipeDropSound;
    private List<Sprite> overrideFrames;   // 이번 한 번만 다른 그림으로 재생할 때
    private bool rageMode;                 // 챕터5 실패 연출 중

    // 이번 플레이에서 샷건이 나온 횟수 (챕터가 바뀌어도 이어서 셈, 게임을 껐다 켜면 0)
    private static int shotgunCount = 0;
    public static int ShotgunCount => shotgunCount;

    // 이번 플레이 전체에서 쌓인 실패 횟수 (챕터가 바뀌어도 이어서 셈, 게임을 껐다 켜면 0)
    private static int totalFailures = 0;
    public static int TotalFailures => totalFailures;

    [Header("연출 시간")]
    public float zoomOutDuration = 0.8f;
    public float holdBeforeSlam = 0.3f;
    public float framesPerSecond = 12f;
    [Tooltip("주먹이 키보드에 닿는 프레임 번호 (0부터)")]
    public int impactFrame = 7;
    public float holdAfterSlam = 0.4f;
    public float zoomInDuration = 0.8f;
    public float shakeStrength = 25f;
    public float shakeDuration = 0.35f;

    [Header("사운드 (선택)")]
    public AudioSource audioSource;
    public AudioClip slamSound;
    [Tooltip("주먹을 내려치는 '휙' 소리 (비워 두면 Resources/Sounds/shotgun_whoosh 자동 사용)")]
    public AudioClip whooshSound;
    [Tooltip("키캡이 튀어서 떨어지는 '타닥탁' 소리 (비워 두면 Resources/Sounds/shotgun_keycaps 자동 사용)")]
    public AudioClip keycapsSound;
    [Range(0f, 1f)] public float shotgunVolume = 1f;

    // 내부 상태
    private int mistakeCount = 0;
    private int timesTriggered = 0;
    private bool playing = false;

    private Image frameImage;
    private CanvasGroup frameGroup;
    private CanvasGroup gameGroup;
    private Vector3 frameRestPos;
    private Vector3 frameRestScale;
    private Vector2 shakeOffset;

    private class Saved
    {
        public RectTransform rect;
        public Vector3 pos;
        public Vector3 scale;
    }
    private readonly List<Saved> saved = new List<Saved>();

    private void Awake()
    {
        // 소리 준비 (Inspector에서 안 넣었으면 Resources/Sounds 폴더의 기본 소리 사용)
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
        }
        audioSource.ignoreListenerPause = true;
        if (slamSound == null) slamSound = Resources.Load<AudioClip>("Sounds/shotgun_slam");
        if (whooshSound == null) whooshSound = Resources.Load<AudioClip>("Sounds/shotgun_whoosh");
        if (keycapsSound == null) keycapsSound = Resources.Load<AudioClip>("Sounds/shotgun_keycaps");
        if (swipeSlideSound == null) swipeSlideSound = Resources.Load<AudioClip>("Sounds/keyboard_slide");
        if (swipeDropSound == null) swipeDropSound = Resources.Load<AudioClip>("Sounds/keyboard_drop");

        // 두 번 치기 그림 (Inspector에서 안 넣었으면 Resources/ShotgunTwice 에서 이름 순서대로)
        if (shotgunTwiceFrames == null || shotgunTwiceFrames.Count == 0)
        {
            Sprite[] loaded = Resources.LoadAll<Sprite>("ShotgunTwice");
            System.Array.Sort(loaded, (a, b) => string.CompareOrdinal(a.name, b.name));
            shotgunTwiceFrames = new List<Sprite>(loaded);
        }

        if (keyboardSwipeFrames == null || keyboardSwipeFrames.Count == 0)
        {
            Sprite[] loaded = Resources.LoadAll<Sprite>("KeyboardSwipe");
            System.Array.Sort(loaded, (a, b) => string.CompareOrdinal(a.name, b.name));
            keyboardSwipeFrames = new List<Sprite>(loaded);
        }

        if (monitorFrame != null)
        {
            frameImage = monitorFrame.GetComponent<Image>();
            frameGroup = monitorFrame.GetComponent<CanvasGroup>();
            if (frameGroup == null) frameGroup = monitorFrame.gameObject.AddComponent<CanvasGroup>();
            frameGroup.blocksRaycasts = false;
            frameGroup.interactable = false;
            frameRestPos = monitorFrame.localPosition;
            frameRestScale = monitorFrame.localScale;
            frameGroup.alpha = 0f; // 평소에는 안 보임 = 전체 화면 게임
        }

        if (monitorFrameCanvas != null)
            monitorFrameCanvas.SetActive(true);
    }

    private void OnEnable()
    {
        MinigameBase.OnMistake += HandleMistake;
        MinigameBase.OnGameSuccess += HandleSuccess;
        MinigameBase.OnTimeOut += HandleTimeOut;
    }

    private void OnDisable()
    {
        MinigameBase.OnMistake -= HandleMistake;
        MinigameBase.OnGameSuccess -= HandleSuccess;
        MinigameBase.OnTimeOut -= HandleTimeOut;
    }

    private void HandleTimeOut()
    {
        if (playing) return;
        if (failPanel != null && failPanel.IsShowing) return;
        if (!shotgunOnTimeOut && failPanel == null) return;
        // 자체 시간 규칙이 있는 미니게임(예: 안 누르고 기다리기, 사다리, 마지막 회로)은 제외
        if (ChapterFxBootstrap.UsesOwnTimeRule(FindAnyObjectByType<MinigameBase>())) return;
        totalFailures++; // 시간 초과도 실패 1번
        StartCoroutine(TimeOutRoutine());
    }

    // 시간 초과: 게임오버 화면 먼저 → 잠깐 보여 준 뒤 샷건 → 다시 원래 화면(게임오버 화면은 그대로 남음)
    private IEnumerator TimeOutRoutine()
    {
        if (failPanel != null)
        {
            failPanel.Show();
            if (shotgunOnTimeOut) failPanel.SetButtonsEnabled(false); // 샷건 끝날 때까지 버튼 잠금
            yield return new WaitForSecondsRealtime(gameOverHoldBeforeShotgun);
        }

        if (shotgunOnTimeOut)
            yield return StartCoroutine(PlayShotgun());

        if (failPanel != null)
            failPanel.SetButtonsEnabled(true);

        // 샷건이 끝나면 빨간 테두리도 꺼서 화면을 원래대로
        if (TimeWarningVignette.Instance != null)
            TimeWarningVignette.Instance.ClearUntilNextGame();
    }

    private void HandleSuccess()
    {
        if (resetOnSuccess) mistakeCount = 0;
    }

    private void HandleMistake()
    {
        if (playing) return;

        mistakeCount++;
        totalFailures++;
        int need = timesTriggered == 0 ? firstThreshold : repeatThreshold;

        if (mistakeCount >= need)
        {
            mistakeCount = 0;
            timesTriggered++;
            StartCoroutine(PlayShotgun());
        }
    }

    // Play 중 Inspector ⋮ 메뉴에서 바로 테스트
    [ContextMenu("Test Shotgun")]
    public void TestShotgun()
    {
        if (Application.isPlaying && !playing)
            StartCoroutine(PlayShotgun());
    }

    // 테스트 키 (빌드에서도 동작)
    private void Update()
    {
        // F2 : 샷건 한 번 / F3 : 양손 샷건(두 번) / F4 : 키보드 밀기  (실패 횟수는 안 셈)
        if (!playing)
        {
            if (Input.GetKeyDown(KeyCode.F2) && shotgunFrames.Count > 0)
            {
                overrideFrames = shotgunFrames;
                StartCoroutine(PlayShotgun());
            }
            else if (Input.GetKeyDown(KeyCode.F3) && shotgunTwiceFrames.Count > 0)
            {
                overrideFrames = shotgunTwiceFrames;
                StartCoroutine(PlayShotgun());
            }
            else if (Input.GetKeyDown(KeyCode.F4) && keyboardSwipeFrames.Count > 0)
            {
                overrideFrames = keyboardSwipeFrames;
                StartCoroutine(PlayShotgun());
            }
        }
        // 에디터 테스트용: Shift+F10 키로 시간 초과 흉내 (F10만 누르면 미니게임 넘기기)
        if (Input.GetKeyDown(KeyCode.F10) && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && !playing && (failPanel == null || !failPanel.IsShowing))
            StartCoroutine(TimeOutRoutine());
    }

    public IEnumerator PlayShotgun()
    {
        if (playing || gameCanvas == null || monitorFrame == null || monitorHole == null || monitorFrameCanvas == null)
            yield break;

        playing = true;

        // 샷건 소리가 잘 들리게 배경음악을 잠깐 작게
        GameBgm.Duck(true);

        // 게임 멈추고 클릭 막기
        float oldTimeScale = Time.timeScale;
        Time.timeScale = 0f;

        gameGroup = gameCanvas.GetComponent<CanvasGroup>();
        bool addedGroup = false;
        if (gameGroup == null) { gameGroup = gameCanvas.gameObject.AddComponent<CanvasGroup>(); addedGroup = true; }
        bool oldBlocks = gameGroup.blocksRaycasts;
        gameGroup.blocksRaycasts = false;

        // 실패 메시지를 잠깐 보여 준 뒤 시작
        yield return new WaitForSecondsRealtime(0.3f);

        // 지금 Canvas 안에 있는 것들(현재 미니게임 등)의 원래 값 저장
        saved.Clear();
        foreach (Transform child in gameCanvas.transform)
        {
            RectTransform rt = child as RectTransform;
            if (rt == null) continue;
            saved.Add(new Saved { rect = rt, pos = rt.localPosition, scale = rt.localScale });
        }

        // 실패(샷건) 횟수에 따라 애니메이션이 점점 세짐
        //   1 ~ 4번째 : 샷건 한 번 / 5 ~ 9번째 : 양손 샷건 / 10번째 : 키보드 밀기 / 11번째 ~ : 랜덤
        List<Sprite> frames;
        bool swipe;
        if (overrideFrames != null)
        {
            frames = overrideFrames;
            overrideFrames = null;
        }
        else
        {
            shotgunCount++;
            if (shotgunCount == swipeFromCount && keyboardSwipeFrames != null && keyboardSwipeFrames.Count > 0)
                frames = keyboardSwipeFrames;          // 10번째: 키보드 밀기 처음 보여주기
            else if (shotgunCount > swipeFromCount)
                frames = RandomFrames();               // 그 다음부터는 셋 중 랜덤
            else if (shotgunCount >= twiceFromCount && shotgunTwiceFrames != null && shotgunTwiceFrames.Count > 0)
                frames = shotgunTwiceFrames;
            else
                frames = shotgunFrames;
        }
        swipe = frames == keyboardSwipeFrames;
        int[] impacts = swipe ? new[] { swipeImpactFrame }
                      : frames == shotgunTwiceFrames ? twiceImpactFrames
                      : new[] { impactFrame };

        if (frameImage != null && frames.Count > 0)
            frameImage.sprite = frames[0];

        shakeOffset = Vector2.zero;
        ApplyFrame(1f);
        frameGroup.alpha = 1f;

        // 확대된 상태(구멍이 화면을 꽉 채운 상태)에서 시작해서 줌아웃
        yield return Zoom(1f, 0f, zoomOutDuration);

        yield return new WaitForSecondsRealtime(holdBeforeSlam);

        // 샷건 애니메이션
        float frameTime = 1f / Mathf.Max(1f, framesPerSecond);
        for (int i = 0; i < frames.Count; i++)
        {
            if (frameImage != null) frameImage.sprite = frames[i];

            // 키보드 밀기: '스으윽' 밀고 → 책상 밖으로 떨어져서 '쿵!'
            if (swipe)
            {
                if (i == swipeSlideFrame)
                    PlaySfx(swipeSlideSound, 0.9f);
                if (i == swipeDropFrame)
                {
                    PlaySfx(swipeDropSound, 1f);
                    if (rageMode) PlayRageBoom();
                    StartCoroutine(Shake());
                }
            }
            else
            foreach (int hit in impacts)
            {
                // 주먹을 내려치기 직전 / 키보드를 밀기 직전: '휙'
                if (i == Mathf.Max(0, hit - 3))
                    PlaySfx(whooshSound, 0.7f);

                // 키보드에 닿는 순간: '쾅!'
                if (i == hit)
                {
                    PlaySfx(slamSound, 1f);
                    if (rageMode) PlayRageBoom();
                    StartCoroutine(Shake());
                }

                // 키캡이 튀어서 떨어짐: '타닥 탁 탁'
                if (i == hit + 1)
                    PlaySfx(keycapsSound, swipe ? 0.9f : 0.6f);
            }

            float t = 0f;
            while (t < frameTime)
            {
                t += Time.unscaledDeltaTime;
                ApplyFrame(0f);
                yield return null;
            }
        }

        yield return new WaitForSecondsRealtime(holdAfterSlam);

        if (frameImage != null && frames.Count > 0)
            frameImage.sprite = frames[0];

        // 다시 줌인
        yield return Zoom(0f, 1f, zoomInDuration);

        // 원래대로 복구
        frameGroup.alpha = 0f;
        RestoreAll();

        gameGroup.blocksRaycasts = oldBlocks;
        if (addedGroup) Destroy(gameGroup);

        // 게임오버 화면이 떠 있으면 게임은 계속 멈춘 상태로 둔다 (RETRY/EXIT 누를 때까지)
        if (failPanel != null && failPanel.IsShowing)
            Time.timeScale = 0f;
        else
            Time.timeScale = oldTimeScale == 0f ? 1f : oldTimeScale;
        // 배경음악 원래 크기로 (서서히)
        GameBgm.Duck(false);

        playing = false;
    }

    // 샷건 한 번 / 양손 샷건 / 키보드 밀기 중 랜덤 (그림이 없는 건 빼고)
    private List<Sprite> RandomFrames()
    {
        List<List<Sprite>> pool = new List<List<Sprite>>();
        if (shotgunFrames != null && shotgunFrames.Count > 0) pool.Add(shotgunFrames);
        if (shotgunTwiceFrames != null && shotgunTwiceFrames.Count > 0) pool.Add(shotgunTwiceFrames);
        if (keyboardSwipeFrames != null && keyboardSwipeFrames.Count > 0) pool.Add(keyboardSwipeFrames);
        if (pool.Count == 0) return shotgunFrames;
        return pool[Random.Range(0, pool.Count)];
    }

    // 효과음 재생 (설정의 SFX 볼륨 반영)
    private void PlaySfx(AudioClip clip, float scale)
    {
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip, shotgunVolume * scale * GameSfx.SfxScale * (rageMode ? rageVolume : 1f));
    }

    // 챕터5 전용: 낮고 묵직한 '쿵!' 을 한 겹 더 (같은 소리를 낮은 음으로)
    private AudioSource rageSource;
    private void PlayRageBoom()
    {
        if (slamSound == null) return;
        if (rageSource == null)
        {
            rageSource = gameObject.AddComponent<AudioSource>();
            rageSource.playOnAwake = false;
            rageSource.ignoreListenerPause = true;
        }
        rageSource.pitch = 0.62f;
        rageSource.PlayOneShot(slamSound, shotgunVolume * GameSfx.SfxScale * rageVolume);
        GameSfx.StartNoise(0.45f);
        StartCoroutine(StopNoiseLater(0.35f));
    }

    private IEnumerator StopNoiseLater(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        GameSfx.StopNoise();
    }

    /// <summary>
    /// 챕터5에서 에러 5번으로 처음부터 돌아갈 때 쓰는 더 센 샷건.
    /// 소리가 더 크고 낮은 '쿵'이 겹치고, 화면이 더 크게 흔들린다.
    /// 챕터5 실패 횟수가 늘수록 양손 샷건 → 키보드 밀기로 바뀐다.
    /// </summary>
    public IEnumerator PlayRage(int chapter5Fails)
    {
        if (playing) yield break;

        if (chapter5Fails >= 3 && keyboardSwipeFrames != null && keyboardSwipeFrames.Count > 0)
            overrideFrames = keyboardSwipeFrames;
        else if (shotgunTwiceFrames != null && shotgunTwiceFrames.Count > 0)
            overrideFrames = shotgunTwiceFrames;

        float oldShake = shakeStrength;
        float oldDuration = shakeDuration;
        shakeStrength = oldShake * rageShakeMultiplier;
        shakeDuration = oldDuration * 1.6f;
        rageMode = true;

        yield return StartCoroutine(PlayShotgun());

        rageMode = false;
        overrideFrames = null;
        shakeStrength = oldShake;
        shakeDuration = oldDuration;
    }

    // u = 0 : 책상 전체가 보이는 상태 / u = 1 : 모니터 화면이 전체 화면을 꽉 채운 상태
    private IEnumerator Zoom(float from, float to, float duration)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, duration);
            float u = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
            ApplyFrame(u);
            yield return null;
        }
        ApplyFrame(to);
    }

    private float currentU = 0f;

    private void ApplyFrame(float u)
    {
        currentU = u;
        RectTransform parent = monitorFrame.parent as RectTransform;

        // 책상 상태(rest)에서의 구멍 위치
        monitorFrame.localPosition = frameRestPos;
        monitorFrame.localScale = frameRestScale;

        Vector3[] c = new Vector3[4];
        monitorHole.GetWorldCorners(c);
        Vector2 min = parent.InverseTransformPoint(c[0]);
        Vector2 max = parent.InverseTransformPoint(c[2]);
        Vector2 holeCenter = (min + max) * 0.5f;
        Vector2 holeSize = max - min;
        Vector2 screen = parent.rect.size;
        if (holeSize.x <= 0f || holeSize.y <= 0f) return;

        float targetZoom = Mathf.Max(screen.x / holeSize.x, screen.y / holeSize.y) * 1.05f;
        float zoom = Mathf.Pow(targetZoom, u);
        Vector2 holeFromPivot = holeCenter - (Vector2)frameRestPos;
        Vector2 holeTarget = Vector2.Lerp(holeCenter, parent.rect.center, u);
        Vector2 framePos = holeTarget - holeFromPivot * zoom + shakeOffset;

        monitorFrame.localScale = frameRestScale * zoom;
        monitorFrame.localPosition = new Vector3(framePos.x, framePos.y, frameRestPos.z);

        FitGameToHole();
    }

    // 기존 미니게임 화면을 모니터 구멍 안에 맞추기 (늘려서 꽉 채움)
    private void FitGameToHole()
    {
        Vector3[] c = new Vector3[4];
        monitorHole.GetWorldCorners(c);
        Canvas frameCanvas = monitorHole.GetComponentInParent<Canvas>().rootCanvas;
        Camera fcam = frameCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : frameCanvas.worldCamera;
        Vector2 sMin = RectTransformUtility.WorldToScreenPoint(fcam, c[0]);
        Vector2 sMax = RectTransformUtility.WorldToScreenPoint(fcam, c[2]);

        Canvas root = gameCanvas.rootCanvas;
        RectTransform canvasRT = root.transform as RectTransform;
        Camera cam = root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;

        Vector2 lMin, lMax;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, sMin, cam, out lMin);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, sMax, cam, out lMax);

        Vector2 size = canvasRT.rect.size;
        if (size.x <= 0f || size.y <= 0f) return;

        float sx = Mathf.Min((lMax.x - lMin.x) / size.x, 1f);
        float sy = Mathf.Min((lMax.y - lMin.y) / size.y, 1f);
        Vector2 center = (lMin + lMax) * 0.5f;

        foreach (Saved s in saved)
        {
            if (s.rect == null) continue;
            s.rect.localPosition = new Vector3(center.x + s.pos.x * sx, center.y + s.pos.y * sy, s.pos.z);
            s.rect.localScale = new Vector3(s.scale.x * sx, s.scale.y * sy, s.scale.z);
        }
    }

    private IEnumerator Shake()
    {
        float t = 0f;
        while (t < shakeDuration)
        {
            t += Time.unscaledDeltaTime;
            float power = shakeStrength * (1f - t / shakeDuration);
            shakeOffset = Random.insideUnitCircle * power;
            yield return null;
        }
        shakeOffset = Vector2.zero;
    }

    private void RestoreAll()
    {
        foreach (Saved s in saved)
        {
            if (s.rect == null) continue;
            s.rect.localPosition = s.pos;
            s.rect.localScale = s.scale;
        }
        saved.Clear();

        monitorFrame.localPosition = frameRestPos;
        monitorFrame.localScale = frameRestScale;
    }

    private void OnDestroy()
    {
        // 연출 중에 씬이 바뀌어도 게임이 멈춘 채로 남지 않게
        if (playing) Time.timeScale = 1f;
    }
}
