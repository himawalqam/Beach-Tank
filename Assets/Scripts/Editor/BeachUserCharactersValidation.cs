using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Real roster, retargeted animation and build-mode purchase checks in Edit Mode.
/// </summary>
public static class BeachUserCharactersValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("User characters: " + label);
        checks++;
    }

    private static void Invoke(object target, string method) => target.GetType().GetMethod(method, Hidden).Invoke(target, null);

    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Hidden).GetValue(target);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        return BeachValidationStorageScope.Run(Validate);
    }

    private static string Validate()
    {
        checks = 0;
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        Check(catalog.characters.Length == 12 && catalog.characters.Select(e => e.id).Distinct().Count() == 12, "12 unique characters");
        Check(
            AssetDatabase.GetAssetPath(catalog.characters[4].playerPrefab) == BeachCharacterRevisionSetup.Robot,
            "Original robot stays in ownership slot 4"
        );
        foreach (var entry in catalog.characters)
        {
            Check(BeachCharacterBinding.Compatible(entry.playerPrefab) && entry.portrait != null, "Playable and visible " + entry.id);
            if (entry.id == "polyart") continue;
            Check(
                AssetDatabase.GetAssetPath(entry.playerPrefab).StartsWith(BeachUserCharactersSetup.Output),
                "Only supplied human models " + entry.id
            );
            var actor = UnityEngine.Object.Instantiate(entry.playerPrefab);
            try
            {
                var a = actor.GetComponent<Animator>();
                a.Rebind();
                a.Update(0);
                a.SetLayerWeight(1, 0);
                Check(
                    a.avatar.isHuman && a.avatar.isValid && !a.applyRootMotion && actor.transform.localScale == Vector3.one,
                    "Rig and physics scale " + entry.id
                );
                Check(
                    actor.GetComponentsInChildren<Renderer>().All(r => r.sharedMaterials.All(m => m != null && m.shader.isSupported)),
                    "Supported materials " + entry.id
                );
                foreach (var state in new[] { "Idle_Guard_AR", "Run_guard_AR", "WalkFront_Shoot_AR", "WalkBack_Shoot_AR", "Idle_Ducking_AR" })
                {
                    a.Play(state, 0, 0.3f);
                    a.Update(0.05f);
                    var bounds = BeachUserCharactersSetup.BakedBounds(actor);
                    Check(
                        bounds.size.y > 0.7f && bounds.size.y < 2.4f && bounds.size.x < 2.2f,
                        "Retargeted pose remains human-sized " + entry.id + " / " + state
                    );
                    Check(
                        Mathf.Abs(bounds.center.x) < 0.35f && Mathf.Abs(bounds.center.z) < 0.5f,
                        "Pose stays on capsule " + entry.id + " / " + state
                    );
                }

                a.Play("Idle_Guard_AR", 0, 0.3f);
                a.SetLayerWeight(1, 1);
                a.Play("Idle_Shoot_Ar", 1, 0.3f);
                a.Update(0.1f);
                var combat = actor.GetComponent<PlayerCombat>();
                var muzzle = Get<Transform>(combat, "firePoint");
                Check(muzzle.IsChildOf(a.GetBoneTransform(HumanBodyBones.RightHand)), "Owned rifle on hand " + entry.id);
                Check(
                    Vector3.Dot(muzzle.forward, actor.transform.forward) > 0.8f && muzzle.position.y > 0.6f && muzzle.position.y < 1.8f,
                    "Rifle firing pose " + entry.id
                );
                var overrideController = a.runtimeAnimatorController as AnimatorOverrideController;
                var source = BeachUserCharactersSetup.Sources.Single(s => s.id == entry.id);
                if (source.slug == "arisa" || source.slug == "souta" || source.slug == "yong")
                {
                    var pairs = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<AnimationClip, AnimationClip>>();
                    overrideController.GetOverrides(pairs);
                    foreach (var names in new[] {
                        new[] { "Idle_Guard_AR", "NewIdle" },
                        new[] { "Run_guard_AR", "NewRun" },
                        new[] { "WalkFront_Shoot_AR", "NewWalk" },
                        new[] { "WalkBack_Shoot_AR", "NewWalkBack" },
                        new[] { "Jump", "NewJump" }
                    })
                    {
                        Check(
                            pairs.Any(p => p.Key.name == names[0] && p.Value != null && p.Value.name == names[1] && p.Value.humanMotion),
                            "Native animation priority " + entry.id + " / " + names[1]
                        );
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(actor);
            }
        }

        var empty = new BeachProgress();
        foreach (int i in Enumerable.Range(0, 12))
        {
            Check(BeachEconomy.OwnsCharacter(empty, i, true), "Developer access " + i);
            Check(BeachEconomy.OwnsCharacter(empty, i, false) == (i == 0), "Release ownership " + i);
            if (i == 0) continue;
            int cost = BeachEconomy.CharacterCost(i);
            var bank = new BeachProgress(cost);
            Check(cost > 0 && bank.BuyCharacter(i, cost) && bank.Coins == 0 && !bank.BuyCharacter(i, cost), "Release charges once " + i);
            BeachProgress restored;
            bool future;
            Check(
                BeachSaveRepository.Decode(BeachSaveRepository.Encode(bank), out restored, out future) && restored.OwnsCharacter(i) && !future,
                "Extended ownership save " + i
            );
        }

        BeachProgress decoded;
        bool newer;
        string old = BeachSaveRepository.Encode(new BeachProgress(1260, 3, 3, 1, 63)).Replace("\"version\":5", "\"version\":4");
        Check(
            BeachSaveRepository.Decode(old, out decoded, out newer) && decoded.Coins == 1260 && decoded.CharacterMask == 63 && !decoded.OwnsCharacter(6),
            "v4 preserves purchases without granting new characters"
        );
        Check(!BeachSaveRepository.Decode("{\"version\":6}", out decoded, out newer) && newer, "Future saves protected");
        Check(
            BeachRuntimeCapabilities.ChapterLimit(true, 1) == 25 && BeachRuntimeCapabilities.ChapterLimit(false, 1) == 1,
            "Developer chapters versus release sequence"
        );
        bool mode = EditorUserBuildSettings.development;
        try
        {
            BeachProgressStore.Load();
            BeachProgressStore.Save(new BeachProgress());
            BeachProfileStore.Load();
            BeachProfileStore.Save(new BeachProfile());
            EditorUserBuildSettings.development = true;
            using (var fixture = new BeachPhoneUIValidation.Fixture(true))
            {
                var menu = fixture.Root.GetComponent<BeachMainMenu>();
                Invoke(menu, "Start");
                var shop = fixture.Root.GetComponent<BeachShopUI>();
                Invoke(shop, "Start");
                Check(
                    Get<Button[]>(menu, "characterButtons").Length == 12 && Get<Button[]>(shop, "characters").Length == 12,
                    "Both complete UI rosters"
                );
                string before = BeachSaveRepository.Encode(menu.Progress);
                foreach (int i in Enumerable.Range(0, 12))
                {
                    Check(
                        menu.OwnsCharacter(i) && menu.PurchaseCharacter(i) && menu.Profile.selectedCharacter == catalog.characters[i].id,
                        "Actual developer selection " + i
                    );
                }

                Check(
                    BeachSaveRepository.Encode(menu.Progress) == before && BeachProgressStore.Load().CharacterMask == 1,
                    "Developer selection never spends or permanently grants purchases"
                );
                Check(
                    BeachProfileStore.Load().selectedCharacter == catalog.characters[11].id,
                    "Developer selection survives profile reload"
                );
            }

            EditorUserBuildSettings.development = false;
            using (var fixture = new BeachPhoneUIValidation.Fixture(true))
            {
                var menu = fixture.Root.GetComponent<BeachMainMenu>();
                Invoke(menu, "Start");
                Check(
                    menu.Profile.selectedCharacter == "default" && !menu.OwnsCharacter(11) && !menu.PurchaseCharacter(11),
                    "Release still locks developer-selected unpurchased characters"
                );
                Check(menu.Progress.Coins == 0 && menu.Progress.CharacterMask == 1, "Release wallet intact");
            }
        }
        finally
        {
            EditorUserBuildSettings.development = mode;
        }

        return checks + " supplied-model / animation / save migration / developer and release ownership checks passed without Play Mode";
    }
}
