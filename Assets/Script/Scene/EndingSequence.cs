using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using CRTFilter;

/// <summary>
/// 엔딩 연출 (씬에 따로 배치하지 않아도 게임이 켜지면 자동으로 생김)
///  1. 화면 지지직 (노이즈)
///  2. "게임을 시작합니다."
///  3. 다시 노이즈
///  4. "이미 게임을 진행하셨습니다."
///  5. 모니터 화면에서 책상으로 줌아웃 → 영우님 모니터 부수기 애니메이션 (Resources/MonitorBreak)
///  6. 애니메이션이 끝나면 1.5초 뒤 게임 종료 (에디터에서는 Play 멈춤)
///
/// - 챕터1~5를 다 깨면 ChapterManager 가 EndingSequence.Play(true) 를 불러서 자동으로 나옴
/// - F9 : 어느 씬에서든 바로 엔딩 보기 (테스트용, 업적은 안 열림)
/// - 사운드: 노이즈 지지직 / 글자 타이핑 / 모니터 꺼짐 / 샷건 2번 / 키보드 날리기 / 얼굴 웅- / 유리 깨짐 / 연기 지직
///   → 그림 프레임 번호에 맞춰서 나옴 (아래 "엔딩 사운드" 칸의 숫자만 바꾸면 타이밍 조절 가능)
///   → 소리 파일: Resources/Sounds/ending_*.wav (기존 샷건·키캡·스파크·노이즈 소리를 섞어서 만듦)
/// </summary>
public class EndingSequence : MonoBehaviour
{
    // F9 테스트 키 사용 여부 (발표 빌드에서 막고 싶으면 false)
    public static bool AllowF9 = true;

    // F10 미니게임 넘기기 키 사용 여부
    public static bool AllowF10 = true;

    // F1 초반 연출 건너뛰기 키 사용 여부
    public static bool AllowF1 = true;

    private static void PlayMainMusicOnce(Scene s, LoadSceneMode m)
    {
        SceneManager.sceneLoaded -= PlayMainMusicOnce;
        GameBgm.PlayMain();
    }

    // 그림 프레임 속도 (초당 몇 장)
    public static float FramesPerSecond = 12f;

    // 모니터에 얼굴이 비치고 빨개지는 구간 (monitor_break_37 ~ 55) 을 몇 배 빠르게
    public static int FaceFirstFrame = 37;
    public static int FaceLastFrame = 55;
    public static float FaceSpeedUp = 3f;

    // =========================================
    // 엔딩 사운드 — 영우님 그림(monitor_break_??) 몇 번째 장에서 어떤 소리가 날지
    // =========================================
    public static int SfxCrtOffFrame = 1;              // 모니터 꺼짐 '퓨웅'
    public static int[] SfxSlamFrames = { 17, 22 };    // 주먹으로 키보드 '쾅!' (2번)
    public static int SfxKeyboardFlyFrame = 31;        // 키보드 옆으로 날려서 떨어짐 '와르르'
    public static int SfxFaceFrame = 37;               // 꺼진 화면에 얼굴 비침 '웅-'
    public static int SfxGlassFrame = 60;              // 모니터 화면 주먹으로 깨기 '와장창'
    public static int SfxPullOutFrame = 65;            // 주먹 빼낼 때 '파직'
    public static float EndingSfxVolume = 1f;          // 엔딩 소리 전체 크기

    // 영우님 그림(1920x1080)에서 모니터 화면 영역 (왼쪽 위 기준 픽셀)
    private const float HoleLeft = 488f, HoleRight = 1435f, HoleTop = 95f, HoleBottom = 705f;
    private const float ArtW = 1920f, ArtH = 1080f;

    private static EndingSequence runner;
    private bool playing;

    private CRTRendererFeature[] crtFilters = new CRTRendererFeature[0];
    private RawImage noiseImage;
    private Texture2D noiseTex;
    private bool noiseOn;
    private float noiseTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (runner != null) return;
        GameObject go = new GameObject("EndingSequence");
        DontDestroyOnLoad(go);
        runner = go.AddComponent<EndingSequence>();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // 엔딩은 항상 MainScene 에서 재생 (초반 연출과 똑같은 노이즈 에셋 / 카메라를 쓰기 위해)
    private static bool pendingEnding;
    private static bool pendingReal;

    private static void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (runner == null) return;
        runner.playing = false;
        if (pendingEnding)
        {
            pendingEnding = false;
            runner.StartCoroutine(runner.RunNextFrame(pendingReal));
        }
    }

    private IEnumerator RunNextFrame(bool realEnding)
    {
        yield return null; // StartMenuController.Start() 가 먼저 돌게
        yield return Run(realEnding);
    }

    /// <summary>엔딩 시작. realEnding = true 면 업적(엔딩 보기)도 열림</summary>
    public static void Play(bool realEnding)
    {
        if (runner == null) Boot();
        if (runner.playing || pendingEnding) return;
        runner.playing = true;

        // MainScene 을 (전체 화면 타이틀 상태로) 새로 열고 거기서 엔딩 시작
        pendingEnding = true;
        pendingReal = realEnding;
        Time.timeScale = 1f;
        SessionProgress.openChapterSelectOnLoad = false;
        SessionProgress.skipIntroOnLoad = true;
        GameBgm.StopMusic();
        SceneManager.LoadScene("MainScene");
    }

    private void Update()
    {
        if (AllowF9 && !playing && Input.GetKeyDown(KeyCode.F9))
            Play(false);

        // F1 : 메인 화면의 초반 연출(모니터 / 노이즈 / SYSTEM CHECK) 건너뛰고 바로 게임 화면
        if (AllowF1 && !playing && Input.GetKeyDown(KeyCode.F1) &&
            FindAnyObjectByType<StartMenuController>() != null)
        {
            Time.timeScale = 1f;
            SessionProgress.openChapterSelectOnLoad = false;
            SessionProgress.skipIntroOnLoad = true;
            SceneManager.sceneLoaded += PlayMainMusicOnce;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        // F10 : 지금 하고 있는 미니게임 바로 통과 (빌드에서도 동작, Shift+F10 은 기존 시간 초과 테스트)
        if (AllowF10 && !playing && Input.GetKeyDown(KeyCode.F10) &&
            !Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift))
        {
            MinigameBase game = FindAnyObjectByType<MinigameBase>();
            if (game != null)
            {
                Time.timeScale = 1f; // 게임오버 화면 등으로 멈춰 있어도 넘어가게
                FailPanelController fail = FindAnyObjectByType<FailPanelController>();
                if (fail != null && fail.IsShowing) fail.SendMessage("Hide", SendMessageOptions.DontRequireReceiver);
                Time.timeScale = 1f;
                Debug.Log("[F10] 미니게임 넘기기: " + game.name);
                game.DebugSkip();
            }
        }

        // 노이즈 그림 지지직
        if (noiseOn && noiseImage != null)
        {
            noiseTimer -= Time.unscaledDeltaTime;
            if (noiseTimer <= 0f)
            {
                noiseTimer = 0.04f;
                FillNoise();
            }
        }
    }

    // =========================================
    // 연출 순서
    // =========================================
    private IEnumerator Run(bool realEnding)
    {
        playing = true;
        // 노이즈 필터는 게임 시간(Time.timeScale)으로 움직여서, 0으로 멈추면 노이즈도 멈춤
        // → 시간은 흐르게 두고, 미니게임만 멈춤
        Time.timeScale = 1f;
        foreach (MinigameBase mg in FindObjectsByType<MinigameBase>(FindObjectsSortMode.None))
            mg.enabled = false;
        FailPanelController failPanel = FindAnyObjectByType<FailPanelController>();
        if (failPanel != null && failPanel.IsShowing) failPanel.SendMessage("Hide", SendMessageOptions.DontRequireReceiver);
        Time.timeScale = 1f;
        GameBgm.StopMusic();

        // 지금 화면의 다른 것들은 멈추고 숨김 (엔딩이 끝나면 씬을 새로 불러옴)
        Chapter5Rules rules = FindAnyObjectByType<Chapter5Rules>();
        if (rules != null) rules.enabled = false;
        ShotgunController shotgun = FindAnyObjectByType<ShotgunController>();
        if (shotgun != null) { shotgun.StopAllCoroutines(); shotgun.enabled = false; }

        // 화면 만들기
        GameObject root = new GameObject("EndingCanvas", typeof(RectTransform));
        root.layer = 5;
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; // 항상 맨 위
        canvas.sortingOrder = 5000;
        endingGroup = root.AddComponent<CanvasGroup>();
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ArtW, ArtH);
        scaler.matchWidthOrHeight = 0.5f;
        root.AddComponent<GraphicRaycaster>();

        // 엔딩 업적 06 - 진짜 엔딩이든 F9 로 본 엔딩이든 엔딩을 보면 획득
        root.AddComponent<Achievement06_FinalEndingPanel>();

        Image black = MakeImage(root.transform, "Black", Color.black);
        Stretch(black.rectTransform);

        // 영우님 그림 (모니터 부수기) - 처음엔 숨김
        Sprite[] frames = Resources.LoadAll<Sprite>("MonitorBreak");
        System.Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
        Image art = MakeImage(root.transform, "MonitorBreakArt", Color.white);
        RectTransform artRT = art.rectTransform;
        artRT.anchorMin = artRT.anchorMax = new Vector2(0.5f, 0.5f);
        artRT.sizeDelta = new Vector2(ArtW, ArtH);
        art.preserveAspect = false;
        if (frames.Length > 0) art.sprite = frames[0];
        art.enabled = false;

        // 글자
        TextMeshProUGUI text = MakeText(root.transform);

        FindIntroNoise();
        noiseImage = MakeNoiseImage(root.transform);

        yield return Wait(0.3f);

        // 1. 노이즈
        NoiseOn();
        yield return Wait(1.5f);
        NoiseOff();
        yield return Wait(0.3f);

        // 2. 게임을 시작합니다. (초반 연출의 SYSTEM CHECK 를 뒤집은 느낌)
        yield return Type(text, "<size=80%><color=#9AA0A6>SYSTEM CHECK</color></size>\n\n", 0.06f);
        yield return Wait(0.4f);
        yield return Append(text, "START 명령이 정상적으로 인식되었습니다.", 0.05f);
        yield return Wait(0.8f);
        yield return Append(text, "\n\n게임을 시작합니다.", 0.08f);
        // 게임 시작 연출: 띠로링~ + 화면 번쩍 + 로딩바 (99%에서 멈춤)
        yield return GameStartFx(root.transform, text);
        text.text = "";

        // 3. 노이즈
        NoiseOn();
        yield return Wait(1.2f);
        NoiseOff();
        yield return Wait(0.4f);

        // 4. 이미 게임을 진행하셨습니다.
        yield return Type(text, "...", 0.35f);
        yield return Wait(0.6f);
        yield return Type(text, "이미 게임을 진행하셨습니다.", 0.08f);
        // 허탈한 느낌을 위해 아무 연출 없이 조용히
        yield return Wait(1.2f);
        yield return Append(text, "\n\n<size=70%><color=#9AA0A6>더 이상 시작할 게임이 없습니다.</color></size>", 0.06f);
        yield return Wait(1.8f);

        if (frames.Length == 0)
        {
            Debug.LogWarning("[Ending] Resources/MonitorBreak 그림을 찾지 못했습니다.");
        }
        else
        {
            // 5. 글자를 모니터 화면 안에 넣고 책상으로 줌아웃
            Vector2 holeCenter = new Vector2((HoleLeft + HoleRight) * 0.5f - ArtW * 0.5f,
                                             ArtH * 0.5f - (HoleTop + HoleBottom) * 0.5f);
            Vector2 holeSize = new Vector2(HoleRight - HoleLeft, HoleBottom - HoleTop);
            RectTransform canvasRT = (RectTransform)root.transform;
            Vector2 screen = canvasRT.rect.size;
            float targetZoom = Mathf.Max(screen.x / holeSize.x, screen.y / holeSize.y) * 1.05f;

            // 글자를 그림의 자식으로 (같이 작아지게)
            text.rectTransform.SetParent(artRT, false);
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            text.rectTransform.anchoredPosition = holeCenter;
            text.rectTransform.sizeDelta = holeSize;
            text.fontSize = text.fontSize / targetZoom;

            art.enabled = true;
            ApplyZoom(artRT, holeCenter, targetZoom, 1f);
            yield return Wait(0.3f);
            PlayEndingSfx("shotgun_whoosh", 0.35f); // 줌아웃 '휘익'

            float t = 0f;
            const float zoomTime = 1.6f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / zoomTime;
                float u = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                ApplyZoom(artRT, holeCenter, targetZoom, u);
                yield return null;
            }
            ApplyZoom(artRT, holeCenter, targetZoom, 0f);
            yield return Wait(0.5f);

            // 6. 모니터 꺼짐 → 부수기 애니메이션
            text.gameObject.SetActive(false);
            float frameTime = 1f / Mathf.Max(1f, FramesPerSecond);
            for (int i = 1; i < frames.Length; i++)
            {
                art.sprite = frames[i];
                PlayFrameSfx(i);
                // 모니터에 얼굴이 비치고 빨개지는 구간은 빨리 지나가게
                bool face = i >= FaceFirstFrame && i <= FaceLastFrame;
                yield return Wait(face ? frameTime / FaceSpeedUp : frameTime);
            }

            // 7. 부서진 모니터 구멍에서 연기가 피어오름 (여운)
            PlayEndingSfx("ending_smoke_crackle", 0.7f); // 지직… 쉬이익
            yield return Smoke(artRT, new Vector2((HoleLeft + HoleRight) * 0.5f - ArtW * 0.5f,
                                                  ArtH * 0.5f - (HoleTop + HoleBottom) * 0.5f));
        }

        // 마지막 장면 잠깐 보여 주고 게임 종료
        yield return Wait(0.4f);

        NoiseOff();
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false; // 에디터에서는 Play 멈춤
#else
        Application.Quit();
#endif
    }

    // =========================================
    // "게임을 시작합니다." 연출
    //   띠로링~ + 화면이 하얗게 번쩍 + 글자가 톡 커졌다 돌아옴
    //   → 아래에 로딩바가 차오르다가 99%에서 멈춤 (→ 노이즈로 이어짐)
    // =========================================
    // 로딩바 글자: 찬 칸은 밝은 초록 ■, 빈 칸은 어두운 ■
    private static string LoadingBar(int filled, int blocks, int percent)
    {
        return "LOADING  " + new string('■', filled) +
               "<color=#2A4A38>" + new string('■', blocks - filled) + "</color>  " + percent + "%";
    }

    private IEnumerator GameStartFx(Transform root, TextMeshProUGUI text)
    {
        GameSfx.PlayGameStart();

        // 하얀 번쩍
        Image flash = MakeImage(root, "StartFlash", new Color(1f, 1f, 1f, 0.75f));
        Stretch(flash.rectTransform);
        flash.raycastTarget = false;

        float t = 0f;
        while (t < 0.35f)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / 0.35f);
            flash.color = new Color(1f, 1f, 1f, 0.75f * (1f - u));
            // 글자 톡 (1.12배 → 1배)
            text.rectTransform.localScale = Vector3.one * Mathf.Lerp(1.12f, 1f, u);
            yield return null;
        }
        Destroy(flash.gameObject);
        text.rectTransform.localScale = Vector3.one;

        yield return Wait(0.3f);

        // 로딩바
        TextMeshProUGUI bar = MakeText(root);
        bar.rectTransform.anchoredPosition = new Vector2(0f, -330f); // 글자와 간격 넉넉하게
        bar.fontSize = 28f;
        bar.color = new Color(0.6f, 1f, 0.75f); // 초록빛 터미널 느낌

        const int blocks = 20;
        int shown = -1;
        t = 0f;
        const float fillTime = 1.3f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / fillTime;
            // 처음엔 빠르게, 끝으로 갈수록 느려짐 → 99% 에서 멈춤
            float p = Mathf.Min(0.99f, 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 2.2f));
            int percent = Mathf.FloorToInt(p * 100f);
            int filled = Mathf.FloorToInt(p * blocks);
            if (filled != shown)
            {
                shown = filled;
                GameSfx.PlayTyping('#', 0.5f); // 칸이 찰 때 작은 '틱'
            }
            bar.text = LoadingBar(filled, blocks, percent);
            yield return null;
        }

        // 99%에서 멈춘 채로 깜빡깜빡
        string stuck = LoadingBar(blocks - 1, blocks, 99);
        for (int i = 0; i < 4; i++)
        {
            bar.text = stuck;
            yield return Wait(0.28f);
            bar.text = "";
            yield return Wait(0.14f);
        }
        bar.text = stuck;
        yield return Wait(0.35f);
        Destroy(bar.gameObject);
    }

    // =========================================
    // 엔딩 사운드
    // =========================================
    private static void PlayEndingSfx(string name, float volume, float pitchJitter = 0f)
    {
        GameSfx.Play(name, volume * EndingSfxVolume, pitchJitter);
    }

    // 그림 i 번째 장이 나올 때 맞는 소리 재생
    private static void PlayFrameSfx(int i)
    {
        if (i == SfxCrtOffFrame) PlayEndingSfx("ending_crt_off", 0.8f);

        foreach (int hit in SfxSlamFrames)
        {
            if (i == hit - 3) PlayEndingSfx("shotgun_whoosh", 0.6f, 0.05f);   // 주먹 들어올림 '휙'
            if (i == hit)     PlayEndingSfx("shotgun_slam", 1f, 0.04f);       // '쾅!'
            if (i == hit + 1) PlayEndingSfx("shotgun_keycaps", 0.7f, 0.06f);  // 키캡 '타닥탁'
        }

        if (i == SfxKeyboardFlyFrame) PlayEndingSfx("ending_keyboard_crash", 0.9f);
        if (i == SfxFaceFrame)        PlayEndingSfx("ending_face_drone", 0.6f);
        if (i == SfxGlassFrame - 3)   PlayEndingSfx("shotgun_whoosh", 0.7f, 0.03f);  // 주먹 날아옴
        if (i == SfxGlassFrame)       PlayEndingSfx("ending_glass_break", 1f);
        if (i == SfxPullOutFrame)     PlayEndingSfx("spark", 0.5f, 0.08f);
    }

    // u = 1 : 모니터 화면이 전체 화면을 꽉 채움 / u = 0 : 책상 전체가 보임
    private static void ApplyZoom(RectTransform art, Vector2 holeCenter, float targetZoom, float u)
    {
        float zoom = Mathf.Pow(targetZoom, u);
        Vector2 holeTarget = Vector2.Lerp(holeCenter, Vector2.zero, u);
        art.localScale = Vector3.one * zoom;
        art.anchoredPosition = holeTarget - holeCenter * zoom;
    }

    // =========================================
    // 연기 (모니터 구멍에서 회색 연기 덩어리가 올라가며 퍼지고 사라짐)
    // =========================================
    public static float SmokeTime = 1.2f;   // 연기가 나오는 시간(초)

    private Sprite[] smokeSprites;
    private const float SmokePixel = 6f;      // 연기 도트 한 칸 크기 (화면 픽셀)
    private const int SmokeSpriteSize = 16;   // 연기 그림 가로세로 칸 수

    private struct Puff
    {
        public RectTransform rt; public Image img;
        public Vector2 vel, pos; public float age, life, size, spin, maxAlpha;
    }

    private IEnumerator Smoke(RectTransform parent, Vector2 center)
    {
        if (smokeSprites == null)
        {
            smokeSprites = new Sprite[4];
            for (int n = 0; n < smokeSprites.Length; n++) smokeSprites[n] = MakeSmokeSprite();
        }

        List<Puff> puffs = new List<Puff>();
        float t = 0f, spawn = 0f;
        float total = SmokeTime + 1.8f; // 마지막 연기가 사라질 때까지

        while (t < total)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            spawn -= dt;

            // 처음엔 조금 자주, 점점 드물게 (전체 7~8덩어리 정도)
            if (t < SmokeTime && spawn <= 0f)
            {
                spawn = Mathf.Lerp(0.12f, 0.28f, t / SmokeTime);
                GameObject go = new GameObject("Smoke", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.layer = 5;
                go.transform.SetParent(parent, false);
                RectTransform rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                // 깨진 구멍 한가운데 근처에서 나옴
                rt.anchoredPosition = center + new Vector2(Random.Range(-60f, 60f), Random.Range(-30f, 20f));
                // 도트 느낌: 돌리지 않고 좌우만 가끔 뒤집음
                rt.localScale = new Vector3(Random.value < 0.5f ? -1f : 1f, 1f, 1f);
                Image img = go.GetComponent<Image>();
                img.raycastTarget = false;
                float g = Random.Range(0.62f, 0.78f);
                img.color = new Color(g, g, g * 0.97f, 0f); // 아주 살짝 따뜻한 회색
                float size = Random.Range(110f, 160f);
                img.sprite = smokeSprites[Random.Range(0, smokeSprites.Length)];
                rt.sizeDelta = Vector2.one * size;
                puffs.Add(new Puff
                {
                    rt = rt, img = img, pos = rt.anchoredPosition,
                    vel = new Vector2(Random.Range(-18f, 18f), Random.Range(70f, 120f)),
                    life = Random.Range(1.3f, 1.8f), size = size,
                    spin = Random.Range(-25f, 25f),
                    maxAlpha = Random.Range(0.3f, 0.45f)
                });
            }

            for (int k = puffs.Count - 1; k >= 0; k--)
            {
                Puff p = puffs[k];
                p.age += dt;
                float u = p.age / p.life;
                if (u >= 1f || p.rt == null)
                {
                    if (p.rt != null) Destroy(p.rt.gameObject);
                    puffs.RemoveAt(k);
                    continue;
                }
                // 올라갈수록 느려지고 옆으로 퍼짐
                p.vel.y *= 1f - 0.6f * dt;
                p.vel.x += Mathf.Sin(p.age * 2.2f + k) * 14f * dt;
                p.pos += p.vel * dt;
                // 도트 느낌: 위치/크기를 큰 픽셀 단위로 맞춤
                p.rt.anchoredPosition = new Vector2(Mathf.Round(p.pos.x / SmokePixel) * SmokePixel,
                                                    Mathf.Round(p.pos.y / SmokePixel) * SmokePixel);
                float grow = 1f - (1f - u) * (1f - u); // 처음엔 빨리, 나중엔 천천히 커짐
                float sz = p.size * Mathf.Lerp(0.5f, 2.6f, grow);
                sz = Mathf.Round(sz / (SmokePixel * SmokeSpriteSize)) * SmokePixel * SmokeSpriteSize;
                p.rt.sizeDelta = Vector2.one * Mathf.Max(sz, SmokePixel * SmokeSpriteSize);
                // 부드럽게 나타났다가 천천히 사라짐
                float a = u < 0.15f ? Mathf.SmoothStep(0f, 1f, u / 0.15f) : Mathf.SmoothStep(1f, 0f, (u - 0.15f) / 0.85f);
                a = Mathf.Ceil(a * 4f) / 4f; // 투명도도 단계별로 (도트 느낌)
                Color c = p.img.color;
                c.a = a * p.maxAlpha;
                p.img.color = c;
                puffs[k] = p;
            }
            yield return null;
        }

        foreach (Puff p in puffs)
            if (p.rt != null) Destroy(p.rt.gameObject);
    }

    // 도트 연기 덩어리 그림 (16x16 칸, 뭉게뭉게한 모양, 회색 3단계)
    private static Sprite MakeSmokeSprite()
    {
        const int n = SmokeSpriteSize;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[n * n];
        float ox = Random.Range(0f, 100f), oy = Random.Range(0f, 100f);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float fx = (x + 0.5f) / n, fy = (y + 0.5f) / n;
                float dx = fx - 0.5f, dy = (fy - 0.5f) * 1.1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                float noise = Mathf.PerlinNoise(ox + fx * 2.5f, oy + fy * 2.5f);
                float shape = d + (noise - 0.5f) * 0.7f;   // 울퉁불퉁한 테두리
                if (shape > 0.95f) { px[y * n + x] = new Color32(0, 0, 0, 0); continue; }

                // 안쪽 위가 밝고, 가장자리/아래가 어두운 3단계 회색
                float light = (1f - shape) * 0.7f + fy * 0.3f + (noise - 0.5f) * 0.3f;
                byte v; byte a;
                if (light > 0.62f)      { v = 235; a = 255; }
                else if (light > 0.38f) { v = 200; a = 230; }
                else                    { v = 160; a = 190; }
                px[y * n + x] = new Color32(v, v, v, a);
            }
        tex.SetPixels32(px);
        tex.Apply(false);
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
    }

    private static IEnumerator Wait(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
    }

    private static IEnumerator Type(TMP_Text target, string message, float speed)
    {
        target.text = "";
        yield return Append(target, message, speed);
    }

    // 글자를 하나씩 덧붙임 (<color> 같은 태그는 한 번에 넣음)
    private static IEnumerator Append(TMP_Text target, string message, float speed)
    {
        for (int i = 0; i < message.Length; i++)
        {
            if (message[i] == '<')
            {
                int close = message.IndexOf('>', i);
                if (close > i) { target.text += message.Substring(i, close - i + 1); i = close; continue; }
            }
            target.text += message[i];
            if (message[i] == '\n' || message[i] == ' ') continue;
            GameSfx.PlayTyping(message[i]); // 초반 연출이랑 같은 타자 소리
            yield return new WaitForSecondsRealtime(speed * Random.Range(0.6f, 1.4f));
        }
    }

    // =========================================
    // 노이즈 (초반 연출과 같은 CRT 설정 + 지지직 그림)
    // =========================================
    private CanvasGroup endingGroup;

    // 노이즈: 초반 연출과 똑같이 MainScene 의 NoiseBackgroundPanel(Canvas_IntroCRT) + "CRT Filter" 를 그대로 씀
    private GameObject introNoisePanel;
    private Canvas introNoiseCanvas;
    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();

    private void FindIntroNoise()
    {
        StartMenuController menu = FindAnyObjectByType<StartMenuController>();
        introNoisePanel = menu != null ? menu.noiseBackgroundPanel : null;
        introNoiseCanvas = introNoisePanel != null ? introNoisePanel.GetComponentInParent<Canvas>(true)?.rootCanvas : null;
        crtFilters = Resources.FindObjectsOfTypeAll<CRTRendererFeature>().Where(x => x.name == "CRT Filter").ToArray();
    }

    private void NoiseOn()
    {
        noiseOn = true;
        GameSfx.StartNoise(0.5f * EndingSfxVolume); // 지지직 소리

        if (introNoisePanel == null)
        {
            // 혹시 MainScene 이 아닐 때만: 그림으로 만든 노이즈
            if (noiseImage != null) { FillNoise(); noiseImage.enabled = true; }
            return;
        }

        // 다른 화면은 잠깐 숨김 (Overlay 화면은 노이즈 위에 그려지므로)
        hiddenCanvases.Clear();
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!c.isRootCanvas || !c.enabled || c == introNoiseCanvas) continue;
            if (endingGroup != null && c.gameObject == endingGroup.gameObject) continue;
            c.enabled = false;
            hiddenCanvases.Add(c);
        }
        if (endingGroup != null) endingGroup.alpha = 0f;
        if (introNoiseCanvas != null) { introNoiseCanvas.gameObject.SetActive(true); introNoiseCanvas.enabled = true; }
        introNoisePanel.SetActive(true);

        // StartMenuController.TurnNoiseOn() 과 같은 값
        foreach (CRTRendererFeature crt in crtFilters)
        {
            if (crt == null) continue;
            crt.SetActive(SettingsController.ScreenEffectsOn);
            crt.noiseSize = 25f;
            crt.noiseSpeed = 10f;
            crt.noiseAlpha = 1f;
            crt.glitchFrequency = 1f;
            crt.glitchBands = 6;
            crt.glitchPosition = 0f;
            crt.glitchPositionFlicker = 0.45f;
            crt.glitchMovementSpeed = 0f;
            crt.glitchStrength = 0.7f;
            crt.glitchNoise = 1.45f;
            crt.glitchNoiseSpeed = 6f;
        }
    }

    private void NoiseOff()
    {
        noiseOn = false;
        GameSfx.StopNoise();
        if (noiseImage != null) noiseImage.enabled = false;
        foreach (CRTRendererFeature crt in crtFilters)
            if (crt != null) crt.SetActive(false);

        if (introNoisePanel != null) introNoisePanel.SetActive(false);
        foreach (Canvas c in hiddenCanvases)
            if (c != null) c.enabled = true;
        hiddenCanvases.Clear();
        if (endingGroup != null) endingGroup.alpha = 1f;
    }

    private RawImage MakeNoiseImage(Transform parent)
    {
        GameObject go = new GameObject("EndingNoise", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        RawImage img = go.GetComponent<RawImage>();
        Stretch(img.rectTransform);
        img.raycastTarget = false;
        if (noiseTex == null)
        {
            noiseTex = new Texture2D(NoiseW, NoiseH, TextureFormat.RGBA32, false);
            noiseTex.filterMode = FilterMode.Point;
            noisePixels = new Color32[NoiseW * NoiseH];
        }
        img.texture = noiseTex;
        img.color = Color.white;
        img.enabled = false;
        return img;
    }

    private const int NoiseW = 640, NoiseH = 360;
    private Color32[] noisePixels;

    // 초반 연출(모니터 안) 노이즈처럼: 한 줄 걸러 검은 줄(주사선) + 가로로 짧은 회색 대시들
    private void FillNoise()
    {
        if (noiseTex == null) return;
        Color32[] px = noisePixels;
        Color32 black = new Color32(0, 0, 0, 255);

        // 가끔 몇 줄이 옆으로 밀리는 글리치
        int glitchY = Random.value < 0.35f ? Random.Range(0, NoiseH) : -999;
        int glitchH = Random.Range(4, 30);
        int glitchShift = Random.Range(-30, 30);

        for (int y = 0; y < NoiseH; y++)
        {
            int row = y * NoiseW;
            if ((y & 1) == 1)
            {
                for (int x = 0; x < NoiseW; x++) px[row + x] = black;
                continue;
            }

            int shift = (y >= glitchY && y < glitchY + glitchH) ? glitchShift : 0;
            int xx = 0;
            while (xx < NoiseW)
            {
                int run = Random.Range(2, 8);
                float r = Random.value;
                float v = r < 0.42f ? 0f
                        : r < 0.75f ? Random.Range(30f, 60f)
                        : r < 0.95f ? Random.Range(60f, 95f)
                        : Random.Range(95f, 125f);
                byte b = (byte)v;
                Color32 c = new Color32(b, b, b, 255);
                for (int k = 0; k < run && xx < NoiseW; k++, xx++)
                {
                    int tx = ((xx + shift) % NoiseW + NoiseW) % NoiseW;
                    px[row + tx] = c;
                }
            }
        }
        noiseTex.SetPixels32(px);
        noiseTex.Apply(false);
    }

    // =========================================
    // UI 만들기
    // =========================================
    private static Image MakeImage(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = true; // 뒤에 있는 버튼 클릭 막기
        return img;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static TextMeshProUGUI MakeText(Transform parent)
    {
        GameObject go = new GameObject("EndingText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        Stretch(tmp.rectTransform);

        ChapterFxResources res = Resources.Load<ChapterFxResources>("ChapterFxResources");
        if (res != null && res.failFont != null) tmp.font = res.failFont;

        tmp.text = "";
        tmp.fontSize = 64f;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }
}
