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
/// State tests and real-controller / ray tests are reported separately. No gameplay or scene save.
/// </summary>
public static class BeachOperationV2Validation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Hidden).SetValue(owner, value);

    private static void Invoke(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, args);

    private static void Copy(object source, object target)
    {
        foreach (var field in source.GetType().GetFields(Hidden))
        {
            if (field.IsDefined(typeof(SerializeField), false))
            {
                field.SetValue(target, field.GetValue(source));
            }
        }
    }

    public static string Run(string outputDirectory = "Docs/Testing/OperationsV2") => BeachValidationStorageScope.Run(() => Validate(outputDirectory));

    private static string Validate(string outputDirectory)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var log = new List<string>();
        var audit = new List<string> {
            "Chapter/Wave\tPath\tRole\tBounds\tNavigation"
        };
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok) throw new InvalidOperationException(label);
            log.Add("PASS " + label);
        };
        var original = SceneManager.GetActiveScene();
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !battle.isLoaded;
        if (opened)
        {
            battle = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        }

        var host = new GameObject("V2 isolated validation");
        var directorRoot = new GameObject("V2 director");
        var poolRoot = new GameObject("V2 pool");
        GameObject avatar = null;
        var fixtures = new List<GameObject>();
        var poolField = typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        object oldPool = poolField.GetValue(null);
        try
        {
            var source = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunController>(true)).Single();
            var sourcePlayer = Get<PlayerController>(source, "player");
            avatar = UnityEngine.Object.Instantiate(sourcePlayer.gameObject);
            avatar.name = "V2 actual controller";
            foreach (var behaviour in avatar.GetComponentsInChildren<MonoBehaviour>())
            {
                behaviour.enabled = false;
            }

            var cc = avatar.GetComponent<CharacterController>();
            var hp = avatar.GetComponent<Health>();
            hp.ResetHealth();
            var weapon = avatar.GetComponent<PlayerCombat>();
            var muzzle = Get<Transform>(weapon, "firePoint");
            check(cc != null && muzzle != null, "[controller/ray] real player prefab supplies capsule and muzzle");
            log.Add("Actual capsule: height=" + cc.height + " radius=" + cc.radius + " center=" + cc.center + " skin=" + cc.skinWidth + " scale=" + cc.transform.lossyScale);
            var director = directorRoot.AddComponent<EnemyDirector>();
            Copy(Get<EnemyDirector>(source, "director"), director);
            director.BindPlayer(avatar.transform);
            var mission = host.AddComponent<BeachChapterMission>();
            Copy(source.GetComponent<BeachChapterMission>(), mission);
            mission.Configure(director, avatar.transform, hp, Get<PlayerWaterRefuge>(source, "waterRefuge"));
            var layout = Get<BeachTownLayout>(mission, "townLayout");
            var pool = poolRoot.AddComponent<ObjectPoolManager>();
            poolField.SetValue(null, pool);
            var run = host.AddComponent<BeachRunController>();
            Set(run, "progress", new BeachProgress());
            run.Run.Begin(6);
            var adventure = host.AddComponent<BeachAdventure>();
            adventure.Configure(run, avatar.GetComponent<PlayerController>(), weapon, hp, avatar.GetComponent<PlayerInputRouter>());
            director.BindAdventure(adventure);
            Action<int, int> begin = (chapter, wave) =>
            {
                mission.End();
                director.ClearEncounter();
                director.SetStage(chapter, wave);
                mission.Begin(chapter, wave);
                director.BeginEncounter(3, 0, 0);
                mission.ApplyOperationEncounterState();
                Physics.SyncTransforms();
                hp.ResetHealth();
            };
            Action<BeachOperationTarget> shoot = target =>
            {
                Vector3 stand = LegalStand(target.BodyBounds, avatar.transform.position, cc.radius);
                Walk(cc, stand, check, target.name);
                var query = new HitscanWeapon();
                int shots = 0;
                while (target.gameObject.activeSelf && shots++ < 30)
                {
                    Physics.SyncTransforms();
                    Vector3 aim = target.BodyBounds.center - muzzle.position;
                    RaycastHit hit;
                    check(
                        query.TryGetHit(new Ray(muzzle.position, aim.normalized), aim.magnitude + 0.2f, ~0, avatar.transform, out hit) && hit.collider.GetComponentInParent<BeachOperationTarget>() == target,
                        "[ray] actual muzzle reaches visible " + target.name + " shot " + shots
                    );
                    float before = target.CurrentHealth;
                    HitscanWeapon.ApplyDamage(hit, 10f);
                    check(target.CurrentHealth < before, "[damage] ordinary base-gun shot reduces " + target.name);
                }

                check(!target.gameObject.activeSelf, "[damage] ordinary shots destroy " + target.name);
            };
            var catalog = Get<BeachCharacterCatalog>(source, "characters");
            foreach (var entry in catalog.characters.Where(e => e.Available))
            {
                var character = UnityEngine.Object.Instantiate(entry.playerPrefab);
                fixtures.Add(character);
                foreach (var behaviour in character.GetComponentsInChildren<MonoBehaviour>())
                {
                    behaviour.enabled = false;
                }

                var controller = character.GetComponent<CharacterController>();
                check(
                    controller != null && controller.height > 0 && controller.radius > 0,
                    "[controller] actual character " + entry.id + " h=" + controller.height + " r=" + controller.radius + " center=" + controller.center + " scale=" + character.transform.lossyScale
                );
                character.SetActive(false);
            }
            // Scene routes and runtime collider responsibilities, not a claim that all map geometry was traversed.
            foreach (int chapter in new[] { 5, 6, 8, 25 })
            {
                mission.ResetOperationCampaign(chapter, null);
                for (int wave = 1; wave <= 3; wave++)
                {
                    begin(chapter, wave);
                    check(string.IsNullOrEmpty(mission.FailureReason), "[route] authored operation points " + chapter + "/" + wave);
                    foreach (var prop in Get<List<GameObject>>(mission, "objectiveObjects"))
                    {
                        var body = prop.GetComponent<BoxCollider>();
                        if (body == null) continue;
                        Bounds visible;
                        check(BeachCollisionGeometry.TryLocalBounds(prop, out visible), "[geometry] visible body " + prop.name);
                        check(
                            (body.size - visible.size).magnitude < 0.03f && (body.center - visible.center).magnitude < 0.03f,
                            "[geometry] fitted body matches rendered bounds " + prop.name
                        );
                        var obstacle = prop.GetComponent<NavMeshObstacle>();
                        check(obstacle != null && obstacle.carving, "[navigation config] matching carving obstacle " + prop.name);
                        audit.Add(chapter + "/" + wave + "\t" + Get<GameObject>(mission, "missionRoot").name + "/" + prop.name + "\t" + (prop.GetComponent<BeachOperationTarget>() != null ? "solid / gun target" : "solid / interaction") + "\t" + body.bounds + "\tcarving configured; runtime update requires phone");
                    }
                }
            }

            mission.ResetOperationCampaign(5, null);
            begin(5, 1);
            shoot(mission.OperationTargets[0]);
            check(
                mission.ObjectiveComplete && !mission.HazardTelegraphing && !mission.Operation.SignalSent,
                "[flow] first cannon clears by shooting and stops source immediately"
            );
            begin(5, 2);
            shoot(mission.OperationTargets[0]);
            check(mission.ObjectiveComplete, "[flow] second cannon needs no overload");
            begin(5, 3);
            var commander = SpawnRole(director, avatar.transform, BeachEncounterRole.Commander, false, fixtures);
            float commanderBefore = commander.GetComponent<Health>().CurrentHealth;
            commander.GetComponent<Health>().TakeDamage(10f);
            check(
                commander.GetComponent<Health>().CurrentHealth == commanderBefore - 10f,
                "[state] commander accepts ordinary damage before any beam"
            );
            for (int i = 0; i < 17; i++)
            {
                commander.GetComponent<Health>().TakeDamage(10f);
            }

            check(mission.ObjectiveComplete, "[state] commander death completes short finale");
            // Optional overload: walk to a legal surface, lock there and MOVE out. No teleport into body / direct ReceiveBeam.
            begin(5, 1);
            var cannon = mission.OperationTargets[0];
            Vector3 beamStand = LegalStand(cannon.BodyBounds, avatar.transform.position, cc.radius);
            Walk(cc, beamStand, check, "optional overload stand");
            mission.Tick(1f);
            var strike = Get<BeachGuidedStrike>(mission, "operationStrike");
            check(
                strike.Phase == BeachStrikePhase.Locked && cannon.OverlapsBeam(strike.Point, 2.5f),
                "[beam] locked circle intersects visible acceptance footprint"
            );
            Vector3 locked = strike.Point;
            Vector3 away = avatar.transform.position - cannon.BodyBounds.center;
            away.y = 0;
            away.Normalize();
            for (int i = 0; i < 70; i++)
            {
                cc.Move(away * 0.07f + Vector3.down * 0.015f);
            }

            mission.Tick(0.1f);
            check(
                strike.Point == locked && Vector3.Distance(avatar.transform.position, locked) > 3f,
                "[controller/beam] locked aim remains fixed while controller exits"
            );
            mission.Tick(1.4f);
            check(
                cannon.CurrentHealth == 40f && !mission.ObjectiveComplete,
                "[beam] optional overload deals bonus damage without a progression key"
            );
            log.Add("Beam event: " + mission.LastOperationBeamEvent + "; legal controller stand=" + beamStand + "; escaped=" + avatar.transform.position);
            check(hp.CurrentHealth == hp.MaxHealth, "[beam] legal escape avoids actual ground-circle damage");
            foreach (var direction in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                Bounds body = cannon.BodyBounds;
                Vector3 desired = body.center + Vector3.Scale(direction, body.extents + Vector3.one * (cc.radius + 0.8f));
                desired.y = body.min.y;
                NavMeshHit ground;
                check(NavMesh.SamplePosition(desired, out ground, 1f, NavMesh.AllAreas), "[perimeter] legal approach " + direction);
                WalkPerimeter(cc, body, ground.position, check);
                cc.Move(-direction * 2f + Vector3.down * 0.03f);
                Physics.SyncTransforms();
                check(!body.Contains(cc.bounds.center), "[perimeter] body stops walking / Dash-sized Move " + direction);
                cc.Move(Vector3.up * 0.9f);
                cc.Move(-direction * 0.35f);
                cc.Move(Vector3.down * 1.3f);
                Physics.SyncTransforms();
                check(!body.Contains(cc.bounds.center), "[perimeter] jump/landing Move remains outside solid " + direction);
                RaycastHit cameraHit;
                Vector3 cameraStart = body.center + direction * (Mathf.Max(body.extents.x, body.extents.z) + 2f);
                check(
                    Physics.SphereCast(
                        cameraStart,
                        0.2f,
                        (body.center - cameraStart).normalized,
                        out cameraHit,
                        Vector3.Distance(cameraStart, body.center),
                        ~LayerMask.GetMask("Player"),
                        QueryTriggerInteraction.Ignore
                    ) && cameraHit.collider.GetComponentInParent<BeachOperationTarget>() == cannon,
                    "[camera query] spherecast hits matching cannon body " + direction
                );
                cc.Move(direction * 0.8f + Vector3.down * 0.03f);
                for (int settle = 0; settle < 20; settle++)
                {
                    cc.Move(Vector3.down * 0.15f);
                }
            }
            // Auto medicine + line-of-sight and repair cancellation.
            mission.ResetOperationCampaign(6, null);
            begin(6, 1);
            var cargo = Get<Transform>(mission, "operationCargo");
            Walk(
                cc,
                LegalStand(
                    new Bounds(cargo.position + Vector3.up * 0.3f, Vector3.one),
                    avatar.transform.position,
                    cc.radius
                ),
                check,
                "medicine pickup"
            );
            mission.Tick(0.1f);
            check(
                mission.Operation.Carrying && Get<GameObject>(mission, "carriedMedicine").activeSelf && string.IsNullOrEmpty(mission.OperationAction),
                "[flow] proximity auto-pickup with carried model and no extra button"
            );
            var station = Get<Transform>(mission, "operationStation");
            Vector3 stationStand = LegalStand(station.GetComponent<Collider>().bounds, avatar.transform.position, cc.radius);
            Walk(cc, stationStand, check, "medicine delivery");
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fixtures.Add(wall);
            wall.name = "LoS fixture wall";
            wall.transform.position = (avatar.transform.position + station.position) * 0.5f + Vector3.up;
            wall.transform.localScale = new Vector3(1f, 3f, 1f);
            Physics.SyncTransforms();
            mission.Tick(0.1f);
            check(mission.Operation.Carrying && !mission.ObjectiveComplete, "[interaction] wall blocks automatic delivery");
            wall.SetActive(false);
            Physics.SyncTransforms();
            mission.Tick(0.1f);
            check(!mission.Operation.Carrying && mission.ObjectiveComplete, "[flow] visible delivery zone completes without signal");
            begin(6, 2);
            station = Get<Transform>(mission, "operationStation");
            Walk(cc, LegalStand(station.GetComponent<Collider>().bounds, avatar.transform.position, cc.radius), check, "repair stand");
            mission.Operation.ResolveSaboteur(false);
            check(
                mission.TryInteract() && mission.OperationRepairing,
                "[repair] familiar interaction starts timed repair without instant interaction XP"
            );
            mission.Tick(1f);
            hp.TakeDamage(1f);
            mission.Tick(2.1f);
            check(
                mission.Operation.StationIntegrity == 66f && !Get<bool>(mission, "repairActive"),
                "[repair] incoming damage cancels unfinished read bar"
            );
            mission.Tick(1.1f);
            check(mission.TryInteract(), "[repair] repair can restart");
            mission.Tick(3.1f);
            check(
                mission.Operation.StationIntegrity == 100f && !mission.TryInteract(),
                "[repair] timed free repair completes with cooldown"
            );
            // Actual director scheduling at normal position, gate edge and gate centre. Pending quota is never consumed by rejection.
            foreach (float offset in new[] { 12f, 3f, 0f })
            {
                mission.End();
                mission.ResetOperationCampaign(6, null);
                begin(6, 2);
                var gate = layout.Stage(1).gates[0];
                NavMeshHit ground;
                check(
                    NavMesh.SamplePosition(gate.transform.position + Vector3.right * offset, out ground, 4f, NavMesh.AllAreas),
                    "[arrival setup] gate legal start"
                );
                cc.enabled = false;
                avatar.transform.position = ground.position;
                cc.enabled = true;
                Physics.SyncTransforms();
                BeachSpawnGate selected;
                Vector3 point;
                check(
                    director.TryResolveMissionEntry(gate, out selected, out point) && Vector3.Distance(point, avatar.transform.position) >= 9f,
                    "[arrival] normal/edge/inside " + offset + " selects announced legal entry"
                );
                float now = Time.time + 2f;
                int total = director.PendingCount;
                for (int i = 0; i < 14 && Get<BeachOperationEnemy>(director, "criticalEnemy") == null; i++)
                {
                    director.TickEncounter(now, 0.1f);
                    now += 3f;
                }

                var role = Get<BeachOperationEnemy>(director, "criticalEnemy");
                check(
                    role != null && director.PendingCount < total,
                    "[arrival] real director materializes required saboteur while camping " + offset
                );
                var ai = role.GetComponent<EnemyAI>();
                Invoke(ai, "Awake");
                role.GetComponent<Health>().ResetHealth();
                int alive = director.LivingCount;
                int kills = adventure.Model.Kills;
                int coins = adventure.Model.Coins;
                int xp = adventure.Model.Experience;
                int deaths = 0;
                role.GetComponent<Health>().OnDeath += () => deaths++;
                station = Get<Transform>(mission, "operationStation");
                role.transform.position = LegalStand(station.GetComponent<Collider>().bounds, role.transform.position, 0.5f);
                Physics.SyncTransforms();
                Invoke(ai, "HandleTakeDamage", 1f);
                role.Tick(3f);
                check(!role.Resolved && mission.Operation.StationIntegrity == 100f, "[stun] real hit reaction interrupts sabotage");
                ai.SetEncounterActive(false);
                role.Tick(3f);
                check(!role.Resolved, "[pause] suspended role cannot sabotage");
                ai.SetEncounterActive(true);
                Set(ai, "currentState", EnemyAI.AIState.ChaseAndAttack);
                role.Tick(2f);
                check(
                    mission.Operation.StationIntegrity == 66f && director.LivingCount == alive - 1 && deaths == 0 && adventure.Model.Kills == kills && adventure.Model.Coins == coins && adventure.Model.Experience == xp,
                    "[retreat] successful sabotage updates station/live count without death, kill, XP or coins"
                );
            }
            // Gun destruction stays local; one scene charge grants exactly one chapter-wide grid advantage.
            foreach (int first in new[] { 0, 1 })
            {
                mission.ResetOperationCampaign(8, null);
                begin(8, 1);
                var remaining = mission.OperationTargets[1 - first];
                int identity = remaining.GetInstanceID();
                shoot(mission.OperationTargets[first]);
                check(
                    !mission.ObjectiveComplete && remaining.GetInstanceID() == identity && remaining.gameObject.activeSelf,
                    "[flow] first tower leaves same second tower " + first
                );
                check(
                    first == 0 ? !mission.HazardTelegraphing : mission.LocalGridReinforcementsStopped && !director.OperationReinforcementsStopped,
                    "[flow] gun destruction suppresses the corresponding local source " + first
                );
                shoot(remaining);
                check(
                    !mission.ObjectiveComplete && mission.Operation.CampaignMask == 0,
                    "[flow] both local towers cannot grant two permanent advantages " + first
                );
                var terminal = Get<Transform[]>(mission, "gridInterfaces")[first];
                Walk(
                    cc,
                    LegalStand(
                        new Bounds(terminal.position + Vector3.up * 0.3f, Vector3.one),
                        avatar.transform.position,
                        cc.radius
                    ),
                    check,
                    "main-grid interface"
                );
                check(mission.TryInteract(), "[flow] one scene charge starts permanent grid intervention " + first);
                mission.Tick(2.1f);
                check(
                    mission.ObjectiveComplete && mission.Operation.CampaignMask == 1 << first,
                    "[flow] verified intervention consumes exactly one permanent choice " + first
                );
                begin(8, 2);
                check(
                    mission.OperationTargets.Count == 1 && mission.Operation.CampaignMask == 1 << first,
                    "[flow] street combat retains the unchosen grid risk"
                );
                begin(8, 3);
                shoot(mission.OperationTargets[0]);
                check(
                    mission.ObjectiveComplete && !mission.Operation.CommanderDown,
                    "[flow] core accepts base gun with no hidden commander gate"
                );
            }
            // Normal body-ray damage with optional sources left intact; actual same dragon across HP phases.
            mission.ResetOperationCampaign(25, null);
            begin(25, 1);
            var dragonAI = SpawnRole(director, avatar.transform, BeachEncounterRole.None, true, fixtures);
            var dragon = dragonAI.GetComponent<BeachBossController>();
            var dragonBody = dragon.GetComponent<Collider>();
            check(dragonBody != null, "[dragon] actual boss collider exists");
            Walk(cc, LegalStand(dragonBody.bounds, avatar.transform.position, cc.radius), check, "dragon body firing position");
            int dragonIdentity = dragon.GetInstanceID();
            int armorIdentity = mission.OperationTargets[0].GetInstanceID();
            var gun = new HitscanWeapon();
            int bodyShots = 0;
            for (int phase = 1; phase <= 3; phase++)
            {
                if (phase > 1)
                {
                    director.SetStage(25, phase);
                    mission.AdvanceDragonPhase(phase);
                    director.ContinueOperationEncounter();
                }

                mission.Tick(1.1f);
                check(
                    mission.HazardTelegraphing && (phase != 2 || Get<bool>(mission, "stripAttack")),
                    "[dragon warning state] phase " + phase + " owns cancellable single/strip telegraph"
                );
                mission.SetOperationActive(false);
                float pausedHealth = dragon.Health.CurrentHealth;
                dragon.Health.TakeDamage(10f);
                check(
                    !mission.HazardTelegraphing && dragon.Health.CurrentHealth == pausedHealth,
                    "[dragon pause state] cancels pending attack and suspends damage"
                );
                mission.SetOperationActive(true);
                float limit = phase == 1 ? 0.7f : phase == 2 ? 0.35f : 0f;
                while (!dragon.Health.IsDead && dragon.Health.CurrentHealth / dragon.Health.MaxHealth > limit && bodyShots < Mathf.CeilToInt(dragon.Health.MaxHealth / 6f) + 3)
                {
                    Physics.SyncTransforms();
                    Vector3 direction = dragonBody.bounds.center - muzzle.position;
                    RaycastHit hit;
                    check(
                        gun.TryGetHit(
                            new Ray(muzzle.position, direction.normalized),
                            direction.magnitude + 0.2f,
                            ~0,
                            avatar.transform,
                            out hit
                        ) && hit.collider.GetComponentInParent<Health>() == dragon.Health,
                        "[dragon ray] base muzzle hits body " + (++bodyShots)
                    );
                    float before = dragon.Health.CurrentHealth;
                    HitscanWeapon.ApplyDamage(hit, 10f);
                    check(
                        before - dragon.Health.CurrentHealth > 6f || dragon.Health.IsDead && dragon.Health.CurrentHealth == 0f,
                        "[dragon damage] effective ordinary shot with armor intact"
                    );
                }

                mission.Tick(0.01f);
                check(
                    mission.ObjectiveComplete && dragon.GetInstanceID() == dragonIdentity && mission.OperationTargets[0].GetInstanceID() == armorIdentity,
                    "[dragon flow] phase " + phase + " completes with same boss/parts and no overload"
                );
            }

            check(
                mission.OperationBossDefeated && mission.ObjectiveComplete && !mission.Operation.SignalSent,
                "[dragon flow] death wins directly"
            );
            var model = new BeachRunModel();
            model.Begin(25);
            check(
                model.CompleteBossChapter() == 3 && model.Phase == BeachRunPhase.Victory && model.EarnedCoins == 0 && model.CompleteBossChapter() == 0,
                "[settlement state] early boss death completes all stages without stage coins"
            );
            var state = new BeachOperationState(BeachOperationKind.FinalChoice);
            check(state.DestroyFacility(1) && state.DestroyFacility(0) && state.AnchorsOpen, "[state] optional parts accept reverse order");
            var old = new BeachChapterCheckpoint {
                chapter = 25,
                wave = 2,
                operationVersion = 1,
                operationStageId = 252,
                operationCampaign = 31,
                operationNodes = 3,
                operationFlags = 31,
                operationBossHealth = 1f
            };
            check(
                old.Valid && !new BeachOperationState(BeachOperationKind.DragonAnchors).Restore(old, 252),
                "[migration state] valid v1 save restarts current short node without interpreting obsolete completion"
            );
            var legacyRun = new BeachRunModel();
            legacyRun.Begin(5);
            legacyRun.AddKillReward(2);
            legacyRun.ClearWave();
            var paidLegacy = legacyRun.CaptureCheckpoint();
            paidLegacy.operationVersion = 1;
            paidLegacy.operationStageId = 51;
            paidLegacy.operationCampaign = 31;
            var migrated = BeachChapterCheckpoint.MigrateOperation(paidLegacy);
            var migratedRun = new BeachRunModel();
            check(
                migratedRun.Restore(migrated) && migratedRun.Wave == 2 && migratedRun.Phase == BeachRunPhase.Combat && migratedRun.EarnedCoins == 0 && paidLegacy.wave == 1 && paidLegacy.upgradePending,
                "[migration state] paid old upgrade resumes next short node without repayment or altering original snapshot"
            );
            var oldBossDead = new BeachChapterCheckpoint {
                chapter = 25,
                wave = 3,
                operationVersion = 1,
                operationStageId = 253,
                operationFlags = 8,
                earnedCoins = 35
            };
            var deadMigration = BeachChapterCheckpoint.MigrateOperation(oldBossDead);
            var deadState = new BeachOperationState(BeachOperationKind.DragonEscape);
            check(
                deadState.Restore(deadMigration, 253) && deadState.BossDown && deadState.Complete && deadMigration.earnedCoins == 35,
                "[migration state] already-paid old boss death completes without another spawn/kill bounty"
            );
            var checkpoint = new BeachChapterCheckpoint {
                chapter = 8,
                wave = 1
            };
            var savedState = new BeachOperationState(BeachOperationKind.TowerChoice);
            savedState.DisableMainGrid(1);
            savedState.Capture(checkpoint, 81);
            var profile = new BeachProfile();
            profile.PutCheckpoint(checkpoint);
            BeachProfile decoded;
            bool future;
            check(
                BeachProfileRepository.Decode(BeachProfileRepository.Encode(profile), out decoded, out future) && decoded.FindCheckpoint(8) == null && profile.FindCheckpoint(8).operationCampaign == 2,
                "[save] chapter decisions stay in memory; stage continuation is not persisted"
            );
            director.SetStage(6, 2);
            director.BeginEncounter(3, 0, 0);
            director.StopMissionReinforcements();
            check(
                director.PendingCount == 4 && director.HasPendingMissionRole,
                "[state] cutting ordinary reinforcement preserves all four required saboteurs"
            );
            mission.End();
            check(
                Get<Delegate>(director, "MissionEnemySpawned") == null && !mission.HazardTelegraphing,
                "[lifecycle] exit detaches ownership and cancels attacks"
            );
            check(!EditorApplication.isPlaying, "[boundary] never entered Play Mode");
            log.Add("NOT MEASURED: real touch input/phone comprehension, runtime NavMesh carving update, frame rate and camera motion. Collider/ray/Move checks above run synchronously in Edit Mode.");
            Directory.CreateDirectory(outputDirectory);
            File.WriteAllLines(Path.Combine(outputDirectory, "EditMode.txt"), log);
            File.WriteAllLines(Path.Combine(outputDirectory, "Collision-After.tsv"), audit);
            return log.Count + " evidence entries; real CC.Move/muzzle rays + separately labelled state checks; no Play Mode.";
        }
        catch (Exception error)
        {
            Directory.CreateDirectory(outputDirectory);
            log.Add("FAIL " + error);
            File.WriteAllLines(Path.Combine(outputDirectory, "EditMode.txt"), log);
            throw;
        }
        finally
        {
            var mission = host.GetComponent<BeachChapterMission>();
            if (mission != null)
            {
                mission.End();
            }

            var director = directorRoot.GetComponent<EnemyDirector>();
            if (director != null)
            {
                director.ClearEncounter();
            }

            foreach (var fixture in fixtures)
            {
                if (fixture != null)
                {
                    UnityEngine.Object.DestroyImmediate(fixture);
                }
            }

            if (avatar != null)
            {
                UnityEngine.Object.DestroyImmediate(avatar);
            }

            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(directorRoot);
            UnityEngine.Object.DestroyImmediate(poolRoot);
            poolField.SetValue(null, oldPool);
            SceneManager.SetActiveScene(original);
            if (opened)
            {
                EditorSceneManager.CloseScene(battle, true);
            }
        }
    }

    private static Vector3 LegalStand(Bounds body, Vector3 from, float radius)
    {
        var choices = new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        var sorted = choices.OrderBy(d => (body.center + Vector3.Scale(d, body.extents + Vector3.one * (radius + 0.8f)) - from).sqrMagnitude);
        foreach (var direction in sorted)
        {
            Vector3 desired = body.center + Vector3.Scale(direction, body.extents + Vector3.one * (radius + 0.8f));
            desired.y = body.min.y;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(desired, out hit, 0.8f, NavMesh.AllAreas) && !Physics.CheckCapsule(
                hit.position + Vector3.up * 0.7f,
                hit.position + Vector3.up * 1.3f,
                radius,
                ~0,
                QueryTriggerInteraction.Ignore
            ))
            {
                return hit.position;
            }
        }

        throw new InvalidOperationException("No legal stand outside visible body " + body);
    }

    private static void Walk(CharacterController cc, Vector3 destination, Action<bool, string> check, string label)
    {
        NavMeshHit origin;
        var path = new NavMeshPath();
        check(
            NavMesh.SamplePosition(cc.transform.position, out origin, 5f, NavMesh.AllAreas) && NavMesh.CalculatePath(origin.position, destination, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete,
            "[navigation] complete authored route to legal " + label + " from=" + cc.transform.position + " sampled=" + origin.position + " destination=" + destination + " status=" + path.status
        );
        foreach (var corner in path.corners)
        {
            int steps = 0;
            while (steps++ < 2400)
            {
                Vector3 delta = corner - cc.transform.position;
                delta.y = 0f;
                if (delta.magnitude < 0.2f) break;
                Vector3 before = cc.transform.position;
                cc.Move(delta.normalized * Mathf.Min(0.12f, delta.magnitude) + Vector3.down * 0.035f);
                Vector3 moved = cc.transform.position - before;
                moved.y = 0f;
                if (moved.sqrMagnitude < 0.0001f)
                {
                    // Edit Mode has no carving update. A human can steer around the live proxy; exercise that with Move.
                    Vector3 tangent = Vector3.Cross(Vector3.up, delta.normalized);
                    bool found = false;
                    foreach (float sign in new[] { 1f, -1f })
                    {
                        Vector3 probe = cc.transform.position + tangent * sign * 0.8f;
                        NavMeshHit clear;
                        if (!NavMesh.SamplePosition(probe, out clear, 0.3f, NavMesh.AllAreas) || Physics.CheckCapsule(
                            clear.position + Vector3.up * 0.7f,
                            clear.position + Vector3.up * 1.3f,
                            cc.radius,
                            ~0,
                            QueryTriggerInteraction.Ignore
                        ))
                        {
                            continue;
                        }

                        for (int detour = 0; detour < 12; detour++)
                        {
                            cc.Move(tangent * sign * 0.12f + Vector3.down * 0.035f);
                        }

                        found = true;
                        break;
                    }

                    if (!found) break;
                }
            }
        }

        Vector3 remaining = cc.transform.position - destination;
        remaining.y = 0f;
        string blockers = string.Join(
            ",",
            Physics.OverlapSphere(cc.bounds.center, 1.5f, ~0, QueryTriggerInteraction.Ignore).Where(c => c != cc).Select(c => c.transform.parent != null ? c.transform.parent.name + "/" + c.name : c.name)
        );
        check(
            remaining.magnitude < 0.65f && Mathf.Abs(cc.transform.position.y - destination.y) < 1f,
            "[controller Move] walked route to " + label + " at " + cc.transform.position + " distance=" + remaining.magnitude + " nearby=" + blockers
        );
    }

    private static void WalkPerimeter(CharacterController cc, Bounds body, Vector3 destination, Action<bool, string> check)
    {
        // Explicit outside corners are a legal walking route around a newly generated body, independent of Edit Mode carving.
        float x = body.extents.x + 1.15f;
        float z = body.extents.z + 1.15f;
        var ring = new[] {
            new Vector3(x, 0, 0),
            new Vector3(x, 0, z),
            new Vector3(0, 0, z),
            new Vector3(-x, 0, z),
            new Vector3(-x, 0, 0),
            new Vector3(-x, 0, -z),
            new Vector3(0, 0, -z),
            new Vector3(x, 0, -z)
        };
        for (int i = 0; i < ring.Length; i++)
        {
            ring[i] += body.center;
            ring[i].y = body.min.y;
        }

        int start = Enumerable.Range(0, 8).OrderBy(i => (ring[i] - cc.transform.position).sqrMagnitude).First();
        int end = Enumerable.Range(0, 8).OrderBy(i => (ring[i] - destination).sqrMagnitude).First();
        int traversal = 0;
        foreach (int candidate in new[] { 1, -1 })
        {
            bool legal = true;
            Vector3 previous = cc.transform.position;
            for (int step = 0; step < 8; step++)
            {
                int index = (start + candidate * step + 16) % 8;
                NavMeshHit floor;
                if (!NavMesh.SamplePosition(ring[index], out floor, 0.5f, NavMesh.AllAreas))
                {
                    legal = false;
                    break;
                }

                Vector3 delta = floor.position - previous;
                delta.y = 0f;
                if (Physics.CheckCapsule(
                    floor.position + Vector3.up * 0.7f,
                    floor.position + Vector3.up * 1.3f,
                    cc.radius,
                    ~LayerMask.GetMask("Player"),
                    QueryTriggerInteraction.Ignore
                ) || delta.magnitude > 0.01f && Physics.CapsuleCast(
                    previous + Vector3.up * 0.7f,
                    previous + Vector3.up * 1.3f,
                    cc.radius,
                    delta.normalized,
                    delta.magnitude,
                    ~LayerMask.GetMask("Player"),
                    QueryTriggerInteraction.Ignore
                ))
                {
                    legal = false;
                    break;
                }

                previous = floor.position;
                if (index == end) break;
            }

            if (legal)
            {
                traversal = candidate;
                break;
            }
        }

        check(traversal != 0, "[perimeter route] at least one visible outside route around nearby buildings");
        for (int step = 0; step < 8; step++)
        {
            int index = (start + traversal * step + 16) % 8;
            NavMeshHit ground;
            check(NavMesh.SamplePosition(ring[index], out ground, 1f, NavMesh.AllAreas), "[perimeter route] outside corner " + index);
            WalkPhysicalSegment(cc, ground.position, check, "outside body corner " + index);
            if (index == end) break;
        }

        WalkPhysicalSegment(cc, destination, check, "perimeter approach");
    }

    private static void WalkPhysicalSegment(CharacterController cc, Vector3 destination, Action<bool, string> check, string label)
    {
        for (int i = 0; i < 180; i++)
        {
            Vector3 delta = destination - cc.transform.position;
            delta.y = 0f;
            if (delta.magnitude < 0.2f) break;
            cc.Move(delta.normalized * Mathf.Min(0.1f, delta.magnitude) + Vector3.down * 0.03f);
        }

        Vector3 remaining = cc.transform.position - destination;
        remaining.y = 0f;
        check(
            remaining.magnitude < 0.65f && Mathf.Abs(cc.transform.position.y - destination.y) < 1f,
            "[perimeter physical Move] " + label + " distance=" + remaining.magnitude
        );
    }

    private static EnemyAI SpawnRole(
        EnemyDirector director,
        Transform avatar,
        BeachEncounterRole role,
        bool boss,
        List<GameObject> fixtures
    )
    {
        var prefab = boss ? Get<GameObject[]>(director, "bossPrefabs")[2] : AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/Shooter.prefab");
        var go = UnityEngine.Object.Instantiate(prefab);
        fixtures.Add(go);
        var ai = go.GetComponent<EnemyAI>();
        Invoke(ai, "Awake");
        go.GetComponent<Health>().ResetHealth();
        ai.ConfigureTarget(avatar, null);
        var layout = Get<BeachTownLayout>(director, "townLayout");
        go.transform.position = layout.Stage(boss ? 3 : 2).center + Vector3.forward * 5f;
        if (boss)
        {
            var controller = go.GetComponent<BeachBossController>();
            if (controller == null)
            {
                controller = go.AddComponent<BeachBossController>();
            }

            controller.Configure(3, avatar, null, director, 25);
        }

        var listeners = Get<Delegate>(director, "MissionEnemySpawned");
        listeners.DynamicInvoke(ai, role);
        Physics.SyncTransforms();
        return ai;
    }
}
