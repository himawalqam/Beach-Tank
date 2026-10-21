using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Disposable Edit Mode fixtures exercise actual arrivals, swept shots and tutorial state.
/// </summary>
public static class BeachAnimeValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Anime rebuild: " + label);
        checks++;
    }

    private static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Hidden).GetValue(owner);

    private static void Set(object owner, string field, object value) => owner.GetType().GetField(field, Hidden).SetValue(owner, value);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        checks = 0;
        var intro = new BeachOnboarding();
        intro.Begin(Vector3.zero, 5);
        intro.Tick(100, Vector3.up * 10, Vector2.zero, false, 5);
        Check(intro.Step == 0 && intro.BlocksArrivals, "No arbitrary timer or vertical movement skips safe start");
        intro.Tick(1, Vector3.right * 3, Vector2.zero, false, 5);
        Check(intro.Step == 1 && intro.BlocksArrivals, "Actual movement required");
        intro.Tick(1, Vector3.right * 3, Vector2.right * 17, false, 5);
        Check(intro.Step == 1, "Small look input insufficient");
        intro.Tick(1, Vector3.right * 3, Vector2.right, false, 5);
        Check(intro.Step == 2 && !intro.BlocksArrivals, "Camera lesson releases arrivals");
        intro.Tick(30, Vector3.right * 3, Vector2.zero, false, 5);
        Check(intro.Step == 2, "Fire lesson requires actual shot");
        intro.Tick(1, Vector3.right * 3, Vector2.zero, false, 6);
        Check(intro.Step == 3, "Shot advances tutorial");
        intro.Tick(7, Vector3.zero, Vector2.zero, false, 6);
        Check(intro.Complete, "Final guidance completes");
        intro.Begin(Vector3.zero, 0);
        intro.Skip();
        Check(intro.Complete, "Completed profiles skip safely");
        BeachProfile decoded;
        bool future;
        Check(
            BeachProfileRepository.Decode(
                BeachProfileRepository.Encode(new BeachProfile { tutorialCompleted = true }),
                out decoded,
                out future
            ) && decoded.tutorialCompleted,
            "Tutorial survives profile roundtrip"
        );
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        var roots = battle.GetRootGameObjects();
        var source = roots.SelectMany(r => r.GetComponentsInChildren<EnemyDirector>(true)).Single();
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        foreach (var entry in catalog.characters.Where(e => e.id != "polyart"))
        {
            foreach (var renderer in entry.playerPrefab.GetComponentsInChildren<Renderer>())
            {
                foreach (var mat in renderer.sharedMaterials)
                {
                    Check(
                        mat != null && mat.shader != null && mat.shader.name != "Hidden/InternalErrorShader" && ShaderUtil.GetShaderMessages(mat.shader).All(m => m.severity != UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error),
                        "Valid active character material " + entry.id + "/" + renderer.name
                    );
                }
            }
        }

        var refuge = roots.SelectMany(r => r.GetComponentsInChildren<PlayerWaterRefuge>(true)).Single();
        var gates = roots.SelectMany(r => r.GetComponentsInChildren<BeachSpawnGate>()).ToArray();
        Check(gates.Length == 5 && gates.Count(g => g.water) == 2, "Three streets and two water arrival lanes");
        NavMeshHit origin;
        Check(NavMesh.SamplePosition(refuge.transform.position, out origin, 8, NavMesh.AllAreas), "Player start on baked NavMesh");
        foreach (var gate in gates)
        {
            Check(
                gate.water ? !refuge.WaterZone.IsDryGround(gate.transform.position) : refuge.WaterZone.IsDryGround(gate.transform.position),
                "Lane habitat " + gate.title
            );
            if (!gate.water)
            {
                var route = new NavMeshPath();
                Check(
                    NavMesh.CalculatePath(origin.position, gate.transform.position, NavMesh.AllAreas, route) && route.status == NavMeshPathStatus.PathComplete,
                    "Lane reachable " + gate.title
                );
            }
        }

        var original = SceneManager.GetActiveScene();
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var instanceField = typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        var originalPool = instanceField.GetValue(null);
        EnemyDirector director = null;
        try
        {
            SceneManager.SetActiveScene(temp);
            var host = new GameObject("Director fixture");
            director = host.AddComponent<EnemyDirector>();
            Set(director, "enemyPrefabs", Get<GameObject[]>(source, "enemyPrefabs"));
            Set(director, "bossPrefabs", Get<GameObject[]>(source, "bossPrefabs"));
            instanceField.SetValue(null, new GameObject("Pool fixture").AddComponent<ObjectPoolManager>());
            director.BindPlayer(refuge.transform);
            director.SetStage(1, 1);
            director.BeginEncounter(4, 0);
            float now = Time.time;
            director.TickEncounter(now + 1.1f, 0.1f);
            Check(director.LivingCount == 0 && !string.IsNullOrEmpty(director.ReinforcementStatus), "Warn before first arrival");
            var announced = Get<BeachSpawnGate>(director, "announcedGate");
            director.TickEncounter(now + 2, 0.1f);
            Check(director.LivingCount == 0, "Full windup before enemies exist");
            director.SetEncounterActive(false);
            director.TickEncounter(now + 4, 0.1f);
            Check(director.LivingCount == 0, "Pause freezes arrivals");
            director.SetEncounterActive(true);
            director.TickEncounter(now + 4, 0.1f);
            Check(director.LivingCount == 2 && director.PendingCount == 2, "Opening groups contain two enemies, not whole encounter");
            foreach (var enemy in Get<List<GameObject>>(director, "ownedEnemies"))
            {
                Vector3 a = enemy.transform.position - refuge.transform.position;
                a.y = 0;
                Check(a.magnitude >= 9, "Arrival keeps player distance");
                Check(Vector3.Distance(enemy.transform.position, announced.transform.position) < 11, "Arrival belongs to announced lane");
                Check(refuge.WaterZone.IsDryGround(enemy.transform.position), "Land arrivals use dry ground");
            }

            director.TickEncounter(now + 9, 0.1f);
            Check(director.LivingCount == 2, "Recovery interval between groups");
            director.TickEncounter(now + 10.1f, 0.1f);
            Check(!string.IsNullOrEmpty(director.ReinforcementStatus), "Next group also announced");
            director.TickEncounter(now + 13, 0.1f);
            Check(director.LivingCount == 4 && director.PendingCount == 0, "Second batch completes opening quota");
            director.TryAddMissionPressure(2);
            var defeated = Get<List<GameObject>>(director, "ownedEnemies")[0].GetComponent<Health>();
            defeated.ResetHealth();
            defeated.TakeDamage(10000);
            Check(director.LivingCount == 3, "Actual death releases one population slot");
            director.TickEncounter(now + 20, 0.1f);
            director.TickEncounter(now + 23, 0.1f);
            Check(director.LivingCount == 4 && director.PendingCount == 1, "Batch respects opening cap even when only one slot is free");
            director.ClearEncounter();
            director.SetStage(8, 1);
            director.BeginEncounter(0, 2);
            director.TickEncounter(now + 20, 0.1f);
            Check(Get<BeachSpawnGate>(director, "announcedGate").water, "Water wave selects water lane");
            director.TickEncounter(now + 22, 0.1f);
            Check(director.LivingCount == 2 && director.PendingCount == 0, "Water enemies actually arrive");
            director.ClearEncounter();
            var owner = new GameObject("Shooter").transform;
            owner.position = new Vector3(20000, 100, 20000);
            var target = new GameObject("Target", typeof(BoxCollider), typeof(Health));
            target.transform.position = owner.position + Vector3.forward * 10;
            target.GetComponent<Health>().ResetHealth();
            var cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cover.transform.position = owner.position + Vector3.forward * 5;
            cover.transform.localScale = new Vector3(3, 3, 1);
            Physics.SyncTransforms();
            Check(
                BeachEnemyBolt.Launch(owner, target.transform, owner.position, target.transform.position, 10, ~0),
                "Hostile bolt available"
            );
            var bolt = UnityEngine.Object.FindObjectsOfType<BeachEnemyBolt>().Single();
            bolt.Tick(1);
            Check(!bolt.gameObject.activeSelf && target.GetComponent<Health>().CurrentHealth == 100, "Swept projectile stops at cover");
            UnityEngine.Object.DestroyImmediate(cover);
            Physics.SyncTransforms();
            BeachEnemyBolt.Launch(owner, target.transform, owner.position, target.transform.position, 10, ~0);
            bolt.Tick(0);
            Check(
                bolt.transform.position == owner.position && target.GetComponent<Health>().CurrentHealth == 100,
                "Paused projectile neither moves nor deals damage"
            );
            bolt.Tick(1);
            Check(!bolt.gameObject.activeSelf && target.GetComponent<Health>().CurrentHealth == 90, "Swept projectile damages target once");
            bolt.Tick(1);
            Check(target.GetComponent<Health>().CurrentHealth == 90, "Inactive projectile cannot repeat damage");
            BeachEnemyBolt.Launch(owner, target.transform, owner.position, target.transform.position, 10, ~0);
            target.transform.position += Vector3.right * 4;
            Physics.SyncTransforms();
            bolt.Tick(1);
            Check(
                target.GetComponent<Health>().CurrentHealth == 90 && bolt.gameObject.activeSelf,
                "Locked aim permits sidestep instead of homing"
            );
            bolt.Tick(3);
            Check(!bolt.gameObject.activeSelf, "Missed projectile expires");
        }
        finally
        {
            if (director != null)
            {
                director.ClearEncounter();
            }

            instanceField.SetValue(null, originalPool);
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temp, true);
            // Telegraph fixtures are transient and may not be saved into authored scenes.
            foreach (var gate in gates)
            {
                var warning = gate.transform.Find("Reinforcement warning");
                if (warning != null)
                {
                    UnityEngine.Object.DestroyImmediate(warning.gameObject);
                }
            }
        }

        foreach (BeachVfx.Cue cue in Enum.GetValues(typeof(BeachVfx.Cue)))
        {
            var fx = Resources.Load<GameObject>("BeachAnime/" + cue);
            Check(fx != null, "Particle prefab " + cue);
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
            {
                Check(
                    !ps.main.loop && ps.main.maxParticles <= 18 && ps.main.startLifetime.constantMax <= 2.4f,
                    "Bounded particles " + ps.name
                );
                Check(
                    ps.GetComponent<ParticleSystemRenderer>().sharedMaterial.GetTexture("_BaseMap") != null,
                    "Real particle mask " + ps.name
                );
            }
        }

        Check(!EditorApplication.isPlaying, "Stayed in Edit Mode");
        return checks + " anime checks passed: safe onboarding, real land/water batches, warning/distance/pause, cover/dodge/damage/lifetime, bounded effects.";
    }

    public static string CaptureGameplay(string path)
    {
        return BeachValidationStorageScope.Run(() =>
        {
            var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
            var player = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)).Single();
            bool wasActive = player.gameObject.activeSelf;
            var sky = RenderSettings.skybox;
            var sun = RenderSettings.sun;
            var ambient = RenderSettings.ambientMode;
            var light = RenderSettings.ambientLight;
            bool fog = RenderSettings.fog;
            var fogColor = RenderSettings.fogColor;
            float density = RenderSettings.fogDensity;
            try
            {
                player.gameObject.SetActive(false);
                using (var fixture = new BeachPhoneUIValidation.Fixture(false))
                {
                    RenderSettings.skybox = sky;
                    RenderSettings.sun = sun;
                    RenderSettings.ambientMode = ambient;
                    RenderSettings.ambientLight = light;
                    RenderSettings.fog = fog;
                    RenderSettings.fogColor = fogColor;
                    RenderSettings.fogDensity = density;
                    fixture.Resize(1600, 900, new Rect(32, 16, 1536, 884));
                    var actor = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath).Find("default").playerPrefab);
                    actor.transform.SetPositionAndRotation(player.transform.position, Quaternion.identity);
                    var animator = actor.GetComponent<Animator>();
                    animator.Rebind();
                    animator.Update(0);
                    animator.Play("Idle_Guard_AR", 0, 0.3f);
                    animator.Update(0.1f);
                    fixture.Camera.transform.position = actor.transform.position + new Vector3(0, 3.2f, -5);
                    fixture.Camera.transform.LookAt(actor.transform.position + new Vector3(0, 1.3f, 9));
                    var model = new BeachRunModel();
                    model.Begin(1);
                    var view = fixture.Root.GetComponent<BeachRunUI>();
                    view.Show(model, new BeachProgress(0), new BeachUpgrade[3]);
                    view.UpdateEncounter(model, "学会移动与射击", Vector3.zero, false, 0, 6, false, null, actor.transform, Quaternion.identity);
                    view.UpdateGuidance("左下摇杆移动 · 向前走 3 米", "");
                    var layout = fixture.Safe.Find("GameplayHUD").GetComponent<BeachControlLayout>();
                    Set(layout, "profile", new BeachProfile());
                    layout.Apply();
                    fixture.Safe.Find("GameplayHUD/HealthPanel/HealthTMP").GetComponent<TMPro.TextMeshProUGUI>().text = "100 / 100";
                    fixture.Safe.Find("GameplayHUD/CombatHUD/AmmoValue").GetComponent<TMPro.TextMeshProUGUI>().text = "30 / 30";
                    fixture.Layout();
                    fixture.Camera.Render();
                    var previous = RenderTexture.active;
                    var texture = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                    try
                    {
                        RenderTexture.active = fixture.Texture;
                        texture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                        texture.Apply();
                        System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
                    }
                    finally
                    {
                        RenderTexture.active = previous;
                        UnityEngine.Object.DestroyImmediate(texture);
                    }
                }

                return path;
            }
            finally
            {
                player.gameObject.SetActive(wasActive);
            }
        });
    }

    public static string CaptureHarbor(string path, bool gameplay = false)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var original = SceneManager.GetActiveScene();
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        var player = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)).Single();
        bool wasActive = player.gameObject.activeSelf;
        var sky = RenderSettings.skybox;
        var sun = RenderSettings.sun;
        var ambient = RenderSettings.ambientMode;
        var ambientLight = RenderSettings.ambientLight;
        bool fog = RenderSettings.fog;
        var fogColor = RenderSettings.fogColor;
        float fogDensity = RenderSettings.fogDensity;
        var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var target = new RenderTexture(1600, 900, 24);
        var previous = RenderTexture.active;
        try
        {
            player.gameObject.SetActive(false);
            SceneManager.SetActiveScene(temp);
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = ambient;
            RenderSettings.ambientLight = ambientLight;
            RenderSettings.fog = fog;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            var actor = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath).Find("default").playerPrefab);
            actor.transform.SetPositionAndRotation(player.transform.position, Quaternion.Euler(0, 0, 0));
            var animator = actor.GetComponent<Animator>();
            animator.Rebind();
            animator.Update(0);
            animator.Play("Idle_Guard_AR", 0, 0.3f);
            animator.Update(0.1f);
            var cam = new GameObject("Harbor preview camera", typeof(Camera)).GetComponent<Camera>();
            cam.fieldOfView = 60;
            cam.farClipPlane = 400;
            cam.targetTexture = target;
            cam.transform.position = gameplay ? actor.transform.position + new Vector3(0, 3.2f, -5) : new Vector3(38, 3, -100);
            cam.transform.LookAt(gameplay ? actor.transform.position + new Vector3(0, 1.3f, 9) : new Vector3(26, -10, -49));
            cam.Render();
            RenderTexture.active = target;
            var texture = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            texture.Apply();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            cam.targetTexture = null;
            return path;
        }
        finally
        {
            RenderTexture.active = previous;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temp, true);
            player.gameObject.SetActive(wasActive);
        }
    }
}
