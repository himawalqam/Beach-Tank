using UnityEngine;

[DefaultExecutionOrder(-200)]
public sealed class BeachRunController : MonoBehaviour
{
    [SerializeField]
    private PlayerController player;
    [SerializeField]
    private PlayerCombat combat;
    [SerializeField]
    private Health playerHealth;
    [SerializeField]
    private PlayerWaterRefuge waterRefuge;
    [SerializeField]
    private PlayerInputRouter input;
    [SerializeField]
    private CameraFollow cameraFollow;
    [SerializeField]
    private EnemyDirector director;
    [SerializeField]
    private BeachRunUI view;
    [SerializeField]
    private BeachSupplyDirector supplies;
    [SerializeField]
    private BeachRewardedAds ads;
    [SerializeField]
    private BeachCharacterCatalog characters;
    [SerializeField]
    private CombatHUD combatHud;
    [SerializeField]
    private UIManager healthHud;
    [SerializeField]
    private BeachSceneLoader sceneLoader;
    [SerializeField]
    private BeachAudio soundscape;
    private BeachChapterMission chapterMission;
    private readonly BeachOnboarding onboarding = new BeachOnboarding();
    private BeachAdventure adventure;
    private BeachShopPractice practice;
    private BeachFieldRest fieldRest;
    private int fieldRestStage;
    private int settledVictoryChapter;
    private bool freeReviveUsed;
    private bool extraReviveUsed;
    private readonly BeachRunModel run = new BeachRunModel();
    private readonly BeachBuild[] choices = new BeachBuild[3];
    public bool ChoosingStageContract { get; private set; }
    public bool CanRerollBuild => run.Phase == BeachRunPhase.Upgrade && !ChoosingStageContract && !run.IsTacticalPrototype
        && !AdPlaceholderOpen && rewards != null && rewards.CanOffer(BeachRewardPlacement.BuildReroll, BeachRewardService.UtcDay);

    public BeachBuildState Build { get; } = new BeachBuildState();

    private readonly System.Random random = new System.Random();
    private readonly BeachAmmoInvitation ammoInvitation = new BeachAmmoInvitation();
    private BeachProgress progress;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private float initialTimeScale = 1f;
    private bool initialized;
    private bool started;
    [SerializeField]
    private bool useStandaloneHub = true;
    private int selectedChapter;
    private BeachProfile profile;
    private BeachRewardService rewards;

    public BeachRewardService Rewards => rewards;

    private int lastLiving = -1;
    private int lastPending = -1;
    private bool lastWet;
    private float nextHudRefresh;
    private float reviveRemaining;
    private bool ammoOnlySupply;
    private bool touchInteractionHeld;
    private bool keyboardInteractionHeld;
    private bool resumeRequested;
    private bool tacticalPrototypeRequested;

    public string TacticalPrototypeResult { get; private set; }

    public int CampaignCleared => BeachCampaignCatalog.HighestCleared(profile, progress);

    private bool energyAdOpen;
    private readonly BeachHealthRecovery healthRecovery = new BeachHealthRecovery();
    private bool healthRecoveryOpen;
    private bool healthRecoveryAdOpen;
    private string healthRecoveryStatus = "";

    public bool HealthRecoveryOpen => healthRecoveryOpen;

    public bool CanRequestHealthRecovery => healthRecoveryOpen && !healthRecoveryAdOpen && !AdPlaceholderOpen && run.Phase == BeachRunPhase.Paused && playerHealth != null && !playerHealth.IsDead && healthRecovery.CanHeal(run.Wave, playerHealth.CurrentHealth, playerHealth.MaxHealth) && ads != null && ads.CanShow;

    public int MilestoneReward { get; private set; }

    public bool OffersRecovery => !run.OpeningBuild && !ChoosingStageContract && playerHealth != null
        && BeachBuildState.OffersRecovery(playerHealth.CurrentHealth, playerHealth.MaxHealth);

    public BeachRunModel Run => run;

    public bool CanDash => chapterMission == null || !chapterMission.IsExplosiveCargo;

    public BeachProgress Progress => progress;

    public BeachLoadoutState LoadoutForRun => BeachSceneFlow.Practice != null ? BeachSceneFlow.Practice.Loadout : progress != null ? BeachLoadoutAccess.Current(progress) : new BeachLoadoutState();

    public int EquippedWeapon => BeachWeaponCatalog.ForCharacter(
        CharacterId,
        BeachSceneFlow.Practice != null ? BeachSceneFlow.Practice.Weapon : BeachEconomy.SelectedWeapon(progress, CharacterId)
    );

    public BeachCharacterCatalog Characters => characters;

    public string CharacterId => profile != null ? profile.selectedCharacter : "default";

    public bool AdPlaceholderOpen => view != null && view.AdPlaceholderOpen;

    public bool CrystalConfirmationOpen => view != null && view.CrystalConfirmationOpen;

    public bool IsFieldRestActive => fieldRest != null && fieldRest.Active;

    public BeachMissionPrompt FieldRestPrompt => !IsFieldRestActive ? default : new BeachMissionPrompt(
        "前往海员，互动继续", "交接海员", fieldRest.Choice == 0 ? "支援二选一，可跳过"
            : fieldRest.Choice == 1 ? "医疗支援已领取" : "弹药支援已领取", fieldRest.Choice);

    public bool VictorySavePending => run.Phase == BeachRunPhase.Victory && !run.IsTacticalPrototype && !run.IsShopTrial && settledVictoryChapter != run.Chapter;

    public bool AmmoRefillAvailable => !IsFieldRestActive && initialized && combat != null && !combat.HasUnlimitedAmmo && combat.TotalAmmo == 0 && run.Phase == BeachRunPhase.Combat;

    public bool CanRequestAmmoReward => initialized && run.Phase == BeachRunPhase.Supply && ammoOnlySupply && !run.IsTacticalPrototype && combat != null && combat.TotalAmmo == 0 && playerHealth != null && !playerHealth.IsDead && !AdPlaceholderOpen && !CrystalConfirmationOpen && ads != null && ads.CanShow && rewards != null && rewards.CanOffer(BeachRewardPlacement.AmmoRefill, BeachRewardService.UtcDay);

    public BeachChapterMission InteractionMission => IsFieldRestActive ? null : chapterMission;

    public bool InteractionInputEnabled => run.Phase == BeachRunPhase.Combat && input != null && input.GameplayEnabled && playerHealth != null && !playerHealth.IsDead && !AdPlaceholderOpen && !CrystalConfirmationOpen;

    public bool CanHoldInteraction => !IsFieldRestActive && InteractionInputEnabled && chapterMission != null && chapterMission.HoldInteractionAvailable;

    public bool BeginInteractionHold()
    {
        if (!CanHoldInteraction) return false;
        touchInteractionHeld = true;
        chapterMission.SetInteractionHeld(true);
        return true;
    }

    public void EndInteractionHold()
    {
        touchInteractionHeld = false;
        if (chapterMission != null)
        {
            chapterMission.SetInteractionHeld(keyboardInteractionHeld && InteractionInputEnabled);
        }
    }

    private void CancelInteractionHold()
    {
        touchInteractionHeld = keyboardInteractionHeld = false;
        if (chapterMission != null)
        {
            chapterMission.SetInteractionHeld(false);
        }
    }

    private void SampleInteractionHold()
    {
        if (!InteractionInputEnabled)
        {
            CancelInteractionHold();
            return;
        }

        if (!Input.GetKey(KeyCode.E))
        {
            keyboardInteractionHeld = false;
        }

        if (Input.GetKeyDown(KeyCode.E) && CanHoldInteraction)
        {
            keyboardInteractionHeld = true;
        }

        if (chapterMission != null)
        {
            chapterMission.SetInteractionHeld(touchInteractionHeld || keyboardInteractionHeld);
        }
    }

    private void Awake()
    {
        profile = BeachProfileStore.Load();
        progress = BeachProgressStore.Load(profile, characters);
        rewards = new BeachRewardService(progress, BeachProgressStore.Save);
        if (characters != null)
        {
            int equipped = System.Array.FindIndex(characters.characters, e => e.id == profile.selectedCharacter);
            if (equipped < 0 || !characters.characters[equipped].Available || !BeachEconomy.OwnsCharacter(progress, equipped))
            {
                profile.selectedCharacter = BeachCharacterCatalog.DefaultId;
                BeachProfileStore.Save(profile);
            }
        }

        BindSelectedCharacter();
        // Serialized references are set by the scene setup tool; do not create a parallel runtime bootstrap.
        if (player == null || combat == null || playerHealth == null || input == null || director == null || view == null)
        {
            Debug.LogError("BeachRunController is missing its scene references.", this);
            enabled = false;
            return;
        }

        initialTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        startPosition = player.transform.position;
        startRotation = player.transform.rotation;
        ApplyControlSettings(profile);
        player.BindAudio(soundscape);
        combat.BindAudio(soundscape);
        combat.BindHighlightRun(this);
        adventure = GetComponent<BeachAdventure>();
        if (adventure != null)
        {
            adventure.Configure(this, player, combat, playerHealth, input);
            director.BindAdventure(adventure);
        }

        director.UseEncounterControl();
        chapterMission = GetComponent<BeachChapterMission>();
        if (chapterMission == null)
        {
            chapterMission = gameObject.AddComponent<BeachChapterMission>();
        }

        chapterMission.Configure(director, player.transform, playerHealth, waterRefuge, combat);
        input.SetGameplayEnabled(false);
        initialized = true;
    }

    private void BindSelectedCharacter()
    {
        if (characters == null || player == null || view == null || director == null || cameraFollow == null) return;
        var entry = characters.Find(profile.selectedCharacter);
        if (entry == null || !BeachCharacterBinding.Compatible(entry.playerPrefab) || !entry.Available || !BeachEconomy.OwnsCharacter(progress, System.Array.IndexOf(characters.characters, entry)))
        {
            return;
        }

        var old = player.gameObject;
        var oldRefuge = old.GetComponent<PlayerWaterRefuge>();
        var crosshair = old.GetComponent<PlayerCombat>().Crosshair;
        var avatar = Instantiate(entry.playerPrefab, old.transform.position, old.transform.rotation);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(avatar, gameObject.scene);
        avatar.tag = old.tag;
        avatar.layer = old.layer;
        player = avatar.GetComponent<PlayerController>();
        combat = avatar.GetComponent<PlayerCombat>();
        playerHealth = avatar.GetComponent<Health>();
        input = avatar.GetComponent<PlayerInputRouter>();
        waterRefuge = avatar.GetComponent<PlayerWaterRefuge>();
        player.BindInput(input);
        combat.BindInput(input);
        cameraFollow.BindPlayer(avatar.transform, input);
        combat.BindCrosshair(crosshair);
        waterRefuge.BindEnvironment(oldRefuge.WaterZone, oldRefuge.Arena);
        director.BindPlayer(avatar.transform);
        if (supplies != null)
        {
            supplies.BindPlayer(player, combat);
        }

        if (combatHud != null)
        {
            combatHud.BindPlayer(combat);
        }

        if (healthHud != null)
        {
            healthHud.BindPlayer(playerHealth, combat, waterRefuge);
        }

        foreach (var control in view.GetComponentsInChildren<BeachTouchControl>(true))
        {
            control.BindInput(input);
        }

        old.SetActive(false);
        if (Application.isPlaying)
        {
            Destroy(old);
        }
        else
        {
            DestroyImmediate(old);
        }
    }

    private void OnEnable()
    {
        if (!initialized) return;
        director.EncounterCleared += OnEncounterCleared;
        director.StageContractCleared += GrantStageContractReward;
        playerHealth.OnDeath += OnPlayerDied;
        if (started)
        {
            Present();
        }
    }

    private void Start()
    {
        if (!initialized) return;
        BeachVfx.Prewarm();
        view.Bind(this);
        started = true;
        int chapter;
        if (BeachSceneFlow.Consume(out chapter, out resumeRequested))
        {
            selectedChapter = chapter;
            tacticalPrototypeRequested = BeachSceneFlow.TacticalPrototype;
            StartRun();
        }
        else
        {
#if UNITY_EDITOR
            if (useStandaloneHub)
            {
                selectedChapter = gameObject.scene.name == BeachSceneFlow.KingdomScene ? 13 : 1;
                StartRun();
                return;
            }
#endif
            Present();
            if (useStandaloneHub)
            {
                view.gameObject.SetActive(false);
                BeachSceneFlow.ReturnToHub();
            }
            else
            {
                selectedChapter = 1;
            }
        }
    }

    private void Update()
    {
        if (!initialized) return;
        if (run.IsShopTrial)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                HandleBack();
            }

            if (run.Phase == BeachRunPhase.Combat)
            {
                if (combat.ReserveAmmo < 100)
                {
                    combat.AddReserveAmmo(100);
                }

                view.ShowPracticeHint(adventure.Equipment.TrainingMask);
            }

            return;
        }

        if (IsFieldRestActive)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) HandleBack();
            if (run.Phase == BeachRunPhase.Combat)
            {
                fieldRest.Tick(Time.deltaTime);
                if (Input.GetKeyDown(KeyCode.E)) CollectNearbySupply();
                if (IsFieldRestActive) UpdateFieldRestHUD();
            }

            return;
        }

        if (run.Phase == BeachRunPhase.Revive)
        {
            // The 15 seconds are a decision window; an explicitly started ad pauses it.
            if (!AdPlaceholderOpen && !CrystalConfirmationOpen)
            {
                reviveRemaining = Mathf.Max(0f, reviveRemaining - Time.unscaledDeltaTime);
            }

            if (reviveRemaining <= 0f)
            {
                DeclineRevive();
                return;
            }

            view.UpdateRevive(reviveRemaining);
        }

        if (run.Phase == BeachRunPhase.Combat)
        {
            bool held = onboarding.BlocksArrivals;
            onboarding.Tick(Time.deltaTime, player.transform.position, input.LookDegrees, input.Aim, combat.ShotsFired);
            if (held && !onboarding.BlocksArrivals)
            {
                director.SetEncounterActive(true);
            }

            if (onboarding.Complete && !profile.tutorialCompleted && run.Chapter == 1 && run.Wave == 1)
            {
                profile.tutorialCompleted = true;
                BeachProfileStore.Save(profile);
            }
        }

        SampleInteractionHold();
        if (run.Phase == BeachRunPhase.Combat && chapterMission != null && !onboarding.BlocksArrivals)
        {
            if (!AdPlaceholderOpen && !CrystalConfirmationOpen) run.TickAction(Time.deltaTime);
            chapterMission.Tick(Time.deltaTime);
        }

        if (run.Phase == BeachRunPhase.Combat && chapterMission != null && !string.IsNullOrEmpty(chapterMission.FailureReason))
        {
            FailEscort(chapterMission.FailureReason);
            return;
        }

        if (run.Phase == BeachRunPhase.Combat && chapterMission != null && chapterMission.ObjectiveComplete && (chapterMission.IsObjectiveMission || director.ActiveBoss != null && director.ActiveBoss.Health.IsDead || chapterMission.RequiresRegionVisit && director.LivingCount == 0 && director.PendingCount == 0))
        {
            OnEncounterCleared();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            HandleBack();
        }

        if (run.Phase != BeachRunPhase.Combat) return;
        view.UpdateAmmoRefill(AmmoRefillAvailable);
        if (Input.GetKeyDown(KeyCode.E))
        {
            CollectNearbySupply();
        }

        if (run.Phase != BeachRunPhase.Combat) return;
        if (ammoInvitation.TryInvite(!combat.HasUnlimitedAmmo, combat.TotalAmmo))
        {
            OpenSupply();
            return;
        }

        bool wet = waterRefuge != null && waterRefuge.IsInWater;
        if (lastLiving != director.LivingCount || lastPending != director.PendingCount || lastWet != wet || Time.unscaledTime >= nextHudRefresh)
        {
            nextHudRefresh = Time.unscaledTime + 0.3f;
            lastLiving = director.LivingCount;
            lastPending = director.PendingCount;
            lastWet = wet;
            view.UpdateEncounter(
                run,
                chapterMission != null ? chapterMission.CompactStatus : "清除敌人",
                chapterMission != null ? chapterMission.ObjectivePosition : Vector3.zero,
                chapterMission != null && chapterMission.HasObjectiveMarker,
                lastLiving,
                lastPending,
                wet && director.PendingLand > 0,
                director.GetNearestLivingEnemy(),
                player.transform,
                cameraFollow != null ? cameraFollow.PlanarRotation : player.transform.rotation
            );
            view.UpdateSupplyHint(
                supplies,
                player.transform,
                waterRefuge,
                cameraFollow != null ? cameraFollow.PlanarRotation : player.transform.rotation
            );
            view.UpdateInteraction(
                chapterMission != null ? chapterMission.NearbyProp : null,
                supplies,
                chapterMission != null ? chapterMission.Escort : null,
                chapterMission != null ? chapterMission.OperationAction : null,
                chapterMission != null ? chapterMission.OperationHint : null
            );
            view.UpdateBoss(director.ActiveBoss);
            view.UpdateEscort(chapterMission != null ? chapterMission.Escort : null);
            view.UpdateGuidance(
                onboarding.Prompt,
                chapterMission != null && !string.IsNullOrEmpty(chapterMission.OperationUrgency) ? chapterMission.OperationUrgency : director.ActiveBoss != null && !director.ActiveBoss.Health.IsDead ? director.ActiveBoss.Mechanic : StageContractGuidance(),
                director.StageContract != BeachStageContract.Standard
            );
        }
    }

    public void StartRun()
    {
        if (!initialized || AdPlaceholderOpen || CrystalConfirmationOpen || run.Phase == BeachRunPhase.Combat || run.Phase == BeachRunPhase.Upgrade || run.Phase == BeachRunPhase.Supply || run.Phase == BeachRunPhase.Revive)
        {
            return;
        }

        if (VictorySavePending && !SettleChapterVictory())
        {
            Present();
            return;
        }

        if (selectedChapter < 1 || selectedChapter > BeachChapterCatalog.ChapterCount) return;
        if (Application.isPlaying && gameObject.scene.name != BeachSceneFlow.BattleSceneFor(selectedChapter))
        {
            if (sceneLoader != null)
            {
                sceneLoader.Launch(selectedChapter);
            }
            else
            {
                BeachSceneFlow.Launch(selectedChapter);
            }

            return;
        }

        if (BeachSceneFlow.Practice != null)
        {
            StartShopTrial();
            return;
        }

        BeachChapterCheckpoint checkpoint = null;
        ClearFieldRest();
        fieldRestStage = 0;
        resumeRequested = false;
        if (ads != null)
        {
            ads.Cancel();
        }

        if (chapterMission != null)
        {
            chapterMission.End();
        }

        if (chapterMission != null)
        {
            chapterMission.ResetOperationCampaign(selectedChapter, checkpoint);
        }

        director.ClearEncounter();
        if (tacticalPrototypeRequested)
        {
            run.BeginTacticalPrototype();
        }
        else
        {
            run.Begin(selectedChapter);
        }

        TacticalPrototypeResult = "";
        view.ResetStageGuidance();
        MilestoneReward = 0;
        settledVictoryChapter = 0;
        energyAdOpen = healthRecoveryOpen = healthRecoveryAdOpen = false;
        healthRecovery.Reset();
        healthRecoveryStatus = "";
        Build.Reset();
        ChoosingStageContract = false;
        freeReviveUsed = false;
        extraReviveUsed = false;
        rewards.BeginRun();
        if (adventure != null)
        {
            adventure.Begin();
        }

        ammoInvitation.Reset();
        combat.CancelActions();
        combat.ResetFireMode();
        combat.ApplyRunStats(run, progress.Mastery(EquippedWeapon));
        combat.ResetAmmoForRun();
        playerHealth.ResetHealth();
        Vector3 entry = startPosition;
        if (!run.IsTacticalPrototype && chapterMission != null && chapterMission.Layout != null
            && chapterMission.Layout.TryGetChapterEntry(selectedChapter, out Vector3 chapterEntry))
        {
            entry = chapterEntry;
        }

        player.ResetForRun(entry, startRotation);
        if (waterRefuge != null)
        {
            waterRefuge.ResetForRun();
        }

        if (cameraFollow != null)
        {
            cameraFollow.ResetForRun();
        }

        if (supplies != null)
        {
            supplies.BeginRun();
        }

        if (!run.IsTacticalPrototype)
        {
            profile.ClearCheckpoint(selectedChapter);
        }

        if (run.Chapter >= 2 && run.OpenStartingBuild())
        {
            BeachBuildState.OpeningChoices(choices, random, weapon: combat.EquippedWeapon);
            Present();
            return;
        }

        StartWave();
        SaveCheckpoint();
    }

    public static int ResultChapter(BeachRunPhase phase, int chapter) => phase == BeachRunPhase.Victory ? (chapter < BeachChapterCatalog.ChapterCount ? chapter + 1 : 0) : phase == BeachRunPhase.Defeat ? chapter : -1;

    private void StartShopTrial()
    {
        ClearFieldRest();
        if (ads != null)
        {
            ads.Cancel();
        }

        if (chapterMission != null)
        {
            chapterMission.End();
        }

        director.ClearEncounter();
        director.SetEncounterActive(false);
        onboarding.Skip();
        if (supplies != null)
        {
            supplies.StopRun();
        }

        run.BeginShopTrial();
        Build.Reset();
        rewards.Cancel();
        healthRecoveryOpen = healthRecoveryAdOpen = energyAdOpen = false;
        adventure.Begin();
        combat.CancelActions();
        combat.ResetFireMode();
        combat.ApplyRunStats(run, progress.Mastery(EquippedWeapon));
        combat.ResetAmmoForRun();
        if (practice == null)
        {
            practice = gameObject.AddComponent<BeachShopPractice>();
        }

        practice.Build(startPosition);
        playerHealth.ResetHealth();
        playerHealth.SetStageSafe(true);
        player.ResetForRun(practice.Spawn, Quaternion.identity);
        if (waterRefuge != null)
        {
            waterRefuge.ResetForRun();
        }

        if (cameraFollow != null)
        {
            cameraFollow.ResetForRun();
        }

        Present();
        view.ShowPracticeHint(0);
    }

    public void ContinueFromResult()
    {
        if (!initialized || AdPlaceholderOpen) return;
        if (run.IsTacticalPrototype && (run.Phase == BeachRunPhase.Victory || run.Phase == BeachRunPhase.Defeat))
        {
            StartRun();
            return;
        }

        int next = ResultChapter(run.Phase, run.Chapter);
        if (next < 0) return;
        if (next == 0)
        {
            ReturnToMenu();
            return;
        }

        selectedChapter = next;
        // Result actions always begin a fresh chapter.
        resumeRequested = false;
        StartRun();
    }

    private void StartWave(BeachChapterCheckpoint checkpoint = null, BeachStageContract contract = BeachStageContract.Standard)
    {
        bool leavingRest = fieldRestStage != 0;
        ClearFieldRest();
        fieldRestStage = 0;
        if (leavingRest && supplies != null) supplies.BeginRun();
        playerHealth.SetStageSafe(false);
        onboarding.Skip();
        combat.ApplyRunStats(run, progress.Mastery(EquippedWeapon));
        player.SetRunMovementBonus(run.Level(BeachUpgrade.Movement));
        lastLiving = lastPending = -1;
        director.SetStage(run.Chapter, run.Wave);
        bool continuingDragon = chapterMission != null && chapterMission.ContinuingDragon && checkpoint == null;
        if (continuingDragon)
        {
            chapterMission.AdvanceDragonPhase(run.Wave);
        }
        else if (chapterMission != null)
        {
            if (run.IsTacticalPrototype)
            {
                chapterMission.BeginTacticalPrototype();
            }
            else
            {
                chapterMission.Begin(run.Chapter, run.Wave);
            }
        }

        if (checkpoint != null && checkpoint.resourceVersion == 0 && chapterMission != null)
        {
            chapterMission.RestoreProgress(checkpoint);
        }

        Present();
        if (continuingDragon)
        {
            director.ContinueOperationEncounter();
        }
        else
        {
            director.BeginEncounter(run.LandCount, run.WaterCount, run.BossTier, contract);
        }

        if (chapterMission != null)
        {
            chapterMission.ApplyOperationEncounterState();
        }
        // Present the actual goal immediately, before the first arrival or the first periodic HUD refresh.
        view.UpdateEncounter(
            run,
            chapterMission != null ? chapterMission.CompactStatus : "清除本阶段全部敌人",
            chapterMission != null ? chapterMission.ObjectivePosition : Vector3.zero,
            chapterMission != null && chapterMission.HasObjectiveMarker,
            director.LivingCount,
            director.PendingCount,
            false,
            null,
            player.transform,
            cameraFollow != null ? cameraFollow.PlanarRotation : player.transform.rotation
        );
        if (director.StageContract != BeachStageContract.Standard)
            view.UpdateGuidance(null, StageContractGuidance(), true);
        if (run.Chapter == 1 && run.Wave == 1 && !profile.tutorialCompleted)
        {
            onboarding.Begin(player.transform.position, combat.ShotsFired);
            director.SetEncounterActive(false);
        }
    }

    private string StageContractGuidance()
    {
        if (director.StageContract == BeachStageContract.Standard) return director.ReinforcementStatus;
        string status = BeachStageContracts.Title(director.StageContract) + (director.ContractKills >= 2 ? " · 补给已发放" : " " + director.ContractKills + "/2");
        return string.IsNullOrEmpty(director.ReinforcementStatus) ? status : status + " · " + director.ReinforcementStatus;
    }

    private void GrantStageContractReward(BeachStageContract contract)
    {
        if (run.Phase != BeachRunPhase.Combat || playerHealth.IsDead) return;
        if (contract == BeachStageContract.Intercept) combat.AddReserveAmmo(36);
        else if (contract == BeachStageContract.BreakArmor) playerHealth.Heal(playerHealth.MaxHealth * 0.25f);
        else return;
        soundscape?.Play(BeachAudioCue.Collect);
        if (view != null) view.UpdateGuidance(null, StageContractGuidance(), true);
    }

    private void OnEncounterCleared()
    {
        if (run.Phase != BeachRunPhase.Combat) return;
        if (playerHealth.IsDead)
        {
            OnPlayerDied();
            return;
        }

        if (chapterMission != null && !chapterMission.ObjectiveComplete)
        {
            // The director keeps reinforcing the objective until the mission is complete.
            return;
        }

        if (IsFieldRestActive) return;
        int stageId = run.Chapter * 10 + run.Wave;
        if (fieldRestStage != stageId && chapterMission != null && !chapterMission.OperationBossDefeated && BeachFieldRest.CanBegin(
            run.Chapter, run.Wave, chapterMission.ObjectiveComplete, run.IsTacticalPrototype, run.IsShopTrial, chapterMission.ContinuingDragon))
        {
            BeginFieldRest();
            return;
        }

        playerHealth.SetStageSafe(true);
        director.SetEncounterActive(false);
        if (run.IsTacticalPrototype)
        {
            TacticalPrototypeResult = chapterMission != null ? chapterMission.TacticalSummary : "药箱已交付";
            if (!run.CompleteTacticalPrototype()) return;
            if (chapterMission != null)
            {
                chapterMission.End();
            }

            combat.CancelActions();
            director.ClearEncounter();
            if (supplies != null)
            {
                supplies.StopRun();
            }

            Present();
            return;
        }

        if (adventure != null)
        {
            adventure.AwardObjectiveExperience(80);
        }

        if (adventure != null)
        {
            adventure.EndStage();
        }

        bool continuingDragon = chapterMission != null && chapterMission.ContinuingDragon;
        int completed = chapterMission != null && chapterMission.OperationBossDefeated ? run.CompleteBossChapter() : run.ClearWave();
        if (completed == 0) return;
        if (chapterMission != null && !continuingDragon)
        {
            chapterMission.End();
        }

        if (run.Phase == BeachRunPhase.Victory)
        {
            SettleChapterVictory();
        }

        combat.CancelActions();
        if (!continuingDragon)
        {
            director.ClearEncounter();
        }

        if (run.Phase == BeachRunPhase.Victory && supplies != null)
        {
            supplies.StopRun();
        }

        if (run.Phase == BeachRunPhase.Upgrade)
        {
            if (Build.Count >= BeachBuildState.MaxPicks)
            {
                FinishBuild();
                return;
            }

            Build.Choices(choices, random, chapter: run.Chapter, weapon: combat.EquippedWeapon);
            SaveCheckpoint();
        }

        Present();
    }

    private void BeginFieldRest()
    {
        fieldRest = new BeachFieldRest();
        if (!fieldRest.Begin(run.Chapter, run.Wave, 0))
        {
            fieldRest = null;
            return;
        }

        fieldRestStage = fieldRest.StageId;
        CancelInteractionHold();
        chapterMission.RelievePressure();
        director.ClearEncounter();
        combat.CancelActions();
        if (adventure != null) adventure.EndStage();
        if (supplies != null) supplies.StopRun();
        var label = view.GetComponentInChildren<TMPro.TMP_Text>(true);
        fieldRest.BuildWorld(transform, player.transform, waterRefuge != null ? waterRefuge.WaterZone : null, label != null ? label.font : null);
        Present();
        UpdateFieldRestHUD();
    }

    private void UpdateFieldRestHUD()
    {
        if (!IsFieldRestActive) return;
        view.UpdateEncounter(run, fieldRest.Status, fieldRest.ExitPosition, true, 0, 0, false, null,
            player.transform, cameraFollow != null ? cameraFollow.PlanarRotation : player.transform.rotation);
        view.UpdateAmmoRefill(false);
        view.UpdateBoss(null);
        view.UpdateEscort(null);
        view.UpdateInteraction(null, null, null, fieldRest.Action, fieldRest.Hint);
        view.UpdateGuidance(null, fieldRest.Directions);
    }

    private void InteractWithFieldRest()
    {
        if (!InteractionInputEnabled || !IsFieldRestActive) return;
        int action = fieldRest.TryInteract();
        if (action == 0) return;
        if (action == -1)
        {
            ClearFieldRest();
            OnEncounterCleared();
            return;
        }

        if (action == 1 && !playerHealth.IsDead)
        {
            playerHealth.Heal(playerHealth.MaxHealth * 0.25f);
        }

        if (action == 2)
        {
            combat.AddReserveAmmo(30);
        }

        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.Collect);
        }
        // Like ammunition and health, the mutually exclusive choice belongs to this chapter session.
        SaveCheckpoint();
        UpdateFieldRestHUD();
    }

    private void ClearFieldRest()
    {
        if (fieldRest == null) return;
        fieldRest.End();
        fieldRest = null;
    }

    public void ChooseUpgrade(int index)
    {
        if (ChoosingStageContract)
        {
            ChooseStageContract((BeachStageContract)index);
            return;
        }

        if (!AdPlaceholderOpen && run.Phase == BeachRunPhase.Upgrade && index == choices.Length && OffersRecovery)
        {
            playerHealth.Heal(playerHealth.MaxHealth * BeachBuildState.RecoveryFraction);
            if (soundscape != null)
            {
                soundscape.Play(BeachAudioCue.Collect);
            }

            FinishBuild();
            return;
        }

        if (AdPlaceholderOpen || run.Phase != BeachRunPhase.Upgrade || index < 0 || index >= choices.Length) return;
        var card = choices[index];
        if (!Build.Pick(card)) return;
        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.Collect);
        }

        FinishBuild();
    }

    public void SkipUpgrade()
    {
        if (!AdPlaceholderOpen && run.Phase == BeachRunPhase.Upgrade)
        {
            if (ChoosingStageContract) ChooseStageContract(BeachStageContract.Standard);
            else FinishBuild();
        }
    }

    private void FinishBuild()
    {
        if (!run.MidWaveBuild && !run.IsTacticalPrototype && BeachStageContracts.Available(run.Chapter, run.Wave + 1)
            && CanChooseStageContract(BeachStageContract.Intercept)
            && (chapterMission == null || !chapterMission.ContinuingDragon))
        {
            ChoosingStageContract = true;
            Present();
            return;
        }

        AdvanceFromBuild(BeachStageContract.Standard);
    }

    public bool CanChooseStageContract(BeachStageContract contract)
    {
        if (contract == BeachStageContract.Standard) return true;
        if (contract == BeachStageContract.BreakArmor && run.Chapter < BeachThreatPlan.Unlock(BeachEnemyKind.Shield)) return false;
        return director != null && director.SupportsStageContract(contract);
    }

    private void ChooseStageContract(BeachStageContract contract)
    {
        if (!ChoosingStageContract || run.Phase != BeachRunPhase.Upgrade || AdPlaceholderOpen || !CanChooseStageContract(contract)) return;
        ChoosingStageContract = false;
        AdvanceFromBuild(contract);
    }

    private void AdvanceFromBuild(BeachStageContract contract)
    {
        bool opening = run.OpeningBuild;
        bool midWave = run.MidWaveBuild;
        if (!run.CompleteBuild()) return;
        if (midWave && !opening)
        {
            combat.ApplyRunStats(run, progress.Mastery(EquippedWeapon));
            Present();
        }
        else
        {
            StartWave(contract: contract);
        }

        SaveCheckpoint();
    }

    public void RequestBuildReroll()
    {
        if (!CanRerollBuild) return;
        bool applied = rewards.TryFreeBuildReroll(() =>
        {
            var old = (BeachBuild[])choices.Clone();
            if (run.OpeningBuild) BeachBuildState.OpeningChoices(choices, random, old, combat.EquippedWeapon);
            else Build.Choices(choices, random, old, run.Chapter, combat.EquippedWeapon);
            return true;
        });
        if (!applied) return;
        Present();
        SaveCheckpoint();
    }

    private void OnPlayerDied()
    {
        if (!run.OpenRevive()) return;
        healthRecoveryOpen = healthRecoveryAdOpen = false;
        rewards.Cancel();
        SaveCheckpoint();
        ClearFieldRest();
        combat.CancelActions();
        if (ads != null)
        {
            ads.Cancel();
        }

        reviveRemaining = 15f;
        Present();
        view.UpdateRevive(reviveRemaining);
    }

    public void RequestRevive()
    {
        if (run.Phase != BeachRunPhase.Revive || AdPlaceholderOpen || CrystalConfirmationOpen || reviveRemaining <= 0f || freeReviveUsed)
        {
            return;
        }

        if (run.IsTacticalPrototype)
        {
            ConfirmRevive();
            return;
        }

        view.ConfirmCrystalPurchase("复活并恢复 50% 生命", BeachEconomy.ReviveCrystalCost, progress.Crystals, ConfirmRevive);
    }

    private void ConfirmRevive()
    {
        if (run.Phase != BeachRunPhase.Revive || AdPlaceholderOpen || reviveRemaining <= 0f) return;
        if (!freeReviveUsed)
        {
            if (!playerHealth.IsDead || !TryPayCrystals(BeachEconomy.ReviveCrystalCost))
            {
                view.UpdateRevive(reviveRemaining, "海晶不足或保存失败 · 可观看视频或放弃");
                return;
            }

            if (!playerHealth.Revive(playerHealth.MaxHealth * 0.5f) || !run.Revive()) return;
            freeReviveUsed = true;
            player.ResetForRun(player.transform.position, player.transform.rotation);
            player.SetRunMovementBonus(run.Level(BeachUpgrade.Movement));
            Present();
            SaveCheckpoint();
            return;
        }
    }

    public void RequestAdRevive()
    {
        if (run.IsTacticalPrototype) return;
        if (run.Phase != BeachRunPhase.Revive || AdPlaceholderOpen || CrystalConfirmationOpen || extraReviveUsed || ads == null || !ads.CanShow)
        {
            return;
        }

        int token = rewards.TryBegin(BeachRewardPlacement.Revive, BeachRewardService.UtcDay);
        if (token == 0) return;
        view.ShowRewardAd(ads, "视频 · 恢复 50% 生命 · 本章最多一次");
        ads.Request(watched =>
        {
            if (run.Phase != BeachRunPhase.Revive) return;
            if (!watched && !string.IsNullOrEmpty(ads.LastError))
            {
                view.ShowAdError(ads.LastError);
                rewards.Complete(token, false, BeachRewardService.UtcDay);
                view.UpdateRevive(reviveRemaining, "广告失败 · 关闭错误详情后可重试或放弃");
                return;
            }

            view.HideAdPlaceholder();
            if (!rewards.Complete(
                token,
                watched,
                BeachRewardService.UtcDay,
                p => playerHealth.IsDead && playerHealth.Revive(playerHealth.MaxHealth * 0.5f) && run.Revive()
            ))
            {
                view.UpdateRevive(reviveRemaining, "广告未完成 · 可重试或放弃");
                return;
            }

            extraReviveUsed = rewards.ReviveUsed;
            player.ResetForRun(player.transform.position, player.transform.rotation);
            player.SetRunMovementBonus(run.Level(BeachUpgrade.Movement));
            lastLiving = lastPending = -1;
            Present();
            SaveCheckpoint();
        });
    }

    public void DeclineRevive()
    {
        if (run.Phase != BeachRunPhase.Revive || AdPlaceholderOpen || CrystalConfirmationOpen) return;
        run.Fail();
        rewards.BeginRun();
        if (adventure != null)
        {
            adventure.EndStage();
        }

        director.ClearEncounter();
        if (supplies != null)
        {
            supplies.StopRun();
        }

        if (chapterMission != null)
        {
            chapterMission.End();
        }

        if (ads != null)
        {
            ads.Cancel();
        }

        Present();
    }

    private void FailEscort(string reason)
    {
        SaveCheckpoint();
        run.Fail();
        combat.CancelActions();
        rewards.BeginRun();
        if (adventure != null)
        {
            adventure.EndStage();
        }

        chapterMission.End();
        director.ClearEncounter();
        if (supplies != null)
        {
            supplies.StopRun();
        }

        if (ads != null)
        {
            ads.Cancel();
        }

        Present();
        view.ShowMissionFailure(reason);
    }

    public void Pause()
    {
        if (!run.Pause()) return;
        combat.SuspendShooting();
        SaveCheckpoint();
        Present();
    }

    public void OpenControls()
    {
        if (run.Phase != BeachRunPhase.Paused || view.ControlsEditor == null || healthRecoveryOpen || AdPlaceholderOpen || CrystalConfirmationOpen)
        {
            return;
        }

        view.ControlsEditor.Open(profile, ApplyControlSettings);
    }

    private void HandleBack()
    {
        if (CrystalConfirmationOpen)
        {
            view.CloseCrystalConfirmation();
        }
        else if (view.ControlsEditor != null && view.ControlsEditor.IsOpen)
        {
            view.ControlsEditor.Close();
        }
        else if (AdPlaceholderOpen)
        {
            CloseAd();
        }
        else if (healthRecoveryOpen)
        {
            DismissHealthRecovery();
        }
        else if (run.Phase == BeachRunPhase.Combat)
        {
            Pause();
        }
        else if (run.Phase == BeachRunPhase.Paused)
        {
            Resume();
        }
        else if (run.Phase == BeachRunPhase.Supply)
        {
            SkipSupply();
        }
    }

    private void ApplyControlSettings(BeachProfile settings)
    {
        if (soundscape != null)
        {
            soundscape.ApplySettings(settings);
        }

        input.ApplySettings(settings);
        var layout = view.GetComponentInChildren<BeachControlLayout>(true);
        if (layout != null)
        {
            layout.ApplyProfile(settings);
        }
    }

    public void Resume()
    {
        if (healthRecoveryOpen || AdPlaceholderOpen || CrystalConfirmationOpen || view.ControlsEditor != null && view.ControlsEditor.IsOpen || !run.Resume())
        {
            return;
        }

        Present();
    }

    public void ReturnToMenu()
    {
        if (!initialized || AdPlaceholderOpen || CrystalConfirmationOpen) return;
        if (VictorySavePending && !SettleChapterVictory())
        {
            Present();
            return;
        }
        if (run.IsShopTrial && adventure != null && adventure.Equipment.TrainingMask != 0)
        {
            var next = progress.Copy();
            next.Loadout.RecordTraining(adventure.Equipment.TrainingMask);
            if (BeachProgressStore.Save(next))
            {
                progress.CopyFrom(next);
            }
        }

        SaveCheckpoint();
        ClearFieldRest();
        combat.CancelActions();
        if (adventure != null)
        {
            adventure.EndStage();
        }

        director.ClearEncounter();
        if (supplies != null)
        {
            supplies.StopRun();
        }

        if (chapterMission != null)
        {
            chapterMission.End();
        }

        if (practice != null)
        {
            practice.Clear();
        }

        if (ads != null)
        {
            ads.Cancel();
        }

        healthRecoveryOpen = healthRecoveryAdOpen = false;
        rewards.Cancel();
        SavePending();
        run.Menu();
        if (useStandaloneHub)
        {
            input.SetGameplayEnabled(false);
            director.SetEncounterActive(false);
            if (sceneLoader != null)
            {
                sceneLoader.ReturnToHub();
            }
            else
            {
                BeachSceneFlow.ReturnToHub();
            }
        }
        else
        {
            Present();
        }
    }

    public void BuyWeaponUpgrade()
    {
        if (run.IsTacticalPrototype) return;
        if (AdPlaceholderOpen || (run.Phase != BeachRunPhase.Menu && run.Phase != BeachRunPhase.Victory && run.Phase != BeachRunPhase.Defeat))
        {
            return;
        }

        if (progress.BuyMastery(EquippedWeapon))
        {
            if (!BeachProgressStore.Save(progress))
            {
                progress.CopyFrom(BeachProgressStore.Load());
            }
            else if (soundscape != null)
            {
                soundscape.Play(BeachAudioCue.Collect);
            }
        }

        Present();
    }

    public void ShowAdPlaceholder()
    {
        if (run.Phase != BeachRunPhase.Menu && run.Phase != BeachRunPhase.Victory && run.Phase != BeachRunPhase.Defeat) return;
        BuyWeaponUpgrade();
    }

    public bool OpenSupply()
    {
        if (IsFieldRestActive || CrystalConfirmationOpen || playerHealth.IsDead || !run.OpenSupply()) return false;
        ammoOnlySupply = combat.TotalAmmo == 0;
        combat.SuspendShooting();
        Present();
        view.ShowSupply(
            combat,
            playerHealth,
            waterRefuge,
            combat.TotalAmmo == 0 ? "备弹 +" + BeachEconomy.AmmoRefillAmount + " · " + BeachEconomy.AmmoCost + " 金币 · 当前 " + progress.Coins + " 金币" : "每次购买一项 · 当前 " + progress.Coins + " 金币 / " + progress.Crystals + " 海晶",
            ammoOnlySupply,
            progress.Coins,
            progress.Crystals
        );
        return true;
    }

    public void CollectNearbySupply()
    {
        if (run.Phase != BeachRunPhase.Combat) return;
        if (IsFieldRestActive)
        {
            InteractWithFieldRest();
            return;
        }

        if (CanHoldInteraction) return;
        if (chapterMission != null && chapterMission.TryInteract())
        {
            if (soundscape != null)
            {
                soundscape.Play(BeachAudioCue.Collect);
            }

            if (adventure != null && !chapterMission.OperationRepairing)
            {
                adventure.AwardObjectiveExperience(10);
            }

            return;
        }

        if (supplies != null)
        {
            supplies.TryCollect();
        }
    }

    public void ChooseSupply(int index)
    {
        if (run.Phase != BeachRunPhase.Supply || AdPlaceholderOpen || CrystalConfirmationOpen || index < 0 || index > 2) return;
        if (ammoOnlySupply && index != 0) return;
        if (!BeachSupplyRules.CanOffer(index, combat, playerHealth, waterRefuge)) return;
        if (!TryPay(BeachEconomy.SupplyCost(index)))
        {
            view.ShowSupply(combat, playerHealth, waterRefuge, "金币不足或保存失败 · 未扣款、未领取", ammoOnlySupply, progress.Coins, progress.Crystals);
            return;
        }

        if (index == 0)
        {
            combat.AddReserveAmmo(BeachEconomy.AmmoRefillAmount);
        }
        else if (index == 1)
        {
            playerHealth.Heal(30f);
        }
        else
        {
            waterRefuge.UnlockRecoveryForRun();
        }

        if (soundscape != null)
        {
            soundscape.Play(BeachAudioCue.Collect);
        }

        FinishSupply();
    }

    public void ReopenAmmoRefill()
    {
        if (AmmoRefillAvailable)
        {
            OpenSupply();
        }
    }

    public void RequestAmmoReward()
    {
        if (!isActiveAndEnabled || !CanRequestAmmoReward) return;
        int chapter = run.Chapter;
        int wave = run.Wave;
        int token = rewards.TryBegin(BeachRewardPlacement.AmmoRefill, BeachRewardService.UtcDay);
        if (token == 0) return;
        view.ShowRewardAd(ads, "完整观看视频 · 免费补充备弹 +" + BeachEconomy.AmmoRefillAmount);
        ads.Request(watched => CompleteAmmoReward(token, chapter, wave, watched));
    }

    private void CompleteAmmoReward(int token, int chapter, int wave, bool watched)
    {
        if (this == null || !isActiveAndEnabled || run.Phase != BeachRunPhase.Supply || !ammoOnlySupply || run.Chapter != chapter || run.Wave != wave || playerHealth == null || playerHealth.IsDead || combat == null)
        {
            return;
        }

        bool granted = rewards.Complete(
            token,
            watched,
            BeachRewardService.UtcDay,
            p => combat.TotalAmmo == 0 && combat.AddReserveAmmo(BeachEconomy.AmmoRefillAmount) > 0
        );
        if (!watched && !string.IsNullOrEmpty(ads.LastError))
        {
            view.ShowAdError(ads.LastError);
            return;
        }

        view.HideAdPlaceholder();
        if (granted)
        {
            if (soundscape != null)
            {
                soundscape.Play(BeachAudioCue.Collect);
            }

            FinishSupply();
            SaveCheckpoint();
        }
        else
        {
            view.ShowSupply(
                combat,
                playerHealth,
                waterRefuge,
                "视频未完整观看 · 未补充弹药 · 可重试或使用金币",
                ammoOnlySupply,
                progress.Coins,
                progress.Crystals
            );
        }
    }

    public bool TryRepairBoat(BeachEscortMission escort)
    {
        if (run.Phase != BeachRunPhase.Combat || escort == null || !escort.CanRepair || !TryPay(BeachEconomy.BoatRepairCost))
        {
            return false;
        }

        return escort.TryRepair();
    }

    private void FinishSupply()
    {
        if (!run.CloseSupply()) return;
        if (supplies != null)
        {
            supplies.Consume();
        }

        Present();
    }

    private bool TryPay(int cost)
    {
        if (run.IsTacticalPrototype) return true;
        var next = progress.Copy();
        if (!next.TrySpendCoins(cost) || !BeachProgressStore.Save(next)) return false;
        progress.CopyFrom(next);
        return true;
    }

    private bool TryPayCrystals(int cost)
    {
        if (run.IsTacticalPrototype) return true;
        var next = progress.Copy();
        if (!next.TrySpendCrystals(cost) || !BeachProgressStore.Save(next)) return false;
        progress.CopyFrom(next);
        return true;
    }

    public void SkipSupply()
    {
        // All three choices can be unavailable (full HP/reserve, ability already owned).
        if (!AdPlaceholderOpen && !CrystalConfirmationOpen && run.Phase == BeachRunPhase.Supply)
        {
            FinishSupply();
        }
    }

    public void CloseAd()
    {
        if (ads != null)
        {
            ads.Cancel();
        }

        rewards.Cancel();
        view.HideAdPlaceholder();
        if (healthRecoveryAdOpen)
        {
            healthRecoveryAdOpen = false;
            healthRecoveryStatus = "视频未完成 · 未恢复生命 · 可重试或关闭";
            Present();
            SaveCheckpoint();
            return;
        }

        if (energyAdOpen)
        {
            energyAdOpen = false;
            if (run.Phase == BeachRunPhase.Paused)
            {
                run.Resume();
            }

            Present();
            SaveCheckpoint();
        }

        if (run.Phase == BeachRunPhase.Supply)
        {
            view.ShowSupply(combat, playerHealth, waterRefuge, "可重新选择或暂不购买", ammoOnlySupply, progress.Coins, progress.Crystals);
        }
    }

    public void SimulateRewardAd()
    {
        if (ads != null)
        {
            ads.ConfirmAd();
        }
    }

    private bool TryOfferHealthRecovery()
    {
        if (IsFieldRestActive || !initialized || run.IsTacticalPrototype || healthRecoveryOpen || AdPlaceholderOpen || playerHealth == null || playerHealth.IsDead || !healthRecovery.TryOffer(run.Phase == BeachRunPhase.Combat, run.Wave, playerHealth.CurrentHealth))
        {
            return false;
        }

        healthRecoveryOpen = true;
        healthRecoveryAdOpen = false;
        healthRecoveryStatus = "";
        Pause();
        SaveCheckpoint();
        return true;
    }

    public void DismissHealthRecovery()
    {
        if (!healthRecoveryOpen || AdPlaceholderOpen || healthRecoveryAdOpen) return;
        healthRecoveryOpen = false;
        healthRecoveryStatus = "";
        if (run.Phase == BeachRunPhase.Paused)
        {
            run.Resume();
        }

        Present();
        SaveCheckpoint();
    }

    public void RequestHealthRecovery()
    {
        if (!isActiveAndEnabled || !CanRequestHealthRecovery) return;
        int chapter = run.Chapter;
        int wave = run.Wave;
        int token = rewards.TryBegin(BeachRewardPlacement.HealthRecovery, BeachRewardService.UtcDay);
        if (token == 0) return;
        healthRecoveryAdOpen = true;
        view.ShowRewardAd(ads, "完整观看视频 · 恢复至满血 · 每阶段一次");
        ads.Request(watched =>
        {
            if (this == null || !isActiveAndEnabled || !healthRecoveryOpen || !healthRecoveryAdOpen || run.Phase != BeachRunPhase.Paused || run.Chapter != chapter || run.Wave != wave || playerHealth == null || playerHealth.IsDead || playerHealth.CurrentHealth <= 0f)
            {
                return;
            }

            bool granted = rewards.Complete(token, watched, BeachRewardService.UtcDay, p => healthRecovery.TryHeal(wave, playerHealth));
            if (!watched && !string.IsNullOrEmpty(ads.LastError))
            {
                healthRecoveryStatus = "广告失败 · 未恢复生命 · 可重试或关闭";
                view.ShowAdError(ads.LastError);
                return;
            }

            healthRecoveryAdOpen = false;
            view.HideAdPlaceholder();
            if (granted || playerHealth.CurrentHealth >= playerHealth.MaxHealth)
            {
                healthRecoveryOpen = false;
                healthRecoveryStatus = "";
                run.Resume();
                if (granted && soundscape != null)
                {
                    soundscape.Play(BeachAudioCue.Collect);
                }
            }
            else
            {
                healthRecoveryStatus = "视频未完整观看 · 未恢复生命 · 可重试或关闭";
            }

            Present();
            SaveCheckpoint();
        });
    }

    public bool CanRefillEnergy(bool dash) => !run.IsTacticalPrototype && adventure != null && adventure.Energy.CanRefill(dash, adventure.SkillCost) && progress != null && progress.Crystals >= BeachEconomy.EnergyCrystalCost && !AdPlaceholderOpen && !CrystalConfirmationOpen;

    public void RequestEnergyRefill(bool dash)
    {
        if (run.Phase != BeachRunPhase.Combat || !CanRefillEnergy(dash)) return;
        Pause();
        energyAdOpen = true;
        view.ConfirmCrystalPurchase((dash ? "冲刺" : "角色技能") + "恢复 " + BeachAbilityEnergy.RefillUses(dash) + " 次 · 能量 +50", BeachEconomy.EnergyCrystalCost, progress.Crystals, () =>
        {
            bool granted = energyAdOpen && run.Phase == BeachRunPhase.Paused && !playerHealth.IsDead && adventure.Energy.CanRefill(dash, adventure.SkillCost) && TryPayCrystals(BeachEconomy.EnergyCrystalCost) && adventure.Energy.Refill(dash, adventure.SkillCost);
            CloseEnergyPurchase();
            if (granted && soundscape != null)
            {
                soundscape.Play(BeachAudioCue.Collect);
            }
            }, CloseEnergyPurchase);
    }

    private void CloseEnergyPurchase()
    {
        energyAdOpen = false;
        if (run.Phase == BeachRunPhase.Paused)
        {
            run.Resume();
        }

        Present();
    }

    public void RequestResultBonus()
    {
        if (run.IsTacticalPrototype || VictorySavePending) return;
        if (AdPlaceholderOpen || CrystalConfirmationOpen || run.Phase != BeachRunPhase.Victory || ads == null || !ads.CanShow) return;
        int token = rewards.TryBegin(BeachRewardPlacement.ResultBonus, BeachRewardService.UtcDay);
        if (token == 0) return;
        view.ShowRewardAd(ads, "视频 · 额外 +" + rewards.ResultBonus + " 金币（本局收益 +50%）");
        ads.Request(watched =>
        {
            bool paid = rewards.Complete(token, watched, BeachRewardService.UtcDay);
            if (!watched && !string.IsNullOrEmpty(ads.LastError))
            {
                view.ShowAdError(ads.LastError);
                return;
            }

            view.HideAdPlaceholder();
            Present();
            if (paid && soundscape != null)
            {
                soundscape.Play(BeachAudioCue.Collect);
            }
        });
    }

    private void Present()
    {
        if (adventure != null)
        {
            adventure.CancelSkillTargeting();
        }

        if (soundscape != null)
        {
            soundscape.SetPhase(run.Phase);
        }

        bool playing = run.Phase == BeachRunPhase.Combat;
        if (!playing)
        {
            CancelInteractionHold();
        }

        director.SetEncounterActive(playing && !IsFieldRestActive && !onboarding.BlocksArrivals && !run.IsShopTrial);
        if (chapterMission != null)
        {
            chapterMission.SetOperationActive(playing && !IsFieldRestActive && !onboarding.BlocksArrivals && !run.IsShopTrial);
        }

        Time.timeScale = playing ? initialTimeScale : 0f;
        input.SetGameplayEnabled(playing);
        if (!playing)
        {
            SavePending();
        }

        view.Show(run, progress, choices);
        view.UpdateAmmoRefill(AmmoRefillAvailable);
        if (playing && IsFieldRestActive) UpdateFieldRestHUD();
        if (healthRecoveryOpen && run.Phase == BeachRunPhase.Paused)
        {
            view.ShowHealthRecovery(CanRequestHealthRecovery, healthRecoveryStatus);
        }

        if (run.Phase == BeachRunPhase.Revive)
        {
            view.SetReviveOffer(
                !freeReviveUsed,
                !run.IsTacticalPrototype && !extraReviveUsed && ads != null && ads.CanShow,
                run.IsTacticalPrototype ? int.MaxValue : progress.Crystals
            );
        }

    }

    public BeachChapterCheckpoint CaptureCheckpoint()
    {
        var checkpoint = run.CaptureCheckpoint();
        checkpoint.freeReviveUsed = freeReviveUsed;
        checkpoint.extraReviveUsed = extraReviveUsed;
        checkpoint.buildRerollUsed = rewards.RerollUsed;
        checkpoint.healthRecoveryOfferedMask = healthRecovery.OfferedMask;
        checkpoint.healthRecoveryUsedMask = healthRecovery.UsedMask;
        checkpoint.buildMask = Build.Mask;
        checkpoint.pendingLevelBuilds = 0;
        if (run.Phase == BeachRunPhase.Upgrade)
        {
            checkpoint.buildChoices = new int[3];
            for (int i = 0; i < 3; i++)
            {
                checkpoint.buildChoices[i] = (int)choices[i];
            }
        }

        if (adventure != null)
        {
            checkpoint.level = adventure.Model.Level;
            checkpoint.experience = adventure.Model.Experience;
        }

        checkpoint.resourceVersion = 1;
        checkpoint.characterId = CharacterId;
        checkpoint.playerHealth = playerHealth.CurrentHealth;
        checkpoint.playerMaxHealth = playerHealth.MaxHealth;
        checkpoint.revivePending = playerHealth.IsDead;
        checkpoint.weapon = combat.EquippedWeapon;
        checkpoint.loadedAmmo = combat.CurrentAmmo;
        checkpoint.reserveAmmo = combat.ReserveAmmo;
        if (adventure != null)
        {
            adventure.CaptureResources(checkpoint);
        }

        if (waterRefuge != null)
        {
            checkpoint.recoveryUnlocked = waterRefuge.RecoveryUnlocked;
            checkpoint.recoverySpent = waterRefuge.RecoverySpent;
        }

        if (chapterMission != null)
        {
            chapterMission.CaptureOperation(checkpoint);
        }

        return checkpoint;
    }

    public void SaveResourceCheckpoint() => SaveCheckpoint();

    private void SaveCheckpoint()
    {
        // Chapter resources are session-only. Permanent unlocks and wallet transactions have their own saves.
    }

    private void SavePending()
    {
        if (!Application.isPlaying || progress == null || !initialized || run.IsTacticalPrototype) return;
        if (run.Phase == BeachRunPhase.Victory)
        {
            SettleChapterVictory();
            return;
        }

        BeachProgressStore.Save(progress);
    }

    private bool SettleChapterVictory()
    {
        if (run.Phase != BeachRunPhase.Victory || run.IsTacticalPrototype || run.IsShopTrial) return false;
        if (settledVictoryChapter == run.Chapter) return true;
        run.SealChapterRating(playerHealth != null ? playerHealth.CurrentHealth : 0f, playerHealth != null ? playerHealth.MaxHealth : 1f);
        // Completion records must follow the reward save, or a temporary failure can consume first-clear eligibility.
        if (!rewards.SettleVictory(run, profile.unlockedChapter)) return false;

        if (BeachRuntimeCapabilities.CanRecordCompletion(BeachRuntimeCapabilities.DeveloperVersion, run.Chapter, profile.unlockedChapter))
        {
            var next = progress.Copy();
            next.MigrateMilestones(profile.unlockedChapter);
            int missions = 0;
            for (int wave = 1; wave <= BeachRunModel.WaveCount; wave++)
            {
                var stage = BeachStageCatalog.Get(run.Chapter, wave);
                if (stage.Mission == BeachMissionType.Escort)
                {
                    missions |= 1;
                }

                if (stage.Mission == BeachMissionType.Secure)
                {
                    missions |= 2;
                }

                if (stage.Task != BeachTaskKind.None)
                {
                    missions |= 4;
                }
            }

            next.Loadout.RecordVictory(run.Chapter, missions);
            if (!BeachProgressStore.Save(next)) return false;
            progress.CopyFrom(next);
            profile.CompleteChapter(run.Chapter);
        }

        profile.ClearCheckpoint(run.Chapter);
        if (!BeachProfileStore.Save(profile)) return false;
        settledVictoryChapter = run.Chapter;
        return true;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused && initialized)
        {
            SaveCheckpoint();
            Pause();
            SavePending();
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused && initialized)
        {
            SaveCheckpoint();
            Pause();
            SavePending();
        }
    }

    private void OnApplicationQuit()
    {
        if (initialized)
        {
            SaveCheckpoint();
            SavePending();
        }
    }

    private void OnDisable()
    {
        CancelInteractionHold();
        ClearFieldRest();
        if (chapterMission != null)
        {
            chapterMission.SetOperationActive(false);
        }

        if (!initialized) return;
        SaveCheckpoint();
        if (adventure != null)
        {
            adventure.EndStage();
        }

        run.Pause();
        if (director != null)
        {
            director.EncounterCleared -= OnEncounterCleared;
            director.StageContractCleared -= GrantStageContractReward;
            director.SetEncounterActive(false);
        }

        if (playerHealth != null)
        {
            playerHealth.OnDeath -= OnPlayerDied;
        }

        if (combat != null)
        {
            combat.SuspendShooting();
        }

        if (input != null)
        {
            input.SetGameplayEnabled(false);
        }

        if (ads != null)
        {
            ads.Cancel();
        }

        rewards.Cancel();
        healthRecoveryOpen = healthRecoveryAdOpen = false;
        if (chapterMission != null)
        {
            chapterMission.End();
        }

        Time.timeScale = 0f;
    }

    private void OnDestroy()
    {
        ClearFieldRest();
        if (initialized)
        {
            SavePending();
            Time.timeScale = initialTimeScale;
        }
    }
}
