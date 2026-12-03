using UnityEngine;
using UnityEngine.UI;

// 설정 화면의 업적 버튼 (챕터 씬 설정)
[RequireComponent(typeof(Button))]
public class SettingsAchievementButton : MonoBehaviour
{
    private Button button;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    private void OnEnable()
    {
        button.onClick.RemoveListener(OpenAchievements);
        button.onClick.AddListener(OpenAchievements);
    }

    private void OnDisable()
    {
        if (button != null)
            button.onClick.RemoveListener(OpenAchievements);
    }

    public void OpenAchievements()
    {
        // 씬에 업적 창이 없으면(챕터2~4 등) 자동으로 만들어서 연다
        AchievementCornerButton.Open(transform);
    }
}
