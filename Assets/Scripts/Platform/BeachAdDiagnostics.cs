using System;
using System.Text.RegularExpressions;
using Dirichlet.Ad;
using UnityEngine;

/// <summary>运行时和编辑器共用 SDK 参数构建及脱敏日志，避免诊断另一套请求。</summary>
public static class BeachAdDiagnostics
{
    public const string EditorErrorCode = "EDITOR_NATIVE_ADS_UNSUPPORTED";
    public const string EditorErrorMessage = "当前 TapADN SDK 在 Unity Editor 中使用 Noop 桥，不能请求或播放真实 Android 激励广告。\n"
        + "未发送 HTTP 请求，因此没有 HTTP 状态码或服务端响应。此结果不是手机上 HTTP 400 的复现。";

    public static DirichletAdConfig CreateSdkConfiguration(BeachAdConfiguration configuration)
    {
        if (configuration == null) throw new ArgumentNullException(nameof(configuration));
        // 对齐真机成功的 Android Demo：不覆盖原生 mediaVersion / gameChannel 默认值。
        // Debug 仅在诊断构建开启，正式包不启用 Demo 的测试用户画像。
        return new DirichletAdConfig.Builder().WithMediaId(configuration.mediaId).WithMediaKey(configuration.mediaKey)
            .WithMediaName(Application.productName).WithGameChannel(null)
            .EnableDebug(Debug.isDebugBuild).Build();
    }

    public static DirichletAdRequest CreateRewardRequest(BeachAdConfiguration configuration)
    {
        if (configuration == null) throw new ArgumentNullException(nameof(configuration));
        // 诊断包使用 Demo 的固定请求选项；它们不决定游戏奖励，仍以 SDK 核验为准。
        var builder = new DirichletAdRequest.Builder().WithSpaceId(configuration.rewardedSpaceId);
        if (Debug.isDebugBuild) return builder.WithExtra1("{}").WithUserId("123").WithQuery("格斗").Build();
        // 固定用户/画像只用于对照测试，发行包保留原有业务奖励参数。
        return builder.WithRewardName("海岸支持或额外救援").WithRewardAmount(1).Build();
    }

    public static string Sanitize(string value, string mediaKey)
    {
        string text = value ?? "SDK 未提供详细原因";
        if (!string.IsNullOrEmpty(mediaKey)) text = text.Replace(mediaKey, "[已隐藏密钥]");
        text = Regex.Replace(text, @"(?i)(\bauthorization\b\s*[""']?\s*[:=]\s*[""']?)(?:Bearer\s+)?[^\s,;\}""']+", "$1[已隐藏]");
        text = Regex.Replace(text,
            @"(?i)(\b(?:media_?key|access_?token|security_?key|authorization|oaid|imei|android_?id|device_?id)\b\s*[""']?\s*[:=]\s*[""']?)[^\s,;\}""']+",
            "$1[已隐藏]");
        text = Regex.Replace(text, @"(?i)\b[0-9a-f]{64}\b", "[已隐藏标识]");
        // 服务端 session_id 保留；URL 查询参数可能包含签名或设备信息。
        text = Regex.Replace(text, @"(https?://[^\s?""']+)\?[^\s""']+", "$1?[已隐藏查询参数]");
        return text.Replace('<', '‹').Replace('>', '›').Trim();
    }

    public static string FormatFailure(string stage, DirichletError error, BeachAdConfiguration configuration, bool forUI)
    {
        string detail = Sanitize(error == null ? null : error.Message, configuration == null ? "" : configuration.mediaKey);
        if (string.IsNullOrEmpty(detail)) detail = "SDK 未提供详细原因";
        string code = Sanitize(error == null ? "unknown" : error.Code, configuration == null ? "" : configuration.mediaKey);
        return stage + " · " + code + "\n" + detail;
    }

    public static string ConfigurationSummary(BeachAdConfiguration configuration)
    {
        if (configuration == null) return "BeachAds 配置不存在";
        return "platform=" + Application.platform + "; package=" + Application.identifier + "; version=" + Application.version
            + "; mediaId=" + configuration.mediaId + "; spaceId=" + configuration.rewardedSpaceId
            + "; nativeMediaVersion=默认1; nativeGameChannel=未设置; sdkDebug=" + Debug.isDebugBuild
            + "; requestProfile=" + (Debug.isDebugBuild ? "AndroidDemoDiagnostic" : "GameReward")
            + "; mediaKey=已隐藏（长度 " + (configuration.mediaKey ?? "").Length + "）; configValid=" + configuration.Valid;
    }

    public static void LogStage(int requestId, string stage, BeachAdConfiguration configuration)
    {
        if (!Application.isEditor && !Debug.isDebugBuild) return;
        Debug.Log("[Beach-Tank/TapADN] " + DateTimeOffset.Now.ToString("o") + " localRequestId=" + requestId
            + " stage=" + stage + "\n" + ConfigurationSummary(configuration));
    }

    public static void LogFailure(int requestId, string stage, DirichletError error, BeachAdConfiguration configuration)
    {
        // Console 和手机 TMP 都保留完整的脱敏 SDK Message；没有响应正文时不编造。
        Debug.LogWarning("[Beach-Tank/TapADN] " + DateTimeOffset.Now.ToString("o") + " localRequestId=" + requestId
            + "\n" + FormatFailure(stage, error, configuration, false) + "\n" + ConfigurationSummary(configuration));
    }
}
