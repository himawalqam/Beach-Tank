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
    private BeachRunController controller;
    public bool AdPlaceholderOpen => adPanel != null && adPanel.activeSelf;
    private static readonly string[] Titles = { "威力强化", "扩容弹匣", "快速换弹", "高速射击", "轻快步伐", "稳定握持" };
    private static readonly string[] Descriptions = { "射击伤害 +15%", "弹匣容量 +6", "换弹时间 -15%", "射击频率 +15%", "移动速度 +12%", "后坐反馈 -20%" };

    private void Start() { if (editorHint != null) editorHint.SetActive(Application.isEditor); }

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
        if (supplyPanel != null) supplyPanel.SetActive(run.Phase == BeachRunPhase.Supply);
        if (saveStatus != null) saveStatus.text = BeachProgressStore.Status;
        walletLabel.text = "金币 " + progress.Coins;
        menuDetail.text = "武器等级 " + progress.WeaponLevel + " / " + BeachProgress.MaxWeaponLevel
            + "   ·   永久伤害 +" + progress.WeaponLevel * 10 + "%\n三波挑战 · 波间免费强化 · 失败保留已赚金币";
        SetUpgradeButton(menuUpgradeButton, progress);
        SetUpgradeButton(resultUpgradeButton, progress);
        if (run.Phase == BeachRunPhase.Upgrade)
        {
            for (int i = 0; i < upgradeLabels.Length; i++)
            {
                BeachUpgrade choice = choices[i];
                upgradeLabels[i].text = Titles[(int)choice] + "\n<size=65%>" + Descriptions[(int)choice]
                    + "\n本局等级 " + (run.Level(choice) + 1) + " / 2</size>";
            }
        }
        if (run.Phase == BeachRunPhase.Victory || run.Phase == BeachRunPhase.Defeat)
        {
            resultTitle.text = run.Phase == BeachRunPhase.Victory ? "海岛挑战完成！" : "下次再来，海岸等你！";
            resultDetail.text = "完成 " + run.CompletedWaves + " / 3 波\n本局金币 +" + run.EarnedCoins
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
        label.text = progress.WeaponLevel >= BeachProgress.MaxWeaponLevel ? "武器已满级"
            : "升级武器  ·  " + progress.UpgradeCost + " 金币";
        button.interactable = progress.CanUpgrade;
    }

    public void UpdateEncounter(BeachRunModel run, int living, int pending, bool needsShore,
        Transform nearest = null, Transform player = null, Quaternion facing = default(Quaternion))
    {
        waveLabel.text = "海岸挑战  " + run.Wave + " / 3";
        encounterLabel.text = needsShore ? "回到岸边，清理剩余陆地敌人"
            : "剩余敌人 " + (living + pending) + "  ·  本局金币 " + run.EarnedCoins;
        if (!needsShore && nearest != null && player != null)
        {
            Vector3 delta = nearest.position - player.position; delta.y = 0f;
            float angle = Vector3.SignedAngle(facing * Vector3.forward, delta, Vector3.up);
            string direction = Mathf.Abs(angle) > 120f ? "身后" : angle > 35f ? "右侧" : angle < -35f ? "左侧" : "前方";
            encounterLabel.text += "\n最近目标：" + direction + "  " + Mathf.CeilToInt(delta.magnitude) + " 米";
        }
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
        if (adDetail != null) adDetail.text = Application.isEditor
            ? "Editor 测试 · 模拟完整观看才能获得本局能力\n关闭不发奖 · 正式发布需要配置抖音广告位"
            : "仅完整观看可获得本局能力\n若广告暂不可用，请选择免费补给";
        if (simulateAdButton != null) simulateAdButton.gameObject.SetActive(Application.isEditor);
    }
    public void ShowSupply(PlayerCombat combat, Health health, PlayerWaterRefuge refuge, string message)
    {
        if (supplyPanel == null) return;
        supplyPanel.SetActive(true);
        supplyDetail.text = message;
        supplyLabels[0].text = "弹药补给\n<size=65%>备弹 +60\n当前备弹 " + combat.ReserveAmmo + "\n免费领取</size>";
        supplyLabels[1].text = "清凉急救\n<size=65%>生命 +30\n当前生命 " + Mathf.CeilToInt(health.CurrentHealth) + " / " + health.MaxHealth + "\n免费领取</size>";
        bool unlocked = refuge != null && refuge.RecoveryUnlocked;
        supplyLabels[2].text = "海水疗愈\n<size=65%>水中慢速回血\n仅本局生效\n" + (unlocked ? "本局已获得" : "观看广告解锁") + "</size>";
        supplyButtons[0].interactable = combat.ReserveAmmo < WeaponAmmo.ReserveLimit;
        supplyButtons[1].interactable = !health.IsDead && health.CurrentHealth < health.MaxHealth;
        supplyButtons[2].interactable = refuge != null && !unlocked;
    }
    public void UpdateSupplyHint(BeachSupplyDirector supplies, Transform player, PlayerWaterRefuge refuge, Quaternion facing)
    {
        if (supplyHint == null) return;
        string ability = refuge != null && refuge.RecoveryUnlocked ? "海水疗愈已解锁 · 本局有效" : "水下回血未解锁 · 寻找光束补给";
        if (supplies != null && supplies.HasBeacon)
        {
            Vector3 delta = supplies.Position - player.position; delta.y = 0;
            float angle = Vector3.SignedAngle(facing * Vector3.forward, delta, Vector3.up);
            string direction = Mathf.Abs(angle) > 120f ? "身后" : angle > 35f ? "右侧" : angle < -35f ? "左侧" : "前方";
            ability = "光束补给：" + direction + " " + Mathf.CeilToInt(delta.magnitude) + " 米\n" + ability;
        }
        supplyHint.text = ability;
    }
}
