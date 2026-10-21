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
using Object = UnityEngine.Object;

/// <summary>
/// Explicit Edit Mode shore-query benchmarks and escort lifecycle regression; never enters Play Mode.
/// </summary>
public static class BeachEscortPerformanceValidation
{
    public const string Folder = "Docs/Testing/EscortStall-20261019/";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Hidden).GetValue(owner);

    private static void Set(object owner, string field, object value) => owner.GetType().GetField(field, Hidden).SetValue(owner, value);

    private static bool LegacyProject(
        EnemyHabitat habitat,
        Vector3 desired,
        WaterRefugeZone zone,
        ArenaBoundary arena,
        Vector3[] points,
        out Vector3 result
    )
    {
        result = desired;
        desired = arena.Clamp(desired, 2f);
        NavMeshHit hit;
        if (NavMesh.SamplePosition(desired, out hit, 4, NavMesh.AllAreas) && habitat.Allows(hit.position, zone, arena))
        {
            result = hit.position;
            return true;
        }

        float best = 18 * 18;
        bool found = false;
        foreach (var point in points)
        {
            if (!habitat.Allows(point, zone, arena)) continue;
            Vector3 delta = point - desired;
            delta.y = 0;
            if (delta.sqrMagnitude >= best) continue;
            best = delta.sqrMagnitude;
            result = point;
            found = true;
        }

        return found;
    }

    public static string Run() => BeachValidationStorageScope.Run(Validate);

    private static string Validate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        Directory.CreateDirectory(Folder);
        var lines = new List<string>();
        int checks = 0;
        Action<bool, string> check = (valid, message) =>
        {
            if (!valid) throw new InvalidOperationException(message);
            checks++;
        };
        var fields = new[] { "cachedZone", "waterPoints", "landPoints" }.Select(n => typeof(EnemyHabitat).GetField(n, BindingFlags.Static | BindingFlags.NonPublic)).ToArray();
        var cache = fields.Select(f => f.GetValue(null)).ToArray();
        var original = SceneManager.GetActiveScene();
        try
        {
            foreach (string path in new[] { "Assets/Scenes/SampleScene.unity", BeachKingdomTownSetup.ScenePath })
            {
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened)
                {
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                }

                SceneManager.SetActiveScene(scene);
                GameObject host = null;
                GameObject avatar = null;
                try
                {
                    var roots = scene.GetRootGameObjects();
                    var source = roots.SelectMany(r => r.GetComponentsInChildren<BeachChapterMission>()).Single();
                    var sourcePlayer = roots.SelectMany(r => r.GetComponentsInChildren<PlayerController>()).Single();
                    var zone = sourcePlayer.GetComponent<PlayerWaterRefuge>().WaterZone;
                    var arena = sourcePlayer.GetComponent<PlayerWaterRefuge>().Arena;
                    var sourceDirector = roots.SelectMany(r => r.GetComponentsInChildren<EnemyDirector>()).Single();
                    var prefabs = Get<GameObject[]>(sourceDirector, "enemyPrefabs");
                    var habitats = prefabs.Where(p => p != null && p.GetComponent<EnemyHabitat>() != null).Select(p => p.GetComponent<EnemyHabitat>()).GroupBy(h => h.IsWater).Select(g => g.First());
                    EnemyHabitat.Prime(zone);
                    var entries = Get<BeachEscortRoutes>(source, "escortRoutes").Entries.Where(r => (r.chapter >= 13) == path.EndsWith("KingdomBattle.unity")).ToArray();
                    foreach (var habitat in habitats)
                    {
                        var points = (Vector3[])fields[habitat.IsWater ? 1 : 2].GetValue(null);
                        var cases = entries.SelectMany(r => new[] { r.waterPoints[r.waterPoints.Length / 2], r.shorePoints[r.shorePoints.Length / 2] }).Take(8).ToArray();
                        foreach (var desired in cases)
                        {
                            Vector3 expected;
                            Vector3 actual;
                            var timer = System.Diagnostics.Stopwatch.StartNew();
                            bool oldValid = LegacyProject(habitat, desired, zone, arena, points, out expected);
                            timer.Stop();
                            double before = timer.Elapsed.TotalMilliseconds;
                            long bytes = GC.GetAllocatedBytesForCurrentThread();
                            timer.Restart();
                            bool valid = habitat.TryProject(desired, zone, arena, NavMesh.AllAreas, out actual);
                            timer.Stop();
                            long allocated = GC.GetAllocatedBytesForCurrentThread() - bytes;
                            check(
                                valid == oldValid && (!valid || (actual - expected).sqrMagnitude < 0.000001f),
                                "Projection changed legal destination"
                            );
                            check(allocated == 0, "Warm projection allocated managed memory");
                            lines.Add(scene.name + " " + habitat.name + " desired=" + desired + " legacyMs=" + before.ToString("F3") + " fixedMs=" + timer.Elapsed.TotalMilliseconds.ToString("F3") + " allocated=" + allocated + " equivalent=true");
                        }
                    }

                    host = new GameObject("Escort lifecycle regression");
                    SceneManager.MoveGameObjectToScene(host, scene);
                    avatar = Object.Instantiate(sourcePlayer.gameObject);
                    SceneManager.MoveGameObjectToScene(avatar, scene);
                    foreach (var behaviour in avatar.GetComponentsInChildren<MonoBehaviour>())
                    {
                        behaviour.enabled = false;
                    }

                    var hp = avatar.GetComponent<Health>();
                    hp.ResetHealth();
                    var director = host.AddComponent<EnemyDirector>();
                    EditorUtility.CopySerialized(sourceDirector, director);
                    director.BindPlayer(avatar.transform);
                    var mission = host.AddComponent<BeachChapterMission>();
                    EditorUtility.CopySerialized(source, mission);
                    mission.Configure(
                        director,
                        avatar.transform,
                        hp,
                        avatar.GetComponent<PlayerWaterRefuge>(),
                        avatar.GetComponent<PlayerCombat>()
                    );
                    Action<BeachEscortRoutes.Route, bool> cycle = (route, complete) =>
                    {
                        director.SetStage(route.chapter, route.wave);
                        mission.Begin(route.chapter, route.wave);
                        var escort = mission.Escort;
                        check(
                            escort != null && string.IsNullOrEmpty(mission.FailureReason),
                            "Escort initialization failed " + route.chapter
                        );
                        int limit = complete ? 5000 : 100;
                        for (int tick = 0; tick < limit && !escort.Complete; tick++)
                        {
                            int index = Get<int>(escort, "pointIndex");
                            int previous = Mathf.Max(0, index - 1);
                            Vector3 segment = route.waterPoints[index] - route.waterPoints[previous];
                            float fraction = segment.sqrMagnitude > 0.001f ? Mathf.Clamp01(Vector3.Dot(escort.transform.position - route.waterPoints[previous], segment) / segment.sqrMagnitude) : 0;
                            avatar.transform.position = Vector3.Lerp(route.shorePoints[previous], route.shorePoints[index], fraction);
                            escort.Tick(0.1f);
                        }

                        if (complete)
                        {
                            check(escort.Complete, "Escort did not complete " + route.chapter);
                        }

                        mission.End();
                        check(host.GetComponentsInChildren<BeachEscortMission>().Length == 0, "Escort child remained");
                        check(
                            !scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachEscortMission>()).Any(),
                            "Orphan escort remained"
                        );
                    };
                    foreach (var route in entries)
                    {
                        cycle(route, true);
                        lines.Add("PASS full escort simulation " + route.chapter + "/" + route.wave);
                    }

                    foreach (var route in entries)
                    {
                        cycle(route, false);
                    }

                    int objects = scene.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<Transform>(true).Length);
                    int materials = Resources.FindObjectsOfTypeAll<Material>().Length;
                    int meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length;
                    for (int batch = 0; batch < 3; batch++)
                    {
                        foreach (var route in entries)
                        {
                            for (int repeat = 0; repeat < 5; repeat++)
                            {
                                cycle(route, false);
                            }
                        }

                        int after = scene.GetRootGameObjects().Sum(r => r.GetComponentsInChildren<Transform>(true).Length);
                        check(after == objects, "Mission objects grew across repetitions");
                        check(Resources.FindObjectsOfTypeAll<Material>().Length == materials, "Materials grew across repetitions");
                        check(Resources.FindObjectsOfTypeAll<Mesh>().Length == meshes, "Meshes grew across repetitions");
                        lines.Add("PASS lifecycle batch " + batch + " " + scene.name + " transforms=" + after + " materials=" + materials + " meshes=" + meshes);
                    }

                    if (entries.Length > 0)
                    {
                        var route = entries[0];
                        director.SetStage(route.chapter, route.wave);
                        mission.Begin(route.chapter, route.wave);
                        var dead = new GameObject("Destroyed attacker probe");
                        var enemy = dead.AddComponent<EnemyAI>();
                        Get<HashSet<EnemyAI>>(mission.Escort, "attackers").Add(enemy);
                        Object.DestroyImmediate(dead);
                        typeof(BeachEscortMission).GetMethod("AssignAttackers", Hidden).Invoke(mission.Escort, null);
                        check(Get<HashSet<EnemyAI>>(mission.Escort, "attackers").Count == 0, "Destroyed attacker reference retained");
                        var missing = new GameObject("Destroyed owner probe");
                        Get<List<GameObject>>(director, "ownedEnemies").Add(missing);
                        Object.DestroyImmediate(missing);
                        Set(director, "encounterControlled", true);
                        Set(director, "encounterRunning", true);
                        Set(director, "currentEnemiesAlive", 1);
                        director.TickEncounter(0, 0.1f);
                        check(Get<List<GameObject>>(director, "ownedEnemies").Count == 0, "Destroyed owned enemy reference retained");
                        mission.End();
                        lines.Add("PASS destroyed attacker and director references pruned " + scene.name);
                    }
                }
                finally
                {
                    if (host != null)
                    {
                        var mission = host.GetComponent<BeachChapterMission>();
                        if (mission != null)
                        {
                            mission.End();
                        }

                        Object.DestroyImmediate(host);
                    }

                    if (avatar != null)
                    {
                        Object.DestroyImmediate(avatar);
                    }

                    SceneManager.SetActiveScene(original);
                    if (opened)
                    {
                        EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }

            lines.Add(checks + " shore projection/escort lifecycle checks passed; no Play Mode, no runtime frame-rate claim");
            File.WriteAllLines(Folder + "Regression.txt", lines);
            return lines.Last();
        }
        finally
        {
            for (int i = 0; i < fields.Length; i++)
            {
                fields[i].SetValue(null, cache[i]);
            }

            SceneManager.SetActiveScene(original);
        }
    }
}
