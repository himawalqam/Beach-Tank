using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

/// <summary>
/// Actual scene physics/navigation and shared Animator sampling, entirely in Edit Mode.
/// </summary>
public static class BeachAsianTownValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;
    private static readonly List<string> failures = new List<string>();

    private static void Check(bool value, string label)
    {
        checks++;
        if (!value)
        {
            failures.Add(label);
        }
    }

    private static void Guard()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        checks = 0;
        failures.Clear();
    }

    private static T Field<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Hidden).SetValue(owner, value);

    private static void Call(object owner, string name) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, null);

    private static string[] Finish(string info) => new[] {
        checks + " checks; failures=" + failures.Count + "; no Play Mode",
        info
    }.Concat(failures).ToArray();

    private static Vector3 Ground(float x, float z) => new Vector3(x, BeachAsianTownSetup.Height(x, z) + 0.08f, z);

    public static string[] Map()
    {
        Guard();
        var scene = SceneManager.GetActiveScene();
        Check(scene.path == "Assets/Scenes/SampleScene.unity", "Correct game scene");
        var root = scene.GetRootGameObjects().Single(g => g.name == BeachAsianTownSetup.RootName);
        var layout = root.GetComponent<BeachTownLayout>();
        var zone = UnityEngine.Object.FindObjectOfType<WaterRefugeZone>();
        var arena = UnityEngine.Object.FindObjectOfType<ArenaBoundary>();
        Check(
            !scene.GetRootGameObjects().Single(g => g.name == "Legacy Environment · preserved and disabled").activeSelf,
            "Old environment disabled and preserved"
        );
        foreach (var type in new[] {
            typeof(PlayerController),
            typeof(PlayerCombat),
            typeof(PlayerAnimation),
            typeof(CameraFollow),
            typeof(EnemyDirector),
            typeof(BeachRunController),
            typeof(BeachChapterMission),
            typeof(ObjectPoolManager)
        })
        {
            Check(
                scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren(type)).Count() == 1,
                "Retained exactly one " + type.Name
            );
        }

        foreach (var g in root.GetComponentsInChildren<Transform>())
        {
            Check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g.gameObject) == 0, "No missing script " + g.name);
        }

        var nav = UnityEngine.Object.FindObjectOfType<NavMeshSurface>();
        Check(
            nav.navMeshData != null && AssetDatabase.GetAssetPath(nav.navMeshData) == BeachAsianTownSetup.Folder + "TownNavMesh.asset" && nav.useGeometry == NavMeshCollectGeometry.PhysicsColliders,
            "Persisted collider-based NavMesh"
        );
        var terrain = root.GetComponentInChildren<Terrain>();
        var data = terrain.terrainData;
        foreach (var l in data.terrainLayers)
        {
            Check(l.diffuseRemapMax.w == 0 && l.normalMapTexture == null && l.metallic == 0, "Dry, low-specular terrain " + l.name);
        }

        foreach (var p in new[] {
            new Vector2(27, -77),
            new Vector2(27, -53),
            new Vector2(29, 21),
            new Vector2(56, 62)
        })
        {
            int x = Mathf.RoundToInt((p.x + 73.2f) / 200 * (data.alphamapWidth - 1));
            int z = Mathf.RoundToInt((p.y + 100) / 200 * (data.alphamapHeight - 1));
            var a = data.GetAlphamaps(x, z, 1, 1);
            Check(p.y < 0 ? a[0, 0, 1] > 0.8f : a[0, 0, 2] > 0.6f, "Persistent road/courtyard paint " + p);
        }

        Vector3 start;
        Sample(Ground(27, -77), "Arrival", out start);
        foreach (var region in layout.Regions)
        {
            Vector3 center;
            Sample(region.center, region.title, out center);
            Path(start, center, "Arrival → " + region.title);
            foreach (var point in region.objectivePoints)
            {
                Vector3 target;
                Sample(point, region.title + " goal " + point, out target);
                Path(center, target, "Objective reachable " + point);
                Clear(root, target, "Objective clearance " + point);
                Check(zone.IsDryGround(target), "Dry objective " + point);
            }

            foreach (var gate in region.gates)
            {
                Vector3 target;
                Sample(gate.transform.position, gate.title, out target);
                Path(center, target, "Gate route " + gate.title);
                Clear(root, target, "Gate clearance " + gate.title);
                Check(zone.IsDryGround(target) && arena.Contains(target, 2), "Valid gate habitat " + gate.title);
            }
        }

        foreach (var gate in root.GetComponentsInChildren<BeachSpawnGate>().Where(g => g.water))
        {
            NavMeshHit h;
            Check(
                NavMesh.SamplePosition(gate.transform.position, out h, 1, NavMesh.AllAreas) && zone.IsWaterGround(h.position),
                "Sea gate below water on mesh " + gate.title
            );
        }
        // Check each alternate lane independently; a global complete path can hide a blocked shortcut.
        var routes = new[] {
            new[] {
                Ground(27, -62),
                Ground(10, -53),
                Ground(10, -40),
                Ground(16, -24),
                Ground(26, -18)
            },
            new[] {
                Ground(27, -62),
                Ground(42, -53),
                Ground(48, -35),
                Ground(64, -23),
                Ground(77, 0),
                Ground(64, 16),
                Ground(42, 30)
            },
            new[] {
                Ground(26, -20),
                new Vector3(26, -10.05f, -10),
                Ground(26, 0),
                Ground(26, 12),
                Ground(29, 23)
            },
            new[] {
                Ground(56, 45),
                Ground(70, 54),
                Ground(70, 68),
                Ground(56, 77),
                Ground(42, 68),
                Ground(43, 55),
                Ground(56, 45)
            }
        };
        for (int r = 0; r < routes.Length; r++)
        {
            for (int i = 1; i < routes[r].Length; i++)
            {
                Vector3 a;
                Vector3 b;
                Sample(routes[r][i - 1], "Route " + r + "/" + (i - 1), out a);
                Sample(routes[r][i], "Route " + r + "/" + i, out b);
                Path(a, b, "Local route " + r + " segment " + i);
                Clear(root, b, "Local route clearance " + r + "/" + i);
            }
        }

        var escort = AssetDatabase.LoadAssetAtPath<BeachEscortRoutes>(BeachAsianTownSetup.Folder + "TownEscortRoutes.asset");
        foreach (var route in escort.Entries)
        {
            for (int i = 0; i < route.shorePoints.Length; i++)
            {
                Vector3 target;
                Sample(route.shorePoints[i], "Escort " + route.chapter + "/" + i, out target);
                Clear(root, target, "Shore path clearance " + i);
                Path(start, target, "Escort connected " + i);
                Check(
                    zone.IsDryGround(target) && zone.IsWaterGround(route.waterPoints[i] - Vector3.up * 3.1f),
                    "Escort land/water separation " + i
                );
                var d = target - route.waterPoints[i];
                d.y = 0;
                Check(d.magnitude < 19, "Escort proximity " + i);
            }
        }

        foreach (var collider in root.GetComponentsInChildren<MeshCollider>().Where(c => c.enabled))
        {
            Check(!collider.convex, "No expensive convex static mesh " + collider.name);
        }

        foreach (var box in root.GetComponentsInChildren<BoxCollider>())
        {
            RaycastHit h;
            Check(
                box.Raycast(
                    new Ray(box.bounds.center + Vector3.left * (box.bounds.extents.x + 2), Vector3.right),
                    out h,
                    box.bounds.size.x + 4
                ),
                "Building blocks horizontal fire " + box.name
            );
            Check(
                box.GetComponentsInChildren<Collider>().Count(c => c.enabled) == 1,
                "One building shell; no duplicate native roof collider " + box.name
            );
        }

        var triangles = root.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh != null).Sum(m => (long)m.sharedMesh.triangles.Length / 3);
        var renders = root.GetComponentsInChildren<Renderer>();
        var materials = renders.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().Count();
        return Finish("Town renderers=" + renders.Length + ", source-mesh triangles=" + triangles + ", materials=" + materials + ", active colliders=" + root.GetComponentsInChildren<Collider>().Count(c => c.enabled) + ", particles=" + root.GetComponentsInChildren<ParticleSystem>().Length + ". Terrain triangles/runtime enemies excluded.");
    }

    private static bool Sample(Vector3 point, string label, out Vector3 sampled)
    {
        NavMeshHit h;
        bool found = NavMesh.SamplePosition(point, out h, 0.75f, NavMesh.AllAreas);
        sampled = found ? h.position : point;
        Check(found && Vector3.Distance(sampled, point) < 0.75f, "NavMesh point " + label + " projected=" + sampled);
        return found;
    }

    private static void Path(Vector3 a, Vector3 b, string label)
    {
        var path = new NavMeshPath();
        bool ok = NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        Check(ok, label);
        if (ok)
        {
            var zone = UnityEngine.Object.FindObjectOfType<WaterRefugeZone>();
            var arena = UnityEngine.Object.FindObjectOfType<ArenaBoundary>();
            var director = UnityEngine.Object.FindObjectOfType<EnemyDirector>();
            var prefabs = new SerializedObject(director).FindProperty("enemyPrefabs");
            var habitat = Enumerable.Range(0, prefabs.arraySize).Select(i => ((GameObject)prefabs.GetArrayElementAtIndex(i).objectReferenceValue).GetComponent<EnemyHabitat>()).First(h => !h.IsWater);
            Check(habitat.AllowsPath(path, zone, arena), "Entire enemy route stays dry " + label);
        }
    }

    public static string[] SpawnsAndCamera()
    {
        Guard();
        var town = UnityEngine.Object.FindObjectOfType<BeachTownLayout>();
        var source = UnityEngine.Object.FindObjectOfType<EnemyDirector>();
        var root = town.gameObject;
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        new GameObject("Spawn fixture camera", typeof(Camera)).GetComponent<Camera>().enabled = false;
        new GameObject("Spawn fixture light", typeof(Light)).GetComponent<Light>().type = LightType.Directional;
        var actor = new GameObject("Spawn selection probe");
        var copy = new GameObject("Copied director config probe").AddComponent<EnemyDirector>();
        EditorUtility.CopySerialized(source, copy);
        try
        {
            Set(copy, "entryGates", root.GetComponentsInChildren<BeachSpawnGate>().OrderBy(g => g.title).ToArray());
            Set(copy, "playerTransform", actor.transform);
            Set(copy, "townLayout", town);
            var select = typeof(EnemyDirector).GetMethod("SelectGate", Hidden);
            for (int chapter = 1; chapter <= 25; chapter++)
            {
                for (int wave = 1; wave <= 3; wave++)
                {
                    Set(copy, "chapter", chapter);
                    Set(copy, "stageWave", wave);
                    Set(copy, "pendingBoss", false);
                    foreach (var position in new[] {
                        Ground(27, -77),
                        town.Stage(wave).center
                    })
                    {
                        actor.transform.position = position;
                        var gate = (BeachSpawnGate)select.Invoke(copy, new object[] { false });
                        Check(
                            gate != null && town.AllowsGate(gate, wave, false) && Vector3.Distance(position, gate.transform.position) >= 14,
                            "Region spawn lane at safe distance " + chapter + "/" + wave
                        );
                    }
                }
            }

            Set(copy, "stageWave", 3);
            Set(copy, "pendingBoss", true);
            var bosses = root.GetComponentsInChildren<BeachSpawnGate>().Where(g => g.title.StartsWith("Boss")).ToArray();
            Check(bosses.Length == 2, "Two clear boss pads prevent spawn camping from stalling encounter");
            foreach (var blocked in bosses)
            {
                actor.transform.position = blocked.transform.position;
                var selected = (BeachSpawnGate)select.Invoke(copy, new object[] { false });
                Check(
                    selected != null && selected != blocked && Vector3.Distance(selected.transform.position, actor.transform.position) > 9,
                    "Boss can arrive if a pad is occupied"
                );
                Vector3 pos;
                Sample(selected.transform.position, selected.title, out pos);
                Clear(root, pos, "Boss pad clearance");
            }

            foreach (var prefab in Field<GameObject[]>(source, "enemyPrefabs").Concat(Field<GameObject[]>(source, "bossPrefabs")))
            {
                Check(
                    prefab.GetComponent<NavMeshAgent>().autoTraverseOffMeshLink,
                    "Enemy traverses short bridge approach links " + prefab.name
                );
            }

            var follow = UnityEngine.Object.FindObjectOfType<CameraFollow>();
            var collision = typeof(CameraFollow).GetMethod("CheckCameraCollision", Hidden);
            float smallest = 8;
            foreach (var point in new[] {
                Ground(56, 62),
                Ground(56, 52),
                Ground(46, 62),
                Ground(66, 62),
                Ground(56, 72)
            })
            {
                for (int i = 0; i < 8; i++)
                {
                    var target = point + Vector3.up * 1.5f;
                    var desired = target + Quaternion.Euler(15, i * 45, 0) * new Vector3(0.8f, 0, -6) + Vector3.up * 1.2f;
                    var safe = (Vector3)collision.Invoke(follow, new object[] { target, desired });
                    float d = Vector3.Distance(target, safe);
                    smallest = Mathf.Min(d, smallest);
                    Check(d > 3.5f, "Boss camera orbit retains space " + point + " yaw=" + i * 45 + " distance=" + d);
                }
            }

            return Finish("Actual gate-selection method for 25 chapters / 3 waves / entry and destination. Boss occupied-pad fallback; 40 existing-camera collision probes; minimum orbit distance=" + smallest + "m.");
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void Clear(GameObject root, Vector3 point, string label)
    {
        var blockers = Physics.OverlapCapsule(
            point + Vector3.up * 0.38f,
            point + Vector3.up * 1.48f,
            0.3f,
            ~0,
            QueryTriggerInteraction.Ignore
        ).Where(c => c.transform.IsChildOf(root.transform) && !(c is TerrainCollider)).ToArray();
        Check(blockers.Length == 0, label + " blockers=" + string.Join(",", blockers.Select(c => c.name)));
    }

    public static string[] Traversal()
    {
        Guard();
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var camera = new GameObject("Traversal fixture camera", typeof(Camera));
            camera.GetComponent<Camera>().enabled = false;
            new GameObject("Traversal fixture light", typeof(Light)).GetComponent<Light>().type = LightType.Directional;
            var actor = new GameObject("Actual player-sized collision probe", typeof(CharacterController));
            var cc = actor.GetComponent<CharacterController>();
            cc.radius = 0.3f;
            cc.height = 1.8f;
            cc.center = new Vector3(0, 0.97f, 0);
            cc.stepOffset = 0.18f;
            cc.slopeLimit = 45;
            foreach (float x in new[] { 26f, 77f })
            {
                cc.enabled = false;
                actor.transform.position = Ground(x, -24) + Vector3.up * 0.15f;
                cc.enabled = true;
                Physics.SyncTransforms();
                float worst = 0;
                for (int i = 0; i < 650; i++)
                {
                    float before = actor.transform.position.z;
                    cc.Move(new Vector3(0, -0.035f, 0.07f));
                    worst = Mathf.Max(worst, 0.07f - (actor.transform.position.z - before));
                    if (actor.transform.position.z > 15) break;
                }

                Check(
                    actor.transform.position.z > 14.5f,
                    "CharacterController traverses bridge/stairs x=" + x + " final=" + actor.transform.position + " largest loss=" + worst
                );
                Check(actor.transform.position.y > -10.2f, "Probe remains above the final walking surface x=" + x);
            }

            return Finish("radius .3 / height 1.8 / step .18 / slope 45; real CharacterController.Move and scene colliders");
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    public static string[] Heads()
    {
        Guard();
        float maxHead = 0;
        float maxGrip = 0;
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            new GameObject("Head sample camera", typeof(Camera)).GetComponent<Camera>().enabled = false;
            new GameObject("Head sample light", typeof(Light)).GetComponent<Light>().type = LightType.Directional;
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/PlayerGameplay.controller");
            Check(
                !c.layers[1].avatarMask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Head) && c.layers[1].iKPass,
                "Combat does not own Head/Neck; hand IK retained"
            );
            Check(AssetDatabase.LoadAssetAtPath<AvatarMask>("Assets/UpperBodyMask.mask") != null, "Original mask preserved");
            int[] muscles = Enumerable.Range(0, HumanTrait.MuscleCount).Where(i => HumanTrait.MuscleName[i].StartsWith("Head") || HumanTrait.MuscleName[i].StartsWith("Neck")).ToArray();
            foreach (var source in BeachUserCharactersSetup.Sources)
            {
                var actor = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BeachUserCharactersSetup.Output + "User_" + source.slug + "_Player.prefab"));
                try
                {
                    actor.transform.position = Vector3.zero;
                    var a = actor.GetComponent<Animator>();
                    var rig = actor.GetComponent<PlayerWeaponPose>();
                    var combat = actor.GetComponent<PlayerCombat>();
                    actor.GetComponent<Health>().ResetHealth();
                    Call(combat, "Awake");
                    Call(actor.GetComponent<PlayerAnimation>(), "Awake");
                    Call(actor.GetComponent<PlayerController>(), "Awake");
                    a.Rebind();
                    a.Update(0);
                    using (var handler = new HumanPoseHandler(a.avatar, actor.transform))
                    {
                        foreach (var locomotion in new[] { "Idle_Guard_AR", "WalkFront_Shoot_AR", "Run_guard_AR", "Jump", "Fall", "Idle_Ducking_AR" })
                        {
                            foreach (var upper in new[] { "Idle_Shoot_Ar", "Shoot_Autoshot_AR", "Reload" })
                            {
                                foreach (float time in new[] { 0.2f, 0.5f, 0.8f })
                                {
                                    Set(combat, "<IsReloading>k__BackingField", upper == "Reload");
                                    rig.StepPose(1);
                                    a.Play(locomotion, 0, time);
                                    a.SetLayerWeight(1, 0);
                                    a.Update(0);
                                    var basis = new HumanPose();
                                    handler.GetHumanPose(ref basis);
                                    a.Play(locomotion, 0, time);
                                    a.Play(upper, 1, time);
                                    a.SetLayerWeight(1, 1);
                                    a.Update(0);
                                    var combined = new HumanPose();
                                    handler.GetHumanPose(ref combined);
                                    float error = muscles.Max(i => Mathf.Abs(basis.muscles[i] - combined.muscles[i]));
                                    maxHead = Mathf.Max(maxHead, error);
                                    Check(
                                        error < 0.002f,
                                        "Base owns head " + source.slug + "/" + locomotion + "/" + upper + " t=" + time + " error=" + error
                                    );
                                    if (upper != "Reload")
                                    {
                                        float grip = Vector3.Distance(a.GetBoneTransform(HumanBodyBones.LeftHand).position, rig.LeftHandGrip.position);
                                        maxGrip = Mathf.Max(maxGrip, grip);
                                        Check(
                                            grip < 0.005f,
                                            "Foregrip retained " + source.slug + "/" + locomotion + "/" + upper + " error=" + grip
                                        );
                                    }
                                }
                            }
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }

            return Finish("11 supplied Humanoids × 6 base states × Aim/Fire/Reload × 3 times. Max head/neck muscle difference=" + maxHead + "; max left wrist error=" + maxGrip + "m.");
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    public static string[] Missions()
    {
        Guard();
        var original = SceneManager.GetActiveScene();
        var source = original.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BeachChapterMission>()).Single();
        var playerSource = UnityEngine.Object.FindObjectOfType<PlayerController>();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            new GameObject("Mission fixture camera", typeof(Camera)).GetComponent<Camera>().enabled = false;
            new GameObject("Mission fixture light", typeof(Light)).GetComponent<Light>().type = LightType.Directional;
            var actor = UnityEngine.Object.Instantiate(playerSource.gameObject);
            actor.GetComponent<Health>().ResetHealth();
            var mission = new GameObject("Town mission fixture").AddComponent<BeachChapterMission>();
            EditorUtility.CopySerialized(source, mission);
            mission.Configure(null, actor.transform, actor.GetComponent<Health>(), actor.GetComponent<PlayerWaterRefuge>());
            var town = Field<BeachTownLayout>(source, "townLayout");
            var zone = actor.GetComponent<PlayerWaterRefuge>().WaterZone;
            var map = GameObject.Find(BeachAsianTownSetup.RootName);
            for (int chapter = 1; chapter <= 25; chapter++)
            {
                for (int wave = 1; wave <= 3; wave++)
                {
                    actor.transform.position = Ground(27, -77);
                    mission.Begin(chapter, wave);
                    Check(string.IsNullOrEmpty(mission.FailureReason), "Mission resources " + chapter + "/" + wave);
                    Check(
                        !string.IsNullOrEmpty(mission.ObjectiveStatus) && mission.HasObjectiveMarker,
                        "Visible destination at entry " + chapter + "/" + wave
                    );
                    foreach (var item in Field<List<GameObject>>(mission, "objectiveObjects"))
                    {
                        Vector3 p = item.transform.position;
                        NavMeshHit h;
                        Check(
                            NavMesh.SamplePosition(p, out h, 0.75f, NavMesh.AllAreas) && zone.IsDryGround(h.position),
                            "Dry accessible mission prop " + chapter + "/" + wave + " " + item.name
                        );
                        Clear(map, p, "Mission prop not in building " + chapter + "/" + wave);
                    }

                    var type = BeachStageCatalog.Get(chapter, wave).Mission;
                    if (type == BeachMissionType.Eliminate)
                    {
                        Check(!mission.ObjectiveComplete, "Clear requires visiting region " + chapter + "/" + wave);
                        actor.transform.position = town.Stage(wave).center;
                        mission.Tick(0.1f);
                        Check(mission.ObjectiveComplete, "Clear unlocks after arrival " + chapter + "/" + wave);
                    }

                    if (type == BeachMissionType.Survive || type == BeachMissionType.Defend)
                    {
                        mission.Tick(1);
                        Check(Field<float>(mission, "objectiveClock") == 0, "No timed progress at entry " + chapter + "/" + wave);
                        actor.transform.position = town.Stage(wave).center;
                        mission.Tick(1);
                        Check(Field<float>(mission, "objectiveClock") == 1, "Timed progress after arrival " + chapter + "/" + wave);
                    }

                    mission.End();
                }
            }

            return Finish("All 75 existing mission definitions instantiated on the authored map; resources/beacons/collider clearance/arrival progression. No PlayerPrefs or save writes.");
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    public static string[] Preservation()
    {
        Guard();
        var open = typeof(EditorSceneManager).GetMethods(BindingFlags.Static | BindingFlags.NonPublic).Single(m => m.Name == "OpenPreviewScene" && m.GetParameters().Length == 1);
        Scene before = default(Scene);
        Scene after = default(Scene);
        BeachTouchHitArea.SuspendEditorRefresh = true;
        try
        {
            before = (Scene)open.Invoke(
                null,
                new object[] { System.IO.Path.GetFullPath(".utmp/asian-town/59dd214-before/SampleScene.unity") });
            after = (Scene)open.Invoke(null, new object[] { System.IO.Path.GetFullPath("Assets/Scenes/SampleScene.unity") });
            var oldRects = before.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RectTransform>(true)).ToDictionary(r => GlobalObjectId.GetGlobalObjectIdSlow(r).targetObjectId);
            var newRects = after.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<RectTransform>(true)).ToDictionary(r => GlobalObjectId.GetGlobalObjectIdSlow(r).targetObjectId);
            Check(oldRects.Count == newRects.Count, "UI element count unchanged");
            foreach (var pair in oldRects)
            {
                RectTransform current;
                if (!newRects.TryGetValue(pair.Key, out current))
                {
                    Check(false, "Retained UI element " + pair.Value.name);
                    continue;
                }

                var old = pair.Value;
                Check(
                    current.anchorMin == old.anchorMin && current.anchorMax == old.anchorMax && current.pivot == old.pivot && current.sizeDelta == old.sizeDelta && current.anchoredPosition3D == old.anchoredPosition3D && current.localScale == old.localScale && Quaternion.Angle(current.localRotation, old.localRotation) < 0.001f,
                    "Accepted UI geometry retained " + old.name
                );
            }

            var oldGraphics = before.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)).ToDictionary(g => GlobalObjectId.GetGlobalObjectIdSlow(g).targetObjectId, g => g.raycastPadding);
            foreach (var g in after.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)))
            {
                Check(
                    oldGraphics.ContainsKey(GlobalObjectId.GetGlobalObjectIdSlow(g).targetObjectId) && oldGraphics[GlobalObjectId.GetGlobalObjectIdSlow(g).targetObjectId] == g.raycastPadding,
                    "Touch padding retained " + g.name
                );
            }

            var newIDs = new HashSet<ulong>(after.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => GlobalObjectId.GetGlobalObjectIdSlow(t.gameObject).targetObjectId));
            foreach (var go in before.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
            {
                Check(
                    newIDs.Contains(GlobalObjectId.GetGlobalObjectIdSlow(go.gameObject).targetObjectId),
                    "Original object retained " + go.name
                );
            }

            foreach (var t in after.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
            {
                Check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0, "No scene missing scripts " + t.name);
            }

            return Finish(oldRects.Count + " saved UI rectangles and " + oldGraphics.Count + " touch graphics unchanged; all original scene GameObject IDs retained.");
        }
        finally
        {
            if (before.IsValid())
            {
                EditorSceneManager.ClosePreviewScene(before);
            }

            if (after.IsValid())
            {
                EditorSceneManager.ClosePreviewScene(after);
            }

            BeachTouchHitArea.SuspendEditorRefresh = false;
        }
    }
}
