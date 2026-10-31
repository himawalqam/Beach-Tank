using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class BeachThreatValidation
{
    public static string Run()
    {
        int checks = 0;
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            checks++;
        };
        foreach (int chapter in new[] { 1, 4, 5, 7, 11, 16, 25 })
        {
            for (int wave = 1; wave <= 3; wave++)
            {
                var plan = BeachThreatPlan.Create(chapter, wave);
                check(
                    plan.Length <= 8 && plan.Sum(k => BeachThreatPlan.Cost(k)) <= BeachThreatPlan.Budget(chapter, wave),
                    "Bounded threat plan"
                );
                check(plan.All(k => BeachThreatPlan.Unlock(k) <= chapter), "Mechanism introduced in correct act");
            }
        }

        check(BeachThreatPlan.Create(25, 3).Distinct().Count() >= 5, "Final act combines learned threats");
        check(
            BeachEnemyArchetype.ShieldFactor(Vector3.forward, Vector3.forward) == 0.2f && BeachEnemyArchetype.ShieldFactor(Vector3.forward, Vector3.back) == 1f && BeachEnemyArchetype.ShieldFactor(Vector3.forward, Vector3.right) == 1f,
            "Shield rewards flank and rear"
        );
        check(
            BeachEnemyArchetype.SegmentDistance(new Vector3(1, 0, 2), Vector3.zero, new Vector3(0, 0, 4)) == 1,
            "Charge sweep detects crossed path"
        );
        foreach (BeachEnemyKind kind in Enum.GetValues(typeof(BeachEnemyKind)))
        {
            // Specialists compose new behavior on existing authored rigs at runtime.
            var modelKind = kind == BeachEnemyKind.ConduitWarden ? BeachEnemyKind.Healer : kind == BeachEnemyKind.SiegeBomber ? BeachEnemyKind.Artillery : kind == BeachEnemyKind.BurrowHunter ? BeachEnemyKind.Leaper : kind;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/" + modelKind + ".prefab");
            check(
                prefab != null && prefab.GetComponent<BeachEnemyArchetype>().Kind == modelKind && prefab.GetComponent<EnemyAI>() != null && prefab.GetComponentInChildren<SkinnedMeshRenderer>() != null,
                "Playable authored rig or specialist template " + kind
            );
        }

        return checks + " threat/rig checks passed. Runtime balance remains unverified.";
    }

    public static string Agility()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        int checks = 0;
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            checks++;
        };
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var fixtures = new List<GameObject>();
        NavMeshData data = null;
        NavMeshDataInstance mesh = default(NavMeshDataInstance);
        try
        {
            SceneManager.SetActiveScene(scene);
            Vector3 center = new Vector3(10000f, 0f, 10000f);
            var sources = new List<NavMeshBuildSource> {
                new NavMeshBuildSource {
                    shape = NavMeshBuildSourceShape.Box,
                    transform = Matrix4x4.TRS(center + Vector3.down * 0.3f, Quaternion.identity, Vector3.one),
                    size = new Vector3(60f, 0.6f, 40f)
                },
                new NavMeshBuildSource {
                    shape = NavMeshBuildSourceShape.Box,
                    transform = Matrix4x4.TRS(center + new Vector3(0f, 2f, 8f), Quaternion.identity, Vector3.one),
                    size = new Vector3(16f, 4f, 1f)
                },
                new NavMeshBuildSource {
                    shape = NavMeshBuildSourceShape.Box,
                    transform = Matrix4x4.TRS(center + new Vector3(-14f, 8f, 0f), Quaternion.identity, Vector3.one),
                    size = new Vector3(8f, 0.6f, 8f)
                }
            };
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.65f;
            settings.agentClimb = 0.4f;
            data = NavMeshBuilder.BuildNavMeshData(
                settings,
                sources,
                new Bounds(center + Vector3.up * 4f, new Vector3(70f, 24f, 50f)),
                Vector3.zero,
                Quaternion.identity
            );
            mesh = NavMesh.AddNavMeshData(data);
            check(mesh.valid, "isolated navigation builds without Play Mode");
            NavMeshHit fixtureFloor;
            check(
                NavMesh.SamplePosition(center, out fixtureFloor, 2f, NavMesh.AllAreas),
                "isolated navigation contains the requested ground start"
            );
            var team = new EnemySquadCoordinator(21);
            var enemies = new List<EnemyAI>();
            foreach (var kind in new[] { BeachEnemyKind.Charge, BeachEnemyKind.Shooter, BeachEnemyKind.Healer, BeachEnemyKind.Shield })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/" + kind + ".prefab");
                var go = UnityEngine.Object.Instantiate(prefab);
                fixtures.Add(go);
                foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>())
                {
                    behaviour.enabled = false;
                }

                var agent = go.GetComponent<NavMeshAgent>();
                agent.enabled = false;
                go.transform.position = fixtureFloor.position;
                var ai = go.GetComponent<EnemyAI>();
                Call(ai, "Awake");
                Call(ai, "OnEnable");
                var status = go.GetComponent<BeachEnemyStatus>();
                if (status != null)
                {
                    Call(status, "Awake");
                }

                go.GetComponent<Health>().ResetHealth();
                Call(go.GetComponent<BeachEnemyArchetype>(), "Awake");
                ai.ConfigureChapterPressure(21);
                team.Register(ai);
                enemies.Add(ai);
            }

            var crab = enemies[0];
            var mover = crab.GetComponent<NavMeshAgent>();
            var archetype = crab.GetComponent<BeachEnemyArchetype>();
            float authored = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/Charge.prefab").GetComponent<NavMeshAgent>().speed;
            check(enemies[1].GetComponent<NavMeshAgent>().speed > 3f, "legacy zero-speed shooter prefab receives a mobile runtime profile");
            crab.ConfigureChapterPressure(1);
            crab.BindSquad(team, EnemyTactics.Role.Skirmisher, 1);
            float early = mover.speed;
            crab.BindSquad(team, EnemyTactics.Role.Flanker, -1);
            check(mover.speed > early, "binding flank role immediately raises movement speed");
            check(mover.speed <= authored * 1.21f, "first chapter retains modest movement pressure");
            crab.ConfigureChapterPressure(25);
            check(mover.speed > early && mover.acceleration >= 24f, "late chapters retain movement gradient and brisk acceleration");
            check(
                EnemyTactics.DecisionInterval(0.3f, 1) < 0.3f && EnemyTactics.DecisionInterval(0.3f, 25) < EnemyTactics.DecisionInterval(0.3f, 1),
                "decision cadence improves with chapter gradient"
            );
            var target = new GameObject("isolated sight target");
            fixtures.Add(target);
            target.transform.position = center + Vector3.forward * 5f;
            var targetHP = target.AddComponent<Health>();
            targetHP.SetEncounterMaxHealth(100f);
            crab.ConfigureTarget(target.transform, null);
            var earlyTeam = new EnemySquadCoordinator(1);
            earlyTeam.Register(enemies[1]);
            earlyTeam.ReportSight(enemies[1], target.transform, target.transform.position, 10f);
            Vector3 known;
            check(
                earlyTeam.TryKnown(target.transform, 12f, out known) && known == target.transform.position && !earlyTeam.TryKnown(target.transform, 14f, out known),
                "first-chapter allies share bounded sight memory"
            );
            earlyTeam.ReportSight(enemies[1], target.transform, target.transform.position + Vector3.right, 10.1f);
            Vector3 prediction = earlyTeam.Predict(target.transform, 10.1f, 0.2f);
            check(
                prediction.x > target.transform.position.x + 1f && prediction.x <= target.transform.position.x + 2.8f,
                "prediction uses bounded observed motion"
            );
            target.transform.position += Vector3.right * 20f;
            check(
                earlyTeam.TryKnown(target.transform, 12f, out known) && known.x < target.transform.position.x - 10f,
                "memory does not follow a hidden target transform"
            );
            target.transform.position = center + Vector3.forward * 5f;
            check(!earlyTeam.TryKnown(crab.transform, 12f, out known), "memory cannot switch to an unseen target");
            check(
                earlyTeam.TryFire(enemies[1], 20f) && !earlyTeam.TryFire(enemies[1], 20.1f) && earlyTeam.TryFire(enemies[1], 20.21f),
                "ordinary fire is staggered without suppressing later turns"
            );
            earlyTeam.SetObjective(center);
            earlyTeam.Clear();
            check(
                !earlyTeam.TryKnown(target.transform, 20f, out known) && !earlyTeam.TryObjective(out known),
                "cleared encounters discard target and objective state"
            );
            var filter = new NavMeshQueryFilter {
                agentTypeID = mover.agentTypeID,
                areaMask = mover.areaMask
            };
            var path = new NavMeshPath();
            var habitat = crab.GetComponent<EnemyHabitat>();
            Vector3 end;
            bool clipped = EnemyTactics.TryChargeDestination(
                fixtureFloor.position,
                Vector3.forward,
                archetype.ChargeDistance,
                filter,
                habitat,
                null,
                null,
                path,
                out end
            );
            check(
                clipped && end.z < center.z + 8f && end.z > center.z + 3f,
                "charge clips safely before a navigation wall; result=" + clipped + ", end=" + end + "; " + TraceCharge(crab, fixtureFloor.position, Vector3.forward, archetype.ChargeDistance)
            );
            check(
                EnemyTactics.TryChargeDestination(
                    fixtureFloor.position,
                    Vector3.right,
                    archetype.ChargeDistance,
                    filter,
                    habitat,
                    null,
                    null,
                    path,
                    out end
                ) && Mathf.Abs(end.x - center.x - 13f) < 0.3f,
                "charge query allows the full 13-metre unobstructed lane"
            );
            check(
                EnemyTactics.TryNavigationPath(fixtureFloor.position, center + Vector3.right * 5f, 0, filter, habitat, null, null, path) && path.status == NavMeshPathStatus.PathComplete,
                "valid pursuit query provides a complete path"
            );
            check(
                !EnemyTactics.TryNavigationPath(
                    fixtureFloor.position,
                    center + new Vector3(-14f, 8.3f, 0f),
                    0,
                    filter,
                    habitat,
                    null,
                    null,
                    path
                ),
                "unreachable upper floor is rejected without changing navigation layer"
            );
            check(
                EnemyTactics.TryNavigationPath(fixtureFloor.position, center + Vector3.right * 5f, 0, filter, habitat, null, null, path) && path.status == NavMeshPathStatus.PathComplete,
                "valid pursuit query recovers after path rejection"
            );
            check(
                !EnemyTactics.TryNavigationPath(center + Vector3.up * 100f, center + Vector3.right * 5f, 0, filter, habitat, null, null, path),
                "off-mesh start cannot create a pursuit path"
            );
            check(!crab.ArchetypeMove(center + Vector3.right * 5f), "disabled native agent rejects movement safely");
            team.Register(enemies[1]);
            var statusCrab = crab.GetComponent<BeachEnemyStatus>();
            statusCrab.Freeze(20f, false);
            float slowed = mover.speed;
            float acceleration = mover.acceleration;
            bool braking = mover.autoBraking;
            float stopping = mover.stoppingDistance;
            Set(crab, "lastSeenPoint", target.transform.position);
            team.ReportSight(crab, target.transform, target.transform.position, Time.time);
            float clock = Time.time + 3f;
            check(
                archetype.ChargeWindup == 0.42f && archetype.ChargeSpeed == 20f && archetype.ChargeDistance == 13f,
                "crab exposes faster speed, longer reach and shorter warning"
            );
            check(
                EnemyTactics.TryChargeDestination(
                    fixtureFloor.position,
                    Vector3.forward,
                    archetype.ChargeDistance,
                    filter,
                    habitat,
                    null,
                    null,
                    path,
                    out end
                ),
                "warning lane uses the same valid charge query as runtime"
            );
            Set(archetype, "locked", end);
            Set(archetype, "chargeOrigin", fixtureFloor.position);
            Set(archetype, "winding", true);
            check(team.TrySpecial(crab, clock, 1.5f), "charge warning reserves its squad special slot");
            target.transform.position += Vector3.right * 20f;
            Vector3 yielded = team.Formation(enemies[1], target.transform.position, center + Vector3.forward * 3f, false, clock + 0.2f);
            check(Mathf.Abs(yielded.x - center.x) >= 2.4f, "allies yield the warned corridor even when the target moves");
            Call(archetype, "ApplyChargeMovement");
            check(
                Mathf.Approximately(mover.speed, 10f) && mover.acceleration == 200f && !mover.autoBraking,
                "charge profile applies rapid acceleration and preserves the active slow"
            );
            archetype.Cancel();
            check(
                Mathf.Approximately(mover.speed, slowed) && Mathf.Approximately(mover.acceleration, acceleration) && mover.autoBraking == braking && Mathf.Approximately(mover.stoppingDistance, stopping),
                "charge interruption restores movement, acceleration and braking"
            );
            check(team.TrySpecial(enemies[2], clock + 0.5f, 1f), "cancelled charge releases the squad special slot");
            team.ReleaseSpecial(enemies[2]);
            Call(archetype, "ApplyChargeMovement");
            Set(archetype, "chargingUntil", clock + 0.5f);
            Set(crab, "visible", false);
            archetype.Tick(clock + 1f, 0.1f, false);
            check(
                Mathf.Approximately(mover.speed, slowed) && Mathf.Approximately(mover.acceleration, acceleration) && mover.autoBraking == braking,
                "natural charge completion restores movement after losing sight"
            );
            team.Register(enemies[1]);
            enemies[2].transform.position = center + Vector3.right * 4f;
            enemies[3].transform.position = center + Vector3.right * 2f;
            Vector3 guard = team.Formation(enemies[3], center + Vector3.forward * 10f, center, false, 30f);
            check(
                (guard - enemies[2].transform.position).magnitude > 2.9f && Vector3.Dot(
                    guard - enemies[2].transform.position,
                    center + Vector3.forward * 10f - enemies[2].transform.position
                ) > 0f,
                "shield guards the healer from the observed threat"
            );
            enemies[1].transform.position = center + Vector3.right * 5f;
            enemies[1].GetComponent<Health>().TakeDamage(10f);
            float wounded = enemies[1].GetComponent<Health>().CurrentHealth;
            Physics.SyncTransforms();
            Call(enemies[2].GetComponent<BeachEnemyArchetype>(), "Heal", 40f);
            check(enemies[1].GetComponent<Health>().CurrentHealth > wounded, "healer restores a wounded squad member in range");
            team.Unregister(crab);
            check(!team.TrySpecial(crab, 50f, 1f) && !team.TryFire(crab, 50f), "removed members cannot reserve attack slots");
            check(!EditorApplication.isPlayingOrWillChangePlaymode, "agility validation remains in Edit Mode");
            return checks + " Edit Mode enemy rules / real NavMesh query / charge restoration checks passed. Native agent Warp/SetPath, movement and live balance were not tested; no Play Mode.";
        }
        finally
        {
            foreach (var go in fixtures)
            {
                if (go != null)
                {
                    var ai = go.GetComponent<EnemyAI>();
                    if (ai != null)
                    {
                        Call(ai, "OnDisable");
                    }

                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            if (mesh.valid)
            {
                mesh.Remove();
            }

            if (data != null)
            {
                UnityEngine.Object.DestroyImmediate(data);
            }

            EditorSceneManager.CloseScene(scene, true);
            SceneManager.SetActiveScene(original);
        }
    }

    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static string TraceCharge(EnemyAI ai, Vector3 origin, Vector3 direction, float distance)
    {
        var agent = ai.GetComponent<NavMeshAgent>();
        NavMeshHit start;
        NavMeshHit edge;
        NavMeshHit end;
        if (!NavMesh.SamplePosition(origin, out start, 4f, agent.areaMask)) return "cannot sample navigation start " + origin;
        Vector3 desired = start.position + direction.normalized * distance;
        bool blocked = NavMesh.Raycast(start.position, desired, out edge, agent.areaMask);
        if (blocked)
        {
            desired = edge.position - direction.normalized * 0.7f;
        }

        if (!NavMesh.SamplePosition(desired, out end, 1.5f, agent.areaMask))
        {
            return "start=" + start.position + ", blocked=" + blocked + ", edge=" + edge.position + ", cannot sample " + desired;
        }

        var path = new NavMeshPath();
        bool found = NavMesh.CalculatePath(
            start.position,
            end.position,
            new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask },
            path
        );
        var habitat = ai.GetComponent<EnemyHabitat>();
        Vector3 step = end.position - start.position;
        step.y = 0f;
        bool allows = habitat == null || habitat.AllowsPath(path, Get(ai, "waterZone") as WaterRefugeZone, Get(ai, "arena") as ArenaBoundary);
        return "start=" + start.position + ", blocked=" + blocked + ", edge=" + edge.position + ", candidate=" + end.position + ", step=" + step.magnitude + ", dot=" + Vector3.Dot(step.normalized, direction) + ", path=" + found + "/" + path.status + ", habitat=" + allows;
    }

    private static void Call(object owner, string method, params object[] args) => owner.GetType().GetMethod(method, Hidden).Invoke(owner, args);

    private static object Get(object owner, string field) => owner.GetType().GetField(field, Hidden).GetValue(owner);

    private static void Set(object owner, string field, object value) => owner.GetType().GetField(field, Hidden).SetValue(owner, value);
}
