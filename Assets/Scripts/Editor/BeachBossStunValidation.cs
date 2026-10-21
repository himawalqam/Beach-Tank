using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Actual imported rig, health events and committed attack phases without entering Play Mode.
/// </summary>
public static class BeachBossStunValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Folder = "Docs/Testing/BossStun-20261016";

    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Hidden).SetValue(owner, value);

    private static void Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, args);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var original = SceneManager.GetActiveScene();
        var random = UnityEngine.Random.state;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var log = new List<string>();
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            log.Add("PASS " + name);
        };
        string prefabPath = "Assets/Gameplay/BossDragons/DragonNightmare_Boss.prefab";
        byte[] prefabBefore = File.ReadAllBytes(prefabPath);
        RenderTexture texture = null;
        Camera camera = null;
        try
        {
            SceneManager.SetActiveScene(scene);
            Directory.CreateDirectory(Folder);
            var target = new GameObject("Stun test target", typeof(CapsuleCollider), typeof(Health));
            target.transform.position = new Vector3(10000, 0, 10012);
            target.GetComponent<CapsuleCollider>().center = Vector3.up;
            var targetHealth = target.GetComponent<Health>();
            targetHealth.ResetHealth();
            targetHealth.SetStageSafe(true);
            var actor = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
            actor.SetActive(true);
            actor.transform.position = new Vector3(10000, 0, 10000);
            foreach (var node in actor.GetComponentsInChildren<Transform>(true))
            {
                node.gameObject.layer = 30;
            }

            var agent = actor.GetComponent<NavMeshAgent>();
            agent.enabled = false;
            var ai = actor.GetComponent<EnemyAI>();
            Call(ai, "Awake");
            ai.ConfigureTarget(target.transform, null);
            var boss = actor.GetComponent<BeachBossController>();
            var rig = Get<Animator>(boss, "dragonAnimator");
            rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            rig.Rebind();
            rig.Update(0f);
            boss.Configure(1, target.transform, null, null, 4);
            rig.Play("Idle", 0, 0f);
            rig.Update(0f);
            int deaths = 0;
            boss.Health.OnDeath += () => deaths++;
            boss.Health.OnTakeDamageEvent += (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), ai, typeof(EnemyAI).GetMethod("HandleTakeDamage", Hidden));
            var colliders = actor.GetComponentsInChildren<Collider>(true);
            var colliderStates = colliders.Select(c => c.enabled).ToArray();
            Call(boss, "DrawArmor");
            var arc = Get<LineRenderer>(boss, "armorArc");
            var fullArc = new Vector3[arc.positionCount];
            arc.GetPositions(fullArc);
            camera = new GameObject("Boss state preview").AddComponent<Camera>();
            camera.cullingMask = (1 << 30) | 1;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.11f, 0.14f);
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.transform.position = actor.transform.position + new Vector3(8, 5, 10);
            camera.transform.LookAt(actor.transform.position + Vector3.up * 1.5f);
            var light = new GameObject("Boss preview light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.cullingMask = 1 << 30;
            light.transform.rotation = Quaternion.Euler(40, -35, 0);
            texture = new RenderTexture(900, 650, 24);
            camera.targetTexture = texture;
            for (int window = 1; window <= 3; window++)
            {
                float threshold = 1f - window * 0.25f;
                boss.Health.TakeDamage(boss.Health.CurrentHealth - boss.Health.MaxHealth * threshold + 0.1f);
                check(boss.ArmorBreaks == window && boss.ArmorStunned && boss.OwnsCombat, "Threshold opens one fixed stun " + window);
                check(
                    boss.DirectDamageFactor == 1f && boss.DamageFactorFrom(actor.transform.position - Vector3.forward * 8f) == 1f,
                    "Stun takes exactly unarmored damage from all sides " + window
                );
                check(!boss.ArmorClosed && !arc.enabled, "Entire shield disappears only during the stun " + window);
                float health = boss.Health.CurrentHealth;
                Quaternion facing = actor.transform.rotation;
                boss.SetEncounterActive(false);
                boss.TickEncounter(100f, 1f);
                rig.Update(1f);
                check(boss.ArmorStunRemaining == 3f && boss.ArmorStunned, "Encounter pause freezes stun and visual state " + window);
                boss.SetEncounterActive(true);
                boss.TickEncounter(101.91f, 1.91f);
                var state = rig.GetCurrentAnimatorStateInfo(0);
                check(
                    state.IsName("Die") && state.normalizedTime >= 0.998f && rig.speed == 0f,
                    "Actual Die clip reaches its held final pose " + window
                );
                camera.Render();
                // Edit Mode refreshes the skinning cache on its first visible render.
                var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                var pose = mesh.vertices;
                UnityEngine.Object.DestroyImmediate(mesh);
                if (window == 1)
                {
                    Capture(camera, texture, "Stunned.png");
                }

                target.transform.position = actor.transform.position - Vector3.forward * 8f;
                ai.ArchetypeFace(-Vector3.forward);
                Call(ai, "Face", -Vector3.forward);
                Call(ai, "Update");
                boss.Health.TakeDamage(1f);
                rig.Update(0.5f);
                boss.TickEncounter(102.5f, 0.59f);
                check(
                    Mathf.Abs(boss.ArmorStunRemaining - 0.5f) < 0.001f && boss.ArmorBreaks == window,
                    "Hits neither restart nor chain the stun " + window
                );
                check(Quaternion.Angle(actor.transform.rotation, facing) < 0.001f, "Stun blocks all turning paths " + window);
                mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                float poseDrift = mesh.vertices.Zip(pose, (a, b) => Vector3.Distance(a, b)).Max();
                check(
                    poseDrift < 0.0001f,
                    "Final imported bone pose stays frozen " + window + " drift=" + poseDrift + " normalized=" + rig.GetCurrentAnimatorStateInfo(0).normalizedTime + " transition=" + rig.IsInTransition(0)
                );
                UnityEngine.Object.DestroyImmediate(mesh);
                check(
                    deaths == 0 && !boss.Health.IsDead && boss.Health.CurrentHealth == health - 1f && colliders.Select(c => c.enabled).SequenceEqual(colliderStates),
                    "Stun preserves life and hittable colliders " + window
                );
                boss.TickEncounter(103.01f, 0.51f);
                rig.Update(0.25f);
                Call(boss, "DrawArmor");
                check(
                    !boss.ArmorStunned && boss.ArmorClosed && boss.DirectDamageFactor == 0.3f && rig.speed == 1f,
                    "Recovery restores original protection and animation speed " + window
                );
                var restored = new Vector3[arc.positionCount];
                arc.GetPositions(restored);
                check(restored.SequenceEqual(fullArc), "Shield geometry is completely restored without shrinking " + window);
                check(rig.GetCurrentAnimatorStateInfo(0).IsName("Idle"), "Recovered living boss leaves death presentation " + window);
            }

            Capture(camera, texture, "Recovered.png");
            boss.Health.Heal(10000f);
            boss.Health.TakeDamage(boss.Health.MaxHealth * 0.8f);
            check(boss.ArmorBreaks == 3 && !boss.ArmorStunned, "Healing and later damage cannot add a fourth stun");
            var gun = target.AddComponent<PlayerCombat>();
            foreach (bool stunned in new[] { false, true })
            {
                foreach (bool rear in new[] { false, true })
                {
                    boss.Configure(1, target.transform, null, null, 4);
                    Call(boss, "LockBossFacing", Vector3.forward);
                    if (stunned)
                    {
                        boss.Health.TakeDamage(boss.Health.MaxHealth * 0.26f);
                    }
                    else
                    {
                        Set(boss, "dragonSkill", BeachDragonSkill.Claw);
                        Set(boss, "dragonPhase", 2);
                    }

                    target.transform.position = actor.transform.position + Vector3.forward * (rear ? -6f : 6f);
                    Physics.SyncTransforms();
                    Vector3 origin = target.transform.position + Vector3.up * 1.5f;
                    Vector3 aim = actor.GetComponent<Collider>().bounds.center;
                    float beforeHit = boss.Health.CurrentHealth;
                    gun.FirePattern(origin, (aim - origin).normalized, false, false);
                    float expected = stunned ? 10f : rear ? 4.5f : 3f;
                    check(
                        Mathf.Abs(beforeHit - boss.Health.CurrentHealth - expected) < 0.001f,
                        "Actual player raycast applies correct front/rear damage stunned=" + stunned + " rear=" + rear
                    );
                }
            }

            foreach (var skill in new[] { BeachDragonSkill.Claw, BeachDragonSkill.LeapSlam, BeachDragonSkill.HornRush })
            {
                boss.Configure(1, target.transform, null, null, 4);
                target.transform.position = actor.transform.position + Vector3.forward * 12f;
                Set(boss, "dragonSkill", skill);
                Set(boss, "dragonPhase", 1);
                Set(boss, "dragonWarning", 20f);
                Set(boss, "dragonClock", 0f);
                Call(boss, "LockBossFacing", Vector3.forward);
                target.transform.position = actor.transform.position - Vector3.forward * 8f;
                ai.ArchetypeFace(-Vector3.forward);
                Call(ai, "Face", -Vector3.forward);
                Call(ai, "Update");
                check(
                    !boss.RearOpening && Quaternion.Angle(actor.transform.rotation, Quaternion.identity) < 0.01f,
                    "Windup locks direction before players dodge " + skill
                );
                Set(boss, "dragonPhase", 2);
                Set(boss, "dragonRecovery", 10f);
                Set(boss, "dragonTo", actor.transform.position);
                Set(boss, "dragonPrevious", actor.transform.position);
                check(
                    boss.RearOpening && Mathf.Abs(boss.DamageFactorFrom(target.transform.position) - 0.45f) < 0.0001f,
                    "Committed attack rewards a real rear hit " + skill
                );
                check(
                    boss.DamageFactorFrom(actor.transform.position + Vector3.forward * 8f) == 0.3f && boss.DamageFactorFrom(actor.transform.position + Vector3.right * 8f) == 0.3f,
                    "Front and side retain armor strength " + skill
                );
                Call(boss, "LateUpdate");
                check(Get<LineRenderer>(boss, "rearGlow").enabled, "Exposed back has an in-world visual response " + skill);
                if (skill == BeachDragonSkill.HornRush)
                {
                    boss.TickEncounter(200f, 0.01f);
                    check(Get<int>(boss, "dragonPhase") == 4 && boss.OwnsCombat, "Arrival starts recovery instead of immediate pursuit");
                    for (int frame = 0; frame < 89; frame++)
                    {
                        boss.TickEncounter(200f + (frame + 1) / 60f, 1f / 60f);
                        ai.ArchetypeFace(-Vector3.forward);
                        check(
                            boss.RearOpening && Vector3.Dot(actor.transform.forward, Vector3.forward) > 0.999f,
                            "No backward tracking during rush recovery frame " + frame
                        );
                    }

                    rig.Update(0.2f);
                    Capture(camera, texture, "RearOpening.png");
                    boss.TickEncounter(202f, 0.03f);
                    Call(boss, "LateUpdate");
                    check(
                        !boss.OwnsCombat && !boss.RearOpening && !Get<LineRenderer>(boss, "rearGlow").enabled,
                        "Recovery ends after 1.5 seconds and clears the opening"
                    );
                }

                boss.SetEncounterActive(false);
                Call(boss, "LateUpdate");
                check(!boss.RearOpening && !Get<LineRenderer>(boss, "rearGlow").enabled, "Cancel removes rear bonus and glow " + skill);
            }

            check(
                BeachBossController.DragonConeHits(
                    actor.transform.position + Vector3.forward * 4f,
                    actor.transform.position,
                    Vector3.forward,
                    7f,
                    65f
                ) && !BeachBossController.DragonConeHits(
                    actor.transform.position - Vector3.forward * 4f,
                    actor.transform.position,
                    Vector3.forward,
                    7f,
                    65f
                ),
                "A frontal claw genuinely misses the player who gets behind it"
            );
            boss.Configure(1, target.transform, null, null, 4);
            boss.Health.TakeDamage(boss.Health.MaxHealth * 0.26f);
            boss.TickEncounter(1.91f, 1.91f);
            boss.Health.TakeDamage(10000f);
            check(
                boss.Health.IsDead && deaths == 1 && !boss.ArmorStunned && rig.speed == 1f,
                "A real lethal hit during held pose releases the freeze and emits death exactly once"
            );
            boss.Configure(1, target.transform, null, null, 4);
            rig.Update(0.3f);
            check(
                !boss.Health.IsDead && boss.ArmorBreaks == 0 && !boss.OwnsCombat && rig.speed == 1f,
                "Retry resets stun, armor progress and animator ownership"
            );
            boss.Health.TakeDamage(boss.Health.MaxHealth * 0.26f);
            boss.TickEncounter(1.91f, 1.91f);
            Call(boss, "OnDisable");
            Call(boss, "OnEnable");
            rig.Update(0.3f);
            check(
                !boss.ArmorStunned && rig.speed == 1f && rig.GetCurrentAnimatorStateInfo(0).IsName("Idle"),
                "Disable and enable cannot leave the living rig frozen in Die"
            );
            check(prefabBefore.SequenceEqual(File.ReadAllBytes(prefabPath)), "Imported prefab and animation references are not rewritten");
            check(!EditorApplication.isPlaying, "No Play Mode entered");
            string report = log.Count + " boss stun / animation / opening checks passed in Edit Mode\n" + string.Join("\n", log);
            File.WriteAllText(Folder + "/Validation.txt", report);
            return report.Split('\n')[0];
        }
        finally
        {
            if (camera != null)
            {
                camera.targetTexture = null;
            }

            if (texture != null)
            {
                texture.Release();
                UnityEngine.Object.DestroyImmediate(texture);
            }

            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            UnityEngine.Random.state = random;
        }
    }

    public static string Regression()
    {
        var original = SceneManager.GetActiveScene();
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !battle.isLoaded;
        try
        {
            if (opened)
            {
                battle = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
            }

            var results = new[] {
                BeachBossAmmoValidation.Run(),
                BeachEconomyValidation.Run(),
                BeachFreeArtValidation.Dragons().Split('\n')[0],
                BeachBreezeHUDValidation.Run()
            };
            File.WriteAllLines(Folder + "/Regression.txt", results);
            return string.Join("\n", results);
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            if (opened)
            {
                EditorSceneManager.CloseScene(battle, true);
            }
        }
    }

    private static void Capture(Camera camera, RenderTexture texture, string name)
    {
        camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = texture;
        var image = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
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
