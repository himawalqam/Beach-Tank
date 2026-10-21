using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

/// <summary>
/// Persisted frame target and mobile-only rendering budgets; source URP assets remain untouched.
/// </summary>
[DisallowMultipleComponent]
public sealed class BeachPerformance : MonoBehaviour
{
    private static BeachPerformance instance;
    private UniversalRenderPipelineAsset source;
    private UniversalRenderPipelineAsset mobilePipeline;
    private RenderPipelineAsset previousOverride;
    private int requestedFrameRate = 60;
    private readonly Dictionary<Light, LightShadows> originalShadows = new Dictionary<Light, LightShadows>();

    public static bool ValidFrameRate(int value) => value == 60 || value == 90 || value == 120;

    public static float RenderScaleFor(int value) => value == 120 ? 0.8f : value == 90 ? 0.9f : 1f;

    public static float ShadowDistanceFor(int value) => value == 120 ? 24f : value == 90 ? 30f : 40f;

    public static string Description(int value) => value == 120 ? "高帧优先 · 精简阴影" : value == 90 ? "流畅优先 · 均衡画质" : "标准流畅 · 清晰画质";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Application.isEditor) return;
        ApplySettings(BeachProfileStore.Load());
    }

    public static void ApplySettings(BeachProfile profile)
    {
        if (!Application.isPlaying || Application.isEditor || profile == null) return;
        if (instance == null)
        {
            var host = new GameObject("Beach performance settings");
            instance = host.AddComponent<BeachPerformance>();
            DontDestroyOnLoad(host);
            SceneManager.sceneLoaded += instance.OnSceneLoaded;
        }

        instance.Apply(ValidFrameRate(profile.targetFrameRate) ? profile.targetFrameRate : 60);
    }

    private void Apply(int frameRate)
    {
        requestedFrameRate = frameRate;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = frameRate;
        if (!Application.isMobilePlatform) return;
        if (mobilePipeline == null)
        {
            previousOverride = QualitySettings.renderPipeline;
            source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (source != null)
            {
                mobilePipeline = Instantiate(source);
                mobilePipeline.name = "Beach mobile quality (runtime)";
                mobilePipeline.hideFlags = HideFlags.DontSave;
                QualitySettings.renderPipeline = mobilePipeline;
            }
        }

        if (mobilePipeline != null)
        {
            ConfigureMobilePipeline(mobilePipeline, source, frameRate);
        }

        ApplyShadows();
        BeachAndroidRefreshRate.Request(frameRate);
    }

    public static void ConfigureMobilePipeline(UniversalRenderPipelineAsset target, UniversalRenderPipelineAsset original, int frameRate)
    {
        if (target == null || original == null || target == original) return;
        target.renderScale = original.renderScale * RenderScaleFor(frameRate);
        target.shadowDistance = Mathf.Min(original.shadowDistance, ShadowDistanceFor(frameRate));
    }

    public static LightShadows ShadowsFor(int frameRate, LightShadows original) => frameRate == 60 || original == LightShadows.None ? original : LightShadows.Hard;

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Application.isMobilePlatform)
        {
            ApplyShadows();
        }
    }

    private void ApplyShadows()
    {
        foreach (var light in new List<Light>(originalShadows.Keys))
        {
            if (light == null)
            {
                originalShadows.Remove(light);
            }
        }

        foreach (var light in FindObjectsOfType<Light>())
        {
            if (!originalShadows.ContainsKey(light))
            {
                originalShadows.Add(light, light.shadows);
            }

            light.shadows = ShadowsFor(requestedFrameRate, originalShadows[light]);
        }
    }

    private void OnApplicationFocus(bool focus)
    {
        if (focus)
        {
            Apply(requestedFrameRate);
        }
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        foreach (var pair in originalShadows)
        {
            if (pair.Key != null)
            {
                pair.Key.shadows = pair.Value;
            }
        }

        if (mobilePipeline != null)
        {
            if (QualitySettings.renderPipeline == mobilePipeline)
            {
                QualitySettings.renderPipeline = previousOverride;
            }

            Destroy(mobilePipeline);
        }

        instance = null;
    }
}
