using UnityEngine;

/// <summary>
/// Request a supported mode at the current physical resolution; the OS retains the final decision.
/// </summary>
public static class BeachAndroidRefreshRate
{
    public static bool Matches(float refresh, int target) => refresh >= target - 0.5f && Mathf.Abs(refresh / target - Mathf.Round(refresh / target)) < 0.01f;

    public static void Request(int frameRate)
    {
        if (Application.isEditor || Application.platform != RuntimePlatform.Android) return;
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    activity.Call("runOnUiThread", new AndroidJavaRunnable(() => ApplyOnUiThread(frameRate)));
                }
            }
        }
        catch (AndroidJavaException error)
        {
            Debug.LogWarning("屏幕刷新率请求失败，继续使用系统刷新率：" + error.Message);
        }
    }

    private static void ApplyOnUiThread(int frameRate)
    {
        try
        {
            using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
            {
                if (version.GetStatic<int>("SDK_INT") < 23) return;
            }

            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                    {
                        using (var manager = activity.Call<AndroidJavaObject>("getWindowManager"))
                        {
                            using (var display = manager.Call<AndroidJavaObject>("getDefaultDisplay"))
                            {
                                using (var current = display.Call<AndroidJavaObject>("getMode"))
                                {
                                    using (var attributes = window.Call<AndroidJavaObject>("getAttributes"))
                                    {
                                        int width = current.Call<int>("getPhysicalWidth");
                                        int height = current.Call<int>("getPhysicalHeight");
                                        int choice = 0;
                                        float bestRefresh = float.MaxValue;
                                        var modes = display.Call<AndroidJavaObject[]>("getSupportedModes");
                                        try
                                        {
                                            foreach (var mode in modes)
                                            {
                                                float refresh = mode.Call<float>("getRefreshRate");
                                                if (mode.Call<int>("getPhysicalWidth") != width || mode.Call<int>("getPhysicalHeight") != height || !Matches(refresh, frameRate) || refresh >= bestRefresh)
                                                {
                                                    continue;
                                                }

                                                choice = mode.Call<int>("getModeId");
                                                bestRefresh = refresh;
                                            }

                                            attributes.Set("preferredDisplayModeId", choice);
                                            attributes.Set("preferredRefreshRate", choice == 0 ? (float)frameRate : bestRefresh);
                                            window.Call("setAttributes", attributes);
                                        }
                                        finally
                                        {
                                            foreach (var mode in modes)
                                            {
                                                mode.Dispose();
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
        }
        catch (AndroidJavaException error)
        {
            Debug.LogWarning("系统未接受刷新率请求：" + error.Message);
        }
    }
}
