using TMPro;
using UnityEngine;

public sealed class BeachRunUI : MonoBehaviour
{
    [SerializeField] private GameObject gameplayHud, menuPanel, upgradePanel, pausePanel, resultPanel, adPanel;
    [SerializeField] private TextMeshProUGUI walletLabel, waveLabel, encounterLabel, resultTitle, resultDetail, menuDetail;
    [SerializeField] private UnityEngine.UI.Button startButton, pauseButton, resumeButton, pauseRestartButton, pauseMenuButton;
    [SerializeField] private UnityEngine.UI.Button restartButton, resultMenuButton, menuUpgradeButton, resultUpgradeButton, menuAdButton, resultAdButton, closeAdButton;
    [SerializeField] private UnityEngine.UI.Button[] upgradeButtons;
    [SerializeField] private TextMeshProUGUI[] upgradeLabels;
    [SerializeField] private GameObject editorHint;
    [SerializeField] private GameObject supplyPanel;
    [SerializeField] private UnityEngine.UI.Button[] supplyButtons;
    [SerializeField] private TextMeshProUGUI[] supplyLabels;
    [SerializeField] private TextMeshProUGUI supplyDetail, supplyHint, saveStatus, adDetail;
    [SerializeField] private GameObject interactionBackdrop;
    [SerializeField] private UnityEngine.UI.Button simulateAdButton;
    [SerializeField] private UnityEngine.UI.Button skipSupplyButton;
    [SerializeField] private UnityEngine.UI.Button skipUpgradeButton;
    [SerializeField] private UnityEngine.UI.Button collectSupplyButton;
    [SerializeField] private GameObject bossHud;
    [SerializeField] private TextMeshProUGUI bossTitle;
    [SerializeField] private UnityEngine.UI.Image bossFill;
    [SerializeField] private GameObject escortHud;
    [SerializeField] private TextMeshProUGUI escortTitle;
    [SerializeField] private UnityEngine.UI.Image escortFill;
    private BeachEscortMission trackedEscort;
    [SerializeField] private UnityEngine.UI.Image waterRecoveryIcon;
    [SerializeField] private Sprite waterLockedSprite, waterUnlockedSprite;
    [SerializeField] private GameObject revivePanel;
    [SerializeField] private TextMeshProUGUI reviveCountdown, reviveDetail;
    [SerializeField] private UnityEngine.UI.Button reviveButton, declineReviveButton;
    private BeachBossController trackedBoss;
    private Renderer[] bossRenderers;
    private Camera gameplayCamera;
    private int lastReviveSecond = -1, lastBossHealth = -1;
    private BeachRunController controller;
    public bool AdPlaceholderOpen => adPanel != null && adPanel.activeSelf;
    public bool AmmoOnlySupply { get; private set; }
    private static readonly string[] Titles = { "威力强化", "扩容弹匣", "快速换弹", "高速射击", "轻快步伐", "稳定握持" };
    private static readonly string[] Descriptions = { "射击伤害 +15%", "弹匣容量 +6", "换弹时间 -15%", "射击频率 +15%", "移动速度 +12%", "后坐反馈 -20%" };

    private void Start()
    {
        if (editorHint == null) return;
        editorHint.SetActive(false);
        editorHint.GetComponent<TextMeshProUGUI>().text = "WASD / 鼠标 / R / B / 空格 / Shift / Ctrl · E 领取补给 · Esc 暂停 · F1 触摸预览";
    }

    public void Bind(BeachRunController owner)
    {
        if (controller != null) return;
        controller = owner;
        startButton.onClick.AddListener(owner.StartRun);
        pauseButton.onClick.AddListener(owner.Pause);
        resumeButton.onClick.AddListener(owner.Resume);
        pauseRestartButton.onClick.AddListener(owner.StartRun);
        pauseMenuButton.onClick.AddListener(owner.ReturnToMenu);
        restartButton.onClick.AddListener(owner.StartRun);
        resultMenuButton.onClick.AddListener(owner.ReturnToMenu);
        menuUpgradeButton.onClick.AddListener(owner.BuyWeaponUpgrade);
        resultUpgradeButton.onClick.AddListener(owner.BuyWeaponUpgrade);
        menuAdButton.onClick.AddListener(owner.ShowAdPlaceholder);
        resultAdButton.onClick.AddListener(owner.ShowAdPlaceholder);
        closeAdButton.onClick.AddListener(owner.CloseAd);
        if (simulateAdButton != null) simulateAdButton.onClick.AddListener(owner.SimulateRewardAd);
        if (skipSupplyButton != null) skipSupplyButton.onClick.AddListener(owner.SkipSupply);
        if (skipUpgradeButton != null) skipUpgradeButton.onClick.AddListener(owner.SkipUpgrade);
        if (collectSupplyButton != null) collectSupplyButton.onClick.AddListener(owner.CollectNearbySupply);
        if (reviveButton != null) reviveButton.onClick.AddListener(owner.RequestRevive);
        if (declineReviveButton != null) declineReviveButton.onClick.AddListener(owner.DeclineRevive);
        if (supplyButtons != null) for (int i = 0; i < supplyButtons.Length; i++)
        { int index = i; supplyButtons[i].onClick.AddListener(() => owner.ChooseSupply(index)); }
        for (int i = 0; i < upgradeButtons.Length; i++)
        {
            int index = i;
            upgradeButtons[i].onClick.AddListener(() => owner.ChooseUpgrade(index));
        }
    }

    public void Show(BeachRunModel run, BeachProgress progress, BeachUpgrade[] choices)
    {
        gameplayHud.SetActive(run.Phase == BeachRunPhase.Combat);
        menuPanel.SetActive(run.Phase == BeachRunPhase.Menu);
        upgradePanel.SetActive(run.Phase == BeachRunPhase.Upgrade);
        pausePanel.SetActive(run.Phase == BeachRunPhase.Paused);
        resultPanel.SetActive(run.Phase == BeachRunPhase.Victory || run.Phase == BeachRunPhase.Defeat);
        adPanel.SetActive(false);
        if (bossHud != null) bossHud.SetActive(false);
        if (escortHud != null) escortHud.SetActive(false);
        if (supplyPanel != null) supplyPanel.SetActive(run.Phase == BeachRunPhase.Supply);
        if (revivePanel != null) revivePanel.SetActive(run.Phase == BeachRunPhase.Revive);
        if (saveStatus != null) saveStatus.text = BeachProgressStore.Status + (string.IsNullOrEmpty(BeachProfileStore.Status) ? "" : "\n" + BeachProfileStore.Status);
        walletLabel.text = "金币 " + progress.Coins;
        menuDetail.text = "武器等级 " + progress.WeaponLevel + " / " + BeachProgress.MaxWeaponLevel
            + "   ·   永久伤害 +" + progress.WeaponLevel * 10 + "%\n25 章 · 75 个任务阶段 · 波间强化 · 金币随通关保存";
        SetUpgradeButton(menuUpgradeButton, progress);
        SetUpgradeButton(resultUpgradeButton, progress);
        if (run.Phase == BeachRunPhase.Upgrade)
        {
            for (int i = 0; i < upgradeLabels.Length; i++)
            {
                BeachUpgrade choice = choices[i];
                upgradeLabels[i].text = Titles[(int)choice] + "\n<size=65%>" + Descriptions[(int)choice]
                    + "\n直接选择 · 本局有效</size>";
            }
        }
        if (run.Phase == BeachRunPhase.Victory || run.Phase == BeachRunPhase.Defeat)
        {
            resultTitle.text = run.Phase == BeachRunPhase.Victory ? "海岛挑战完成！" : "下次再来，海岸等你！";
            resultDetail.text = "第 " + run.Chapter + " 章 · 完成 " + run.CompletedWaves + " / " + BeachRunModel.WaveCount + " 阶段\n本局金币 +" + run.EarnedCoins
                + "  ·  " + (string.IsNullOrEmpty(BeachProgressStore.Status) ? "已存入钱包" : "请检查存档提示")
                + "\n局内强化重置，永久升级保留";
        }
        // Remove stale selection so holding Enter cannot activate a hidden menu button.
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
    }

    private static void SetUpgradeButton(UnityEngine.UI.Button button, BeachProgress progress)
    {
        var label = button.GetComponentInChildren<TextMeshProUGUI>();
        label.text = progress.WeaponLevel >= BeachProgress.MaxWeaponLevel ? "武器已满级" : "观看广告 · 武器强化";
        button.interactable = progress.WeaponLevel < BeachProgress.MaxWeaponLevel;
    }

    public void UpdateEncounter(BeachRunModel run, string objectiveStatus, Vector3 objectivePosition, bool hasObjectiveMarker,
        int living, int pending, bool needsShore,
        Transform nearest = null, Transform player = null, Quaternion facing = default(Quaternion))
    {
        BeachChapterDefinition chapter = BeachChapterCatalog.Get(run.Chapter);
        waveLabel.text = "第 " + run.Chapter + " 章 · " + chapter.Title + "  " + run.Wave + "/3";
        encounterLabel.text = (needsShore ? "回岸 · " : "") + objectiveStatus + " · 敌 " + (living + pending);
        if (hasObjectiveMarker && player != null)
        {
            Vector3 delta = objectivePosition - player.position; delta.y = 0f;
            float angle = Vector3.SignedAngle(facing * Vector3.forward, delta, Vector3.up);
            string direction = Mathf.Abs(angle) > 120f ? "身后" : angle > 35f ? "右侧" : angle < -35f ? "左侧" : "前方";
            encounterLabel.text += " · " + direction + Mathf.CeilToInt(delta.magnitude) + "m";
        }
        if (!needsShore && !hasObjectiveMarker && nearest != null && player != null)
        {
            Vector3 delta = nearest.position - player.position; delta.y = 0f;
            float angle = Vector3.SignedAngle(facing * Vector3.forward, delta, Vector3.up);
            string direction = Mathf.Abs(angle) > 120f ? "身后" : angle > 35f ? "右侧" : angle < -35f ? "左侧" : "前方";
            encounterLabel.text += " · " + direction + Mathf.CeilToInt(delta.magnitude) + "m";
        }
    }

    public void UpdateEncounter(BeachRunModel run, int living, int pending, bool needsShore,
        Transform nearest = null, Transform player = null, Quaternion facing = default(Quaternion))
    {
        UpdateEncounter(run, "清除本阶段全部敌人", Vector3.zero, false, living, pending, needsShore, nearest, player, facing);
    }

    public void ShowAdPlaceholder()
    {
        if (adDetail != null) adDetail.text = "仅作界面占位 · 未接入广告 SDK · 不发放奖励";
        if (simulateAdButton != null) simulateAdButton.gameObject.SetActive(false);
        adPanel.SetActive(true);
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
    }
    public void HideAdPlaceholder() => adPanel.SetActive(false);

    public void ShowRewardAd()
    {
        adPanel.SetActive(true);
        if (adDetail != null) adDetail.text = BeachRuntimeCapabilities.DesktopTesting
            ? "此处有广告 · 未接入真实 SDK\n模拟完整观看才发奖 · 暂不领取不发奖"
            : "此处有广告 · 未接入真实 SDK\n可以暂不领取，继续游戏";
        if (simulateAdButton != null)
        {
            simulateAdButton.gameObject.SetActive(BeachRuntimeCapabilities.DesktopTesting);
            simulateAdButton.GetComponentInChildren<TextMeshProUGUI>().text = "模拟完整观看";
        }
    }
    public void ShowSupply(PlayerCombat combat, Health health, PlayerWaterRefuge refuge, string message, bool ammoOnly = false)
    {
        if (supplyPanel == null) return;
        AmmoOnlySupply = ammoOnly;
        supplyPanel.SetActive(true);
        var card = (RectTransform)supplyPanel.transform.Find("Card");
        Vector2 available = ((RectTransform)supplyPanel.transform.parent).rect.size;
        card.sizeDelta = new Vector2(Mathf.Min(ammoOnly ? 580f : 860f, available.x * 0.84f), Mathf.Min(ammoOnly ? 420f : 560f, available.y * 0.80f));
        card.Find("Title").GetComponent<TextMeshProUGUI>().text = ammoOnly ? "弹药已用尽" : "广告补给确认";
        supplyDetail.text = message;
        supplyLabels[0].text = "弹药补给\n<size=65%>备弹 +60\n当前备弹 " + combat.ReserveAmmo + "\n观看广告领取</size>";
        supplyLabels[1].text = "清凉急救\n<size=65%>恢复生命 +" + Mathf.CeilToInt(Mathf.Min(30f, health.MaxHealth - health.CurrentHealth)) + "\n当前生命 " + Mathf.CeilToInt(health.CurrentHealth) + " / " + health.MaxHealth + "\n观看广告领取</size>";
        bool unlocked = refuge != null && refuge.RecoveryUnlocked;
        supplyLabels[2].text = "海水疗愈\n<size=65%>水中慢速回血\n仅本局生效\n" + (unlocked ? "本局已获得" : "观看广告解锁") + "</size>";
        int count = 0;
        for (int i = 0; i < supplyButtons.Length; i++)
        {
            bool needed = (!ammoOnly || i == 0) && BeachSupplyRules.CanOffer(i, combat, health, refuge);
            supplyButtons[i].gameObject.SetActive(needed);
            supplyButtons[i].interactable = needed;
            if (needed) count++;
        }
        BeachUILayout.Row(supplyButtons, new Rect(0.07f, 0.22f, 0.86f, 0.35f));
        if (ammoOnly && supplyButtons[0].gameObject.activeSelf)
            BeachUILayout.Region((RectTransform)supplyButtons[0].transform, new Vector2(0.26f, 0.22f), new Vector2(0.74f, 0.57f));
        if (count == 0) supplyDetail.text = "状态良好 · 暂时不需要补给 · 可以继续战斗";
    }
    public void UpdateSupplyHint(BeachSupplyDirector supplies, Transform player, PlayerWaterRefuge refuge, Quaternion facing)
    {
        if (waterRecoveryIcon == null) return;
        waterRecoveryIcon.sprite = refuge != null && refuge.RecoveryUnlocked ? waterUnlockedSprite : waterLockedSprite;
        waterRecoveryIcon.color = refuge != null && refuge.IsHealing ? new Color(0.65f, 1f, 0.85f) : Color.white;
    }
    public void UpdateInteraction(BeachInteractiveProp prop, BeachSupplyDirector supplies, BeachEscortMission escort = null)
    {
        bool repair = escort != null && escort.CanRepair;
        bool nearby = repair || prop != null || (supplies != null && supplies.CanCollect);
        if (interactionBackdrop != null) interactionBackdrop.SetActive(nearby);
        if (collectSupplyButton != null)
        {
            collectSupplyButton.gameObject.SetActive(nearby);
            if (nearby) collectSupplyButton.GetComponentInChildren<TextMeshProUGUI>().text = (repair ? "维修护送船" : prop != null ? prop.ActionTitle : "领取补给")
                + (BeachRuntimeCapabilities.DesktopTesting ? " [E]" : "");
        }
        if (supplyHint != null)
        {
            supplyHint.gameObject.SetActive(nearby);
            supplyHint.text = repair ? escort.RepairHint : prop != null ? prop.Hint : "踏入光束打开确认页 · 点击观看才开始广告";
        }
    }
    public void UpdateRevive(float remaining, string message = null)
    {
        int seconds = Mathf.CeilToInt(remaining);
        if (reviveCountdown != null && seconds != lastReviveSecond)
        { lastReviveSecond = seconds; reviveCountdown.text = seconds + " 秒"; }
        if (reviveDetail != null && message != null) reviveDetail.text = message;
        else if (reviveDetail != null && seconds == 15) reviveDetail.text = "观看广告 · 恢复 50 生命\n保留当前任务进度 · 复活后保护 3 秒";
    }
    public void UpdateBoss(BeachBossController boss)
    {
        if (trackedBoss != boss)
        {
            trackedBoss = boss;
            bossRenderers = boss != null ? boss.GetComponentsInChildren<SkinnedMeshRenderer>() : null;
            lastBossHealth = -1;
        }
        PositionBossHUD();
    }
    public void ShowMissionFailure(string reason)
    {
        resultTitle.text = "护送任务失败"; resultDetail.text = reason + "\n保护船体 · 清除拦截者 · 靠近使用维修包";
    }
    public void UpdateEscort(BeachEscortMission escort) { trackedEscort = escort; PositionEscortHUD(); }
    private void LateUpdate() { PositionBossHUD(); PositionEscortHUD(); }
    private void PositionEscortHUD()
    {
        if (escortHud == null) return;
        var escort = trackedEscort;
        if (gameplayCamera == null) gameplayCamera = Camera.main;
        bool visible = gameplayHud.activeInHierarchy && escort != null && !escort.Failed && gameplayCamera != null;
        escortHud.SetActive(visible);
        if (!visible) return;
        Vector3 screen = gameplayCamera.WorldToScreenPoint(escort.BarPosition);
        if (screen.z <= 0f || screen.x < 0f || screen.x > Screen.width || screen.y < 0f || screen.y > Screen.height)
        { escortHud.SetActive(false); return; }
        var rect = (RectTransform)escortHud.transform;
        var canvas = escortHud.GetComponentInParent<Canvas>();
        Vector2 local;
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)rect.parent, screen, uiCamera, out local)) rect.anchoredPosition = local;
        escortTitle.text = "船体 " + Mathf.CeilToInt(escort.Hull.CurrentHealth) + "/" + Mathf.CeilToInt(escort.Hull.MaxHealth);
        escortFill.fillAmount = escort.Hull.CurrentHealth / escort.Hull.MaxHealth;
        escortFill.color = escortFill.fillAmount < 0.3f ? new Color(1f, 0.35f, 0.2f) : new Color(0.3f, 0.9f, 0.75f);
    }
    private void PositionBossHUD()
    {
        if (bossHud == null) return;
        var boss = trackedBoss;
        if (gameplayCamera == null) gameplayCamera = Camera.main;
        bool visible = gameplayHud.activeInHierarchy && boss != null && boss.Health != null && !boss.Health.IsDead && gameplayCamera != null;
        bossHud.SetActive(visible);
        if (!visible) return;
        Vector3 top = boss.transform.position + Vector3.up * 2.5f;
        bool hasBounds = false;
        Bounds body = new Bounds();
        if (bossRenderers != null) foreach (var renderer in bossRenderers)
        {
            if (renderer == null || !renderer.enabled) continue;
            if (hasBounds) body.Encapsulate(renderer.bounds); else body = renderer.bounds;
            hasBounds = true;
        }
        if (hasBounds) { top = body.center; top.y = body.max.y + 0.4f; }
        Vector3 screen = gameplayCamera.WorldToScreenPoint(top);
        if (screen.z <= 0f || screen.x < 0f || screen.x > Screen.width || screen.y < 0f || screen.y > Screen.height)
        { bossHud.SetActive(false); return; }
        var rect = (RectTransform)bossHud.transform;
        var canvas = bossHud.GetComponentInParent<Canvas>();
        Vector2 local;
        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)rect.parent, screen, uiCamera, out local)) rect.anchoredPosition = local;
        int health = Mathf.CeilToInt(boss.Health.CurrentHealth);
        if (lastBossHealth != health)
        { lastBossHealth = health; bossTitle.text = boss.Title + " " + health + "/" + Mathf.CeilToInt(boss.Health.MaxHealth); }
        bossFill.fillAmount = boss.Health.CurrentHealth / boss.Health.MaxHealth;
    }
}
