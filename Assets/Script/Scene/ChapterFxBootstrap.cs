
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 챕터 씬에 필요한 FX 시스템 자동 설정.
/// 기존 시스템이 있으면 재사용하고 없을 때만 생성한다.
/// </summary>
public static class ChapterFxBootstrap
{
    // 자체 시간 규칙이 있는 미니게임
    // (사다리 Minigame19는 뺌 → 시간 끝나면 다른 게임처럼 TIME OVER 실패 화면이 뜸)
    private static readonly string[] OwnTimeRuleGames =
    {
        "Minigame20_FinalCircuit"
    };

    // 빨간 테두리를 사용하지 않는 미니게임
    private static readonly string[] NoWarningGames =
    {
        "Minigame19_StartLadder"
    };

    // 기존 모니터 위치 유지
    private static readonly Vector2 HoleAnchorMin =
        new Vector2(
            494f / 1920f,
            1f - 701f / 1080f
        );

    private static readonly Vector2 HoleAnchorMax =
        new Vector2(
            1429f / 1920f,
            1f - 100f / 1080f
        );

    // 최적화:
    // 한 번 찾은 remainingTime 필드 정보를 재사용한다.
    private static readonly Dictionary<Type, FieldInfo>
        warningTimeFieldCache =
            new Dictionary<Type, FieldInfo>();

    // 자체 시간 규칙 여부
    public static bool UsesOwnTimeRule(MinigameBase game)
    {
        if (game == null)
            return false;

        return Array.IndexOf(
            OwnTimeRuleGames,
            game.GetType().Name
        ) >= 0;
    }

    // 빨간 경고 테두리 숨김 여부
    public static bool HideWarning(MinigameBase game)
    {
        if (game == null)
            return false;

        return Array.IndexOf(
            NoWarningGames,
            game.GetType().Name
        ) >= 0;
    }

    // 남은 시간 확인
    public static float GetWarningTime(MinigameBase game)
    {
        if (game == null)
            return float.MaxValue;

        // 일반 게임은 기존 MinigameBase 시간 사용
        if (!UsesOwnTimeRule(game))
        {
            return game.RemainingTime;
        }

        // 자체 시간 규칙 게임
        Type gameType = game.GetType();

        // 최적화: FieldInfo 검색 결과 캐싱
        if (!warningTimeFieldCache.TryGetValue(
                gameType,
                out FieldInfo field))
        {
            field = gameType.GetField(
                "remainingTime",
                BindingFlags.Instance |
                BindingFlags.NonPublic |
                BindingFlags.Public
            );

            warningTimeFieldCache[gameType] = field;
        }

        if (field != null &&
            field.FieldType == typeof(float))
        {
            return (float)field.GetValue(game);
        }

        return float.MaxValue;
    }

    // 챕터 씬 자동 감지
    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.AfterSceneLoad
    )]
    private static void Boot()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        Setup();
    }

    private static void OnSceneLoaded(
        Scene scene,
        LoadSceneMode mode)
    {
        Setup();
    }

    // FX 시스템 자동 설정
    private static void Setup()
    {
        ChapterManager cm =
            UnityEngine.Object.FindAnyObjectByType<
                ChapterManager>();

        // 챕터 씬이 아니면 실행하지 않음
        if (cm == null)
            return;

        // 1. 빨간 경고 테두리
        if (TimeWarningVignette.Instance == null)
        {
            GameObject go =
                new GameObject("TimeWarningVignette");

            go.AddComponent<TimeWarningVignette>()
              .chapterManager = cm;
        }

        // 기존 오브젝트 먼저 검색
        FailPanelController fail =
            UnityEngine.Object.FindAnyObjectByType<
                FailPanelController>(
                    FindObjectsInactive.Include
                );

        ShotgunController shotgun =
            UnityEngine.Object.FindAnyObjectByType<
                ShotgunController>(
                    FindObjectsInactive.Include
                );

        // 최적화:
        // 둘 다 존재한다면 리소스를 다시 조회할 필요 없음
        ChapterFxResources res = null;

        if (fail == null || shotgun == null)
        {
            res = LoadResources();
        }

        // 2. 게임오버 화면
        if (fail == null)
        {
            GameObject go =
                new GameObject("FailPanelController");

            fail =
                go.AddComponent<FailPanelController>();

            fail.chapterManager = cm;

            if (res != null)
            {
                fail.font = res.failFont;
            }
        }
        else if (fail.chapterManager == null)
        {
            fail.chapterManager = cm;
        }

        // 3. 샷건 연출
        if (shotgun == null)
        {
            shotgun = CreateShotgun(cm, res);
        }

        if (shotgun != null)
        {
            if (shotgun.failPanel == null)
            {
                shotgun.failPanel = fail;
            }

            shotgun.shotgunOnTimeOut = true;
        }
    }

    // FX 리소스 로딩
    private static ChapterFxResources LoadResources()
    {
        ChapterFxResources res =
            Resources.Load<ChapterFxResources>(
                "ChapterFxResources"
            );

#if UNITY_EDITOR

        // 기존 에디터 전용 리소스 검색 유지
        if (res == null ||
            res.shotgunFrames == null ||
            res.shotgunFrames.Count == 0 ||
            res.shotgunFrames[0] == null)
        {
            res =
                ScriptableObject.CreateInstance<
                    ChapterFxResources>();

            // 프레임 리스트가 초기화되지 않은 경우 대비
            if (res.shotgunFrames == null)
            {
                res.shotgunFrames =
                    new List<Sprite>();
            }

            for (int i = 0; i < 100; i++)
            {
                string path =
                    $"Assets/1. Team Folder/Youngwoo/art/" +
                    $"moniter/shotgun/shotgun_{i:00}.png";

                Sprite sprite =
                    UnityEditor.AssetDatabase
                        .LoadAssetAtPath<Sprite>(path);

                if (sprite == null)
                    break;

                res.shotgunFrames.Add(sprite);
            }

            res.failFont =
                UnityEditor.AssetDatabase
                    .LoadAssetAtPath<TMPro.TMP_FontAsset>(
                        "Assets/Fonts/Galmuri11_Bold SDF.asset"
                    );
        }

#endif

        return res;
    }

    // 샷건 시스템 생성
    private static ShotgunController CreateShotgun(
        ChapterManager cm,
        ChapterFxResources res)
    {
        if (res == null ||
            res.shotgunFrames == null ||
            res.shotgunFrames.Count == 0)
        {
            return null;
        }

        Canvas gameCanvas = null;

        if (cm.canvasTransform != null)
        {
            gameCanvas =
                cm.canvasTransform
                  .GetComponentInParent<Canvas>();
        }

        if (gameCanvas == null)
            return null;

        gameCanvas = gameCanvas.rootCanvas;

        // 모니터 Canvas
        GameObject canvasGO =
            new GameObject(
                "Canvas_MonitorFrame",
                typeof(RectTransform)
            );

        canvasGO.layer =
            LayerMask.NameToLayer("UI");

        Canvas canvas =
            canvasGO.AddComponent<Canvas>();

        canvas.renderMode =
            RenderMode.ScreenSpaceOverlay;

        canvas.sortingOrder = 50;

        CanvasScaler scaler =
            canvasGO.AddComponent<CanvasScaler>();

        scaler.uiScaleMode =
            CanvasScaler.ScaleMode.ScaleWithScreenSize;

        scaler.referenceResolution =
            new Vector2(1920, 1080);

        scaler.matchWidthOrHeight = 0.5f;

        // 모니터 이미지
        GameObject frameGO =
            new GameObject(
                "MonitorFrame",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(CanvasGroup)
            );

        frameGO.layer = canvasGO.layer;

        frameGO.transform.SetParent(
            canvasGO.transform,
            false
        );

        RectTransform frameRT =
            (RectTransform)frameGO.transform;

        Stretch(
            frameRT,
            Vector2.zero,
            Vector2.one
        );

        Image img =
            frameGO.GetComponent<Image>();

        img.sprite = res.shotgunFrames[0];
        img.raycastTarget = false;

        CanvasGroup cg =
            frameGO.GetComponent<CanvasGroup>();

        cg.alpha = 0f;
        cg.blocksRaycasts = false;
        cg.interactable = false;

        // 모니터 안쪽 영역
        GameObject holeGO =
            new GameObject(
                "MonitorHole",
                typeof(RectTransform)
            );

        holeGO.layer = canvasGO.layer;

        holeGO.transform.SetParent(
            frameGO.transform,
            false
        );

        Stretch(
            (RectTransform)holeGO.transform,
            HoleAnchorMin,
            HoleAnchorMax
        );

        // 샷건 컨트롤러
        GameObject ctrlGO =
            new GameObject("ShotgunController");

        // 기존과 동일하게 비활성 상태에서 설정
        ctrlGO.SetActive(false);

        ShotgunController ctrl =
            ctrlGO.AddComponent<ShotgunController>();

        AudioSource audio =
            ctrlGO.AddComponent<AudioSource>();

        audio.playOnAwake = false;

        // 기존 Inspector 역할의 필드 연결 유지
        ctrl.gameCanvas = gameCanvas;
        ctrl.monitorFrameCanvas = canvasGO;
        ctrl.monitorFrame = frameRT;

        ctrl.monitorHole =
            (RectTransform)holeGO.transform;

        ctrl.shotgunFrames =
            new List<Sprite>(res.shotgunFrames);

        ctrl.audioSource = audio;
        ctrl.shotgunOnTimeOut = true;

        ctrlGO.SetActive(true);

        return ctrl;
    }

    // 기존 RectTransform 설정 유지
    private static void Stretch(
        RectTransform rt,
        Vector2 min,
        Vector2 max)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;

        rt.pivot =
            new Vector2(0.5f, 0.5f);

        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        rt.localScale = Vector3.one;
    }
}
