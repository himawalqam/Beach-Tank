#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public class PlayerPrefsCleaner
{
    [MenuItem("Tools/清理游戏存档")]
    public static void CleanPlayerPrefs()
    {
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();

        Debug.Log("游戏存档已清理");
    }
}
#endif
