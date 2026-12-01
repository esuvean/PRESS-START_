using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 챕터5 실패 연출 "⚠ CRASH ⚠ / 이번 판은 다시 시작합니다"
///  - 패널이 번쩍이며 세로로 파팍 펴짐 → 흔들림 + 랜덤 글리치(글자 색 분리, 지지직 줄)
///  - 패널 양옆에 분홍/청록/노랑 노이즈 조각이 계속 지지직
///  - 아래 빨간 X 아이콘이 퐁 튀어나와 두근두근
///  - 끝날 때 브라운관 꺼지듯 납작해지며 사라짐
///  - 그림 파일 없이 전부 코드로 그림 (경고 삼각형도 코드로 그림)
/// 사용 (기다릴 때):   yield return C5CrashFx.Play(screen, font, "CRASH", "이번 판은 다시 시작합니다", 1.1f);
/// 사용 (안 기다릴 때): C5CrashFx.Show(this, screen, font, "ERROR", "필요 없는 문자입니다");
///  - screen/font 를 null 로 주면 미니게임 오브젝트와 그 글꼴을 자동으로 씀
/// </summary>
public static class C5CrashFx
{
    static readonly Color Pink = new Color32(255, 45, 149, 255);
    static readonly Color PinkDim = new Color32(255, 45, 149, 70);
    static readonly Color Cyan = new Color32(25, 220, 245, 255);
    static readonly Color Yellow = new Color32(255, 232, 26, 255);
    static readonly Color PanelFill = new Color32(78, 10, 46, 240);
    static readonly Color Red = new Color32(225, 28, 58, 255);
    static readonly Color RedLight = new Color32(255, 110, 130, 255);
    static readonly Color XColor = new Color32(255, 215, 222, 255);

    // 크기 (1920x1080 화면 기준)
    const float PanelW = 815f, PanelH = 205f;
    static readonly Vector2 DefaultCenter = new Vector2(0f, 40f);   // 패널 가운데 (화면 기준)
    const float XIconGap = 165f;                                    // 패널 가운데 → X 아이콘 거리
    const float MaxTitleWidth = 560f;                               // 제목이 길면 글씨를 줄여서 이 안에 맞춤
    const float Scale = 0.8f;                                       // 전체 크기 (1 = 원래 크기)
    const bool ShowXIcon = false;                                   // 아래 빨간 X 아이콘 표시 여부
    const float TitleSize = 96f, SubSize = 38f;
    const float TitleY = 32f, SubY = -42f;
    const int NoiseCount = 30;

    static Sprite triangleSprite;

    class Parts
    {
        public GameObject root;
        public CanvasGroup group;
        public RectTransform panel, xGroup;
        public Image flash, xGlow, triL, triR;
        public TextMeshProUGUI title, titleCyan, titleYellow, sub;
        public readonly List<Image> noise = new List<Image>();
        public readonly List<Image> scan = new List<Image>();
    }

    /// <summary>기다리지 않고 띄우기만 함 (게임은 계속 진행)</summary>
    public static Coroutine Show(MonoBehaviour host, RectTransform parent, TMP_FontAsset font, string titleText,
        string subText, float duration = 0.9f, Vector2? center = null)
    {
        if (host == null || !host.isActiveAndEnabled)
            return null;
        if (parent == null)
            parent = host.transform as RectTransform;
        if (parent == null)
        {
            Canvas cv = host.GetComponentInParent<Canvas>();
            if (cv == null) cv = host.GetComponentInChildren<Canvas>();
            if (cv != null) parent = cv.transform as RectTransform;
        }
        if (parent == null)
            return null;
        if (font == null)
            font = C5Kit.ResolveFont(host.transform, null);
        return host.StartCoroutine(Play(parent, font, titleText, subText, duration, center));
    }

    public static IEnumerator Play(RectTransform parent, TMP_FontAsset font, string titleText, string subText,
        float duration = 1.1f, Vector2? center = null, float glitchAmount = 0.6f)
    {
        Vector2 c = center ?? DefaultCenter;
        float PanelY = c.y;
        float XIconY = c.y - XIconGap;
        Parts p = Build(parent, font, titleText, subText, c);
        // 여기부터는 크기 조절된 Content 안 기준 좌표 (가운데 = 0,0)
        c = Vector2.zero;
        PanelY = 0f;
        XIconY = -XIconGap;

        float t = 0f, burstLeft = 0f, noiseTimer = 0f;
        const float outTime = 0.2f;
        float total = Mathf.Max(duration, 0.7f);

        while (t < total)
        {
            if (p.root == null)
                yield break;

            float dt = Time.deltaTime;
            t += dt;

            // 등장: 세로로 파팍
            float inT = Mathf.Clamp01(t / 0.16f);
            float sy = Mathf.Lerp(0.05f, 1f, EaseOutBack(inT));
            float sx = Mathf.Lerp(1.25f, 1f, 1f - Mathf.Pow(1f - inT, 3f));

            // 퇴장: 브라운관 꺼지듯
            float outK = Mathf.Clamp01((t - (total - outTime)) / outTime);
            if (outK > 0f)
            {
                sy *= Mathf.Lerp(1f, 0.02f, outK * outK);
                sx *= Mathf.Lerp(1f, 1.15f, outK);
            }
            p.panel.localScale = new Vector3(sx, sy, 1f);
            p.group.alpha = Mathf.Clamp01(t / 0.05f) * (1f - outK);
            p.flash.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.85f, 0f, t / 0.18f));

            // 흔들림
            float shakeAmp = 16f * Mathf.Clamp01(1f - t / 0.45f);
            Vector2 shake = Random.insideUnitCircle * shakeAmp;

            // 랜덤 글리치
            if (burstLeft <= 0f && Random.value < glitchAmount * dt * 9f)
                burstLeft = Random.Range(0.05f, 0.12f);
            bool burst = burstLeft > 0f || t < 0.2f;
            burstLeft -= dt;

            float jitterX = burst ? Random.Range(-10f, 10f) : 0f;
            p.panel.anchoredPosition = new Vector2(c.x + jitterX, PanelY) + shake;

            float split = burst ? Random.Range(5f, 12f) : 1.5f;
            p.titleCyan.rectTransform.anchoredPosition = new Vector2(-split, TitleY + (burst ? Random.Range(-2f, 2f) : 0f));
            p.titleYellow.rectTransform.anchoredPosition = new Vector2(split, TitleY);
            p.titleCyan.alpha = burst ? 0.85f : 0.35f;
            p.titleYellow.alpha = burst ? 0.75f : 0.25f;
            p.title.alpha = (burst && Random.value < 0.25f) ? 0.4f : 1f;
            p.sub.rectTransform.anchoredPosition = new Vector2(burst ? Random.Range(-6f, 6f) : 0f, SubY);

            float triA = (burst && Random.value < 0.3f) ? 0.4f : 1f;
            p.triL.color = new Color(Pink.r, Pink.g, Pink.b, triA);
            p.triR.color = new Color(Pink.r, Pink.g, Pink.b, triA);

            for (int i = 0; i < p.scan.Count; i++)
            {
                p.scan[i].enabled = burst && Random.value < 0.6f;
                if (p.scan[i].enabled)
                    p.scan[i].rectTransform.anchoredPosition =
                        new Vector2(Random.Range(-20f, 20f), Random.Range(-PanelH / 2f, PanelH / 2f));
            }

            // X 아이콘
            float xT = Mathf.Clamp01((t - 0.1f) / 0.25f);
            float xs = EaseOutBack(xT) * (1f + 0.05f * Mathf.Sin(t * 18f));
            if (outK > 0f)
                xs *= 1f - outK;
            p.xGroup.localScale = Vector3.one * xs;
            p.xGroup.anchoredPosition = new Vector2(c.x + shake.x * 0.5f, XIconY + shake.y * 0.5f);
            p.xGlow.color = new Color(Red.r, Red.g, Red.b, 0.25f + 0.2f * Mathf.Sin(t * 18f));

            // 옆 노이즈
            noiseTimer -= dt;
            if (noiseTimer <= 0f)
            {
                noiseTimer = 0.04f;
                ScatterNoise(p, burst, outK, c);
            }

            yield return null;
        }

        if (p.root != null)
            Object.Destroy(p.root);
    }

    // =====================================================
    // 만들기
    // =====================================================
    static Parts Build(RectTransform parent, TMP_FontAsset font, string titleText, string subText, Vector2 c)
    {
        Parts p = new Parts();
        float PanelY = c.y;
        float XIconY = c.y - XIconGap;

        // 이전 연출이 아직 남아 있으면 지우고 새로 (연달아 틀렸을 때)
        Transform old = parent.Find("RT_CrashFx");
        if (old != null)
        {
            old.name = "RT_CrashFx_old";
            Object.Destroy(old.gameObject);
        }

        p.root = new GameObject("RT_CrashFx", typeof(RectTransform), typeof(CanvasGroup));
        RectTransform rootRt = (RectTransform)p.root.transform;
        rootRt.SetParent(parent, false);
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;
        rootRt.SetAsLastSibling();
        p.group = p.root.GetComponent<CanvasGroup>();
        p.group.blocksRaycasts = false;
        p.group.interactable = false;

        // 전체를 담는 Content (원하는 위치로 옮기고 Scale 만큼 줄임)
        RectTransform content = NewRect("Content", rootRt, c, Vector2.zero);
        content.localScale = Vector3.one * Scale;
        c = Vector2.zero;
        PanelY = 0f;
        XIconY = -XIconGap;

        RectTransform noiseBack = NewRect("Noise", content, Vector2.zero, Vector2.zero);

        // 패널
        p.panel = NewRect("Panel", content, new Vector2(c.x, PanelY), new Vector2(PanelW, PanelH));
        NewImage("Glow", p.panel, PinkDim, Vector2.zero, new Vector2(PanelW + 30f, PanelH + 30f));
        NewImage("Border", p.panel, Pink, Vector2.zero, new Vector2(PanelW + 9f, PanelH + 9f));
        NewImage("Fill", p.panel, PanelFill, Vector2.zero, new Vector2(PanelW, PanelH));

        Hatch(p.panel, new Vector2(-PanelW / 2f + 80f, PanelH / 2f - 12f), new Vector2(150f, 20f));
        Hatch(p.panel, new Vector2(PanelW / 2f - 80f, -PanelH / 2f + 12f), new Vector2(150f, 20f));

        for (int i = 0; i < 6; i++)
        {
            Color pc = (i % 2 == 0) ? Yellow : Pink;
            NewImage("Pixel", p.panel, pc,
                new Vector2(-PanelW / 2f + 58f + i * 16f, PanelH / 2f + 3f + ((i % 3 == 1) ? 7f : 0f)),
                new Vector2(14f, 9f));
        }

        Vector2 titlePos = new Vector2(0f, TitleY);
        p.titleCyan = NewText("TitleCyan", p.panel, font, titleText, TitleSize, Cyan, titlePos);
        p.titleYellow = NewText("TitleYellow", p.panel, font, titleText, TitleSize, Yellow, titlePos);
        p.title = NewText("Title", p.panel, font, titleText, TitleSize, Pink, titlePos);
        p.titleCyan.alpha = 0f;
        p.titleYellow.alpha = 0f;

        float tw = p.title.GetPreferredValues(titleText).x;
        if (tw > MaxTitleWidth)
        {
            float fit = TitleSize * MaxTitleWidth / tw;
            p.title.fontSize = fit;
            p.titleCyan.fontSize = fit;
            p.titleYellow.fontSize = fit;
            tw = MaxTitleWidth;
        }
        float triSize = TitleSize * 0.9f;
        float triX = tw * 0.5f + triSize * 0.8f;
        p.triL = NewTriangle(p.panel, new Vector2(-triX, TitleY + 2f), triSize);
        p.triR = NewTriangle(p.panel, new Vector2(triX, TitleY + 2f), triSize);

        p.sub = NewText("Sub", p.panel, font, subText, SubSize, Pink, new Vector2(0f, SubY));
        p.sub.characterSpacing = 4f;

        p.flash = NewImage("Flash", p.panel, new Color(1f, 1f, 1f, 0f), Vector2.zero,
            new Vector2(PanelW + 9f, PanelH + 9f));

        for (int i = 0; i < 3; i++)
        {
            Image s = NewImage("Scan", p.panel, new Color(1f, 1f, 1f, 0.25f), Vector2.zero, new Vector2(PanelW, 3f));
            s.enabled = false;
            p.scan.Add(s);
        }

        // X 아이콘
        p.xGroup = NewRect("XIcon", content, new Vector2(c.x, XIconY), new Vector2(140f, 100f));
        p.xGlow = NewImage("XGlow", p.xGroup, new Color(Red.r, Red.g, Red.b, 0.35f), Vector2.zero, new Vector2(96f, 96f));
        NewImage("XBorder", p.xGroup, RedLight, Vector2.zero, new Vector2(76f, 76f));
        NewImage("XFill", p.xGroup, Red, Vector2.zero, new Vector2(69f, 69f));
        NewImage("X1", p.xGroup, XColor, Vector2.zero, new Vector2(50f, 9f)).rectTransform.localRotation =
            Quaternion.Euler(0f, 0f, 45f);
        NewImage("X2", p.xGroup, XColor, Vector2.zero, new Vector2(50f, 9f)).rectTransform.localRotation =
            Quaternion.Euler(0f, 0f, -45f);

        const float bx = 58f, by = 48f, bl = 16f, bt = 3.5f;
        Color bc = new Color(Pink.r, Pink.g, Pink.b, 0.9f);
        int[] signs = { -1, 1 };
        foreach (int sx in signs)
            foreach (int sy in signs)
            {
                NewImage("Br", p.xGroup, bc, new Vector2(sx * (bx - bl / 2f), sy * by), new Vector2(bl, bt));
                NewImage("Br", p.xGroup, bc, new Vector2(sx * bx, sy * (by - bl / 2f)), new Vector2(bt, bl));
            }
        foreach (int sx in signs)
        {
            NewImage("Line", p.xGroup, Pink, new Vector2(sx * 106f, 10f), new Vector2(30f, 3.5f))
                .rectTransform.localRotation = Quaternion.Euler(0f, 0f, sx * -12f);
            NewImage("Line", p.xGroup, Pink, new Vector2(sx * 106f, -10f), new Vector2(30f, 3.5f))
                .rectTransform.localRotation = Quaternion.Euler(0f, 0f, sx * 12f);
        }

        if (!ShowXIcon)
            p.xGroup.gameObject.SetActive(false);

        // 노이즈 조각 (뒤쪽 + 패널 위 몇 개)
        Color[] palette = { Pink, Cyan, Yellow, Color.white, new Color32(20, 20, 30, 255), Pink, Cyan };
        for (int i = 0; i < NoiseCount; i++)
        {
            Image n = NewImage("N", noiseBack, palette[i % palette.Length], Vector2.zero, new Vector2(30f, 5f));
            n.enabled = false;
            p.noise.Add(n);
        }
        RectTransform noiseFront = NewRect("NoiseFront", content, Vector2.zero, Vector2.zero);
        for (int i = 0; i < NoiseCount / 3; i++)
        {
            Image n = NewImage("NF", noiseFront, palette[(i + 2) % palette.Length], Vector2.zero, new Vector2(30f, 5f));
            n.enabled = false;
            p.noise.Add(n);
        }

        return p;
    }

    static void ScatterNoise(Parts p, bool burst, float outK, Vector2 c)
    {
        float PanelY = c.y;
        float halfW = PanelW / 2f, halfH = PanelH / 2f;
        float chance = (burst ? 0.75f : 0.4f) * (1f - outK);

        for (int i = 0; i < p.noise.Count; i++)
        {
            Image img = p.noise[i];
            if (Random.value > chance)
            {
                img.enabled = false;
                continue;
            }
            img.enabled = true;

            float side = Random.value < 0.5f ? -1f : 1f;
            float x = c.x + side * (halfW + Random.Range(-80f, 70f));
            float y = PanelY + Random.Range(-halfH - 18f, halfH + 18f);
            if (Random.value < 0.25f)
            {
                x = c.x + Random.Range(-halfW, halfW);
                y = PanelY + (Random.value < 0.5f ? -1f : 1f) * (halfH + Random.Range(-6f, 16f));
            }

            float w = Random.Range(10f, burst ? 80f : 50f);
            float h = Random.value < 0.7f ? Random.Range(3f, 7f) : Random.Range(8f, 14f);
            img.rectTransform.anchoredPosition = new Vector2(x, y);
            img.rectTransform.sizeDelta = new Vector2(w, h);
            Color col = img.color;
            col.a = Random.Range(0.6f, 1f);
            img.color = col;
        }
    }

    // =====================================================
    // 도우미
    // =====================================================
    static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    static RectTransform NewRect(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static Image NewImage(string name, Transform parent, Color color, Vector2 pos, Vector2 size)
    {
        Image img = NewRect(name, parent, pos, size).gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static TextMeshProUGUI NewText(string name, Transform parent, TMP_FontAsset font, string text, float size,
        Color color, Vector2 pos)
    {
        TextMeshProUGUI t = NewRect(name, parent, pos, new Vector2(1000f, size * 1.4f)).gameObject
            .AddComponent<TextMeshProUGUI>();
        if (font != null)
            t.font = font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static void Hatch(Transform parent, Vector2 pos, Vector2 size)
    {
        RectTransform box = NewRect("Hatch", parent, pos, size);
        box.gameObject.AddComponent<RectMask2D>();
        for (int i = -2; i < 16; i++)
        {
            NewImage("Stripe", box, new Color(Pink.r, Pink.g, Pink.b, 0.85f),
                    new Vector2(-size.x / 2f + i * 12f, 0f), new Vector2(5f, size.y * 2.2f))
                .rectTransform.localRotation = Quaternion.Euler(0f, 0f, -35f);
        }
    }

    static Image NewTriangle(Transform parent, Vector2 pos, float size)
    {
        Image img = NewImage("Warning", parent, Pink, pos, new Vector2(size * 1.1f, size));
        img.sprite = TriangleSprite();
        img.preserveAspect = true;
        return img;
    }

    // ⚠ 모양 (글꼴에 이모지가 없어도 보이게 코드로 그림)
    static Sprite TriangleSprite()
    {
        if (triangleSprite != null)
            return triangleSprite;

        const int W = 128, H = 116;
        Texture2D tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        Vector2 A = new Vector2(0.5f, 0.95f), B = new Vector2(0.04f, 0.06f), C = new Vector2(0.96f, 0.06f);
        const float thick = 0.075f;
        Color32[] px = new Color32[W * H];

        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int hit = 0;
                for (int sy = 0; sy < 2; sy++)
                    for (int sx = 0; sx < 2; sx++)
                    {
                        Vector2 q = new Vector2((x + 0.25f + sx * 0.5f) / W, (y + 0.25f + sy * 0.5f) / H);
                        float d = Mathf.Min(EdgeDist(q, A, B), Mathf.Min(EdgeDist(q, B, C), EdgeDist(q, C, A)));
                        bool outline = d >= 0f && d < thick;
                        bool bar = Mathf.Abs(q.x - 0.5f) < 0.042f && q.y > 0.36f && q.y < 0.68f;
                        bool dot = (q - new Vector2(0.5f, 0.23f)).magnitude < 0.05f;
                        if (outline || bar || dot)
                            hit++;
                    }
                px[y * W + x] = new Color32(255, 255, 255, (byte)(hit * 255 / 4));
            }

        tex.SetPixels32(px);
        tex.Apply();
        triangleSprite = Sprite.Create(tex, new UnityEngine.Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        return triangleSprite;
    }

    static float EdgeDist(Vector2 q, Vector2 a, Vector2 b)
    {
        const float k = 116f / 128f;
        Vector2 e = b - a;
        e.y *= k;
        Vector2 v = q - a;
        v.y *= k;
        return (e.x * v.y - e.y * v.x) / e.magnitude;
    }
}
