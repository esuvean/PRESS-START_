
using System;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEditor;

#if UNITY_EDITOR_WIN
using Microsoft.Win32;
#endif

public static class ResetAchievementRecords
{
    private const string SavePrefix =
        "PRESS_START_ACHIEVEMENT_";

    [MenuItem("Tools/PRESS START/Reset Achievement Records")]
    public static void ResetRecords()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning(
                "Play 모드를 먼저 종료하세요."
            );
            return;
        }

        bool confirm = EditorUtility.DisplayDialog(
            "PRESS START 업적 초기화",
            "Unity 에디터와 Windows 빌드의\n" +
            "업적 30개를 모두 초기화할까요?\n\n" +
            "다른 게임 저장 데이터는 삭제하지 않습니다.\n" +
            "빌드 게임은 먼저 종료해야 합니다.",
            "전체 초기화",
            "취소"
        );

        if (!confirm) return;

        // 1. Unity 에디터 업적 초기화
        ResetEditorAchievements();

        // 2. Windows 빌드 업적 초기화
        ResetWindowsBuildAchievements();

        Debug.Log(
            "[Achievement] 전체 초기화 작업 완료!"
        );
    }

    private static void ResetEditorAchievements()
    {
        for (int i = 1; i <= 30; i++)
        {
            PlayerPrefs.DeleteKey(
                SavePrefix + i
            );

            PlayerPrefs.DeleteKey(
                SavePrefix + i.ToString("00")
            );
        }

        PlayerPrefs.Save();

        Debug.Log(
            "[Achievement] Unity 에디터 업적 초기화 완료"
        );
    }

    private static void ResetWindowsBuildAchievements()
    {
#if UNITY_EDITOR_WIN
        string registryPath =
            @"Software\" +
            PlayerSettings.companyName + @"\" +
            PlayerSettings.productName;

        try
        {
            using (RegistryKey key =
                Registry.CurrentUser.OpenSubKey(
                    registryPath, true))
            {
                if (key == null)
                {
                    Debug.LogWarning(
                        "[Achievement] 빌드 저장 기록이 " +
                        "없거나 경로가 다릅니다: " +
                        registryPath
                    );
                    return;
                }

                int deletedCount = 0;

                string pattern =
                    @"^PRESS_START_ACHIEVEMENT_" +
                    @"(?:0?[1-9]|[12][0-9]|30)" +
                    @"(?:_h[0-9]+)?$";

                foreach (string valueName in key.GetValueNames())
                {
                    if (!Regex.IsMatch(valueName, pattern))
                        continue;

                    key.DeleteValue(valueName, false);
                    deletedCount++;
                }

                key.Flush();

                Debug.Log(
                    "[Achievement] Windows 빌드 업적 " +
                    "초기화 완료! 삭제: " +
                    deletedCount + "개"
                );
            }
        }
        catch (Exception e)
        {
            Debug.LogError(
                "[Achievement] 빌드 초기화 오류: " +
                e.Message
            );
        }
#else
        Debug.LogWarning(
            "Windows 에디터에서만 빌드 업적을 " +
            "초기화할 수 있습니다."
        );
#endif
    }
}
