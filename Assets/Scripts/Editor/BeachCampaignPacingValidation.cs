using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Campaign pacing, actual mission transitions and developer/release access checks in Edit Mode.
/// </summary>
public static class BeachCampaignPacingValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Read<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    private static void Invoke(object owner, string name) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, null);

    public static string Rules()
    {
        int checks = 0;
        Action<bool, string> check = (ok, text) =>
        {
            if (!ok) throw new InvalidOperationException(text);
            checks++;
        };
        for (int c = 1; c <= 25; c++)
        {
            for (int wave = 1; wave <= 3; wave++)
            {
                var stage = BeachStageCatalog.Get(c, wave);
                if (stage.Mission == BeachMissionType.Survive || stage.Mission == BeachMissionType.Defend)
                {
                    check(
                        stage.Seconds > 0f && stage.Seconds <= 65f,
                        "Timed holds remain short and do not grow by chapter " + c + "/" + wave
                    );
                }

                check(
                    BeachThreatPlan.Budget(c, wave) == (c == 1 ? wave == 1 ? 3 : wave == 2 ? 6 : 8 : 8 + (c - 1) / 5 * 2 + (wave - 1) * 2),
                    "Original enemy budget preserved " + c + "/" + wave
                );
                check(BeachThreatPlan.Create(c, wave).Length <= 8, "Squad remains bounded " + c + "/" + wave);
            }
        }

        check(
            BeachStageCatalog.Get(1, 3).Task == BeachTaskKind.AutomaticExit && BeachStageCatalog.Get(1, 3).Seconds == 36 && BeachStageCatalog.Get(9, 3).Seconds == 60 && BeachStageCatalog.Get(24, 2).Task == BeachTaskKind.Evacuation,
            "Automatic opening exit, bounded defense and action-driven rescue"
        );
        check(
            BeachStageCatalog.Get(1, 1).Task == BeachTaskKind.PreparedRoute && BeachStageCatalog.Get(1, 2).Count == 1 && BeachStageCatalog.Get(3, 1).Count == 1 && BeachStageCatalog.Get(3, 2).Task == BeachTaskKind.CargoWindow,
            "Early chapters use preparation and recoverable cargo instead of repeated chores"
        );
        check(
            !BeachThreatPlan.Create(2, 3).Contains(BeachEnemyKind.Shield) && BeachThreatPlan.Create(3, 1).Contains(BeachEnemyKind.Shield),
            "Shield flanking introduced after basic controls"
        );
        foreach (float duration in new[] { 60f, 100f, 135f, 200f })
        {
            check(
                BeachMissionPacing.Band(duration * 0.39f, duration) == 0 && BeachMissionPacing.Band(duration * 0.4f, duration) == 1 && BeachMissionPacing.Band(duration * 0.75f, duration) == 2,
                "Three pressure bands " + duration
            );
            check(
                BeachMissionPacing.HeatInterval(1, 0, duration) > BeachMissionPacing.HeatInterval(1, duration, duration) && BeachMissionPacing.Warning(1, duration, duration) >= 1.8f,
                "Early hazards keep readable dodge windows"
            );
        }

        check(
            Enumerable.Range(0, 6).Count(i => BeachMissionPacing.TargetsDepot(i, 0)) == 2 && Enumerable.Range(0, 6).Count(i => BeachMissionPacing.TargetsDepot(i, 1)) == 3 && Enumerable.Range(0, 6).Count(i => BeachMissionPacing.TargetsDepot(i, 2)) == 4,
            "Same six enemies change target priority, never multiply"
        );
        for (int weapon = 1; weapon < BeachWeaponCatalog.Count; weapon++)
        {
            var bank = new BeachProgress(coins: 9999);
            check(!bank.BuyWeapon(weapon) && bank.Coins == 9999, "Coins cannot unlock weapon " + weapon);
            bank = new BeachProgress(coins: 73, crystals: BeachWeaponCatalog.Cost(weapon));
            check(
                bank.BuyWeapon(weapon) && bank.Crystals == 0 && bank.Coins == 73 && !bank.BuyWeapon(weapon),
                "Weapon spends crystals once " + weapon
            );
            BeachProgress restored;
            bool future;
            check(
                BeachSaveRepository.Decode(BeachSaveRepository.Encode(bank), out restored, out future) && restored.OwnsWeapon(weapon),
                "Weapon purchase survives reload " + weapon
            );
            var empty = new BeachProgress();
            check(
                BeachEconomy.OwnsWeapon(empty, weapon, true) && !BeachEconomy.OwnsWeapon(empty, weapon, false) && empty.WeaponMask == 1,
                "Developer access never alters ownership " + weapon
            );
        }

        return checks + " campaign pacing, enemy budgets, pressure bands and weapon currency checks passed.";
    }

    public static string Access()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        int checks = 0;
        Action<bool, string> check = (ok, text) =>
        {
            if (!ok) throw new InvalidOperationException(text);
            checks++;
        };
        bool oldMode = EditorUserBuildSettings.development;
        using (new BeachValidationStorageScope())
        {
            try
            {
                var memory = new BeachEconomyValidation.Memory();
                memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress());
                memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile { tutorialCompleted = true });
                BeachPlatformStorage.EditorValidationStorage = memory;
                EditorUserBuildSettings.development = true;
                using (var fixture = new BeachPhoneUIValidation.Fixture(true))
                {
                    var menu = fixture.Root.GetComponent<BeachMainMenu>();
                    Invoke(menu, "Start");
                    var shop = fixture.Root.GetComponent<BeachShopUI>();
                    Invoke(shop, "Start");
                    shop.Open();
                    string before = BeachSaveRepository.Encode(menu.Progress);
                    for (int i = 0; i < BeachWeaponCatalog.Count; i++)
                    {
                        check(
                            menu.PurchaseWeapon(i) && BeachEconomy.SelectedWeapon(menu.Progress) == i,
                            "Real developer shop selects weapon " + i
                        );
                        check(
                            BeachSaveRepository.Encode(menu.Progress) == before && BeachEconomy.SelectedWeapon(BeachProgressStore.Load()) == i,
                            "Test weapon survives scene wallet reload without a grant " + i
                        );
                    }

                    foreach (var entry in menu.Characters.characters.Where(e => e.Available))
                    {
                        int i = Array.IndexOf(menu.Characters.characters, entry);
                        var cards = Read<Button[]>(menu, "characterButtons");
                        cards[i].onClick.Invoke();
                        check(
                            menu.OwnsCharacter(i) && menu.Profile.selectedCharacter == entry.id && BeachProfileStore.Load().selectedCharacter == entry.id,
                            "One card tap selects and saves developer character " + i
                        );
                        check(
                            BeachSaveRepository.Encode(menu.Progress) == before,
                            "Character test spends no currency and writes no ownership " + i
                        );
                    }

                    check(!menu.PurchaseWeapon(-1) && !menu.PurchaseWeapon(4), "Invalid test weapon rejected");
                    foreach (var size in new[] {
                        new Vector2Int(960, 540),
                        new Vector2Int(1600, 900),
                        new Vector2Int(2400, 1080)
                    })
                    {
                        fixture.Resize(size.x, size.y, new Rect(24, 12, size.x - 60, size.y - 12));
                        shop.Open();
                        fixture.Layout();
                        int count = 0;
                        var errors = new List<string>();
                        BeachPhoneUIValidation.InspectTypography(fixture.Safe.Find("ShopPanel"), "developer " + size, ref count, errors);
                        BeachPhoneUIValidation.InspectTypography(fixture.Safe.Find("Home"), "developer home " + size, ref count, errors);
                        check(errors.Count == 0, "Developer shop labels fit " + size + " " + string.Join(";", errors));
                    }
                }

                EditorUserBuildSettings.development = false;
                using (var fixture = new BeachPhoneUIValidation.Fixture(true))
                {
                    var menu = fixture.Root.GetComponent<BeachMainMenu>();
                    Invoke(menu, "Start");
                    var shop = fixture.Root.GetComponent<BeachShopUI>();
                    Invoke(shop, "Start");
                    shop.Open();
                    check(
                        menu.Profile.selectedCharacter == BeachCharacterCatalog.DefaultId && BeachEconomy.SelectedWeapon(menu.Progress) == 0,
                        "Release falls back from unpurchased test equipment"
                    );
                    for (int i = 1; i < BeachWeaponCatalog.Count; i++)
                    {
                        check(
                            !menu.PurchaseWeapon(i) && !BeachEconomy.OwnsWeapon(menu.Progress, i),
                            "Release empty wallet blocks weapon " + i
                        );
                    }

                    foreach (var entry in menu.Characters.characters.Where(e => e.Available && !e.isDefault))
                    {
                        check(!menu.OwnsCharacter(Array.IndexOf(menu.Characters.characters, entry)), "Release still locks " + entry.id);
                    }

                    menu.Progress.AddCrystals(2);
                    menu.Progress.AddCoins(300);
                    check(
                        menu.PurchaseWeapon(1) && menu.Progress.Crystals == 0 && menu.Progress.Coins == 300,
                        "Real release menu charges only two crystals"
                    );
                    check(
                        menu.PurchaseUpgrade() && menu.Progress.Mastery(1) == 1 && menu.Progress.Coins == 150,
                        "Selected permanent gun still upgrades with coins"
                    );
                    foreach (var size in new[] {
                        new Vector2Int(960, 540),
                        new Vector2Int(1600, 900),
                        new Vector2Int(2400, 1080)
                    })
                    {
                        fixture.Resize(size.x, size.y, new Rect(24, 12, size.x - 60, size.y - 12));
                        shop.Open();
                        fixture.Layout();
                        int count = 0;
                        var errors = new List<string>();
                        BeachPhoneUIValidation.InspectTypography(fixture.Safe.Find("ShopPanel"), "release " + size, ref count, errors);
                        BeachPhoneUIValidation.InspectTypography(fixture.Safe.Find("Home"), "release home " + size, ref count, errors);
                        check(errors.Count == 0, "Release shop labels fit " + size + " " + string.Join(";", errors));
                    }
                }

                return checks + " actual developer/release menu, selection, save isolation and shop text checks passed.";
            }
            finally
            {
                EditorUserBuildSettings.development = oldMode;
            }
        }
    }

    public static void Missions(BeachChapterMission mission, GameObject avatar, Action<bool, string> check)
    {
        var registry = (List<EnemyAI>)typeof(EnemyAI).GetField("activeEnemies", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        var enemies = new List<EnemyAI>();
        try
        {
            mission.Begin(1, 1);
            var points = Read<List<Transform>>(mission, "taskPoints");
            check(
                points.Count == 1 && Read<Transform>(mission, "pilotRouteGate").gameObject.activeSelf,
                "Opening places a signal controlling the return passage"
            );
            avatar.transform.position = points[0].position;
            var blocker = new GameObject("Validation contested defender").AddComponent<EnemyAI>();
            blocker.transform.position = avatar.transform.position;
            registry.Add(blocker);
            enemies.Add(blocker);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(blocker.gameObject, mission.gameObject.scene);
            mission.Tick(2f);
            check(Read<float>(mission, "taskHold") == 0f, "Living enemy prevents route preparation progress");
            blocker.transform.position += Vector3.right * 12f;
            mission.Tick(3.9f);
            check(!mission.ObjectiveComplete, "Route preparation cannot skip hold duration");
            mission.Tick(0.2f);
            check(
                mission.ObjectiveComplete && !Read<Transform>(mission, "pilotRouteGate").gameObject.activeSelf,
                "Signal opens the actual return passage"
            );
            registry.Remove(blocker);
            UnityEngine.Object.DestroyImmediate(blocker.gameObject);
            enemies.Clear();
            mission.Begin(1, 2);
            var cargo = Read<List<GameObject>>(mission, "objectiveObjects").ToArray();
            foreach (var item in cargo)
            {
                typeof(BeachChapterMission).GetMethod("RegisterPickup", Hidden).Invoke(mission, new object[] { item.GetComponent<BeachMissionPickup>() });
                avatar.transform.position = Read<Vector3>(mission, "depotPosition");
                mission.Tick(0.01f);
            }

            check(
                mission.ObjectiveComplete && Read<int>(mission, "objectiveCount") == 1,
                "One prepared return journey completes the cargo stage"
            );
            mission.Begin(1, 3);
            avatar.transform.position = Read<Vector3>(mission, "stageOrigin") + Vector3.right * 500f;
            mission.Tick(1f);
            check(
                Read<float>(mission, "taskLaunch") == 0f && !mission.ObjectiveComplete,
                "Leaving the area does not farm automatic exit time"
            );
            avatar.transform.position = Read<Vector3>(mission, "stageOrigin");
            mission.Tick(35f);
            check(!mission.ObjectiveComplete, "Exit remains unavailable before its short startup finishes");
            avatar.transform.position = Read<List<Transform>>(mission, "taskPoints")[0].position;
            mission.Tick(1.1f);
            check(
                mission.ObjectiveComplete && mission.ProtectedFacility == null,
                "Arriving after startup completes without teaching a second defendable object"
            );
            mission.Begin(2, 2);
            avatar.transform.position = Read<Vector3>(mission, "stageOrigin");
            var depot = Read<GameObject>(mission, "depot");
            for (int i = 0; i < 6; i++)
            {
                var enemy = new GameObject("Validation defender " + i).AddComponent<EnemyAI>();
                registry.Add(enemy);
                enemies.Add(enemy);
            }

            mission.Tick(1f);
            check(enemies.Count(e => e.CombatTarget == depot.transform) == 2, "Early defense directs two of same six enemies to depot");
            float duration = BeachStageCatalog.Get(2, 2).Seconds;
            mission.Tick(duration * 0.45f - 1f);
            check(enemies.Count(e => e.CombatTarget == depot.transform) == 3, "Middle defense changes existing target priorities");
            mission.Tick(duration * 0.45f);
            check(
                enemies.Count(e => e.CombatTarget == depot.transform) == 4 && enemies.Count == 6,
                "Late defense redirects four attackers without adding enemies"
            );
            mission.Tick(0f);
            check(Mathf.Approximately(Read<float>(mission, "objectiveClock"), duration * 0.9f), "Paused time cannot advance defense");
            mission.Tick(duration * 0.1f - 0.1f);
            check(!mission.ObjectiveComplete, "Defense cannot finish early");
            mission.Tick(0.2f);
            check(mission.ObjectiveComplete, "Chapter two defense finishes its authored duration");
            mission.End();
            check(enemies.All(e => e.CombatTarget == avatar.transform), "Leaving defense restores original player targets");
        }
        finally
        {
            mission.End();
            foreach (var enemy in enemies)
            {
                registry.Remove(enemy);
                if (enemy != null)
                {
                    UnityEngine.Object.DestroyImmediate(enemy.gameObject);
                }
            }
        }
    }
}
