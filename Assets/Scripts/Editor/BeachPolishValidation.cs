using System;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class BeachPolishValidation
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Invoke(object target, string method) => target.GetType().GetMethod(method, Private).Invoke(target, null);

    private static void Field(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);

    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Private).GetValue(target);

    public static string Run() => BeachValidationStorageScope.Run(RunIsolated);

    private static string RunIsolated()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");
        int count = 0;
        Action<bool, string> check = (pass, name) =>
        {
            if (!pass) throw new InvalidOperationException("Polish: " + name);
            count++;
        };
        if (BeachPlatformStorage.EditorValidationStorage == null) throw new InvalidOperationException("Memory storage required.");
        BeachProgressStore.Load();
        BeachProgressStore.Save(new BeachProgress(1260, 5));
        BeachProfileStore.Load();
        BeachProfileStore.Save(new BeachProfile { unlockedChapter = 3 });
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        check(
            catalog.characters.Length == BeachProgress.CharacterCount && catalog.characters.Select(e => e.id).Distinct().Count() == BeachProgress.CharacterCount,
            "Complete unique character roster"
        );
        check(
            catalog.Find("polyart") != null && BeachMainMenu.CharacterCost(4) == 2400 && Enumerable.Range(1, 5).All(i => BeachMainMenu.CharacterCost(i) > 0),
            "Only the default is free; Polyart is the most expensive"
        );
        check(catalog.Find("casual") != null, "Original casual model retained alongside swimsuit variants");
        foreach (var entry in catalog.characters)
        {
            check(
                entry.Available && entry.portrait != null && BeachCharacterBinding.Compatible(entry.playerPrefab),
                "Full playable prefab and portrait: " + entry.id
            );
            check(!string.IsNullOrEmpty(entry.specialty), "Specialty shown: " + entry.id);
            var avatar = UnityEngine.Object.Instantiate(entry.playerPrefab);
            var host = new GameObject("CharacterPolishFixture");
            try
            {
                var health = avatar.GetComponent<Health>();
                var combat = avatar.GetComponent<PlayerCombat>();
                Invoke(health, "Awake");
                Invoke(combat, "Awake");
                var run = host.AddComponent<BeachRunController>();
                Field(run, "characters", catalog);
                Field(run, "profile", new BeachProfile { selectedCharacter = entry.id });
                Field(run, "progress", new BeachProgress());
                var adventure = host.AddComponent<BeachAdventure>();
                adventure.Configure(run, avatar.GetComponent<PlayerController>(), combat, health, avatar.GetComponent<PlayerInputRouter>());
                adventure.Begin();
                check(Mathf.Abs(health.MaxHealth - 100f * entry.healthMultiplier) < 0.01f, "Character health applies once: " + entry.id);
                adventure.Begin();
                check(Mathf.Abs(health.MaxHealth - 100f * entry.healthMultiplier) < 0.01f, "Restart does not compound health: " + entry.id);
                check(
                    Mathf.Abs(Get<float>(avatar.GetComponent<PlayerController>(), "characterMovement") - entry.movementMultiplier) < 0.001f,
                    "Character movement: " + entry.id
                );
                var model = new BeachRunModel();
                model.Begin();
                combat.ApplyRunStats(model, 0);
                check(Mathf.Abs(Get<float>(combat, "shotDamage") - 10f) < 0.001f, "Balanced base shot: " + entry.id);
                check(Mathf.Abs(Get<float>(combat, "reloadTime") - 2f * entry.reloadMultiplier) < 0.001f, "Character reload: " + entry.id);
                combat.ApplyRunStats(model, 5);
                check(Mathf.Abs(Get<float>(combat, "shotDamage") - 13f) < 0.001f, "Permanent reinforcement retained: " + entry.id);
                combat.ConfigureAdventure(0, 15);
                check(Mathf.Abs(Get<float>(combat, "shotDamage") - 17.55f) < 0.01f, "Level damage curve: " + entry.id);
                check(
                    Mathf.Abs(Get<float>(adventure, "dashDuration") - entry.dashCooldown) < 0.001f && Mathf.Abs(Get<float>(adventure, "novaDuration") - entry.novaCooldown) < 0.001f,
                    "Skill cooldown identity: " + entry.id
                );
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                UnityEngine.Object.DestroyImmediate(avatar);
            }
        }

        var pirate = new BeachAdventureModel();
        check(pirate.Defeat(false, 1) == 3 && pirate.Defeat(true, 1) == 16, "Lower rewards accept a bounded treasure bonus");
        check(BeachLookSettings.Scale(new Vector2(2, 3), 2, 0.5f, false, false) == new Vector2(4, 6), "Sensitivity applied once");
        check(
            BeachLookSettings.Scale(new Vector2(2, 3), 2, 0.5f, true, true) == new Vector2(2, -3),
            "Aim and invert preserve horizontal direction"
        );
        var profile = BeachProfileStore.Load();
        check(
            profile.mouseSensitivity == 1f && profile.touchSensitivity == 1f && profile.aimSensitivity == 0.75f,
            "Legacy profile gains defaults"
        );
        profile.mouseSensitivity = 2;
        profile.touchSensitivity = 0.5f;
        profile.aimSensitivity = 0.6f;
        profile.invertLookY = true;
        BeachProfile decodedProfile;
        bool future;
        check(
            BeachProfileRepository.Decode(BeachProfileRepository.Encode(profile), out decodedProfile, out future) && decodedProfile.touchSensitivity == 0.5f && decodedProfile.invertLookY,
            "Sensitivity round trip"
        );
        profile.mouseSensitivity = float.NaN;
        check(!BeachProfileRepository.Decode(BeachProfileRepository.Encode(profile), out decodedProfile, out future), "NaN rejected");
        var bank = new BeachProgress(500);
        check(bank.BuyCharacter(5, 120) && bank.Coins == 380 && !bank.BuyCharacter(5, 120), "Sixth character charges once");
        BeachProgress decoded;
        string snapshot = BeachSaveRepository.Encode(bank);
        check(
            BeachSaveRepository.Decode(snapshot, out decoded, out future) && decoded.OwnsCharacter(5) && decoded.Coins == 380,
            "Extended character wallet round trip"
        );
        string old = BeachEconomyValidation.LegacyWallet(3, 1260, 5);
        check(
            BeachSaveRepository.Decode(old, out decoded, out future) && decoded.Coins == 2510 && decoded.Mastery(0) == 0,
            "v3 wallet refund compatibility"
        );
        var scene = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        var original = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachMainMenu>(true)).Single();
        var clone = UnityEngine.Object.Instantiate(original.gameObject);
        try
        {
            clone.GetComponent<Canvas>().enabled = false;
            var menu = clone.GetComponent<BeachMainMenu>();
            Invoke(menu, "Start");
            check(!menu.OwnsCharacter(4), "Polyart requires a gold purchase");
            Get<Button[]>(menu, "characterButtons")[4].onClick.Invoke();
            Get<Button>(menu, "unlockCharacter").onClick.Invoke();
            check(menu.Profile.selectedCharacter == "default", "Insufficient funds cannot select the robot through button callbacks");
            check(menu.Progress.Coins == 1260, "Failed selection does not charge coins");
            check(
                Get<Button[]>(menu, "characterButtons").Length == BeachProgress.CharacterCount && Get<Button[]>(clone.GetComponent<BeachShopUI>(), "characters").Length == BeachProgress.CharacterCount,
                "Both UI rosters contain every character"
            );
            var layout = clone.GetComponentInChildren<BeachLayoutEditor>(true);
            layout.Open(menu.Profile);
            foreach (string field in new[] { "mouseSlider", "touchSlider", "aimSlider" })
            {
                var slider = Get<Slider>(layout, field);
                var rect = (RectTransform)slider.transform;
                var card = (RectTransform)slider.transform.parent;
                float visualHeight = (rect.anchorMax.y - rect.anchorMin.y) * (card.anchorMax.y - card.anchorMin.y) * 540;
                float hitHeight = new SerializedObject(slider.GetComponent<BeachTouchHitArea>()).FindProperty("minimum").floatValue * 540f / 900f;
                check(
                    slider.GetComponent<Image>().raycastTarget && Mathf.Max(visualHeight, hitHeight) >= 44,
                    "Full slider touch area at 960 by 540: " + field
                );
            }

            Get<Slider>(layout, "touchSlider").value = 1.8f;
            Get<Slider>(layout, "mouseSlider").value = 1.4f;
            Get<Button>(layout, "cancelButton").onClick.Invoke();
            check(menu.Profile.touchSensitivity == 1f, "Cancel discards sensitivity draft");
            layout.Open(menu.Profile);
            Get<Slider>(layout, "touchSlider").value = 1.8f;
            Get<Slider>(layout, "mouseSlider").value = 1.4f;
            Get<Button>(layout, "saveButton").onClick.Invoke();
            check(
                menu.Profile.touchSensitivity == 1.8f && BeachProfileStore.Load().mouseSensitivity == 1.4f,
                "Actual settings Save callback commits draft"
            );
            layout.Open(menu.Profile);
            Get<Button>(layout, "resetButton").onClick.Invoke();
            check(
                Get<Slider>(layout, "aimSlider").value == 0.75f && !Get<Toggle>(layout, "invertToggle").isOn,
                "Reset includes sensitivity"
            );
            Get<Button>(layout, "closeButton").onClick.Invoke();
            check(!layout.gameObject.activeSelf, "Settings corner exit works");
            var input = new GameObject("SettingsInputFixture").AddComponent<PlayerInputRouter>();
            try
            {
                input.ApplySettings(menu.Profile);
                check(input.TouchSensitivity == 1.8f && input.MouseSensitivity == 1.4f, "Saved profile reaches input router");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(input.gameObject);
            }

            Get<Button>(menu, "supportButton").onClick.Invoke();
            check(
                Get<GameObject>(menu, "adPanel").activeSelf && !clone.GetComponent<BeachRewardedAds>().Pending && !Get<Button>(menu, "simulateAd").gameObject.activeSelf,
                "Unconfigured support cannot pretend to show an ad"
            );
            Get<Button>(menu, "skipAd").onClick.Invoke();
            var ads = clone.GetComponent<BeachRewardedAds>();
            Field(ads, "placeholderOnly", false);
            Field(ads, "adUnitId", "editor-test-unit");
            Get<Button>(menu, "supportButton").onClick.Invoke();
            check(ads.Pending, "Configured support dispatches to rewarded flow");
            ads.SimulateCompleted();
            check(
                !ads.Pending && !Get<GameObject>(menu, "adPanel").activeSelf && menu.Progress.Coins == 1260,
                "Support completion thanks author without charging or granting gameplay items"
            );
            Get<Button>(menu, "exitButton").onClick.Invoke();
            check(Get<GameObject>(menu, "exitPanel").activeSelf, "Exit opens confirmation");
            Get<Button>(menu, "confirmExit").onClick.Invoke();
            check(!EditorApplication.isPlaying, "Editor exit never quits or enters Play Mode");
            Get<Button>(menu, "cancelExit").onClick.Invoke();
            check(!Get<GameObject>(menu, "exitPanel").activeSelf, "Exit cancel returns to lobby");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(clone);
        }

        var mushroom = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/FreeArt/Mushroom_Enemy.prefab");
        var collider = mushroom.GetComponent<CapsuleCollider>();
        check(
            collider.direction == 1 && collider.center.y > 0.7f && collider.height > 1.5f && collider.radius > 0.5f,
            "Mushroom upright collider matches animated two metre model"
        );
        Bounds bounds;
        BeachCollisionGeometry.TryLocalBounds(mushroom, out bounds);
        check((collider.center - bounds.center).magnitude < 0.03f, "Mushroom renderer and collider share bounds");
        var target = UnityEngine.Object.Instantiate(mushroom, new Vector3(500, 0, 500), Quaternion.identity);
        try
        {
            Physics.SyncTransforms();
            RaycastHit hit;
            check(
                target.GetComponent<CapsuleCollider>().Raycast(new Ray(new Vector3(500, collider.center.y, 495), Vector3.forward), out hit, 10),
                "Static shot ray reaches mushroom body"
            );
            check(
                !target.GetComponent<CapsuleCollider>().Raycast(new Ray(new Vector3(503, collider.center.y, 495), Vector3.forward), out hit, 10),
                "Static shot outside body misses"
            );
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(target);
        }

        check(!EditorApplication.isPlaying, "No Play Mode");
        return count + " character/settings/balance/support/collision checks passed in Edit Mode.";
    }
}
