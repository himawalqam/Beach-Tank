using UnityEngine;

[DefaultExecutionOrder(-200)]
public sealed class BeachRunController : MonoBehaviour
{
    [SerializeField] private PlayerController player;
    [SerializeField] private PlayerCombat combat;
    [SerializeField] private Health playerHealth;
    [SerializeField] private PlayerWaterRefuge waterRefuge;
    [SerializeField] private PlayerInputRouter input;
    [SerializeField] private CameraFollow cameraFollow;
    [SerializeField] private EnemyDirector director;
    [SerializeField] private BeachRunUI view;
    [SerializeField] private BeachSupplyDirector supplies;
    [SerializeField] private BeachRewardedAds ads;
    [SerializeField] private BeachCharacterCatalog characters;
    [SerializeField] private CombatHUD combatHud;
    [SerializeField] private UIManager healthHud;
    private BeachChapterMission chapterMission;
    private readonly BeachRunModel run = new BeachRunModel();
    private readonly BeachUpgrade[] choices = new BeachUpgrade[3];
    private readonly System.Random random = new System.Random();
    private readonly BeachAmmoInvitation ammoInvitation = new BeachAmmoInvitation();
    private BeachProgress progress;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private float initialTimeScale = 1f;
    private bool initialized;
    private bool started;
    [SerializeField] private bool useStandaloneHub = true;
    private int selectedChapter;
    private BeachProfile profile;
    private int lastLiving = -1, lastPending = -1;
    private bool lastWet;
    private float nextHudRefresh;
    private float reviveRemaining;
    private bool ammoOnlySupply;
    public BeachRunModel Run => run;
    public BeachProgress Progress => progress;
    public bool AdPlaceholderOpen => view != null && view.AdPlaceholderOpen;

    private void Awake()
    {
        profile = BeachProfileStore.Load();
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
        progress = BeachProgressStore.Load();
        director.UseEncounterControl();
        chapterMission = GetComponent<BeachChapterMission>();
        if (chapterMission == null) chapterMission = gameObject.AddComponent<BeachChapterMission>();
        chapterMission.Configure(director, player.transform, playerHealth, waterRefuge, combat);
        input.SetGameplayEnabled(false);
        initialized = true;
    }

    private void BindSelectedCharacter()
    {
        if (characters == null || player == null || view == null || director == null || cameraFollow == null) return;
        var entry = characters.Find(profile.selectedCharacter);
        if (entry == null || entry.isDefault || !entry.Available || !profile.unlockedCharacters.Contains(entry.id)) return;
        var old = player.gameObject; var oldRefuge = old.GetComponent<PlayerWaterRefuge>();
        var crosshair = old.GetComponent<PlayerCombat>().Crosshair;
        var avatar = Instantiate(entry.playerPrefab, old.transform.position, old.transform.rotation);
        avatar.tag = old.tag; avatar.layer = old.layer;
        player = avatar.GetComponent<PlayerController>(); combat = avatar.GetComponent<PlayerCombat>();
        playerHealth = avatar.GetComponent<Health>(); input = avatar.GetComponent<PlayerInputRouter>(); waterRefuge = avatar.GetComponent<PlayerWaterRefuge>();
        player.BindInput(input); combat.BindInput(input); cameraFollow.BindPlayer(avatar.transform, input);
        combat.BindCrosshair(crosshair);
        waterRefuge.BindEnvironment(oldRefuge.WaterZone, oldRefuge.Arena); director.BindPlayer(avatar.transform);
        if (supplies != null) supplies.BindPlayer(player, combat);
        if (combatHud != null) combatHud.BindPlayer(combat);
        if (healthHud != null) healthHud.BindPlayer(playerHealth, combat, waterRefuge);
        foreach (var control in view.GetComponentsInChildren<BeachTouchControl>(true)) control.BindInput(input);
        old.SetActive(false); if (Application.isPlaying) Destroy(old); else DestroyImmediate(old);
    }

    private void OnEnable()
    {
        if (!initialized) return;
        director.EncounterCleared += OnEncounterCleared;
        playerHealth.OnDeath += OnPlayerDied;
        if (started) Present();
    }

    private void Start()
    {
        if (!initialized) return;
        view.Bind(this);
        started = true;
        int chapter;
        if (BeachSceneFlow.Consume(out chapter)) { selectedChapter = chapter; StartRun(); }
        else
        {
            Present();
            if (useStandaloneHub) { view.gameObject.SetActive(false); BeachSceneFlow.ReturnToHub(); }
            else selectedChapter = 1;
        }
    }

    private void Update()
    {
        if (!initialized) return;
        if (run.Phase == BeachRunPhase.Revive)
        {
            // The 15 seconds are a decision window; an explicitly started ad pauses it.
            if (!AdPlaceholderOpen) reviveRemaining = Mathf.Max(0f, reviveRemaining - Time.unscaledDeltaTime);
            if (reviveRemaining <= 0f) { DeclineRevive(); return; }
            view.UpdateRevive(reviveRemaining);
        }
        if (run.Phase == BeachRunPhase.Combat && chapterMission != null) chapterMission.Tick(Time.deltaTime);
        if (run.Phase == BeachRunPhase.Combat && chapterMission != null && !string.IsNullOrEmpty(chapterMission.FailureReason))
        { FailEscort(chapterMission.FailureReason); return; }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (AdPlaceholderOpen) CloseAd();
            else if (run.Phase == BeachRunPhase.Combat) Pause();
            else if (run.Phase == BeachRunPhase.Paused) Resume();
            else if (run.Phase == BeachRunPhase.Supply) SkipSupply();
        }
        if (run.Phase != BeachRunPhase.Combat) return;
        if (Input.GetKeyDown(KeyCode.E)) CollectNearbySupply();
        if (run.Phase != BeachRunPhase.Combat) return;
        if (ammoInvitation.TryInvite(true, combat.TotalAmmo)) { OpenSupply(); return; }
        bool wet = waterRefuge != null && waterRefuge.IsInWater;
        if (lastLiving != director.LivingCount || lastPending != director.PendingCount || lastWet != wet || Time.unscaledTime >= nextHudRefresh)
        {
            nextHudRefresh = Time.unscaledTime + 0.3f;
            lastLiving = director.LivingCount; lastPending = director.PendingCount; lastWet = wet;
            view.UpdateEncounter(run, chapterMission != null ? chapterMission.ObjectiveStatus : "清除敌人",
                chapterMission != null ? chapterMission.ObjectivePosition : Vector3.zero,
                chapterMission != null && chapterMission.HasObjectiveMarker,
                lastLiving, lastPending, wet && director.PendingLand > 0,
                director.GetNearestLivingEnemy(), player.transform, cameraFollow != null ? cameraFollow.PlanarRotation : player.transform.rotation);
            view.UpdateSupplyHint(supplies, player.transform, waterRefuge,
                cameraFollow != null ? cameraFollow.PlanarRotation : player.transform.rotation);
            view.UpdateInteraction(chapterMission != null ? chapterMission.NearbyProp : null, supplies, chapterMission != null ? chapterMission.Escort : null);
            view.UpdateBoss(director.ActiveBoss);
            view.UpdateEscort(chapterMission != null ? chapterMission.Escort : null);
        }
    }

    public void StartRun()
    {
        if (!initialized || AdPlaceholderOpen || run.Phase == BeachRunPhase.Combat || run.Phase == BeachRunPhase.Upgrade || run.Phase == BeachRunPhase.Supply || run.Phase == BeachRunPhase.Revive) return;
        if (selectedChapter < 1 || selectedChapter > BeachChapterCatalog.ChapterCount) return;
        if (ads != null) ads.Cancel();
        if (chapterMission != null) chapterMission.End();
        director.ClearEncounter();
        run.Begin(selectedChapter);
        ammoInvitation.Reset();
        combat.CancelActions();
        combat.ResetFireMode();
        combat.ResetAmmoForRun();
        playerHealth.ResetHealth();
        player.ResetForRun(startPosition, startRotation);
        if (waterRefuge != null) waterRefuge.ResetForRun();
        if (cameraFollow != null) cameraFollow.ResetForRun();
        if (supplies != null) supplies.BeginRun();
        StartWave();
    }

    private void StartWave()
    {
        combat.ApplyRunStats(run, progress.WeaponLevel);
        player.SetRunMovementBonus(run.Level(BeachUpgrade.Movement));
        lastLiving = lastPending = -1;
        if (chapterMission != null) chapterMission.Begin(run.Chapter, run.Wave);
        Present();
        director.SetChapter(run.Chapter);
        director.BeginEncounter(run.LandCount, run.WaterCount, run.BossTier);
    }

    private void OnEncounterCleared()
    {
        if (run.Phase != BeachRunPhase.Combat) return;
        if (playerHealth.IsDead) { OnPlayerDied(); return; }
        if (chapterMission != null && !chapterMission.ObjectiveComplete)
        {
            int reinforcements = Mathf.Clamp(2 + run.Chapter / 8 + run.Wave, 2, 7);
            director.BeginEncounter(reinforcements, chapterMission.Escort != null ? 2 : run.Wave == 2 ? 1 : 0);
            return;
        }
        int reward = run.ClearWave();
        if (reward == 0) return;
        if (chapterMission != null) chapterMission.End();
        progress.AddCoins(reward);
        BeachProgressStore.Save(progress);
        if (run.Phase == BeachRunPhase.Victory) { profile.CompleteChapter(run.Chapter); BeachProfileStore.Save(profile); }
        combat.CancelActions();
        director.ClearEncounter();
        if (run.Phase == BeachRunPhase.Victory && supplies != null) supplies.StopRun();
        if (run.Phase == BeachRunPhase.Upgrade) run.GetChoices(choices, random);
        Present();
    }

    public void ChooseUpgrade(int index)
    {
        if (AdPlaceholderOpen || run.Phase != BeachRunPhase.Upgrade || index < 0 || index >= choices.Length) return;
        BeachUpgrade choice = choices[index];
        if (run.Choose(choice)) StartWave();
    }
    public void SkipUpgrade() { if (!AdPlaceholderOpen && run.SkipUpgrade()) StartWave(); }

    private void OnPlayerDied()
    {
        if (!run.OpenRevive()) return;
        combat.CancelActions();
        if (ads != null) ads.Cancel();
        reviveRemaining = 15f;
        Present();
        view.UpdateRevive(reviveRemaining);
    }
    public void RequestRevive()
    {
        if (run.Phase != BeachRunPhase.Revive || AdPlaceholderOpen || reviveRemaining <= 0f || ads == null) return;
        view.ShowRewardAd();
        ads.Request(watched =>
        {
            if (run.Phase != BeachRunPhase.Revive) return;
            view.HideAdPlaceholder();
            if (!watched) { view.UpdateRevive(reviveRemaining, "广告未完成 · 可重试或放弃"); return; }
            if (!playerHealth.Revive(50f) || !run.Revive()) return;
            player.ResetForRun(player.transform.position, player.transform.rotation);
            player.SetRunMovementBonus(run.Level(BeachUpgrade.Movement));
            lastLiving = lastPending = -1;
            Present();
        });
    }
    public void DeclineRevive()
    {
        if (run.Phase != BeachRunPhase.Revive || AdPlaceholderOpen) return;
        run.Fail();
        director.ClearEncounter();
        if (supplies != null) supplies.StopRun();
        if (chapterMission != null) chapterMission.End();
        if (ads != null) ads.Cancel();
        Present();
    }
    private void FailEscort(string reason)
    {
        run.Fail(); combat.CancelActions();
        chapterMission.End(); director.ClearEncounter();
        if (supplies != null) supplies.StopRun();
        if (ads != null) ads.Cancel();
        Present(); view.ShowMissionFailure(reason);
    }

    public void Pause()
    {
        if (!run.Pause()) return;
        combat.SuspendShooting();
        Present();
    }

    public void Resume()
    {
        if (AdPlaceholderOpen || !run.Resume()) return;
        Present();
    }

    public void ReturnToMenu()
    {
        if (!initialized || AdPlaceholderOpen) return;
        combat.CancelActions();
        director.ClearEncounter();
        if (supplies != null) supplies.StopRun();
        if (chapterMission != null) chapterMission.End();
        if (ads != null) ads.Cancel();
        run.Menu();
        if (useStandaloneHub) BeachSceneFlow.ReturnToHub(); else Present();
    }

    public void BuyWeaponUpgrade()
    {
        if (AdPlaceholderOpen || (run.Phase != BeachRunPhase.Menu && run.Phase != BeachRunPhase.Victory && run.Phase != BeachRunPhase.Defeat)) return;
        if (ads == null || progress.WeaponLevel >= BeachProgress.MaxWeaponLevel) return;
        view.ShowRewardAd();
        ads.Request(watched => { view.HideAdPlaceholder(); if (watched && progress.GrantRewardedUpgrade()) BeachProgressStore.Save(progress); Present(); });
    }

    public void ShowAdPlaceholder()
    {
        if (run.Phase != BeachRunPhase.Menu && run.Phase != BeachRunPhase.Victory && run.Phase != BeachRunPhase.Defeat) return;
        BuyWeaponUpgrade();
    }

    public bool OpenSupply()
    {
        if (playerHealth.IsDead || !run.OpenSupply()) return false;
        ammoOnlySupply = combat.TotalAmmo == 0;
        combat.SuspendShooting();
        Present();
        view.ShowSupply(combat, playerHealth, waterRefuge, combat.TotalAmmo == 0
            ? "要加子弹吗？观看广告补充 60 备弹"
            : "已到达补给光束 · 点击观看广告才领取 · 也可暂不领取", ammoOnlySupply);
        return true;
    }
    public void CollectNearbySupply()
    {
        if (run.Phase != BeachRunPhase.Combat) return;
        if (chapterMission != null && chapterMission.TryInteract()) return;
        if (supplies != null) supplies.TryCollect();
    }
    public void ChooseSupply(int index)
    {
        if (run.Phase != BeachRunPhase.Supply || AdPlaceholderOpen || index < 0 || index > 2) return;
        if (ammoOnlySupply && index != 0) return;
        if (ads == null || !BeachSupplyRules.CanOffer(index, combat, playerHealth, waterRefuge)) return;
        view.ShowRewardAd();
        ads.Request(watched =>
        {
            if (run.Phase != BeachRunPhase.Supply) return;
            view.HideAdPlaceholder();
            if (watched && BeachSupplyRules.CanOffer(index, combat, playerHealth, waterRefuge))
            {
                if (index == 0) combat.AddReserveAmmo(60);
                else if (index == 1) playerHealth.Heal(30f);
                else waterRefuge.UnlockRecoveryForRun();
                FinishSupply();
            }
            else view.ShowSupply(combat, playerHealth, waterRefuge, "广告未完成 · 未发奖励 · 可以暂不领取", ammoOnlySupply);
        });
    }
    private void FinishSupply()
    {
        if (!run.CloseSupply()) return;
        if (supplies != null) supplies.Consume();
        Present();
    }
    public void SkipSupply()
    {
        // All three choices can be unavailable (full HP/reserve, ability already owned).
        if (!AdPlaceholderOpen && run.Phase == BeachRunPhase.Supply) FinishSupply();
    }
    public void CloseAd()
    {
        if (ads != null) ads.Cancel();
        view.HideAdPlaceholder();
        if (run.Phase == BeachRunPhase.Supply)
            view.ShowSupply(combat, playerHealth, waterRefuge, "未获得奖励 · 可重新选择或暂不领取", ammoOnlySupply);
    }
    public void SimulateRewardAd() { if (ads != null) ads.SimulateCompleted(); }

    private void Present()
    {
        bool playing = run.Phase == BeachRunPhase.Combat;
        director.SetEncounterActive(playing);
        Time.timeScale = playing ? initialTimeScale : 0f;
        input.SetGameplayEnabled(playing);
        view.Show(run, progress, choices);
    }

    private void SavePending() { if (progress != null && initialized) BeachProgressStore.Save(progress); }
    private void OnApplicationPause(bool paused) { if (paused && initialized) { Pause(); SavePending(); } }
    private void OnApplicationFocus(bool focused) { if (!focused && initialized) { Pause(); SavePending(); } }
    private void OnDisable()
    {
        if (!initialized) return;
        run.Pause();
        if (director != null) { director.EncounterCleared -= OnEncounterCleared; director.SetEncounterActive(false); }
        if (playerHealth != null) playerHealth.OnDeath -= OnPlayerDied;
        if (combat != null) combat.SuspendShooting();
        if (input != null) input.SetGameplayEnabled(false);
        if (ads != null) ads.Cancel();
        if (chapterMission != null) chapterMission.End();
        Time.timeScale = 0f;
    }
    private void OnDestroy() { if (initialized) Time.timeScale = initialTimeScale; }
}
