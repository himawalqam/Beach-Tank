using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The URP three-finger double tap belongs to gameplay, including developer APKs.
/// </summary>
public static class BeachRuntimeDebugGuard
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void DisableRuntimeDebugUI()
    {
        DebugManager.instance.enableRuntimeUI = false;
        DebugManager.instance.displayRuntimeUI = false;
        DebugManager.instance.displayPersistentRuntimeUI = false;
    }
}
