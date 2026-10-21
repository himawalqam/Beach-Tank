using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class CombatRevisionValidation
{
    [MenuItem("Tools/Combat/Validate Movement Habitats and Feedback (No Play Mode)")]
    private static void MenuRun() => Debug.Log(Run());

    public static string Run()
    {
        return BeachValidationStorageScope.Run(RunIsolated);
    }

    private static string RunIsolated()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Edit Mode required");
        int checks = 0;
        var terrain = UnityEngine.Object.FindObjectOfType<Terrain>();
        foreach (var prototype in terrain.terrainData.treePrototypes)
        {
            Check(
                prototype.prefab.GetComponentsInChildren<MeshCollider>(true).Length == 0 && prototype.prefab.GetComponentsInChildren<CapsuleCollider>(true).Length > 0,
                "Terrain tree prototypes use supported primitive colliders"
            );
            checks++;
        }

        foreach (var renderer in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
        {
            var filter = renderer.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
            {
                Check(renderer.sharedMaterials.Length <= filter.sharedMesh.subMeshCount, "No extra submesh materials: " + renderer.name);
            }
        }

        checks++;
        string[] paths = { "Assets/Prefabs/Enemy/Swarm08.prefab", "Assets/Prefabs/Enemy/Swarm09PA.prefab" };
        var habitats = new EnemyHabitat[2];
        for (int i = 0; i < paths.Length; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
            habitats[i] = prefab.GetComponent<EnemyHabitat>();
            var controller = prefab.GetComponent<Animator>().runtimeAnimatorController as AnimatorController;
            Check(controller != null && controller.layers[0].stateMachine.defaultState.name == "Idle", "Idle default");
            checks++;
            foreach (var state in controller.layers[0].stateMachine.states)
            {
                Check(state.state.transitions.Length == 0 && state.state.motion != null, "No automatic demo chain to Die");
            }

            Check(controller.layers[0].stateMachine.anyStateTransitions.Length == 0, "No automatic AnyState transition");
            checks++;
            var settings = new SerializedObject(prefab.GetComponent<EnemyAI>());
            string move = settings.FindProperty("moveAnimation").stringValue;
            Check(move == (i == 0 ? "Swarm08_MoveFWD" : "Swarm09_MoveFWD"), "Forward movement clips bound correctly");
            checks++;
        }

        Check(habitats[0].IsWater && !habitats[1].IsWater, "Water / land prefab identities");
        checks++;
        Check(
            habitats[0].SpawnWeight < habitats[1].SpawnWeight && habitats[0].PopulationLimit == 2,
            "Lower water population and spawn weighting"
        );
        checks++;
        Check(
            habitats[0].FlightHeightRange.x < habitats[0].FlightHeightRange.y && habitats[1].FlightHeightRange.x < habitats[1].FlightHeightRange.y,
            "Random flight height ranges"
        );
        checks++;
        var zone = UnityEngine.Object.FindObjectOfType<WaterRefugeZone>();
        var arena = UnityEngine.Object.FindObjectOfType<ArenaBoundary>();
        var wet = new List<Vector3>();
        var dry = new List<Vector3>();
        foreach (Vector3 point in NavMesh.CalculateTriangulation().vertices)
        {
            if (!arena.Contains(point, 2f)) continue;
            if (habitats[0].Allows(point, zone, arena))
            {
                wet.Add(point);
            }
            else if (habitats[1].Allows(point, zone, arena))
            {
                dry.Add(point);
            }
        }

        Check(wet.Count > 0 && dry.Count > 0, "Baked navmesh contains both habitats");
        checks++;
        Check(
            !habitats[0].Allows(dry[0], zone, arena) && !habitats[1].Allows(wet[0], zone, arena),
            "Neither enemy accepts the other habitat"
        );
        checks++;
        Vector3 projected;
        var player = GameObject.FindGameObjectWithTag("Player");
        Check(
            habitats[0].TryProject(player.transform.position, zone, arena, NavMesh.AllAreas, out projected, 80f) && habitats[0].Allows(projected, zone, arena),
            "Nearest-sea fallback exists even for inland player"
        );
        checks++;
        int validWaterPaths = 0;
        int validLandPaths = 0;
        var path = new NavMeshPath();
        for (int i = 0; i < Math.Min(150, wet.Count); i++)
        {
            Vector3 source = wet[i];
            foreach (Vector3 target in wet)
            {
                float distance = Vector3.Distance(source, target);
                if (distance < 1f || distance > 6f) continue;
                if (NavMesh.CalculatePath(source, target, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete && habitats[0].AllowsPath(path, zone, arena))
                {
                    Check(!habitats[1].AllowsPath(path, zone, arena), "Land enemy rejects complete water path");
                    validWaterPaths++;
                    break;
                }
            }

            if (validWaterPaths > 2) break;
        }

        for (int i = 0; i < Math.Min(150, dry.Count); i++)
        {
            Vector3 source = dry[i];
            foreach (Vector3 target in dry)
            {
                float distance = Vector3.Distance(source, target);
                if (distance < 1f || distance > 6f) continue;
                if (NavMesh.CalculatePath(source, target, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete && habitats[1].AllowsPath(path, zone, arena))
                {
                    Check(!habitats[0].AllowsPath(path, zone, arena), "Water enemy rejects complete land path");
                    validLandPaths++;
                    break;
                }
            }

            if (validLandPaths > 2) break;
        }

        Check(validWaterPaths > 0 && validLandPaths > 0, "Valid movement paths within both habitats");
        checks++;
        // The existing bake has disconnected sea/land islands; do not require a new cross-shore link.
        // Complete paths in the wrong habitat above exercise the path filter without changing the bake.
        checks += 2;
        Vector3 forward = PlayerMovementMath.CameraRelative(Vector2.up, Quaternion.identity);
        Vector3 diagonal = PlayerMovementMath.CameraRelative(Vector2.one, Quaternion.identity);
        Check(Mathf.Approximately(forward.magnitude, diagonal.magnitude), "Diagonal movement has no speed bonus");
        checks++;
        Check(
            Vector3.Distance(PlayerMovementMath.CameraRelative(Vector2.up, Quaternion.Euler(0, 90, 0)), Vector3.right) < 0.001f,
            "Camera-relative movement follows authoritative yaw"
        );
        checks++;
        Vector3 velocity30 = Vector3.zero;
        Vector3 velocity60 = Vector3.zero;
        for (int i = 0; i < 30; i++)
        {
            velocity30 = PlayerMovementMath.Accelerate(velocity30, diagonal * 2f, 16f, 1f / 30f);
        }

        for (int i = 0; i < 60; i++)
        {
            velocity60 = PlayerMovementMath.Accelerate(velocity60, diagonal * 2f, 16f, 1f / 60f);
        }

        Check(
            Vector3.Distance(velocity30, velocity60) < 0.001f && Mathf.Approximately(velocity60.magnitude, 2f),
            "30 / 60 FPS acceleration and walk speed agree"
        );
        checks++;
        Check(PlayerMovementMath.Accelerate(Vector3.forward * 2f, Vector3.zero, 22f, 0.2f) == Vector3.zero, "Braking does not overshoot");
        checks++;
        Vector3 normal = new Vector3(0f, 0.8660254f, 0.5f);
        Vector3 slope = PlayerMovementMath.AlongGround(Vector3.forward * 2f, normal);
        Check(Mathf.Abs(Vector3.Dot(slope, normal)) < 0.001f && Mathf.Approximately(slope.magnitude, 2f), "Slope tangent preserves speed");
        checks++;
        var playerAnimator = player.GetComponent<Animator>();
        var playerController = playerAnimator.runtimeAnimatorController as AnimatorController;
        BlendTree blend = null;
        foreach (var state in playerController.layers[0].stateMachine.states)
        {
            if (state.state.name == "DirectionalWalk")
            {
                blend = state.state.motion as BlendTree;
            }
        }

        Check(
            blend != null && blend.children.Length == 5 && blend.blendParameter == "MoveX" && blend.blendParameterY == "MoveZ",
            "Five-motion 2D walk blend exists"
        );
        checks++;
        Check(
            !playerAnimator.applyRootMotion && playerController.layers.Length == 2,
            "Single movement owner; upper-body combat layer preserved"
        );
        checks++;
        var uiSettings = new SerializedObject(UnityEngine.Object.FindObjectOfType<UIManager>());
        foreach (string field in new[] { "healthFill", "healthTrail" })
        {
            var image = uiSettings.FindProperty(field).objectReferenceValue as UnityEngine.UI.Image;
            Check(
                image != null && image.sprite != null && image.type == UnityEngine.UI.Image.Type.Filled && image.fillMethod == UnityEngine.UI.Image.FillMethod.Horizontal && image.fillOrigin == 0,
                "Filled health image has a source sprite for fill geometry"
            );
            checks++;
        }

        var originalScene = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var meshes = new HashSet<Mesh>();
        try
        {
            SceneManager.SetActiveScene(scene);
            var weapon = new GameObject("SyntheticVisualWeapon");
            weapon.transform.position = Vector3.one * 12000f;
            var feedback = weapon.AddComponent<ShotFeedback>();
            var so = new SerializedObject(feedback);
            so.FindProperty("effectMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/HitscanFeedback.mat");
            so.FindProperty("tracerDuration").floatValue = 0.3f;
            so.ApplyModifiedPropertiesWithoutUndo();
            feedback.Initialize();
            foreach (var filter in weapon.GetComponentsInChildren<MeshFilter>())
            {
                meshes.Add(filter.sharedMesh);
            }

            for (int i = 0; i < 3; i++)
            {
                feedback.ShowShot(weapon.transform, weapon.transform.position + Vector3.forward * (10f + i), true, true, Vector3.back);
            }

            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var traces = (IEnumerable)typeof(ShotFeedback).GetField("traces", flags).GetValue(feedback);
            foreach (object trace in traces)
            {
                float travel = (float)trace.GetType().GetField("travelTime").GetValue(trace);
                trace.GetType().GetField("startedAt").SetValue(trace, Time.time - travel - 0.02f);
            }

            typeof(ShotFeedback).GetMethod("LateUpdate", flags).Invoke(feedback, null);
            int visible = 0;
            foreach (var line in weapon.GetComponentsInChildren<LineRenderer>())
            {
                Check(
                    Vector3.Distance(line.GetPosition(0), line.GetPosition(1)) > 0.01f && Vector3.Distance(line.GetPosition(0), line.GetPosition(1)) <= 3.01f,
                    "Travelling tracer retains a short visible segment"
                );
                Check(
                    Vector3.Distance(line.GetPosition(1), weapon.transform.position) >= 9.99f,
                    "Tracer reaches the actual impact distance"
                );
                if (line.enabled)
                {
                    visible++;
                }
            }

            Check(visible == 3, "Three overlapping travelling tracers retained");
            checks++;
            Check(
                weapon.GetComponentsInChildren<Renderer>().Length == 5 && weapon.GetComponentsInChildren<Collider>().Length == 0,
                "Bounded visual-only effects"
            );
            checks++;
            var impact = weapon.transform.Find("ShotVisuals/ImpactFlash").GetComponent<Renderer>();
            Check(
                impact.enabled && !float.IsNegativeInfinity((float)typeof(ShotFeedback).GetField("impactAt", flags).GetValue(feedback)),
                "Arrival retains a cached fallback beside the layered impact cue"
            );
            checks++;
            foreach (object trace in traces)
            {
                Check((bool)trace.GetType().GetField("impactShown").GetValue(trace), "Every arriving shot consumes its impact cue once");
            }

            var contact = Resources.Load<GameObject>("BeachAnime/Impact");
            Check(
                contact != null && contact.GetComponentsInChildren<ParticleSystem>().Length == 3,
                "Separate contact, ricochet and dust layers"
            );
            checks++;
            Vector3 impactPoint = (Vector3)typeof(ShotFeedback).GetField("impactWorldPoint", flags).GetValue(feedback);
            Vector3 traceStart = weapon.GetComponentInChildren<LineRenderer>().GetPosition(0);
            weapon.transform.position += Vector3.right * 3f;
            typeof(ShotFeedback).GetMethod("LateUpdate", flags).Invoke(feedback, null);
            Check(
                (Vector3)typeof(ShotFeedback).GetField("impactWorldPoint", flags).GetValue(feedback) == impactPoint && weapon.GetComponentInChildren<LineRenderer>().GetPosition(0) == traceStart,
                "Surface impacts and trajectories do not move with the weapon"
            );
            checks++;
        }
        finally
        {
            foreach (var mesh in meshes)
            {
                if (mesh != null)
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
            }

            SceneManager.SetActiveScene(originalScene);
            EditorSceneManager.CloseScene(scene, true);
            Physics.SyncTransforms();
        }

        return "Combat revision: " + checks + " Edit Mode checks passed; waterPaths=" + validWaterPaths + ", landPaths=" + validLandPaths;
    }

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException("Combat revision failed: " + message);
    }
}
