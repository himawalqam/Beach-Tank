using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// In-memory save tests and isolated component checks. Never enters Play Mode or writes PlayerPrefs.
/// </summary>
public static class BeachCharacterResourceValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Invoke(object owner, string name) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, null);

    public static string Rules()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var log = new List<string>();
        Action<bool, string> check = (ok, text) =>
        {
            if (!ok) throw new InvalidOperationException(text);
            log.Add("PASS " + text);
        };
        var energy = new BeachAbilityEnergy();
        for (int i = 0; i < 5; i++)
        {
            check(energy.Spend(true, 5), "Chapter dash use " + (i + 1));
        }

        check(
            energy.Dash == 75 && energy.DashUsesRemaining == 0 && energy.Skill == 100 && !energy.Spend(true, 5),
            "Five-dash hard limit applies with energy still available"
        );
        for (int i = 0; i < 3; i++)
        {
            check(energy.Spend(false, 30), "Shield budget use " + i);
        }

        check(
            energy.Skill == 10 && energy.SkillUsesRemaining == 0 && !energy.Spend(false, 5),
            "Three-skill hard limit applies regardless of affordable cost"
        );
        energy.Restore(0, 0, false, false, 5, 3);
        check(
            energy.CanRefill(true, 30) && energy.CanRefill(false, 30) && energy.Refill(true, 30) && energy.Refill(false, 30) && energy.DashUsesRemaining == 3 && energy.SkillUsesRemaining == 2,
            "Crystal refill restores half of exhausted counts rounded upward"
        );
        energy.Restore(0, 10, false, false, 2, 1);
        check(
            energy.CanRefill(false, 30) && !energy.Spend(false, 30) && energy.SkillUses == 1,
            "Insufficient energy permits refill without consuming a failed activation"
        );
        check(
            energy.Refill(true, 30) && energy.Dash == 50 && !energy.Refill(true, 30),
            "Dash refill adds 50 and rejects an unnecessary second purchase"
        );
        check(
            energy.Refill(false, 30) && energy.Skill == 60 && !energy.Refill(false, 30),
            "Skill refill adds 50 and rejects an unnecessary second purchase"
        );
        check(energy.DashUses == 0 && energy.SkillUses == 0, "Restored counts never exceed their chapter capacity");
        energy.Restore(0, 0, true, true, 4, 2);
        check(
            energy.Refill(true, 20) && energy.Refill(false, 20) && energy.DashUsesRemaining == 4 && energy.SkillUsesRemaining == 3,
            "Previously used ads do not block a paid crystal refill"
        );
        energy.Reset();
        check(
            energy.Dash == 100 && energy.Skill == 100 && energy.DashUsesRemaining == 5 && energy.SkillUsesRemaining == 3 && !energy.DashAdUsed && !energy.SkillAdUsed,
            "New chapter resets energy, use counts and ad quotas"
        );
        check(
            !energy.Spend(false, -10) && !energy.Spend(true, 0) && energy.Skill == 100 && energy.DashUses == 0 && energy.SkillUses == 0,
            "Invalid cost cannot generate energy or consume uses"
        );
        check(
            BeachBuildState.OffersRecovery(49, 100) && !BeachBuildState.OffersRecovery(50, 100) && !BeachBuildState.OffersRecovery(0, 100),
            "Recovery offered only alive below 50 percent"
        );
        check(
            BeachEconomy.BuildCost(BeachBuild.Recovery) == 0 && !new BeachBuildState().Pick(BeachBuild.Recovery),
            "Recovery is a free one-shot choice, not a permanent build slot"
        );
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
        var kinds = new HashSet<BeachCharacterSkill>();
        int available = 0;
        foreach (var entry in catalog.characters)
        {
            if (!entry.Available) continue;
            int index = Array.IndexOf(catalog.characters, entry);
            var definition = BeachCharacterAbilities.Get(entry.id);
            available++;
            if (index >= 3)
            {
                check(kinds.Add(definition.Skill), entry.title + " retains its distinct skill");
            }
            else
            {
                check(
                    definition.Skill == (index == 0 ? BeachCharacterSkill.Medic : index == 1 ? BeachCharacterSkill.Pulse : BeachCharacterSkill.Overclock),
                    entry.title + " restored skill"
                );
            }

            check(BeachEconomy.OwnsCharacter(new BeachProgress(), index, true), entry.title + " is freely available in developer builds");
            if (entry.isDefault)
            {
                check(
                    entry.healthMultiplier == 1f && entry.movementMultiplier == 1f && entry.reloadMultiplier == 1f && entry.recoilMultiplier == 1f,
                    "Starter has baseline traits"
                );
            }
            else if (index < 3)
            {
                check(
                    BeachEconomy.OwnsCharacter(new BeachProgress(), index, false) && BeachEconomy.CharacterCost(index) == 0,
                    entry.title + " restored starter access"
                );
            }
            else
            {
                var bank = new BeachProgress(coins: 10000, crystals: 100);
                int price = BeachEconomy.CharacterCost(index);
                check(
                    BeachEconomy.CharacterUsesCrystals(index) && bank.BuyCharacter(index, price) && bank.Coins == 10000 && bank.Crystals == 100 - price,
                    entry.title + " charges crystals only"
                );
                check(!bank.BuyCharacter(index, price) && bank.Crystals == 100 - price, entry.title + " cannot be charged twice");
            }
        }

        check(available == 9 && kinds.Count == 9, "Nine active characters, nine skill behaviors");
        for (int i = 0; i < 3; i++)
        {
            check(
                catalog.characters[i].Retired && !catalog.characters[i].Available && catalog.Find(catalog.characters[i].id) == null && !BeachEconomy.OwnsCharacter(new BeachProgress(), i, true) && !BeachEconomy.OwnsCharacter(new BeachProgress(), i, false),
                "Retired character cannot be selected in either build " + i
            );
        }

        var wrongPrice = new BeachProgress(crystals: 100);
        check(!wrongPrice.BuyCharacter(3, 1) && wrongPrice.Crystals == 100, "Purchase rejects caller-supplied discount");
        var wallet = new BeachProgress();
        int awards = 0;
        for (int chapter = 1; chapter <= 25; chapter++)
        {
            bool expected = false;
            bool paid = wallet.ClaimMilestone(chapter);
            if (paid)
            {
                awards++;
            }

            check(
                paid == expected && !wallet.ClaimMilestone(chapter),
                "Chapter " + chapter + " milestone eligibility and repeat protection"
            );
        }

        check(awards == 0 && wallet.Crystals == 0 && wallet.MilestoneMask == 0, "All chapter milestone crystal grants are disabled");
        BeachProgress loaded;
        bool future;
        check(
            BeachSaveRepository.Decode(BeachSaveRepository.Encode(wallet), out loaded, out future) && loaded.Crystals == 0 && !loaded.ClaimMilestone(25),
            "Milestone receipt survives wallet reload"
        );
        var memory = new BeachEconomyValidation.Memory();
        var repo = new BeachSaveRepository(memory);
        wallet = repo.Load(null);
        var next = wallet.Copy();
        next.ClaimMilestone(5);
        memory.FailWrite = true;
        check(!repo.Save(next) && wallet.Crystals == 0 && wallet.MilestoneMask == 0, "Failed milestone save leaves live wallet unchanged");
        memory.FailWrite = false;
        check(repo.Save(next), "Failed milestone can be retried");
        wallet.CopyFrom(next);
        check(wallet.Crystals == 0 && !wallet.ClaimMilestone(5), "Saving a milestone cannot restore removed crystal rewards");
        string old = VersionSixWallet();
        check(
            BeachSaveRepository.Decode(old, out loaded, out future) && loaded.Coins == 77 && loaded.Crystals == 9 && loaded.NeedsMilestoneMigration,
            "Independent version 6 wallet fixture preserved"
        );
        var pending = loaded.Copy();
        check(
            BeachSaveRepository.Decode(BeachSaveRepository.Encode(pending), out loaded, out future) && loaded.NeedsMilestoneMigration,
            "Interrupted historic milestone migration survives version upgrade"
        );
        loaded.MigrateMilestones(16);
        check(
            loaded.Crystals == 9 && loaded.MilestoneMask == 7 && !loaded.ClaimMilestone(15) && !loaded.ClaimMilestone(20),
            "Previously cleared milestones get no duplicate grants"
        );
        var checkpoint = new BeachChapterCheckpoint {
            chapter = 5,
            wave = 2,
            resourceVersion = 1,
            characterId = "casual",
            playerMaxHealth = 100,
            playerHealth = 42,
            dashEnergy = 25,
            skillEnergy = 10,
            skillAdUsed = true,
            dashRemaining = 2f,
            skillRemaining = 6f,
            loadedAmmo = 7,
            reserveAmmo = 60,
            abilityUsageVersion = 1,
            dashUses = 2,
            skillUses = 1,
            objectiveDone = 2,
            objectiveSeconds = 11f,
            operationCampaign = 1,
            operationNodes = 3,
            operationBossHealth = 123f
        };
        var profile = new BeachProfile();
        profile.PutCheckpoint(checkpoint);
        string raw = BeachProfileRepository.Encode(profile);
        BeachProfile restored;
        check(BeachProfileRepository.Decode(raw, out restored, out future), "Compact profile roundtrip");
        check(restored.FindCheckpoint(5) == null && !raw.Contains("checkpoints"), "Chapter resources are not persisted in the profile");
        var saved = checkpoint;
        check(
            saved.wave == 2 && saved.playerHealth == 42 && saved.dashEnergy == 25 && saved.skillEnergy == 10,
            "In-session resource capture remains available"
        );
        saved.dashUses = 6;
        check(!saved.Valid, "Corrupt dash use count rejected");
        saved.dashUses = 2;
        saved.skillUses = -1;
        check(!saved.Valid, "Negative skill use count rejected");
        saved.skillUses = 1;
        saved.abilityUsageVersion = 2;
        check(!saved.Valid, "Unknown activation schema rejected");
        saved.abilityUsageVersion = 1;
        check(
            !raw.Contains("objectiveSeconds") && !raw.Contains("operationBossHealth") && !raw.Contains("operationNodes") && !raw.Contains("operationCampaign"),
            "No chapter world state is serialized"
        );
        saved.playerHealth = float.NaN;
        check(!saved.Valid, "Invalid health rejected");
        saved.playerHealth = 0f;
        check(!saved.Valid, "Zero health cannot silently resume combat");
        saved.revivePending = true;
        check(saved.Valid, "Dead save retains revive requirement");
        var legacy = JsonUtility.FromJson<BeachChapterCheckpoint>("{\"chapter\":2,\"wave\":2,\"upgrades\":[0,0,0,0,0,0],\"level\":1,\"resourceVersion\":1,\"characterId\":\"pirate\",\"playerHealth\":42,\"playerMaxHealth\":100,\"dashEnergy\":90,\"skillEnergy\":70}");
        check(legacy.Valid && legacy.abilityUsageVersion == 0, "Independent old JSON checkpoint omits additive usage fields");
        legacy.MigrateAbilityUsage();
        check(
            legacy.dashUses == 2 && legacy.skillUses == 2 && legacy.abilityUsageVersion == 1,
            "Old checkpoint derives activations from saved character cost"
        );
        legacy.MigrateAbilityUsage();
        check(legacy.dashUses == 2 && legacy.skillUses == 2, "Migration is idempotent");
        legacy.abilityUsageVersion = 0;
        legacy.dashEnergy = 149;
        check(!legacy.Valid, "Invalid legacy energy rejected before migration");
        legacy.MigrateAbilityUsage();
        check(legacy.abilityUsageVersion == 0, "Invalid history never becomes a valid usage schema");
        legacy.dashEnergy = 99;
        legacy.skillEnergy = 99;
        legacy.dashAdUsed = legacy.skillAdUsed = true;
        legacy.MigrateAbilityUsage();
        check(legacy.dashUses == 5 && legacy.skillUses == 3, "Legacy verified ad energy is included and partial costs round upward");
        var oldest = new BeachChapterCheckpoint {
            chapter = 2,
            wave = 2
        };
        oldest.MigrateAbilityUsage();
        check(
            oldest.Valid && oldest.abilityUsageVersion == 1 && oldest.dashUses == 0 && oldest.skillUses == 0,
            "Checkpoints predating resource history receive initial chapter use limits"
        );
        var rewards = new BeachRewardService(new BeachProgress(), p => true);
        energy.Reset();
        energy.Restore(0, 0, false, false);
        int token = rewards.TryBegin(BeachRewardPlacement.DashEnergy, 20261009);
        check(
            !rewards.Complete(token, false, 20261009, p => energy.Refill(true, 20)) && energy.Dash == 0 && !energy.DashAdUsed,
            "Cancelled energy ad grants neither energy nor usage"
        );
        token = rewards.TryBegin(BeachRewardPlacement.DashEnergy, 20261009);
        check(
            token == 0 && !rewards.Complete(token, true, 20261009, p => energy.Refill(true, 20)) && energy.Dash == 0 && !rewards.RerollUsed,
            "Energy ads are unavailable after crystal refill replaces them"
        );
        check(!rewards.Complete(token, true, 20261009, p => energy.Refill(true, 20)), "Duplicate energy callback rejected");
        energy.Restore(0, 0, false, false, 5, 3);
        rewards.BeginRun();
        token = rewards.TryBegin(BeachRewardPlacement.SkillEnergy, 20261009);
        check(
            !rewards.Complete(token, true, 20261009, p => energy.Refill(false, 20)) && energy.Skill == 0 && !energy.SkillAdUsed && energy.SkillUses == 3,
            "Late verified ad callback cannot override the chapter use limit"
        );
        return log.Count + " character/resource/save checks passed.\n" + string.Join("\n", log);
    }

    private static string VersionSixWallet()
    {
        var mastery = new int[4];
        // Version 6 predates the fifth weapon.
        string values = "6:77:9:1:0:1:20261008:2:0";
        foreach (int level in mastery)
        {
            values += ":" + level;
        }

        uint hash = 2166136261;
        foreach (char c in values)
        {
            hash ^= c;
            hash = unchecked(hash * 16777619);
        }

        return "{\"version\":6,\"coins\":77,\"crystals\":9,\"weaponMask\":1,\"selectedWeapon\":0,\"characterMask\":1,\"campRewardDay\":20261008,\"campRewardCount\":2,\"weaponMastery\":[" + string.Join(",", mastery) + "],\"checksum\":\"" + hash.ToString("X8") + "\"}";
    }

    public static string Components()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var go = new GameObject("Isolated chapter resource check");
        int checks = 0;
        Action<bool, string> check = (ok, text) =>
        {
            if (!ok) throw new InvalidOperationException(text);
            checks++;
        };
        try
        {
            var hp = go.AddComponent<Health>();
            hp.SetEncounterMaxHealth(100);
            hp.TakeDamage(58);
            var run = new BeachRunModel();
            run.Begin();
            run.ClearWave();
            run.CompleteBuild();
            check(hp.CurrentHealth == 42 && run.Wave == 2, "Stage transition keeps health");
            hp.Heal(hp.MaxHealth * BeachBuildState.RecoveryFraction);
            check(hp.CurrentHealth == 62, "Recovery heals 20 percent of maximum, not current");
            hp.RestoreChapterHealth(130, 37);
            check(hp.MaxHealth == 130 && hp.CurrentHealth == 37 && !hp.IsDead, "Exact saved health restored without refill");
            hp.GiveShield(60, 6);
            hp.TakeDamage(40);
            check(hp.CurrentHealth == 37 && hp.Shield == 20, "Shield absorbs and depletes");
            hp.TakeDamage(30);
            check(hp.CurrentHealth == 27 && hp.Shield == 0, "Shield overflow damages health");
            hp.ResetHealth();
            hp.ReduceDamage(0.7f, 4);
            hp.TakeDamage(10);
            check(Mathf.Approximately(hp.CurrentHealth, 123), "Medic reduces actual damage by 30 percent");
            hp.RestoreChapterHealth(100, 0);
            check(hp.IsDead && hp.CurrentHealth == 0, "Dead resume remains dead");
            hp.ResetHealth();
            check(hp.CurrentHealth == 100 && !hp.IsDead && hp.Shield == 0, "New chapter restores baseline health and clears protection");
            var ammo = new WeaponAmmo();
            ammo.Reset(30, 150);
            ammo.Restore(7, 23);
            check(ammo.Loaded == 7 && ammo.Reserve == 23, "Ammo restores without free refill");
            ammo.Reload();
            check(ammo.Loaded == 30 && ammo.Reserve == 0, "Reload transfers saved reserve only");
            return checks + " isolated component checks passed; no Play Mode.";
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    public static string Skills()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var randomState = UnityEngine.Random.state;
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Additive
        );
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        var log = new List<string>();
        Action<bool, string> check = (ok, text) =>
        {
            if (!ok) throw new InvalidOperationException(text);
            log.Add("PASS " + text);
        };
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
        GameObject avatar = null;
        GameObject enemy = null;
        UnityEngine.AI.NavMeshData fixtureNav = null;
        UnityEngine.AI.NavMeshDataInstance fixtureNavInstance = default;
        try
        {
            avatar = UnityEngine.Object.Instantiate(catalog.Find("casual").playerPrefab);
            foreach (var behaviour in avatar.GetComponentsInChildren<MonoBehaviour>())
            {
                behaviour.enabled = false;
            }

            avatar.GetComponent<CharacterController>().enabled = false;
            avatar.transform.position = new Vector3(30000, 1000, 30000);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Skill walkable floor";
            floor.transform.position = avatar.transform.position + Vector3.down * 0.3f;
            floor.transform.localScale = new Vector3(40, 0.6f, 40);
            floor.AddComponent<BeachSkillSurface>();
            fixtureNav = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(
                UnityEngine.AI.NavMesh.GetSettingsByID(0),
                new List<UnityEngine.AI.NavMeshBuildSource> { new UnityEngine.AI.NavMeshBuildSource { shape = UnityEngine.AI.NavMeshBuildSourceShape.Box, transform = floor.transform.localToWorldMatrix, size = Vector3.one } },
                new Bounds(avatar.transform.position, new Vector3(45, 10, 45)),
                Vector3.zero,
                Quaternion.identity
            );
            fixtureNavInstance = UnityEngine.AI.NavMesh.AddNavMeshData(fixtureNav);
            var hp = avatar.GetComponent<Health>();
            hp.ResetHealth();
            var combat = avatar.GetComponent<PlayerCombat>();
            Invoke(combat, "Awake");
            var cameraRoot = new GameObject("Skill aiming fixture");
            var camera = cameraRoot.AddComponent<Camera>();
            new GameObject("Skill fixture light").AddComponent<Light>().type = LightType.Directional;
            camera.transform.position = avatar.transform.position + Vector3.up;
            camera.transform.rotation = Quaternion.identity;
            typeof(PlayerCombat).GetField("aimCamera", Hidden).SetValue(combat, camera);
            enemy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            enemy.name = "Skill target";
            enemy.transform.position = avatar.transform.position + Vector3.up + Vector3.forward * 4f;
            var targetHealth = enemy.AddComponent<Health>();
            targetHealth.SetEncounterMaxHealth(1000f);
            var agent = enemy.AddComponent<UnityEngine.AI.NavMeshAgent>();
            agent.enabled = false;
            var animator = enemy.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/Shooter.prefab").GetComponent<Animator>().runtimeAnimatorController;
            var ai = enemy.AddComponent<EnemyAI>();
            ai.enabled = false;
            Invoke(ai, "Awake");
            Invoke(ai, "OnEnable");
            ai.ConfigureTarget(avatar.transform, avatar.GetComponent<PlayerWaterRefuge>());
            var runtime = avatar.AddComponent<BeachCharacterSkillRuntime>();
            runtime.enabled = false;
            runtime.Configure(combat, hp);
            Physics.SyncTransforms();
            float before = targetHealth.CurrentHealth;
            check(
                runtime.TryActivate(BeachCharacterSkill.Pulse) && Mathf.Approximately(targetHealth.CurrentHealth, before - 35f),
                "Pulse damages nearby visible enemy"
            );
            hp.ResetHealth();
            before = targetHealth.CurrentHealth;
            var cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cover.name = "Skill wall";
            cover.transform.position = avatar.transform.position + Vector3.up + Vector3.forward * 2f;
            cover.transform.localScale = new Vector3(4, 5, 0.4f);
            Physics.SyncTransforms();
            runtime.TryActivate(BeachCharacterSkill.Pulse);
            check(targetHealth.CurrentHealth == before, "Pulse cannot damage through cover");
            check(!runtime.TryActivate(BeachCharacterSkill.Mark), "Mark rejects obscured target");
            cover.SetActive(false);
            Physics.SyncTransforms();
            hp.ResetHealth();
            combat.RestoreAmmo(7, 60);
            FireMode mode = combat.CurrentFireMode;
            check(
                runtime.TryActivate(BeachCharacterSkill.Overclock) && combat.OverclockRemaining > 5.9f && combat.CurrentAmmo == 7 && combat.ReserveAmmo == 60 && combat.CurrentFireMode == mode && Mathf.Approximately(combat.SkillIntervalFactor, 1f / 1.35f),
                "Overclock changes cadence without free bullets or fire-mode replacement"
            );
            hp.TakeDamage(50f);
            runtime.TryActivate(BeachCharacterSkill.Medic);
            check(hp.CurrentHealth == 90f, "Medic restores 40 HP");
            hp.TakeDamage(10f);
            check(Mathf.Approximately(hp.CurrentHealth, 83.5f), "Medic protection applies to incoming damage");
            hp.ResetHealth();
            check(
                runtime.TryActivate(BeachCharacterSkill.Mark) && runtime.AimedEnemy(40f) == targetHealth,
                "Mark selects actual visible ray target"
            );
            runtime.TryActivate(BeachCharacterSkill.Shield);
            hp.TakeDamage(40f);
            check(hp.CurrentHealth == 100f && hp.Shield == 50f, "Shield protects actual Health component");
            hp.ResetHealth();
            check(
                runtime.TryActivate(BeachCharacterSkill.Decoy) && ai.CombatTarget != avatar.transform && ai.CombatTarget != null,
                "Decoy redirects ordinary enemy target"
            );
            var projection = ai.CombatTarget.gameObject;
            check(
                projection.GetComponentsInChildren<MeshRenderer>().Length >= 3 && projection.GetComponent<PlayerController>() == null && projection.GetComponent<Animator>() == null && projection.GetComponentsInChildren<Collider>().Length == 1,
                "Decoy copies actual character meshes without cloning player logic or extra hitboxes"
            );
            foreach (var renderer in projection.GetComponentsInChildren<MeshRenderer>())
            {
                foreach (var material in renderer.sharedMaterials)
                {
                    check(
                        material.shader.name == "Beach/Skill Hologram" && material.GetColor("_Tint").a < 0.6f,
                        "Projection uses translucent hologram materials"
                    );
                }
            }

            runtime.ClearWorld();
            check(ai.CombatTarget == avatar.transform, "Removing decoy restores original player target");
            enemy.AddComponent<BeachBossController>();
            runtime.TryActivate(BeachCharacterSkill.Decoy);
            check(ai.CombatTarget == avatar.transform, "Boss ignores decoy");
            runtime.ClearWorld();
            UnityEngine.Object.DestroyImmediate(enemy.GetComponent<BeachBossController>());
            before = targetHealth.CurrentHealth;
            check(
                runtime.TryActivate(BeachCharacterSkill.Grenade) && targetHealth.CurrentHealth == before,
                "Grenade has travel before impact"
            );
            runtime.Tick(Time.time + 0.5f);
            check(targetHealth.CurrentHealth < before, "Grenade impact damages actual target");
            runtime.ClearWorld();
            before = targetHealth.CurrentHealth;
            runtime.TryActivate(BeachCharacterSkill.Frost);
            float frostClock = Time.time;
            for (int i = 0; i < 8; i++)
            {
                runtime.Tick(frostClock + i + 0.001f);
                var status = enemy.GetComponent<BeachEnemyStatus>();
                if (i == 0 && status != null)
                {
                    Invoke(status, "Awake");
                }
            }

            check(
                Mathf.Approximately(targetHealth.CurrentHealth, before - 96f) && agent.speed < 3.5f,
                "Frost deals eight pulses and slows target; damage=" + (before - targetHealth.CurrentHealth) + " speed=" + agent.speed
            );
            runtime.ClearWorld();
            before = targetHealth.CurrentHealth;
            runtime.TryActivate(BeachCharacterSkill.Turret);
            runtime.Tick(Time.time);
            check(Mathf.Approximately(targetHealth.CurrentHealth, before - 8f), "Turret fires target-directed quarter-second damage");
            cover.transform.position = avatar.transform.position + Vector3.up + Vector3.forward * 3.5f;
            cover.SetActive(true);
            Physics.SyncTransforms();
            before = targetHealth.CurrentHealth;
            runtime.Tick(Time.time + 0.3f);
            check(targetHealth.CurrentHealth == before, "Turret cannot shoot through cover");
            cover.SetActive(false);
            runtime.ClearWorld();
            check(scene.GetRootGameObjects().Length == 6, "All owned skill world objects cleaned up");
            return log.Count + " real skill component/ray checks passed; Edit Mode.\n" + string.Join("\n", log);
        }
        finally
        {
            if (enemy != null)
            {
                UnityEngine.Object.DestroyImmediate(enemy);
            }

            if (avatar != null)
            {
                UnityEngine.Object.DestroyImmediate(avatar);
            }

            if (fixtureNavInstance.valid)
            {
                fixtureNavInstance.Remove();
            }

            if (fixtureNav != null)
            {
                UnityEngine.Object.DestroyImmediate(fixtureNav);
            }

            UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
            UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
            UnityEngine.Random.state = randomState;
        }
    }

    public static string Flow(bool checkAbilityUI = false, bool checkTestWeapon = false, string outputDirectory = null)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        const string path = "Assets/Scenes/SampleScene.unity";
        if (UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path).isLoaded)
        {
            throw new InvalidOperationException("Flow fixture requires the menu scene; never mutate an already open battle scene");
        }

        var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        float originalScale = Time.timeScale;
        bool originalMode = EditorUserBuildSettings.development;
        var randomState = UnityEngine.Random.state;
        var poolField = typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        object previousPool = poolField.GetValue(null);
        bool previousRefresh = BeachTouchHitArea.SuspendEditorRefresh;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        using (new BeachValidationStorageScope())
        {
            var memory = new BeachEconomyValidation.Memory();
            var profile = new BeachProfile {
                tutorialCompleted = true,
                unlockedChapter = 25
            };
            memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(profile);
            memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins: 1000, crystals: 10, characters: 4095));
            BeachPlatformStorage.EditorValidationStorage = memory;
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
            var log = new List<string>();
            Action<bool, string> check = (ok, text) =>
            {
                if (!ok) throw new InvalidOperationException(text);
                log.Add("PASS " + text);
            };
            BeachRunController run = null;
            try
            {
                if (checkTestWeapon)
                {
                    EditorUserBuildSettings.development = true;
                    BeachRuntimeCapabilities.SelectTestWeapon(3);
                }

                foreach (var root in scene.GetRootGameObjects())
                {
                    var candidate = root.GetComponentInChildren<BeachRunController>(true);
                    if (candidate != null)
                    {
                        run = candidate;
                    }

                    var pool = root.GetComponentInChildren<ObjectPoolManager>(true);
                    if (pool != null)
                    {
                        poolField.SetValue(null, pool);
                    }
                }

                if (run == null) throw new InvalidOperationException("Battle controller missing");
                typeof(BeachRunController).GetField("useStandaloneHub", Hidden).SetValue(run, false);
                Invoke(run, "Awake");
                var player = (PlayerController)typeof(BeachRunController).GetField("player", Hidden).GetValue(run);
                var hp = player.GetComponent<Health>();
                var weapon = player.GetComponent<PlayerCombat>();
                player.GetComponent<Animator>().Rebind();
                player.GetComponent<Animator>().Update(0f);
                Invoke(hp, "Awake");
                Invoke(player.GetComponent<PlayerAnimation>(), "Awake");
                Invoke(player, "Awake");
                Invoke(weapon, "Awake");
                Invoke(player, "Start");
                Invoke(run, "OnEnable");
                var view = (BeachRunUI)typeof(BeachRunController).GetField("view", Hidden).GetValue(run);
                view.Bind(run);
                typeof(BeachRunController).GetField("selectedChapter", Hidden).SetValue(run, 2);
                run.StartRun();
                var adventure = run.GetComponent<BeachAdventure>();
                if (checkTestWeapon)
                {
                    check(
                        weapon.EquippedWeapon == 3 && run.Progress.WeaponMask == 1 && run.Progress.SelectedWeapon == 0,
                        "Actual controller equips test rifle without granting permanent ownership"
                    );
                }

                if (checkTestWeapon)
                {
                    var foreign = new BeachChapterCheckpoint {
                        resourceVersion = 1,
                        characterId = "polyart",
                        playerMaxHealth = 130,
                        playerHealth = 42,
                        shield = 60,
                        shieldRemaining = 6,
                        overclockRemaining = 6
                    };
                    adventure.RestoreProgress(foreign);
                    check(
                        hp.MaxHealth == 100 && hp.CurrentHealth == 42 && hp.Shield == 0 && weapon.OverclockRemaining == 0,
                        "Fallback starter cannot inherit locked character health or skill buffs"
                    );
                    adventure.Begin();
                }

                if (checkAbilityUI)
                {
                    log.Add(BeachAbilityUIValidation.Check(view, adventure, outputDirectory));
                }

                ActivationChecks(run, adventure, player, weapon, hp, check);
                hp.TakeDamage(58);
                adventure.Energy.Spend(true, 10);
                adventure.Energy.Spend(false, 20);
                run.Run.ClearWave();
                var choices = (BeachBuild[])typeof(BeachRunController).GetField("choices", Hidden).GetValue(run);
                run.Build.Choices(choices, new System.Random(5));
                view.Show(run.Run, run.Progress, choices);
                var buttons = (UnityEngine.UI.Button[])typeof(BeachRunUI).GetField("upgradeButtons", Hidden).GetValue(view);
                check(
                    buttons.Length == 4 && buttons[3].gameObject.activeSelf && buttons[3].interactable,
                    "Low-health panel adds a fourth recovery card"
                );
                Capture(view, 960, 540, "Recovery-960.png", outputDirectory);
                Capture(view, 1600, 900, "Recovery-1600.png", outputDirectory);
                for (int i = 1; i < 4; i++)
                {
                    var a = (RectTransform)buttons[i - 1].transform;
                    var b = (RectTransform)buttons[i].transform;
                    check(a.anchorMax.x < b.anchorMin.x, "Recovery layout card " + i + " does not overlap");
                }

                int beforeCoins = run.Progress.Coins;
                buttons[3].onClick.Invoke();
                check(
                    run.Run.Wave == 2 && run.Run.Phase == BeachRunPhase.Combat && hp.CurrentHealth == 62 && run.Build.Count == 0 && run.Progress.Coins == beforeCoins,
                    "Choosing recovery heals 20 HP, costs no currency, advances once and grants no build"
                );
                check(adventure.Energy.Dash == 90 && adventure.Energy.Skill == 80, "Stage advance preserves both energy budgets");
                check(
                    adventure.Energy.DashUses == 1 && adventure.Energy.SkillUses == 1,
                    "First stage advance preserves shared chapter activation counts"
                );
                buttons[3].onClick.Invoke();
                check(hp.CurrentHealth == 62 && run.Run.Wave == 2, "Repeated recovery click cannot heal again");
                run.Run.ClearWave();
                run.Build.Choices(choices, new System.Random(9));
                view.Show(run.Run, run.Progress, choices);
                check(!buttons[3].gameObject.activeSelf, "Healthy player sees only original three cards");
                run.ChooseUpgrade(0);
                check(
                    run.Run.Wave == 3 && hp.CurrentHealth == 62 && run.Build.Count == 1,
                    "Normal build preserves health into final stage"
                );
                check(adventure.Energy.DashUses == 1 && adventure.Energy.SkillUses == 1, "Final stage does not reset either skill quota");
                adventure.Energy.Restore(0, 10, true, true, 4, 2);
                weapon.RestoreAmmo(7, 23);
                Invoke(adventure, "Refresh");
                var hud = (UIManager)typeof(BeachRunController).GetField("healthHud", Hidden).GetValue(run);
                Invoke(hud, "Start");
                Invoke(hud, "Update");
                Capture(view, 960, 540, "Energy-960.png", outputDirectory);
                var checkpoint = run.CaptureCheckpoint();
                check(
                    checkpoint.Valid && checkpoint.playerHealth == 62 && checkpoint.wave == 3 && checkpoint.dashAdUsed && checkpoint.skillAdUsed,
                    "Actual controller captures valid compact resource state"
                );
                check(
                    checkpoint.abilityUsageVersion == 1 && checkpoint.dashUses == 4 && checkpoint.skillUses == 2,
                    "Actual capture retains exact chapter activation counts"
                );
                var liveProfile = (BeachProfile)typeof(BeachRunController).GetField("profile", Hidden).GetValue(run);
                liveProfile.PutCheckpoint(checkpoint);
                run.Pause();
                typeof(BeachRunController).GetField("resumeRequested", Hidden).SetValue(run, true);
                run.StartRun();
                check(
                    run.Run.Wave == 3 && hp.CurrentHealth == 62 && adventure.Energy.Dash == 0 && adventure.Energy.Skill == 10 && adventure.Energy.DashAdUsed && adventure.Energy.SkillAdUsed,
                    "Actual resume restores stage, health, energy and consumed ads without refill"
                );
                check(weapon.CurrentAmmo == 7 && weapon.ReserveAmmo == 23, "Actual resume preserves loaded and reserve ammunition");
                check(
                    adventure.Energy.DashUsesRemaining == 1 && adventure.Energy.SkillUsesRemaining == 1,
                    "Actual resume restores exact counts without re-inferring energy usage"
                );
                if (checkTestWeapon)
                {
                    check(
                        weapon.EquippedWeapon == 3 && checkpoint.weapon == 3 && !run.Progress.OwnsWeapon(3),
                        "Developer weapon remains correct through actual stage resume"
                    );
                }

                hp.TakeDamage(1000);
                check(run.Run.Phase == BeachRunPhase.Revive && hp.IsDead, "Death opens existing revive flow");
                checkpoint = run.CaptureCheckpoint();
                check(
                    checkpoint.Valid && checkpoint.revivePending && checkpoint.playerHealth == 0,
                    "Dead checkpoint cannot resurrect for free"
                );
                liveProfile.PutCheckpoint(checkpoint);
                run.DeclineRevive();
                typeof(BeachRunController).GetField("resumeRequested", Hidden).SetValue(run, true);
                run.StartRun();
                check(
                    run.Run.Phase == BeachRunPhase.Revive && hp.IsDead && adventure.Energy.DashAdUsed,
                    "Dead resume still requires revive and retains ad quotas"
                );
                check(
                    adventure.Energy.DashUses == 4 && adventure.Energy.SkillUses == 2,
                    "Death and resumed revive flow preserve activation usage"
                );
                run.RequestRevive();
                check(
                    !hp.IsDead && adventure.Energy.DashUses == 4 && adventure.Energy.SkillUses == 2,
                    "Paid revive grants no extra ability uses"
                );
                run.Run.Fail();
                run.ContinueFromResult();
                check(
                    run.Run.Wave == 1 && adventure.Energy.DashUsesRemaining == 5 && adventure.Energy.SkillUsesRemaining == 3,
                    "Failure result retry renews both chapter activation limits"
                );
                run.Pause();
                typeof(BeachRunController).GetField("selectedChapter", Hidden).SetValue(run, 3);
                run.StartRun();
                check(
                    hp.CurrentHealth == 100 && adventure.Energy.Dash == 100 && adventure.Energy.Skill == 100 && !adventure.Energy.DashAdUsed && !adventure.Energy.SkillAdUsed,
                    "A new chapter resets health, both budgets and ad allowances"
                );
                check(
                    adventure.Energy.DashUsesRemaining == 5 && adventure.Energy.SkillUsesRemaining == 3,
                    "A new chapter starts with five dashes and three character skills"
                );
                run.Pause();
                typeof(BeachRunController).GetField("selectedChapter", Hidden).SetValue(run, 5);
                run.StartRun();
                adventure.Energy.Restore(0, 0, true, true, 5, 3);
                typeof(BeachAdventure).GetField("dashReady", Hidden).SetValue(adventure, Time.time + 3f);
                typeof(BeachAdventure).GetField("novaReady", Hidden).SetValue(adventure, Time.time + 5f);
                checkpoint = run.CaptureCheckpoint();
                liveProfile.PutCheckpoint(checkpoint);
                typeof(BeachRunController).GetMethod("FailEscort", Hidden).Invoke(run, new object[] { "Isolated retry validation" });
                run.ContinueFromResult();
                check(
                    run.Run.Chapter == 5 && run.Run.Wave == 1 && run.Run.Phase == BeachRunPhase.Combat && !hp.IsDead && hp.CurrentHealth == hp.MaxHealth && weapon.CurrentAmmo == weapon.MaxAmmo && liveProfile.FindCheckpoint(5) == null && adventure.Energy.DashUsesRemaining == 5 && adventure.Energy.SkillUsesRemaining == 3 && adventure.Energy.Dash == 100 && adventure.Energy.Skill == 100 && !adventure.Energy.DashAdUsed && !adventure.Energy.SkillAdUsed && adventure.DashRemaining == 0f && adventure.NovaRemaining == 0f,
                    "Operation failure retry starts a free new chapter from stage one with full HP/ammo and renewed abilities"
                );
                var skill = player.GetComponent<BeachCharacterSkillRuntime>();
                skill.TryActivate(BeachCharacterSkill.Turret);
                var turret = (GameObject)typeof(BeachCharacterSkillRuntime).GetField("turret", Hidden).GetValue(skill);
                check(turret != null, "Temporary turret exists before leaving the run");
                run.ReturnToMenu();
                check(
                    turret == null && typeof(BeachCharacterSkillRuntime).GetField("turret", Hidden).GetValue(skill) == null,
                    "Returning to camp clears owned world effects"
                );
                return log.Count + " real controller/card/resume checks passed; Edit Mode.\n" + string.Join("\n", log);
            }
            finally
            {
                if (run != null)
                {
                    run.ReturnToMenu();
                    Invoke(run, "OnDisable");
                }

                UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
                poolField.SetValue(null, previousPool);
                BeachTouchHitArea.SuspendEditorRefresh = previousRefresh;
                Time.timeScale = originalScale;
                UnityEngine.Random.state = randomState;
                EditorUserBuildSettings.development = originalMode;
            }
        }
    }

    private static void ActivationChecks(
        BeachRunController run,
        BeachAdventure adventure,
        PlayerController player,
        PlayerCombat weapon,
        Health hp,
        Action<bool, string> check
    )
    {
        var runtime = player.GetComponent<BeachCharacterSkillRuntime>();
        var dashReady = typeof(BeachAdventure).GetField("dashReady", Hidden);
        var skillReady = typeof(BeachAdventure).GetField("novaReady", Hidden);
        adventure.Dash();
        check(
            adventure.Energy.DashUses == 1 && adventure.Energy.Dash == 95,
            "Successful actual dash consumes one activation and its original energy cost"
        );
        adventure.Dash();
        check(adventure.Energy.DashUses == 1, "Dash cooldown rejection consumes no activation");
        dashReady.SetValue(adventure, 0f);
        adventure.Dash();
        check(adventure.Energy.DashUses == 1, "Failed BeginDash while already dashing consumes no activation");
        player.ResetForRun(player.transform.position, player.transform.rotation);
        check(adventure.Energy.DashUses == 1, "Avatar reset does not refill chapter use counts");
        runtime.Configure(null, hp);
        adventure.Nova();
        check(
            adventure.Energy.SkillUses == 0 && adventure.Energy.Skill == 100,
            "Rejected actual skill effect consumes neither uses nor energy"
        );
        runtime.Configure(weapon, hp);
        adventure.Nova();
        check(
            adventure.Energy.SkillUses == 1 && adventure.Energy.Skill == 100 - adventure.SkillCost,
            "Successful actual character skill consumes one activation"
        );
        adventure.Nova();
        check(adventure.Energy.SkillUses == 1, "Skill cooldown rejection consumes no activation");
        run.Pause();
        adventure.Dash();
        adventure.Nova();
        check(adventure.Energy.DashUses == 1 && adventure.Energy.SkillUses == 1, "Paused inputs consume no activation");
        run.Resume();
        adventure.Energy.Restore(100, 100, false, false, 5, 3);
        dashReady.SetValue(adventure, 0f);
        skillReady.SetValue(adventure, 0f);
        adventure.Dash();
        adventure.Nova();
        check(
            adventure.Energy.Dash == 100 && adventure.Energy.Skill == 100 && !adventure.CanRefillEnergy(true) && !adventure.CanRefillEnergy(false),
            "Actual ability entry points reject exhausted use limits even with full energy"
        );
        adventure.Begin();
        player.ResetForRun(player.transform.position, player.transform.rotation);
    }

    public static string ResumeSelection()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        float oldScale = Time.timeScale;
        bool oldMode = EditorUserBuildSettings.development;
        bool oldRefresh = BeachTouchHitArea.SuspendEditorRefresh;
        var random = UnityEngine.Random.state;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        var pending = typeof(BeachSceneFlow).GetField("pendingResume", BindingFlags.Static | BindingFlags.NonPublic);
        var chapter = typeof(BeachSceneFlow).GetField("<Chapter>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        var pool = typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        object oldPending = pending.GetValue(null);
        object oldChapter = chapter.GetValue(null);
        object oldPool = pool.GetValue(null);
        int checks = 0;
        Action<bool, string> check = (ok, text) =>
        {
            if (!ok) throw new InvalidOperationException(text);
            checks++;
        };
        using (new BeachValidationStorageScope())
        {
            try
            {
                EditorUserBuildSettings.development = false;
                foreach (string selected in new[] { "default", "summer", "tide", "pirate", "polyart", "casual" })
                {
                    var profile = new BeachProfile {
                        tutorialCompleted = true,
                        unlockedChapter = 3,
                        selectedCharacter = selected
                    };
                    var checkpoint = new BeachChapterCheckpoint {
                        chapter = 2,
                        wave = 2,
                        resourceVersion = 1,
                        characterId = selected == "polyart" ? "baka" : "polyart",
                        playerHealth = 42,
                        playerMaxHealth = 130,
                        dashEnergy = 13,
                        skillEnergy = 17,
                        dashAdUsed = true,
                        skillAdUsed = true,
                        abilityUsageVersion = 1,
                        dashUses = 4,
                        skillUses = 2,
                        shield = 60,
                        shieldRemaining = 6,
                        overclockRemaining = 6,
                        reductionRemaining = 4,
                        weapon = 1,
                        loadedAmmo = 7,
                        reserveAmmo = 23
                    };
                    profile.PutCheckpoint(checkpoint);
                    var memory = new BeachEconomyValidation.Memory();
                    memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(profile);
                    memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(characters: 4095, weapons: 15));
                    BeachPlatformStorage.EditorValidationStorage = memory;
                    pending.SetValue(null, true);
                    chapter.SetValue(null, 2);
                    var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", UnityEditor.SceneManagement.OpenSceneMode.Additive);
                    UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
                    BeachRunController run = null;
                    try
                    {
                        foreach (var root in scene.GetRootGameObjects())
                        {
                            var manager = root.GetComponentInChildren<ObjectPoolManager>(true);
                            if (manager != null)
                            {
                                pool.SetValue(null, manager);
                            }

                            var candidate = root.GetComponentInChildren<BeachRunController>(true);
                            if (candidate != null)
                            {
                                run = candidate;
                            }
                        }

                        typeof(BeachRunController).GetField("useStandaloneHub", Hidden).SetValue(run, false);
                        Invoke(run, "Awake");
                        var avatar = (PlayerController)typeof(BeachRunController).GetField("player", Hidden).GetValue(run);
                        var hp = avatar.GetComponent<Health>();
                        var combat = avatar.GetComponent<PlayerCombat>();
                        avatar.GetComponent<Animator>().Rebind();
                        avatar.GetComponent<Animator>().Update(0);
                        Invoke(hp, "Awake");
                        Invoke(avatar.GetComponent<PlayerAnimation>(), "Awake");
                        Invoke(avatar, "Awake");
                        Invoke(combat, "Awake");
                        Invoke(avatar, "Start");
                        Invoke(run, "OnEnable");
                        var view = (BeachRunUI)typeof(BeachRunController).GetField("view", Hidden).GetValue(run);
                        view.Bind(run);
                        typeof(BeachRunController).GetField("selectedChapter", Hidden).SetValue(run, 2);
                        typeof(BeachRunController).GetField("resumeRequested", Hidden).SetValue(run, true);
                        run.StartRun();
                        var adventure = run.GetComponent<BeachAdventure>();
                        string expected = run.Characters.Find(selected) != null ? selected : BeachCharacterCatalog.DefaultId;
                        var entry = run.Characters.Find(expected);
                        check(
                            run.CharacterId == expected && avatar.name.StartsWith(entry.playerPrefab.name),
                            "Current selection or retired-character fallback supplies actual avatar " + selected
                        );
                        check(
                            adventure.Skill == BeachCharacterAbilities.Get(expected).Skill,
                            "Current character supplies skill " + selected
                        );
                        check(
                            run.Run.Wave == 1 && hp.CurrentHealth == hp.MaxHealth && adventure.Energy.Dash == 100 && adventure.Energy.Skill == 100 && adventure.Energy.DashUses == 0 && adventure.Energy.SkillUses == 0,
                            "Chapter entry starts fresh and ignores obsolete checkpoints " + selected
                        );
                        adventure.RestoreProgress(checkpoint);
                        check(
                            hp.CurrentHealth == 42 && adventure.Energy.Dash == 13 && adventure.Energy.Skill == 17 && adventure.Energy.DashAdUsed && adventure.Energy.SkillAdUsed,
                            "In-session resource restoration preserves current character " + selected
                        );
                        check(
                            adventure.Energy.DashUses == 4 && adventure.Energy.SkillUses == 2 && adventure.Energy.SkillUsesRemaining == 1,
                            "Changed character cannot reset shared chapter skill quota " + selected
                        );
                        check(
                            hp.Shield == 0 && hp.ReductionRemaining == 0 && combat.OverclockRemaining == 0,
                            "Changed character does not inherit old skill buffs " + selected
                        );
                        check(
                            combat.EquippedWeapon == 0 && run.CaptureCheckpoint().characterId == expected,
                            "Current equipment and captured character remain authoritative " + selected
                        );
                        var legacy = JsonUtility.FromJson<BeachChapterCheckpoint>(JsonUtility.ToJson(checkpoint));
                        legacy.abilityUsageVersion = legacy.dashUses = legacy.skillUses = 0;
                        legacy.dashEnergy = 90;
                        legacy.skillEnergy = 100 - BeachCharacterAbilities.Get(legacy.characterId).Cost * 2;
                        legacy.dashAdUsed = legacy.skillAdUsed = false;
                        adventure.RestoreProgress(legacy);
                        check(
                            adventure.Energy.DashUses == 2 && adventure.Energy.SkillUses == 2,
                            "Changed-character legacy resume derives usage from the saved character " + selected
                        );
                    }
                    finally
                    {
                        if (run != null)
                        {
                            run.ReturnToMenu();
                            Invoke(run, "OnDisable");
                        }

                        UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
                        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
                    }
                }

                return checks + " actual current-character chapter entry/resource checks passed; no Play Mode or player-save writes.";
            }
            finally
            {
                pending.SetValue(null, oldPending);
                chapter.SetValue(null, oldChapter);
                pool.SetValue(null, oldPool);
                EditorUserBuildSettings.development = oldMode;
                BeachTouchHitArea.SuspendEditorRefresh = oldRefresh;
                Time.timeScale = oldScale;
                UnityEngine.Random.state = random;
            }
        }
    }

    private static void Capture(BeachRunUI view, int width, int height, string file, string outputDirectory = null)
    {
        var canvas = view.GetComponent<Canvas>();
        var camera = new GameObject("Resource UI preview camera").AddComponent<Camera>();
        var mode = canvas.renderMode;
        var oldCamera = canvas.worldCamera;
        float distance = canvas.planeDistance;
        var previous = RenderTexture.active;
        var target = new RenderTexture(width, height, 24);
        Texture2D image = null;
        try
        {
            camera.transform.position = new Vector3(0, 10000, -10);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.12f, 0.17f);
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            typeof(UnityEngine.UI.CanvasScaler).GetMethod("Handle", Hidden).Invoke(view.GetComponent<UnityEngine.UI.CanvasScaler>(), null);
            Canvas.ForceUpdateCanvases();
            typeof(BeachHUDLayout).GetMethod("LateUpdate", Hidden).Invoke(view.GetComponent<BeachHUDLayout>(), null);
            typeof(BeachMobilePanelLayout).GetMethod("LateUpdate", Hidden).Invoke(view.GetComponent<BeachMobilePanelLayout>(), null);
            Canvas.ForceUpdateCanvases();
            foreach (var text in canvas.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true))
            {
                text.ForceMeshUpdate(true);
            }

            int checkedLabels = 0;
            var overflow = new List<string>();
            BeachValidationUI.InspectTypography(canvas.transform, width + "x" + height + " " + file, ref checkedLabels, overflow);
            if (overflow.Count > 0) throw new InvalidOperationException("Resource text overflow: " + string.Join("\n", overflow));
            camera.Render();
            RenderTexture.active = target;
            image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            string folder = outputDirectory ?? "Docs/Testing/CharacterResources-20261009";
            System.IO.Directory.CreateDirectory(folder);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, file), image.EncodeToPNG());
        }
        finally
        {
            canvas.renderMode = mode;
            canvas.worldCamera = oldCamera;
            canvas.planeDistance = distance;
            RenderTexture.active = previous;
            camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
            if (image != null)
            {
                UnityEngine.Object.DestroyImmediate(image);
            }

            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
