using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Real imported art / animation and Boss integration checks in isolated Edit Mode fixtures.
/// </summary>
public static class BeachFreeArtValidation
{
    public static string Dragons()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var original = SceneManager.GetActiveScene();
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !battle.isLoaded;
        if (opened)
        {
            battle = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        }

        var fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var report = new List<string>();
        var boltField = typeof(BeachEnemyBolt).GetField("pool", BindingFlags.Static | BindingFlags.NonPublic);
        var bolts = (List<BeachEnemyBolt>)boltField.GetValue(null);
        var priorBolts = bolts.ToArray();
        Action<bool, string> check = (ok, text) =>
        {
            if (!ok) throw new InvalidOperationException(text);
            report.Add("PASS " + text);
        };
        var sourceControllers = AssetDatabase.FindAssets("t:AnimatorController", new[] { "Assets/FourEvilDragonsHP/Animators" }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
        var snapshots = sourceControllers.Select(System.IO.File.ReadAllText).ToArray();
        try
        {
            var director = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EnemyDirector>(true)).Single();
            var configuration = new SerializedObject(director).FindProperty("bossPrefabs");
            check(configuration.arraySize == 4, "Battle director references four dragon families");
            int[] chapters = { 4, 10, 12, 15, 18, 20, 23, 24, 25 };
            check(
                Enumerable.Range(1, 25).Where(c => BeachChapterCatalog.Get(c).BossTier > 0).SequenceEqual(chapters),
                "Nine boss chapters; added 12, 18 and 23"
            );
            foreach (int chapter in chapters)
            {
                int tier = BeachChapterCatalog.Get(chapter).BossTier;
                int index = EnemyDirector.DragonModelIndex(chapter, tier);
                check(
                    index >= 0 && index < 4 && configuration.GetArrayElementAtIndex(index).objectReferenceValue != null,
                    "Chapter selects a real dragon prefab " + chapter
                );
                check(
                    BeachBossController.MaxHealthFor(tier, chapter) >= 1200,
                    "Increased boss health " + chapter + " = " + BeachBossController.MaxHealthFor(tier, chapter)
                );
                check(
                    chapter == 25 || BeachStageCatalog.Get(chapter, 3).Mission == BeachMissionType.Eliminate,
                    "Boss completion is not blocked by a retired task " + chapter
                );
            }

            var target = new GameObject("Dragon skill target", typeof(CapsuleCollider), typeof(Health));
            target.transform.position = new Vector3(10000, 0, 10005);
            var targetCollider = target.GetComponent<CapsuleCollider>();
            targetCollider.center = Vector3.up;
            targetCollider.height = 2f;
            targetCollider.radius = 0.4f;
            var hp = target.GetComponent<Health>();
            hp.SetEncounterMaxHealth(100f);
            for (int i = 0; i < 4; i++)
            {
                var prefab = (GameObject)configuration.GetArrayElementAtIndex(i).objectReferenceValue;
                var actor = UnityEngine.Object.Instantiate(prefab);
                actor.transform.position = new Vector3(10000, 0, 10000);
                try
                {
                    var ai = actor.GetComponent<EnemyAI>();
                    var boss = actor.GetComponent<BeachBossController>();
                    var agent = actor.GetComponent<NavMeshAgent>();
                    agent.enabled = false;
                    typeof(EnemyAI).GetMethod("Awake", flags).Invoke(ai, null);
                    actor.GetComponent<Health>().SetEncounterMaxHealth(100f);
                    int chapter = i == 0 ? 10 : i == 1 ? 20 : i == 2 ? 24 : 25;
                    boss.Configure(BeachChapterCatalog.Get(chapter).BossTier, target.transform, null, null, chapter);
                    var bs = new SerializedObject(boss);
                    var rig = (Animator)bs.FindProperty("dragonAnimator").objectReferenceValue;
                    var visual = (Transform)bs.FindProperty("dragonVisual").objectReferenceValue;
                    check(
                        boss.UsesDragonRig && (int)boss.DragonKind == i && rig != null && rig.avatar.isValid && rig.enabled,
                        "Valid imported generic rig " + i
                    );
                    check(
                        !actor.GetComponent<Animator>().enabled && new SerializedObject(ai).FindProperty("animatedRig").objectReferenceValue == rig,
                        "Enemy AI controls the actual child rig " + i
                    );
                    var controller = (UnityEditor.Animations.AnimatorController)rig.runtimeAnimatorController;
                    check(
                        controller.layers.All(l => l.stateMachine.states.All(s => s.state.transitions.Length == 0)),
                        "Display-only automatic transitions are absent " + i
                    );
                    foreach (string name in new[] {
                        i < 2 ? "Idle" : "Idle01",
                        "Walk",
                        "Get Hit",
                        "Die"
                    })
                    {
                        check(rig.HasState(0, Animator.StringToHash(name)), "Gameplay animation present " + i + " " + name);
                    }

                    check(
                        controller.animationClips.First(c => c.name.ToLowerInvariant() == "die").isLooping == false,
                        "Death animation does not loop " + i
                    );
                    check(BeachBossController.DragonSkillCount((BeachDragonKind)i) >= 4, "At least four matching dragon skills " + i);
                    foreach (var renderer in actor.GetComponentsInChildren<Renderer>())
                    {
                        check(
                            renderer.sharedMaterials.All(m => m != null && m.shader.isSupported),
                            "Supported materials " + i + " " + renderer.name
                        );
                    }

                    rig.Rebind();
                    rig.Play(i < 2 ? "Idle" : "Idle01");
                    rig.Update(0f);
                    var bones = actor.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(r => r.bones).Where(t => t != null).Distinct().ToArray();
                    var pose = bones.Select(t => t.localRotation).ToArray();
                    rig.Update(0.25f);
                    check(
                        bones.Where((b, n) => Quaternion.Angle(b.localRotation, pose[n]) > 0.1f).Any(),
                        "Real native idle bones move " + i
                    );
                    var skin = actor.GetComponentsInChildren<SkinnedMeshRenderer>().First();
                    var sampled = new Mesh();
                    Bounds body;
                    try
                    {
                        skin.BakeMesh(sampled, true);
                        var vertices = sampled.vertices.Select(skin.transform.TransformPoint).ToArray();
                        body = new Bounds(vertices[0], Vector3.zero);
                        foreach (var vertex in vertices)
                        {
                            body.Encapsulate(vertex);
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(sampled);
                    }

                    check(
                        Mathf.Abs(visual.localPosition.y) < 5f && body.min.y >= actor.transform.position.y - 0.2f && body.min.y <= actor.transform.position.y + 0.3f,
                        "Animated dragon rests on the gameplay ground " + i + " offset=" + (body.min.y - actor.transform.position.y)
                    );
                    check(body.size.y > 2f && body.size.y < 10f, "Visible dragon has a boss-sized body " + i);
                    var begin = typeof(BeachBossController).GetMethod("BeginDragonSkill", flags);
                    hp.RestoreChapterHealth(100f, 100f);
                    Physics.SyncTransforms();
                    begin.Invoke(boss, new object[] { BeachDragonSkill.Claw });
                    check(boss.Telegraphing && boss.DragonActionActive && hp.CurrentHealth == 100f, "Telegraph precedes claw damage " + i);
                    boss.TickEncounter(Time.time + 2f, 1.4f);
                    check(hp.CurrentHealth == 76f, "Locked claw releases one real damage application " + i);
                    boss.TickEncounter(Time.time + 2.1f, 0.1f);
                    check(hp.CurrentHealth == 76f, "Claw does not hit again on the next frame " + i);
                    boss.SetEncounterActive(false);
                    check(!boss.DragonActionActive && !boss.Telegraphing, "Pause cancels pending skill " + i);
                    boss.SetEncounterActive(true);
                    hp.RestoreChapterHealth(100f, 100f);
                    begin.Invoke(boss, new object[] { BeachDragonSkill.Claw });
                    target.transform.position += Vector3.right * 10f;
                    Physics.SyncTransforms();
                    boss.TickEncounter(Time.time + 4f, 1.4f);
                    check(hp.CurrentHealth == 100f, "Player can dodge the locked cone " + i);
                    boss.SetEncounterActive(false);
                    boss.SetEncounterActive(true);
                    target.transform.position = new Vector3(10000, 0, 10005);
                    hp.RestoreChapterHealth(100f, 100f);
                    Physics.SyncTransforms();
                    if (i > 0)
                    {
                        Vector3 rest = visual.localPosition;
                        begin.Invoke(boss, new object[] { BeachDragonSkill.AirRain });
                        actor.GetComponent<Health>().TakeDamage(boss.Health.MaxHealth * 0.51f);
                        boss.TickEncounter(Time.time + 4.1f, 0.2f);
                        check(
                            boss.Enraged && (int)typeof(BeachBossController).GetField("dragonAttackCount", flags).GetValue(boss) == 3,
                            "Enrage cannot add untelegraphed air-strike points " + i
                        );
                        check(visual.localPosition.y > rest.y, "Air attack lifts only the visual rig " + i);
                        boss.InterruptSkill(2f);
                        check(
                            visual.localPosition == rest && !boss.DragonActionActive,
                            "Interrupted flight restores ground pose and cancels damage " + i
                        );
                    }

                    begin.Invoke(boss, new object[] { BeachDragonSkill.Claw });
                    boss.Health.RestoreChapterHealth(boss.Health.MaxHealth, 0f);
                    boss.TickEncounter(Time.time + 8f, 0.1f);
                    check(!boss.DragonActionActive && !boss.Telegraphing, "Death cancels pending attacks " + i);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }

            check(
                !BeachBossController.DragonConeHits(Vector3.right * 6f, Vector3.zero, Vector3.forward, 7f, 65f) && BeachBossController.DragonConeHits(Vector3.forward * 6f, Vector3.zero, Vector3.forward, 7f, 65f),
                "Cone warning and damage directions agree"
            );
            foreach (float side in new[] { 0f, 2.4f, 2.5f, 2.6f, 11.9f, 12.1f })
            {
                check(
                    BeachBossController.DragonWingHits(Vector3.right * side, Vector3.zero, Vector3.right) == (side > 2.5f && side <= 12f),
                    "Wing gust safe gap and outer edge " + side
                );
            }

            check(
                sourceControllers.Select(System.IO.File.ReadAllText).SequenceEqual(snapshots),
                "Imported source Animator controllers unchanged"
            );
            check(!EditorApplication.isPlayingOrWillChangePlaymode, "All dragon checks stayed in Edit Mode");
            return report.Count + " dragon model/animation/attack/chapter checks passed; Edit Mode.\n" + string.Join("\n", report);
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(fixture, true);
            if (opened)
            {
                EditorSceneManager.CloseScene(battle, true);
            }

            bolts.Clear();
            bolts.AddRange(priorBolts);
        }
    }

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [MenuItem("Tools/Beach Game/Validate Free Art and Boss Mechanics (No Play Mode)")]
    public static void Menu() => Debug.Log(Run());

    public static string Run()
    {
        return BeachValidationStorageScope.Run(RunIsolated);
    }

    private static string RunIsolated()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");
        int count = 0;
        Action<bool, string> check = (pass, name) =>
        {
            if (!pass) throw new InvalidOperationException("Free art check: " + name);
            count++;
        };
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        check(
            catalog.characters.Length == 6 && catalog.characters.Select(e => e.id).Distinct().Count() == 6,
            "Stable unique six-character catalog"
        );
        var source = UnityEngine.Object.FindObjectOfType<PlayerController>();
        check(source != null, "Authored battle player remains present");
        var original = SceneManager.GetActiveScene();
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var random = UnityEngine.Random.state;
        try
        {
            SceneManager.SetActiveScene(temp);
            var camera = new GameObject("ArtTestCamera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetPositionAndRotation(new Vector3(25000, 1.5f, -6), Quaternion.identity);
            foreach (var entry in catalog.characters)
            {
                check(entry.Available && entry.portrait != null, "Available character with real portrait " + entry.id);
                if (entry.isDefault) continue;
                var avatar = UnityEngine.Object.Instantiate(entry.playerPrefab);
                avatar.transform.position = Vector3.right * 25000;
                check(
                    BeachCharacterBinding.Compatible(avatar) && avatar.GetComponent<CharacterController>() != null,
                    "Complete playable prefab " + entry.id
                );
                foreach (var t in avatar.GetComponentsInChildren<Transform>(true))
                {
                    check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0, "No missing script " + t.name);
                }

                var a = avatar.GetComponent<Animator>();
                check(
                    a.avatar.isValid && a.avatar.isHuman && !a.applyRootMotion && a.runtimeAnimatorController == source.GetComponent<Animator>().runtimeAnimatorController,
                    "Valid corrected Humanoid with existing game controller " + entry.id
                );
                a.Rebind();
                a.Update(0);
                a.SetLayerWeight(1, 0);
                foreach (string state in new[] {
                    "Idle_Guard_AR",
                    "Run_guard_AR",
                    "WalkFront_Shoot_AR",
                    "WalkLeft_Shoot_AR",
                    "WalkRight_Shoot_AR",
                    "WalkBack_Shoot_AR"
                })
                {
                    a.Play(state, 0, 0.2f);
                    a.Update(0.1f);
                    check(a.GetCurrentAnimatorStateInfo(0).IsName(state), "Actual character state evaluated " + state);
                    float upright = a.GetBoneTransform(HumanBodyBones.Head).position.y - a.GetBoneTransform(HumanBodyBones.RightFoot).position.y;
                    check(upright > 0.7f, "Character is upright in " + state);
                }

                a.Play("Run_guard_AR", 0, 0.2f);
                a.Update(0.1f);
                var foot = a.GetBoneTransform(HumanBodyBones.RightFoot);
                Vector3 before = foot.position;
                a.Update(0.31f);
                check((foot.position - before).sqrMagnitude > 0.001f, "Actual foot animation changes over time " + entry.id);
                var combat = avatar.GetComponent<PlayerCombat>();
                var so = new SerializedObject(combat);
                var muzzle = (Transform)so.FindProperty("firePoint").objectReferenceValue;
                var gun = (Transform)so.FindProperty("weaponVisual").objectReferenceValue;
                bool legacy = entry.id == "polyart";
                check(
                    muzzle != null && (legacy ? so.FindProperty("rightArmBone").objectReferenceValue != null && so.FindProperty("leftArmBone").objectReferenceValue != null : gun != null && muzzle.IsChildOf(a.GetBoneTransform(HumanBodyBones.RightHand))),
                    "Authored weapon and muzzle binding " + entry.id
                );
                check(
                    so.FindProperty("spineBone").objectReferenceValue != null && (legacy || so.FindProperty("rightArmBone").objectReferenceValue == null),
                    "Original arm rig or replacement rigid weapon " + entry.id
                );
                Invoke(avatar.GetComponent<Health>(), "Awake");
                Invoke(avatar.GetComponent<PlayerAnimation>(), "Awake");
                Invoke(combat, "Awake");
                Field(combat, "aimCamera", camera);
                a.SetLayerWeight(1, 1);
                a.Play("Idle_Shoot_Ar", 1, 0.2f);
                a.Update(0.1f);
                check(a.GetCurrentAnimatorStateInfo(1).IsName("Idle_Shoot_Ar"), "Upper-body shooting actually evaluates " + entry.id);
                typeof(PlayerCombat).GetMethod("AlignWeaponToAim", Private).Invoke(combat, new object[] { 1f });
                Vector3 target = (Vector3)typeof(PlayerCombat).GetMethod("GetAimTarget", Private).Invoke(combat, null);
                check(
                    Vector3.Dot(muzzle.forward, (target - muzzle.position).normalized) > 0.98f,
                    "Rigid weapon agrees with hitscan aim " + entry.id
                );
                check(
                    combat.TotalAmmo == 180 && so.FindProperty("shotFeedback").objectReferenceValue == avatar.GetComponent<ShotFeedback>(),
                    "Finite ammo and self-owned feedback " + entry.id
                );
                UnityEngine.Object.DestroyImmediate(avatar);
            }

            var targetAvatar = new GameObject("BossTarget", typeof(CharacterController), typeof(Health));
            targetAvatar.transform.position = Vector3.right * 25000;
            Invoke(targetAvatar.GetComponent<Health>(), "Awake");
            var director = new GameObject("BossDirectorFixture").AddComponent<EnemyDirector>();
            string[] names = { "Crab", "Cthulhu", "YellowDragon" };
            var authored = UnityEngine.Object.FindObjectsOfType<EnemyDirector>().First(d => d != director);
            var configured = new SerializedObject(authored).FindProperty("bossPrefabs");
            check(configured.arraySize == 3, "Three Boss prefabs wired in battle scene");
            for (int i = 0; i < names.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/FreeArt/" + names[i] + "_Boss.prefab");
                check(configured.GetArrayElementAtIndex(i).objectReferenceValue == prefab, "Correct Boss tier model " + names[i]);
                var go = UnityEngine.Object.Instantiate(prefab);
                go.transform.position = Vector3.right * 25000 + Vector3.forward * 8;
                go.GetComponent<NavMeshAgent>().enabled = false;
                var habitat = go.GetComponent<EnemyHabitat>();
                check(
                    !habitat.IsWater && (i == 0 ? habitat.FlightHeightRange.y < 0.1f : habitat.FlightHeightRange.x >= 1f && habitat.FlightHeightRange.y > habitat.FlightHeightRange.x),
                    "Ground crab / varied floating Boss heights " + names[i]
                );
                var a = go.GetComponent<Animator>();
                var controller = (AnimatorController)a.runtimeAnimatorController;
                check(
                    a.avatar.isValid && !a.avatar.isHuman && !a.applyRootMotion,
                    "Native monster rig without humanoid retarget " + names[i]
                );
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                a.Rebind();
                a.Update(0);
                foreach (var state in controller.layers[0].stateMachine.states)
                {
                    var clip = state.state.motion as AnimationClip;
                    check(
                        clip != null && clip.length > 0 && AssetDatabase.GetAssetPath(clip).Contains(names[i] + ".fbx"),
                        "Own imported animation " + state.state.name
                    );
                    check(
                        clip.isLooping == (state.state.name == "Idle" || state.state.name == "Move"),
                        "Loop only locomotion, not hit/death/attack " + state.state.name
                    );
                    a.Play(state.state.name, 0, 0.2f);
                    a.Update(0.1f);
                    check(a.GetCurrentAnimatorStateInfo(0).IsName(state.state.name), "Actual monster state evaluated " + state.state.name);
                }

                a.Play("Move", 0, 0.2f);
                a.Update(0.05f);
                var bones = go.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(r => r.bones).Distinct().ToArray();
                var rotations = bones.Select(b => b.localRotation).ToArray();
                a.Update(0.18f);
                check(
                    bones.Where((b, index) => Quaternion.Angle(b.localRotation, rotations[index]) > 0.1f).Any(),
                    "Real monster bones animate " + names[i]
                );
                var boss = go.AddComponent<BeachBossController>();
                boss.Configure(i + 1, targetAvatar.transform, null, director);
                check(boss.Health.MaxHealth == 280 + 100 * i, "Tier HP configured on instance, not source");
                if (i == 1)
                {
                    director.BeginEncounter(0, 0, 2);
                    Field(director, "<ActiveBoss>k__BackingField", boss);
                    int pending = director.PendingCount;
                    boss.TickEncounter(Time.time + 10, 0.1f);
                    check(!boss.GuardsCalled && director.PendingCount == pending, "Healthy sea monster does not summon");
                    boss.Health.TakeDamage(190);
                    director.SetEncounterActive(false);
                    boss.TickEncounter(Time.time + 11, 0.1f);
                    check(!boss.GuardsCalled && director.PendingCount == pending, "Paused director rejects summons");
                    director.SetEncounterActive(true);
                    boss.TickEncounter(Time.time + 12, 0.1f);
                    check(
                        boss.GuardsCalled && director.PendingCount == pending + 2,
                        "Actual half-health Boss adds exactly two finite guards"
                    );
                    boss.TickEncounter(Time.time + 13, 0.1f);
                    check(director.PendingCount == pending + 2, "Guard summon cannot repeat");
                }

                if (i == 2)
                {
                    boss.TickEncounter(Time.time + 10, 0);
                    check(!boss.Telegraphing, "Pause does not begin pulse");
                    boss.TickEncounter(Time.time + 10, 0.1f);
                    check(boss.Telegraphing && go.GetComponentInChildren<LineRenderer>().enabled, "Actual dragon starts visible warning");
                    boss.SetEncounterActive(false);
                    check(!boss.Telegraphing && !go.GetComponentInChildren<LineRenderer>().enabled, "Pause cancels skill warning");
                }

                UnityEngine.Object.DestroyImmediate(go);
            }

            var normal = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Swarm09PA.prefab");
            check(
                normal.GetComponent<Health>().MaxHealth == 100 && normal.GetComponent<BeachBossController>() == null,
                "Regular enemy source still untouched"
            );
            int styled = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene == temp) continue;
                foreach (var button in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true)))
                {
                    if (button.image == null) continue;
                    string artPath = AssetDatabase.GetAssetPath(button.image.sprite);
                    bool mobileArt = artPath.StartsWith("Assets/UI/Beach/");
                    check(
                        button.image.sprite != null && (mobileArt || artPath.StartsWith("Assets/ThirdParty/KenneyUI/")),
                        "Authored button art assigned " + button.name
                    );
                    check(
                        mobileArt ? button.GetComponent<BeachButtonMotion>() != null : button.transition == Selectable.Transition.SpriteSwap && button.spriteState.pressedSprite != null,
                        "Current press feedback assigned " + button.name
                    );
                    styled++;
                }
            }

            check(styled >= 39, "Lobby and combat buttons both restyled");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
            foreach (char c in "弹药已用尽，要补给吗？半血限次召唤护卫巨蟹守卫潮汐海怪烈焰幼龙夏日便装海岸巡逻珊瑚海盗初始队员")
            {
                check(font.HasCharacter(c), "Runtime prompt glyph " + c);
            }

            return "Free art / Boss: " + count + " Edit Mode checks passed; actual animations, aim alignment and finite summons evaluated. No Play Mode or live save writes.";
        }
        finally
        {
            UnityEngine.Random.state = random;
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temp, true);
        }
    }

    private static void Field(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);

    private static void Invoke(object target, string method) => target.GetType().GetMethod(method, Private).Invoke(target, null);
}
