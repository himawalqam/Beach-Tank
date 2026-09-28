using System;
using System.Runtime.InteropServices;
using UnityEngine;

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
    [Serializable] private sealed class Result { public int id; public bool watched; }
    public bool Pending => gate.PendingId != 0;
    public bool IsConfigured => !string.IsNullOrWhiteSpace(adUnitId);
    public bool CanSimulate => Application.isEditor && Pending;
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void BeachAdShow(string unit, string receiver, int id);
    [DllImport("__Internal")] private static extern void BeachAdCancel(int id);
#endif
    public void Request(Action<bool> completed)
    {
        int id = gate.Begin(completed);
        if (placeholderOnly) return; // No platform call/SDK. Only explicit Editor completion or cancellation.
#if UNITY_EDITOR
        // Intentional test control. No timer, closing the panel is not completion.
#elif UNITY_WEBGL
        BeachAdShow(adUnitId, gameObject.name, id);
#else
        gate.Complete(id, false);
#endif
    }
    public void SimulateCompleted()
    {
#if UNITY_EDITOR
        gate.Complete(gate.PendingId, true);
#endif
    }
    // Invoked only by the platform bridge's onClose/onError, never by successful show().
    public void OnPlatformRewardedResult(string json)
    {
        if (placeholderOnly) return;
        try { var result = JsonUtility.FromJson<Result>(json); if (result != null) gate.Complete(result.id, result.watched); }
        catch (ArgumentException) { gate.Complete(gate.PendingId, false); }
    }
    public void Cancel()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!placeholderOnly && Pending) BeachAdCancel(gate.PendingId);
#endif
        gate.Cancel();
    }
    private void OnDisable() => Cancel();
}
