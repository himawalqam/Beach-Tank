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
    private readonly BeachRunModel run = new BeachRunModel();
    private readonly BeachUpgrade[] choices = new BeachUpgrade[3];
    private readonly System.Random random = new System.Random();
    private BeachProgress progress;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private float initialTimeScale = 1f;
    private bool initialized;
    private bool started;
    private int lastLiving = -1, lastPending = -1;
    private bool lastWet;
    private float nextHudRefresh;
    public BeachRunModel Run => run;
    public BeachProgress Progress => progress;
    public bool AdPlaceholderOpen => view != null && view.AdPlaceholderOpen;

    private void Awake()
    {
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
        input.SetGameplayEnabled(false);
        initialized = true;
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
        Present();
    }

    private void Update()
    {
        if (!initialized) return;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (AdPlaceholderOpen) CloseAd();
            else if (run.Phase == BeachRunPhase.Combat) Pause();
            else if (run.Phase == BeachRunPhase.Paused) Resume();
            else if (run.Phase == BeachRunPhase.Supply) SkipSupply();
        }
        if (run.Phase != BeachRunPhase.Combat) return;
        bool wet = waterRefuge != null && waterRefuge.IsInWater;
        if (lastLiving != director.LivingCount || lastPending != director.PendingCount || lastWet != wet || Time.unscaledTime >= nextHudRefresh)
        {
            nextHudRefresh = Time.unscaledTime + 0.3f;
            lastLiving = director.LivingCount; lastPending = director.PendingCount; lastWet = wet;
            view.UpdateEncounter(run, lastLiving, lastPending, wet && director.PendingLand > 0,
                director.GetNearestLivingEnemy(), player.transform, cameraFollow != null ? cameraFollow.PlanarRotation : player.transform.rotation);
            view.UpdateSupplyHint(supplies, player.transform, waterRefuge,
                cameraFollow != null ? cameraFollow.PlanarRotation : player.transform.rotation);
        }
    }

    public void StartRun()
    {
        if (!initialized || AdPlaceholderOpen || run.Phase == BeachRunPhase.Combat || run.Phase == BeachRunPhase.Upgrade || run.Phase == BeachRunPhase.Supply) return;
        if (ads != null) ads.Cancel();
        director.ClearEncounter();
        run.Begin();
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
        Present();
        director.BeginEncounter(run.LandCount, run.WaterCount);
    }

    private void OnEncounterCleared()
    {
        if (playerHealth.IsDead) { OnPlayerDied(); return; }
        int reward = run.ClearWave();
        if (reward == 0) return;
        progress.AddCoins(reward);
        BeachProgressStore.Save(progress);
        combat.CancelActions();
        director.ClearEncounter();
        if (run.Phase == BeachRunPhase.Victory && supplies != null) supplies.StopRun();
        if (run.Phase == BeachRunPhase.Upgrade) run.GetChoices(choices, random);
        Present();
    }

    public void ChooseUpgrade(int index)
    {
        if (AdPlaceholderOpen || index < 0 || index >= choices.Length || !run.Choose(choices[index])) return;
        StartWave();
    }

    private void OnPlayerDied()
    {
        if (run.Phase != BeachRunPhase.Combat && run.Phase != BeachRunPhase.Paused && run.Phase != BeachRunPhase.Supply) return;
        run.Fail();
        combat.CancelActions();
        director.ClearEncounter();
        if (supplies != null) supplies.StopRun();
        if (ads != null) ads.Cancel();
        Present();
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
        if (ads != null) ads.Cancel();
        run.Menu();
        Present();
    }

    public void BuyWeaponUpgrade()
    {
        if (AdPlaceholderOpen || (run.Phase != BeachRunPhase.Menu && run.Phase != BeachRunPhase.Victory && run.Phase != BeachRunPhase.Defeat)) return;
        if (progress.BuyUpgrade()) BeachProgressStore.Save(progress);
        Present();
    }

    public void ShowAdPlaceholder()
    {
        if (run.Phase != BeachRunPhase.Menu && run.Phase != BeachRunPhase.Victory && run.Phase != BeachRunPhase.Defeat) return;
        view.ShowAdPlaceholder(); // No SDK, no timers, no currency or fake completed-ad callback.
    }

    public bool OpenSupply()
    {
        if (playerHealth.IsDead || !run.OpenSupply()) return false;
        combat.SuspendShooting();
        Present();
        view.ShowSupply(combat, playerHealth, waterRefuge, "免费补给或本局广告能力 · 选一项继续战斗");
        return true;
    }
    public void ChooseSupply(int index)
    {
        if (run.Phase != BeachRunPhase.Supply || AdPlaceholderOpen || index < 0 || index > 2) return;
        if (index == (int)BeachSupply.Ammo)
        { if (combat.AddReserveAmmo(60) == 0) return; FinishSupply(); }
        else if (index == (int)BeachSupply.Healing)
        { if (playerHealth.Heal(30f) <= 0) return; FinishSupply(); }
        else
        {
            if (waterRefuge == null || waterRefuge.RecoveryUnlocked || ads == null) return;
            view.ShowRewardAd();
            ads.Request(watched =>
            {
                if (run.Phase != BeachRunPhase.Supply) return;
                view.HideAdPlaceholder();
                if (watched && waterRefuge.UnlockRecoveryForRun()) FinishSupply();
                else view.ShowSupply(combat, playerHealth, waterRefuge, "广告未完成或暂不可用 · 可以选择免费补给");
            });
        }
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
            view.ShowSupply(combat, playerHealth, waterRefuge, "未获得广告能力 · 请选择一项补给");
    }
    public void SimulateRewardAd() { if (run.Phase == BeachRunPhase.Supply && ads != null) ads.SimulateCompleted(); }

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
        Time.timeScale = 0f;
    }
    private void OnDestroy() { if (initialized) Time.timeScale = initialTimeScale; }
}
