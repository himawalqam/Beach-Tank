using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Physics, actual firing, modal raycasts and native navigation queries; never enters Play Mode.
/// </summary>
public static class BeachElectricModalCrowdValidation
{
    public const string Folder = "Docs/Testing/ElectricModalCrowd-20261017";
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

    private static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, Hidden | BindingFlags.Public).Invoke(target, args);

    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Hidden).GetValue(target);

    private static void Set(object target, string field, object value) => target.GetType().GetField(field, Hidden).SetValue(target, value);

    private static List<string> log;

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
        log.Add("PASS " + label);
    }

    public static string Install()
    {
        Directory.CreateDirectory("Assets/Resources/BeachWeapons");
        AssetDatabase.Refresh();
        const string path = "Assets/Resources/BeachWeapons/ElectricArc.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Resources.Load<Material>("BeachAdventure/AbilityGlow"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.SetTexture("_BaseMap", Texture2D.whiteTexture);
        material.SetColor("_BaseColor", new Color(2f, 3.5f, 4f, 1f));
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return "Authored electric arc material; no scene or control positions modified.";
    }

    private static string Report(string name)
    {
        string result = log.Count + " " + name + " checks passed in Edit Mode";
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Folder + "/" + name + ".txt", result + "\n" + string.Join("\n", log));
        return result;
    }

    public static string Weapons()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        log = new List<string>();
        Check(BeachWeaponGameplayValidation.Run().Contains("passed"), "Existing real-physics penetration and spread regression passes");
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        var random = UnityEngine.Random.state;
        var actors = new List<EnemyAI>();
        try
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
            var player = Object.Instantiate(catalog.characters.First(c => c.id == BeachCharacterCatalog.DefaultId).playerPrefab);
            player.transform.position = new Vector3(10000, 100, 10000);
            var combat = player.GetComponent<PlayerCombat>();
            Call(player.GetComponent<PlayerAnimation>(), "Awake");
            Call(combat, "Awake");
            Set(combat, "hitMask", (LayerMask)(1 << 29));
            Set(combat, "soundscape", null);
            Set(combat, "shotFeedback", null);
            var run = new BeachRunModel();
            Vector3 origin = player.transform.position;
            var main = Enemy(origin + Vector3.forward * 8, actors);
            var land = Enemy(origin + new Vector3(3, 0, 8), actors);
            var water = Enemy(origin + new Vector3(-3, 0, 8), actors);
            var habitat = water.gameObject.AddComponent<EnemyHabitat>();
            var hs = new SerializedObject(habitat);
            hs.FindProperty("region").enumValueIndex = 1;
            hs.ApplyModifiedPropertiesWithoutUndo();
            var outside = Enemy(origin + new Vector3(7, 0, 8), actors);
            var blocked = Enemy(origin + new Vector3(0, 0, 12), actors);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.layer = 29;
            wall.transform.position = origin + new Vector3(0, 0, 10);
            wall.transform.localScale = new Vector3(1.5f, 3, 0.3f);
            combat.ConfigureAdventure(4, 1);
            combat.ApplyRunStats(run, 0);
            Physics.SyncTransforms();
            combat.FirePattern(origin, Vector3.forward, true, false);
            float direct = 22f * 1.1f;
            float chain = direct * 0.45f;
            Check(Mathf.Abs(main.CurrentHealth - (500 - direct)) < 0.02f, "Electric direct hit retains weapon damage");
            Check(
                Mathf.Abs(land.CurrentHealth - (500 - chain)) < 0.02f && Mathf.Abs(water.CurrentHealth - (500 - chain)) < 0.02f,
                "A single real shot conducts to both land and water enemies"
            );
            Check(outside.CurrentHealth == 500 && blocked.CurrentHealth == 500, "Range boundary and solid wall stop secondary conduction");
            Check(
                land.GetComponent<BeachEnemyStatus>().ElectricCharges == 1 && water.GetComponent<BeachEnemyStatus>().ElectricCharges == 1,
                "Secondary targets receive one charge each despite multiple possible colliders"
            );
            land.gameObject.AddComponent<SphereCollider>().radius = 0.7f;
            Physics.SyncTransforms();
            combat.FirePattern(origin, Vector3.forward, true, false);
            Check(Mathf.Abs(land.CurrentHealth - (500 - chain * 2)) < 0.02f, "Multiple colliders do not duplicate conducted damage");
            combat.FirePattern(origin, Vector3.forward, true, false);
            Check(
                main.GetComponent<EnemyAI>().State == EnemyAI.AIState.Hit && water.GetComponent<EnemyAI>().State == EnemyAI.AIState.Hit,
                "Third exposure interrupts both direct and conducted normal enemies"
            );
            var boss = outside.gameObject.AddComponent<BeachBossController>();
            boss.Configure(1, player.transform, null, null, 4);
            outside.transform.position = origin + new Vector3(4, 0, 8);
            Physics.SyncTransforms();
            float bossBefore = outside.CurrentHealth;
            combat.FirePattern(origin, Vector3.forward, true, false);
            Check(
                Mathf.Abs(outside.CurrentHealth - (bossBefore - chain * 0.3f)) < 0.02f && !outside.GetComponent<BeachEnemyStatus>().ElectricHit(),
                "Conducted damage respects boss armor and control immunity"
            );
            boss.enabled = false;
            outside.gameObject.SetActive(false);
            main.SetEncounterMaxHealth(1);
            main.ResetHealth();
            float before = land.CurrentHealth;
            combat.FirePattern(origin, Vector3.forward, true, false);
            Check(main.IsDead && land.CurrentHealth < before, "A killing direct hit still emits its discharge");
            foreach (var actor in actors)
            {
                actor.gameObject.SetActive(false);
            }

            wall.SetActive(false);
            var first = Enemy(origin + Vector3.forward * 6, actors);
            var second = Enemy(origin + Vector3.forward * 10, actors);
            var afterWall = Enemy(origin + Vector3.forward * 14, actors);
            wall.SetActive(true);
            wall.transform.position = origin + Vector3.forward * 12;
            wall.transform.localScale = new Vector3(5, 5, 0.3f);
            for (int weapon = 0; weapon < BeachWeaponCatalog.Count; weapon++)
            {
                first.ResetHealth();
                second.ResetHealth();
                afterWall.ResetHealth();
                combat.ConfigureAdventure(weapon, 1);
                combat.ApplyRunStats(run, 0);
                Physics.SyncTransforms();
                combat.FirePattern(origin, Vector3.forward, true, false);
                var def = BeachWeaponCatalog.Get(weapon);
                float expected = def.Damage * (1 + def.AimBonus) * (weapon == 2 ? 7 : 1);
                Check(
                    Mathf.Abs(first.CurrentHealth - (500 - expected)) < 0.05f,
                    "Actual weapon " + weapon + " applies its full expected direct/pellet damage"
                );
                Check(
                    weapon == 3 ? second.CurrentHealth < 500 : weapon == 4 ? Mathf.Abs(second.CurrentHealth - (500 - expected * 0.45f)) < 0.05f : second.CurrentHealth == 500,
                    "Weapon " + weapon + " distinguishes precision penetration, electric conduction and ordinary hits"
                );
                Check(afterWall.CurrentHealth == 500, "Weapon " + weapon + " cannot damage through solid cover");
                second.gameObject.SetActive(false);
                afterWall.gameObject.SetActive(false);
                wall.SetActive(false);
                first.transform.position = origin + Vector3.forward * (def.Range + 2);
                Physics.SyncTransforms();
                first.ResetHealth();
                combat.FirePattern(origin, Vector3.forward, true, false);
                Check(first.CurrentHealth == 500, "Weapon " + weapon + " respects its configured maximum range");
                first.transform.position = origin + Vector3.forward * 6;
                second.gameObject.SetActive(true);
                afterWall.gameObject.SetActive(true);
                wall.SetActive(true);
            }

            combat.ConfigureAdventure(4, 1);
            combat.ApplyRunStats(run, 0);
            first.ResetHealth();
            second.ResetHealth();
            Call(first.GetComponent<BeachEnemyStatus>(), "OnDisable");
            Call(second.GetComponent<BeachEnemyStatus>(), "OnDisable");
            var cards = new BeachBuildState();
            cards.Pick(BeachBuild.PiercingRounds);
            var effects = player.AddComponent<BeachBuildCombat>();
            effects.Bind(cards, combat, player.GetComponent<Health>());
            combat.BindBuild(effects);
            Physics.SyncTransforms();
            combat.FirePattern(origin, Vector3.forward, true, false);
            Check(
                first.GetComponent<BeachEnemyStatus>().ElectricCharges == 1 && second.GetComponent<BeachEnemyStatus>().ElectricCharges == 1,
                "Piercing plus conduction cannot stack multiple electric charges from one shot"
            );
            combat.BindBuild(null);
            var feedback = player.GetComponent<ShotFeedback>();
            feedback.Initialize();
            feedback.PreparePattern(8);
            var traces = (Array)typeof(ShotFeedback).GetField("traces", Hidden).GetValue(feedback);
            for (int i = 0; i < 8; i++)
            {
                feedback.ShowShot(player.transform, origin + new Vector3(i * 0.3f, 0, 8), false, false);
            }

            Check(
                traces.Length == 16 && traces.Cast<object>().Count(t => !float.IsNegativeInfinity((float)t.GetType().GetField("startedAt").GetValue(t))) == 8,
                "All eight shotgun pellet trails coexist in bounded player slots"
            );
            ArcCapture(origin);
            return Report("Weapons");
        }
        finally
        {
            foreach (var actor in actors)
            {
                ((IList<EnemyAI>)EnemyAI.ActiveEnemies).Remove(actor);
            }

            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            UnityEngine.Random.state = random;
            Physics.SyncTransforms();
        }
    }

    private static Health Enemy(Vector3 point, List<EnemyAI> actors)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.layer = 29;
        go.name = "Isolated combat target";
        go.transform.position = point;
        var hp = go.AddComponent<Health>();
        hp.SetEncounterMaxHealth(500);
        hp.ResetHealth();
        go.AddComponent<NavMeshAgent>().enabled = false;
        go.AddComponent<Animator>().enabled = false;
        var ai = go.AddComponent<EnemyAI>();
        Call(ai, "Awake");
        Set(ai, "identity", 1000 + actors.Count);
        ai.TrainingDummy = true;
        actors.Add(ai);
        ((IList<EnemyAI>)EnemyAI.ActiveEnemies).Add(ai);
        go.AddComponent<BeachEnemyStatus>();
        return hp;
    }

    private static void ArcCapture(Vector3 origin)
    {
        var method = typeof(BeachCombatBeam).GetMethod("ShowAt", BindingFlags.Static | BindingFlags.NonPublic);
        for (int i = 0; i < 80; i++)
        {
            method.Invoke(
                null,
                new object[] { origin + new Vector3(0, 0, 8), origin + new Vector3((i % 9 - 4) * 1.2f, 1, (i % 4) * 1.5f + 8), Color.cyan, true, Time.time });
        }

        var beams = Object.FindObjectsOfType<BeachCombatBeam>().Where(b => b.gameObject.scene == SceneManager.GetActiveScene()).ToArray();
        Check(beams.Length == 64, "Electric beam pool stays at its hard 64-link limit under saturation");
        Check(
            beams.All(b => b.GetComponent<LineRenderer>().positionCount == 12),
            "Each electric link has a visible multi-segment lightning shape"
        );
        foreach (var beam in beams)
        {
            beam.gameObject.SetActive(false);
        }

        foreach (var point in new[] {
            new Vector3(3, 0, 8),
            new Vector3(-3, 1, 8),
            new Vector3(1, 0, 12)
        })
        {
            method.Invoke(null, new object[] { origin + new Vector3(0, 0, 8), origin + point, Color.cyan, true, Time.time });
        }

        var camera = new GameObject("Electric preview camera").AddComponent<Camera>();
        camera.transform.position = origin + new Vector3(12, 10, -8);
        camera.transform.LookAt(origin + Vector3.forward * 9);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.025f, 0.055f, 0.075f);
        var rt = new RenderTexture(1400, 900, 24);
        camera.targetTexture = rt;
        var previous = RenderTexture.active;
        var image = new Texture2D(1400, 900, TextureFormat.RGB24, false);
        try
        {
            camera.Render();
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, 1400, 900), 0, 0);
            image.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Folder + "/ElectricArcs.png", image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(image);
        }
    }

    public static string Modals()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        log = new List<string>();
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        using (new BeachValidationStorageScope())
        {
            try
            {
                using (var f = new BeachPhoneUIValidation.Fixture(false))
                {
                    var view = f.Root.GetComponent<BeachRunUI>();
                    var model = new BeachRunModel();
                    model.Begin(4);
                    model.Pause();
                    view.Show(model, new BeachProgress(500), new BeachBuild[0]);
                    var editor = view.ControlsEditor;
                    var pause = Get<GameObject>(view, "pausePanel");
                    var group = pause.GetComponent<CanvasGroup>();
                    float alpha = group.alpha;
                    foreach (var size in new[] {
                        new Vector2Int(960, 540),
                        new Vector2Int(1600, 900),
                        new Vector2Int(2400, 1080)
                    })
                    {
                        foreach (bool preferences in new[] { false, true })
                        {
                            f.Resize(size.x, size.y, new Rect(30, 15, size.x - 60, size.y - 30));
                            editor.Open(new BeachProfile());
                            editor.ShowPreferences(preferences);
                            f.Layout();
                            f.Camera.Render();
                            Check(
                                editor.GetComponent<Canvas>().overrideSorting && editor.GetComponent<Canvas>().sortingOrder == f.Canvas.sortingOrder + 100,
                                "Settings own a stable top sorting order " + size + " preferences=" + preferences
                            );
                            Check(
                                group.alpha == 0 && !group.interactable && !group.blocksRaycasts,
                                "Pause panel is fully hidden and cannot receive settings input"
                            );
                            var close = Get<Button>(editor, "closeButton");
                            var hit = f.Raycast(f.Pixels((RectTransform)close.transform).center);
                            Check(
                                hit != null && hit.GetComponentInParent<Button>() == close,
                                "Settings close button wins the actual Canvas raycast"
                            );
                            hit = f.Raycast(new Vector2(3, 3));
                            Check(
                                hit != null && hit.transform.IsChildOf(editor.transform),
                                "Settings shade blocks clicks outside the safe area"
                            );
                            if (size.x == 1600)
                            {
                                Capture(f, preferences ? "Settings-Preferences.png" : "Settings-Layout.png");
                            }

                            editor.Close();
                            Check(
                                !editor.IsOpen && Mathf.Approximately(group.alpha, alpha) && group.interactable && group.blocksRaycasts,
                                "Closing settings restores the exact paused layer state"
                            );
                        }
                    }

                    model.BeginShopTrial();
                    model.Pause();
                    var owner = new GameObject("Trial back navigation fixture").AddComponent<BeachRunController>();
                    Set(owner, "view", view);
                    typeof(BeachRunController).GetField("run", Hidden).SetValue(owner, model);
                    editor.Open(new BeachProfile());
                    Call(owner, "HandleBack");
                    Check(
                        !editor.IsOpen && model.Phase == BeachRunPhase.Paused,
                        "Trial Escape closes settings first and leaves the game paused"
                    );
                }

                return Report("Modals");
            }
            finally
            {
                BeachTouchHitArea.SuspendEditorRefresh = refresh;
            }
        }
    }

    private static void Capture(BeachPhoneUIValidation.Fixture f, string name)
    {
        var previous = RenderTexture.active;
        var image = new Texture2D(f.Texture.width, f.Texture.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = f.Texture;
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            image.Apply();
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(Folder + "/" + name, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(image);
        }
    }

    public static string Crowd()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        log = new List<string>();
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        var actors = new List<EnemyAI>();
        var origin = new Vector3(10000, 0, 10000);
        NavMeshData data = null;
        NavMeshDataInstance instance = default;
        try
        {
            var settings = NavMesh.GetSettingsByID(0);
            data = NavMeshBuilder.BuildNavMeshData(
                settings,
                new List<NavMeshBuildSource> { new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, transform = Matrix4x4.TRS(origin - Vector3.up * 0.2f, Quaternion.identity, Vector3.one), size = new Vector3(80, 0.4f, 80), area = 0 } },
                new Bounds(origin, new Vector3(90, 10, 90)),
                Vector3.zero,
                Quaternion.identity
            );
            instance = NavMesh.AddNavMeshData(data);
            NavMeshHit ground;
            Check(NavMesh.SamplePosition(origin, out ground, 2, NavMesh.AllAreas), "Native navigation fixture has a valid floor");
            origin = ground.position;
            for (int i = 0; i < 8; i++)
            {
                var hp = Enemy(origin + new Vector3((i % 4) * 0.25f, 0, (i / 4) * 0.25f), actors);
                hp.GetComponent<EnemyAI>().TrainingDummy = false;
            }

            var goals = new List<Vector3>();
            foreach (var ai in actors)
            {
                var goal = (Vector3)Call(ai, "SpaceDestination", origin + Vector3.forward * 10, 0f);
                var path = new NavMeshPath();
                Check(
                    NavMesh.CalculatePath(ai.transform.position, goal, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete,
                    "Spread goal remains reachable on the native mesh"
                );
                Set(ai, "hasNavigationGoal", true);
                Set(ai, "reservedNavigationPoint", goal);
                goals.Add(goal);
            }

            float minimum = float.MaxValue;
            for (int i = 0; i < goals.Count; i++)
            {
                for (int j = i + 1; j < goals.Count; j++)
                {
                    minimum = Mathf.Min(minimum, Vector3.Distance(goals[i], goals[j]));
                }
            }

            Check(minimum > 1.1f, "Eight enemies sharing an objective reserve separate arrival points; minimum=" + minimum);
            for (int i = 0; i < actors.Count; i++)
            {
                actors[i].transform.position = origin + new Vector3(i * 4 - 14, 0, -16);
                Set(actors[i], "hasNavigationGoal", false);
                Set(actors[i], "hasCrowdChoice", false);
            }

            goals.Clear();
            foreach (var ai in actors)
            {
                var goal = (Vector3)Call(ai, "SpaceDestination", origin + Vector3.forward * 10, 1f);
                Set(ai, "hasNavigationGoal", true);
                Set(ai, "reservedNavigationPoint", goal);
                goals.Add(goal);
            }

            minimum = float.MaxValue;
            for (int i = 0; i < goals.Count; i++)
            {
                for (int j = i + 1; j < goals.Count; j++)
                {
                    minimum = Mathf.Min(minimum, Vector3.Distance(goals[i], goals[j]));
                }
            }

            Check(minimum > 2f, "Incoming enemies reserve distinct goals before their bodies form a crowd; minimum=" + minimum);
            var stable = (Vector3)Call(actors[0], "SpaceDestination", origin + Vector3.forward * 10, 1.1f);
            Check((stable - goals[0]).sqrMagnitude < 0.001f, "Arrival side stays stable across adjacent decisions");
            for (int i = 0; i < actors.Count; i++)
            {
                actors[i].transform.position = origin + new Vector3((i % 4) * 0.25f, 0, (i / 4) * 0.25f);
            }

            var idle = actors[0];
            idle.TrainingDummy = false;
            Vector3 yielding = (Vector3)Call(idle, "SpaceDestination", idle.transform.position, 1f);
            var yieldingPath = new NavMeshPath();
            Check(
                (yielding - idle.transform.position).sqrMagnitude > 0.25f && NavMesh.CalculatePath(idle.transform.position, yielding, NavMesh.AllAreas, yieldingPath),
                "Crowded idle spacing chooses a reachable yielding point instead of the shared position"
            );
            var kind = idle.gameObject.AddComponent<BeachEnemyArchetype>();
            Call(kind, "Awake");
            Set(idle, "archetype", kind);
            Set(kind, "kind", BeachEnemyKind.Charge);
            Set(kind, "winding", true);
            Vector3 locked = origin + Vector3.forward * 20;
            var committed = (Vector3)Call(idle, "SpaceDestination", locked, 2f);
            var chargePath = new NavMeshPath();
            Check(
                (committed - locked).sqrMagnitude < 0.001f && NavMesh.CalculatePath(idle.transform.position, committed, NavMesh.AllAreas, chargePath),
                "Charge windup keeps its native reachable destination without crowd offsets"
            );
            return Report("Crowd");
        }
        finally
        {
            foreach (var actor in actors)
            {
                ((IList<EnemyAI>)EnemyAI.ActiveEnemies).Remove(actor);
            }

            if (instance.valid)
            {
                instance.Remove();
            }

            if (data != null)
            {
                Object.DestroyImmediate(data);
            }

            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
