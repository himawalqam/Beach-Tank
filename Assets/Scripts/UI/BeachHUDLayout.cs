using UnityEngine;
using TMPro;
using UnityEngine.UI;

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
    private CanvasGroup memoryGroup;
    private CanvasGroup stageGroup;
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
        memoryGroup = memory != null ? memory.GetComponent<CanvasGroup>() : null;
        stageGroup = stage != null ? stage.GetComponent<CanvasGroup>() : null;
        ApplyTaskStyle();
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
        bool showMemory = !showGuidance && (memory != null && memory.gameObject.activeSelf || stage != null && stage.gameObject.activeSelf);
        if (memoryGroup != null)
        {
            memoryGroup.alpha = showGuidance ? 0f : 1f;
        }

        if (stageGroup != null)
        {
            stageGroup.alpha = showGuidance ? 0f : 1f;
        }
        float targetHeight = 134f + (showGuidance || showMemory ? 34f : 0f);
        float height = Application.isPlaying ? StepMissionHeight(missionHeight, targetHeight, Time.unscaledDeltaTime) : targetHeight;
        bool heightChanged = height != missionHeight;
        missionHeight = height;
        if (safe.rect.size == lastSize && stacked == lastStacked && showGuidance == lastGuidance
            && showMemory == lastMemory && !heightChanged) return;
        lastStacked = stacked;
        lastGuidance = showGuidance;
        lastMemory = showMemory;
        lastSize = safe.rect.size;
        float missionWidth = Mathf.Min(760f, Mathf.Max(480f, lastSize.x - 460f));
        float missionX = 28f + missionWidth * 0.5f;
        Vector2 topLeft = new Vector2(0, 1);
        Box(hud.Find("WaveBackdrop"), topLeft, new Vector2(missionX, -20f - height * 0.5f), new Vector2(missionWidth, height));
        Box(hud.Find("Wave"), topLeft, new Vector2(missionX, -46), new Vector2(missionWidth - 44, 34));
        Box(hud.Find("Encounter"), topLeft, new Vector2(missionX, -101), new Vector2(missionWidth - 44, 72));
        Box(hud.Find("Guidance"), topLeft, new Vector2(missionX, -160), new Vector2(missionWidth - 44, 34));
        Box(memory, topLeft, new Vector2(missionX, -160), new Vector2(missionWidth - 44, 34));
        Box(stage, topLeft, new Vector2(missionX, -160), new Vector2(missionWidth - 44, 34));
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

    private void ApplyTaskStyle()
    {
        if (hud == null) return;
        var backdrop = hud.Find("WaveBackdrop");
        if (backdrop != null)
        {
            var image = backdrop.GetComponent<Image>();
            image.sprite = Resources.Load<Sprite>("BeachCoastalKit/Surface");
            image.type = Image.Type.Sliced;
            image.color = new Color32(32, 49, 57, 235);
            foreach (Transform child in backdrop)
            {
                child.gameObject.SetActive(false);
            }

            foreach (var depth in backdrop.GetComponents<BeachPanelDepth>())
            {
                depth.enabled = false;
            }

            foreach (var shadow in backdrop.GetComponents<Shadow>())
            {
                shadow.enabled = false;
            }
        }

        var font = Resources.Load<TMP_FontAsset>("BeachDossier/NotoSansSC-Regular SDF");
        TaskText(hud.Find("Wave"), font, 22f, new Color32(201, 216, 205, 255));
        TaskText(hud.Find("Encounter"), font, 28f, new Color32(246, 239, 221, 255));
        TaskText(hud.Find("Guidance"), font, 21f, new Color32(225, 201, 156, 255));
        foreach (var banner in new[] { memory, stage })
        {
            if (banner == null) continue;
            var image = banner.GetComponent<Image>();
            if (image != null)
            {
                image.enabled = false;
            }
            var label = banner.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label == null) continue;
            TaskText(label.transform, font, 21f, new Color32(225, 201, 156, 255));
            BeachUILayout.Region(label.rectTransform, Vector2.zero, Vector2.one);
        }
    }

    private static void TaskText(Transform target, TMP_FontAsset font, float size, Color color)
    {
        if (target == null) return;
        var label = target.GetComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = label.fontSizeMax = size;
        label.fontSizeMin = size - 2f;
        label.color = color;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.margin = Vector4.zero;
        label.enableAutoSizing = true;
        foreach (var shadow in target.GetComponents<Shadow>())
        {
            shadow.enabled = false;
        }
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
