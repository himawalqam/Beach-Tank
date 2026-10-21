using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;

public static class ValidateNative
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly List<string> log = new List<string>();

    private static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException(name);
        log.Add("PASS " + name);
    }

    private static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Hidden).GetValue(owner);

    private static void Set(object owner, string field, object value) => owner.GetType().GetField(field, Hidden).SetValue(owner, value);

    private static void Call(object owner, string method) => owner.GetType().GetMethod(method, Hidden).Invoke(owner, null);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        log.Clear();
        var original = SceneManager.GetActiveScene();
        var random = UnityEngine.Random.state;
        try
        {
            Economy();
            Animation();
            Damage();
            Shop();
            Check(
                SceneManager.GetActiveScene() == original && !EditorApplication.isPlaying,
                "Original scene restored; never entered Play Mode"
            );
            string report = log.Count + " native animation/weapon/gift/exclusivity checks passed.\n" + string.Join("\n", log);
            File.WriteAllText("Docs/Testing/IronNative-20261020/Validation.txt", report);
            return report.Split('\n')[0];
        }
        catch (Exception e)
        {
            File.WriteAllText("Docs/Testing/IronNative-20261020/Failure.txt", e + "\n" + string.Join("\n", log));
            throw;
        }
        finally
        {
            UnityEngine.Random.state = random;
        }
    }

    private static void Economy()
    {
        var locked = new BeachProgress(coins: 900, crystals: 30, characters: 1);
        Check(!locked.OwnsWeapon(5), "Locked Iron Guard does not grant the weapon");
        Check(
            !locked.BuyWeapon(5, true) && !locked.BuyWeapon(5) && locked.Coins == 900 && locked.Crystals == 30,
            "Exclusive weapon cannot be purchased separately or charge currency"
        );
        Check(
            locked.BuyCharacter(4, BeachEconomy.CharacterCost(4)) && locked.OwnsCharacter(4) && locked.OwnsWeapon(5) && locked.Coins == 900 && locked.Crystals == 15,
            "Unlocking Iron Guard grants the weapon in the same transaction"
        );
        Check(!locked.BuyCharacter(4, 15) && locked.Crystals == 15, "Repeated unlock is idempotent");
        var old = new BeachProgress(coins: 317, crystals: 20, weapons: 31, characters: 17, selected: 2, mastery: new[] { 1, 2, 3, 1, 2 });
        Check(
            old.OwnsWeapon(5) && old.SelectedWeapon == 2 && old.Coins == 317 && old.Crystals == 20 && old.CopyMastery().SequenceEqual(new[] { 1, 2, 3, 1, 2, 0 }),
            "Existing Iron Guard ownership receives free weapon without changing currency, selection or old mastery"
        );
        var granted = new BeachProgress();
        Check(granted.GrantCharacter(4) && granted.OwnsWeapon(5), "Legacy character ownership migration also grants the weapon");
        BeachProgress decoded;
        bool future;
        Check(
            BeachSaveRepository.Decode(
                File.ReadAllText("Docs/Testing/IronWeapon-20261020/LegacyWallet-v8.json"),
                out decoded,
                out future
            ) && decoded.OwnsWeapon(5) && decoded.Coins == 317,
            "Actual old v8 fixture receives its Iron Guard gift"
        );
        var snapshotType = typeof(BeachSaveRepository).GetNestedType("Snapshot", BindingFlags.NonPublic);
        object snapshot = JsonUtility.FromJson(BeachSaveRepository.Encode(old), snapshotType);
        snapshotType.GetField("version").SetValue(snapshot, 9);
        snapshotType.GetField("weaponMask").SetValue(snapshot, 31);
        snapshotType.GetField("weaponMastery").SetValue(snapshot, new[] { 1, 2, 3, 1, 2, 0 });
        snapshotType.GetField("checksum").SetValue(
            snapshot,
            typeof(BeachSaveRepository).GetMethod("CurrentChecksum", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new[] { snapshot })
        );
        var memory = new BeachEconomyValidation.Memory();
        memory.Data[BeachSaveRepository.Key] = JsonUtility.ToJson(snapshot);
        var repo = new BeachSaveRepository(memory);
        var restored = repo.Load(null);
        Check(
            restored.OwnsWeapon(5) && restored.SelectedWeapon == 2 && restored.Coins == 317 && restored.Crystals == 20,
            "Old v9 existing owner receives gift"
        );
        Check(
            memory.Data[BeachSaveRepository.Key].Contains("\"version\":10") && BeachSaveRepository.Decode(memory.Data[BeachSaveRepository.Key], out decoded, out future) && decoded.OwnsWeapon(5),
            "Gift migration is durably written as v10"
        );
        foreach (string character in new[] {
            "casual",
            "pirate",
            "baka",
            "mike",
            "mona",
            "ryan",
            "stylized",
            "tactical",
            "default",
            "summer",
            "tide"
        })
        {
            Check(
                !BeachWeaponCatalog.CanUse(character, 5) && BeachWeaponCatalog.ForCharacter(character, 5) == 0,
                "Exclusive weapon blocked for " + character
            );
            for (int i = 0; i < 5; i++)
            {
                Check(BeachWeaponCatalog.CanUse(character, i), "Shared weapon " + i + " remains usable for " + character);
            }
        }

        Check(
            BeachWeaponCatalog.CanUse("polyart", 5) && Enumerable.Range(0, 5).All(i => !BeachWeaponCatalog.CanUse("polyart", i)),
            "Iron Guard uses only its native weapon"
        );
        Check(
            BeachEconomy.SelectedWeapon(old, "polyart") == 5 && BeachEconomy.SelectedWeapon(old, "casual") == 2,
            "Switching character restores its correct weapon without overwriting shared selection"
        );
        Check(
            !BeachEconomy.SelectWeapon(old, 5, "casual") && !BeachEconomy.SelectWeapon(old, 0, "polyart"),
            "Equipment API enforces both directions of exclusivity"
        );
        Check(BeachWeaponCatalog.Cost(5) == 0 && BeachWeaponCatalog.CoinCost(5) == 0, "Catalog has no separate weapon price");
    }

    private static Vector3[] Vertices(SkinnedMeshRenderer renderer)
    {
        var mesh = renderer.sharedMesh;
        var weights = mesh.boneWeights;
        var matrices = renderer.bones.Select((b, i) => b.localToWorldMatrix * mesh.bindposes[i]).ToArray();
        return mesh.vertices.Select((v, i) => matrices[weights[i].boneIndex0].MultiplyPoint3x4(v) * weights[i].weight0 + matrices[weights[i].boneIndex1].MultiplyPoint3x4(v) * weights[i].weight1 + matrices[weights[i].boneIndex2].MultiplyPoint3x4(v) * weights[i].weight2 + matrices[weights[i].boneIndex3].MultiplyPoint3x4(v) * weights[i].weight3).ToArray();
    }

    private static void Animation()
    {
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var source = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SciFiWarriorPBRHPPolyart/Prefabs/PolyartCharacter.prefab"),
                scene
            );
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/Adventure/Polyart_Player.prefab"),
                scene
            );
            source.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var a = actor.GetComponent<Animator>();
            var reference = source.GetComponent<Animator>();
            a.cullingMode = reference.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.applyRootMotion = reference.applyRootMotion = false;
            var native = (AnimatorController)a.runtimeAnimatorController;
            var original = (AnimatorController)reference.runtimeAnimatorController;
            var animation = actor.GetComponent<PlayerAnimation>();
            var combat = actor.GetComponent<PlayerCombat>();
            var movement = actor.GetComponent<PlayerController>();
            var hp = actor.GetComponent<Health>();
            Check(
                animation.UsesNativeWeaponAnimations && actor.GetComponent<PlayerWeaponPose>() == null && actor.GetComponent<BeachWeaponVisuals>() == null,
                "Native actor has no shared IK or model swapping component"
            );
            Check(
                AssetDatabase.GetAssetPath(native) == "Assets/Gameplay/IronGuard/IronGuard.controller" && native.animationClips.All(c => AssetDatabase.GetAssetPath(c).StartsWith("Assets/SciFiWarriorPBRHPPolyart/Animations/")),
                "Dedicated Animator exclusively references original Iron Guard clips"
            );
            Check(
                native.layers[1].avatarMask != original.layers[1].avatarMask && native.layers[1].avatarMask.transformCount == 0,
                "Dedicated native mask preserves weapon helper curves and is isolated from human mask edits"
            );
            Check(
                !a.HasState(0, Animator.StringToHash(PlayerAnimation.StandingFireState)) && !a.HasState(0, Animator.StringToHash("Fall")),
                "No shared standing-shot or replacement fall state"
            );
            var weapon = actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "AssaultRifle");
            Check(
                weapon.enabled && weapon.sharedMesh == source.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "AssaultRifle").sharedMesh && weapon.bones.All(b => b.IsChildOf(actor.transform)),
                "Original native skinned rifle and all weapon bones retained"
            );
            Check(
                Get<Transform>(combat, "firePoint").parent.name == "ArmPosition_Right" && Get<Transform>(combat, "weaponVisual") == null,
                "Muzzle follows native weapon bone, with no rigid replacement gun"
            );
            var pairs = source.GetComponentsInChildren<Transform>(true).Where(t => t != source.transform).Select(t => new { original = t, actual = actor.GetComponentsInChildren<Transform>(true).Single(x => x.name == t.name) }).ToArray();
            a.Rebind();
            reference.Rebind();
            a.Update(0);
            reference.Update(0);
            var tests = new List<KeyValuePair<string, string>>();
            foreach (string state in new[] {
                "Idle_Guard_AR",
                "Run_guard_AR",
                "WalkFront_Shoot_AR",
                "WalkBack_Shoot_AR",
                "WalkLeft_Shoot_AR",
                "WalkRight_Shoot_AR",
                "Idle_Ducking_AR",
                "Jump",
                "Die"
            })
            {
                tests.Add(new KeyValuePair<string, string>(state, "Empty"));
            }

            foreach (string state in new[] { "Idle_Shoot_Ar", "Shoot_SingleShot_AR", "Shoot_BurstShot_AR", "Shoot_Autoshot_AR", "Reload" })
            {
                tests.Add(new KeyValuePair<string, string>("Idle_Guard_AR", state));
            }

            foreach (var test in tests)
            {
                foreach (float time in new[] { 0f, 0.25f, 0.6f, 0.9f })
                {
                    foreach (var animator in new[] { reference, a })
                    {
                        animator.Play(test.Key, 0, time);
                        animator.Play(test.Value, 1, time);
                        animator.SetLayerWeight(1, test.Value == "Empty" ? 0 : 1);
                        animator.Update(0.001f);
                    }

                    foreach (var pair in pairs)
                    {
                        Check(
                            Vector3.Distance(pair.original.position, pair.actual.position) < 0.003f && Quaternion.Angle(pair.original.rotation, pair.actual.rotation) < 0.15f,
                            "Native pose matches original: " + test.Key + "/" + test.Value + "/" + time + "/" + pair.original.name
                        );
                    }
                }
            }

            hp.ResetHealth();
            Call(combat, "Awake");
            Call(movement, "Awake");
            Call(animation, "Awake");
            combat.ConfigureAdventure(0, 1);
            combat.ApplyRunStats(new BeachRunModel(), 0);
            Check(combat.EquippedWeapon == 5 && combat.MaxAmmo == 60, "Iron Guard cannot swap away from native weapon");
            animation.ResetForRun();
            Set(
                movement,
                "movementState",
                Enum.Parse(typeof(PlayerController).GetNestedType("MovementState", BindingFlags.NonPublic), "Grounded")
            );
            animation.PlayMovement(PlayerMovementAnimation.Idle, true);
            animation.PlayShot(FireMode.Auto);
            animation.StepLayerWeights(0.3f);
            a.Update(0.2f);
            Check(
                !animation.IsStandingFire && a.GetCurrentAnimatorStateInfo(1).IsName(PlayerAnimation.NativeIdleFireState) && !a.GetCurrentAnimatorStateInfo(0).IsName(PlayerAnimation.StandingFireState),
                "Native stationary firing uses walking-shoot upper over native idle lower"
            );
            animation.PlayLocomotion(Vector2.right);
            a.Update(0.3f);
            Check(
                a.GetCurrentAnimatorStateInfo(0).IsName("WalkRight_Shoot_AR"),
                "Native directional locomotion uses original state directly"
            );
            animation.StopLayer(1);
            animation.StepLayerWeights(0.4f);
            a.Update(0.3f);
            Check(
                a.GetLayerWeight(1) < 0.001f && a.GetCurrentAnimatorStateInfo(1).IsName("Empty"),
                "Stopping fire restores original base pose without shared hand locking"
            );
            animation.PlayMovement(PlayerMovementAnimation.Jump, true);
            a.Update(0.2f);
            animation.PlayMovement(PlayerMovementAnimation.Fall);
            a.Update(0.1f);
            Check(a.GetCurrentAnimatorStateInfo(0).IsName("Jump"), "Airborne logic retains the native jump clip");
            Set(combat, "<IsReloading>k__BackingField", true);
            animation.PlayForce("Reload", 1, 0);
            animation.StepLayerWeights(0.3f);
            a.Update(0.01f);
            Check(
                a.GetCurrentAnimatorStateInfo(1).IsName("Reload") && Mathf.Abs(a.GetFloat("NativeReloadSpeed") - 2.666667f / combat.ReloadDuration) < 0.001f,
                "Native reload is synchronized to actual weapon reload duration"
            );
            var magazine = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "magazine_Right");
            Vector3 before = magazine.localPosition;
            a.Update(combat.ReloadDuration * 0.28f);
            Check(Vector3.Distance(before, magazine.localPosition) > 0.01f, "Native magazine animation remains active during reload");
            Set(combat, "<IsReloading>k__BackingField", false);
            var aim = new GameObject("Aim").AddComponent<Camera>();
            SceneManager.MoveGameObjectToScene(aim.gameObject, scene);
            aim.enabled = false;
            Set(combat, "aimCamera", aim);
            foreach (float pitch in new[] { -50f, 0f, 55f })
            {
                a.Play("Idle_Guard_AR", 0, 0.3f);
                a.Play("Shoot_Autoshot_AR", 1, 0.3f);
                a.SetLayerWeight(1, 1);
                a.Update(0.001f);
                var points = Vertices(weapon);
                var chest = a.GetBoneTransform(HumanBodyBones.Chest);
                Vector3 pivot = chest.position;
                Vector3 right = a.GetBoneTransform(HumanBodyBones.RightHand).position;
                Vector3 left = a.GetBoneTransform(HumanBodyBones.LeftHand).position;
                Set(combat, "spineBendWeight", 1f);
                Set(combat, "<IsShooting>k__BackingField", true);
                aim.transform.rotation = Quaternion.Euler(pitch, 0, 0);
                Call(combat, "HandleSpineBending");
                Quaternion rotation = Quaternion.AngleAxis(pitch, actor.transform.right);
                var after = Vertices(weapon);
                Check(
                    Vector3.Distance(a.GetBoneTransform(HumanBodyBones.RightHand).position, pivot + rotation * (right - pivot)) < 0.003f && Vector3.Distance(a.GetBoneTransform(HumanBodyBones.LeftHand).position, pivot + rotation * (left - pivot)) < 0.003f,
                    "Native hands follow pitch without IK: " + pitch
                );
                Check(
                    points.Select((p, i) => Vector3.Distance(after[i], pivot + rotation * (p - pivot))).Max() < 0.005f,
                    "Native weapon and hands pitch together without separation: " + pitch
                );
            }

            Set(combat, "<IsShooting>k__BackingField", false);
            animation.PlayForce("Die", 0, 0);
            a.Update(0.1f);
            Check(a.GetCurrentAnimatorStateInfo(0).IsName("Die") && a.GetLayerWeight(1) == 0, "Native death has full animation ownership");
            hp.ResetHealth();
            animation.ResetForRun();
            animation.StepLayerWeights(0.3f);
            a.Update(0.1f);
            Check(
                !animation.IsStandingFire && a.GetCurrentAnimatorStateInfo(0).IsName("Idle_Guard_AR"),
                "Restart restores native idle state"
            );
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static void Damage()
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
            actor.GetComponent<Health>().ResetHealth();
            var combat = actor.GetComponent<PlayerCombat>();
            Call(combat, "Awake");
            Call(actor.GetComponent<PlayerAnimation>(), "Awake");
            combat.ConfigureAdventure(5, 1);
            combat.ApplyRunStats(new BeachRunModel(), 0);
            Set(combat, "hitMask", (LayerMask)(1 << 29));
            var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
            target.layer = 29;
            target.transform.position = origin + new Vector3(0, 1.3f, 5);
            target.transform.localScale = Vector3.one * 2;
            var hp = target.AddComponent<Health>();
            hp.SetEncounterMaxHealth(1000);
            target.AddComponent<EnemyAI>().enabled = false;
            Physics.SyncTransforms();
            Func<float> shot = () =>
            {
                float old = hp.CurrentHealth;
                combat.FirePattern(origin + Vector3.up * 1.3f, Vector3.forward, true, false);
                return old - hp.CurrentHealth;
            };
            float first = shot();
            float second = shot();
            float third = shot();
            Check(
                Mathf.Abs(first - 19.2f) < 0.01f && Mathf.Abs(second - first) < 0.01f && Mathf.Abs(third - first * 2) < 0.01f,
                "Strengthened native rifle deals 16 base damage and third-hit 100% bonus"
            );
            Check(
                combat.MaxAmmo == 60 && combat.Definition.Range == 45 && combat.Definition.FireInterval == 0.1f,
                "Magazine, range and cadence strengthened"
            );
            hp.ResetHealth();
            combat.ApplyRunStats(new BeachRunModel(), 3);
            combat.ResetAmmoForRun();
            first = shot();
            second = shot();
            Check(Mathf.Abs(second - first * 2) < 0.01f && combat.MaxAmmo == 72, "Max mastery uses two-hit suppression and 72 rounds");
            var common = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/UserCharacters/User_futaba_Player.prefab"),
                scene
            );
            var other = common.GetComponent<PlayerCombat>();
            Call(other, "Awake");
            other.ConfigureAdventure(5, 1);
            Check(
                other.EquippedWeapon == 0 && common.GetComponent<BeachWeaponVisuals>().Selected == 0,
                "Direct runtime configuration cannot give exclusive weapon to a normal character"
            );
            var models = new SerializedObject(common.GetComponent<BeachWeaponVisuals>()).FindProperty("models");
            Check(models.arraySize == 5, "Shared character no longer contains the exclusive model");
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            Physics.SyncTransforms();
        }
    }

    private static void Shop()
    {
        bool developer = EditorUserBuildSettings.development;
        int testWeapon = BeachRuntimeCapabilities.TestWeapon;
        using (new BeachValidationStorageScope())
        {
            try
            {
                EditorUserBuildSettings.development = false;
                var memory = new BeachEconomyValidation.Memory();
                memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins: 1000, crystals: 30, characters: 49, weapons: 31));
                memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile { selectedCharacter = "casual" });
                BeachPlatformStorage.EditorValidationStorage = memory;
                object fixture = Activator.CreateInstance(
                    typeof(BeachPhoneUIValidation).GetNestedType("Fixture", BindingFlags.NonPublic),
                    new object[] { true });
                try
                {
                    var root = (GameObject)fixture.GetType().GetField("Root").GetValue(fixture);
                    var menu = root.GetComponent<BeachMainMenu>();
                    Call(menu, "Start");
                    var shop = root.GetComponent<BeachShopUI>();
                    Call(shop, "Start");
                    shop.Open();
                    typeof(BeachShopUI).GetMethod("Select", Hidden).Invoke(shop, new object[] { 5 });
                    Check(
                        !menu.PurchaseWeapon(5) && shop.BuildTrial() == null && !Get<UnityEngine.UI.Button>(shop, "equip").interactable && !Get<UnityEngine.UI.Button>(shop, "trial").interactable,
                        "Normal character cannot equip or trial the exclusive weapon, including UI/API entry points"
                    );
                    Check(
                        !Get<UnityEngine.UI.Button>(shop, "coinPurchase").gameObject.activeSelf && !Get<UnityEngine.UI.Button>(shop, "crystalPurchase").gameObject.activeSelf,
                        "Exclusive weapon is not sold separately"
                    );
                    Check(
                        menu.PurchaseCharacter(4) && menu.Progress.OwnsWeapon(5) && BeachEconomy.SelectedWeapon(menu.Progress, menu.CharacterId) == 5,
                        "Selecting owned Iron Guard automatically equips the gifted weapon"
                    );
                    shop.Open();
                    typeof(BeachShopUI).GetMethod("Select", Hidden).Invoke(shop, new object[] { 5 });
                    Check(
                        shop.BuildTrial() != null && shop.BuildTrial().Weapon == 5 && Get<UnityEngine.UI.Button>(shop, "trial").interactable,
                        "Iron Guard can trial its own weapon"
                    );
                    Check(!menu.PurchaseWeapon(0), "Iron Guard does not replace its native skin with a shared weapon");
                    Get<UnityEngine.UI.Button>(shop, "upgrade").onClick.Invoke();
                    Check(
                        menu.Progress.Mastery(5) == 1 && menu.Progress.Mastery(0) == 0,
                        "Upgrading while Iron Guard selected upgrades its own weapon slot"
                    );
                    foreach (var size in new[] {
                        new Vector2Int(960, 540),
                        new Vector2Int(1600, 900),
                        new Vector2Int(2400, 1080),
                        new Vector2Int(1440, 1080)
                    })
                    {
                        fixture.GetType().GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(0, 0, size.x, size.y) });
                        shop.Layout();
                        fixture.GetType().GetMethod("Layout").Invoke(fixture, null);
                        Canvas.ForceUpdateCanvases();
                        var detail = Get<TMPro.TextMeshProUGUI>(shop, "itemDetail");
                        detail.ForceMeshUpdate();
                        Check(!detail.isTextOverflowing, "Gift/exclusive/buffed description fits: " + size);
                        if (size.x == 1600)
                        {
                            Capture(
                                (Camera)fixture.GetType().GetField("Camera").GetValue(fixture),
                                (RenderTexture)fixture.GetType().GetProperty("Texture").GetValue(fixture),
                                "Docs/Testing/IronNative-20261020/Shop-Native.png"
                            );
                        }
                    }

                    Check(
                        menu.PurchaseCharacter(5) && BeachEconomy.SelectedWeapon(menu.Progress, menu.CharacterId) == 0,
                        "Switching back to normal character restores its shared weapon"
                    );
                    EditorUserBuildSettings.development = true;
                    BeachRuntimeCapabilities.SelectTestWeapon(5);
                    Check(
                        !menu.PurchaseWeapon(5) && BeachEconomy.SelectedWeapon(menu.Progress, menu.CharacterId) == 0,
                        "Developer weapon override cannot leak the exclusive gun to another character"
                    );
                }
                finally
                {
                    ((IDisposable)fixture).Dispose();
                }
            }
            finally
            {
                EditorUserBuildSettings.development = developer;
                typeof(BeachRuntimeCapabilities).GetField("<TestWeapon>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, testWeapon);
            }
        }
    }

    public static void Capture(Camera camera, RenderTexture texture, string path)
    {
        camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = texture;
        var image = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
        try
        {
            image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
