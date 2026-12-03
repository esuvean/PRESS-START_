using UnityEngine;

// 업적 관련 그림/프리팹을 어느 씬에서든 꺼내 쓰기 위한 보관함
// 파일 위치: Assets/Resources/AchievementResources.asset
[CreateAssetMenu(menuName = "PRESS START/Achievement Resources")]
public class AchievementResources : ScriptableObject
{
    [Tooltip("업적 기록 창 프리팹 (씬에 업적 창이 없을 때 자동으로 만들어 씀)")]
    public GameObject achievementUIPrefab;

    [Tooltip("업적 버튼에 쓰는 트로피 그림 (다원님 trophy)")]
    public Sprite trophySprite;

    [Tooltip("닫기 X 그림 (현민님 Xbutton)")]
    public Sprite closeSprite;

    private static AchievementResources cached;

    public static AchievementResources Get()
    {
        if (cached == null)
            cached = Resources.Load<AchievementResources>("AchievementResources");
        return cached;
    }
}
