using TMPro;
using UnityEngine;

public sealed class BeachRunUI : MonoBehaviour
{
    private BeachStarRatingUI resultStars;
    private bool ratingPresented;
    [SerializeField]
    private GameObject gameplayHud;
    [SerializeField]
    private GameObject menuPanel;
    [SerializeField]
    private GameObject upgradePanel;
    [SerializeField]
    private GameObject pausePanel;
    [SerializeField]
    private GameObject resultPanel;
    [SerializeField]
    private GameObject adPanel;
    [SerializeField]
    private TextMeshProUGUI walletLabel;
    [SerializeField]
    private TextMeshProUGUI waveLabel;
    [SerializeField]
    private TextMeshProUGUI encounterLabel;
    [SerializeField]
    private TextMeshProUGUI guidanceLabel;
    [SerializeField]
    private TextMeshProUGUI resultTitle;
    [SerializeField]
    private TextMeshProUGUI resultDetail;
    [SerializeField]
    private TextMeshProUGUI menuDetail;
    [SerializeField]
    private UnityEngine.UI.Button startButton;
    [SerializeField]
    private UnityEngine.UI.Button pauseButton;
    [SerializeField]
    private UnityEngine.UI.Button resumeButton;
    [SerializeField]
    private UnityEngine.UI.Button pauseRestartButton;
    [SerializeField]
    private UnityEngine.UI.Button pauseMenuButton;
    [SerializeField]
    private UnityEngine.UI.Button restartButton;
    [SerializeField]
    private UnityEngine.UI.Button resultMenuButton;
    [SerializeField]
    private UnityEngine.UI.Button menuUpgradeButton;
    [SerializeField]
    private UnityEngine.UI.Button resultUpgradeButton;
    [SerializeField]
    private UnityEngine.UI.Button menuAdButton;
    [SerializeField]
    private UnityEngine.UI.Button resultAdButton;
    [SerializeField]
    private UnityEngine.UI.Button closeAdButton;
    [SerializeField]
    private UnityEngine.UI.Button[] upgradeButtons;
    [SerializeField]
    private TextMeshProUGUI[] upgradeLabels;
    [SerializeField]
    private GameObject editorHint;
    [SerializeField]
    private BeachObjectiveGuide objectiveGuide;
    [SerializeField]
    private TextMeshProUGUI checkpointHint;
    [SerializeField]
    private TextMeshProUGUI stageHint;
    [SerializeField]
    private GameObject supplyPanel;
    [SerializeField]
    private UnityEngine.UI.Button[] supplyButtons;
    [SerializeField]
    private UnityEngine.UI.Button supplyAdButton;
    [SerializeField]
    private TextMeshProUGUI[] supplyLabels;
    [SerializeField]
    private TextMeshProUGUI supplyDetail;
    [SerializeField]
    private TextMeshProUGUI supplyHint;
    [SerializeField]
    private TextMeshProUGUI saveStatus;
    [SerializeField]
    private TextMeshProUGUI adDetail;
    [SerializeField]
    private GameObject interactionBackdrop;
    [SerializeField]
    private UnityEngine.UI.Button simulateAdButton;
    [SerializeField]
    private UnityEngine.UI.Button skipSupplyButton;
    [SerializeField]
    private UnityEngine.UI.Button skipUpgradeButton;
    [SerializeField]
    private UnityEngine.UI.Button collectSupplyButton;
    [SerializeField]
    private GameObject installationProgress;
    [SerializeField]
    private UnityEngine.UI.Image installationFill;
    [SerializeField]
    private TextMeshProUGUI installationCaption;
    [SerializeField]
    private TextMeshProUGUI installationPercent;
    private BeachInteractionHold interactionHold;
    private BeachWaitCountdown waitCountdown;
    private int shownInstallationPercent = -1;
    private string shownInstallationCaption;
    [SerializeField]
    private GameObject bossHud;
    [SerializeField]
    private TextMeshProUGUI bossTitle;
    [SerializeField]
    private UnityEngine.UI.Image bossFill;
    [SerializeField]
    private GameObject escortHud;
    [SerializeField]
    private TextMeshProUGUI escortTitle;
    [SerializeField]
    private UnityEngine.UI.Image escortFill;
    private BeachEscortMission trackedEscort;
    [SerializeField]
    private UnityEngine.UI.Image waterRecoveryIcon;
    [SerializeField]
    private Sprite waterLockedSprite;
    [SerializeField]
    private Sprite waterUnlockedSprite;
    [SerializeField]
    private GameObject revivePanel;
    [SerializeField]
    private TextMeshProUGUI reviveCountdown;
    [SerializeField]
    private TextMeshProUGUI reviveDetail;
    [SerializeField]
    private UnityEngine.UI.Button reviveButton;
    [SerializeField]
    private UnityEngine.UI.Button declineReviveButton;
    private BeachBossController trackedBoss;
    private int lastReviveSecond = -1;
    [SerializeField]
    private BeachLayoutEditor controlsEditor;
    [SerializeField]
    private UnityEngine.UI.Button controlsButton;

    public BeachLayoutEditor ControlsEditor => controlsEditor;

    private BeachRunController controller;
    private BeachRewardedAds activeRewardAds;
    private UnityEngine.UI.Button adReviveButton;
    private UnityEngine.UI.Button rerollButton;
    private TextMeshProUGUI buildPanelTitle;
    private UnityEngine.UI.Button ammoRefillButton;
    private BeachCrystalConfirmation crystalConfirmation;
    private BeachCampaignPresentation campaignUI;
    private string missionFailure = "";

    public bool CrystalConfirmationOpen => crystalConfirmation != null && crystalConfirmation.IsOpen;

    private GameObject healthRecoveryPanel;
    private TextMeshProUGUI healthRecoveryDetail;
    private TextMeshProUGUI healthRecoveryTitle;
    private UnityEngine.UI.Button watchHealthRecoveryButton;
    private UnityEngine.UI.Button skipHealthRecoveryButton;
    private Vector2[] cardMin;
    private Vector2[] cardMax;
    private string missionHeading = "";
    private int headingChapter = -1;
    private int headingWave = -1;
    private string objectiveText;
    private string compactObjective;
    private int objectiveLiving = -1;
    private int objectivePending = -1;
    private int objectiveTotal = -1;
    private int objectiveBoss = -1;
    private int missionStep = int.MinValue;
    private float missionCueUntil;
    private bool writtenMissionCue;
    private string writtenPrompt;
    private bool objectiveNeedsShore;
    private string headingHint = "";
    private string guidanceSource;
    private string tutorialSource;
    private float guidanceUntil;
    private string writtenHeading;
    private string writtenHint;
    private int escortCurrent = -1;
    private int escortMaximum = -1;
    private BeachProgress shownProgress;
    private int shownCoins = -1;
    private int shownEarnedCoins = -1;
    private int shownCrystals = -1;

    public bool AdPlaceholderOpen => adPanel != null && adPanel.activeSelf;
    public bool HasTutorialGuidance => !string.IsNullOrEmpty(tutorialSource);

    public bool AmmoOnlySupply { get; private set; }

    private static readonly string[] Titles = { "威力强化", "扩容弹匣", "快速换弹", "高速射击", "轻快步伐", "稳定握持" };
    private static readonly string[] Descriptions = { "射击伤害 +10%", "弹匣容量 +6", "换弹时间 -15%", "射击频率 +15%", "移动速度 +12%", "后坐反馈 -20%" };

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
        if (upgradePanel != null)
        {
            var title = upgradePanel.transform.Find("Card/Title");
            if (title != null) buildPanelTitle = title.GetComponent<TextMeshProUGUI>();
        }
        BeachDamageNumbers.Attach(gameplayHud.transform, owner);
        if (upgradeButtons.Length == 3 && upgradeLabels.Length == 3)
        {
            cardMin = new Vector2[3];
            cardMax = new Vector2[3];
            for (int i = 0; i < 3; i++)
            {
                var rect = (RectTransform)upgradeButtons[i].transform;
                cardMin[i] = rect.anchorMin;
                cardMax[i] = rect.anchorMax;
            }

            var recovery = Instantiate(upgradeButtons[2], upgradeButtons[2].transform.parent);
            recovery.name = "RecoveryCard";
            recovery.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            System.Array.Resize(ref upgradeButtons, 4);
            System.Array.Resize(ref upgradeLabels, 4);
            upgradeButtons[3] = recovery;
            upgradeLabels[3] = recovery.GetComponentInChildren<TextMeshProUGUI>();
            recovery.gameObject.SetActive(false);
        }

        startButton.onClick.AddListener(owner.StartRun);
        pauseButton.onClick.AddListener(owner.Pause);
        if (controlsButton != null)
        {
            controlsButton.onClick.AddListener(owner.OpenControls);
        }

        resumeButton.onClick.AddListener(owner.Resume);
        pauseRestartButton.onClick.AddListener(owner.StartRun);
        pauseMenuButton.onClick.AddListener(owner.ReturnToMenu);
        restartButton.onClick.AddListener(owner.ContinueFromResult);
        resultMenuButton.onClick.AddListener(owner.ReturnToMenu);
        menuUpgradeButton.onClick.AddListener(owner.BuyWeaponUpgrade);
        resultUpgradeButton.onClick.AddListener(owner.BuyWeaponUpgrade);
        menuAdButton.gameObject.SetActive(false);
        resultAdButton.onClick.AddListener(owner.RequestResultBonus);
        closeAdButton.onClick.AddListener(owner.CloseAd);
        if (simulateAdButton != null)
        {
            simulateAdButton.onClick.AddListener(owner.SimulateRewardAd);
        }

        if (skipSupplyButton != null)
        {
            skipSupplyButton.onClick.AddListener(owner.SkipSupply);
        }

        if (skipUpgradeButton != null)
        {
            skipUpgradeButton.onClick.AddListener(owner.SkipUpgrade);
        }

        if (skipUpgradeButton != null)
        {
            rerollButton = Instantiate(skipUpgradeButton, skipUpgradeButton.transform.parent);
            rerollButton.name = "BuildReroll";
            rerollButton.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            rerollButton.onClick.AddListener(owner.RequestBuildReroll);
            var rect = (RectTransform)skipUpgradeButton.transform;
            var clone = (RectTransform)rerollButton.transform;
            float middle = (rect.anchorMin.x + rect.anchorMax.x) * 0.5f;
            BeachUILayout.Region(clone, new Vector2(middle + 0.015f, rect.anchorMin.y), rect.anchorMax);
            BeachUILayout.Region(rect, rect.anchorMin, new Vector2(middle - 0.015f, rect.anchorMax.y));
            rerollButton.GetComponentInChildren<TextMeshProUGUI>().fontSize = 24f;
        }

        if (collectSupplyButton != null)
        {
            collectSupplyButton.onClick.AddListener(CollectInteraction);
        }

        if (reviveButton != null)
        {
            reviveButton.onClick.AddListener(owner.RequestRevive);
        }

        if (reviveButton != null)
        {
            adReviveButton = Instantiate(reviveButton, reviveButton.transform.parent);
            adReviveButton.name = "AdRevive";
            adReviveButton.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            adReviveButton.onClick.AddListener(owner.RequestAdRevive);
            var rect = (RectTransform)reviveButton.transform;
            float middle = (rect.anchorMin.x + rect.anchorMax.x) * 0.5f;
            var adRect = (RectTransform)adReviveButton.transform;
            BeachUILayout.Region(adRect, new Vector2(middle + 0.015f, rect.anchorMin.y), rect.anchorMax);
            BeachUILayout.Region(rect, rect.anchorMin, new Vector2(middle - 0.015f, rect.anchorMax.y));
            BeachUIRewardDecoration.Apply(adReviveButton);
        }

        if (declineReviveButton != null)
        {
            declineReviveButton.onClick.AddListener(owner.DeclineRevive);
        }

        BindHealthRecovery(owner);
        crystalConfirmation = new BeachCrystalConfirmation(revivePanel, reviveDetail, reviveButton, declineReviveButton);
        if (collectSupplyButton != null)
        {
            ammoRefillButton = Instantiate(collectSupplyButton, collectSupplyButton.transform.parent);
            ammoRefillButton.name = "RefillAmmo";
            var inheritedHold = ammoRefillButton.GetComponent<BeachInteractionHold>();
            if (inheritedHold != null)
            {
                inheritedHold.enabled = false;
            }

            ammoRefillButton.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            ammoRefillButton.onClick.AddListener(owner.ReopenAmmoRefill);
            var rect = (RectTransform)ammoRefillButton.transform;
            rect.localScale = Vector3.one;
            ammoRefillButton.GetComponent<BeachButtonMotion>().SetBaseScale(Vector3.one);
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(322f, 70f);
            rect.sizeDelta = new Vector2(108f, 96f);
            var frame = collectSupplyButton.transform.parent.Find("AbilityEnergy/DashEnergy/Refill").GetComponent<UnityEngine.UI.Image>();
            ammoRefillButton.image.sprite = frame.sprite;
            ammoRefillButton.image.type = UnityEngine.UI.Image.Type.Sliced;
            ammoRefillButton.image.pixelsPerUnitMultiplier = 2f;
            var inheritedIcon = ammoRefillButton.transform.Find("IdentityIcon");
            if (inheritedIcon != null)
            {
                inheritedIcon.gameObject.SetActive(false);
            }

            UnityEngine.UI.Image sourceIcon = null;
            foreach (var image in collectSupplyButton.transform.parent.Find("Reload").GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                if (image.name == "ActionIcon")
                {
                    sourceIcon = image;
                    break;
                }
            }

            var icon = Instantiate(sourceIcon, ammoRefillButton.transform);
            icon.name = "ActionIcon";
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            BeachUILayout.Region((RectTransform)icon.transform, new Vector2(0.30f, 0.52f), new Vector2(0.70f, 0.86f));
            var label = ammoRefillButton.GetComponentInChildren<TextMeshProUGUI>();
            label.text = "补充弹药\n<size=80%>" + BeachEconomy.AmmoCost + " 金币</size>";
            label.enableAutoSizing = true;
            label.fontSize = label.fontSizeMax = 16f;
            label.fontSizeMin = 14f;
            label.color = new Color(1f, 0.96f, 0.87f);
            label.margin = Vector4.zero;
            label.enableWordWrapping = false;
            BeachUILayout.Region(label.rectTransform, new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.49f));
            ammoRefillButton.gameObject.SetActive(false);
            GetComponent<BeachHUDLayout>().Refresh();
        }

        if (collectSupplyButton != null)
        {
            interactionHold = collectSupplyButton.GetComponent<BeachInteractionHold>();
            if (interactionHold != null)
            {
                interactionHold.Bind(owner);
            }
        }

        ConfigureMissionText();

        if (supplyButtons != null)
        {
            for (int i = 0; i < supplyButtons.Length; i++)
            {
                int index = i;
                supplyButtons[i].onClick.AddListener(() => owner.ChooseSupply(index));
            }
        }

        if (supplyAdButton != null)
        {
            supplyAdButton.onClick.AddListener(owner.RequestAmmoReward);
        }

        for (int i = 0; i < upgradeButtons.Length; i++)
        {
            int index = i;
            upgradeButtons[i].onClick.AddListener(() => owner.ChooseUpgrade(index));
        }

        var skin = GetComponent<BeachBreezeSkin>();
        if (skin != null)
        {
            skin.ApplyRuntimeButtons();
        }
    }

    public void Show(BeachRunModel run, BeachProgress progress, BeachUpgrade[] legacy)
    {
        var cards = new BeachBuild[legacy.Length];
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i] = (BeachBuild)(int)legacy[i];
        }

        Show(run, progress, cards);
    }

    private void ConfigureMissionText()
    {
        foreach (var label in new[] { waveLabel, encounterLabel })
        {
            label.enableAutoSizing = true;
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = Mathf.Min(label.fontSizeMin, 18f);
            label.enableWordWrapping = true;
            label.overflowMode = TextOverflowModes.Ellipsis;
        }

        encounterLabel.fontSize = encounterLabel.fontSizeMax = 36f;
        encounterLabel.fontSizeMin = 30f;
        encounterLabel.lineSpacing = 3f;
    }

    public void Show(BeachRunModel run, BeachProgress progress, BeachBuild[] choices)
    {
        bool contracts = controller != null && controller.ChoosingStageContract;
        string buildPrompt = null;
        if (run.Phase == BeachRunPhase.Upgrade)
        {
            if (contracts) buildPrompt = "额外击败一队敌人，换取本章补给";
            else if (run.OpeningBuild) buildPrompt = "免费选择一张起始构筑，效果持续本章";
            else buildPrompt = "免费选择一项，进入下一阶段";
        }
        if (run.Phase != BeachRunPhase.Victory) ratingPresented = false;
        if (campaignUI == null) campaignUI = GetComponent<BeachCampaignPresentation>();
        if (campaignUI != null)
        {
            campaignUI.ShowRun(run, controller != null ? controller.CampaignCleared : BeachCampaignCatalog.HighestCleared(null, progress), upgradePrompt: buildPrompt);
            var mission = controller != null ? controller.InteractionMission : null;
            if (run.Phase == BeachRunPhase.Paused && mission != null)
            {
                campaignUI.ShowPauseObjective(run, mission.Prompt, mission.ObjectiveHelp, guidanceSource);
            }
        }

        if (run.Phase == BeachRunPhase.Combat || run.Phase == BeachRunPhase.Menu)
        {
            missionFailure = "";
        }

        if (run.Phase != BeachRunPhase.Paused && controlsEditor != null && controlsEditor.IsOpen)
        {
            controlsEditor.Close();
        }

        if (run.Phase != BeachRunPhase.Combat && interactionHold != null)
        {
            interactionHold.Cancel();
        }

        BeachUITransition.Set(gameplayHud, run.Phase == BeachRunPhase.Combat);
        if (run.Phase != BeachRunPhase.Combat && objectiveGuide != null)
        {
            objectiveGuide.Track(false, Vector3.zero, null);
        }
        BeachUITransition.Set(menuPanel, run.Phase == BeachRunPhase.Menu);
        BeachUITransition.Set(upgradePanel, run.Phase == BeachRunPhase.Upgrade);
        BeachUITransition.Set(pausePanel, run.Phase == BeachRunPhase.Paused);
        BeachUITransition.Set(resultPanel, run.Phase == BeachRunPhase.Victory || run.Phase == BeachRunPhase.Defeat);
        BeachUITransition.Set(adPanel, false);
        BeachUITransition.Set(bossHud, false);
        BeachUITransition.Set(escortHud, false);
        BeachUITransition.Set(supplyPanel, run.Phase == BeachRunPhase.Supply);
        BeachUITransition.Set(revivePanel, run.Phase == BeachRunPhase.Revive);
        BeachUITransition.Set(healthRecoveryPanel, false);
        if (saveStatus != null)
        {
            saveStatus.text = BeachProgressStore.Status + (string.IsNullOrEmpty(BeachProfileStore.Status) ? "" : "\n" + BeachProfileStore.Status);
        }

        shownProgress = progress;
        UpdateWallet(run);
        int shownWeapon = controller != null ? controller.EquippedWeapon : BeachEconomy.SelectedWeapon(progress);
        menuDetail.text = BeachWeaponCatalog.Title(shownWeapon) + " · 熟练度 " + progress.Mastery(shownWeapon) + "/3" + "\n金币强化装备 · 海晶解锁收藏 · 构筑仅本局生效";
        SetUpgradeButton(menuUpgradeButton, progress);
        SetUpgradeButton(resultUpgradeButton, progress);
        resultUpgradeButton.gameObject.SetActive(!run.IsTacticalPrototype);
        if (run.Phase == BeachRunPhase.Upgrade)
        {
            bool recoveryAvailable = !contracts && !run.OpeningBuild && controller != null && controller.OffersRecovery;
            if (buildPanelTitle != null)
                buildPanelTitle.text = contracts ? "下一阶段战术" : run.OpeningBuild ? "起始构筑" : "本局构筑";
            if (stageHint != null) stageHint.text = buildPrompt;

            for (int i = 0; i < upgradeLabels.Length; i++)
            {
                bool recovery = i == choices.Length;
                if (recovery && !recoveryAvailable)
                {
                    upgradeButtons[i].gameObject.SetActive(false);
                    continue;
                }

                if (contracts)
                {
                    var contract = (BeachStageContract)i;
                    bool available = controller.CanChooseStageContract(contract);
                    upgradeButtons[i].gameObject.SetActive(available);
                    if (!available) continue;
                    BeachUIVariant.Build(upgradeButtons[i], i == 0 ? BeachBuild.Recovery : i == 1 ? BeachBuild.ShoreHunter : BeachBuild.PowderRounds);
                    upgradeLabels[i].text = "<b>" + BeachStageContracts.Title(contract) + "</b>\n<size=80%>" + BeachStageContracts.Description(contract) + "</size>";
                    upgradeButtons[i].interactable = true;
                    continue;
                }

                upgradeButtons[i].gameObject.SetActive(true);
                BeachBuild choice = recovery ? BeachBuild.Recovery : choices[i];
                BeachUIVariant.Build(upgradeButtons[i], choice);
                string label = recovery ? "立即恢复" : controller != null && controller.Build.IsSynergy(choice) ? "可与已选构筑联动" : "本章有效";
                upgradeLabels[i].text = "<b>" + BeachBuildState.Title(choice) + "</b>\n<size=80%>" + BeachBuildState.Description(choice) + "\n" + label + "</size>";
                upgradeButtons[i].interactable = true;
            }

            int visible = contracts && !controller.CanChooseStageContract(BeachStageContract.BreakArmor) ? 2 : recoveryAvailable ? 4 : 3;
            LayoutBuildCards(visible);
            if (skipUpgradeButton != null) skipUpgradeButton.gameObject.SetActive(!contracts);
            if (rerollButton != null)
            {
                rerollButton.gameObject.SetActive(!run.IsTacticalPrototype && !contracts);
                bool used = controller != null && controller.Rewards != null && controller.Rewards.RerollUsed;
                rerollButton.GetComponentInChildren<TextMeshProUGUI>().text = used ? "本章重抽已用" : "免费重抽\n<size=75%>本章 1 次</size>";
                rerollButton.interactable = controller != null && controller.CanRerollBuild;
            }
        }

        if (checkpointHint != null)
        {
            checkpointHint.text = "本章阶段 " + run.Wave + "/3 · 退出后从本章开始\n整章完成后评星 · 仅发放星级提升差额";
        }

        if (checkpointHint != null && run.IsTacticalPrototype)
        {
            checkpointHint.text = "战术试玩 · 返回营地后重新开始";
        }

        if (run.Phase == BeachRunPhase.Victory || run.Phase == BeachRunPhase.Defeat)
        {
            LayoutResultActions();
            bool victory = run.Phase == BeachRunPhase.Victory;
            bool final = run.Chapter == BeachChapterCatalog.ChapterCount;
            resultTitle.text = victory ? "行动完成" : "任务失败";
            restartButton.GetComponentInChildren<TextMeshProUGUI>().text = victory ? (final ? "返回营地" : "下一章 · " + (run.Chapter + 1)) : "重新挑战本章";
            resultDetail.text = victory ? ChapterResultText(run, progress, false)
                : "第 " + run.Chapter + " 章 · 完成 " + run.CompletedWaves + " / " + BeachRunModel.WaveCount
                    + " 阶段\n未通关 · 本章金币 +0\n金币余额 " + progress.Coins;

            if (victory && controller != null && controller.VictorySavePending)
            {
                resultDetail.text = ChapterResultText(run, progress, true, controller.Rewards != null && controller.Rewards.VictorySettled);
            }

            if (!victory && !string.IsNullOrEmpty(missionFailure))
            {
                resultDetail.text = missionFailure + "\n" + resultDetail.text;
            }

            resultAdButton.gameObject.SetActive(victory && controller != null && controller.Rewards != null && controller.Rewards.ResultBonus > 0);
            resultAdButton.GetComponentInChildren<TextMeshProUGUI>().text = controller != null && controller.Rewards != null && controller.Rewards.ResultUsed ? "额外金币已领取" : "额外金币 +50%\n<size=75%>视频 · +" + run.EarnedCoins / 2 + " 金币</size>";
            resultAdButton.interactable = controller != null && !controller.VictorySavePending && controller.Rewards != null && controller.Rewards.CanOffer(BeachRewardPlacement.ResultBonus, BeachRewardService.UtcDay);
            if (run.IsTacticalPrototype)
            {
                resultTitle.text = victory ? "港口夺药完成！" : "港口行动失败";
                restartButton.GetComponentInChildren<TextMeshProUGUI>().text = "再试一种解法";
                resultDetail.text = victory && controller != null ? controller.TacticalPrototypeResult : "利用掩体与冲刺接近药箱\n指挥站和起重机均可跳过";
                resultAdButton.gameObject.SetActive(false);
            }

            ShowRating(run, victory && !run.IsTacticalPrototype && !run.IsShopTrial);
        }
        // Remove stale selection so holding Enter cannot activate a hidden menu button.
        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }
    }

    private void SetUpgradeButton(UnityEngine.UI.Button button, BeachProgress progress)
    {
        var label = button.GetComponentInChildren<TextMeshProUGUI>();
        int selected = controller != null ? controller.EquippedWeapon : BeachEconomy.SelectedWeapon(progress);
        int cost = BeachEconomy.MasteryCost(progress.Mastery(selected));
        label.text = !progress.OwnsWeapon(selected) ? "测试武器 · 解锁后可强化" : progress.Mastery(selected) >= BeachProgress.MaxMastery ? "本枪熟练度已满级" : "本枪熟练度 +1 · " + cost + " 金币";
        if (button == resultUpgradeButton)
        {
            label.text = !progress.OwnsWeapon(selected) ? "解锁后可强化" : progress.Mastery(selected) >= BeachProgress.MaxMastery ? "熟练度已满" : "武器强化 · " + cost + " 金币";
        }

        button.interactable = progress.OwnsWeapon(selected) && progress.Mastery(selected) < BeachProgress.MaxMastery && progress.Coins >= cost;
    }

    public static string ChapterResultText(BeachRunModel run, BeachProgress progress, bool pending, bool rewardSaved = false)
    {
        string verdict = run.ResultStars >= 3 ? "完美行动，海岸因你安宁！" : run.ResultStars == 2 ? "表现出色，岸线更加稳固！" : "顺利返航，再接再厉！";
        string award = "本次金币 +" + run.EarnedCoins + (run.EarnedCoins == 0 ? " · 本次未提升星级" : " · 已入账");
        if (pending)
        {
            award = rewardSaved ? "金币 +" + run.EarnedCoins + " 已入账 · 记录待保存" : "奖励待保存 · 点击继续重试";
        }

        return "<b>" + verdict + "</b>\n<size=76%>" + award + "</size>";
    }

    private void ShowRating(BeachRunModel run, bool visible)
    {
        BeachResultPresentation.Apply(resultTitle, resultDetail, restartButton, resultAdButton, resultMenuButton, resultUpgradeButton, visible);
        if (resultStars == null && visible)
        {
            resultStars = BeachStarRatingUI.Create(resultDetail.transform.parent, "ChapterStars");
        }

        if (resultStars == null) return;
        resultStars.gameObject.SetActive(visible);
        if (!visible) return;
        resultTitle.text = "第 " + run.Chapter + " 章 · 行动完成";
        BeachUILayout.Region((RectTransform)resultStars.transform, new Vector2(0.32f, 0.5f), new Vector2(0.68f, 0.7f));
        if (!ratingPresented) resultStars.Present(run.ResultStars, true, BeachAudio.FindInScene(this), true);
        ratingPresented = true;
    }

    private void UpdateWallet(BeachRunModel run)
    {
        if (shownProgress == null || walletLabel == null) return;
        bool pending = run.Phase == BeachRunPhase.Combat || run.Phase == BeachRunPhase.Upgrade || run.Phase == BeachRunPhase.Paused || run.Phase == BeachRunPhase.Supply;
        int earned = pending && !run.IsTacticalPrototype ? run.EarnedCoins : 0;
        int coins = shownProgress.Coins + earned;
        if (shownCoins == coins && shownEarnedCoins == earned && shownCrystals == shownProgress.Crystals) return;
        shownCoins = coins;
        shownEarnedCoins = earned;
        shownCrystals = shownProgress.Crystals;
        walletLabel.enableAutoSizing = true;
        walletLabel.text = "金币 " + coins + " · 海晶 " + shownCrystals + (earned > 0 ? "\n<size=75%>本局 +" + earned + "</size>" : "");
    }

    public void ShowPracticeHint(int training)
    {
        waveLabel.text = "工坊试用 · 暂停可返回营地";
        if (encounterLabel != null)
        {
            encounterLabel.text = "免费试射 / 跳台 / 借墙折射 · " + ((training & 1) != 0 ? "折浪完成 " : "") + ((training & 2) != 0 ? "跃浪完成" : "空中命中3次");
        }
    }

    public void UpdateEncounter(
        BeachRunModel run,
        string objectiveStatus,
        Vector3 objectivePosition,
        bool hasObjectiveMarker,
        int living,
        int pending,
        bool needsShore,
        Transform nearest = null,
        Transform player = null,
        Quaternion facing = default(Quaternion)
    )
    {
        UpdateWallet(run);
        if (campaignUI != null)
        {
            campaignUI.BeginStage(run);
        }

        bool stageChanged = headingChapter != run.Chapter || headingWave != run.Wave;
        if (stageChanged)
        {
            headingChapter = run.Chapter;
            headingWave = run.Wave;
            tutorialSource = null;
            guidanceSource = null;
            headingHint = "";
            string title = BeachChapterCatalog.Get(run.Chapter).StageTitle(run.Wave);
            missionHeading = run.Wave + "/3  " + title;
            if (run.IsTacticalPrototype)
            {
                missionHeading = "战术试玩 · 港口夺药";
            }

            RefreshHeading();
        }

        BeachChapterMission mission = controller != null ? controller.InteractionMission : null;
        BeachMissionPrompt prompt = mission != null ? mission.Prompt : controller != null ? controller.FieldRestPrompt : default;
        bool hasPrompt = !string.IsNullOrEmpty(prompt.Action);
        if (stageChanged || hasPrompt && missionStep != prompt.Step)
        {
            missionStep = prompt.Step;
            missionCueUntil = Time.unscaledTime + 3.5f;
            RefreshHeading();
        }

        int total = run.LandCount + run.WaterCount;
        if (objectiveText != objectiveStatus || objectiveLiving != living || objectivePending != pending || objectiveTotal != total || objectiveBoss != run.BossTier || objectiveNeedsShore != needsShore)
        {
            objectiveText = objectiveStatus;
            objectiveLiving = living;
            objectivePending = pending;
            objectiveTotal = total;
            objectiveBoss = run.BossTier;
            objectiveNeedsShore = needsShore;
            string compact = objectiveStatus.Replace("站进蓝色大圈守住信标", "蓝圈守点").Replace(" · 靠近光圈完成占领", "").Replace(" · 跟随蓝色岸线标记", "").Replace("走近蓝光补给箱 · 回收", "走近蓝箱 · 回收").Replace("射击蓝光设施 · 摧毁", "射击蓝设施 · 摧毁").Replace("蓝圈内守住 ", "蓝圈守").Replace("先清除圈内敌人", "圈内先清敌").Replace(" · 蓝圈守", " 蓝圈守").Replace(" · 圈内先清敌", " 圈内先清敌").Replace("走近蓝箱搬运物资", "走近搬运").Replace("走近蓝箱回收补给", "走近回收").Replace("射击摧毁敌方设施", "射击摧毁设施").Replace("前往蓝圈撤离点", "穿过蓝圈").Replace("跟随蓝色岸线 · ", "").Replace("继续护航 · 前往蓝色标记", "沿蓝色岸线跟船").Replace("重创减速 · 请维修", "靠近维修船只").Replace("在区域内生存", "区域生存").Replace("目标完成 · 选择强化后进入下一阶段", "目标完成 · 下一步选择强化").Replace(" · 限时 ", " · 限时").Replace(" 秒", "秒").Replace(" / ", "/");
            compact = compact.Replace("一份充能 · 靠近炮击或增援接口互动 · 射毁本地设备只停本区", "一份充能 · 靠近主网接口互动");
            if (run.BossTier > 0)
            {
                compact = "击败区域 Boss";
            }
            else if (objectiveStatus == "清除本阶段全部敌人")
            {
                compact = "击败敌人 " + Mathf.Clamp(total - living - pending, 0, total) + " / " + total;
            }

            compactObjective = "当前目标 · " + (needsShore ? "回岸 · " : "") + compact;
        }

        if (objectiveGuide != null)
        {
            objectiveGuide.Track(run.Phase == BeachRunPhase.Combat && hasObjectiveMarker, objectivePosition, player, hasPrompt ? prompt.Target : "任务目标");
        }

        string direction = "";
        int distance = -1;
        bool showDirection = player != null && (hasObjectiveMarker || !needsShore && nearest != null);
        if (showDirection)
        {
            Vector3 delta = (hasObjectiveMarker ? objectivePosition : nearest.position) - player.position;
            delta.y = 0f;
            float angle = Vector3.SignedAngle(facing * Vector3.forward, delta, Vector3.up);
            direction = Mathf.Abs(angle) > 120f ? "身后" : angle > 35f ? "右侧" : angle < -35f ? "左侧" : "前方";
            distance = Mathf.CeilToInt(delta.magnitude);
        }

        string action = hasPrompt ? CompactMissionAction(prompt.Action) : compactObjective;
        string progress = hasPrompt ? CompactMissionProgress(prompt.Progress) : "";
        if (hasPrompt && string.IsNullOrEmpty(progress))
        {
            progress = "剩余敌人 " + (living + pending) + (pending > 0 ? " · 待登陆 " + pending : "");
        }

        if (needsShore)
        {
            action = "先回到岸上迎敌";
        }

        string promptText = hasPrompt ? "<b>" + action + "</b>\n<size=72%><color=#C9D8CD>" + progress
            + (showDirection && !hasObjectiveMarker ? " · " + direction + " " + distance + "m" : "")
            + "</color></size>" : compactObjective + (showDirection ? " · " + direction + distance + "m" : "");
        if (writtenPrompt != promptText)
        {
            writtenPrompt = promptText;
            encounterLabel.text = promptText;
        }
    }

    private static string CompactMissionProgress(string progress)
    {
        return (progress ?? "").Replace("已完成 ", "").Replace("守圈剩 ", "守点 ")
            .Replace("守住剩 ", "保护 ").Replace("坚持剩 ", "坚持 ").Replace("已供电 ", "供电 ")
            .Replace("已断开 ", "断开 ").Replace("已摧毁 ", "摧毁 ").Replace(" · 限时 ", " · 限时")
            .Replace("左：", "左").Replace("右：", "右").Replace(" · 右", " / 右");
    }

    private static string CompactMissionAction(string action)
    {
        switch (action)
        {
            case "进入蓝圈后继续":
                return "进入蓝圈继续";
            case "回到目标区域后继续":
                return "返回目标区继续";
            case "回到岸上撤离区后继续":
                return "回到岸上撤离区";
            case "等待护航员跟上 · 靠近船只后继续":
                return "靠近船只继续护航";
            case "作业暂停 · 清除船边拦截者":
                return "清除船边拦截者";
            case "进度回退 · 靠近目标并按住互动":
                return "按住互动恢复进度";
            case "走近电池并点击互动拾取":
                return "点击互动拾取电池";
            case "靠近供电站并按住安装":
                return "按住互动安装电池";
            case "靠近货舱并点击互动取情报":
                return "点击互动取出情报";
            case "靠近信号器并点击互动启动":
                return "点击互动启动信号器";
            case "靠近支援点并点击互动选择":
                return "点击互动选择支援";
            case "射击或引导光束击毁节点":
                return "摧毁标记的能量节点";
            case "靠近控制装置并按住抢修":
                return "按住互动抢修装置";
            case "靠近装置并点击互动启动":
                return "点击互动启动装置";
            case "赶往侧翼并点击互动开路":
                return "点击互动打开通路";
            case "留在蓝色撤离区内等待启动":
                return "留在撤离区等待启动";
            case "靠近主网接口并点击互动":
                return "点击互动切断主网";
            case "靠近物资并点击互动取回":
                return "点击互动取回物资";
            case "靠近节点 A 并按住联动":
                return "按住互动联动 A";
            case "靠近节点 B 并按住联动":
                return "按住互动联动 B";
            case "出口已开 · 走到蓝色路标":
                return "出口已开，撤离";
            default:
                return action;
        }
    }

    public void UpdateEncounter(
        BeachRunModel run,
        int living,
        int pending,
        bool needsShore,
        Transform nearest = null,
        Transform player = null,
        Quaternion facing = default(Quaternion)
    )
    {
        UpdateEncounter(run, "清除本阶段全部敌人", Vector3.zero, false, living, pending, needsShore, nearest, player, facing);
    }

    private void LayoutResultActions()
    {
        BeachUILayout.Region((RectTransform)restartButton.transform, new Vector2(0.08f, 0.20f), new Vector2(0.47f, 0.32f));
        BeachUILayout.Region((RectTransform)resultAdButton.transform, new Vector2(0.53f, 0.20f), new Vector2(0.92f, 0.32f));
        BeachUILayout.Region((RectTransform)resultMenuButton.transform, new Vector2(0.08f, 0.04f), new Vector2(0.47f, 0.16f));
        BeachUILayout.Region((RectTransform)resultUpgradeButton.transform, new Vector2(0.53f, 0.04f), new Vector2(0.92f, 0.16f));
    }

    private void LayoutBuildCards(int count)
    {
        if (cardMin == null) return;
        if (count == 3)
        {
            for (int i = 0; i < 3; i++)
            {
                BeachUILayout.Region((RectTransform)upgradeButtons[i].transform, cardMin[i], cardMax[i]);
            }

            return;
        }

        float left = cardMin[0].x;
        float right = cardMax[2].x;
        float gap = 0.015f;
        float width = (right - left - gap * (count - 1)) / count;
        for (int i = 0; i < count; i++)
        {
            BeachUILayout.Region(
                (RectTransform)upgradeButtons[i].transform,
                new Vector2(left + i * (width + gap), cardMin[0].y),
                new Vector2(left + i * (width + gap) + width, cardMax[0].y)
            );
        }
    }

    private void BindHealthRecovery(BeachRunController owner)
    {
        if (revivePanel == null || adReviveButton == null || declineReviveButton == null) return;
        healthRecoveryPanel = Instantiate(revivePanel, revivePanel.transform.parent);
        healthRecoveryPanel.name = "HealthRecoveryPanel";
        healthRecoveryPanel.SetActive(false);
        var heading = healthRecoveryPanel.transform.Find("Card/Title");
        if (heading != null)
        {
            heading.GetComponent<TextMeshProUGUI>().text = "生命恢复";
        }

        healthRecoveryTitle = CloneReference(healthRecoveryPanel, reviveCountdown);
        healthRecoveryDetail = CloneReference(healthRecoveryPanel, reviveDetail);
        watchHealthRecoveryButton = CloneReference(healthRecoveryPanel, adReviveButton);
        skipHealthRecoveryButton = CloneReference(healthRecoveryPanel, declineReviveButton);
        foreach (var button in healthRecoveryPanel.GetComponentsInChildren<UnityEngine.UI.Button>(true))
        {
            button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            button.gameObject.SetActive(button == watchHealthRecoveryButton || button == skipHealthRecoveryButton);
        }

        watchHealthRecoveryButton.name = "WatchHealthRecovery";
        skipHealthRecoveryButton.name = "SkipHealthRecovery";
        watchHealthRecoveryButton.onClick.AddListener(owner.RequestHealthRecovery);
        skipHealthRecoveryButton.onClick.AddListener(owner.DismissHealthRecovery);
        BeachUILayout.Region((RectTransform)watchHealthRecoveryButton.transform, new Vector2(0.08f, 0.08f), new Vector2(0.48f, 0.27f));
        BeachUILayout.Region((RectTransform)skipHealthRecoveryButton.transform, new Vector2(0.52f, 0.08f), new Vector2(0.92f, 0.27f));
        watchHealthRecoveryButton.GetComponentInChildren<TextMeshProUGUI>().text = "观看广告\n<size=75%>恢复至满血</size>";
        skipHealthRecoveryButton.GetComponentInChildren<TextMeshProUGUI>().text = "暂不恢复";
    }

    private static T CloneReference<T>(GameObject clone, T original) where T : Component
    {
        if (original == null) return null;
        foreach (var component in clone.GetComponentsInChildren<T>(true))
        {
            if (component.name == original.name) return component;
        }

        return null;
    }

    public void ShowHealthRecovery(bool canWatch, string message = null)
    {
        if (healthRecoveryPanel == null) return;
        BeachUITransition.Set(pausePanel, false);
        healthRecoveryPanel.transform.SetAsLastSibling();
        BeachUITransition.Set(healthRecoveryPanel, true);
        if (healthRecoveryTitle != null)
        {
            healthRecoveryTitle.text = "生命危急";
        }

        if (healthRecoveryDetail != null)
        {
            healthRecoveryDetail.text = "生命低于 20 · 每阶段提示一次\n完整观看广告后恢复至满血\n" + (string.IsNullOrEmpty(message) ? canWatch ? "可关闭继续战斗" : "视频暂不可用 · 可关闭继续战斗" : message);
        }

        watchHealthRecoveryButton.interactable = canWatch;
    }

    private void Update()
    {
        if (writtenMissionCue && Time.unscaledTime >= missionCueUntil)
        {
            RefreshHeading();
        }

        if (!string.IsNullOrEmpty(headingHint) && Time.unscaledTime >= guidanceUntil)
        {
            headingHint = "";
            RefreshHeading();
        }

        if (!AdPlaceholderOpen || activeRewardAds == null || !activeRewardAds.Pending || BeachRuntimeCapabilities.DesktopTesting || activeRewardAds.NeedsConsent)
        {
            return;
        }

        if (adDetail != null && adDetail.text != activeRewardAds.StatusMessage)
        {
            adDetail.text = activeRewardAds.StatusMessage;
        }

        if (simulateAdButton != null && simulateAdButton.gameObject.activeSelf)
        {
            simulateAdButton.gameObject.SetActive(false);
        }
    }

    public void ResetStageGuidance()
    {
        headingChapter = headingWave = -1;
        missionStep = int.MinValue;
        missionCueUntil = 0f;
        writtenPrompt = null;
        tutorialSource = null;
        guidanceSource = null;
        headingHint = "";
        RefreshHeading();
    }

    public void UpdateGuidance(string tutorial, string arrival, bool persistent = false)
    {
        if (tutorialSource == tutorial && guidanceSource == arrival) return;
        tutorialSource = tutorial;
        guidanceSource = arrival;
        guidanceUntil = persistent || !string.IsNullOrEmpty(tutorial) ? float.PositiveInfinity : Time.unscaledTime + 6f;
        // Guidance must never erase the mission or its progress.
        headingHint = !string.IsNullOrEmpty(tutorial) ? tutorial.Contains("摇杆") ? "移动摇杆" : tutorial.Contains("视角") ? "转动镜头" : tutorial.Contains("光圈") ? "移动躲避" : "点击开火" : CompactGuidance(arrival);
        RefreshHeading();
    }

    private static string CompactGuidance(string hint)
    {
        if (string.IsNullOrEmpty(hint)) return "";
        return hint.Replace("射毁本地设备只解除本区威胁 · 主网需使用唯一充能", "射击设施只影响本区 · 关闭主网需消耗充能")
            .Replace("炮击主网已关闭 · 普通守军与精英仍会补充", "炮击已停止 · 守军与精英仍会增援")
            .Replace("增援主网已干扰 · 普通守军继续，炮击仍在", "精英增援受限 · 守军与炮击仍在");
    }

    private void RefreshHeading()
    {
        bool cue = Time.unscaledTime < missionCueUntil;
        if (writtenHeading == missionHeading && writtenHint == headingHint && writtenMissionCue == cue) return;
        writtenHeading = missionHeading;
        writtenHint = headingHint;
        writtenMissionCue = cue;
        waveLabel.text = headingWave > 0 ? headingWave + "/3" : "";
        if (guidanceLabel != null)
        {
            guidanceLabel.text = headingHint;
        }
    }

    public void ShowAdPlaceholder()
    {
        BeachAdErrorText.Restore(adDetail);
        if (adDetail != null)
        {
            adDetail.text = "广告暂未开放，请稍后再来\n可以继续自由游玩";
        }

        if (simulateAdButton != null)
        {
            simulateAdButton.gameObject.SetActive(false);
        }

        BeachUITransition.Set(adPanel, true);
        if (UnityEngine.EventSystems.EventSystem.current != null)
        {
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        }
    }

    public void HideAdPlaceholder()
    {
        activeRewardAds = null;
        BeachUITransition.Set(adPanel, false);
    }

    public void SetReviveOffer(bool first, bool configured, int crystals = int.MaxValue)
    {
        bool affordable = crystals >= BeachEconomy.ReviveCrystalCost;
        if (reviveDetail != null)
        {
            reviveDetail.text = "2 海晶或观看视频 · 分别限本章一次\n恢复 50% 生命 · 保留本次战斗进度 · 保护 3 秒\n当前 " + crystals + " 海晶\n任务失败时，本局获得的金币不予结算";
        }

        if (reviveButton != null)
        {
            reviveButton.interactable = first && affordable;
            reviveButton.GetComponentInChildren<TextMeshProUGUI>().text = first ? "2 海晶复活\n<size=75%>恢复 50% 生命</size>" : "海晶救援已使用";
        }

        if (adReviveButton != null)
        {
            adReviveButton.interactable = configured;
            adReviveButton.GetComponentInChildren<TextMeshProUGUI>().text = configured ? "视频复活\n<size=75%>50% 生命 · 1 次</size>" : "视频救援不可用";
            adReviveButton.gameObject.SetActive(controller == null || !controller.Run.IsTacticalPrototype);
        }

        if (controller != null && controller.Run.IsTacticalPrototype)
        {
            if (reviveDetail != null)
            {
                reviveDetail.text = "试玩可免费复活一次 · 恢复 50% 生命\n保留任务进度 · 保护 3 秒";
            }

            if (reviveButton != null)
            {
                reviveButton.GetComponentInChildren<TextMeshProUGUI>().text = first ? "试玩免费复活" : "试玩救援已使用";
            }
        }
    }

    public void ShowRewardAd(BeachRewardedAds ads = null, string reward = "完整观看可领取奖励")
    {
        BeachAdErrorText.Restore(adDetail);
        activeRewardAds = ads;
        if (adPanel != null)
        {
            adPanel.transform.SetAsLastSibling();
        }

        BeachUITransition.Set(adPanel, true);
        if (adDetail != null)
        {
            adDetail.text = BeachRuntimeCapabilities.DesktopTesting ? "编辑器广告测试\n模拟完整观看才发奖 · 取消不发奖" : reward + "\n正在准备激励视频 · 取消不发奖";
        }

        bool consent = ads != null && ads.NeedsConsent;
        if (consent && adDetail != null)
        {
            adDetail.text = ads.ConsentNotice;
        }

        if (simulateAdButton != null)
        {
            simulateAdButton.gameObject.SetActive(BeachRuntimeCapabilities.DesktopTesting || consent);
            simulateAdButton.GetComponentInChildren<TextMeshProUGUI>().text = consent ? "同意并观看" : "模拟完整观看";
        }
    }

    public void ShowAdError(string message)
    {
        activeRewardAds = null;
        if (adPanel != null)
        {
            adPanel.transform.SetAsLastSibling();
        }

        BeachUITransition.Set(adPanel, true);
        if (simulateAdButton != null)
        {
            simulateAdButton.gameObject.SetActive(false);
        }

        BeachAdErrorText.Show(adDetail, message);
    }

    public void ShowSupply(
        PlayerCombat combat,
        Health health,
        PlayerWaterRefuge refuge,
        string message,
        bool ammoOnly = false,
        int coins = int.MaxValue,
        int crystals = int.MaxValue
    )
    {
        if (supplyPanel == null) return;
        AmmoOnlySupply = ammoOnly;
        BeachUITransition.Set(supplyPanel, true);
        var card = (RectTransform)supplyPanel.transform.Find("Card");
        Vector2 available = ((RectTransform)supplyPanel.transform.parent).rect.size;
        card.sizeDelta = new Vector2(
            Mathf.Min(ammoOnly ? 580f : 860f, available.x * 0.84f),
            Mathf.Min(ammoOnly ? 420f : 560f, available.y * 0.80f)
        );
        card.Find("Title").GetComponent<TextMeshProUGUI>().text = ammoOnly ? "弹药已用尽" : "海岸补给站";
        supplyDetail.text = message;
        bool prototype = controller != null && controller.Run.IsTacticalPrototype;
        if (prototype)
        {
            supplyDetail.text = "试玩补给免费 · 不扣正式钱包";
            coins = crystals = int.MaxValue;
        }

        supplyLabels[0].text = "弹药补给\n<size=80%>备弹 +" + BeachEconomy.AmmoRefillAmount + "\n当前备弹 " + combat.ReserveAmmo + "\n" + (prototype ? "试玩免费" : BeachEconomy.AmmoCost + " 金币") + "</size>";
        supplyLabels[1].text = "清凉急救\n<size=80%>生命 +" + Mathf.CeilToInt(Mathf.Min(30f, health.MaxHealth - health.CurrentHealth)) + "\n当前生命 " + Mathf.CeilToInt(health.CurrentHealth) + " / " + Mathf.CeilToInt(health.MaxHealth) + "\n" + BeachEconomy.HealingCost + " 金币</size>";
        bool unlocked = refuge != null && refuge.RecoveryUnlocked;
        supplyLabels[2].text = "海水疗愈\n<size=80%>水中慢速回血\n仅本局生效\n" + (unlocked ? "本局已获得" : BeachEconomy.WaterRecoveryCost + " 金币") + "</size>";
        if (prototype)
        {
            for (int i = 0; i < supplyLabels.Length; i++)
            {
                supplyLabels[i].text = supplyLabels[i].text.Replace(BeachEconomy.SupplyCost(i) + " 金币", "试玩免费");
            }
        }

        int count = 0;
        for (int i = 0; i < supplyButtons.Length; i++)
        {
            bool needed = (!ammoOnly || i == 0) && BeachSupplyRules.CanOffer(i, combat, health, refuge);
            supplyButtons[i].gameObject.SetActive(needed);
            supplyButtons[i].interactable = needed && coins >= BeachEconomy.SupplyCost(i);
            if (needed)
            {
                count++;
            }
        }

        BeachUILayout.Row(supplyButtons, new Rect(0.07f, 0.22f, 0.86f, 0.35f));
        bool showAd = ammoOnly && !prototype && supplyButtons[0].gameObject.activeSelf;
        if (supplyAdButton != null)
        {
            supplyAdButton.gameObject.SetActive(showAd);
            supplyAdButton.interactable = showAd && controller != null && controller.CanRequestAmmoReward;
            supplyAdButton.GetComponentInChildren<TextMeshProUGUI>().text = "看广告\n<size=80%>免费备弹 +" + BeachEconomy.AmmoRefillAmount + "</size>";
            BeachUILayout.Region((RectTransform)supplyAdButton.transform, new Vector2(0.52f, 0.22f), new Vector2(0.93f, 0.57f));
        }

        if (ammoOnly && supplyButtons[0].gameObject.activeSelf)
        {
            BeachUILayout.Region(
                (RectTransform)supplyButtons[0].transform,
                new Vector2(showAd && supplyAdButton != null ? 0.07f : 0.26f, 0.22f),
                new Vector2(showAd && supplyAdButton != null ? 0.48f : 0.74f, 0.57f)
            );
        }

        if (count == 0)
        {
            supplyDetail.text = "状态良好 · 暂时不需要补给 · 可以继续战斗";
        }
    }

    public void ConfirmCrystalPurchase(string title, int cost, int crystals, System.Action confirmed, System.Action cancelled = null)
    {
        crystalConfirmation.Open(title, cost, crystals, confirmed, cancelled);
    }

    public void CloseCrystalConfirmation() => crystalConfirmation.Close();

    public void UpdateAmmoRefill(bool available)
    {
        if (ammoRefillButton != null)
        {
            BeachUITransition.Set(ammoRefillButton.gameObject, available);
        }
    }

    public void UpdateSupplyHint(BeachSupplyDirector supplies, Transform player, PlayerWaterRefuge refuge, Quaternion facing)
    {
        if (waterRecoveryIcon == null) return;
        waterRecoveryIcon.sprite = refuge != null && refuge.RecoveryUnlocked ? waterUnlockedSprite : waterLockedSprite;
        waterRecoveryIcon.color = refuge != null && refuge.IsHealing ? new Color(0.65f, 1f, 0.85f) : Color.white;
    }

    public void UpdateInteraction(
        BeachInteractiveProp prop,
        BeachSupplyDirector supplies,
        BeachEscortMission escort = null,
        string operationAction = null,
        string operationHint = null
    )
    {
        bool repair = escort != null && escort.CanRepair;
        bool nearby = operationAction != null || repair || prop != null || (supplies != null && supplies.CanCollect);
        BeachUITransition.Set(interactionBackdrop, nearby);
        if (collectSupplyButton != null)
        {
            BeachUITransition.Set(collectSupplyButton.gameObject, nearby);
            if (nearby)
            {
                collectSupplyButton.GetComponentInChildren<TextMeshProUGUI>().text = (operationAction ?? (repair ? "维修护送船" : prop != null ? prop.ActionTitle : "领取补给")) + (BeachRuntimeCapabilities.DesktopTesting ? " [E]" : "");
            }
        }

        if (supplyHint != null)
        {
            BeachUITransition.Set(supplyHint.gameObject, nearby);
            supplyHint.text = operationAction != null ? operationHint : repair ? escort.RepairHint : prop != null ? prop.Hint : "靠近光束打开补给 · 选择需要的物资";
        }
    }

    private void CollectInteraction()
    {
        if (interactionHold != null && interactionHold.ConsumeClick()) return;
        controller.CollectNearbySupply();
    }

    public void UpdateInstallationProgress()
    {
        if (installationProgress == null) return;
        var mission = controller != null ? controller.InteractionMission : null;
        bool visible = controller != null && controller.InteractionInputEnabled && mission != null && mission.InteractionInProgress && mission.InteractionProgress > 0f;
        if (installationProgress.activeSelf != visible)
        {
            installationProgress.SetActive(visible);
        }

        if (!visible) return;
        installationFill.fillAmount = mission.InteractionProgress;
        installationFill.color = mission.InteractionAdvancing ? new Color32(96, 228, 237, 255) : new Color32(255, 197, 108, 255);
        int percent = Mathf.FloorToInt(mission.InteractionProgress * 100f);
        if (percent != shownInstallationPercent)
        {
            shownInstallationPercent = percent;
            installationPercent.SetText("{0}%", percent);
        }

        string caption = mission.InteractionCaption;
        if (caption != shownInstallationCaption)
        {
            shownInstallationCaption = caption;
            installationCaption.text = caption;
        }
    }

    public void UpdateRevive(float remaining, string message = null)
    {
        int seconds = Mathf.CeilToInt(remaining);
        if (reviveCountdown != null && seconds != lastReviveSecond)
        {
            lastReviveSecond = seconds;
            reviveCountdown.text = seconds + " 秒";
        }

        if (reviveDetail != null && message != null)
        {
            reviveDetail.text = message;
        }
        // Offer text is owned by SetReviveOffer; the countdown must not overwrite it.
    }

    public void UpdateBoss(BeachBossController boss)
    {
        trackedBoss = boss;
        PositionBossHUD();
    }

    public void ShowMissionFailure(string reason)
    {
        missionFailure = reason;
        resultTitle.text = "任务失败";
        resultDetail.text = reason + "\n本局获得的金币不予结算\n金币余额已恢复为 " + (shownProgress != null ? shownProgress.Coins : 0);
    }

    public void UpdateEscort(BeachEscortMission escort)
    {
        if (trackedEscort != escort)
        {
            escortCurrent = escortMaximum = -1;
        }

        trackedEscort = escort;
        PositionEscortHUD();
    }

    private void LateUpdate()
    {
        PositionBossHUD();
        PositionEscortHUD();
        UpdateInstallationProgress();
        UpdateWaitCountdown();
    }

    private void UpdateWaitCountdown()
    {
        if (gameplayHud == null) return;
        if (waitCountdown == null)
        {
            var template = Resources.Load<BeachWaitCountdown>("BeachCountdown/WaitCountdown");
            if (template == null) return;
            waitCountdown = Instantiate(template, gameplayHud.transform, false);
            waitCountdown.name = "WaitCountdown";
            waitCountdown.Initialize(installationCaption != null ? installationCaption.font : encounterLabel != null ? encounterLabel.font : null);
            if (objectiveGuide != null) objectiveGuide.AddUpperPanel((RectTransform)waitCountdown.transform);
        }
        var mission = controller != null ? controller.InteractionMission : null;
        waitCountdown.Show(mission != null ? mission.Wait : default, gameplayHud.activeInHierarchy && controller != null
            && controller.InteractionInputEnabled);
    }

    private void PositionEscortHUD()
    {
        if (escortHud == null) return;
        var escort = trackedEscort;
        bool visible = gameplayHud.activeInHierarchy && escort != null && !escort.Failed;
        BeachUITransition.Set(escortHud, visible);
        if (!visible) return;
        int hp = Mathf.CeilToInt(escort.Hull.CurrentHealth);
        int maximum = Mathf.CeilToInt(escort.Hull.MaxHealth);
        if (escortCurrent != hp || escortMaximum != maximum)
        {
            escortCurrent = hp;
            escortMaximum = maximum;
            escortTitle.text = "船体 " + hp + "/" + maximum;
        }

        escortFill.fillAmount = escort.Hull.CurrentHealth / escort.Hull.MaxHealth;
        escortFill.color = escortFill.fillAmount < 0.3f ? new Color(1f, 0.35f, 0.2f) : new Color(0.3f, 0.9f, 0.75f);
    }

    private void PositionBossHUD()
    {
        if (bossHud == null) return;
        var boss = trackedBoss;
        bool visible = gameplayHud.activeInHierarchy && boss != null && boss.Health != null && !boss.Health.IsDead;
        BeachUITransition.Set(bossHud, visible);
        if (!visible) return;
        if (bossTitle != null)
        {
            bossTitle.gameObject.SetActive(true);
            bossTitle.text = boss.Title + " · " + Mathf.CeilToInt(boss.Health.CurrentHealth / boss.Health.MaxHealth * 100f) + "%" + (boss.UsesHealthArmor ? " · " + boss.ArmorStatus : "");
        }

        bossFill.fillAmount = boss.Health.CurrentHealth / boss.Health.MaxHealth;
    }
}
