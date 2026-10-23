using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

/// <summary>
/// Boss health, navigation, one mid-fight pickup and purchases in disposable Edit Mode fixtures.
/// </summary>
public static class BeachBossAmmoValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Folder = "Docs/Testing/BossAmmo-20261017";

    private static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Hidden).GetValue(owner);

    private static void Set(object owner, string field, object value) => owner.GetType().GetField(field, Hidden).SetValue(owner, value);

    private static void Call(object owner, string method, params object[] args) => owner.GetType().GetMethod(method, Hidden).Invoke(owner, args);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var log = new List<string>();
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            log.Add("PASS " + name);
        };
        string[] keys = {
            BeachSaveRepository.Key,
            BeachSaveRepository.BackupKey,
            BeachProfileRepository.Key,
            BeachProfileRepository.BackupKey
        };
        var before = keys.Select(k => PlayerPrefs.GetString(k, "<missing>")).ToArray();
        var random = UnityEngine.Random.state;
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        try
        {
            using (new BeachValidationStorageScope())
            {
                using (var f = new BeachPhoneUIValidation.Fixture(false))
                {
                    var target = new GameObject("Boss test target", typeof(CapsuleCollider), typeof(Health));
                    target.GetComponent<CapsuleCollider>().center = Vector3.up;
                    var hp = target.GetComponent<Health>();
                    hp.ResetHealth();
                    var root = new GameObject("Health armor fixture", typeof(Health), typeof(BeachBossController));
                    var boss = root.GetComponent<BeachBossController>();
                    boss.Configure(1, target.transform, null, null, 4);
                    check(
                        boss.Health.MaxHealth == 1290 && boss.ArmorBreaks == 0 && boss.DirectDamageFactor == 0.3f,
                        "First boss begins at 1290 HP and 30% incoming gun damage"
                    );
                    foreach (int layer in new[] { 1, 2, 3 })
                    {
                        float fraction = 1f - layer * 0.25f;
                        boss.Health.TakeDamage(boss.Health.CurrentHealth - boss.Health.MaxHealth * fraction + 0.01f);
                        check(
                            boss.ArmorBreaks == layer && boss.ArmorStunned && boss.DirectDamageFactor == 1f,
                            "Health threshold opens an unarmored stun window " + layer
                        );
                        boss.BreakArmor();
                        check(boss.ArmorBreaks == layer, "Explosions cannot create an extra armor break " + layer);
                        boss.Health.Heal(10);
                        boss.TickEncounter(0f, 0f);
                        check(boss.ArmorStunRemaining == 3f, "Pause and healing never consume or extend stun " + layer);
                        boss.TickEncounter(2.9f, 2.9f);
                        check(boss.ArmorStunned && boss.DirectDamageFactor == 1f, "Stun remains open before three seconds " + layer);
                        boss.TickEncounter(3.01f, 0.11f);
                        check(
                            !boss.ArmorStunned && boss.ArmorClosed && boss.DirectDamageFactor == 0.3f,
                            "Full original armor returns after three seconds " + layer
                        );
                    }

                    boss.Health.Heal(10000);
                    check(boss.ArmorBreaks == 3 && boss.ArmorClosed, "All three windows are spent and full armor remains after healing");
                    boss.Configure(1, target.transform, null, null, 4);
                    boss.Health.TakeDamage(boss.Health.MaxHealth * 0.8f);
                    check(boss.ArmorBreaks == 1, "One large nonlethal hit starts only one stun window");
                    boss.TickEncounter(1, 1);
                    boss.Health.TakeDamage(1);
                    check(
                        boss.ArmorBreaks == 1 && boss.ArmorStunRemaining == 2f,
                        "Damage inside a stun cannot refresh its duration or consume another window"
                    );
                    boss.TickEncounter(3.1f, 2.1f);
                    boss.Health.TakeDamage(1);
                    check(boss.ArmorBreaks == 2, "A crossed threshold remains eligible on later damage after recovery");
                    boss.TickEncounter(6.2f, 3.1f);
                    boss.Health.TakeDamage(1);
                    boss.TickEncounter(9.3f, 3.1f);
                    boss.enabled = false;
                    boss.enabled = true;
                    boss.Health.Heal(1);
                    check(
                        boss.ArmorBreaks == 3 && boss.ArmorClosed,
                        "Disable and enable preserve three spent windows without duplicate subscriptions"
                    );
                    boss.Configure(1, target.transform, null, null, 10);
                    boss.BreakArmor();
                    check(
                        !boss.UsesHealthArmor && boss.DirectDamageFactor == 1f,
                        "Other bosses retain their original explosion armor rules"
                    );
                    var balance = new List<string> {
                        "weapon,available_at_midpoint,midfight_box,shots,remaining,accuracy"
                    };
                    for (int weapon = 0; weapon < BeachWeaponCatalog.Count; weapon++)
                    {
                        foreach (int initial in new[] { 0, 150 })
                        {
                            boss.Configure(1, target.transform, null, null, 4);
                            boss.SetMissionAirControl(true, "");
                            var definition = BeachWeaponCatalog.Get(weapon);
                            var ammo = new WeaponAmmo();
                            ammo.Reset(definition.Magazine, initial);
                            if (initial == 0)
                            {
                                ammo.Restore(0, 0);
                            }

                            boss.Health.TakeDamage(boss.Health.MaxHealth * 0.25f);
                            boss.TickEncounter(3.1f, 3.1f);
                            boss.Health.TakeDamage(boss.Health.MaxHealth * 0.25f);
                            int supply = BeachChapterMission.BossAmmoAmount(1, weapon, boss.Health.MaxHealth, ammo.Total);
                            ammo.AddReserve(supply);
                            int shots = 0;
                            float clock = 3.1f;
                            float effective = definition.Damage * (weapon == 2 ? definition.PelletCount * 0.65f : 1f);
                            while (!boss.Health.IsDead && ammo.Total > 0 && shots < 5000)
                            {
                                if (ammo.Loaded == 0)
                                {
                                    ammo.Reload();
                                    boss.TickEncounter(clock += definition.Reload, definition.Reload);
                                }

                                boss.TickEncounter(clock += definition.FireInterval, definition.FireInterval);
                                check(ammo.SpendRound(), "Finite ammo ledger spends a real round " + weapon + "/" + initial + "/" + shots);
                                shots++;
                                if (shots % 5 < 3)
                                {
                                    boss.Health.TakeDamage(effective * boss.DirectDamageFactor);
                                }
                            }

                            check(
                                boss.Health.IsDead && ammo.Total >= definition.Magazine,
                                "One mid-fight box covers the remaining half at 60% accuracy: " + definition.Trait + " available " + initial + " remaining " + ammo.Total
                            );
                            balance.Add(BeachWeaponCatalog.Title(weapon) + "," + initial + "," + supply + "," + shots + "," + ammo.Total + ",0.60");
                        }
                    }

                    Directory.CreateDirectory(Folder);
                    File.WriteAllLines(Folder + "/AmmoBudget.csv", balance);
                    ValidatePurchases(f, target, check);
                    ValidateNavigation(f, target, check);
                    UnityEngine.Object.DestroyImmediate(root);
                    UnityEngine.Object.DestroyImmediate(target);
                }
            }
        }
        finally
        {
            BeachTouchHitArea.SuspendEditorRefresh = refresh;
            UnityEngine.Random.state = random;
        }

        check(
            before.SequenceEqual(keys.Select(k => PlayerPrefs.GetString(k, "<missing>"))),
            "All four real player save snapshots unchanged"
        );
        check(!EditorApplication.isPlaying, "No Play Mode entered");
        string report = log.Count + " checks passed in Edit Mode\n" + string.Join("\n", log);
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Folder + "/Validation.txt", report);
        return report.Split('\n')[0];
    }

    private static void ValidatePurchases(BeachPhoneUIValidation.Fixture f, GameObject target, Action<bool, string> check)
    {
        var owner = new GameObject("Coin refill controller").AddComponent<BeachRunController>();
        var view = f.Root.GetComponent<BeachRunUI>();
        var combat = target.AddComponent<PlayerCombat>();
        var input = target.AddComponent<PlayerInputRouter>();
        var hp = target.GetComponent<Health>();
        var director = owner.gameObject.AddComponent<EnemyDirector>();
        Set(owner, "view", view);
        Set(owner, "combat", combat);
        Set(owner, "input", input);
        Set(owner, "playerHealth", hp);
        Set(owner, "director", director);
        Set(owner, "initialized", true);
        Set(owner, "profile", new BeachProfile());
        var memory = new BeachEconomyValidation.Memory();
        var repo = new BeachSaveRepository(memory);
        repo.Load(null);
        typeof(BeachProgressStore).GetField("repository", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, repo);
        BeachPlatformStorage.EditorValidationStorage = memory;
        var bank = new BeachProgress(300, crystals: 7);
        Set(owner, "progress", bank);
        Set(owner, "rewards", new BeachRewardService(bank, p => true));
        view.Bind(owner);
        combat.RestoreAmmo(0, 0);
        owner.Run.Begin(4);
        check(owner.OpenSupply(), "Empty weapon opens existing supply UI");
        memory.FailWrite = true;
        owner.ChooseSupply(0);
        memory.FailWrite = false;
        check(
            bank.Coins == 300 && bank.Crystals == 7 && combat.TotalAmmo == 0 && owner.Run.Phase == BeachRunPhase.Supply,
            "Failed wallet write grants no ammunition and deducts nothing"
        );
        owner.ChooseSupply(0);
        check(
            bank.Coins == 150 && bank.Crystals == 7 && combat.ReserveAmmo == 120 && !owner.CrystalConfirmationOpen,
            "150 coins grant exactly 120 reserve rounds without spending crystals"
        );
        owner.ChooseSupply(0);
        check(
            bank.Coins == 150 && combat.ReserveAmmo == 120,
            "Repeated purchase callback after closing cannot double-charge or grant ammo"
        );
        combat.RestoreAmmo(0, 0);
        owner.OpenSupply();
        owner.ChooseSupply(0);
        check(bank.Coins == 0 && combat.ReserveAmmo == 120, "Exactly 150 remaining coins can buy another refill");
        bank.AddCoins(149);
        combat.RestoreAmmo(0, 0);
        owner.OpenSupply();
        owner.ChooseSupply(0);
        check(bank.Coins == 149 && combat.TotalAmmo == 0 && bank.Crystals == 7, "149 coins cannot buy ammo even with sufficient crystals");
        bank.AddCoins(851);
        owner.SkipSupply();
        hp.ResetHealth();
        var hud = f.Safe.Find("GameplayHUD");
        var control = hud.GetComponent<BeachControlLayout>();
        var armor = new GameObject("Armor HUD boss", typeof(Health), typeof(BeachBossController)).GetComponent<BeachBossController>();
        foreach (var size in new[] {
            new Vector2Int(960, 540),
            new Vector2Int(1600, 900),
            new Vector2Int(2400, 1080),
            new Vector2Int(1440, 1080)
        })
        {
            f.Resize(size.x, size.y, new Rect(24, 12, size.x - 60, size.y - 12));
            control.ApplyProfile(new BeachProfile());
            owner.Run.Begin(4);
            owner.Run.ClearWave();
            owner.Run.SkipUpgrade();
            owner.Run.ClearWave();
            owner.Run.SkipUpgrade();
            view.Show(owner.Run, bank, new BeachBuild[3]);
            view.UpdateAmmoRefill(true);
            armor.Configure(1, target.transform, null, null, 4);
            armor.Health.TakeDamage(armor.Health.MaxHealth * 0.51f);
            view.UpdateBoss(armor);
            view.UpdateEncounter(owner.Run, "击败区域 Boss", Vector3.zero, false, 0, 0, false);
            view.UpdateGuidance(null, armor.Mechanic);
            f.Layout();
            CheckText(hud.Find("Wave"), size, check);
            CheckText(hud.Find("BossHUD"), size, check);
            CheckText(hud.Find("RefillAmmo"), size, check);
            Capture(f, "Armor-" + size.x + "x" + size.y + ".png");
            owner.OpenSupply();
            f.Layout();
            var page = f.Safe.Find("SupplyPanel");
            CheckText(page, size, check);
            var button = Get<Button[]>(view, "supplyButtons")[0];
            check(
                button.interactable && button.GetComponentInChildren<TextMeshProUGUI>().text.Contains("150 金币"),
                "Coin price and eligibility agree " + size
            );
            Capture(f, "CoinRefill-" + size.x + "x" + size.y + ".png");
            owner.SkipSupply();
            view.UpdateBoss(null);
        }

        UnityEngine.Object.DestroyImmediate(armor.gameObject);
        Set(owner, "initialized", false);
        UnityEngine.Object.DestroyImmediate(owner.gameObject);
    }

    private static void ValidateNavigation(BeachPhoneUIValidation.Fixture f, GameObject target, Action<bool, string> check)
    {
        Vector3 center = new Vector3(12000, 0, 12000);
        NavMeshData data = null;
        NavMeshDataInstance navigation = default;
        GameObject actor = null;
        GameObject host = null;
        try
        {
            var source = new NavMeshBuildSource {
                shape = NavMeshBuildSourceShape.Box,
                size = new Vector3(90, 0.2f, 90),
                transform = Matrix4x4.TRS(center - Vector3.up * 0.1f, Quaternion.identity, Vector3.one)
            };
            data = NavMeshBuilder.BuildNavMeshData(
                NavMesh.GetSettingsByID(0),
                new List<NavMeshBuildSource> { source },
                new Bounds(center, new Vector3(94, 8, 94)),
                Vector3.zero,
                Quaternion.identity
            );
            navigation = NavMesh.AddNavMeshData(data);
            check(navigation.valid, "Isolated native NavMesh built without Play Mode");
            NavMeshHit floor;
            check(NavMesh.SamplePosition(center, out floor, 2f, NavMesh.AllAreas), "Fixture navigation includes the requested spawn point");
            center = floor.position;
            target.transform.position = center + Vector3.forward * 18;
            target.GetComponent<Health>().ResetHealth();
            actor = UnityEngine.Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/BossDragons/DragonNightmare_Boss.prefab"),
                center,
                Quaternion.identity
            );
            var ai = actor.GetComponent<EnemyAI>();
            var boss = actor.GetComponent<BeachBossController>();
            var agent = actor.GetComponent<NavMeshAgent>();
            Call(ai, "Awake");
            ai.ConfigureTarget(target.transform, null);
            actor.SetActive(true);
            agent.enabled = false;
            actor.transform.position = center;
            agent.enabled = true;
            check(
                agent.agentTypeID == NavMesh.GetSettingsByID(0).agentTypeID,
                "Actual nightmare prefab uses the fixture's native navigation type"
            );
            var status = actor.GetComponent<BeachEnemyStatus>();
            if (status == null)
            {
                status = actor.AddComponent<BeachEnemyStatus>();
            }

            Call(status, "Awake");
            foreach (int fps in new[] { 30, 60, 120 })
            {
                foreach (bool slow in new[] { false, true })
                {
                    boss.SetEncounterActive(false);
                    Call(status, "OnDisable");
                    actor.transform.position = center;
                    target.transform.position = center + Vector3.forward * 18;
                    target.GetComponent<Health>().ResetHealth();
                    boss.Configure(1, target.transform, null, null, 4);
                    if (slow)
                    {
                        status.Slow(100, 0.5f);
                    }

                    float baseSpeed = status.BaseMovementSpeed;
                    Physics.SyncTransforms();
                    Vector3 locked;
                    var filter = new NavMeshQueryFilter {
                        agentTypeID = agent.agentTypeID,
                        areaMask = agent.areaMask
                    };
                    check(
                        EnemyTactics.TryChargeDestination(center, Vector3.forward, 19.5f, filter, null, null, null, new NavMeshPath(), out locked),
                        "Actual native query resolves a straight charge route " + fps + " slow=" + slow
                    );
                    check(
                        Vector3.Distance(center, locked) > 18 && Vector3.Distance(center, locked) <= BeachBossController.HornRushRange + 0.1f,
                        "Charge warning reaches beyond the locked target " + fps + " slow=" + slow
                    );
                    target.transform.position += Vector3.right * 10;
                    Physics.SyncTransforms();
                    float delta = 1f / fps;
                    Vector3 position = center;
                    int frames = 0;
                    bool routeClear = true;
                    while (Vector3.Distance(position, locked) > 0.01f && frames < fps * 6)
                    {
                        Vector3 next = BeachBossController.StepHornRush(position, locked, delta, status.MovementFactor);
                        NavMeshHit edge;
                        if (NavMesh.Raycast(position, next, out edge, filter))
                        {
                            routeClear = false;
                            break;
                        }

                        position = next;
                        frames++;
                    }

                    check(
                        routeClear && Vector3.Distance(position, locked) < 0.01f,
                        "Runtime movement rule reaches native route endpoint in frame simulation at " + fps + " FPS slow=" + slow
                    );
                    check(
                        status.BaseMovementSpeed == baseSpeed,
                        "Rush does not overwrite normal movement or slow state " + fps + " slow=" + slow
                    );
                    check(
                        BeachEnemyArchetype.SegmentDistance(center + Vector3.forward * 18, center, locked) < 0.1f && BeachEnemyArchetype.SegmentDistance(target.transform.position, center, locked) > 2f,
                        "Swept hit can detect the locked target and allows sideways dodging " + fps + " slow=" + slow
                    );
                    check(frames * delta < (slow ? 2.5f : 1.4f), "Rush has a bounded fast travel time " + fps + " slow=" + slow);
                }
            }

            boss.Configure(1, target.transform, null, null, 4);
            actor.transform.position = center;
            target.transform.position = center + Vector3.forward * 18;
            Set(boss, "dragonPhase", 2);
            Set(boss, "dragonSkill", BeachDragonSkill.HornRush);
            boss.SetEncounterActive(false);
            Vector3 stopped = actor.transform.position;
            boss.TickEncounter(Time.time + 10, 2);
            check(
                !boss.DragonActionActive && (actor.transform.position - stopped).sqrMagnitude < 0.001f,
                "Pause cancels rush and leaves no residual movement"
            );
            boss.Configure(1, target.transform, null, null, 4);
            var combat = target.GetComponent<PlayerCombat>();
            combat.RestoreAmmo(0, 0);
            host = new GameObject("One mid-fight boss supply");
            var director = host.AddComponent<EnemyDirector>();
            var mission = host.AddComponent<BeachChapterMission>();
            mission.Configure(director, target.transform, target.GetComponent<Health>(), null, combat);
            typeof(EnemyDirector).GetProperty("ActiveBoss").GetSetMethod(true).Invoke(director, new object[] { boss });
            Set(mission, "chapter", BeachChapterCatalog.Get(4));
            Set(mission, "stage", BeachStageCatalog.Get(4, 3));
            Set(mission, "stageWave", 3);
            Set(mission, "missionRoot", new GameObject("Fixed supply props"));
            Set(mission, "ammoBoxPrefab", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/BeachOverhaul/ammo-case.prefab"));
            Call(mission, "TickBossSupplies");
            check(mission.BossAmmoSpawned == 0, "No free ammo box appears at boss entry");
            boss.Health.TakeDamage(boss.Health.MaxHealth * 0.49f);
            Set(mission, "nextBossAmmoAttempt", 0f);
            Call(mission, "TickBossSupplies");
            check(mission.BossAmmoSpawned == 0, "Mid-fight supply waits until half health");
            boss.Health.TakeDamage(boss.Health.MaxHealth * 0.01f);
            Set(mission, "nextBossAmmoAttempt", 0f);
            Call(mission, "TickBossSupplies");
            check(mission.BossAmmoSpawned == 1, "Exactly one free ammo box appears at half health");
            var props = Get<List<BeachInteractiveProp>>(mission, "props");
            var first = props.Single();
            target.transform.position = first.transform.position;
            check(first.TryUse() && combat.ReserveAmmo == first.AmmoAmount, "Mid-fight pickup is reachable and grants its ammo once");
            check(!first.TryUse(), "Consumed mid-fight box cannot grant ammo twice");
            for (int i = 0; i < 12; i++)
            {
                Set(mission, "nextBossAmmoAttempt", 0f);
                Call(mission, "TickBossSupplies");
            }

            check(mission.BossAmmoSpawned == 1 && props.Count == 1, "Long fight and repeated polling cannot spawn a second free box");
            var propsRoot = Get<GameObject>(mission, "missionRoot");
            Call(mission, "Cleanup");
            check(mission.BossAmmoSpawned == 0 && propsRoot == null, "Cleanup resets the one-box allowance and removes old pickups");
        }
        finally
        {
            if (host != null)
            {
                UnityEngine.Object.DestroyImmediate(host);
            }

            if (actor != null)
            {
                UnityEngine.Object.DestroyImmediate(actor);
            }

            if (navigation.valid)
            {
                navigation.Remove();
            }

            if (data != null)
            {
                UnityEngine.Object.DestroyImmediate(data);
            }
        }
    }

    private static void CheckText(Transform node, Vector2Int size, Action<bool, string> check)
    {
        foreach (var text in node.GetComponentsInChildren<TextMeshProUGUI>())
        {
            text.ForceMeshUpdate();
            check(
                !text.isTextOverflowing,
                "Text stays within frame " + node.name + "/" + text.name + " " + size + " : " + text.text.Replace('\n', ' ')
            );
        }
    }

    private static void Capture(BeachPhoneUIValidation.Fixture f, string name)
    {
        f.Camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = f.Texture;
        var image = new Texture2D(f.Texture.width, f.Texture.height, TextureFormat.RGB24, false);
        try
        {
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Folder + "/" + name, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
