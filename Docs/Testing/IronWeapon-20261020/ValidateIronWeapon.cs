using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ValidateIronWeapon
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly List<string> log = new List<string>();

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
        log.Add("PASS " + label);
    }

    private static void Call(object owner, string name) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, null);

    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    public static string Poses()
    {
        string report = BeachWeaponAimValidation.Validate(true);
        File.WriteAllText("Docs/Testing/IronWeapon-20261020/AllWeaponPoses.txt", report);
        return report.Split('\n')[0];
    }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        log.Clear();
        var original = SceneManager.GetActiveScene();
        var random = UnityEngine.Random.state;
        UnityEngine.Random.InitState(20261020);
        try
        {
            Economy();
            PhysicsAndSkill();
            Shop();
            Check(SceneManager.GetActiveScene() == original && !EditorApplication.isPlaying, "Original scene restored; no Play Mode");
            string report = log.Count + " iron weapon/skill/save/shop checks passed; Edit Mode.\n" + string.Join("\n", log);
            File.WriteAllText("Docs/Testing/IronWeapon-20261020/Validation.txt", report);
            return report.Split('\n')[0];
        }
        catch (Exception e)
        {
            File.WriteAllText("Docs/Testing/IronWeapon-20261020/ValidationFailure.txt", e.ToString() + "\n" + string.Join("\n", log));
            throw;
        }
        finally
        {
            UnityEngine.Random.state = random;
        }
    }

    private static void Economy()
    {
        BeachProgress p;
        bool future;
        Check(
            BeachSaveRepository.Decode(File.ReadAllText("Docs/Testing/IronWeapon-20261020/LegacyWallet-v8.json"), out p, out future) && !future,
            "Existing five-weapon v8 save decodes"
        );
        Check(
            p.Coins == 317 && p.Crystals == 20 && p.WeaponMask == 31 && p.SelectedWeapon == 4 && p.CharacterMask == 4095,
            "Existing currency, ownership, selection and characters preserved"
        );
        Check(p.CopyMastery().SequenceEqual(new[] { 1, 2, 3, 1, 2, 0 }), "Existing five mastery slots preserved; new slot starts at zero");
        Check(!p.OwnsWeapon(5), "New weapon does not silently alter existing purchases");
        var coin = new BeachProgress(coins: 1000, weapons: 31, crystals: 10);
        Check(
            coin.BuyWeapon(5, true) && coin.Coins == 300 && coin.Crystals == 10 && coin.SelectedWeapon == 5,
            "Coin purchase unlocks and equips the actual sixth weapon"
        );
        Check(!coin.BuyWeapon(5, true) && coin.Coins == 300, "Duplicate purchase spends nothing");
        var crystal = new BeachProgress(coins: 317, weapons: 31, crystals: 10);
        Check(crystal.BuyWeapon(5) && crystal.Coins == 317 && crystal.Crystals == 6, "Crystal purchase uses the listed price");
        Check(
            BeachSaveRepository.Decode(BeachSaveRepository.Encode(coin), out p, out future) && p.WeaponMask == 63 && p.SelectedWeapon == 5,
            "Six-weapon v9 save roundtrip"
        );
        Check(coin.BuyMastery(5) && coin.Mastery(5) == 1, "Sixth weapon has independent mastery");
        Check(
            Enumerable.Range(0, 6).Select(BeachStylizedGunSetup.ModelPath).Distinct().Count() == 6,
            "Six distinct model prefabs match the catalog"
        );
        foreach (int i in Enumerable.Range(0, 6))
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BeachStylizedGunSetup.ModelPath(i));
            Check(
                model != null && model.transform.Find("RightHandContact") != null && model.transform.Find("LeftHandGrip") != null && model.transform.Find("Muzzle") != null,
                "Weapon markers complete: " + i
            );
            Check(model.GetComponentsInChildren<Collider>(true).Length == 0, "Weapon visual has no stray collider: " + i);
        }

        Check(
            BeachCharacterAbilities.Get("polyart").Skill == BeachCharacterSkill.Shield,
            "Iron Guard has its exclusive active shield skill"
        );
        Check(
            AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset").Find("polyart").specialty.Contains("90"),
            "Character catalog describes current shield values"
        );
    }

    private static void PhysicsAndSkill()
    {
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var origin = new Vector3(10000, 10000, 10000);
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/Adventure/Polyart_Player.prefab"),
                scene
            );
            actor.transform.position = origin;
            var a = actor.GetComponent<Animator>();
            a.Rebind();
            a.Update(0);
            var combat = actor.GetComponent<PlayerCombat>();
            var hp = actor.GetComponent<Health>();
            hp.ResetHealth();
            Call(actor.GetComponent<PlayerAnimation>(), "Awake");
            Call(combat, "Awake");
            typeof(PlayerCombat).GetField("hitMask", Hidden).SetValue(combat, (LayerMask)(1 << 29));
            combat.ConfigureAdventure(5, 1);
            combat.ApplyRunStats(new BeachRunModel(), 0);
            Check(combat.MaxAmmo == 48 && combat.CurrentFireMode == FireMode.Auto, "Native weapon is an actual 48-round automatic weapon");
            var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            target.layer = 29;
            target.transform.position = origin + new Vector3(0, 1.3f, 5);
            target.transform.localScale = Vector3.one * 2;
            var targetHp = target.AddComponent<Health>();
            targetHp.SetEncounterMaxHealth(1000);
            var enemy = target.AddComponent<EnemyAI>();
            enemy.enabled = false;
            Physics.SyncTransforms();
            Vector3 shotOrigin = origin + Vector3.up * 1.3f;
            Func<float> shot = () =>
            {
                float before = targetHp.CurrentHealth;
                combat.FirePattern(shotOrigin, Vector3.forward, true, false);
                return before - targetHp.CurrentHealth;
            };
            float first = shot();
            float second = shot();
            float third = shot();
            float fourth = shot();
            Check(
                first > 0 && Mathf.Abs(first - second) < 0.01f && Mathf.Abs(first - third) < 0.01f,
                "First three hits use normal weapon damage"
            );
            Check(
                Mathf.Abs(fourth - first * 1.75f) < 0.01f && enemy.State == EnemyAI.AIState.Hit,
                "Fourth consecutive hit adds 75% damage and interrupts ordinary enemy"
            );
            targetHp.ResetHealth();
            combat.ResetAmmoForRun();
            shot();
            shot();
            combat.FirePattern(shotOrigin, Vector3.up, true, false);
            shot();
            float afterMiss = shot();
            Check(Mathf.Abs(afterMiss - first) < 0.01f, "A missed shot resets suppression buildup");
            targetHp.ResetHealth();
            combat.ResetAmmoForRun();
            shot();
            shot();
            combat.ConfigureAdventure(0, 1);
            combat.ConfigureAdventure(5, 1);
            shot();
            float afterSwitch = shot();
            Check(Mathf.Abs(afterSwitch - first) < 0.01f, "Switching weapons resets suppression buildup");
            target.AddComponent<BeachBossController>();
            targetHp.ResetHealth();
            combat.ResetAmmoForRun();
            typeof(EnemyAI).GetField("currentState", Hidden).SetValue(enemy, EnemyAI.AIState.Engage);
            first = shot();
            shot();
            shot();
            fourth = shot();
            Check(
                Mathf.Abs(fourth - first * 1.75f) < 0.01f && enemy.State == EnemyAI.AIState.Engage,
                "Boss takes suppression bonus damage but is not interrupted"
            );
            UnityEngine.Object.DestroyImmediate(target.GetComponent<BeachBossController>());
            targetHp.ResetHealth();
            combat.ApplyRunStats(new BeachRunModel(), 3);
            combat.ResetAmmoForRun();
            first = shot();
            second = shot();
            third = shot();
            Check(
                Mathf.Abs(third - first * 1.75f) < 0.01f && Mathf.Abs(second - first) < 0.01f,
                "Max mastery triggers suppression on third hit"
            );
            Check(
                combat.MaxAmmo == 60 && Mathf.Abs(Get<float>(combat, "reloadTime") - 2.295f) < 0.001f,
                "Mastery magazine and reload bonuses match the shop text"
            );
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.layer = 29;
            wall.transform.position = origin + new Vector3(0, 1.3f, 2.5f);
            wall.transform.localScale = new Vector3(3, 3, 0.25f);
            Physics.SyncTransforms();
            targetHp.ResetHealth();
            combat.ResetAmmoForRun();
            for (int i = 0; i < 8; i++)
            {
                shot();
            }

            Check(targetHp.CurrentHealth == targetHp.MaxHealth, "Suppression cannot hit or proc through a wall");
            var skills = actor.AddComponent<BeachCharacterSkillRuntime>();
            skills.Configure(combat, hp);
            hp.ResetHealth();
            hp.TakeDamage(30);
            Check(
                skills.TryActivate(BeachCharacterSkill.Shield) && hp.Shield == 90 && hp.ShieldRemaining > 7.9f,
                "Actual active shield grants 90 absorption for eight seconds"
            );
            hp.TakeDamage(35);
            Check(hp.CurrentHealth == 70 && hp.Shield == 55, "Shield absorbs real incoming damage");
            skills.ClearWorld();
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            Physics.SyncTransforms();
        }

        log.Add(BeachWeaponGameplayValidation.Run());
    }

    private static void Shop()
    {
        bool developer = EditorUserBuildSettings.development;
        using (new BeachValidationStorageScope())
        {
            try
            {
                EditorUserBuildSettings.development = false;
                var memory = new BeachEconomyValidation.Memory();
                memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins: 1000, crystals: 10, weapons: 31));
                memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile());
                BeachPlatformStorage.EditorValidationStorage = memory;
                using (var fixture = new ShopFixture())
                {
                    var menu = fixture.Root.GetComponent<BeachMainMenu>();
                    Call(menu, "Start");
                    var shop = fixture.Root.GetComponent<BeachShopUI>();
                    Call(shop, "Start");
                    shop.Open();
                    var entries = Get<UnityEngine.UI.Button[]>(shop, "entries");
                    var art = fixture.Root.GetComponent<BeachShopPresentation>();
                    var textures = Get<Texture2D[]>(art, "weaponPictures");
                    Check(
                        textures.Length == 6 && textures.All(t => t != null) && textures.Distinct().Count() == 6,
                        "Shop has six distinct images of the actual six models"
                    );
                    var keys = Get<List<int>>(shop, "keys");
                    Check(
                        keys.Count == 10 && keys[5] == 5 && entries.Length >= keys.Count,
                        "All six weapons and four existing modules are reachable"
                    );
                    typeof(BeachShopUI).GetMethod("Select", Hidden).Invoke(shop, new object[] { 5 });
                    Check(
                        Get<TMPro.TextMeshProUGUI>(shop, "itemTitle").text == BeachWeaponCatalog.Title(5),
                        "Selecting sixth slot opens Iron Guard weapon details"
                    );
                    Check(shop.BuildTrial().Weapon == 5, "Trial request uses the sixth weapon");
                    foreach (var size in new[] {
                        new Vector2Int(960, 540),
                        new Vector2Int(1600, 900),
                        new Vector2Int(2400, 1080),
                        new Vector2Int(1440, 1080)
                    })
                    {
                        fixture.Resize(size.x, size.y, new Rect(0, 0, size.x, size.y));
                        shop.Layout();
                        fixture.Layout();
                        Canvas.ForceUpdateCanvases();
                        var panel = Get<GameObject>(shop, "panel");
                        BeachUITransition.Set(panel, true, true);
                        var last = fixture.Pixels((RectTransform)entries[9].transform);
                        var current = fixture.Pixels(Get<TMPro.TextMeshProUGUI>(shop, "equippedLabel").rectTransform);
                        Check(last.yMin >= current.yMax, "Fourth item row does not overlap current loadout: " + size);
                        for (int i = 0; i < keys.Count; i++)
                        {
                            var rect = fixture.Pixels((RectTransform)entries[i].transform);
                            Check(
                                rect.xMin >= 0 && rect.xMax <= size.x && rect.yMin >= 0 && rect.yMax <= size.y,
                                "Visible item bounds " + i + ": " + size
                            );
                            var label = entries[i].GetComponentInChildren<TMPro.TextMeshProUGUI>();
                            label.ForceMeshUpdate();
                            Check(!label.isTextOverflowing, "Readable item label " + i + ": " + size);
                        }

                        var detail = Get<TMPro.TextMeshProUGUI>(shop, "itemDetail");
                        detail.ForceMeshUpdate();
                        Check(!detail.isTextOverflowing, "Native weapon description fits: " + size);
                        if (size.x == 1600)
                        {
                            Capture(fixture.Camera, fixture.Texture, "Docs/Testing/IronWeapon-20261020/Shop-Iron-1600x900.png");
                        }
                    }

                    Get<UnityEngine.UI.Button>(shop, "coinPurchase").onClick.Invoke();
                    Check(
                        menu.Progress.OwnsWeapon(5) && menu.Progress.SelectedWeapon == 5 && menu.Progress.Coins == 300,
                        "Actual shop button purchases and equips the native weapon"
                    );
                }
            }
            finally
            {
                EditorUserBuildSettings.development = developer;
            }
        }
    }

    public static void Capture(Camera camera, RenderTexture target, string path)
    {
        camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
        }
    }

    private sealed class ShopFixture : IDisposable
    {
        private readonly object owner = Activator.CreateInstance(
            typeof(BeachPhoneUIValidation).GetNestedType("Fixture", BindingFlags.NonPublic),
            new object[] { true });

        public GameObject Root => (GameObject)owner.GetType().GetField("Root").GetValue(owner);

        public Camera Camera => (Camera)owner.GetType().GetField("Camera").GetValue(owner);

        public RenderTexture Texture => (RenderTexture)owner.GetType().GetProperty("Texture").GetValue(owner);

        public void Resize(int x, int y, Rect safe) => owner.GetType().GetMethod("Resize").Invoke(owner, new object[] { x, y, safe });

        public void Layout() => owner.GetType().GetMethod("Layout").Invoke(owner, null);

        public Rect Pixels(RectTransform target) => (Rect)owner.GetType().GetMethod("Pixels").Invoke(owner, new object[] { target });

        public void Dispose() => ((IDisposable)owner).Dispose();
    }
}
