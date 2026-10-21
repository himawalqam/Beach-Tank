using System;
using System.Runtime.InteropServices;
using UnityEngine;
using Dirichlet.Ad;

/// <summary>
/// Exactly one pending callback, including cancellation and stale callbacks across runs.
/// </summary>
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
        PendingId = 0;
        callback = null;
        done?.Invoke(watched);
        return true;
    }

    public void Cancel()
    {
        PendingId = 0;
        callback = null;
    }
}

[DisallowMultipleComponent]
public sealed class BeachRewardedAds : MonoBehaviour
{
    [SerializeField]
    private bool placeholderOnly = true;
    [SerializeField]
    private string adUnitId = "";
    [SerializeField, Min(1f)]
    private float nativeLoadTimeout = 25f;
    [SerializeField, Min(1f)]
    private float nativeShowTimeout = 10f;
    [SerializeField, Min(1f)]
    private float rewardVerificationTimeout = 5f;
    private readonly BeachAdGate gate = new BeachAdGate();
    private BeachAdConfiguration configuration;
    private DirichletAdNative adNative;
    private DirichletRewardVideoAd nativeAd;
    private bool consented;
    private bool nativeShowing;
    private bool presentationRequested;
    private bool nativeClosed;
    private bool nativeVerified;
    private bool verificationReceived;
    private bool applicationPaused;
    private bool applicationFocused = true;
    private float requestDeadline;
    private float resumeGraceUntil;

    public string StatusMessage { get; private set; } = "";
    public string LastError { get; private set; } = "";

    private BeachAdConfiguration Configuration => configuration != null ? configuration : (configuration = Resources.Load<BeachAdConfiguration>("BeachAds"));

    public bool NeedsConsent => Application.platform == RuntimePlatform.Android && Configuration != null && Configuration.Valid && !consented;

    public bool HasGamePrivacy => Configuration != null && Configuration.Valid;

    public string ConsentNotice => "广告由 TapADN 提供（上海艾得蒽数字科技有限公司）\n设备、网络信息用于广告投放、统计与反作弊\n个性化广告已关闭 · 不申请电话、定位权限\n请先阅读游戏隐私说明及广告服务隐私政策\n同意后观看；拒绝可继续游戏";

    [Serializable]
    private sealed class Result
    {
        public int id;
        public bool watched;
    }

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

    public bool CanSimulate => !Application.isEditor && BeachRuntimeCapabilities.DesktopTesting && Pending;
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void BeachAdShow(string unit, string receiver, int id);
    [DllImport("__Internal")]
    private static extern void BeachAdCancel(int id);
#endif
    public void Request(Action<bool> completed)
    {
        Cancel();
        LastError = "";
        int id = gate.Begin(completed);
#if UNITY_EDITOR
        // SDK 的编辑器 Noop 会假装成功；真实广告入口必须明确失败，不能模拟发奖。
        FailNativeSdk(
            id,
            "编辑器真实广告不可用（本地检查）",
            new DirichletError(BeachAdDiagnostics.EditorErrorCode, BeachAdDiagnostics.EditorErrorMessage)
        );
#else
        if (BeachRuntimeCapabilities.DesktopTesting)
            return;
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!CanShow)
        {
            FailNative(id, "广告暂未开放");
            return;
        }

        if (NeedsConsent)
            return;
        StartNativeRequest(id);
#else
        if (placeholderOnly)
        {
            gate.Complete(id, false);
            return;
        }
#if UNITY_WEBGL
        BeachAdShow(adUnitId, gameObject.name, id);
#else
        gate.Complete(id, false);
#endif
#endif
#endif
    }

    public void SimulateCompleted()
    {
        if (CanSimulate)
        {
            gate.Complete(gate.PendingId, true);
        }
    }

    public void ConfirmAd()
    {
        if (NeedsConsent && Pending)
        {
            consented = true;
            StartNativeRequest(gate.PendingId);
        }
        else
        {
            SimulateCompleted();
        }
    }

    public void OpenGamePrivacy()
    {
        if (Configuration != null && Configuration.Valid)
        {
            Application.OpenURL(Configuration.privacyPolicyUrl);
        }
    }

    public void OpenAdPrivacy() => Application.OpenURL("https://ssp.dirichlet.cn/docs/agreement/");

    private void StartNativeRequest(int id)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (this == null || !isActiveAndEnabled || gate.PendingId != id || !consented || !CanShow)
            return;
        StatusMessage = "正在加载激励视频\n可取消并继续游戏";
        requestDeadline = Time.realtimeSinceStartup + Mathf.Max(1f, nativeLoadTimeout);
        try
        {
            // No initialization or network requests before the player's explicit consent.
            using (var privacy = new AndroidJavaClass("com.beach.operations.BeachAdPrivacy"))
            {
                privacy.CallStatic("disablePersonalization");
            }

            if (DirichletAdSdk.IsInitialized)
            {
                LoadNative(id);
                return;
            }

            var config = BeachAdDiagnostics.CreateSdkConfiguration(Configuration);
            BeachAdDiagnostics.LogStage(id, "Initialize", Configuration);
            DirichletAdSdk.Init(config, result => {
                BeachAdDiagnostics.LogStage(id, "InitializeSuccess nativeSDK=" + DirichletAdSdk.GetVersion(), Configuration);
                LoadNative(id);
            }, error => FailNativeSdk(id, "广告初始化失败", error));
        }
        catch (Exception ex)
        {
            FailNativeSdk(id, "广告初始化异常", new DirichletError(ex.GetType().Name, ex.Message));
        }
#else
        gate.Complete(id, false);
#endif
    }

    private void LoadNative(int id)
    {
        if (this == null || !isActiveAndEnabled || gate.PendingId != id) return;
        try
        {
            var request = BeachAdDiagnostics.CreateRewardRequest(Configuration);
            BeachAdDiagnostics.LogStage(id, "LoadRewardVideoAd", Configuration);
            if (adNative == null)
            {
                adNative = DirichletAdManager.CreateAdNative();
            }

            adNative.LoadRewardVideoAd(request, ad =>
            {
                if (this == null || !isActiveAndEnabled || gate.PendingId != id)
                {
                    DestroyNative(ad);
                    return;
                }

                if (ad == null)
                {
                    FailNative(id, "广告加载失败，请稍后重试");
                    return;
                }

                BindNativeCallbacks(id, ad);
                // Android Bridge 现在仅在 onRewardVideoCached 后进入此成功回调。
                BeachAdDiagnostics.LogStage(id, "RewardVideoCached", Configuration);
                TryPresentNative(id, ad);
                }, error => FailNativeSdk(id, "广告加载失败", error));
        }
        catch (Exception ex)
        {
            FailNativeSdk(id, "广告加载异常", new DirichletError(ex.GetType().Name, ex.Message));
        }
    }

    private bool IsCurrentNative(int id, DirichletRewardVideoAd ad) => this != null && isActiveAndEnabled && gate.PendingId == id && nativeAd == ad;

    private void TryPresentNative(int id, DirichletRewardVideoAd ad)
    {
        // 和成功 Demo 一样，缓存完成后还要等待应用处于前台。
        if (!IsCurrentNative(id, ad) || applicationPaused || !applicationFocused || presentationRequested || nativeClosed) return;
        try
        {
            presentationRequested = true;
            requestDeadline = Time.realtimeSinceStartup + Mathf.Max(1f, nativeShowTimeout);
            StatusMessage = "正在打开激励视频\n奖励以广告服务核验结果为准";
            if (!ad.IsLoaded || !ad.IsValid || !ad.Show())
            {
                FailNative(id, "广告无法播放，请稍后重试");
            }
        }
        catch (Exception ex)
        {
            FailNativeSdk(id, "广告展示异常", new DirichletError(ex.GetType().Name, ex.Message));
        }
    }

    private void BindNativeCallbacks(int id, DirichletRewardVideoAd ad)
    {
        nativeAd = ad;
        nativeClosed = nativeVerified = verificationReceived = false;
        ad.RewardVerified += args =>
        {
            if (!IsCurrentNative(id, ad)) return;
            verificationReceived = true;
            nativeVerified |= args.IsVerified;
            if (!nativeVerified)
            {
                var error = new DirichletError(args.Code.ToString(), args.Message);
                BeachAdDiagnostics.LogFailure(id, "广告奖励未通过核验", error, Configuration);
                LastError = SdkFailureDetails(id, "广告奖励未通过核验", error);
            }

            if (nativeClosed)
            {
                FinishNative(id, nativeVerified);
            }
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
            if (verificationReceived)
            {
                FinishNative(id, nativeVerified);
                return;
            }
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
        try
        {
            gate.Complete(id, watched);
        }
        finally
        {
            DestroyNative(finishedAd);
        }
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
        BeachAdDiagnostics.LogFailure(id, stage, error, Configuration);
        FailNative(id, SdkFailureDetails(id, stage, error));
    }

    private string SdkFailureDetails(int id, string stage, DirichletError error)
    {
        return BeachAdDiagnostics.FormatFailure(stage, error, Configuration, true) + "\n\n以上为完整错误详情。SDK 若只返回 HTTP 状态码，则未提供响应正文或具体拒绝原因。" + "\n\n本地诊断：" + DateTimeOffset.Now.ToString("o") + "\nlocalRequestId=" + id + "（客户端关联号）\n" + BeachAdDiagnostics.ConfigurationSummary(Configuration);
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
        try
        {
            ad?.Destroy();
        }
        catch (Exception)
        {
            Debug.LogWarning("TapADN 广告资源释放失败。");
        }
    }

    private void Update()
    {
        TickNativeRequest(Time.realtimeSinceStartup);
    }

    private void TickNativeRequest(float now)
    {
        if (!Pending || !consented || nativeShowing || applicationPaused || !applicationFocused || now < resumeGraceUntil) return;
        if (requestDeadline <= 0f || now < requestDeadline) return;
        FailNative(gate.PendingId, nativeClosed ? "广告观看未完成或核验超时，可重试" : presentationRequested ? "广告打开超时，可重试" : "广告加载超时，请检查网络后重试");
    }

    private void OnApplicationPause(bool paused)
    {
        applicationPaused = paused;
        if (!paused)
        {
            ResumeNativeRequest();
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        applicationFocused = focused;
        if (focused)
        {
            ResumeNativeRequest();
        }
    }

    private void ResumeNativeRequest()
    {
        // Let queued SDK callbacks run before a foreground timeout is considered.
        resumeGraceUntil = Time.realtimeSinceStartup + 0.75f;
        if (Pending && nativeAd != null && !presentationRequested && !nativeClosed)
        {
            TryPresentNative(gate.PendingId, nativeAd);
        }

        if (Pending && presentationRequested && !nativeShowing && !nativeClosed)
        {
            requestDeadline = Time.realtimeSinceStartup + Mathf.Max(1f, nativeShowTimeout);
        }
    }

    // Invoked only by the platform bridge's onClose/onError, never by successful show().
    public void OnPlatformRewardedResult(string json)
    {
        if (placeholderOnly || Application.platform == RuntimePlatform.Android) return;
        try
        {
            var result = JsonUtility.FromJson<Result>(json);
            if (result != null)
            {
                gate.Complete(result.id, result.watched);
            }
        }
        catch (ArgumentException)
        {
            gate.Complete(gate.PendingId, false);
        }
    }

    public void Cancel()
    {
        int pendingId = gate.PendingId;
        gate.Cancel();
        // Invalidate first: destroying native UI can synchronously emit Closed.
        var cancelledAd = nativeAd;
        ResetNativeState();
        DestroyNative(cancelledAd);
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!placeholderOnly && pendingId != 0)
        {
            BeachAdCancel(pendingId);
        }
#endif
    }

    private void OnDisable() => Cancel();
}
