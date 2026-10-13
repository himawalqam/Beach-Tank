using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Actual controller retries, explicit continues and paid revivals in a disposable scene with in-memory saves.</summary>
public static class BeachChapterRetryValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);
    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Hidden).SetValue(owner, value);
    private static void Invoke(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, args);
    private static void Check(bool condition, string label, List<string> log)
    { if (!condition) throw new InvalidOperationException(label); log.Add("PASS " + label); }
    private static string[] SaveSnapshots() => new[] { BeachSaveRepository.Key, BeachSaveRepository.BackupKey, BeachProfileRepository.Key, BeachProfileRepository.BackupKey }
        .Select(key => PlayerPrefs.HasKey(key) ? "present:" + PlayerPrefs.GetString(key) : "missing").ToArray();
    [MenuItem("Tools/Beach Game/Validate Free Chapter Retry")]
    private static void Menu() => Debug.Log(Run());
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Chapter retry validation requires Edit Mode");
        const string path = "Assets/Scenes/SampleScene.unity";
        if (SceneManager.GetSceneByPath(path).isLoaded) throw new InvalidOperationException("Retry fixture requires the menu scene; never mutate an open battle scene");
        var saves = SaveSnapshots(); var original = SceneManager.GetActiveScene(); var random = UnityEngine.Random.state;
        float scale = Time.timeScale; bool development = EditorUserBuildSettings.development;
        var cursor = Cursor.lockState; bool cursorVisible = Cursor.visible;
        bool mouseSimulation = Input.simulateMouseWithTouches;
        var poolField = typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        object previousPool = poolField.GetValue(null);
        var currentField = typeof(BeachChapterMission).GetField("current", BindingFlags.Static | BindingFlags.NonPublic);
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
                var memory = new BeachEconomyValidation.Memory();
                var initialProfile = new BeachProfile { tutorialCompleted = true, unlockedChapter = 25, selectedCharacter = BeachCharacterCatalog.DefaultId };
                initialProfile.PutCheckpoint(new BeachChapterCheckpoint { chapter = 24, wave = 2 });
                memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(initialProfile);
                memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins:317, crystals:20, weapons:15, characters:4095, mastery:new[]{1,0,0,0}, milestones:31));
                BeachPlatformStorage.EditorValidationStorage = memory;
                EditorUserBuildSettings.development = false;
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive); SceneManager.SetActiveScene(scene);
                foreach (var root in scene.GetRootGameObjects())
                {
                    var candidate = root.GetComponentInChildren<BeachRunController>(true); if (candidate != null) owner = candidate;
                    var pool = root.GetComponentInChildren<ObjectPoolManager>(true); if (pool != null) poolField.SetValue(null, pool);
                }
                if (owner == null) throw new InvalidOperationException("Battle controller missing");
                Set(owner, "useStandaloneHub", false); Invoke(owner, "Awake");
                var player = Get<PlayerController>(owner, "player"); var health = player.GetComponent<Health>(); var combat = player.GetComponent<PlayerCombat>();
                player.GetComponent<Animator>().Rebind(); player.GetComponent<Animator>().Update(0f);
                Invoke(health, "Awake"); Invoke(player.GetComponent<PlayerAnimation>(), "Awake"); Invoke(player, "Awake"); Invoke(combat, "Awake"); Invoke(player, "Start"); Invoke(owner, "OnEnable");
                var view = Get<BeachRunUI>(owner, "view"); view.Bind(owner);
                var adventure = owner.GetComponent<BeachAdventure>(); var profile = Get<BeachProfile>(owner, "profile"); var mission = Get<BeachChapterMission>(owner, "chapterMission");
                Set(owner, "selectedChapter", 2); owner.StartRun();
                int fullReserve = combat.ReserveAmmo;
                foreach (int chapter in new[]{2,5,6,8,25})
                {
                    var checkpoint = new BeachChapterCheckpoint
                    {
                        chapter = chapter, wave = 3, earnedCoins = 27, resourceVersion = 1, characterId = owner.CharacterId,
                        playerMaxHealth = health.MaxHealth, playerHealth = 42f, loadedAmmo = 2, reserveAmmo = 11,
                        abilityUsageVersion = 1, dashUses = 5, skillUses = 3, dashEnergy = 0, skillEnergy = 0,
                        dashRemaining = 2f, skillRemaining = 3f, dashAdUsed = true, skillAdUsed = true,
                        extraReviveUsed = true, buildRerollUsed = true, healthRecoveryOfferedMask = 7, healthRecoveryUsedMask = 3,
                        operationCampaign = chapter == 25 ? 6 : chapter == 8 ? 3 : 0, finalBossHealth = chapter == 25 ? 121.25f : 0f,
                        level = 3, experience = 7, buildMask = 1
                    };
                    checkpoint.upgrades[0] = 1; checkpoint.upgrades[1] = 1;
                    Check(checkpoint.Valid, "Valid exhausted stage-three checkpoint for chapter " + chapter, log);
                    profile.PutCheckpoint(checkpoint); owner.Pause(); Set(owner, "selectedChapter", chapter); Set(owner, "resumeRequested", true); owner.StartRun();
                    Check(owner.Run.Chapter == chapter && owner.Run.Wave == 3 && owner.Run.Phase == BeachRunPhase.Combat && health.CurrentHealth == 42f
                        && combat.CurrentAmmo == 2 && combat.ReserveAmmo == 11 && adventure.Energy.DashUses == 5 && adventure.Energy.SkillUses == 3,
                        "Explicit continue preserves stage, actual HP/ammo and exhausted 5/3 counts for chapter " + chapter, log);
                    Check(adventure.Energy.Dash == 0 && adventure.Energy.Skill == 0 && adventure.Energy.DashAdUsed && adventure.Energy.SkillAdUsed
                        && adventure.DashRemaining > 0f && adventure.NovaRemaining > 0f && owner.Rewards.ReviveUsed && owner.Rewards.RerollUsed,
                        "Continue preserves energy, cooldown and ad quotas for chapter " + chapter, log);
                    GameObject bossRoot = null;
                    try
                    {
                        if (chapter == 25)
                        {
                            bossRoot = new GameObject("Retry fixture final boss");
                            bossRoot.AddComponent<Health>(); bossRoot.AddComponent<NavMeshAgent>().enabled = false; bossRoot.AddComponent<Animator>();
                            var ai = bossRoot.AddComponent<EnemyAI>(); ai.enabled = false;
                            var boss = bossRoot.AddComponent<BeachBossController>(); boss.enabled = false;
                            boss.Configure(3, player.transform, player.GetComponent<PlayerWaterRefuge>(), Get<EnemyDirector>(owner, "director"), 25);
                            Invoke(mission, "OperationEnemySpawned", ai, BeachEncounterRole.None);
                            Check(Mathf.Approximately(boss.Health.CurrentHealth, 121.25f) && mission.Operation.CampaignMask == 6,
                                "Continue restores actual spawned final boss exact HP and facility decisions", log);
                        }
                        health.TakeDamage(1000f);
                        Check(owner.Run.Phase == BeachRunPhase.Revive && health.IsDead, "Death enters revival instead of silently refilling chapter " + chapter, log);
                        checkpoint = owner.CaptureCheckpoint(); Check(checkpoint.Valid && checkpoint.revivePending, "Dead checkpoint is valid for chapter " + chapter, log);
                        profile.PutCheckpoint(checkpoint); owner.DeclineRevive(); Set(owner, "resumeRequested", true); owner.StartRun();
                        Check(owner.Run.Wave == 3 && owner.Run.Phase == BeachRunPhase.Revive && health.IsDead && adventure.Energy.DashUses == 5 && adventure.Energy.SkillUses == 3,
                            "Explicit dead continue requires revival and retains counts for chapter " + chapter, log);
                        int crystals = owner.Progress.Crystals; owner.RequestRevive();
                        Check(owner.Run.Phase == BeachRunPhase.Combat && !health.IsDead && Mathf.Approximately(health.CurrentHealth, health.MaxHealth*.5f)
                            && owner.Progress.Crystals == crystals-BeachEconomy.ReviveCrystalCost && adventure.Energy.DashUses == 5 && adventure.Energy.SkillUses == 3,
                            "Paid in-place revival spends existing cost and retains counts for chapter " + chapter, log);
                        if (chapter == 25)
                            Check(Mathf.Approximately(owner.CaptureCheckpoint().finalBossHealth, 121.25f), "Revival retains exact boss restoration target", log);
                        // Edit Mode has no advancing gameplay clock; expire revive protection while retaining the actual current HP.
                        health.RestoreChapterHealth(health.MaxHealth,health.CurrentHealth);
                        health.TakeDamage(1000f); Check(health.IsDead && owner.Run.Phase == BeachRunPhase.Revive,"Second death occurs after protection expires for chapter "+chapter,log);
                        profile.PutCheckpoint(owner.CaptureCheckpoint()); owner.DeclineRevive();
                        string wallet = BeachSaveRepository.Encode(owner.Progress); int token = owner.Rewards.TryBegin(BeachRewardPlacement.ResultBonus, BeachRewardService.UtcDay);
                        Set(owner, "resumeRequested", true); owner.ContinueFromResult();
                        Check(owner.Run.Chapter == chapter && owner.Run.Wave == 1 && owner.Run.Phase == BeachRunPhase.Combat && !health.IsDead
                            && Mathf.Approximately(health.CurrentHealth, health.MaxHealth) && combat.CurrentAmmo == combat.MaxAmmo && combat.ReserveAmmo == fullReserve,
                            "Free result retry starts stage one with full new-run HP/ammo for chapter " + chapter+" (wave="+owner.Run.Wave+", phase="+owner.Run.Phase+", hp="+health.CurrentHealth+"/"+health.MaxHealth+", ammo="+combat.CurrentAmmo+"/"+combat.MaxAmmo+", reserve="+combat.ReserveAmmo+" expected="+fullReserve+")", log);
                        Check(adventure.Energy.DashUsesRemaining == 5 && adventure.Energy.SkillUsesRemaining == 3 && adventure.Energy.Dash == 100 && adventure.Energy.Skill == 100
                            && adventure.DashRemaining == 0f && adventure.NovaRemaining == 0f && !adventure.Energy.DashAdUsed && !adventure.Energy.SkillAdUsed,
                            "Free retry renews 5/3 counts, energy and cooldowns for chapter " + chapter, log);
                        var fresh = owner.CaptureCheckpoint();
                        Check(fresh.Valid && fresh.earnedCoins == 0 && fresh.operationCampaign == 0 && fresh.finalBossHealth == 0f && fresh.taskRewardChoice == 0
                            && fresh.healthRecoveryOfferedMask == 0 && fresh.healthRecoveryUsedMask == 0 && owner.Build.Count == 0 && owner.Run.CompletedWaves == 0
                            && adventure.Model.Level == 1 && health.Shield == 0f && combat.OverclockRemaining == 0f,
                            "New attempt clears run-only progress, choices, recovery and boss damage for chapter " + chapter, log);
                        Check(!owner.Rewards.ReviveUsed && !owner.Rewards.RerollUsed && !fresh.freeReviveUsed && !fresh.extraReviveUsed
                            && profile.FindCheckpoint(chapter) == null && profile.FindCheckpoint(24) != null,
                            "New attempt discards only its chapter checkpoint and renews rescue quotas for chapter " + chapter, log);
                        Check(wallet == BeachSaveRepository.Encode(owner.Progress) && profile.unlockedChapter == 25 && owner.Progress.MilestoneMask == 31,
                            "Free retry preserves wallet, earned currency, ownership, mastery and completion history for chapter " + chapter, log);
                        Check(!owner.Progress.ClaimMilestone(25) && wallet == BeachSaveRepository.Encode(owner.Progress), "Retry cannot pay an already claimed first-completion reward for chapter " + chapter, log);
                        Check(token != 0 && !owner.Rewards.Complete(token, true, BeachRewardService.UtcDay) && wallet == BeachSaveRepository.Encode(owner.Progress),
                            "Previous result callback cannot pay into a new attempt for chapter " + chapter, log);
                        owner.ContinueFromResult();
                        Check(owner.Run.Wave == 1 && owner.Run.Phase == BeachRunPhase.Combat && wallet == BeachSaveRepository.Encode(owner.Progress),
                            "Repeated result click cannot restart or pay again during combat for chapter " + chapter, log);
                    }
                    finally { if (bossRoot != null) UnityEngine.Object.DestroyImmediate(bossRoot); }
                }
                Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Validation remained in Edit Mode", log);
            }
            finally
            {
                try
                {
                    if (owner != null)
                    {
                        try { owner.ReturnToMenu(); }
                        finally { Invoke(owner, "OnDisable"); }
                    }
                }
                finally
                {
                    try
                    {
                        if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
                        if (scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                    }
                    finally
                    {
                        poolField.SetValue(null, previousPool); currentField.SetValue(null, previousCurrent);
                        BeachTouchHitArea.SuspendEditorRefresh = previousRefresh;
                        Time.timeScale = scale; UnityEngine.Random.state = random; Cursor.lockState = cursor; Cursor.visible = cursorVisible;
                        Input.simulateMouseWithTouches = mouseSimulation; EditorUserBuildSettings.development = development;
                    }
                }
            }
        }
        Check(ReferenceEquals(poolField.GetValue(null), previousPool) && ReferenceEquals(currentField.GetValue(null), previousCurrent), "Previous pool and current mission restored", log);
        Check(SceneManager.GetActiveScene() == original && Time.timeScale == scale && EditorUserBuildSettings.development == development
            && Cursor.lockState == cursor && Cursor.visible == cursorVisible && Input.simulateMouseWithTouches == mouseSimulation
            && BeachTouchHitArea.SuspendEditorRefresh == previousRefresh, "Previous active scene and user input/editor preferences restored", log);
        Check(saves.SequenceEqual(SaveSnapshots()), "Real PlayerPrefs unchanged", log);
        return log.Count + " chapter retry/continue/revival checks passed; Edit Mode.\n" + string.Join("\n", log);
    }
}
