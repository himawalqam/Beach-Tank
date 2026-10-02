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
    private readonly BeachAdGate gate = new BeachAdGate();
    private BeachAdConfiguration configuration;
    private DirichletRewardVideoAd nativeAd;
    private bool consented, nativeShowing;
    private float requestDeadline;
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
        int id = gate.Begin(completed);
        if (BeachRuntimeCapabilities.DesktopTesting) return;
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!CanShow) { gate.Complete(id, false); return; }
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
        requestDeadline = Time.realtimeSinceStartup + 25f;
        try
        {
            // No initialization or network requests before the player's explicit consent.
            using (var privacy = new AndroidJavaClass("com.beach.operations.BeachAdPrivacy")) privacy.CallStatic("disablePersonalization");
            var config = new DirichletAdConfig.Builder().WithMediaId(Configuration.mediaId).WithMediaKey(Configuration.mediaKey)
                .WithMediaName(Application.productName).WithMediaVersion(Application.version).WithGameChannel("TapTap")
                .EnableDebug(false).ShakeEnabled(false).Build();
            DirichletAdSdk.Init(config, result => LoadNative(id), error => FailNative(id));
        }
        catch (Exception) { FailNative(id); }
#else
        gate.Complete(id, false);
#endif
    }
    private void LoadNative(int id)
    {
        if (this == null || !isActiveAndEnabled || gate.PendingId != id) return;
        var request = new DirichletAdRequest.Builder().WithSpaceId(Configuration.rewardedSpaceId).WithRewardName("海岸支持或额外救援").WithRewardAmount(1).Build();
        DirichletAdManager.CreateAdNative().LoadRewardVideoAd(request, ad =>
        {
            if (this == null || !isActiveAndEnabled || gate.PendingId != id) { ad.Destroy(); return; }
            nativeAd = ad; bool verified = false;
            ad.RewardVerified += args => { if (gate.PendingId == id && args.IsVerified) verified = true; };
            ad.Shown += () => { nativeShowing = true; };
            ad.Closed += () =>
            {
                if (nativeAd == ad) { nativeAd = null; nativeShowing = false; }
                ad.Destroy(); gate.Complete(id, verified);
            };
            if (!ad.IsLoaded || !ad.IsValid || !ad.Show()) FailNative(id);
        }, error => FailNative(id));
    }
    private void FailNative(int id)
    {
        if (gate.PendingId != id) return;
        nativeShowing = false; nativeAd?.Destroy(); nativeAd = null; gate.Complete(id, false);
    }
    private void Update()
    {
        if (Pending && consented && !nativeShowing && requestDeadline > 0f && Time.realtimeSinceStartup >= requestDeadline) FailNative(gate.PendingId);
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
        nativeAd?.Destroy(); nativeAd = null; nativeShowing = false; requestDeadline = 0f;
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!placeholderOnly && pendingId != 0) BeachAdCancel(pendingId);
#endif
    }
    private void OnDisable() => Cancel();
}
