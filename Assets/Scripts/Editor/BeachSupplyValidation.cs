using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class BeachSupplyValidation
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    private sealed class MemoryStorage : IBeachStorage
    {
        public readonly Dictionary<string, string> data = new Dictionary<string, string>();
        public bool readFails;
        public bool writeFails;

        public bool TryRead(string key, out string value)
        {
            data.TryGetValue(key, out value);
            return !readFails;
        }

        public bool TryWrite(string key, string value)
        {
            if (writeFails) return false;
            data[key] = value;
            return true;
        }
    }

    [MenuItem("Tools/Beach Game/Validate Supply Ammo Saves and Shore (No Play Mode)")]
    private static void Menu() => Debug.Log(Run());

    public static string Run()
    {
        return BeachValidationStorageScope.Run(RunIsolated);
    }

    public static string PaidChoiceRegression()
    {
        return BeachValidationStorageScope.Run(() =>
        {
            int count = 0;
            Action<bool, string> check = (ok, label) =>
            {
                if (!ok) throw new InvalidOperationException(label);
                count++;
            };
            var memory = new MemoryStorage();
            BeachPlatformStorage.EditorValidationStorage = memory;
            BeachProgressStore.Load();
            using (var fixture = new BeachPhoneUIValidation.Fixture(false))
            {
                var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
                var avatar = UnityEngine.Object.Instantiate(catalog.Find(BeachCharacterCatalog.DefaultId).playerPrefab);
                avatar.transform.position = Vector3.one * 18000;
                var hp = avatar.GetComponent<Health>();
                var combat = avatar.GetComponent<PlayerCombat>();
                var input = avatar.GetComponent<PlayerInputRouter>();
                var player = avatar.GetComponent<PlayerController>();
                Invoke(hp, "Awake");
                Invoke(input, "Awake");
                Invoke(combat, "Awake");
                Invoke(player, "Awake");
                Invoke(avatar.GetComponent<PlayerAnimation>(), "Awake");
                var loop = new GameObject("Payment regression owner").AddComponent<BeachRunController>();
                var view = fixture.Root.GetComponent<BeachRunUI>();
                Field(loop, "player", player);
                Field(loop, "combat", combat);
                Field(loop, "playerHealth", hp);
                Field(loop, "input", input);
                Field(loop, "view", view);
                Field(loop, "director", new GameObject("Payment regression director").AddComponent<EnemyDirector>());
                var bank = new BeachProgress(100, crystals: 1);
                Field(loop, "progress", bank);
                Field(loop, "rewards", new BeachRewardService(bank, BeachProgressStore.Save));
                view.Bind(loop);
                hp.TakeDamage(2000);
                loop.Run.Begin();
                loop.Run.OpenRevive();
                Field(loop, "reviveRemaining", 15f);
                loop.RequestRevive();
                check(hp.IsDead && loop.Progress.Coins == 100 && loop.Progress.Crystals == 1, "Coins or one crystal cannot buy rescue");
                bank = new BeachProgress(100, crystals: 2);
                Field(loop, "progress", bank);
                memory.writeFails = true;
                loop.RequestRevive();
                check(
                    hp.IsDead && loop.Progress.Coins == 100 && loop.Progress.Crystals == 2 && loop.Run.Phase == BeachRunPhase.Revive,
                    "Failed crystal save grants nothing or spends nothing"
                );
                memory.writeFails = false;
                loop.RequestRevive();
                loop.RequestRevive();
                check(
                    !hp.IsDead && hp.CurrentHealth == hp.MaxHealth * 0.5f && loop.Progress.Coins == 100 && loop.Progress.Crystals == 0,
                    "Two-crystal rescue pays once and restores half HP"
                );
                check(BeachProgressStore.Load().Crystals == 0 && BeachProgressStore.Load().Coins == 100, "Rescue payment is durable");
                hp.ResetHealth();
                hp.TakeDamage(2000);
                loop.Run.OpenRevive();
                loop.Progress.AddCrystals(2);
                loop.RequestRevive();
                check(hp.IsDead && loop.Progress.Crystals == 2, "Crystal rescue quota cannot be reused");
                hp.ResetHealth();
                loop.Run.Revive();
                bank = new BeachProgress(10);
                Field(loop, "progress", bank);
                Field(loop, "rewards", new BeachRewardService(bank, BeachProgressStore.Save));
                var offer = (BeachBuild[])typeof(BeachRunController).GetField("choices", Private).GetValue(loop);
                offer[0] = BeachBuild.TideRounds;
                offer[1] = BeachBuild.ElectricEel;
                offer[2] = BeachBuild.TacticalReload;
                loop.Run.OpenBuild();
                loop.ChooseUpgrade(1);
                check(
                    loop.Progress.Coins == 10 && loop.Build.Count == 0 && loop.Run.Phase == BeachRunPhase.Upgrade,
                    "Unaffordable card cannot be granted"
                );
                memory.writeFails = true;
                loop.ChooseUpgrade(0);
                check(
                    loop.Progress.Coins == 10 && loop.Build.Count == 0 && loop.Run.Phase == BeachRunPhase.Upgrade,
                    "Failed Build save grants nothing or spends nothing"
                );
                memory.writeFails = false;
                loop.ChooseUpgrade(0);
                loop.ChooseUpgrade(0);
                check(
                    loop.Progress.Coins == 0 && loop.Build.Has(BeachBuild.TideRounds) && loop.Build.Count == 1 && loop.Run.Phase == BeachRunPhase.Combat,
                    "Card pays its price exactly once"
                );
                check(BeachProgressStore.Load().Coins == 0, "Card payment is durable");
                loop.Run.OpenBuild();
                loop.SkipUpgrade();
                check(
                    loop.Progress.Coins == 0 && loop.Build.Count == 1 && loop.Run.Phase == BeachRunPhase.Combat,
                    "Skip costs nothing and cannot trap a zero-coin wallet"
                );
            }

            return count + " paid card/crystal-rescue checks passed; isolated stores, no Play Mode";
        });
    }

    private static string RunIsolated()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        int checks = 0;
        Action<bool, string> check = (pass, name) =>
        {
            if (!pass) throw new InvalidOperationException("Supply check: " + name);
            checks++;
        };
        var ammo = new WeaponAmmo();
        ammo.Reset(30, 150);
        check(
            !BeachSupplyRules.NeedsAmmo(150, 30) && !BeachSupplyRules.NeedsAmmo(61, 30) && BeachSupplyRules.NeedsAmmo(60, 30),
            "Ammo cards offered only at two magazines or less"
        );
        check(
            BeachSupplyRules.NeedsAmmo(0, 30) && !BeachSupplyRules.NeedsAmmo(900, 30) && !BeachSupplyRules.NeedsAmmo(0, 0),
            "Ammo limits and zero-capacity guard"
        );
        check(
            !BeachSupplyRules.NeedsHealing(100, 100, false) && BeachSupplyRules.NeedsHealing(99, 100, false) && !BeachSupplyRules.NeedsHealing(0, 100, true),
            "Healing only for living injured players"
        );
        var invitation = new BeachAmmoInvitation();
        check(
            !invitation.TryInvite(false, 0) && !invitation.TryInvite(true, 1) && invitation.TryInvite(true, 0),
            "Depletion invitation waits for combat and zero total ammo"
        );
        check(!invitation.TryInvite(true, 0) && !invitation.TryInvite(false, 0), "Skip cannot spam repeated empty-ammo invitations");
        invitation.TryInvite(true, 60);
        check(invitation.TryInvite(true, 0), "Receiving ammo rearms the next depletion");
        invitation.Reset();
        check(invitation.TryInvite(true, 0), "New run resets invitation");
        check(ammo.Total == 180 && !ammo.CanReload, "Initial finite supply");
        for (int i = 0; i < 7; i++)
        {
            check(ammo.SpendRound(), "Spend exactly one round");
        }

        check(ammo.Total == 173 && ammo.Loaded == 23 && ammo.Reserve == 150, "Only shots reduce total");
        check(
            ammo.Reload() == 7 && ammo.Loaded == 30 && ammo.Reserve == 143 && ammo.Total == 173,
            "Partial reload transfers missing rounds"
        );
        check(ammo.Reload() == 0 && ammo.Total == 173, "Duplicate reload creates no rounds");
        ammo.SetCapacity(36);
        check(ammo.Loaded == 30 && ammo.Total == 173, "Capacity buff creates no rounds");
        check(ammo.Reload() == 6 && ammo.Reserve == 137 && ammo.Total == 173, "Expanded magazine consumes reserve");
        ammo.SetCapacity(30);
        check(ammo.Reserve == 143 && ammo.Total == 173, "Capacity shrink preserves existing rounds");
        ammo.Reset(30, 4);
        for (int i = 0; i < 30; i++)
        {
            ammo.SpendRound();
        }

        check(
            !ammo.SpendRound() && ammo.Reload() == 4 && ammo.Reserve == 0 && !ammo.CanReload,
            "Last partial magazine, no infinite reload"
        );
        check(ammo.AddReserve(60) == 60 && ammo.Total == 64, "Free supply adds a finite amount");
        check(ammo.AddReserve(int.MaxValue) == 840 && ammo.Reserve == 900 && ammo.AddReserve(-1) == 0, "Reserve cap and overflow safety");
        ammo.Reset(30, 150);
        check(ammo.Total == 180, "Run reset clears all previous supplies");
        var run = new BeachRunModel();
        check(!run.OpenSupply(), "Menu cannot collect supply");
        run.Begin();
        check(run.OpenSupply() && !run.OpenSupply() && run.ClearWave() == 0 && !run.Pause(), "Supply modal stops combat transitions");
        check(run.CloseSupply() && !run.CloseSupply() && run.Wave == 1, "Supply resume doesn't start another wave");
        run.OpenSupply();
        run.Fail();
        check(run.Phase == BeachRunPhase.Defeat, "Supply death cannot grant a reward");
        var gate = new BeachAdGate();
        int rewards = 0;
        int denied = 0;
        int id = gate.Begin(watched =>
        {
            if (watched)
            {
                rewards++;
            }
            else
            {
                denied++;
            }
        });
        check(gate.Complete(id, false) && rewards == 0 && denied == 1, "Incomplete ad grants nothing");
        check(!gate.Complete(id, true) && rewards == 0, "Late callback cannot upgrade failure");
        int old = gate.Begin(w =>
        {
            if (w)
            {
                rewards++;
            }
        });
        gate.Cancel();
        id = gate.Begin(w =>
        {
            if (w)
            {
                rewards++;
            }
        });
        check(!gate.Complete(old, true) && rewards == 0, "Previous run callback rejected");
        check(gate.Complete(id, true) && !gate.Complete(id, true) && rewards == 1, "Confirmed completion grants exactly once");
        var memory = new MemoryStorage();
        var repository = new BeachSaveRepository(memory);
        var progress = repository.Load(() => new BeachProgress(160, 2));
        check(
            progress.Coins == 435 && progress.Mastery(0) == 0 && memory.data.ContainsKey(BeachSaveRepository.Key),
            "Legacy migration is complete and versioned"
        );
        string initial = memory.data[BeachSaveRepository.Key];
        progress.AddCoins(30);
        check(repository.Save(progress), "Write new snapshot");
        check(memory.data[BeachSaveRepository.BackupKey] == initial, "Backup precedes primary overwrite");
        var reopened = new BeachSaveRepository(memory).Load(null);
        check(reopened.Coins == 465 && reopened.Mastery(0) == 0, "Reload permanent progress");
        memory.data[BeachSaveRepository.Key] = "{broken";
        var recovered = new BeachSaveRepository(memory);
        reopened = recovered.Load(null);
        check(reopened.Coins == 435 && recovered.Status.Contains("备份"), "Corrupt primary recovers verified backup");
        check(recovered.Save(reopened), "Recovered snapshot can be saved safely");
        memory.writeFails = true;
        reopened.AddCoins(50);
        check(!recovered.Save(reopened) && recovered.Status.Contains("未保存"), "Write failure visible");
        memory.writeFails = false;
        check(recovered.Save(reopened), "Subsequent save retries failed write");
        memory.data[BeachSaveRepository.Key] = "{\"version\":7}";
        repository = new BeachSaveRepository(memory);
        repository.Load(null);
        check(
            !repository.Save(new BeachProgress(1000)) && memory.data[BeachSaveRepository.Key].Contains(":7"),
            "Future save is never overwritten"
        );
        memory.data[BeachSaveRepository.Key] = "bad";
        memory.data[BeachSaveRepository.BackupKey] = "bad too";
        repository = new BeachSaveRepository(memory);
        repository.Load(null);
        check(!repository.Save(new BeachProgress()) && memory.data[BeachSaveRepository.Key] == "bad", "Unrecoverable save preserved");
        memory.readFails = true;
        repository = new BeachSaveRepository(memory);
        repository.Load(null);
        check(!repository.Save(new BeachProgress()), "Read failure never overwrites unknown progress");
        BeachProgress decoded;
        bool future;
        check(!BeachSaveRepository.Decode("{\"version\":2}", out decoded, out future), "Incomplete snapshot rejected");
        check(
            !BeachSaveRepository.Encode(progress).Contains("ammo") && !BeachSaveRepository.Encode(progress).Contains("Recovery"),
            "Run entitlements never persisted"
        );
        Physics.SyncTransforms();
        var zone = UnityEngine.Object.FindObjectOfType<WaterRefugeZone>();
        var arena = UnityEngine.Object.FindObjectOfType<ArenaBoundary>();
        var land = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Swarm09PA.prefab").GetComponent<EnemyHabitat>();
        var sea = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Swarm08.prefab").GetComponent<EnemyHabitat>();
        var mesh = NavMesh.CalculateTriangulation();
        int wet = 0;
        int invalid = 0;
        int dry = 0;
        Vector3 wetPoint = Vector3.zero;
        for (int i = 0; i < mesh.indices.Length; i += 3)
        {
            Vector3 p = (mesh.vertices[mesh.indices[i]] + mesh.vertices[mesh.indices[i + 1]] + mesh.vertices[mesh.indices[i + 2]]) / 3f;
            if (!arena.Contains(p, 2f)) continue;
            if (zone.IsWaterGround(p))
            {
                wet++;
                wetPoint = p;
                if (land.Allows(p, zone, arena))
                {
                    invalid++;
                }
            }
            else if (land.Allows(p, zone, arena))
            {
                dry++;
            }
        }

        check(wet > 0 && dry > 0 && invalid == 0, "Actual baked mesh: no sea triangles admitted to land habitat");
        // Derive the shoreline fixture from this scene; the old map coordinate is now dry and off the NavMesh.
        Vector3 shoreline;
        check(zone.TryGetSurfacePoint(wetPoint, out shoreline), "Actual shoreline has a water surface");
        check(!land.Allows(shoreline + Vector3.up * 0.15f, zone, arena), "Near-water tolerance rejects land habitat");
        check(sea.Allows(wetPoint, zone, arena), "Sea enemies still allowed in the sea");
        var source = UnityEngine.Object.FindObjectOfType<PlayerController>();
        var owner = UnityEngine.Object.FindObjectOfType<BeachRunController>();
        check(
            source.GetComponent<Health>().MaxHealth == 100 && source.GetComponent<PlayerCombat>().MaxAmmo == 30,
            "Scene tuned to HP100 / magazine30"
        );
        var so = new SerializedObject(owner);
        check(
            so.FindProperty("supplies").objectReferenceValue != null && so.FindProperty("ads").objectReferenceValue != null,
            "Loop references wired"
        );
        var ui = GameObject.Find("BeachGameUI").GetComponent<BeachRunUI>();
        so = new SerializedObject(ui);
        check(
            so.FindProperty("supplyPanel").objectReferenceValue != null && so.FindProperty("supplyButtons").arraySize == 3,
            "Three supply choices wired"
        );
        var original = SceneManager.GetActiveScene();
        var randomState = UnityEngine.Random.state;
        float scale = Time.timeScale;
        var cursor = Cursor.lockState;
        bool cursorVisible = Cursor.visible;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var avatar = UnityEngine.Object.Instantiate(source.gameObject);
            avatar.transform.position = Vector3.one * 18000;
            var hp = avatar.GetComponent<Health>();
            var refuge = avatar.GetComponent<PlayerWaterRefuge>();
            var combat = avatar.GetComponent<PlayerCombat>();
            Invoke(hp, "Awake");
            Invoke(refuge, "Awake");
            Invoke(combat, "Awake");
            Invoke(avatar.GetComponent<PlayerAnimation>(), "Awake");
            hp.TakeDamage(30);
            float now = Time.time + 100;
            Vector3 surface;
            zone.TryGetSurfacePoint(wetPoint, out surface);
            Vector3 feet = surface - Vector3.up * 0.2f;
            refuge.TickRecovery(feet, now, 0);
            refuge.TickRecovery(feet, now + 3, 2);
            check(refuge.IsInWater && !refuge.IsHealing && hp.CurrentHealth == 70, "Water conceals but cannot heal before unlock");
            check(refuge.UnlockRecoveryForRun() && !refuge.UnlockRecoveryForRun(), "Ability unlock once per run");
            refuge.TickRecovery(feet, now + 4, 2);
            check(refuge.IsHealing && hp.CurrentHealth == 71, "Slow 0.5 HP per second recovery");
            refuge.ResetForRun();
            check(!refuge.RecoveryUnlocked && !refuge.IsHealing, "Restart removes rewarded ability");
            var ledger = (WeaponAmmo)typeof(PlayerCombat).GetField("ammo", Private).GetValue(combat);
            ledger.SpendRound();
            int total = ledger.Total;
            combat.ApplyRunStats(new BeachRunModel(), 0);
            check(combat.TotalAmmo == total && combat.CurrentAmmo == 29, "Wave stat refresh cannot refill ammunition");
            ledger.AddReserve(60);
            combat.ResetAmmoForRun();
            check(combat.TotalAmmo == 180 && combat.ReserveAmmo == 150, "Actual player restart resets reserve");
            ledger.SpendRound();
            Invoke(combat, "FinishReload");
            check(combat.CurrentAmmo == 29 && combat.ReserveAmmo == 150, "Unsolicited reload completion ignored");
            typeof(PlayerCombat).GetField("<IsReloading>k__BackingField", Private).SetValue(combat, true);
            Invoke(combat, "FinishReload");
            Invoke(combat, "FinishReload");
            check(combat.CurrentAmmo == 30 && combat.ReserveAmmo == 149, "Actual reload callback transfers once");
            ledger.SpendRound();
            typeof(PlayerCombat).GetField("<IsReloading>k__BackingField", Private).SetValue(combat, true);
            combat.CancelActions();
            Invoke(combat, "FinishReload");
            check(combat.CurrentAmmo == 29 && combat.ReserveAmmo == 149, "Cancelled reload cannot consume reserve");
            // Exercise real paid supplies, entirely with synthetic session state.
            var loop = new GameObject("SyntheticSupplyLoop").AddComponent<BeachRunController>();
            var ads = loop.gameObject.AddComponent<BeachRewardedAds>();
            var viewObject = UnityEngine.Object.Instantiate(GameObject.Find("BeachGameUI"));
            var view = viewObject.GetComponent<BeachRunUI>();
            var input = avatar.GetComponent<PlayerInputRouter>();
            Invoke(input, "Awake");
            var enemies = new GameObject("SyntheticEncounter").AddComponent<EnemyDirector>();
            Field(loop, "player", avatar.GetComponent<PlayerController>());
            Field(loop, "combat", combat);
            Field(loop, "playerHealth", hp);
            Field(loop, "waterRefuge", refuge);
            Field(loop, "input", input);
            Field(loop, "director", enemies);
            Field(loop, "view", view);
            Field(loop, "ads", ads);
            Field(loop, "progress", new BeachProgress(160));
            // The real Awake initializes profile before Update; this synthetic loop bypasses Awake.
            Field(loop, "profile", new BeachProfile { tutorialCompleted = true });
            view.Bind(loop);
            loop.Run.Begin();
            var viewSettings = new SerializedObject(view);
            Action<int> clickSupply = index => ((UnityEngine.UI.Button)viewSettings.FindProperty("supplyButtons").GetArrayElementAtIndex(index).objectReferenceValue).onClick.Invoke();
            var closeAd = (UnityEngine.UI.Button)viewSettings.FindProperty("closeAdButton").objectReferenceValue;
            var simulateAd = (UnityEngine.UI.Button)viewSettings.FindProperty("simulateAdButton").objectReferenceValue;
            check(loop.OpenSupply() && Time.timeScale == 0 && !input.GameplayEnabled, "Real supply modal pauses gameplay");
            var ammoButton = (UnityEngine.UI.Button)viewSettings.FindProperty("supplyButtons").GetArrayElementAtIndex(0).objectReferenceValue;
            var hpButton = (UnityEngine.UI.Button)viewSettings.FindProperty("supplyButtons").GetArrayElementAtIndex(1).objectReferenceValue;
            check(
                !ammoButton.gameObject.activeSelf && hpButton.gameObject.activeSelf,
                "Actual view hides unnecessary ammo and offers injury treatment"
            );
            clickSupply(2);
            clickSupply(2);
            check(
                !ads.Pending && !view.AdPlaceholderOpen && refuge.RecoveryUnlocked && loop.Progress.Coins == 124,
                "Water recovery charges 36 once without an ad"
            );
            check(loop.Run.Phase == BeachRunPhase.Combat && input.GameplayEnabled, "Supply resumes gameplay once");
            ledger.Reset(30, 30);
            loop.OpenSupply();
            int beforeAmmo = combat.ReserveAmmo;
            clickSupply(0);
            clickSupply(0);
            check(!ads.Pending && !view.AdPlaceholderOpen, "Ammo requires no ad");
            check(
                combat.ReserveAmmo == beforeAmmo + 60 && loop.Run.Wave == 1 && loop.Progress.Coins == 112,
                "Supply click charges 12 and adds ammo exactly once"
            );
            loop.OpenSupply();
            float beforeHP = hp.CurrentHealth;
            clickSupply(1);
            check(!ads.Pending && !view.AdPlaceholderOpen, "Healing requires no ad");
            check(hp.CurrentHealth == Mathf.Min(100, beforeHP + 30) && loop.Progress.Coins == 96, "Healing charges 16 and caps at max HP");
            loop.OpenSupply();
            check(!hpButton.gameObject.activeSelf, "Full-health actual modal contains no healing card");
            loop.SkipSupply();
            ledger.Reset(30, 0);
            for (int i = 0; i < 30; i++)
            {
                ledger.SpendRound();
            }

            Field(loop, "initialized", true);
            Invoke(loop, "Update");
            check(
                loop.Run.Phase == BeachRunPhase.Supply && ammoButton.gameObject.activeSelf && Time.timeScale == 0,
                "Actual controller automatically asks for zero-ammo supply"
            );
            loop.SkipSupply();
            Invoke(loop, "Update");
            check(
                loop.Run.Phase == BeachRunPhase.Combat && combat.TotalAmmo == 0 && input.GameplayEnabled,
                "Declining gives no ammo and repeated Update does not reopen"
            );
            Field(loop, "initialized", false);
            loop.OpenSupply();
            loop.SkipSupply();
            check(loop.Run.Phase == BeachRunPhase.Combat, "Full inventory cannot trap player in supply modal");
            Invoke(avatar.GetComponent<PlayerController>(), "Awake");
            hp.TakeDamage(2000);
            loop.Run.OpenRevive();
            Field(loop, "reviveRemaining", 15f);
            Field(loop, "progress", new BeachProgress(100, crystals: 1));
            loop.RequestRevive();
            check(
                hp.IsDead && loop.Run.Phase == BeachRunPhase.Revive && loop.Progress.Coins == 100 && loop.Progress.Crystals == 1,
                "Coins cannot pay rescue; insufficient crystals preserve death and wallet"
            );
            Field(loop, "progress", new BeachProgress(100, crystals: 2));
            loop.RequestRevive();
            loop.RequestRevive();
            check(
                !hp.IsDead && hp.CurrentHealth == 50 && loop.Run.Phase == BeachRunPhase.Combat && loop.Progress.Coins == 100 && loop.Progress.Crystals == 0,
                "Rescue restores half health and charges two crystals exactly once"
            );
            check(
                BeachProgressStore.Load().Crystals == 0 && BeachProgressStore.Load().Coins == 100,
                "Crystal rescue wallet persists before benefits"
            );
            var bank = new BeachProgress(10);
            Field(loop, "progress", bank);
            Field(loop, "rewards", new BeachRewardService(bank, BeachProgressStore.Save));
            var offer = (BeachBuild[])typeof(BeachRunController).GetField("choices", Private).GetValue(loop);
            offer[0] = BeachBuild.TideRounds;
            offer[1] = BeachBuild.ElectricEel;
            offer[2] = BeachBuild.TacticalReload;
            loop.Run.OpenBuild();
            loop.ChooseUpgrade(1);
            check(
                loop.Progress.Coins == 10 && loop.Build.Count == 0 && loop.Run.Phase == BeachRunPhase.Upgrade,
                "Unaffordable Build grants nothing and leaves the offer open"
            );
            loop.ChooseUpgrade(0);
            loop.ChooseUpgrade(0);
            check(
                loop.Progress.Coins == 0 && loop.Build.Has(BeachBuild.TideRounds) && loop.Build.Count == 1 && loop.Run.Phase == BeachRunPhase.Combat,
                "Card purchase deducts its displayed cost and double click grants only once"
            );
            check(BeachProgressStore.Load().Coins == 0, "Build payment persisted");
            var supplySource = owner.GetComponent<BeachSupplyDirector>();
            Vector3 p;
            bool found = false;
            for (int i = 0; i < 6; i++)
            {
                if (supplySource.TryChoosePosition(source.transform.position, out p))
                {
                    check(zone.IsDryGround(p) && arena.Contains(p, 2f), "Actual supply position is dry and inside arena");
                    found = true;
                }
            }

            check(found, "Supply can spawn near the actual starting point");
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            UnityEngine.Random.state = randomState;
            Time.timeScale = scale;
            Cursor.lockState = cursor;
            Cursor.visible = cursorVisible;
        }

        return "Supply: " + checks + " Edit Mode checks passed; sea triangles=" + wet + ", land admitted=" + invalid + ". No Play Mode or live save writes.";
    }

    private static void Invoke(object target, string method) => target.GetType().GetMethod(method, Private).Invoke(target, null);

    private static void Field(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
}
