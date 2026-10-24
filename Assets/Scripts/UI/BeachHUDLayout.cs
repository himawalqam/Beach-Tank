using UnityEngine;
using TMPro;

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
    private TextMeshProUGUI guidance;
    private Transform memory;
    private Transform stage;
    private bool lastStacked;
    private bool lastGuidance;
    private bool lastMemory;
    private float missionHeight = -1f;
    private Vector2 lastSize;

    private void OnEnable()
    {
        safe = transform.Find("SafeArea") as RectTransform;
        hud = safe != null ? safe.Find("GameplayHUD") as RectTransform : null;
        boss = hud != null ? hud.Find("BossHUD")?.gameObject : null;
        escort = hud != null ? hud.Find("EscortHUD")?.gameObject : null;
        guidance = hud != null ? hud.Find("Guidance")?.GetComponent<TextMeshProUGUI>() : null;
        memory = hud != null ? hud.Find("CampaignMemoryBanner") : null;
        stage = hud != null ? hud.Find("CampaignStageBanner") : null;
        missionHeight = -1f;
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
        bool showGuidance = guidance != null && guidance.gameObject.activeSelf && !string.IsNullOrEmpty(guidance.text);
        bool showMemory = memory != null && memory.gameObject.activeSelf || stage != null && stage.gameObject.activeSelf;
        float targetHeight = 116f + (showGuidance ? 34f : 0f) + (showMemory ? 26f : 0f);
        float height = Application.isPlaying ? StepMissionHeight(missionHeight, targetHeight, Time.unscaledDeltaTime) : targetHeight;
        bool heightChanged = height != missionHeight;
        missionHeight = height;
        if (safe.rect.size == lastSize && stacked == lastStacked && showGuidance == lastGuidance
            && showMemory == lastMemory && !heightChanged) return;
        lastStacked = stacked;
        lastGuidance = showGuidance;
        lastMemory = showMemory;
        lastSize = safe.rect.size;
        float missionWidth = Mathf.Min(920f, Mathf.Max(500f, lastSize.x - 784f));
        float missionX = Mathf.Min(0f, lastSize.x * 0.5f - 392f - missionWidth * 0.5f);
        Box(hud.Find("WaveBackdrop"), new Vector2(0.5f, 1), new Vector2(missionX, -18f - height * 0.5f), new Vector2(missionWidth, height));
        Box(hud.Find("Wave"), new Vector2(0.5f, 1), new Vector2(missionX, -44), new Vector2(missionWidth - 56, 32));
        Box(hud.Find("Encounter"), new Vector2(0.5f, 1), new Vector2(missionX, -92), new Vector2(missionWidth - 56, 62));
        Box(hud.Find("Guidance"), new Vector2(0.5f, 1), new Vector2(missionX, -142), new Vector2(missionWidth - 56, 28));
        float memoryY = showGuidance ? -170f : -142f;
        Box(memory, new Vector2(0.5f, 1), new Vector2(missionX, memoryY), new Vector2(missionWidth - 56, 24));
        Box(stage, new Vector2(0.5f, 1), new Vector2(missionX, memoryY), new Vector2(missionWidth - 56, 24));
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
        float contextTop = 18f + height + 42f;
        Box(hud.Find("BossHUD"), new Vector2(0.5f, 1), new Vector2(0, -contextTop), new Vector2(520, 64));
        Box(hud.Find("EscortHUD"), new Vector2(0.5f, 1), new Vector2(0, -contextTop - (stacked ? 78f : 0f)), new Vector2(520, 64));
        Box(
            hud.Find("AdventureHUD/Feedback"),
            new Vector2(0.5f, 1),
            new Vector2(0, -contextTop - (stacked ? 148f : 70f)),
            new Vector2(Mathf.Min(640, lastSize.x * 0.5f), 40)
        );
    }

    private static float StepMissionHeight(float current, float target, float deltaTime)
    {
        // Open immediately so new instructions never appear outside the card; fold away with a short ease-out.
        if (current <= target || Mathf.Abs(current - target) < 0.1f) return target;
        return Mathf.Lerp(current, target, 1f - Mathf.Exp(-20f * Mathf.Max(0f, deltaTime)));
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
