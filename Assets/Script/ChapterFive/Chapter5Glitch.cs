using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 챕터5 미니게임 화면 전용 지지직 연출 (씬에 따로 배치하지 않아도 챕터5가 시작되면 자동으로 생김)
///  1) 위쪽 미니게임 번호를 "MG??" 로 바꿈 (MG21~30 모두)
///  2) 화면 노이즈: 챕터4와 같은 빈도 (처음 12~20초 뒤, 그다음 10~20초마다 한 번)
///  3) 글자 지지직: 챕터5 선택 화면과 같은 방식
///     - 글자 몇 개가 잠깐(0.05~0.14초) #%&@$ 같은 문자로 깨졌다가 돌아옴
///     - MG?? 는 자주, 제목/설명은 가끔
/// </summary>
public class Chapter5Glitch : MonoBehaviour
{
    [Header("화면 노이즈 간격 (초) - 챕터4와 같은 값")]
    public float firstNoiseMin = 12f;
    public float firstNoiseMax = 20f;
    public float noiseIntervalMin = 10f;
    public float noiseIntervalMax = 20f;

    [Header("글자 지지직")]
    [Tooltip("MG?? 글자가 깨질 확률 (1초에 몇 번 정도)")]
    public float badgeGlitchPerSecond = 2.5f;
    [Tooltip("제목/설명 글자가 깨질 확률 (1초에 몇 번 정도)")]
    public float headerGlitchPerSecond = 0.5f;

    private const int ChapterNumber = 5;
    private const string HiddenNumber = "MG??";

    // 챕터5 선택 화면과 같은 깨짐 문자 (폰트에 있는 기본 문자만)
    private const string GlitchChars = "#%&@$*!?/|_=+01X";

    private static readonly Regex BadgePattern = new Regex(@"^MG(\d+|\?\?)$");

    private class Corrupted
    {
        public TMP_Text text;
        public string original;
        public Color originalColor;
        public float timer;
    }

    private readonly List<Corrupted> corrupted = new List<Corrupted>();

    private MinigameBase currentGame;
    private TMP_Text badgeText;
    private readonly List<TMP_Text> headerTexts = new List<TMP_Text>();

    private float nextNoiseTime;

    // =========================================
    // 자동 생성 (챕터4 연출과 같은 방식)
    // =========================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreate();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        TryCreate();
    }

    private static void TryCreate()
    {
        ChapterManager cm = Object.FindAnyObjectByType<ChapterManager>();
        if (cm == null || cm.chapterNumber != ChapterNumber)
            return;

        if (Object.FindAnyObjectByType<Chapter5Glitch>() != null)
            return;

        new GameObject("Chapter5Glitch").AddComponent<Chapter5Glitch>();
    }

    private void Start()
    {
        nextNoiseTime = Time.time + Random.Range(firstNoiseMin, firstNoiseMax);
    }

    private void OnDisable()
    {
        RestoreAll();
    }

    // =========================================
    // 매 프레임
    // =========================================

    private void Update()
    {
        FindCurrentGame();

        // 깨진 글자 되돌리기
        for (int i = corrupted.Count - 1; i >= 0; i--)
        {
            Corrupted c = corrupted[i];
            c.timer -= Time.unscaledDeltaTime;

            if (c.timer > 0f)
                continue;

            Restore(c);
            corrupted.RemoveAt(i);
        }

        if (currentGame == null)
            return;

        float dt = Time.unscaledDeltaTime;

        // MG?? 는 자주 지지직
        if (badgeText != null && Random.value < badgeGlitchPerSecond * dt)
            Corrupt(badgeText, true);

        // 제목/설명은 가끔
        if (headerTexts.Count > 0 && Random.value < headerGlitchPerSecond * dt)
            Corrupt(headerTexts[Random.Range(0, headerTexts.Count)], false);

        // 화면 노이즈 (챕터4와 같은 간격)
        if (Time.time >= nextNoiseTime)
        {
            nextNoiseTime = Time.time + Random.Range(noiseIntervalMin, noiseIntervalMax);
            C5Kit.PrepareNoise(currentGame.transform);
            C5Kit.PlayChapterNoise();
        }
    }

    // =========================================
    // 지금 떠 있는 미니게임 찾기 + MG?? 로 바꾸기
    // =========================================

    private void FindCurrentGame()
    {
        if (currentGame != null && currentGame.isActiveAndEnabled)
            return;

        RestoreAll();
        currentGame = null;
        badgeText = null;
        headerTexts.Clear();

        MinigameBase game = Object.FindAnyObjectByType<MinigameBase>();
        if (game == null)
            return;

        currentGame = game;

        foreach (TMP_Text t in game.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t == null)
                continue;

            string trimmed = t.text != null ? t.text.Trim() : "";

            if (badgeText == null && BadgePattern.IsMatch(trimmed))
            {
                t.text = HiddenNumber;
                badgeText = t;
                continue;
            }

            string n = t.gameObject.name;
            if (n == "C5_TitleText" || n == "C5_GuideText")
                headerTexts.Add(t);
        }
    }

    // =========================================
    // 글자 깨짐 (챕터5 선택 화면과 같은 방식)
    // =========================================

    private void Corrupt(TMP_Text t, bool flickerColor)
    {
        if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text))
            return;

        if (corrupted.Exists(x => x.text == t))
            return;

        string original = t.text;
        char[] chars = original.ToCharArray();
        int swaps = Random.Range(1, 4);

        for (int i = 0; i < swaps; i++)
        {
            int idx = Random.Range(0, chars.Length);
            if (char.IsWhiteSpace(chars[idx]) || chars[idx] == '<' || chars[idx] == '>')
                continue;
            chars[idx] = GlitchChars[Random.Range(0, GlitchChars.Length)];
        }

        Corrupted c = new Corrupted
        {
            text = t,
            original = original,
            originalColor = t.color,
            timer = Random.Range(0.05f, 0.14f)
        };

        t.text = new string(chars);

        if (flickerColor)
            t.color = RandomGlitchColor();

        corrupted.Add(c);
    }

    private void Restore(Corrupted c)
    {
        if (c.text == null)
            return;

        c.text.text = c.original;
        c.text.color = c.originalColor;
    }

    private void RestoreAll()
    {
        foreach (Corrupted c in corrupted)
            Restore(c);
        corrupted.Clear();
    }

    // 챕터5 선택 화면과 같은 색 (흰색 / 하늘 / 노랑 / 살짝 흐림)
    private static Color RandomGlitchColor()
    {
        float r = Random.value;
        if (r < 0.5f) return Color.white;
        if (r < 0.7f) return new Color(0.55f, 0.95f, 1f, 1f);
        if (r < 0.88f) return new Color(1f, 0.95f, 0.55f, 1f);
        return new Color(1f, 1f, 1f, Random.Range(0.6f, 0.85f));
    }
}
