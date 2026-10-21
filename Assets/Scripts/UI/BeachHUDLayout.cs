using UnityEngine;

/// <summary>
/// Mobile cards in reference units; CanvasScaler owns the root scale.
/// </summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class BeachHUDLayout : MonoBehaviour
{
    [SerializeField]
    private Vector2 pausePosition = new Vector2(-55, -55);
    [SerializeField]
    private float waterRecoveryGap = 26;
    private RectTransform safe;
    private RectTransform hud;
    private GameObject boss;
    private GameObject escort;
    private bool lastStacked;
    private Vector2 lastSize;

    private void OnEnable()
    {
        safe = transform.Find("SafeArea") as RectTransform;
        hud = safe != null ? safe.Find("GameplayHUD") as RectTransform : null;
        boss = hud != null ? hud.Find("BossHUD")?.gameObject : null;
        escort = hud != null ? hud.Find("EscortHUD")?.gameObject : null;
        lastSize = Vector2.zero;
    }

    public void Refresh()
    {
        lastSize = Vector2.zero;
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (safe == null || hud == null || safe.rect.width <= 0f) return;
        bool stacked = boss != null && escort != null && boss.activeSelf && escort.activeSelf;
        if (safe.rect.size == lastSize && stacked == lastStacked) return;
        lastStacked = stacked;
        lastSize = safe.rect.size;
        float missionWidth = Mathf.Min(920f, Mathf.Max(320f, lastSize.x - 784f));
        Box(hud.Find("WaveBackdrop"), new Vector2(0.5f, 1), new Vector2(0, -76), new Vector2(missionWidth, 112));
        Box(hud.Find("Wave"), new Vector2(0.5f, 1), new Vector2(0, -45), new Vector2(missionWidth - 40, 40));
        Box(hud.Find("Encounter"), new Vector2(0.5f, 1), new Vector2(0, -94), new Vector2(missionWidth - 40, 52));
        float dock = Mathf.Min(606f, lastSize.x * 0.40f);
        float leftWidth = (dock - 14f) * 0.46f;
        float rightWidth = (dock - 14f) * 0.54f;
        Box(hud.Find("HealthPanel"), new Vector2(0.5f, 0), new Vector2(-dock * 0.5f + leftWidth * 0.5f, 68), new Vector2(leftWidth, 80));
        Box(hud.Find("CombatHUD"), new Vector2(0.5f, 0), new Vector2(dock * 0.5f - rightWidth * 0.5f, 68), new Vector2(rightWidth, 80));
        Box(hud.Find("AdventureHUD/ProgressPanel"), new Vector2(0.5f, 0), new Vector2(0, 151), new Vector2(dock, 28));
        Box(hud.Find("AdventureHUD/XPTrack"), new Vector2(0.5f, 0), new Vector2(0, 128), new Vector2(dock, 5));
        Box(
            hud.Find("WaterRecoveryIcon"),
            new Vector2(0.5f, 0),
            new Vector2(-dock * 0.5f + leftWidth - waterRecoveryGap, 81),
            new Vector2(25, 25)
        );
        float actionWidth = Mathf.Min(122f, ((lastSize.x - dock) * 0.5f - 68f) / 3f);
        float energyWidth = actionWidth * 2f + 12f;
        Box(hud.Find("AbilityEnergy"), Vector2.zero, new Vector2(28f + energyWidth * 0.5f, 68f), new Vector2(energyWidth, 88f));
        Box(
            hud.Find("RefillAmmo"),
            Vector2.zero,
            new Vector2(28f + (actionWidth + 12f) * 2f + actionWidth * 0.5f, 68f),
            new Vector2(actionWidth, 88f)
        );
        const float walletWidth = 252f;
        Box(safe.Find("WalletBackdrop"), Vector2.one, new Vector2(-walletWidth * 0.5f - 116, -55), new Vector2(walletWidth, 70));
        Box(safe.Find("Wallet"), Vector2.one, new Vector2(-walletWidth * 0.5f - 116, -55), new Vector2(walletWidth - 24, 64));
        Box(hud.Find("Pause"), Vector2.one, pausePosition, new Vector2(70, 70));
        float contextY = Mathf.Clamp(lastSize.y * 0.30f, 270f, 330f);
        Box(hud.Find("CollectSupply"), new Vector2(0.5f, 0), new Vector2(0, contextY), new Vector2(360, 68));
        Box(hud.Find("InteractionBackdrop"), new Vector2(0.5f, 0), new Vector2(0, contextY), new Vector2(384, 84));
        Box(hud.Find("SupplyHint"), new Vector2(0.5f, 0), new Vector2(0, contextY - 62), new Vector2(520, 42));
        Box(hud.Find("InstallationProgress"), new Vector2(0.5f, 0), new Vector2(0, contextY + 90), new Vector2(180, 142));
        Box(hud.Find("BossHUD"), new Vector2(0.5f, 1), new Vector2(0, -180), new Vector2(520, 64));
        Box(hud.Find("EscortHUD"), new Vector2(0.5f, 1), new Vector2(0, stacked ? -258 : -180), new Vector2(520, 64));
        Box(
            hud.Find("AdventureHUD/Feedback"),
            new Vector2(0.5f, 1),
            new Vector2(0, stacked ? -328 : -250),
            new Vector2(Mathf.Min(640, lastSize.x * 0.5f), 40)
        );
    }

    private static void Box(Transform item, Vector2 anchor, Vector2 position, Vector2 size)
    {
        if (item == null) return;
        var rect = (RectTransform)item;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
    }
}
