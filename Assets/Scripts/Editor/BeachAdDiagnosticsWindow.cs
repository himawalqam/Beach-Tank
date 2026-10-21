using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using Dirichlet.Ad;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class BeachAdDiagnosticsWindow : EditorWindow
{
    private const string ConfigurationPath = "Assets/Resources/BeachAds.asset";
    private TextField output;
    private string lastReport = "点击检查参数或尝试观看，结果同时输出到 Console。";

    [MenuItem("Tools/Beach Game/Ad Diagnostics")]
    public static void Open() => GetWindow<BeachAdDiagnosticsWindow>("广告诊断");

    public void CreateGUI()
    {
        var root = rootVisualElement;
        root.Clear();
        root.style.paddingLeft = root.style.paddingRight = 12;
        root.style.paddingTop = root.style.paddingBottom = 12;
        var note = new Label("无需 PlayMode。当前 SDK 的 Editor 桥为 Noop，不能播放真实广告；不会模拟观看成功或发奖。");
        note.style.whiteSpace = WhiteSpace.Normal;
        root.Add(note);
        AddButton("检查实际 SDK 参数", CheckConfiguration);
        AddButton("尝试观看激励广告（检查平台）", TryWatch);
        AddButton("查看已采集的 400 日志（历史记录）", ReadCapturedFailure);
        output = new TextField {
            multiline = true,
            isReadOnly = true,
            value = lastReport
        };
        output.style.flexGrow = 1;
        var scroll = new ScrollView();
        scroll.style.flexGrow = 1;
        scroll.Add(output);
        root.Add(scroll);
        minSize = new Vector2(540, 360);
    }

    private void AddButton(string title, Action action)
    {
        var button = new Button(action) {
            text = title
        };
        button.style.height = 34;
        button.style.marginTop = 6;
        rootVisualElement.Add(button);
    }

    public static string BuildParameterReport()
    {
        var configuration = AssetDatabase.LoadAssetAtPath<BeachAdConfiguration>(ConfigurationPath);
        var report = new StringBuilder("[Beach-Tank/TapADN Editor 参数检查]\n");
        report.AppendLine("这是一份本地 SDK 参数映射检查，不是 HTTP 请求或服务端校验结果。");
        report.AppendLine(BeachAdDiagnostics.ConfigurationSummary(configuration));
        report.AppendLine("SDK bridge/version=" + DirichletAdSdk.GetVersion());
        if (configuration == null) return report.AppendLine("ERROR: 配置不存在").ToString();
        if (!configuration.Valid)
        {
            report.AppendLine("ERROR: 配置不完整或 Android 广告开关关闭");
        }

        if (configuration.mediaKey != (configuration.mediaKey ?? "").Trim())
        {
            report.AppendLine("ERROR: 媒体密钥含首尾空白，请核对后台原值");
        }
        // 使用运行时同一份 Builder，检查 SDK 实际映射对象，不另写一份请求示例。
        var config = BeachAdDiagnostics.CreateSdkConfiguration(configuration);
        var optionsMethod = typeof(DirichletAdConfig).GetMethod("ToPlatformOptions", BindingFlags.Instance | BindingFlags.NonPublic);
        if (optionsMethod == null) throw new MissingMethodException("SDK ToPlatformOptions 不存在，请重新核对 SDK 版本");
        object options = optionsMethod.Invoke(config, null);
        Type type = options.GetType();
        object nativeMediaId = type.GetProperty("MediaId").GetValue(options);
        string appId = (string)type.GetMethod("GetAppIdString", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(options, null);
        string key = (string)type.GetProperty("MediaKey").GetValue(options);
        report.AppendLine("实际 initialize appId(string)=" + appId + "; nativeMediaId(long)=" + nativeMediaId);
        report.AppendLine("native mediaKey 与配置相同=" + string.Equals(key, configuration.mediaKey, StringComparison.Ordinal));
        report.AppendLine("mediaName=" + config.MediaName + "; mediaVersion=" + config.MediaVersion + "; channel=" + config.GameChannel + "; SDK 全局调试=" + config.DebugEnabled);
        var request = BeachAdDiagnostics.CreateRewardRequest(configuration);
        var payloadMethod = typeof(DirichletAdRequest).GetMethod("ToBridgePayload", BindingFlags.Instance | BindingFlags.NonPublic);
        if (payloadMethod == null) throw new MissingMethodException("SDK ToBridgePayload 不存在，请重新核对 SDK 版本");
        var payload = (IDictionary)payloadMethod.Invoke(request, null);
        report.AppendLine("实际 loadRewardVideoAd JNI payload（Android JSONObject 输入）:");
        foreach (DictionaryEntry field in payload)
        {
            // 已有请求只有广告位及奖励参数；其他字段不打印，避免未来加入标识后泄露。
            if ((string)field.Key != "space_id" && (string)field.Key != "reward_name" && (string)field.Key != "reward_amount") continue;
            report.AppendLine("  " + field.Key + " (" + field.Value.GetType().Name + ") = " + field.Value);
        }

        bool matches = nativeMediaId.Equals(configuration.mediaId) && appId == configuration.mediaId.ToString(System.Globalization.CultureInfo.InvariantCulture) && Equals(payload["space_id"], configuration.rewardedSpaceId) && string.Equals(key, configuration.mediaKey, StringComparison.Ordinal);
        report.AppendLine("参数映射一致=" + matches + "（不代表服务端接受）");
        return BeachAdDiagnostics.Sanitize(report.ToString(), configuration.mediaKey);
    }

    private void CheckConfiguration()
    {
        Run(() => BuildParameterReport(), false);
    }

    public void TryWatch()
    {
        // 即使 SDK Noop 的 Init/Show 返回 true，也没有原生广告，不能当成真实加载成功。
        Run(
            () => BuildParameterReport() + "\n本地平台检查 Code=" + BeachAdDiagnostics.EditorErrorCode + "\nMessage=" + BeachAdDiagnostics.EditorErrorMessage,
            true
        );
    }

    private void ReadCapturedFailure()
    {
        Run(() =>
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../.utmp/ad-400-diagnostics"));
            var report = new StringBuilder("[历史真机日志；本次没有连接手机或发送请求]\n");
            if (!Directory.Exists(folder)) return report.AppendLine("本机没有已采集日志").ToString();
            var files = Directory.GetFiles(folder, "device-ads-*.log");
            Array.Sort(files, StringComparer.Ordinal);
            for (int i = files.Length - 1; i >= 0; i--)
            {
                string text = File.ReadAllText(files[i]);
                if (!text.Contains("GlobalConfig HTTP error")) continue;
                report.AppendLine(Path.GetFileName(files[i]));
                foreach (string line in text.Split('\n'))
                {
                    if (line.Contains("GlobalConfig HTTP error") || line.Contains("[Beach-Tank/TapADN]") || line.Contains("HTTP error: status="))
                    {
                        report.AppendLine(line.TrimEnd());
                    }
                }

                return report.ToString();
            }

            return report.AppendLine("未找到包含 GlobalConfig 失败的已采集日志").ToString();
            }, false);
    }

    private void Run(Func<string> action, bool warning)
    {
        var configuration = AssetDatabase.LoadAssetAtPath<BeachAdConfiguration>(ConfigurationPath);
        try
        {
            lastReport = action();
        }
        catch (Exception ex)
        {
            lastReport = "诊断工具异常：" + ex.GetBaseException().GetType().Name + "\n" + ex.GetBaseException().Message;
            warning = true;
        }

        lastReport = BeachAdDiagnostics.Sanitize(lastReport, configuration == null ? "" : configuration.mediaKey);
        if (output != null)
        {
            output.value = lastReport;
        }

        if (warning)
        {
            Debug.LogWarning(lastReport);
        }
        else
        {
            Debug.Log(lastReport);
        }
    }
}
