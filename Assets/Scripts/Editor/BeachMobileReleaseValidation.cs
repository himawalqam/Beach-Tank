using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BeachMobileReleaseValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private sealed class Store : IBeachStorage
    {
        public bool fail;
        public readonly Dictionary<string, string> data = new Dictionary<string, string>();

        public bool TryRead(string key, out string value)
        {
            data.TryGetValue(key, out value);
            return true;
        }

        public bool TryWrite(string key, string value)
        {
            if (fail) return false;
            data[key] = value;
            return true;
        }
    }

    public static string Run() => BeachValidationStorageScope.Run(Validate);

    private static string Validate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        int count = 0;
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok) throw new InvalidOperationException("Mobile release: " + label);
            count++;
        };
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunUI>(true)).Single();
        var group = view.transform.Find("SafeArea/GameplayHUD").GetComponent<BeachUITransition>();
        var so = new SerializedObject(group);
        check(so.FindProperty("interactiveDuringShow").boolValue, "Authored HUD accepts touches during its animation");
        foreach (var loader in UnityEngine.Object.FindObjectsOfType<BeachSceneLoader>(true))
        {
            var shade = (GameObject)new SerializedObject(loader).FindProperty("arrivalShade").objectReferenceValue;
            check(
                shade != null && !new SerializedObject(shade.GetComponent<BeachUITransition>()).FindProperty("blocksInput").boolValue,
                "Arrival fade does not eat the first touch"
            );
            check(
                shade.GetComponentsInChildren<UnityEngine.UI.Graphic>(true).All(g => !g.raycastTarget),
                "Cosmetic arrival graphics never intercept a pointer"
            );
        }

        var fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var original = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(fixture);
        bool simulation = Input.simulateMouseWithTouches;
        try
        {
            Input.simulateMouseWithTouches = true;
            var old = new GameObject("Old input").AddComponent<PlayerInputRouter>();
            var fresh = new GameObject("New input").AddComponent<PlayerInputRouter>();
            Invoke(old, "Awake");
            Invoke(fresh, "Awake");
            Invoke(old, "OnDestroy");
            UnityEngine.Object.DestroyImmediate(old.gameObject);
            check(!Input.simulateMouseWithTouches, "Destroying the old avatar preserves the new avatar's touch input ownership");
            Invoke(fresh, "OnDestroy");
            UnityEngine.Object.DestroyImmediate(fresh.gameObject);
            check(Input.simulateMouseWithTouches, "The final owner restores the original input setting");
            var screen = new GameObject("Entry HUD", typeof(RectTransform));
            screen.SetActive(false);
            var transition = screen.AddComponent<BeachUITransition>();
            transition.ConfigureInput(true, true);
            transition.Present(true);
            var canvasGroup = screen.GetComponent<CanvasGroup>();
            check(canvasGroup.interactable && canvasGroup.blocksRaycasts, "Opening HUD remains interactive on the first frame");
            Invoke(transition, "OnDisable");
            screen.SetActive(false);
            check(!canvasGroup.interactable && !canvasGroup.blocksRaycasts, "Interrupted fades leave no blocking group");
            var shade = new GameObject("Arrival", typeof(RectTransform));
            shade.SetActive(false);
            transition = shade.AddComponent<BeachUITransition>();
            transition.ConfigureInput(false);
            transition.Present(true);
            check(!shade.GetComponent<CanvasGroup>().blocksRaycasts, "Opening cosmetic fade passes pointer events through");
            var store = new Store();
            var repository = new BeachSaveRepository(store);
            repository.Load(() => new BeachProgress(100));
            BeachPlatformStorage.EditorValidationStorage = store;
            BeachProgressStore.Load();
            var controller = new GameObject("Payment fixture").AddComponent<BeachRunController>();
            Field(controller, "progress", BeachProgressStore.Load());
            var pay = typeof(BeachRunController).GetMethod("TryPay", Hidden);
            check(
                (bool)pay.Invoke(controller, new object[] { 12 }) && controller.Progress.Coins == 88 && BeachProgressStore.Load().Coins == 88,
                "Supplies deduct and persist before granting benefits"
            );
            store.fail = true;
            check(
                !(bool)pay.Invoke(controller, new object[] { 16 }) && controller.Progress.Coins == 88,
                "Save failure rolls back the price without granting a benefit"
            );
            store.fail = false;
            check(
                !(bool)pay.Invoke(controller, new object[] { 89 }) && controller.Progress.Coins == 88,
                "Insufficient funds cannot change the wallet"
            );
            var empty = new BeachProgress();
            check(
                !empty.TrySpendCoins(0) && !empty.TrySpendCoins(-1) && !empty.TrySpendCoins(12),
                "Malformed prices and empty wallet are rejected"
            );
            check(
                BeachEconomy.OwnsCharacter(empty, 0) && !BeachEconomy.OwnsCharacter(empty, 4),
                "Free legacy profile flags do not grant a paid robot"
            );
            var paid = new BeachProgress(2400);
            check(
                paid.BuyCharacter(4, BeachEconomy.CharacterCost(4)) && paid.Coins == 0 && BeachEconomy.OwnsCharacter(paid, 4),
                "Robot purchase consumes exactly its advertised price"
            );
            check(!paid.BuyCharacter(4, 2400), "Repeated robot purchase cannot charge again");
            check(
                Enumerable.Range(1, 5).All(i => BeachEconomy.CharacterCost(i) > 0 && BeachEconomy.CharacterCost(i) <= 2400),
                "Every optional character costs gold; robot has the maximum price"
            );
            var config = Resources.Load<BeachAdConfiguration>("BeachAds");
            check(config != null && !config.Valid, "Missing production ad credentials remain disabled");
            var ads = new GameObject("Missing ads").AddComponent<BeachRewardedAds>();
            check(!ads.CanShow && !ads.IsConfigured, "Android delivery is never advertised without actual account configuration");
            int rewards = 0;
            var gate = new BeachAdGate();
            int id = gate.Begin(w =>
            {
                if (w)
                {
                    rewards++;
                }
            });
            gate.Cancel();
            gate.Complete(id, true);
            check(rewards == 0, "Cancelled SDK callbacks cannot pay rewards");
            check(
                typeof(BeachRuntimeDebugGuard).GetMethod("DisableRuntimeDebugUI").GetCustomAttributes(typeof(RuntimeInitializeOnLoadMethodAttribute), false).Length == 1,
                "Runtime debug menu is disabled before scene loading"
            );
            var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
            var robot = catalog.Find("polyart");
            check(
                robot.novaRadius == 10 && robot.novaProtection == 1.2f && robot.novaTitle == "电磁" && robot.healthMultiplier == 1.3f,
                "Premium robot has electromagnetic range, protection and armor traits"
            );
        }
        finally
        {
            foreach (var transition in fixture.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachUITransition>(true)))
            {
                Invoke(transition, "OnDestroy");
            }

            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(fixture, true);
            Input.simulateMouseWithTouches = simulation;
        }

        return count + " entry-input / payment rollback / hero ownership / ad readiness checks passed without Play Mode";
    }

    private static void Invoke(object o, string m) => o.GetType().GetMethod(m, Hidden).Invoke(o, null);

    private static void Field(object o, string n, object v) => o.GetType().GetField(n, Hidden).SetValue(o, v);
}
