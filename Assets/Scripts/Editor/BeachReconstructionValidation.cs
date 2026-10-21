using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Isolated Edit Mode checks. No live saves, gameplay loop or Play Mode transition.
/// </summary>
public static class BeachReconstructionValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Hidden).SetValue(owner, value);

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

    private static void Check(bool value, string label, List<string> log)
    {
        if (!value) throw new InvalidOperationException(label);
        log.Add("PASS " + label);
    }

    public static string FirstBatch()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var log = new List<string>();
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        var navs = new List<NavMeshDataInstance>();
        var data = new List<NavMeshData>();
        GameObject menuRoot = null;
        try
        {
            var sourceMenu = original.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachChapterMenu>(true)).Single();
            menuRoot = UnityEngine.Object.Instantiate(sourceMenu.gameObject);
            var menu = menuRoot.GetComponent<BeachChapterMenu>();
            menu.Close();
            int callbacks = 0;
            int chapter = 0;
            Action<int> select = id =>
            {
                callbacks++;
                chapter = id;
            };
            menu.Open(25, 1, select);
            menu.Rebind();
            menu.Rebind();
            Get<Button[]>(menu, "cards")[7].onClick.Invoke();
            Check(callbacks == 1 && chapter == 8 && !menu.IsOpen, "unlocked card selects once and closes without starting combat", log);
            Get<Button[]>(menu, "cards")[7].onClick.Invoke();
            Check(callbacks == 1, "closed menu rejects duplicate callback", log);
            menu.Open(25, 8, select);
            Set(menu, "unlockedId", 2);
            Get<Button[]>(menu, "cards")[7].onClick.Invoke();
            Check(callbacks == 1 && menu.IsOpen, "locked card remains browsable and cannot select", log);
            menu.BeginSwipe();
            Get<Button[]>(menu, "cards")[0].onClick.Invoke();
            Check(callbacks == 1, "drag cannot select", log);
            menu.EndSwipe(20f);
            Get<Button[]>(menu, "cards")[0].onClick.Invoke();
            Check(callbacks == 1, "drag release cannot select in the same frame", log);
            menu.Close();
            menu.Open(25, 1, select);
            Get<Button[]>(menu, "cards")[1].onClick.Invoke();
            Check(callbacks == 2 && chapter == 2, "reopening keeps one listener per card", log);
            var surface = new BeachSkillGround();
            for (int fixture = 0; fixture < 8; fixture++)
            {
                Vector3 offset = new Vector3(10000 + fixture * 50, 0, 10000);
                var sources = new List<NavMeshBuildSource>();
                var floor = Cube("legal floor", offset + Vector3.down * 0.3f, new Vector3(24, 0.6f, 24), true, sources);
                if (fixture == 1 || fixture == 2)
                {
                    floor.transform.rotation = Quaternion.Euler(fixture == 1 ? 12 : 50, 0, 0);
                    sources.Clear();
                    AddSource(floor, sources);
                }

                if (fixture == 3 || fixture == 4)
                {
                    Cube("step", offset + new Vector3(0, 0.1f, 5), new Vector3(8, 0.2f, 6), true, sources);
                }

                if (fixture >= 5)
                {
                    Cube("house roof and wall", offset + new Vector3(0, 2, 6), new Vector3(6, 4, 4), false, sources);
                }

                var settings = NavMesh.GetSettingsByID(0);
                settings.agentRadius = 0.3f;
                settings.agentClimb = 0.4f;
                var built = NavMeshBuilder.BuildNavMeshData(
                    settings,
                    sources,
                    new Bounds(offset, new Vector3(30, 20, 30)),
                    Vector3.zero,
                    Quaternion.identity
                );
                data.Add(built);
                navs.Add(NavMesh.AddNavMeshData(built));
                Physics.SyncTransforms();
                var owner = new GameObject("deployment caster");
                owner.transform.position = offset;
                if (fixture == 2)
                {
                    Vector3 rejected;
                    Check(
                        !surface.TryPlace(owner.transform, offset + Vector3.forward * 10, 10, out rejected),
                        "steep surface without walkable NavMesh rejects deployment",
                        log
                    );
                    continue;
                }

                NavMeshHit origin;
                Check(NavMesh.SamplePosition(offset, out origin, 1.2f, NavMesh.AllAreas), "fixture source navigation " + fixture, log);
                owner.transform.position = origin.position;
                Vector3 aim = offset + Vector3.forward * 10;
                if (fixture == 6)
                {
                    aim += Vector3.right * 8;
                }

                if (fixture == 7)
                {
                    aim += Vector3.up * 6;
                }

                Vector3 placement;
                Check(
                    surface.TryPlace(owner.transform, aim, 10, out placement),
                    "legal placement: " + new[] { "flat sand", "gentle slope", "steep slope", "uneven floor", "steps", "house front", "house side", "roof / unreachable rear" }[fixture],
                    log
                );
                Vector3 physical;
                Check(surface.TryFloor(owner.transform, placement, out physical), "physical floor agrees with NavMesh " + fixture, log);
                if (fixture == 5 || fixture == 7)
                {
                    Check(placement.z < offset.z + 4f, "house blocks cast before roof or far side " + fixture, log);
                }

                if (fixture == 0 || fixture == 1 || fixture == 3 || fixture == 4)
                {
                    var fx = BeachSkillVisual.Create("ground conformance fixture", null, placement, Color.cyan, 6f);
                    fx.GroundField(surface, owner.transform, 6f);
                    foreach (var line in fx.GetComponentsInChildren<LineRenderer>())
                    {
                        for (int i = 0; i < line.positionCount; i++)
                        {
                            Vector3 world = line.transform.TransformPoint(line.GetPosition(i));
                            RaycastHit hit;
                            Check(
                                Physics.Raycast(world + Vector3.up * 0.2f, Vector3.down, out hit, 0.6f) && BeachSkillGround.IsFloor(hit.collider) && Mathf.Abs(world.y - hit.point.y - 0.09f) < 0.02f,
                                "sampled frost arc conforms to local floor",
                                log
                            );
                        }
                    }

                    UnityEngine.Object.DestroyImmediate(fx.gameObject);
                }
            }

            var hp = new GameObject("delayed damage fixture").AddComponent<Health>();
            hp.SetEncounterMaxHealth(100f);
            hp.SetStageSafe(true);
            hp.TakeDamage(200f);
            Check(!hp.IsDead && hp.CurrentHealth == 100f, "stage success blocks lethal delayed damage", log);
            hp.SetStageSafe(false);
            hp.TakeDamage(10f);
            Check(hp.CurrentHealth == 90f, "next stage restores normal damage", log);
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "remained in Edit Mode", log);
            return log.Count + " first-batch checks passed.\n" + string.Join("\n", log);
        }
        finally
        {
            foreach (var instance in navs)
            {
                if (instance.valid)
                {
                    instance.Remove();
                }
            }

            foreach (var value in data)
            {
                UnityEngine.Object.DestroyImmediate(value);
            }

            if (menuRoot != null)
            {
                UnityEngine.Object.DestroyImmediate(menuRoot);
            }

            EditorSceneManager.CloseScene(scene, true);
            SceneManager.SetActiveScene(original);
        }
    }

    private static GameObject Cube(string title, Vector3 position, Vector3 size, bool legal, List<NavMeshBuildSource> sources)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = title;
        go.transform.position = position;
        go.transform.localScale = size;
        if (legal)
        {
            go.AddComponent<BeachSkillSurface>();
        }

        AddSource(go, sources);
        return go;
    }

    private static void AddSource(GameObject go, List<NavMeshBuildSource> sources)
    {
        var box = go.GetComponent<BoxCollider>();
        sources.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, transform = go.transform.localToWorldMatrix, size = box.size, area = 0 });
    }

    public static string Campaign() => BeachValidationStorageScope.Run(ValidateCampaign);

    private static string ValidateCampaign()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var log = new List<string>();
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        var host = new GameObject("isolated task validation");
        GameObject avatar = null;
        try
        {
            var source = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunController>(true)).Single();
            var view = UnityEngine.Object.Instantiate(Get<BeachRunUI>(source, "view"), host.transform);
            view.GetComponent<Canvas>().enabled = false;
            Get<GameObject>(view, "gameplayHud").SetActive(true);
            Set(view, "objectiveGuide", null);
            Get<TMPro.TextMeshProUGUI>(view, "encounterLabel").rectTransform.sizeDelta = new Vector2(642, 52);
            Get<TMPro.TextMeshProUGUI>(view, "waveLabel").rectTransform.sizeDelta = new Vector2(642, 48);
            avatar = UnityEngine.Object.Instantiate(Get<PlayerController>(source, "player").gameObject);
            foreach (var behaviour in avatar.GetComponentsInChildren<MonoBehaviour>())
            {
                behaviour.enabled = false;
            }

            avatar.GetComponent<CharacterController>().enabled = false;
            var hp = avatar.GetComponent<Health>();
            hp.ResetHealth();
            var director = host.AddComponent<EnemyDirector>();
            Copy(Get<EnemyDirector>(source, "director"), director);
            director.enabled = false;
            director.BindPlayer(avatar.transform);
            var mission = host.AddComponent<BeachChapterMission>();
            Copy(source.GetComponent<BeachChapterMission>(), mission);
            mission.enabled = false;
            mission.Configure(
                director,
                avatar.transform,
                hp,
                avatar.GetComponent<PlayerWaterRefuge>(),
                avatar.GetComponent<PlayerCombat>()
            );
            var layout = Get<BeachTownLayout>(mission, "townLayout");
            for (int chapter = 1; chapter <= 25; chapter++)
            {
                for (int wave = 1; wave <= 3; wave++)
                {
                    avatar.transform.position = layout.Stage(1).center;
                    hp.ResetHealth();
                    director.SetStage(chapter, wave);
                    mission.Begin(chapter, wave);
                    Physics.SyncTransforms();
                    Check(string.IsNullOrEmpty(mission.FailureReason), "authored mission starts " + chapter + "/" + wave, log);
                    Check(
                        layout.RegionFor(chapter, wave) == BeachStageCatalog.Get(chapter, wave).Region,
                        "region routing agrees " + chapter + "/" + wave,
                        log
                    );
                    foreach (var point in Get<List<GameObject>>(mission, "objectiveObjects"))
                    {
                        if (point == null) continue;
                        NavMeshHit from;
                        NavMeshHit to;
                        var path = new NavMeshPath();
                        if (chapter == 24 && wave == 3 && point.GetComponent<Health>() == mission.ProtectedFacility)
                        {
                            var water = avatar.GetComponent<PlayerWaterRefuge>().WaterZone;
                            Vector3 surface;
                            Check(
                                water.TryGetSurfacePoint(point.transform.position, out surface) && Mathf.Abs(point.transform.position.y - surface.y) < 0.2f,
                                "rescue vessel floats on actual water surface",
                                log
                            );
                            bool approach = false;
                            for (int x = 78; x <= 83; x++)
                            {
                                if (NavMesh.SamplePosition(new Vector3(x, -12, 65), out to, 3f, NavMesh.AllAreas) && water.IsDryGround(to.position) && Vector3.Distance(to.position, point.transform.position) < 6f && NavMesh.SamplePosition(avatar.transform.position, out from, 2f, NavMesh.AllAreas) && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete)
                                {
                                    approach = true;
                                }
                            }

                            Check(approach, "land route supports protecting and repairing rescue vessel", log);
                            continue;
                        }

                        Check(
                            NavMesh.SamplePosition(avatar.transform.position, out from, 2f, NavMesh.AllAreas) && NavMesh.SamplePosition(point.transform.position, out to, 3f, NavMesh.AllAreas) && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete,
                            "objective path " + chapter + "/" + wave + " " + point.name,
                            log
                        );
                    }

                    Check(
                        BeachThreatPlan.Create(chapter, wave).All(k => BeachThreatPlan.Unlock(k) <= chapter),
                        "enemy ability unlocks " + chapter + "/" + wave,
                        log
                    );
                    if (BeachStageCatalog.Get(chapter, wave).Task != BeachTaskKind.None || chapter == 14 && wave == 2)
                    {
                        CheckTaskHud(mission, view, avatar, log);
                    }

                    if (chapter == 22)
                    {
                        director.BeginEncounter(2, 0);
                        var points = Get<List<Transform>>(mission, "taskPoints");
                        if (wave == 1)
                        {
                            avatar.transform.position = points[0].position;
                            Physics.SyncTransforms();
                            Check(mission.HoldInteractionAvailable, "first route control accepts hold", log);
                            mission.SetInteractionHeld(true);
                            CheckTaskHud(mission, view, avatar, log);
                            mission.Tick(2.1f);
                            mission.SetInteractionHeld(false);
                            Check(
                                mission.ClosedEntryLane == 0 && !mission.ObjectiveComplete,
                                "first control removes one pressure direction",
                                log
                            );
                            avatar.transform.position = points[1].position;
                            Physics.SyncTransforms();
                            Check(mission.HoldInteractionAvailable, "second route control accepts hold", log);
                            mission.SetInteractionHeld(true);
                            mission.Tick(2.1f);
                            mission.SetInteractionHeld(false);
                        }
                        else if (wave == 2)
                        {
                            foreach (var point in points)
                            {
                                avatar.transform.position = point.position;
                                mission.Tick(0.1f);
                            }
                        }
                        else
                        {
                            avatar.transform.position = points[0].position;
                            Physics.SyncTransforms();
                            Check(mission.TryInteract(), "extraction must be started", log);
                            CheckTaskHud(mission, view, avatar, log);
                            float integrity = mission.ProtectedFacility.CurrentHealth;
                            BeachChapterMission.BlastObjectives(points[0].position, 4f, 10000f);
                            Check(
                                mission.ProtectedFacility.CurrentHealth == integrity,
                                "player explosives cannot damage active friendly extraction facility",
                                log
                            );
                            mission.Tick(19f);
                            Check(
                                !mission.ObjectiveComplete && points[1].gameObject.activeSelf,
                                "opening exit alone does not complete evacuation",
                                log
                            );
                            avatar.transform.position = points[1].position;
                            Physics.SyncTransforms();
                            mission.Tick(0.1f);
                        }

                        Check(
                            mission.ObjectiveComplete && director.PendingCount == 0 && director.OperationReinforcementsStopped,
                            "task completes without clearing enemies and cancels pending pressure " + wave,
                            log
                        );
                        float before = hp.CurrentHealth;
                        hp.TakeDamage(10000f);
                        mission.Tick(5f);
                        Check(hp.CurrentHealth == before && !hp.IsDead, "success remains safe " + wave, log);
                    }
                    else if (BeachStageCatalog.Get(chapter, wave).Task >= BeachTaskKind.RelayTransfer)
                    {
                        ValidateTask(mission, avatar, view, log);
                    }
                    else if ((chapter == 5 || chapter == 8 || chapter == 25) && wave == 1)
                    {
                        var target = mission.OperationTargets[0];
                        float before = target.CurrentHealth;
                        BeachChapterMission.BlastObjectives(target.BodyBounds.center, 0.5f, 40f);
                        Check(
                            Mathf.Approximately(target.CurrentHealth, before - 40f),
                            "explosives damage actual operation facility " + chapter,
                            log
                        );
                    }

                    mission.End();
                    director.ClearEncounter();
                }
            }

            Check(
                !BeachThreatPlan.Create(21, 2).SequenceEqual(BeachThreatPlan.Create(24, 2)),
                "late chapters use different enemy compositions",
                log
            );
            var ground = new BeachSkillGround();
            NavMeshHit bridge;
            Check(
                NavMesh.SamplePosition(new Vector3(26, -12, -10), out bridge, 3f, NavMesh.AllAreas),
                "actual bridge navigation exists",
                log
            );
            avatar.transform.position = bridge.position;
            Vector3 cast;
            Check(
                ground.TryPlace(avatar.transform, bridge.position + Vector3.forward * 2f, 3f, out cast) && ground.TryFloor(avatar.transform, cast, out cast),
                "actual bridge deck accepts ground deployment",
                log
            );
            return log.Count + " campaign / task / navigation checks passed.\n" + string.Join("\n", log);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
            if (avatar != null)
            {
                UnityEngine.Object.DestroyImmediate(avatar);
            }

            EditorSceneManager.CloseScene(scene, true);
            SceneManager.SetActiveScene(original);
        }
    }

    private static void CheckTaskHud(BeachChapterMission mission, BeachRunUI view, GameObject avatar, List<string> log)
    {
        var chapter = Get<BeachChapterDefinition>(mission, "chapter");
        int wave = Get<int>(mission, "stageWave");
        var run = new BeachRunModel();
        run.Begin(chapter.Id);
        for (int i = 1; i < wave; i++)
        {
            run.ClearWave();
            run.Choose(BeachUpgrade.Movement);
        }

        view.UpdateEncounter(
            run,
            mission.CompactStatus,
            mission.ObjectivePosition,
            mission.HasObjectiveMarker,
            0,
            0,
            false,
            null,
            avatar.transform,
            Quaternion.identity
        );
        var errors = new List<string>();
        int count = 0;
        BeachPhoneUIValidation.InspectTypography(
            Get<TMPro.TextMeshProUGUI>(view, "waveLabel").transform,
            "narrow task heading " + chapter.Id + "/" + wave,
            ref count,
            errors
        );
        BeachPhoneUIValidation.InspectTypography(
            Get<TMPro.TextMeshProUGUI>(view, "encounterLabel").transform,
            "narrow task action " + chapter.Id + "/" + wave,
            ref count,
            errors
        );
        Check(
            errors.Count == 0,
            "task heading and action fit narrow HUD " + chapter.Id + "/" + wave + " " + mission.CompactStatus + " " + string.Join(";", errors),
            log
        );
    }

    private static void ValidateTask(BeachChapterMission mission, GameObject avatar, BeachRunUI view, List<string> log)
    {
        var task = Get<BeachStageDefinition>(mission, "stage").Task;
        var points = Get<List<Transform>>(mission, "taskPoints");
        Action<int> interact = index =>
        {
            mission.SetInteractionHeld(false);
            avatar.transform.position = points[index].position;
            Physics.SyncTransforms();
            bool hold = mission.HoldInteractionAvailable;
            if (hold)
            {
                mission.SetInteractionHeld(true);
            }

            Check(hold || mission.TryInteract(), "task interaction " + task + " node " + index, log);
            CheckTaskHud(mission, view, avatar, log);
        };
        if (task == BeachTaskKind.RelayTransfer)
        {
            for (int i = 0; i < 4; i++)
            {
                interact(i);
                mission.Tick(2.1f);
            }
        }
        else if (task == BeachTaskKind.AlarmReturn)
        {
            interact(0);
            Check(!mission.ObjectiveComplete, "opening cargo starts alarm without clearing task", log);
            avatar.transform.position = points[1].position;
            mission.Tick(0.1f);
        }
        else if (task == BeachTaskKind.LinkedGates)
        {
            interact(0);
            mission.Tick(2.1f);
            mission.Tick(21f);
            Check(Get<int>(mission, "taskIndex") == 0 && !mission.ObjectiveComplete, "expired node link permits retry", log);
            interact(0);
            mission.Tick(2.1f);
            interact(1);
            mission.Tick(2.1f);
        }
        else if (task == BeachTaskKind.LureCrossing)
        {
            interact(0);
            Check(!mission.ObjectiveComplete, "free scene lure does not require unlocked character", log);
            interact(1);
            float before = avatar.GetComponent<Health>().CurrentHealth;
            avatar.GetComponent<Health>().TakeDamage(10000f);
            Check(avatar.GetComponent<Health>().CurrentHealth == before, "final interaction blocks delayed damage in the same frame", log);
            mission.Tick(0.1f);
        }
        else if (task == BeachTaskKind.SupportChoice)
        {
            int chapter = Get<BeachChapterDefinition>(mission, "chapter").Id;
            int wave = Get<int>(mission, "stageWave");
            interact(1);
            Check(!mission.ObjectiveComplete, "choice requires reaching exit", log);
            var checkpoint = new BeachChapterCheckpoint {
                chapter = chapter,
                wave = wave
            };
            mission.CaptureProgress(checkpoint);
            var profile = new BeachProfile();
            profile.PutCheckpoint(checkpoint);
            BeachProfile decoded;
            bool future;
            Check(
                BeachProfileRepository.Decode(BeachProfileRepository.Encode(profile), out decoded, out future) && decoded.FindCheckpoint(chapter).taskRewardChoice == 2,
                "support choice survives actual profile encoding",
                log
            );
            float before = avatar.GetComponent<Health>().CurrentHealth;
            mission.Begin(chapter, wave);
            mission.RestoreProgress(decoded.FindCheckpoint(chapter));
            Check(
                Get<bool>(mission, "taskStarted") && !points[0].gameObject.activeSelf && !points[1].gameObject.activeSelf && points[2].gameObject.activeSelf && avatar.GetComponent<Health>().CurrentHealth == before,
                "resume opens exit without granting support again",
                log
            );
            checkpoint.taskRewardChoice = 3;
            Check(!checkpoint.Valid, "invalid support reward choice is rejected", log);
            avatar.transform.position = points[2].position;
            mission.Tick(0.1f);
        }
        else if (task == BeachTaskKind.TidalFork)
        {
            avatar.transform.position = points[1].position;
            mission.Tick(0.1f);
            Check(!mission.ObjectiveComplete, "alternate tidal bridge joins a shared extraction route", log);
            avatar.transform.position = points[2].position;
            mission.Tick(0.1f);
        }
        else if (task == BeachTaskKind.BeamCircuit)
        {
            var query = new HitscanWeapon();
            var first = points[0].GetComponent<BoxCollider>();
            BeachChapterMission.BlastObjectives(first.bounds.center, 0.5f, 40f);
            Check(
                points[0].GetComponent<Health>().CurrentHealth == 40f && points[1].GetComponent<Health>().CurrentHealth == 80f,
                "explosives damage active circuit while retaining node order",
                log
            );
            Vector3 blastOrigin = first.bounds.center + Vector3.right * (first.bounds.extents.x + 2f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "facility blast obstruction";
            wall.transform.position = Vector3.Lerp(blastOrigin, first.bounds.center, 0.5f) + Vector3.up * 0.25f;
            wall.transform.localScale = new Vector3(0.2f, 4f, 4f);
            Physics.SyncTransforms();
            try
            {
                BeachChapterMission.BlastObjectives(blastOrigin, 4f, 40f);
                Check(points[0].GetComponent<Health>().CurrentHealth == 40f, "wall blocks explosive damage to circuit", log);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(wall);
            }

            foreach (var point in points)
            {
                var body = point.GetComponent<BoxCollider>();
                bool visible = false;
                foreach (var side in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                {
                    Vector3 origin = body.bounds.center + Vector3.Scale(body.bounds.extents + Vector3.one * 1.5f, side);
                    Vector3 delta = body.bounds.center - origin;
                    RaycastHit hit;
                    if (!query.TryGetHit(
                        new Ray(origin, delta.normalized),
                        delta.magnitude + 0.1f,
                        Physics.DefaultRaycastLayers,
                        avatar.transform,
                        out hit
                    ) || hit.collider.GetComponentInParent<Health>() != point.GetComponent<Health>())
                    {
                        continue;
                    }

                    visible = true;
                    for (int shot = 0; shot < 8; shot++)
                    {
                        HitscanWeapon.ApplyDamage(hit, 10f);
                    }

                    break;
                }

                Check(visible && point.GetComponent<Health>().IsDead, "ordinary gun ray destroys connected energy node", log);
            }
        }

        Check(mission.ObjectiveComplete, "distinct task reaches success " + task, log);
    }

    public static string EnemyAndBoss()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var log = new List<string>();
        var fixtures = new List<GameObject>();
        var root = new GameObject("enemy rules fixture");
        var registry = (List<EnemyAI>)typeof(EnemyAI).GetField("activeEnemies", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        try
        {
            var team = new EnemySquadCoordinator(21);
            var enemies = new List<EnemyAI>();
            foreach (var kind in new[] {
                BeachEnemyKind.Shooter,
                BeachEnemyKind.Shield,
                BeachEnemyKind.Healer,
                BeachEnemyKind.Charge,
                BeachEnemyKind.Scout,
                BeachEnemyKind.Leaper
            })
            {
                var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/" + kind + ".prefab"));
                fixtures.Add(go);
                foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>())
                {
                    behaviour.enabled = false;
                }

                go.GetComponent<NavMeshAgent>().enabled = false;
                var ai = go.GetComponent<EnemyAI>();
                typeof(EnemyAI).GetMethod("Awake", Hidden).Invoke(ai, null);
                go.GetComponent<Health>().ResetHealth();
                registry.Add(ai);
                ai.ConfigureChapterPressure(21);
                team.Register(ai);
                enemies.Add(ai);
            }

            Check(
                enemies[1].TacticalRole == EnemyTactics.Role.Sentinel && enemies[3].TacticalRole == EnemyTactics.Role.Flanker && enemies[5].TacticalRole == EnemyTactics.Role.Flanker,
                "types assign cover and flank responsibilities",
                log
            );
            var armor = enemies[1].GetComponent<BeachEnemyArchetype>();
            armor.BreakShield(6f);
            Check(
                armor.DirectDamageFactor(enemies[1].transform.position + enemies[1].transform.forward) == 1f,
                "explosives open a genuine armored-guard damage window",
                log
            );
            Vector3 observation = new Vector3(5, 0, 7);
            team.ReportSight(enemies[4], root.transform, observation, 10f);
            Vector3 known;
            Check(
                team.TryKnown(root.transform, 14f, out known) && known == observation && !team.TryKnown(root.transform, 16f, out known),
                "shared observation expires without precise hidden tracking",
                log
            );
            Check(
                team.TrySpecial(enemies[3], 10f, 2f) && !team.TrySpecial(enemies[5], 11f, 2f) && team.TrySpecial(enemies[5], 13f, 2f),
                "squad high-threat attacks are serialized",
                log
            );
            team.MemberDied(enemies[4], 20f);
            Check(!team.Coordinated(21f) && team.Coordinated(27f), "signal leader death disrupts coordination temporarily", log);
            var director = root.AddComponent<EnemyDirector>();
            director.SetStage(4, 1);
            Check(
                !director.CanDeployPrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/Scout.prefab")),
                "final prefab unlock is enforced",
                log
            );
            director.SetStage(21, 1);
            var owned = Get<List<GameObject>>(director, "ownedEnemies");
            for (int i = 0; i < 4; i++)
            {
                var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/Shooter.prefab"));
                fixtures.Add(go);
                go.GetComponent<Health>().ResetHealth();
                owned.Add(go);
            }

            Check(
                !director.CanDeployPrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/Shooter.prefab")),
                "final prefab population cap cannot be bypassed",
                log
            );
            owned.Clear();
            var status = enemies[3].gameObject.AddComponent<BeachEnemyStatus>();
            typeof(BeachEnemyStatus).GetMethod("Awake", Hidden).Invoke(status, null);
            var agent = enemies[3].GetComponent<NavMeshAgent>();
            status.SetBaseMovementSpeed(14f);
            status.Freeze(2f, false);
            status.SetBaseMovementSpeed(5f);
            Check(
                Mathf.Approximately(agent.speed, 2.5f) && Mathf.Approximately(status.BaseMovementSpeed, 5f),
                "charge interruption preserves slow and original movement speed",
                log
            );
            Check(
                !BeachBossController.WindHits(Vector3.zero, Vector3.zero, Vector3.right, 0f) && BeachBossController.WindHits(Vector3.right * 6f, Vector3.zero, Vector3.right, 0f) && !BeachBossController.WindHits(Vector3.forward * 3f, Vector3.zero, Vector3.right, 0f),
                "wind warning strip and safe gap match damage geometry",
                log
            );
            var signatures = new HashSet<string>();
            foreach (int chapter in new[] { 4, 10, 15, 20, 24, 25 })
            {
                var bossRoot = new GameObject("boss variant " + chapter);
                fixtures.Add(bossRoot);
                bossRoot.AddComponent<Health>();
                var boss = bossRoot.AddComponent<BeachBossController>();
                boss.Configure(BeachChapterCatalog.Get(chapter).BossTier, root.transform, null, null, chapter);
                Check(signatures.Add(boss.AttackVariant), "unique boss behavior " + chapter + " " + boss.AttackVariant, log);
            }

            var targetBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fixtures.Add(targetBody);
            targetBody.transform.position = new Vector3(3000, 0, 0);
            var targetHealth = targetBody.AddComponent<Health>();
            targetHealth.SetEncounterMaxHealth(100f);
            var stormRoot = new GameObject("locked wind attack fixture");
            fixtures.Add(stormRoot);
            stormRoot.transform.position = new Vector3(3000, 0, -6);
            stormRoot.AddComponent<Health>();
            var storm = stormRoot.AddComponent<BeachBossController>();
            storm.enabled = false;
            storm.Configure(2, targetBody.transform, null, null, 15);
            var occluder = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fixtures.Add(occluder);
            occluder.transform.position = new Vector3(3000, 1, -3);
            occluder.transform.localScale = new Vector3(4, 4, 1);
            Physics.SyncTransforms();
            float clock = Time.time + 10f;
            storm.TickEncounter(clock, 0.1f);
            Check(!storm.Telegraphing, "boss cannot lock a hidden player's precise position through a wall", log);
            occluder.SetActive(false);
            Physics.SyncTransforms();
            storm.TickEncounter(clock + 0.1f, 0.1f);
            Check(storm.Telegraphing, "visible target starts telegraphed wind attack", log);
            targetBody.transform.position += Vector3.right * 6f;
            Physics.SyncTransforms();
            storm.TickEncounter(clock + 2f, 1.9f);
            Check(targetHealth.CurrentHealth == 82f, "wind attack retains original lock after target moves", log);
            var profile = new BeachProfile();
            profile.PutCheckpoint(new BeachChapterCheckpoint { chapter = 25, wave = 2, finalBossHealth = 430f, operationCampaign = 4 });
            BeachProfile restored;
            bool future;
            Check(
                BeachProfileRepository.Decode(BeachProfileRepository.Encode(profile), out restored, out future) && restored.FindCheckpoint(25).finalBossHealth == 430f && restored.FindCheckpoint(25).operationCampaign == 4,
                "final-boss exact health and facility decisions survive real profile encoding",
                log
            );
            var mission = root.AddComponent<BeachChapterMission>();
            mission.ResetOperationCampaign(25, restored.FindCheckpoint(25));
            Check(Get<float>(mission, "restoredBossHealth") == 430f, "decoded final-boss checkpoint feeds actual spawn restoration", log);
            return log.Count + " enemy / boss / save checks passed.\n" + string.Join("\n", log);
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
                        registry.Remove(ai);
                    }

                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
