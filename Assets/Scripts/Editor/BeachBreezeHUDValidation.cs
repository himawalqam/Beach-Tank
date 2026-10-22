using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Checks the authored battle Canvas, including runtime clones, without Play Mode or player-save writes.
/// </summary>
public static class BeachBreezeHUDValidation
{
    private const string Folder = "Docs/Testing/BreezeHUD-20261016";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Set(object o, string field, object value) => o.GetType().GetField(field, Hidden).SetValue(o, value);

    private static void Call(object o, string method) => o.GetType().GetMethod(method, Hidden).Invoke(o, null);

    private static T Get<T>(object o, string field) => (T)o.GetType().GetField(field, Hidden).GetValue(o);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var log = new List<string>();
        var failures = new List<string>();
        Action<bool, string> check = (ok, name) =>
        {
            log.Add((ok ? "PASS " : "FAIL ") + name);
            if (!ok)
            {
                failures.Add(name);
            }
        };
        string[] keys = {
            BeachSaveRepository.Key,
            BeachSaveRepository.BackupKey,
            BeachProfileRepository.Key,
            BeachProfileRepository.BackupKey
        };
        string[] before = keys.Select(k => PlayerPrefs.GetString(k, "<missing>")).ToArray();
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        try
        {
            using (new BeachValidationStorageScope())
            {
                using (var f = new BeachPhoneUIValidation.Fixture(false))
                {
                    var view = f.Root.GetComponent<BeachRunUI>();
                    var hud = f.Safe.Find("GameplayHUD");
                    var avatar = new GameObject("Breeze avatar");
                    var hp = avatar.AddComponent<Health>();
                    hp.ResetHealth();
                    var combat = avatar.AddComponent<PlayerCombat>();
                    Get<WeaponAmmo>(combat, "ammo").Reset(30, 50);
                    var refuge = avatar.AddComponent<PlayerWaterRefuge>();
                    var input = avatar.AddComponent<PlayerInputRouter>();
                    input.SetGameplayEnabled(true);
                    var owner = new GameObject("Breeze controller").AddComponent<BeachRunController>();
                    var bank = new BeachProgress(50000, crystals: 999);
                    Set(owner, "progress", bank);
                    Set(owner, "playerHealth", hp);
                    Set(owner, "input", input);
                    Set(owner, "view", view);
                    Set(owner, "rewards", new BeachRewardService(bank, p => true));
                    owner.Rewards.BeginRun();
                    view.Bind(owner);
                    var run = owner.Run;
                    var choices = new[] { BeachBuild.TideRounds, BeachBuild.ElectricEel, BeachBuild.TacticalReload };
                    var control = hud.GetComponent<BeachControlLayout>();
                    var profile = new BeachProfile {
                        dualFire = true
                    };
                    var actions = new[] { "Fire", "Aim", "Jump", "Reload", "Dash", "Nova", "FireLeft" };
                    foreach (var size in new[] {
                        new Vector2Int(960, 540),
                        new Vector2Int(1600, 900),
                        new Vector2Int(2400, 1080),
                        new Vector2Int(1440, 1080)
                    })
                    {
                        string tag = size.x + "x" + size.y;
                        f.Resize(size.x, size.y, new Rect(24, 12, size.x - 60, size.y - 12));
                        control.ApplyProfile(profile);
                        run.Begin(2);
                        view.Show(run, bank, choices);
                        view.UpdateAmmoRefill(true);
                        view.UpdateEncounter(
                            run,
                            "电池已放入 · 按住完成两座供电站的安装",
                            Vector3.forward * 48,
                            false,
                            3,
                            0,
                            false,
                            null,
                            avatar.transform,
                            Quaternion.identity
                        );
                        f.Layout();
                        f.Camera.Render();
                        Rect safe = f.Pixels(f.Safe);
                        Rect mission = f.Pixels((RectTransform)hud.Find("WaveBackdrop"));
                        Rect wallet = f.Pixels((RectTransform)f.Safe.Find("WalletBackdrop"));
                        check(
                            Contains(safe, mission) && mission.width / mission.height >= 3f
                                && mission.height >= f.Canvas.scaleFactor * 92f
                                && mission.height <= f.Canvas.scaleFactor * 152f,
                            "Mission card fits only its visible rows inside the safe area " + tag
                        );
                        check(
                            !mission.Overlaps(wallet) && !mission.Overlaps(f.Pixels((RectTransform)hud.Find("Pause"))),
                            "Mission clears wallet and pause " + tag
                        );
                        foreach (string name in new[] { "Wave", "Encounter", "Guidance" })
                        {
                            CheckText(hud.Find(name), check, tag);
                        }

                        var dock = new[] {
                            "HealthPanel",
                            "CombatHUD",
                            "AdventureHUD/ProgressPanel",
                            "AdventureHUD/XPTrack",
                            "AbilityEnergy",
                            "RefillAmmo"
                        };
                        var bounds = dock.Select(p => f.Pixels((RectTransform)hud.Find(p))).ToArray();
                        for (int i = 0; i < bounds.Length; i++)
                        {
                            check(Contains(safe, bounds[i]), dock[i] + " remains inside safe area " + tag);
                            for (int j = i + 1; j < bounds.Length; j++)
                            {
                                check(!bounds[i].Overlaps(bounds[j]), dock[i] + " clears " + dock[j] + " " + tag);
                            }
                        }

                        for (int i = 0; i < actions.Length; i++)
                        {
                            var button = hud.Find(actions[i]);
                            Rect rect = f.Pixels((RectTransform)button);
                            check(Contains(safe, rect), actions[i] + " inside safe area " + tag);
                            foreach (int k in new[] { 0, 1 })
                            {
                                check(!rect.Overlaps(bounds[k]), actions[i] + " clears " + dock[k] + " " + tag);
                            }

                            for (int j = i + 1; j < actions.Length; j++)
                            {
                                check(
                                    !rect.Overlaps(f.Pixels((RectTransform)hud.Find(actions[j]))),
                                    actions[i] + " clears " + actions[j] + " " + tag
                                );
                            }

                            CheckText(button, check, tag);
                            var hit = f.Raycast(rect.center);
                            check(
                                hit != null && (hit.transform == button || hit.transform.IsChildOf(button)),
                                actions[i] + " receives touches " + tag
                            );
                        }

                        check(
                            hud.Find("Crouch") == null && !hud.Find("Run").gameObject.activeSelf,
                            "Removed crouch and inactive legacy run " + tag
                        );
                        CheckText(hud.Find("HealthPanel"), check, tag);
                        CheckText(hud.Find("CombatHUD"), check, tag);
                        var skillLabel = hud.Find("Nova/Label").GetComponent<TextMeshProUGUI>();
                        string originalTitle = skillLabel.text;
                        foreach (string id in new[] { "casual", "pirate", "baka", "mike", "mona", "ryan", "stylized", "tactical", "polyart" })
                        {
                            skillLabel.text = BeachCharacterAbilities.Get(id).Title;
                            CheckText(skillLabel.transform, check, tag + " skill " + id);
                        }

                        skillLabel.text = "15.0s";
                        CheckText(skillLabel.transform, check, tag + " cooldown");
                        skillLabel.text = originalTitle;
                        CheckText(hud.Find("RefillAmmo"), check, tag);
                        var reload = Get<Image>(hud.Find("CombatHUD").GetComponent<CombatHUD>(), "reloadFill");
                        check(
                            reload != null && reload.transform.IsChildOf(hud.Find("Reload")) && !reload.raycastTarget,
                            "Reload clock remains bound to reload action " + tag
                        );
                        Capture(f, "Combat-" + tag + ".png");
                        for (int chapter = 1; chapter <= BeachChapterCatalog.ChapterCount; chapter++)
                        {
                            run.Begin(chapter);
                            for (int wave = 1; wave <= 3; wave++)
                            {
                                view.UpdateEncounter(run, BeachStageCatalog.Get(chapter, wave).Title, Vector3.zero, false, 3, 0, false);
                                CheckText(hud.Find("Wave"), check, tag + " chapter " + chapter + " stage " + wave);
                                CheckText(hud.Find("Encounter"), check, tag + " chapter " + chapter + " stage " + wave);
                                view.UpdateGuidance("移动摇杆", null);
                                CheckText(hud.Find("Wave"), check, tag + " guided chapter " + chapter + " stage " + wave);
                                view.UpdateGuidance(null, null);
                                run.ClearWave();
                                if (wave < 3)
                                {
                                    run.SkipUpgrade();
                                }
                            }
                        }

                        run.Begin(24);
                        view.Show(run, bank, choices);
                        var bossObject = new GameObject("Breeze boss");
                        var bossHp = bossObject.AddComponent<Health>();
                        bossHp.ResetHealth();
                        var boss = bossObject.AddComponent<BeachBossController>();
                        typeof(BeachBossController).GetProperty("Health").GetSetMethod(true).Invoke(boss, new object[] { bossHp });
                        var ship = new GameObject("Breeze escort");
                        var shipHp = ship.AddComponent<Health>();
                        shipHp.ResetHealth();
                        var escort = ship.AddComponent<BeachEscortMission>();
                        Set(escort, "health", shipHp);
                        view.UpdateBoss(boss);
                        view.UpdateEscort(escort);
                        f.Layout();
                        check(
                            !f.Pixels((RectTransform)hud.Find("BossHUD")).Overlaps(f.Pixels((RectTransform)hud.Find("EscortHUD"))),
                            "Boss and escort bars stack separately " + tag
                        );
                        CheckText(hud.Find("BossHUD"), check, tag);
                        CheckText(hud.Find("EscortHUD"), check, tag);
                        Capture(f, "Boss-Escort-" + tag + ".png");
                        view.UpdateBoss(null);
                        view.UpdateEscort(null);
                        UnityEngine.Object.DestroyImmediate(bossObject);
                        UnityEngine.Object.DestroyImmediate(ship);
                        foreach (string page in new[] {
                            "PausePanel",
                            "SupplyPanel",
                            "AmmoOnly",
                            "UpgradePanel",
                            "RecoveryCards",
                            "RevivePanel",
                            "CrystalConfirmation",
                            "AdPlaceholderPanel",
                            "ResultPanel",
                            "VictoryPanel",
                            "ControlLayoutPanel"
                        })
                        {
                            run.Begin(2);
                            hp.ResetHealth();
                            view.Show(run, bank, choices);
                            if (page == "PausePanel")
                            {
                                run.Pause();
                                view.Show(run, bank, choices);
                            }

                            if (page == "SupplyPanel" || page == "AmmoOnly")
                            {
                                hp.TakeDamage(30);
                                run.OpenSupply();
                                view.Show(run, bank, choices);
                                view.ShowSupply(combat, hp, refuge, "每次购买一项 · 金币 50000 · 海晶 999", page == "AmmoOnly", 50000, 999);
                            }

                            if (page == "UpgradePanel" || page == "RecoveryCards")
                            {
                                if (page == "RecoveryCards")
                                {
                                    hp.TakeDamage(70);
                                }

                                run.OpenBuild();
                                view.Show(run, bank, choices);
                            }

                            if (page == "RevivePanel")
                            {
                                run.OpenRevive();
                                view.Show(run, bank, choices);
                                view.SetReviveOffer(true, true, 999);
                                view.UpdateRevive(15);
                            }

                            if (page == "CrystalConfirmation")
                            {
                                view.ConfirmCrystalPurchase("弹药补给 · 恢复 120 发备弹", 1, 999, () =>
                                {
                                });
                            }

                            if (page == "AdPlaceholderPanel")
                            {
                                view.ShowRewardAd(null, "完整观看可领取奖励");
                            }

                            if (page == "ResultPanel" || page == "VictoryPanel")
                            {
                                if (page == "ResultPanel")
                                {
                                    run.Fail();
                                }
                                else
                                {
                                    run.ClearWave();
                                    run.SkipUpgrade();
                                    run.ClearWave();
                                    run.SkipUpgrade();
                                    run.ClearWave();
                                }

                                owner.Rewards.SealResult(run.EarnedCoins);
                                view.Show(run, bank, choices);
                            }

                            if (page == "ControlLayoutPanel")
                            {
                                view.ControlsEditor.Open(profile);
                            }

                            f.Layout();
                            f.Camera.Render();
                            string panel = page == "AmmoOnly" ? "SupplyPanel" : page == "RecoveryCards" ? "UpgradePanel" : page == "VictoryPanel" ? "ResultPanel" : page;
                            var root = f.Safe.Find(panel);
                            check(root.gameObject.activeSelf, page + " opens " + tag);
                            var card = root.Find("Card");
                            if (card != null)
                            {
                                check(Contains(safe, f.Pixels((RectTransform)card)), page + " card inside safe area " + tag);
                            }

                            CheckText(root, check, tag + " " + page);
                            var hit = f.Raycast(new Vector2(3, 3));
                            check(
                                hit != null && (hit.transform == root || hit.transform.IsChildOf(root)),
                                page + " shade blocks gameplay outside safe area " + tag
                            );
                            Capture(f, page + "-" + tag + ".png");
                            if (page == "ControlLayoutPanel")
                            {
                                BeachUITransition.Set(root.gameObject, false, true);
                            }

                            if (page == "CrystalConfirmation")
                            {
                                view.CloseCrystalConfirmation();
                            }
                        }
                    }

                    check(
                        f.Root.GetComponentsInChildren<Transform>(true).All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0),
                        "Battle UI has no missing scripts"
                    );
                    check(!EditorApplication.isPlaying, "Editor remained outside Play Mode");
                }
            }
        }
        finally
        {
            BeachTouchHitArea.SuspendEditorRefresh = refresh;
        }

        check(before.SequenceEqual(keys.Select(k => PlayerPrefs.GetString(k, "<missing>"))), "All four real save snapshots unchanged");
        Directory.CreateDirectory(Folder);
        string report = log.Count + " checks, " + failures.Count + " failures\n" + string.Join("\n", log);
        File.WriteAllText(Folder + "/Validation.txt", report);
        return failures.Count == 0 ? report.Split('\n')[0] : report.Split('\n')[0] + "\n" + string.Join("\n", failures.Distinct());
    }

    private static bool Contains(Rect outer, Rect inner) => inner.xMin >= outer.xMin - 1 && inner.yMin >= outer.yMin - 1 && inner.xMax <= outer.xMax + 1 && inner.yMax <= outer.yMax + 1;

    private static void CheckText(Transform node, Action<bool, string> check, string tag)
    {
        foreach (var text in node.GetComponentsInChildren<TextMeshProUGUI>())
        {
            text.ForceMeshUpdate();
            check(!text.isTextOverflowing, "Text fits " + node.name + "/" + text.name + " " + tag + " : " + text.text.Replace('\n', ' '));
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
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Folder + "/" + name, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
