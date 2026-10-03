using System;
using System.Runtime.InteropServices;
using UnityEngine;
using Dirichlet.Ad;

/// <summary>Exactly one pending callback, including cancellation and stale callbacks across runs.</summary>
public sealed class BeachAdGate
{
    private int serial;
    private Action<bool> callback;
    public int PendingId { get; private set; }
    public int Begin(Action<bool> completed)
    {
        Cancel();
        PendingId = ++serial;
        callback = completed;
        return PendingId;
    }
    public bool Complete(int id, bool watched)
    {
        if (id == 0 || id != PendingId) return false;
        var done = callback;
        PendingId = 0; callback = null;
        done?.Invoke(watched);
        return true;
    }
    public void Cancel() { PendingId = 0; callback = null; }
}

[DisallowMultipleComponent]
public sealed class BeachRewardedAds : MonoBehaviour
{
    [SerializeField] private bool placeholderOnly = true;
    [SerializeField] private string adUnitId = "";
    [SerializeField, Min(1f)] private float nativeLoadTimeout = 25f;
    [SerializeField, Min(1f)] private float nativeShowTimeout = 10f;
    [SerializeField, Min(1f)] private float rewardVerificationTimeout = 5f;
    private readonly BeachAdGate gate = new BeachAdGate();
    private BeachAdConfiguration configuration;
    private DirichletAdNative adNative;
    private DirichletRewardVideoAd nativeAd;
    private bool consented, nativeShowing, presentationRequested, nativeClosed, nativeVerified, verificationReceived;
    private bool applicationPaused, applicationFocused = true;
    private float requestDeadline, resumeGraceUntil;
    public string StatusMessage { get; private set; } = "";
    public string LastError { get; private set; } = "";
    private BeachAdConfiguration Configuration => configuration != null ? configuration : (configuration = Resources.Load<BeachAdConfiguration>("BeachAds"));
    public bool NeedsConsent => Application.platform == RuntimePlatform.Android && Configuration != null && Configuration.Valid && !consented;
    public bool HasGamePrivacy => Configuration != null && Configuration.Valid;
    public string ConsentNotice => "广告由 TapADN 提供（上海艾得蒽数字科技有限公司）\n设备、网络信息用于广告投放、统计与反作弊\n个性化广告已关闭 · 不申请电话、定位权限\n请先阅读游戏隐私说明及广告服务隐私政策\n同意后观看；拒绝可继续游戏";
    [Serializable] private sealed class Result { public int id; public bool watched; }
    public bool Pending => gate.PendingId != 0;
    public bool IsConfigured => Configuration != null && Configuration.Valid || !placeholderOnly && !string.IsNullOrWhiteSpace(adUnitId);
    public bool CanShow
    {
        get
        {
#if UNITY_EDITOR || UNITY_WEBGL
            return IsConfigured;
#elif UNITY_ANDROID
            return Configuration != null && Configuration.Valid;
#else
            return false;
#endif
        }
    }
    public bool CanSimulate => BeachRuntimeCapabilities.DesktopTesting && Pending;
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void BeachAdShow(string unit, string receiver, int id);
    [DllImport("__Internal")] private static extern void BeachAdCancel(int id);
#endif
    public void Request(Action<bool> completed)
    {
        Cancel();
        LastError = "";
        int id = gate.Begin(completed);
        if (BeachRuntimeCapabilities.DesktopTesting) return;
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!CanShow) { FailNative(id, "广告暂未开放"); return; }
        if (NeedsConsent) return;
        StartNativeRequest(id);
#else
        if (placeholderOnly) { gate.Complete(id, false); return; }
#if UNITY_EDITOR
        // Intentional test control. No timer, closing the panel is not completion.
#elif UNITY_WEBGL
        BeachAdShow(adUnitId, gameObject.name, id);
#else
        gate.Complete(id, false);
#endif
#endif
    }
    public void SimulateCompleted()
    {
        if (CanSimulate) gate.Complete(gate.PendingId, true);
    }
    public void ConfirmAd()
    {
        if (NeedsConsent && Pending) { consented = true; StartNativeRequest(gate.PendingId); }
        else SimulateCompleted();
    }
    public void OpenGamePrivacy() { if (Configuration != null && Configuration.Valid) Application.OpenURL(Configuration.privacyPolicyUrl); }
    public void OpenAdPrivacy() => Application.OpenURL("https://ssp.dirichlet.cn/docs/agreement/");
    private void StartNativeRequest(int id)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (this == null || !isActiveAndEnabled || gate.PendingId != id || !consented || !CanShow) return;
        StatusMessage = "正在加载激励视频\n可取消并继续游戏";
        requestDeadline = Time.realtimeSinceStartup + Mathf.Max(1f, nativeLoadTimeout);
        try
        {
            // No initialization or network requests before the player's explicit consent.
            using (var privacy = new AndroidJavaClass("com.beach.operations.BeachAdPrivacy")) privacy.CallStatic("disablePersonalization");
            if (DirichletAdSdk.IsInitialized) { LoadNative(id); return; }
            var config = new DirichletAdConfig.Builder().WithMediaId(Configuration.mediaId).WithMediaKey(Configuration.mediaKey)
                .WithMediaName(Application.productName).WithMediaVersion(Application.version).WithGameChannel("TapTap")
                .EnableDebug(false).ShakeEnabled(false).Build();
            DirichletAdSdk.Init(config, result => LoadNative(id), error => FailNativeSdk(id, "广告初始化失败", error));
        }
        catch (Exception) { FailNative(id, "广告初始化失败，请稍后重试"); }
#else
        gate.Complete(id, false);
#endif
    }
    private void LoadNative(int id)
    {
        if (this == null || !isActiveAndEnabled || gate.PendingId != id) return;
        try
        {
            var request = new DirichletAdRequest.Builder().WithSpaceId(Configuration.rewardedSpaceId)
                .WithRewardName("海岸支持或额外救援").WithRewardAmount(1).Build();
            if (adNative == null) adNative = DirichletAdManager.CreateAdNative();
            adNative.LoadRewardVideoAd(request, ad =>
            {
                if (this == null || !isActiveAndEnabled || gate.PendingId != id) { DestroyNative(ad); return; }
                if (ad == null) { FailNative(id, "广告加载失败，请稍后重试"); return; }
                BindNativeCallbacks(id, ad);
                try
                {
                    // Show queues an Android UI operation; Shown can arrive after Unity resumes.
                    presentationRequested = true;
                    requestDeadline = Time.realtimeSinceStartup + Mathf.Max(1f, nativeShowTimeout);
                    StatusMessage = "正在打开激励视频\n奖励以广告服务核验结果为准";
                    if (!ad.IsLoaded || !ad.IsValid || !ad.Show()) FailNative(id, "广告无法播放，请稍后重试");
                }
                catch (Exception) { FailNative(id, "广告无法播放，请稍后重试"); }
            }, error => FailNativeSdk(id, "广告加载失败", error));
        }
        catch (Exception) { FailNative(id, "广告加载失败，请稍后重试"); }
    }
    private bool IsCurrentNative(int id, DirichletRewardVideoAd ad)
        => this != null && isActiveAndEnabled && gate.PendingId == id && nativeAd == ad;
    private void BindNativeCallbacks(int id, DirichletRewardVideoAd ad)
    {
        nativeAd = ad;
        nativeClosed = nativeVerified = verificationReceived = false;
        ad.RewardVerified += args =>
        {
            if (!IsCurrentNative(id, ad)) return;
            verificationReceived = true;
            nativeVerified |= args.IsVerified;
            if (!nativeVerified) LastError = "广告奖励未通过核验 · " + args.Code;
            if (nativeClosed) FinishNative(id, nativeVerified);
        };
        ad.Shown += () =>
        {
            if (!IsCurrentNative(id, ad) || nativeClosed) return;
            nativeShowing = true;
            requestDeadline = 0f;
            StatusMessage = "激励视频播放中\n奖励以广告服务核验结果为准";
        };
        ad.Closed += () =>
        {
            if (!IsCurrentNative(id, ad) || nativeClosed) return;
            nativeClosed = true;
            nativeShowing = presentationRequested = false;
            if (verificationReceived) { FinishNative(id, nativeVerified); return; }
            // Keep the SDK event route alive for a late verification; closing alone never grants a reward.
            StatusMessage = "正在确认观看结果\n请稍候，取消不发奖";
            requestDeadline = Time.realtimeSinceStartup + Mathf.Max(1f, rewardVerificationTimeout);
        };
    }
    private void FinishNative(int id, bool watched)
    {
        if (this == null || id == 0 || gate.PendingId != id) return;
        var finishedAd = nativeAd;
        ResetNativeState();
        // Complete invalidates the token before invoking gameplay or destroying the SDK object.
        try { gate.Complete(id, watched); }
        finally { DestroyNative(finishedAd); }
    }
    private void FailNative(int id, string message)
    {
        if (this == null || id == 0 || gate.PendingId != id) return;
        LastError = message;
        FinishNative(id, false);
    }
    private void FailNativeSdk(int id, string stage, DirichletError error)
    {
        if (this == null || id == 0 || gate.PendingId != id) return;
        // 保留 SDK 的原因及 session_id；只显示错误码无法诊断后台拒绝原因。
        string detail = error == null ? "SDK 未提供详细原因" : error.Message;
        string key = Configuration == null ? "" : Configuration.mediaKey;
        if (!string.IsNullOrEmpty(key)) detail = detail.Replace(key, "[已隐藏密钥]");
        detail = System.Text.RegularExpressions.Regex.Replace(detail,
            @"(?i)(\b(?:media_?key|access_?token|authorization|oaid|imei|android_?id)\b\s*[\""']?\s*[:=]\s*[\""']?)[^\s,;\}""']+", "$1[已隐藏]");
        // 防止服务端文本被 TMP 当作富文本执行；不打开 SDK 全局调试日志。
        detail = detail.Replace('<', '‹').Replace('>', '›').Trim();
        if (detail.Length > 1024) detail = detail.Substring(0, 1024) + "…";
        string message = stage + " · " + (error == null ? "unknown" : error.Code)
            + (string.IsNullOrEmpty(detail) ? "\nSDK 未提供详细原因" : "\n" + detail);
        Debug.LogWarning("[Beach-Tank/TapADN] " + message);
        FailNative(id, message);
    }
    private void ResetNativeState()
    {
        nativeAd = null;
        nativeShowing = presentationRequested = nativeClosed = nativeVerified = verificationReceived = false;
        requestDeadline = 0f;
        StatusMessage = "";
    }
    private static void DestroyNative(DirichletRewardVideoAd ad)
    {
        try { ad?.Destroy(); }
        catch (Exception) { Debug.LogWarning("TapADN 广告资源释放失败。"); }
    }
    private void Update()
    {
        TickNativeRequest(Time.realtimeSinceStartup);
    }
    private void TickNativeRequest(float now)
    {
        if (!Pending || !consented || nativeShowing || applicationPaused || !applicationFocused || now < resumeGraceUntil) return;
        if (requestDeadline <= 0f || now < requestDeadline) return;
        FailNative(gate.PendingId, nativeClosed ? "广告观看未完成或核验超时，可重试"
            : presentationRequested ? "广告打开超时，可重试" : "广告加载超时，请检查网络后重试");
    }
    private void OnApplicationPause(bool paused)
    {
        applicationPaused = paused;
        if (!paused) ResumeNativeRequest();
    }
    private void OnApplicationFocus(bool focused)
    {
        applicationFocused = focused;
        if (focused) ResumeNativeRequest();
    }
    private void ResumeNativeRequest()
    {
        // Let queued SDK callbacks run before a foreground timeout is considered.
        resumeGraceUntil = Time.realtimeSinceStartup + 0.75f;
        if (Pending && presentationRequested && !nativeShowing && !nativeClosed)
            requestDeadline = Time.realtimeSinceStartup + Mathf.Max(1f, nativeShowTimeout);
    }
    // Invoked only by the platform bridge's onClose/onError, never by successful show().
    public void OnPlatformRewardedResult(string json)
    {
        if (placeholderOnly || Application.platform == RuntimePlatform.Android) return;
        try { var result = JsonUtility.FromJson<Result>(json); if (result != null) gate.Complete(result.id, result.watched); }
        catch (ArgumentException) { gate.Complete(gate.PendingId, false); }
    }
    public void Cancel()
    {
        int pendingId = gate.PendingId;
        gate.Cancel(); // Invalidate first: destroying native UI can synchronously emit Closed.
        var cancelledAd = nativeAd;
        ResetNativeState();
        DestroyNative(cancelledAd);
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!placeholderOnly && pendingId != 0) BeachAdCancel(pendingId);
#endif
    }
    private void OnDisable() => Cancel();
}
