using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Opening pressure, fair charge geometry and shield posture in disposable Edit Mode fixtures.
/// </summary>
public static class BeachOpeningThreatValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static object Call(object owner, string method, params object[] args) => owner.GetType().GetMethod(method, Hidden).Invoke(owner, args);

    private static void Set(object owner, string field, object value) => owner.GetType().GetField(field, Hidden).SetValue(owner, value);

    private static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Hidden).GetValue(owner);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer)
        {
            throw new InvalidOperationException("Idle Edit Mode required");
        }

        int checks = 0;
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            checks++;
        };
        var original = SceneManager.GetActiveScene();
        var random = UnityEngine.Random.state;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var fixtures = new List<GameObject>();
        NavMeshData data = null;
        NavMeshDataInstance mesh = default(NavMeshDataInstance);
        float worstClearance = float.PositiveInfinity;
        try
        {
            SceneManager.SetActiveScene(scene);
            var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
            var entries = catalog.characters.Where(entry => entry.Available).ToArray();
            check(
                entries.Length == 9 && entries.Any(entry => entry.isDefault),
                "all nine current characters including the free default enter the no-Dash check"
            );
            var crab = Actor("Charge", fixtures);
            var ai = crab.GetComponent<EnemyAI>();
            var attack = crab.GetComponent<BeachEnemyArchetype>();
            check(
                attack.ChargeSpeed == 20f && attack.ChargeDistance == 13f && attack.ChargeWindup == 0.42f,
                "existing agile charge speed, reach and windup retained"
            );
            check(
                BeachEnemyArchetype.ChargeRecoveryDuration >= 0.65f && BeachEnemyArchetype.ChargeRecoveryDuration <= 0.8f,
                "short recovery window allows a visible ordinary-gun counterattack"
            );
            float window = attack.ChargeWindup + (BeachEnemyArchetype.MinimumChargeStartDistance - BeachEnemyArchetype.ChargeHalfWidth) / attack.ChargeSpeed;
            foreach (var entry in entries)
            {
                var serialized = new SerializedObject(entry.playerPrefab.GetComponent<PlayerController>());
                float speed = serialized.FindProperty("runSpeed").floatValue * Mathf.Clamp(entry.movementMultiplier, 0.75f, 1.3f);
                float acceleration = serialized.FindProperty("acceleration").floatValue;
                check(speed >= 5.39f && acceleration >= 16f, entry.id + " authoring satisfies the slowest current basic-movement contract");
                float distance = SideRun(speed, acceleration, window - 0.2f - 2f / 30f);
                worstClearance = Mathf.Min(worstClearance, distance - BeachEnemyArchetype.ChargeHalfWidth);
                check(
                    distance > BeachEnemyArchetype.ChargeHalfWidth + 0.2f,
                    entry.id + " clears the damage band from rest after .2s response and two 30 FPS frames, no Dash; clearance=" + (distance - BeachEnemyArchetype.ChargeHalfWidth)
                );
                check(
                    SideRun(
                        speed,
                        acceleration,
                        attack.ChargeWindup + (3f - BeachEnemyArchetype.ChargeHalfWidth) / attack.ChargeSpeed - 0.2f - 2f / 30f
                    ) < BeachEnemyArchetype.ChargeHalfWidth,
                    entry.id + " negative control rejects the old near-contact start"
                );
            }

            Vector3 center = new Vector3(12000f, 0f, 12000f);
            var sources = new List<NavMeshBuildSource> {
                new NavMeshBuildSource {
                    shape = NavMeshBuildSourceShape.Box,
                    transform = Matrix4x4.TRS(center + Vector3.down * 0.3f, Quaternion.identity, Vector3.one),
                    size = new Vector3(60f, 0.6f, 60f)
                },
                Wall(center + new Vector3(1f, 2f, 0f)),
                Wall(center + new Vector3(1f, 2f, 10f)),
                Wall(center + new Vector3(-1f, 2f, 10f))
            };
            var settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = 0.65f;
            settings.agentClimb = 0.4f;
            data = NavMeshBuilder.BuildNavMeshData(
                settings,
                sources,
                new Bounds(center + Vector3.up * 3f, new Vector3(65f, 15f, 65f)),
                Vector3.zero,
                Quaternion.identity
            );
            mesh = NavMesh.AddNavMeshData(data);
            check(mesh.valid, "isolated charge geometry builds without native movement or Play Mode");
            var target = new GameObject("Isolated fair-charge target");
            fixtures.Add(target);
            var hp = target.AddComponent<Health>();
            hp.SetEncounterMaxHealth(100f);
            ai.ConfigureTarget(target.transform, null);
            target.transform.position = center;
            check(
                ai.HasChargeEscape(Vector3.forward, BeachEnemyArchetype.ChargeHalfWidth + 0.3f),
                "one blocked side still leaves a basic-run escape on the other side"
            );
            target.transform.position = center + Vector3.forward * 10f;
            check(
                !ai.HasChargeEscape(Vector3.forward, BeachEnemyArchetype.ChargeHalfWidth + 0.3f),
                "both blocked sides reject an unavoidable charge in a narrow corridor"
            );
            target.transform.position = center + new Vector3(-10f, 0f, -10f);
            crab.transform.position = target.transform.position + Vector3.forward * 2f;
            Set(ai, "lastSeenPoint", target.transform.position);
            Set(ai, "lastSeenAt", Time.time);
            Set(ai, "visible", true);
            Vector3 offset = target.transform.position - crab.transform.position;
            check(
                !(bool)Call(attack, "HasFairChargeApproach", offset, offset),
                "ordinary crab rejects a close start even when the player is visible"
            );
            Vector3 position;
            check(
                ai.TryChargeRepositionDestination(
                    BeachEnemyArchetype.ChargeRepositionRange,
                    BeachEnemyArchetype.MinimumChargeStartDistance,
                    out position
                ),
                "close crab finds a reachable ranged attack position instead of chasing at 2.5 metres forever"
            );
            Vector3 spacing = position - target.transform.position;
            spacing.y = 0f;
            check(
                spacing.magnitude >= BeachEnemyArchetype.MinimumChargeStartDistance && spacing.magnitude < attack.ChargeDistance,
                "reposition destination restores a legal charge range"
            );
            crab.transform.position = position;
            offset = target.transform.position - position;
            offset.y = 0f;
            check((bool)Call(attack, "HasFairChargeApproach", offset, offset), "repositioned crab regains a legal warned attack approach");
            Set(attack, "chargeOrigin", position);
            Set(attack, "chargeDirection", offset.normalized);
            Set(attack, "locked", position + offset.normalized * attack.ChargeDistance);
            Set(attack, "winding", true);
            Call(attack, "ShowChargeWarning");
            var warning = Get<LineRenderer>(attack, "warning");
            Vector3 side = Vector3.Cross(Vector3.up, offset.normalized);
            check(
                warning.enabled && warning.useWorldSpace && warning.positionCount == 19 && warning.sharedMaterial != null,
                "one reused thin outline shows both edges and rounded ends without a filled quad"
            );
            check(
                Mathf.Abs(Vector3.Dot(warning.GetPosition(0) - position, side) - BeachEnemyArchetype.ChargeHalfWidth) < 0.001f && Mathf.Abs(Vector3.Dot(warning.GetPosition(8) - position, side) + BeachEnemyArchetype.ChargeHalfWidth) < 0.001f,
                "warning edges are three metres apart, matching the swept damage radius"
            );
            Vector3 boundary = warning.GetPosition(0);
            int lines = crab.GetComponentsInChildren<LineRenderer>(true).Length;
            crab.transform.position += Vector3.right * 2f;
            check(warning.GetPosition(0) == boundary, "locked world-space warning does not follow a moving owner");
            attack.Cancel();
            check(!warning.enabled && !attack.OwnsMovement, "cancel hides the outline and clears attack/recovery ownership");
            Call(attack, "ShowChargeWarning");
            check(
                Get<LineRenderer>(attack, "warning") == warning && crab.GetComponentsInChildren<LineRenderer>(true).Length == lines,
                "repeated warning reuses the same bounded renderer"
            );
            var agent = crab.GetComponent<NavMeshAgent>();
            float baseSpeed = agent.speed;
            float baseAcceleration = agent.acceleration;
            float stopping = agent.stoppingDistance;
            bool braking = agent.autoBraking;
            var avoidance = agent.obstacleAvoidanceType;
            Call(attack, "ApplyChargeMovement");
            Set(attack, "chargingUntil", Time.time - 0.1f);
            Set(attack, "winding", false);
            Set(ai, "visible", false);
            target.transform.position += Vector3.back * 20f;
            attack.Tick(Time.time, 1f / 30f, false);
            check(
                attack.OwnsMovement && Get<float>(attack, "recoveringUntil") >= Time.time + BeachEnemyArchetype.ChargeRecoveryDuration - 0.01f,
                "natural charge completion owns a .7-second counterattack window even after sight loss"
            );
            check(
                !attack.TryChargeLane(out offset, out position) && !warning.enabled,
                "recovery releases the dangerous lane and its warning"
            );
            check(
                Mathf.Approximately(agent.speed, baseSpeed) && agent.acceleration == baseAcceleration && agent.stoppingDistance == stopping && agent.autoBraking == braking && agent.obstacleAvoidanceType == avoidance,
                "natural completion restores all navigation profile settings including avoidance"
            );
            attack.Tick(Time.time + BeachEnemyArchetype.ChargeRecoveryDuration + 0.01f, 1f / 30f, false);
            check(!attack.OwnsMovement, "completed recovery resumes normal decisions rather than permanently immobilising the crab");
            Call(attack, "OnDisable");
            Call(attack, "OnEnable");
            check(
                !warning.enabled && !attack.OwnsMovement && crab.GetComponentsInChildren<LineRenderer>(true).Length == lines,
                "disable/pooled enable clears transient state without duplicating warning objects"
            );
            var leaper = Actor("Leaper", fixtures);
            var leap = leaper.GetComponent<BeachEnemyArchetype>();
            check(
                (bool)Call(leap, "HasFairChargeApproach", Vector3.forward * 2f, Vector3.forward * 2f) && leap.ChargeWindup == 0.65f,
                "leaper keeps its separately authored behaviour"
            );
            ai.ConfigureBossCombat(1, false);
            check(
                (bool)Call(attack, "HasFairChargeApproach", Vector3.forward * 2f, Vector3.forward * 2f),
                "configured boss does not inherit the ordinary-crab minimum range rule"
            );
            var shooter = Actor("Shooter", fixtures).GetComponent<EnemyAI>();
            float shotWindup = shooter.EffectiveWindup;
            float damage = Get<float>(shooter, "shotDamage");
            for (int chapter = 1; chapter <= 3; chapter++)
            {
                shooter.ConfigureStagePressure(chapter, 1);
                float first = shooter.EffectiveFireInterval;
                shooter.ConfigureStagePressure(chapter, 2);
                float second = shooter.EffectiveFireInterval;
                shooter.ConfigureStagePressure(chapter, 3);
                float third = shooter.EffectiveFireInterval;
                check(
                    Mathf.Approximately(second / first, 1.45f / 1.6f) && Mathf.Approximately(third / first, 1.3f / 1.6f),
                    "chapter " + chapter + " stages increase cadence through 1.6/1.45/1.3 without extra enemies"
                );
                check(
                    shooter.EffectiveWindup == shotWindup && Get<float>(shooter, "shotDamage") == damage && shooter.EffectiveBurstCount == 1,
                    "chapter " + chapter + " leaves damage, windup and single-shot teaching unchanged"
                );
            }

            shooter.ConfigureStagePressure(10, 1);
            float later = shooter.EffectiveFireInterval;
            shooter.ConfigureStagePressure(10, 3);
            check(shooter.EffectiveFireInterval == later, "later chapter pressure remains on its existing gradient");
            shooter.ConfigureBossCombat(1, false);
            float bossInterval = shooter.EffectiveFireInterval;
            shooter.ConfigureStagePressure(1, 3);
            check(shooter.EffectiveFireInterval == bossInterval, "boss cadence remains independently authored");
            var guard = Actor("Shield", fixtures);
            var shieldAI = guard.GetComponent<EnemyAI>();
            var shield = guard.GetComponent<BeachEnemyArchetype>();
            guard.transform.position = center + Vector3.right * 10f;
            shieldAI.ConfigureTarget(target.transform, null);
            Vector3 lockedAim = guard.transform.position + Vector3.forward * 10f;
            Call(shieldAI, "LockShieldFacing", lockedAim);
            Quaternion lockedFacing = guard.transform.rotation;
            Call(shieldAI, "Face", Vector3.right);
            check(
                Quaternion.Angle(guard.transform.rotation, lockedFacing) < 0.01f && Get<float>(shieldAI, "shieldFacingUntil") >= Time.time + 0.6f,
                "shield windup locks its facing for at least .6 seconds instead of instantly covering a flank"
            );
            check(
                shield.DirectDamageFactor(guard.transform.position + Vector3.forward * 5f) == 0.2f && shield.DirectDamageFactor(guard.transform.position + Vector3.right * 5f) == 1f,
                "ordinary side gunfire reaches full damage during the fixed shield window"
            );
            var arc = Get<LineRenderer>(shield, "shield");
            Vector3 front = arc.GetPosition(8) - guard.transform.position;
            front.y = 0f;
            check(Vector3.Dot(front.normalized, guard.transform.forward) > 0.999f, "shield arc and damage facing match the attack pose");
            var schedule = Get<EnemyShotSchedule>(shieldAI, "attackSchedule");
            schedule.Reset(Time.time);
            schedule.TryBegin(Time.time, shieldAI.EffectiveFireInterval, shieldAI.EffectiveWindup, lockedAim);
            target.transform.position = guard.transform.position + Vector3.right * 10f;
            Vector3 release;
            check(
                schedule.TryRelease(Time.time + shieldAI.EffectiveWindup + 0.01f, out release) && release == lockedAim,
                "shield shot keeps its warned aim when the player reaches its side"
            );
            Call(shieldAI, "CancelPendingShot");
            Call(shieldAI, "LockShieldFacing", guard.transform.position + Vector3.right * 10f);
            check(
                Vector3.Dot(guard.transform.forward, Vector3.right) > 0.999f,
                "a later shield attack can choose a new facing after interruption"
            );
            shieldAI.SetEncounterActive(false);
            check(Get<float>(shieldAI, "shieldFacingUntil") == 0f, "pause/death cleanup cannot retain a stale shield-facing lock");
            check(!EditorApplication.isPlayingOrWillChangePlaymode, "opening threat validation remains in Edit Mode");
            return checks + " Edit Mode charge escape / real NavMesh query / warning reuse / recovery / shield flank / stage cadence checks passed. Minimum 30 FPS model clearance=" + worstClearance.ToString("F3") + "m. Native agent movement, real CharacterController collision and mobile feel were not simulated; no Play Mode.";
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
            UnityEngine.Random.state = random;
        }
    }

    private static NavMeshBuildSource Wall(Vector3 position) => new NavMeshBuildSource {
        shape = NavMeshBuildSourceShape.Box,
        transform = Matrix4x4.TRS(position, Quaternion.identity, Vector3.one),
        size = new Vector3(0.4f, 4f, 8f)
    };

    private static float SideRun(float speed, float acceleration, float seconds)
    {
        const float delta = 1f / 30f;
        Vector3 velocity = Vector3.zero;
        float distance = 0f;
        for (float time = 0f; time + delta <= seconds; time += delta)
        {
            velocity = PlayerMovementMath.Accelerate(velocity, Vector3.right * speed, acceleration, delta);
            distance += velocity.x * delta;
        }

        return distance;
    }

    private static GameObject Actor(string kind, List<GameObject> fixtures)
    {
        var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/" + kind + ".prefab"));
        fixtures.Add(go);
        foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>())
        {
            behaviour.enabled = false;
        }

        go.GetComponent<NavMeshAgent>().enabled = false;
        Call(go.GetComponent<EnemyAI>(), "Awake");
        Call(go.GetComponent<EnemyAI>(), "OnEnable");
        go.GetComponent<Health>().ResetHealth();
        Call(go.GetComponent<BeachEnemyArchetype>(), "Awake");
        go.GetComponent<Animator>().Rebind();
        go.GetComponent<Animator>().Update(0f);
        return go;
    }
}
