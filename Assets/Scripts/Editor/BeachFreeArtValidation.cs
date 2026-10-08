using System;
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

/// <summary>Real imported art / animation and Boss integration checks in isolated Edit Mode fixtures.</summary>
public static class BeachFreeArtValidation
{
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
        Action<bool, string> check = (pass, name) => { if (!pass) throw new InvalidOperationException("Free art check: " + name); count++; };
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        check(catalog.characters.Length == 6 && catalog.characters.Select(e => e.id).Distinct().Count() == 6, "Stable unique six-character catalog");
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
                check(BeachCharacterBinding.Compatible(avatar) && avatar.GetComponent<CharacterController>() != null, "Complete playable prefab " + entry.id);
                foreach (var t in avatar.GetComponentsInChildren<Transform>(true))
                    check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0, "No missing script " + t.name);
                var a = avatar.GetComponent<Animator>();
                check(a.avatar.isValid && a.avatar.isHuman && !a.applyRootMotion && a.runtimeAnimatorController == source.GetComponent<Animator>().runtimeAnimatorController,
                    "Valid corrected Humanoid with existing game controller " + entry.id);
                a.Rebind(); a.Update(0); a.SetLayerWeight(1, 0);
                foreach (string state in new[] { "Idle_Guard_AR", "Run_guard_AR", "WalkFront_Shoot_AR", "WalkLeft_Shoot_AR", "WalkRight_Shoot_AR", "WalkBack_Shoot_AR" })
                {
                    a.Play(state, 0, 0.2f); a.Update(0.1f);
                    check(a.GetCurrentAnimatorStateInfo(0).IsName(state), "Actual character state evaluated " + state);
                    float upright = a.GetBoneTransform(HumanBodyBones.Head).position.y - a.GetBoneTransform(HumanBodyBones.RightFoot).position.y;
                    check(upright > 0.7f, "Character is upright in " + state);
                }
                a.Play("Run_guard_AR", 0, 0.2f); a.Update(0.1f);
                var foot = a.GetBoneTransform(HumanBodyBones.RightFoot); Vector3 before = foot.position;
                a.Update(0.31f); check((foot.position - before).sqrMagnitude > 0.001f, "Actual foot animation changes over time " + entry.id);
                var combat = avatar.GetComponent<PlayerCombat>(); var so = new SerializedObject(combat);
                var muzzle = (Transform)so.FindProperty("firePoint").objectReferenceValue;
                var gun = (Transform)so.FindProperty("weaponVisual").objectReferenceValue;
                bool legacy = entry.id == "polyart";
                check(muzzle != null && (legacy ? so.FindProperty("rightArmBone").objectReferenceValue != null && so.FindProperty("leftArmBone").objectReferenceValue != null
                    : gun != null && muzzle.IsChildOf(a.GetBoneTransform(HumanBodyBones.RightHand))), "Authored weapon and muzzle binding " + entry.id);
                check(so.FindProperty("spineBone").objectReferenceValue != null && (legacy || so.FindProperty("rightArmBone").objectReferenceValue == null),
                    "Original arm rig or replacement rigid weapon " + entry.id);
                Invoke(avatar.GetComponent<Health>(), "Awake"); Invoke(avatar.GetComponent<PlayerAnimation>(), "Awake"); Invoke(combat, "Awake");
                Field(combat, "aimCamera", camera);
                a.SetLayerWeight(1, 1); a.Play("Idle_Shoot_Ar", 1, 0.2f); a.Update(0.1f);
                check(a.GetCurrentAnimatorStateInfo(1).IsName("Idle_Shoot_Ar"), "Upper-body shooting actually evaluates " + entry.id);
                typeof(PlayerCombat).GetMethod("AlignWeaponToAim", Private).Invoke(combat, new object[] { 1f });
                Vector3 target = (Vector3)typeof(PlayerCombat).GetMethod("GetAimTarget", Private).Invoke(combat, null);
                check(Vector3.Dot(muzzle.forward, (target - muzzle.position).normalized) > 0.98f, "Rigid weapon agrees with hitscan aim " + entry.id);
                check(combat.TotalAmmo == 180 && so.FindProperty("shotFeedback").objectReferenceValue == avatar.GetComponent<ShotFeedback>(), "Finite ammo and self-owned feedback " + entry.id);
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
                var go = UnityEngine.Object.Instantiate(prefab); go.transform.position = Vector3.right * 25000 + Vector3.forward * 8;
                go.GetComponent<NavMeshAgent>().enabled = false;
                var habitat = go.GetComponent<EnemyHabitat>();
                check(!habitat.IsWater && (i == 0 ? habitat.FlightHeightRange.y < 0.1f : habitat.FlightHeightRange.x >= 1f && habitat.FlightHeightRange.y > habitat.FlightHeightRange.x),
                    "Ground crab / varied floating Boss heights " + names[i]);
                var a = go.GetComponent<Animator>(); var controller = (AnimatorController)a.runtimeAnimatorController;
                check(a.avatar.isValid && !a.avatar.isHuman && !a.applyRootMotion, "Native monster rig without humanoid retarget " + names[i]);
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate; a.Rebind(); a.Update(0);
                foreach (var state in controller.layers[0].stateMachine.states)
                {
                    var clip = state.state.motion as AnimationClip;
                    check(clip != null && clip.length > 0 && AssetDatabase.GetAssetPath(clip).Contains(names[i] + ".fbx"), "Own imported animation " + state.state.name);
                    check(clip.isLooping == (state.state.name == "Idle" || state.state.name == "Move"), "Loop only locomotion, not hit/death/attack " + state.state.name);
                    a.Play(state.state.name, 0, 0.2f); a.Update(0.1f);
                    check(a.GetCurrentAnimatorStateInfo(0).IsName(state.state.name), "Actual monster state evaluated " + state.state.name);
                }
                a.Play("Move", 0, 0.2f); a.Update(0.05f);
                var bones = go.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(r => r.bones).Distinct().ToArray();
                var rotations = bones.Select(b => b.localRotation).ToArray(); a.Update(0.18f);
                check(bones.Where((b, index) => Quaternion.Angle(b.localRotation, rotations[index]) > 0.1f).Any(), "Real monster bones animate " + names[i]);
                var boss = go.AddComponent<BeachBossController>(); boss.Configure(i + 1, targetAvatar.transform, null, director);
                check(boss.Health.MaxHealth == 280 + 100 * i, "Tier HP configured on instance, not source");
                if (i == 1)
                {
                    director.BeginEncounter(0, 0, 2);
                    Field(director, "<ActiveBoss>k__BackingField", boss);
                    int pending = director.PendingCount; boss.TickEncounter(Time.time + 10, 0.1f);
                    check(!boss.GuardsCalled && director.PendingCount == pending, "Healthy sea monster does not summon");
                    boss.Health.TakeDamage(190); director.SetEncounterActive(false); boss.TickEncounter(Time.time + 11, 0.1f);
                    check(!boss.GuardsCalled && director.PendingCount == pending, "Paused director rejects summons");
                    director.SetEncounterActive(true); boss.TickEncounter(Time.time + 12, 0.1f);
                    check(boss.GuardsCalled && director.PendingCount == pending + 2, "Actual half-health Boss adds exactly two finite guards");
                    boss.TickEncounter(Time.time + 13, 0.1f); check(director.PendingCount == pending + 2, "Guard summon cannot repeat");
                }
                if (i == 2)
                {
                    boss.TickEncounter(Time.time + 10, 0); check(!boss.Telegraphing, "Pause does not begin pulse");
                    boss.TickEncounter(Time.time + 10, 0.1f);
                    check(boss.Telegraphing && go.GetComponentInChildren<LineRenderer>().enabled, "Actual dragon starts visible warning");
                    boss.SetEncounterActive(false); check(!boss.Telegraphing && !go.GetComponentInChildren<LineRenderer>().enabled, "Pause cancels skill warning");
                }
                UnityEngine.Object.DestroyImmediate(go);
            }
            var normal = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Swarm09PA.prefab");
            check(normal.GetComponent<Health>().MaxHealth == 100 && normal.GetComponent<BeachBossController>() == null, "Regular enemy source still untouched");
            int styled = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i); if (scene == temp) continue;
                foreach (var button in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Button>(true)))
                {
                    if (button.image == null) continue;
                    string artPath = AssetDatabase.GetAssetPath(button.image.sprite);
                    bool mobileArt = artPath.StartsWith("Assets/UI/Beach/");
                    check(button.image.sprite != null && (mobileArt || artPath.StartsWith("Assets/ThirdParty/KenneyUI/")), "Authored button art assigned " + button.name);
                    check(mobileArt ? button.GetComponent<BeachButtonMotion>() != null
                        : button.transition == Selectable.Transition.SpriteSwap && button.spriteState.pressedSprite != null, "Current press feedback assigned " + button.name); styled++;
                }
            }
            check(styled >= 39, "Lobby and combat buttons both restyled");
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
            foreach (char c in "弹药已用尽，要补给吗？半血限次召唤护卫巨蟹守卫潮汐海怪烈焰幼龙夏日便装海岸巡逻珊瑚海盗初始队员")
                check(font.HasCharacter(c), "Runtime prompt glyph " + c);
            return "Free art / Boss: " + count + " Edit Mode checks passed; actual animations, aim alignment and finite summons evaluated. No Play Mode or live save writes.";
        }
        finally { UnityEngine.Random.state = random; SceneManager.SetActiveScene(original); EditorSceneManager.CloseScene(temp, true); }
    }
    private static void Field(object target, string field, object value) => target.GetType().GetField(field, Private).SetValue(target, value);
    private static void Invoke(object target, string method) => target.GetType().GetMethod(method, Private).Invoke(target, null);
}
