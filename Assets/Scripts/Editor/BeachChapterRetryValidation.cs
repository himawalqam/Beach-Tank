using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Actual fresh chapter retries, crystal confirmations and paid revivals with isolated in-memory saves.
/// </summary>
public static class BeachChapterRetryValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Hidden).SetValue(owner, value);

    private static void Invoke(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, args);

    private static void Check(bool condition, string label, List<string> log)
    {
        if (!condition) throw new InvalidOperationException(label);
        log.Add("PASS " + label);
    }

    private static string[] SaveSnapshots() => new[] {
        BeachSaveRepository.Key,
        BeachSaveRepository.BackupKey,
        BeachProfileRepository.Key,
        BeachProfileRepository.BackupKey
    }.Select(key => PlayerPrefs.HasKey(key) ? "present:" + PlayerPrefs.GetString(key) : "missing").ToArray();

    [MenuItem("Tools/Beach Game/Validate Free Chapter Retry")]
    private static void Menu() => Debug.Log(Run());

    public static string Run()
    {
        return ValidateFreshChapters();
    }

    public static string CoinPresentation()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        return BeachValidationStorageScope.Run(() =>
        {
            var log = new List<string>();
            using (var fixture = new BeachPhoneUIValidation.Fixture(false))
            {
                var view = fixture.Root.GetComponent<BeachRunUI>();
                var fields = new SerializedObject(view);
                var wallet = (TMPro.TextMeshProUGUI)fields.FindProperty("walletLabel").objectReferenceValue;
                var detail = (TMPro.TextMeshProUGUI)fields.FindProperty("resultDetail").objectReferenceValue;
                var revive = (TMPro.TextMeshProUGUI)fields.FindProperty("reviveDetail").objectReferenceValue;
                var restart = (UnityEngine.UI.Button)fields.FindProperty("restartButton").objectReferenceValue;
                foreach (var size in new[] {
                    new Vector2Int(960, 540),
                    new Vector2Int(1600, 900),
                    new Vector2Int(2400, 1080),
                    new Vector2Int(1440, 1080)
                })
                {
                    fixture.Resize(size.x, size.y, new Rect(24, 12, size.x - 60, size.y - 12));
                    var bank = new BeachProgress(317, crystals: 2);
                    var run = new BeachRunModel();
                    var cards = new BeachBuild[3];
                    run.Begin(2);
                    view.Show(run, bank, cards);
                    Check(wallet.text == "金币 317", "Initial balance " + size, log);
                    run.AddKillReward(10);
                    view.UpdateEncounter(run, 0, 0, false);
                    Check(
                        wallet.text == "金币 327\n本局 +10" && bank.Coins == 317,
                        "Kill income updates the live HUD without saving it " + size,
                        log
                    );
                    run.AddKillReward(7);
                    view.UpdateEncounter(run, 0, 0, false);
                    Check(wallet.text == "金币 334\n本局 +17", "Repeated income updates without reopening the UI " + size, log);
                    run.Pause();
                    view.Show(run, bank, cards);
                    Check(wallet.text.Contains("金币 334"), "Pause keeps pending income visible " + size, log);
                    run.Resume();
                    run.OpenRevive();
                    view.Show(run, bank, cards);
                    view.SetReviveOffer(true, true, 2);
                    fixture.Layout();
                    Check(
                        wallet.text == "金币 317" && run.EarnedCoins == 17,
                        "Death restores the displayed balance while revival can preserve the run " + size,
                        log
                    );
                    Check(
                        revive.text.Contains("任务失败") && revive.text.Contains("本局获得的金币不予结算"),
                        "Death panel explains lost income " + size,
                        log
                    );
                    revive.ForceMeshUpdate();
                    Check(!revive.isTextOverflowing, "Death message fits " + size, log);
                    run.Revive();
                    view.Show(run, bank, cards);
                    Check(wallet.text == "金币 334\n本局 +17", "Reviving returns the pending income display " + size, log);
                    run.Fail();
                    view.Show(run, bank, cards);
                    fixture.Layout();
                    Check(
                        wallet.text == "金币 317" && bank.Coins == 317 && run.EarnedCoins == 0,
                        "Failure discards income and restores balance " + size,
                        log
                    );
                    Check(
                        detail.text.Contains("本局获得的金币不予结算") && detail.text.Contains("金币余额已恢复为 317"),
                        "Result panel explains failure and restored balance " + size,
                        log
                    );
                    Check(
                        restart.GetComponentInChildren<TMPro.TextMeshProUGUI>().text == "重新挑战本章",
                        "Retry button has no free wording " + size,
                        log
                    );
                    detail.ForceMeshUpdate();
                    Check(!detail.isTextOverflowing, "Failure detail fits " + size, log);
                    view.ShowMissionFailure("船只被摧毁");
                    fixture.Layout();
                    detail.ForceMeshUpdate();
                    Check(
                        detail.text.Contains("船只被摧毁") && detail.text.Contains("本局获得的金币不予结算") && !detail.isTextOverflowing,
                        "Mission failure retains the income explanation " + size,
                        log
                    );
                    run.Begin(2);
                    run.AddKillReward(23);
                    view.Show(run, bank, cards);
                    wallet.ForceMeshUpdate();
                    Check(!wallet.isTextOverflowing, "Two-line wallet fits " + size, log);
                    run.Menu();
                    view.Show(run, bank, cards);
                    Check(wallet.text == "金币 317" && bank.Coins == 317, "Incomplete exit restores the original balance " + size, log);
                    run.Begin(2);
                    run.AddKillReward(23);
                    run.ClearWave();
                    view.Show(run, bank, cards);
                    Check(wallet.text.Contains("金币 " + (317 + run.EarnedCoins)), "Stage income remains visible " + size, log);
                    run.CompleteBuild();
                    run.ClearWave();
                    run.CompleteBuild();
                    run.ClearWave();
                    int earned = run.EarnedCoins;
                    var rewards = new BeachRewardService(bank, p => true);
                    Check(rewards.SettleVictory(run), "Successful chapter settles income " + size, log);
                    view.Show(run, bank, cards);
                    Check(wallet.text == "金币 " + (317 + earned), "Success keeps income without displaying it twice " + size, log);
                    rewards.SettleVictory(run);
                    view.Show(run, bank, cards);
                    Check(bank.Coins == 317 + earned, "Repeated result display does not duplicate coins " + size, log);
                }
            }

            return log.Count + " live coin HUD/failure/retry text checks passed; Edit Mode.\n" + string.Join("\n", log);
        });
    }

    public static string HubTransactions()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var snapshots = SaveSnapshots();
        bool development = EditorUserBuildSettings.development;
        var log = new List<string>();
        using (new BeachValidationStorageScope())
        {
            var memory = new BeachEconomyValidation.Memory();
            memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile { unlockedChapter = 25, tutorialCompleted = true });
            memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins: 100, crystals: 30));
            BeachPlatformStorage.EditorValidationStorage = memory;
            EditorUserBuildSettings.development = false;
            try
            {
                using (var fixture = new BeachPhoneUIValidation.Fixture(true))
                {
                    var menu = fixture.Root.GetComponent<BeachMainMenu>();
                    Invoke(menu, "Start");
                    Invoke(fixture.Root.GetComponent<BeachShopUI>(), "Start");
                    var confirmation = Get<BeachCrystalConfirmation>(menu, "crystalConfirmation");
                    int crystals = menu.Progress.Crystals;
                    bool completed = false;
                    menu.RequestPurchaseWeapon(1, success => completed = success);
                    Check(
                        menu.CrystalConfirmationOpen && !completed && menu.Progress.Crystals == crystals,
                        "Weapon unlock waits for confirmation",
                        log
                    );
                    confirmation.Close();
                    Check(
                        !menu.Progress.OwnsWeapon(1) && menu.Progress.Crystals == crystals,
                        "Cancelled weapon unlock spends nothing",
                        log
                    );
                    menu.RequestPurchaseWeapon(1, success => completed = success);
                    confirmation.Confirm();
                    confirmation.Confirm();
                    Check(
                        completed && menu.Progress.OwnsWeapon(1) && menu.Progress.Crystals == crystals - BeachWeaponCatalog.Cost(1),
                        "Confirmed weapon unlock charges exactly once",
                        log
                    );
                    crystals = menu.Progress.Crystals;
                    menu.RequestPurchaseCharacter(3, success => completed = success);
                    Check(
                        menu.CrystalConfirmationOpen && menu.Progress.Crystals == crystals,
                        "Character unlock waits for confirmation",
                        log
                    );
                    confirmation.Close();
                    Check(
                        !menu.Progress.OwnsCharacter(3) && menu.Progress.Crystals == crystals,
                        "Cancelled character unlock spends nothing",
                        log
                    );
                    menu.RequestPurchaseCharacter(3, success => completed = success);
                    confirmation.Confirm();
                    Check(
                        menu.Progress.OwnsCharacter(3) && menu.Progress.Crystals == crystals - BeachEconomy.CharacterCost(3),
                        "Confirmed character unlock charges its actual cost",
                        log
                    );
                    var chapterMenu = fixture.Root.GetComponentInChildren<BeachChapterMenu>(true);
                    foreach (var size in new[] {
                        new Vector2Int(960, 540),
                        new Vector2Int(1600, 900),
                        new Vector2Int(2400, 1080),
                        new Vector2Int(1440, 1080)
                    })
                    {
                        fixture.Resize(size.x, size.y, new Rect(24, 12, size.x - 60, size.y - 12));
                        chapterMenu.Open(25, 12, null);
                        fixture.Layout();
                        var detail = Get<TMPro.TextMeshProUGUI>(chapterMenu, "detailLabel");
                        Check(
                            !detail.text.Contains(chapterMenu.Find(12).description) && detail.text.Contains("通关后"),
                            "Chapter selection shows only key information " + size,
                            log
                        );
                        chapterMenu.Close();
                        menu.RequestPurchaseWeapon(2, success => completed = success);
                        fixture.Layout();
                        var panel = Get<GameObject>(confirmation, "panel");
                        var card = panel.transform.Find("Card") as RectTransform;
                        var bounds = fixture.Pixels(card);
                        Check(
                            bounds.xMin >= 0 && bounds.xMax <= size.x && bounds.yMin >= 0 && bounds.yMax <= size.y,
                            "Crystal dialog fits the screen " + size,
                            log
                        );
                        foreach (var label in panel.GetComponentsInChildren<TMPro.TextMeshProUGUI>(false))
                        {
                            label.ForceMeshUpdate();
                            Check(!label.isTextOverflowing, "Confirmation text fits " + size + " " + label.name, log);
                        }

                        fixture.Camera.Render();
                        fixture.Layout();
                        var hit = fixture.Raycast(new Vector2(2, 2));
                        Check(
                            hit != null && (hit == panel || hit.transform.IsChildOf(panel.transform)),
                            "Crystal dialog blocks background touches " + size + " hit=" + (hit == null ? "null" : hit.name) + " panel=" + fixture.Pixels((RectTransform)panel.transform),
                            log
                        );
                        confirmation.Close();
                    }
                }
            }
            finally
            {
                EditorUserBuildSettings.development = development;
            }
        }

        Check(snapshots.SequenceEqual(SaveSnapshots()), "Real saves untouched by hub purchase tests", log);
        return log.Count + " shop/character confirmation and four-size UI checks passed; Edit Mode.\n" + string.Join("\n", log);
    }

    private static string ValidateFreshChapters()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        const string path = "Assets/Scenes/SampleScene.unity";
        if (SceneManager.GetSceneByPath(path).isLoaded) throw new InvalidOperationException("Preserve the open battle scene");
        var saves = SaveSnapshots();
        var original = SceneManager.GetActiveScene();
        var random = UnityEngine.Random.state;
        float scale = Time.timeScale;
        bool development = EditorUserBuildSettings.development;
        var cursor = Cursor.lockState;
        bool cursorVisible = Cursor.visible;
        bool mouseSimulation = Input.simulateMouseWithTouches;
        var poolField = typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        var currentField = typeof(BeachChapterMission).GetField("current", BindingFlags.Static | BindingFlags.NonPublic);
        object previousPool = poolField.GetValue(null);
        object previousCurrent = currentField.GetValue(null);
        bool previousRefresh = BeachTouchHitArea.SuspendEditorRefresh;
        var log = new List<string>();
        using (new BeachValidationStorageScope())
        {
            Scene scene = default;
            BeachRunController owner = null;
            try
            {
                BeachTouchHitArea.SuspendEditorRefresh = true;
                EditorUserBuildSettings.development = false;
                var memory = new BeachEconomyValidation.Memory();
                memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile { tutorialCompleted = true, unlockedChapter = 25 });
                memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins: 317, crystals: 20, weapons: 15, characters: 4095, milestones: 31));
                BeachPlatformStorage.EditorValidationStorage = memory;
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                foreach (var root in scene.GetRootGameObjects())
                {
                    var candidate = root.GetComponentInChildren<BeachRunController>(true);
                    if (candidate != null)
                    {
                        owner = candidate;
                    }

                    var pool = root.GetComponentInChildren<ObjectPoolManager>(true);
                    if (pool != null)
                    {
                        poolField.SetValue(null, pool);
                    }
                }

                Set(owner, "useStandaloneHub", false);
                Invoke(owner, "Awake");
                var player = Get<PlayerController>(owner, "player");
                var health = player.GetComponent<Health>();
                var combat = player.GetComponent<PlayerCombat>();
                player.GetComponent<Animator>().Rebind();
                player.GetComponent<Animator>().Update(0f);
                Invoke(health, "Awake");
                Invoke(player.GetComponent<PlayerAnimation>(), "Awake");
                Invoke(player, "Awake");
                Invoke(combat, "Awake");
                Invoke(player, "Start");
                Invoke(owner, "OnEnable");
                var view = Get<BeachRunUI>(owner, "view");
                view.Bind(owner);
                var adventure = owner.GetComponent<BeachAdventure>();
                var profile = Get<BeachProfile>(owner, "profile");
                foreach (int chapter in new[] { 2, 5, 6, 8, 25 })
                {
                    owner.Run.Menu();
                    profile.PutCheckpoint(new BeachChapterCheckpoint { chapter = chapter, wave = 3, earnedCoins = 27 });
                    Set(owner, "selectedChapter", chapter);
                    Set(owner, "resumeRequested", true);
                    owner.StartRun();
                    Check(
                        owner.Run.Wave == 1 && owner.Run.Phase == BeachRunPhase.Combat && health.CurrentHealth == health.MaxHealth && combat.CurrentAmmo == combat.MaxAmmo && adventure.Energy.DashUsesRemaining == 5 && adventure.Energy.SkillUsesRemaining == 3 && owner.Run.EarnedCoins == 0,
                        "Launch ignores old chapter progress " + chapter,
                        log
                    );
                    int coins = owner.Progress.Coins;
                    adventure.RecordDefeat(false);
                    owner.Run.AddKillReward(3);
                    owner.Run.ClearWave();
                    Check(
                        owner.Progress.Coins == coins && owner.Run.EarnedCoins > 0,
                        "Kills and completed stages do not credit permanent coins " + chapter,
                        log
                    );
                    owner.Run.CompleteBuild();
                    health.RestoreChapterHealth(health.MaxHealth, 0f);
                    Invoke(owner, "OnPlayerDied");
                    owner.DeclineRevive();
                    Check(
                        owner.Run.Phase == BeachRunPhase.Defeat && owner.Run.EarnedCoins == 0 && owner.Progress.Coins == coins && owner.Rewards.TryBegin(BeachRewardPlacement.ResultBonus, BeachRewardService.UtcDay) == 0,
                        "Failed chapter awards no base or bonus coins " + chapter,
                        log
                    );
                    owner.ContinueFromResult();
                    Check(
                        owner.Run.Wave == 1 && health.CurrentHealth == health.MaxHealth && adventure.Energy.SkillUsesRemaining == 3,
                        "Free retry starts a fresh chapter " + chapter,
                        log
                    );
                    health.RestoreChapterHealth(health.MaxHealth, 0f);
                    Invoke(owner, "OnPlayerDied");
                    int crystals = owner.Progress.Crystals;
                    owner.RequestRevive();
                    Check(
                        owner.CrystalConfirmationOpen && owner.Progress.Crystals == crystals && health.IsDead,
                        "Revive waits for explicit crystal confirmation " + chapter,
                        log
                    );
                    view.CloseCrystalConfirmation();
                    Check(
                        owner.Progress.Crystals == crystals && health.IsDead,
                        "Cancelled revival does not spend crystals " + chapter,
                        log
                    );
                    owner.RequestRevive();
                    Get<BeachCrystalConfirmation>(view, "crystalConfirmation").Confirm();
                    Check(
                        owner.Run.Phase == BeachRunPhase.Combat && !health.IsDead && owner.Progress.Crystals == crystals - 2,
                        "Confirmed revival spends two crystals once " + chapter,
                        log
                    );
                }

                adventure.Energy.Restore(75, 10, false, false, 5, 3);
                int before = owner.Progress.Crystals;
                owner.RequestEnergyRefill(false);
                Check(
                    owner.CrystalConfirmationOpen && owner.Progress.Crystals == before,
                    "Skill refill opens confirmation without advertising or payment",
                    log
                );
                view.CloseCrystalConfirmation();
                Check(
                    owner.Run.Phase == BeachRunPhase.Combat && adventure.Energy.SkillUsesRemaining == 0 && owner.Progress.Crystals == before,
                    "Cancelled skill refill resumes and preserves resources",
                    log
                );
                owner.RequestEnergyRefill(false);
                Get<BeachCrystalConfirmation>(view, "crystalConfirmation").Confirm();
                Check(
                    adventure.Energy.SkillUsesRemaining == 2 && adventure.Energy.Skill == 60 && owner.Progress.Crystals == before - 1,
                    "One crystal restores two skill uses and 50 energy",
                    log
                );
                owner.RequestEnergyRefill(true);
                Get<BeachCrystalConfirmation>(view, "crystalConfirmation").Confirm();
                Check(
                    adventure.Energy.DashUsesRemaining == 3 && adventure.Energy.Dash == 100 && owner.Progress.Crystals == before - 2,
                    "One crystal restores three dash uses with capacity cap",
                    log
                );
                combat.RestoreAmmo(0, 0);
                owner.OpenSupply();
                owner.SkipSupply();
                var refill = Get<UnityEngine.UI.Button>(view, "ammoRefillButton");
                Check(
                    refill.gameObject.activeSelf && owner.AmmoRefillAvailable,
                    "Closing empty-ammo popup exposes lower-left refill button",
                    log
                );
                refill.onClick.Invoke();
                before = owner.Progress.Crystals;
                int ammoCoins = owner.Progress.Coins;
                memory.FailWrite = true;
                owner.ChooseSupply(0);
                memory.FailWrite = false;
                Check(
                    combat.TotalAmmo == 0 && owner.Progress.Coins == ammoCoins && owner.Progress.Crystals == before,
                    "Failed ammo save grants nothing and preserves both currencies",
                    log
                );
                owner.ChooseSupply(0);
                Check(
                    !owner.CrystalConfirmationOpen && combat.ReserveAmmo == 120 && owner.Progress.Coins == ammoCoins - 100 && owner.Progress.Crystals == before && !refill.gameObject.activeSelf && owner.Run.Phase == BeachRunPhase.Combat,
                    "Ammo purchase grants 120 reserve rounds for 100 coins and hides button",
                    log
                );
                foreach (int gun in new[] { 0, 1, 2, 3 })
                {
                    combat.ConfigureAdventure(gun, 1);
                    combat.ApplyRunStats(owner.Run, 0);
                    Check(combat.CurrentFireMode == BeachWeaponCatalog.Mode(gun), "Weapon has its required firing mode " + gun, log);
                }

                owner.Run.Menu();
                Set(owner, "selectedChapter", 9);
                owner.StartRun();
                var escort = owner.GetComponent<BeachChapterMission>().Escort;
                Check(escort != null, "Real escort chapter creates a repairable boat", log);
                player.transform.position = escort.transform.position;
                escort.Hull.RestoreChapterHealth(escort.Hull.MaxHealth, escort.Hull.MaxHealth - 100f);
                Set(escort, "clock", 10f);
                int boatCoins = owner.Progress.Coins;
                float hull = escort.Hull.CurrentHealth;
                memory.FailWrite = true;
                Check(
                    !owner.TryRepairBoat(escort) && owner.Progress.Coins == boatCoins && escort.Hull.CurrentHealth == hull,
                    "Failed repair save spends no coins and grants no health",
                    log
                );
                memory.FailWrite = false;
                Check(
                    owner.TryRepairBoat(escort) && owner.Progress.Coins == boatCoins - 30 && escort.Hull.CurrentHealth == hull + 60f,
                    "Repairing the actual boat costs 30 coins and restores 60 hull",
                    log
                );
                boatCoins = owner.Progress.Coins;
                Check(!owner.TryRepairBoat(escort) && owner.Progress.Coins == boatCoins, "Repair cooldown prevents duplicate charges", log);
                string ui = BeachAbilityUIValidation.Check(view, adventure, "Docs/Testing/SeaCrystalRevision-20261014/UI/");
                log.Add(ui);
                int previousCoins = owner.Progress.Coins;
                owner.Run.Menu();
                Set(owner, "selectedChapter", 2);
                owner.StartRun();
                adventure.RecordDefeat(false);
                owner.ReturnToMenu();
                Check(owner.Progress.Coins == previousCoins, "Exiting an incomplete chapter discards earned coins", log);
                Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Validation remained in Edit Mode", log);
            }
            finally
            {
                try
                {
                    if (owner != null)
                    {
                        if (owner.CrystalConfirmationOpen)
                        {
                            Get<BeachRunUI>(owner, "view").CloseCrystalConfirmation();
                        }

                        owner.ReturnToMenu();
                        Invoke(owner, "OnDisable");
                    }
                }
                finally
                {
                    if (original.IsValid() && original.isLoaded)
                    {
                        SceneManager.SetActiveScene(original);
                    }

                    if (scene.IsValid() && scene.isLoaded)
                    {
                        EditorSceneManager.CloseScene(scene, true);
                    }

                    poolField.SetValue(null, previousPool);
                    currentField.SetValue(null, previousCurrent);
                    BeachTouchHitArea.SuspendEditorRefresh = previousRefresh;
                    Time.timeScale = scale;
                    UnityEngine.Random.state = random;
                    Cursor.lockState = cursor;
                    Cursor.visible = cursorVisible;
                    Input.simulateMouseWithTouches = mouseSimulation;
                    EditorUserBuildSettings.development = development;
                }
            }
        }

        Check(saves.SequenceEqual(SaveSnapshots()), "Real PlayerPrefs unchanged", log);
        return log.Count + " chapter/economy/confirmation integration checks passed; Edit Mode.\n" + string.Join("\n", log);
    }
}
