using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Actual baked map data is registered at an isolated offset; authored scenes are never saved.</summary>
public static class BeachSquadMapValidation
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Edit Mode required");
        }
        var report = new StringBuilder();
        foreach (string path in new[] { "Assets/Scenes/SampleScene.unity", "Assets/Scenes/KingdomBattle.unity" })
        {
            report.AppendLine(RunMap(path));
        }
        return report.ToString();
    }

    private static string RunMap(string path)
    {
        Scene original = SceneManager.GetActiveScene();
        Scene source = SceneManager.GetSceneByPath(path);
        bool opened = !source.IsValid() || !source.isLoaded;
        Scene fixture = default(Scene);
        var instances = new List<NavMeshDataInstance>();
        var objects = new List<GameObject>();
        var squad = new EnemySquadCoordinator(21);
        var results = new StringBuilder();
        int checks = 0;
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok)
            {
                throw new InvalidOperationException(path + ": " + label);
            }
            checks++;
        };
        try
        {
            if (opened)
            {
                source = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            }
            fixture = EditorSceneManager.NewPreviewScene();
            Vector3 offset = new Vector3(20000f, 0f, 20000f);
            WaterRefugeZone originalWater = Find<WaterRefugeZone>(source);
            ArenaBoundary originalArena = Find<ArenaBoundary>(source);
            check(originalWater != null && originalArena != null, "authored water and arena references");
            foreach (var root in source.GetRootGameObjects())
            {
                foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (component == null || component.GetType().Name != "NavMeshSurface") continue;
                    var dataProperty = new SerializedObject(component).FindProperty("m_NavMeshData");
                    var data = dataProperty != null ? dataProperty.objectReferenceValue as NavMeshData : null;
                    if (data == null) continue;
                    instances.Add(NavMesh.AddNavMeshData(data, component.transform.position + offset, component.transform.rotation));
                }
            }
            check(instances.Count > 0 && instances.TrueForAll(item => item.valid), "real map NavMesh registered in isolated coordinates");
            var water = Make("Actual map water fixture", fixture, objects).AddComponent<WaterRefugeZone>();
            var probe = Make("Actual map surface probe", fixture, objects).AddComponent<MeshCollider>();
            CopyTransform(originalWater.SurfaceProbe.transform, probe.transform, offset);
            probe.sharedMesh = originalWater.SurfaceProbe.sharedMesh;
            var oldVolume = (BoxCollider)typeof(WaterRefugeZone).GetField("refugeVolume", Private).GetValue(originalWater);
            var volume = Make("Actual map water volume", fixture, objects).AddComponent<BoxCollider>();
            CopyTransform(oldVolume.transform, volume.transform, offset);
            volume.center = oldVolume.center;
            volume.size = oldVolume.size;
            volume.isTrigger = true;
            Set(water, "surfaceProbe", probe);
            Set(water, "refugeVolume", volume);
            var arena = Make("Actual map arena fixture", fixture, objects).AddComponent<ArenaBoundary>();
            Bounds bounds = originalArena.PlayableBounds;
            bounds.center += offset;
            Set(arena, "playableBounds", bounds);
            Physics.SyncTransforms();
            var dry = new List<Vector3>();
            var wet = new List<Vector3>();
            var triangulation = NavMesh.CalculateTriangulation();
            foreach (Vector3 point in triangulation.vertices)
            {
                if (!arena.Contains(point, 3f)) continue;
                if (water.IsDryGround(point, 2f))
                {
                    dry.Add(point);
                }
                else if (water.IsWaterGround(point))
                {
                    wet.Add(point);
                }
            }
            // Triangle interiors include navigable water that has few boundary vertices.
            for (int i = 0; i + 2 < triangulation.indices.Length; i += 3)
            {
                Vector3 point = (triangulation.vertices[triangulation.indices[i]] + triangulation.vertices[triangulation.indices[i + 1]] + triangulation.vertices[triangulation.indices[i + 2]]) / 3f;
                if (!arena.Contains(point, 3f)) continue;
                if (water.IsDryGround(point, 2f))
                {
                    dry.Add(point);
                }
                else if (water.IsWaterGround(point))
                {
                    wet.Add(point);
                }
            }
            check(dry.Count > 0 && wet.Count > 0, "real map has both dry and wet navigation samples");
            var target = Make("Squad map target", fixture, objects);
            var refuge = target.AddComponent<PlayerWaterRefuge>();
            refuge.BindEnvironment(water, arena);
            target.GetComponent<Health>().ResetHealth();
            var members = new List<EnemyAI>();
            foreach (BeachEnemyKind kind in Enum.GetValues(typeof(BeachEnemyKind)))
            {
                members.Add(MakeEnemy(kind, false, fixture, objects, target.transform, refuge));
            }
            foreach (var member in members)
            {
                squad.Register(member);
            }
            Vector3 objective = dry[dry.Count / 2];
            squad.SetObjective(objective);
            var filter = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
            var route = new NavMeshPath();
            foreach (var member in members)
            {
                var kind = member.GetComponent<BeachEnemyArchetype>().Kind;
                bool found = false;
                int rejected = 0;
                // Different actual map regions exercise each runtime formation against the baked geometry.
                for (int i = 0; i < dry.Count && i < 96; i++)
                {
                    Vector3 origin = dry[(i * 37) % dry.Count];
                    foreach (var peer in members)
                    {
                        peer.transform.position = origin;
                    }
                    Vector3 observed = origin + Vector3.forward * 10f;
                    Set(member, "lastSeenPoint", observed);
                    Vector3 ordinary = member.PursuitDestination(kind == BeachEnemyKind.Charge ? 9.25f : 6f);
                    Vector3 goal = squad.Formation(member, observed, ordinary, false, Time.time);
                    bool navigable = EnemyTactics.TryNavigationPath(origin, goal, i, filter, member.HabitatSettings, water, arena, route);
                    if (!navigable)
                    {
                        rejected++;
                        continue;
                    }
                    check(route.status == NavMeshPathStatus.PathComplete && member.HabitatSettings.AllowsPath(route, water, arena), "complete dry role path " + kind);
                    foreach (Vector3 corner in route.corners)
                    {
                        check(!water.IsWaterGround(corner), "land role never crosses water " + kind);
                    }
                    found = true;
                    break;
                }
                check(found, "at least one reachable actual-map formation " + kind);
                results.Append(kind).Append('=').Append(squad.Duty(member, Time.time)).Append(" rejectedCandidates=").Append(rejected).Append("; ");
            }
            var missionUnit = members[0];
            var mission = missionUnit.gameObject.AddComponent<BeachOperationEnemy>();
            typeof(BeachOperationEnemy).GetField("<Role>k__BackingField", Private).SetValue(mission, BeachEncounterRole.Saboteur);
            squad.Unregister(missionUnit);
            squad.Register(missionUnit);
            check(squad.Duty(missionUnit, Time.time) == EnemySquadRules.Duty.Mission, "protected objective retains mission assignment");
            check(squad.Formation(missionUnit, target.transform.position, objective, true, Time.time) == objective, "mission goal overrides retreat and formation steering");
            Set(missionUnit, "lastSeenAt", float.NegativeInfinity);
            check(missionUnit.SearchDestination == objective, "unobserved mission member retains objective fallback");
            ValidateShore(fixture, objects, target, refuge, squad, water, arena, dry, wet, filter, check, results);
            return "PASS " + source.name + " actual-map squad checks=" + checks + "; " + results;
        }
        finally
        {
            squad.Clear();
            foreach (var go in objects)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
            foreach (var instance in instances)
            {
                if (instance.valid)
                {
                    instance.Remove();
                }
            }
            if (fixture.IsValid())
            {
                EditorSceneManager.ClosePreviewScene(fixture);
            }
            if (original.IsValid() && original.isLoaded)
            {
                SceneManager.SetActiveScene(original);
            }
            if (opened && source.IsValid() && source.isLoaded)
            {
                EditorSceneManager.CloseScene(source, true);
            }
        }
    }

    private static void ValidateShore(Scene fixture, List<GameObject> objects, GameObject target, PlayerWaterRefuge refuge,
        EnemySquadCoordinator squad, WaterRefugeZone water, ArenaBoundary arena, List<Vector3> dry, List<Vector3> wet,
        NavMeshQueryFilter filter, Action<bool, string> check, StringBuilder results)
    {
        var swimmer = MakeEnemy(BeachEnemyKind.Shooter, true, fixture, objects, target.transform, refuge);
        squad.Register(swimmer);
        var escape = new NavMeshPath();
        var approach = new NavMeshPath();
        bool found = false;
        int shoreFixtures = 0;
        int nearPairs = 0;
        int escapePaths = 0;
        int waterOrigins = 0;
        int approachPaths = 0;
        int unsafePaths = 0;
        var disconnected = new StringBuilder();
        for (int w = 0; w < wet.Count && shoreFixtures < 3; w++)
        {
            Vector3 center = wet[(w * 29) % wet.Count];
            var nearbyDry = dry.Where(point => (point - center).sqrMagnitude <= 24f * 24f)
                .OrderBy(point => (point - center).sqrMagnitude).Take(32).ToArray();
            for (int d = 0; d < nearbyDry.Length; d++)
            {
                Vector3 exit = nearbyDry[d];
                float distance = Vector3.Distance(center, exit);
                if (distance < 5f || distance > 24f) continue;
                nearPairs++;
                if (!NavMesh.CalculatePath(center, exit, filter, escape) || escape.status != NavMeshPathStatus.PathComplete)
                {
                    if (nearPairs <= 3) disconnected.Append(center).Append(" -> ").Append(exit).Append(':').Append(escape.status).Append(';');
                    continue;
                }
                escapePaths++;
                Vector3 entrySide = center - exit;
                entrySide.y = 0f;
                Vector3 origin;
                if (!swimmer.HabitatSettings.TryProject(center + entrySide.normalized * 8f, water, arena, filter.areaMask, out origin, 10f)) continue;
                waterOrigins++;
                swimmer.transform.position = origin;
                target.transform.position = center;
                Set(swimmer, "lastSeenPoint", center);
                typeof(PlayerWaterRefuge).GetField("<IsHidden>k__BackingField", Private).SetValue(refuge, false);
                EnemySquadPressure.WaterGoal(swimmer, center, 0, 8f, Time.time);
                typeof(PlayerWaterRefuge).GetField("<IsHidden>k__BackingField", Private).SetValue(refuge, true);
                EnemySquadPressure.Release(swimmer);
                bool safe = true;
                int reachable = 0;
                for (int slot = -1; slot <= 1; slot++)
                {
                    Vector3 goal = EnemySquadRules.WaterApproach(center, entrySide, slot, 8f);
                    if (!EnemyTactics.TryNavigationPath(origin, goal, slot + 1, filter, swimmer.HabitatSettings, water, arena, approach)) continue;
                    reachable++;
                    approachPaths++;
                    safe &= approach.status == NavMeshPathStatus.PathComplete && swimmer.HabitatSettings.AllowsPath(approach, water, arena);
                    Vector3 end = approach.corners[approach.corners.Length - 1];
                    safe &= Vector3.Dot((end - center).normalized, (exit - center).normalized) < 0.5f;
                    Vector3[] exitCorners = escape.corners;
                    for (int i = 1; i < exitCorners.Length; i++)
                    {
                        if (BeachEnemyArchetype.SegmentDistance(end, exitCorners[i - 1], exitCorners[i]) < 2.5f)
                        {
                            safe = false;
                        }
                    }
                }
                if (reachable == 0 || !safe)
                {
                    if (!safe) unsafePaths++;
                    continue;
                }
                check(water.IsDryGround(exit), "shore exit is actual dry geometry");
                check(escape.status == NavMeshPathStatus.PathComplete, "swim-to-dry escape remains a complete real-map route");
                check(safe, "reachable water approach leaves dry escape corridor open");
                Vector3 runtimeGoal = squad.Formation(swimmer, center, center, false, Time.time);
                bool runtimeReachable = EnemyTactics.TryNavigationPath(origin, runtimeGoal, 0, filter, swimmer.HabitatSettings, water, arena, approach);
                check(!runtimeReachable || swimmer.HabitatSettings.AllowsPath(approach, water, arena), "runtime water formation accepts only habitat-safe routes");
                if (runtimeReachable)
                {
                    Vector3 end = approach.corners[approach.corners.Length - 1];
                    check(Vector3.Dot((end - center).normalized, (exit - center).normalized) < 0.5f, "runtime water formation leaves dry exit side open");
                }
                shoreFixtures++;
                found = true;
                break;
            }
        }
        if (!found)
        {
            // Seabed connectivity cannot prove the CharacterController's surface/jump exit.
            // Exercise the conservative runtime fallback instead of declaring this a safe shore.
            Vector3 center = wet[0];
            swimmer.transform.position = center;
            target.transform.position = center;
            Set(swimmer, "lastSeenPoint", center);
            Set(refuge, "<IsHidden>k__BackingField", false);
            EnemySquadPressure.WaterGoal(swimmer, center, 0, 8f, Time.time);
            Set(refuge, "<IsHidden>k__BackingField", true);
            float now = Time.time + 10f;
            Vector3 goal = squad.Formation(swimmer, center, center + Vector3.forward * 8f, false, now);
            check(goal == swimmer.transform.position, "unproven shore holds instead of herding");
            check(!squad.TrySpecial(swimmer, now + 2f, 2f), "unproven shore declines new heavy pressure");
            check(squad.TryFire(swimmer, now + 3f), "unproven shore retains sparse ordinary water attacks");
            check(!squad.TryFire(swimmer, now + 3.1f), "fallback ordinary water attack gap remains bounded");
            results.Append(" NO_PROVEN_NATIVE_SHORE; nearbyPairs=").Append(nearPairs)
                .Append("; fullEscapePaths=").Append(escapePaths).Append("; fallback=hold/no-new-heavy/sparse-fire;");
        }
        results.Append(" shoreFixtures=").Append(shoreFixtures).Append(';');
    }

    private static EnemyAI MakeEnemy(BeachEnemyKind kind, bool wet, Scene fixture, List<GameObject> objects, Transform target, PlayerWaterRefuge refuge)
    {
        var go = Make("Actual map squad " + kind, fixture, objects);
        var habitat = go.AddComponent<EnemyHabitat>();
        Set(habitat, "region", wet ? EnemyHabitat.Region.Water : EnemyHabitat.Region.Land);
        var archetype = go.AddComponent<BeachEnemyArchetype>();
        archetype.ConfigureRuntimeKind(kind);
        var ai = go.AddComponent<EnemyAI>();
        go.GetComponent<NavMeshAgent>().enabled = false;
        typeof(EnemyAI).GetMethod("Awake", Private).Invoke(ai, null);
        go.GetComponent<Health>().ResetHealth();
        ai.ConfigureChapterPressure(21);
        ai.ConfigureTarget(target, refuge);
        return ai;
    }

    private static GameObject Make(string name, Scene scene, List<GameObject> objects)
    {
        var go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        objects.Add(go);
        return go;
    }

    private static T Find<T>(Scene scene) where T : Component
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            var component = root.GetComponentInChildren<T>(true);
            if (component != null) return component;
        }
        return null;
    }

    private static void CopyTransform(Transform source, Transform destination, Vector3 offset)
    {
        destination.position = source.position + offset;
        destination.rotation = source.rotation;
        destination.localScale = source.lossyScale;
    }

    private static void Set(object target, string name, object value)
    {
        target.GetType().GetField(name, Private).SetValue(target, value);
    }
}
