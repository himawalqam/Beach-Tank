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
    [SerializeField] private UnityEngine.UI.Button simulateAdButton;
    [SerializeField] private UnityEngine.UI.Button skipSupplyButton;
    [SerializeField] private UnityEngine.UI.Button skipUpgradeButton;
    [SerializeField] private UnityEngine.UI.Button collectSupplyButton;
    [SerializeField] private GameObject bossHud;
    [SerializeField] private TextMeshProUGUI bossTitle;
    [SerializeField] private UnityEngine.UI.Image bossFill;
    private BeachRunController controller;
    public bool AdPlaceholderOpen => adPanel != null && adPanel.activeSelf;
    private static readonly string[] Titles = { "威力强化", "扩容弹匣", "快速换弹", "高速射击", "轻快步伐", "稳定握持" };
    private static readonly string[] Descriptions = { "射击伤害 +15%", "弹匣容量 +6", "换弹时间 -15%", "射击频率 +15%", "移动速度 +12%", "后坐反馈 -20%" };

    private void Start()
    {
        if (editorHint == null) return;
        editorHint.SetActive(BeachRuntimeCapabilities.DesktopTesting);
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
        if (supplyPanel != null) supplyPanel.SetActive(run.Phase == BeachRunPhase.Supply);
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
        int level = (run.Chapter - 1) * BeachRunModel.WaveCount + run.Wave;
        waveLabel.text = "第 " + run.Chapter + " 章 · " + chapter.Title + "\n任务 " + level + " / " + (BeachChapterCatalog.ChapterCount * BeachRunModel.WaveCount);
        encounterLabel.text = (needsShore ? "回到岸边 · " : "") + objectiveStatus + "\n剩余敌人 " + (living + pending) + "  ·  金币 " + run.EarnedCoins;
        if (hasObjectiveMarker && player != null)
        {
            Vector3 delta = objectivePosition - player.position; delta.y = 0f;
            float angle = Vector3.SignedAngle(facing * Vector3.forward, delta, Vector3.up);
            string direction = Mathf.Abs(angle) > 120f ? "身后" : angle > 35f ? "右侧" : angle < -35f ? "左侧" : "前方";
            encounterLabel.text += "\n任务目标：" + direction + " · " + Mathf.CeilToInt(delta.magnitude) + " 米";
        }
        if (!needsShore && nearest != null && player != null)
        {
            Vector3 delta = nearest.position - player.position; delta.y = 0f;
            float angle = Vector3.SignedAngle(facing * Vector3.forward, delta, Vector3.up);
            string direction = Mathf.Abs(angle) > 120f ? "身后" : angle > 35f ? "右侧" : angle < -35f ? "左侧" : "前方";
            encounterLabel.text += "\n最近目标：" + direction + "  " + Mathf.CeilToInt(delta.magnitude) + " 米";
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
    public void ShowSupply(PlayerCombat combat, Health health, PlayerWaterRefuge refuge, string message)
    {
        if (supplyPanel == null) return;
        supplyPanel.SetActive(true);
        supplyDetail.text = message;
        supplyLabels[0].text = "弹药补给\n<size=65%>备弹 +60\n当前备弹 " + combat.ReserveAmmo + "\n观看广告领取</size>";
        supplyLabels[1].text = "清凉急救\n<size=65%>恢复生命 +" + Mathf.CeilToInt(Mathf.Min(30f, health.MaxHealth - health.CurrentHealth)) + "\n当前生命 " + Mathf.CeilToInt(health.CurrentHealth) + " / " + health.MaxHealth + "\n观看广告领取</size>";
        bool unlocked = refuge != null && refuge.RecoveryUnlocked;
        supplyLabels[2].text = "海水疗愈\n<size=65%>水中慢速回血\n仅本局生效\n" + (unlocked ? "本局已获得" : "观看广告解锁") + "</size>";
        int count = 0;
        for (int i = 0; i < supplyButtons.Length; i++)
        {
            bool needed = BeachSupplyRules.CanOffer(i, combat, health, refuge);
            supplyButtons[i].gameObject.SetActive(needed);
            supplyButtons[i].interactable = needed;
            if (needed) count++;
        }
        BeachUILayout.Row(supplyButtons, new Rect(0.07f, 0.22f, 0.86f, 0.45f));
        if (count == 0) supplyDetail.text = "状态良好 · 暂时不需要补给 · 可以继续战斗";
    }
    public void UpdateSupplyHint(BeachSupplyDirector supplies, Transform player, PlayerWaterRefuge refuge, Quaternion facing)
    {
        if (supplyHint == null) return;
        bool nearby = supplies != null && supplies.CanCollect;
        if (collectSupplyButton != null) collectSupplyButton.gameObject.SetActive(nearby);
        string ability = refuge != null && refuge.RecoveryUnlocked ? "海水疗愈已解锁 · 本局有效" : "水下回血未解锁 · 寻找光束补给";
        if (supplies != null && supplies.HasBeacon)
        {
            Vector3 delta = supplies.Position - player.position; delta.y = 0;
            float angle = Vector3.SignedAngle(facing * Vector3.forward, delta, Vector3.up);
            string direction = Mathf.Abs(angle) > 120f ? "身后" : angle > 35f ? "右侧" : angle < -35f ? "左侧" : "前方";
            ability = (nearby ? "补给已就绪 · 点击领取" + (BeachRuntimeCapabilities.DesktopTesting ? " / 按 E" : "") : "光束补给：" + direction + " " + Mathf.CeilToInt(delta.magnitude) + " 米") + "\n" + ability;
        }
        supplyHint.text = ability;
    }
    public void UpdateBoss(BeachBossController boss)
    {
        if (bossHud == null) return;
        bool visible = boss != null && boss.Health != null && !boss.Health.IsDead;
        bossHud.SetActive(visible);
        if (!visible) return;
        bossTitle.text = boss.Title + "  ·  " + Mathf.CeilToInt(boss.Health.CurrentHealth) + " / " + Mathf.CeilToInt(boss.Health.MaxHealth)
            + (boss.Telegraphing ? "\n离开红圈！" : "\n" + boss.Mechanic);
        bossFill.fillAmount = boss.Health.CurrentHealth / boss.Health.MaxHealth;
    }
}
