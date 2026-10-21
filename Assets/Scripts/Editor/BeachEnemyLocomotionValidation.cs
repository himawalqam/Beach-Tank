using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Real Animator / NavMesh fixtures for humanoid strafing and grounded enemy reuse.
/// </summary>
public static class BeachEnemyLocomotionValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    [MenuItem("Tools/Beach Game/Validate Enemy Locomotion")]
    private static void Menu() => Debug.Log(BeginRuntimeValidation());

    private const string Session = "BeachEnemyLocomotionValidation.";
    private const string Fixture = "Assets/Scripts/Editor/Fixtures/EnemyLocomotionSmoke.unity";
    private static IEnumerator running;
    private static int lastFrame;
    private static bool previousBackground;

    [Serializable]
    private sealed class SavedScenes
    {
        public SceneSetup[] scenes;
    }

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        EditorApplication.playModeStateChanged -= ModeChanged;
        EditorApplication.playModeStateChanged += ModeChanged;
    }

    public static string BeginRuntimeValidation()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Start from Edit Mode");
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty)
            {
                throw new InvalidOperationException("Preserve unsaved scene edits before running the isolated fixture");
            }
        }

        var original = SceneManager.GetActiveScene();
        SessionState.SetString(
            Session + "Scenes",
            JsonUtility.ToJson(new SavedScenes { scenes = EditorSceneManager.GetSceneManagerSetup() })
        );
        SessionState.SetString(Session + "Start", AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            new GameObject("Isolated validation camera").AddComponent<Camera>();
            System.IO.Directory.CreateDirectory("Assets/Scripts/Editor/Fixtures");
            EditorSceneManager.SaveScene(scene, Fixture);
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }

        AssetDatabase.Refresh();
        SessionState.SetBool(Session + "Active", true);
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Fixture);
        EditorApplication.isPlaying = true;
        return "Isolated locomotion runtime check started; no game scene or save manager is loaded; editor scenes will be restored automatically.";
    }

    private static void ModeChanged(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Session + "Active", false)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            EditorApplication.delayCall += RunAndExit;
        }

        if (state == PlayModeStateChange.ExitingPlayMode)
        {
            StopRun();
        }

        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(Session + "Start", ""));
        var saved = JsonUtility.FromJson<SavedScenes>(SessionState.GetString(Session + "Scenes", ""));
        if (saved != null)
        {
            EditorSceneManager.RestoreSceneManagerSetup(saved.scenes);
        }

        SessionState.SetBool(Session + "Active", false);
    }

    private static void RunAndExit()
    {
        previousBackground = Application.runInBackground;
        Application.runInBackground = true;
        running = Run();
        lastFrame = -1;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        try
        {
            if (running.MoveNext()) return;
        }
        catch (Exception error)
        {
            WriteReport("FAILED: " + error);
        }
        finally
        {
            if (running != null && !EditorApplication.isPlaying)
            {
                StopRun();
            }
        }

        StopRun();
        EditorApplication.isPlaying = false;
    }

    private static void StopRun()
    {
        EditorApplication.update -= Tick;
        var disposable = running as IDisposable;
        running = null;
        if (disposable != null)
        {
            try
            {
                disposable.Dispose();
            }
            finally
            {
                Application.runInBackground = previousBackground;
            }
        }
    }

    private static void WriteReport(string report)
    {
        System.IO.Directory.CreateDirectory("Logs/EnemyLocomotionFix-20261008");
        System.IO.File.WriteAllText("Logs/EnemyLocomotionFix-20261008/runtime-validation.txt", report);
        Debug.Log(report);
    }

    public static IEnumerator Run()
    {
        if (!Application.isPlaying)
        {
            throw new InvalidOperationException("Native agents require Play Mode; use the isolated validation menu");
        }

        int checks = 0;
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            checks++;
        };
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Gameplay/TacticalEnemies/CoastalDetail/CoastalHumanoid.controller");
        var move = controller.layers[0].stateMachine.states.First(s => s.state.name == "Move").state;
        var tree = move.motion as BlendTree;
        check(
            tree != null && tree.children.Length == 5,
            "Move must blend idle and four walking directions, rather than always playing WalkFront"
        );
        check(
            controller.parameters.Any(p => p.name == "MoveX" && p.type == AnimatorControllerParameterType.Float) && controller.parameters.Any(p => p.name == "MoveZ" && p.type == AnimatorControllerParameterType.Float),
            "Local movement parameters are present"
        );
        var original = SceneManager.GetActiveScene();
        var scene = SceneManager.CreateScene("Disposable enemy locomotion fixture");
        SceneManager.SetActiveScene(scene);
        NavMeshData data = null;
        NavMeshDataInstance navigation = default;
        var originals = EnemyAI.ActiveEnemies.ToArray();
        try
        {
            Vector3 origin = Vector3.zero;
            var source = new NavMeshBuildSource {
                shape = NavMeshBuildSourceShape.Box,
                size = new Vector3(32, 0.2f, 32),
                transform = Matrix4x4.TRS(origin - Vector3.up * 0.1f, Quaternion.identity, Vector3.one),
                area = 0
            };
            data = NavMeshBuilder.BuildNavMeshData(
                NavMesh.GetSettingsByID(0),
                new List<NavMeshBuildSource> { source },
                new Bounds(origin, new Vector3(34, 8, 34)),
                Vector3.zero,
                Quaternion.identity
            );
            check(data != null, "Disposable navigation surface builds");
            navigation = NavMesh.AddNavMeshData(data);
            NavMeshHit ground;
            check(NavMesh.SamplePosition(origin, out ground, 2, NavMesh.AllAreas), "Disposable navigation surface is reachable");
            foreach (string kind in new[] { "Shooter", "Shield" })
            {
                var actor = UnityEngine.Object.Instantiate(
                    AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/" + kind + ".prefab"),
                    ground.position,
                    Quaternion.identity
                );
                try
                {
                    actor.transform.position = ground.position;
                    var agent = actor.GetComponent<NavMeshAgent>();
                    agent.enabled = false;
                    agent.enabled = true;
                    check(
                        agent.Warp(ground.position),
                        kind + " agent attaches to real NavMesh (active=" + agent.isActiveAndEnabled + ", onMesh=" + agent.isOnNavMesh + ", type=" + agent.agentTypeID + ")"
                    );
                    var ai = actor.GetComponent<EnemyAI>();
                    actor.GetComponent<Health>().ResetHealth();
                    ai.enabled = false;
                    Call(ai, "Awake");
                    Call(ai, "OnEnable");
                    var habitat = actor.GetComponent<EnemyHabitat>();
                    check(
                        new SerializedObject(habitat).FindProperty("groundedMovement").boolValue && habitat.FlightHeightRange == Vector2.zero,
                        kind + " grounded habitat has no random flight height"
                    );
                    check(Mathf.Abs(agent.baseOffset) < 0.001f, kind + " spawned feet are on the navigation surface");
                    typeof(EnemyAI).GetField("waterHeightOffset", Hidden).SetValue(ai, 8f);
                    typeof(EnemyAI).GetField("hoverBobAmplitude", Hidden).SetValue(ai, 2f);
                    foreach (float time in new[] { 0f, 0.5f, 1f, 4f })
                    {
                        typeof(EnemyAI).GetMethod("UpdateHoverHeight", Hidden).Invoke(ai, new object[] { time, 0.016f });
                        check(Mathf.Abs(agent.baseOffset) < 0.001f, kind + " ground mode ignores inherited bobbing and water lift");
                    }

                    var animator = actor.GetComponent<Animator>();
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Rebind();
                    animator.Update(0);
                    if (agent.speed < 0.1f)
                    {
                        agent.speed = 3;
                    }

                    agent.updateRotation = false;
                    agent.isStopped = false;
                    Vector3[] directions = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
                    string[] clips = { "WalkFront", "WalkBack", "WalkLeft", "WalkRight" };
                    for (int i = 0; i < directions.Length; i++)
                    {
                        actor.transform.rotation = Quaternion.Euler(0, 73, 0);
                        agent.velocity = actor.transform.TransformDirection(directions[i] * agent.speed);
                        yield return null;
                        agent.velocity = actor.transform.TransformDirection(directions[i] * agent.speed);
                        yield return null;
                        Call(ai, "UpdateMovementAnimation");
                        animator.Play("Move", 0, 0.3f);
                        animator.Update(0);
                        var dominant = animator.GetCurrentAnimatorClipInfo(0).OrderByDescending(c => c.weight).First();
                        check(
                            dominant.clip.name.StartsWith(clips[i]) && dominant.weight > 0.95f,
                            kind + " " + clips[i] + " matches local velocity after turning (velocity=" + agent.velocity + ", blend=" + animator.GetFloat("MoveX") + "," + animator.GetFloat("MoveZ") + ", clip=" + dominant.clip.name + ", weight=" + dominant.weight + ")"
                        );
                        Vector3 local = actor.transform.InverseTransformDirection(agent.velocity) / agent.speed;
                        Vector2 expected = Vector2.ClampMagnitude(new Vector2(local.x, local.z), 1f);
                        check(
                            Mathf.Abs(animator.GetFloat("MoveX") - expected.x) < 0.01f && Mathf.Abs(animator.GetFloat("MoveZ") - expected.y) < 0.01f,
                            kind + " direction parameters use actual local velocity (expected=" + expected + ", actual=" + animator.GetFloat("MoveX") + "," + animator.GetFloat("MoveZ") + ")"
                        );
                    }

                    agent.velocity = actor.transform.TransformDirection((Vector3.forward + Vector3.left).normalized * agent.speed);
                    yield return null;
                    agent.velocity = actor.transform.TransformDirection((Vector3.forward + Vector3.left).normalized * agent.speed);
                    yield return null;
                    Call(ai, "UpdateMovementAnimation");
                    animator.Play("Move", 0, 0.3f);
                    animator.Update(0);
                    var diagonal = animator.GetCurrentAnimatorClipInfo(0);
                    check(
                        diagonal.Any(c => c.clip.name.StartsWith("WalkLeft") && c.weight > 0.2f) && diagonal.Any(c => c.clip.name.StartsWith("WalkFront") && c.weight > 0.2f),
                        kind + " diagonal travel blends forward and left"
                    );
                    float phase = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                    agent.velocity = actor.transform.TransformDirection(Vector3.right * agent.speed);
                    yield return null;
                    Call(ai, "UpdateMovementAnimation");
                    animator.Update(0.05f);
                    check(
                        !animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).normalizedTime > phase,
                        kind + " changing direction does not restart the walking cycle"
                    );
                    agent.isStopped = true;
                    Call(ai, "UpdateMovementAnimation");
                    animator.Update(0.15f);
                    check(
                        animator.GetCurrentAnimatorStateInfo(0).shortNameHash == Animator.StringToHash("Idle") && Mathf.Abs(animator.GetFloat("MoveX")) < 0.001f && Mathf.Abs(animator.GetFloat("MoveZ")) < 0.001f,
                        kind + " stopping clears locomotion and blends to idle"
                    );
                    typeof(EnemyAI).GetField("nextThink", Hidden).SetValue(ai, float.MaxValue);
                    agent.isStopped = false;
                    agent.velocity = actor.transform.right * agent.speed;
                    yield return null;
                    agent.velocity = actor.transform.right * agent.speed;
                    yield return null;
                    Call(ai, "Update");
                    animator.Update(0.15f);
                    check(
                        animator.GetCurrentAnimatorStateInfo(0).shortNameHash == Animator.StringToHash("Move") && animator.GetFloat("MoveX") > 0.5f,
                        kind + " frame updates locomotion between AI decisions"
                    );
                    agent.isStopped = true;
                    var schedule = (EnemyShotSchedule)typeof(EnemyAI).GetField("attackSchedule", Hidden).GetValue(ai);
                    schedule.Reset(Time.time);
                    schedule.TryBegin(Time.time, 5f, 10f, Vector3.zero);
                    typeof(EnemyAI).GetMethod("Play", Hidden).Invoke(ai, new object[] { Animator.StringToHash("Attack") });
                    Call(ai, "Update");
                    animator.Update(0.15f);
                    check(
                        animator.GetCurrentAnimatorStateInfo(0).shortNameHash == Animator.StringToHash("Attack"),
                        kind + " locomotion preserves an attack windup"
                    );
                    actor.GetComponent<Health>().TakeDamage(1f);
                    Call(ai, "Update");
                    animator.Update(0.15f);
                    check(
                        animator.GetCurrentAnimatorStateInfo(0).shortNameHash == Animator.StringToHash("Hit"),
                        kind + " locomotion preserves hit reaction"
                    );
                    Call(ai, "OnDisable");
                    Call(ai, "OnEnable");
                    check(Mathf.Abs(agent.baseOffset) < 0.001f, kind + " object reuse does not restore hovering");
                    animator.Play("Idle", 0, 0.2f);
                    animator.Update(0);
                    float sole = SkinBottom(actor.GetComponentInChildren<SkinnedMeshRenderer>()) - ground.position.y;
                    check(Mathf.Abs(sole) < 0.05f, kind + " actual rendered foot sole is on the navigation surface");
                    Call(ai, "OnDisable");
                }
                finally
                {
                    Call(actor.GetComponent<EnemyAI>(), "OnDisable");
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }

            foreach (string kind in new[] { "Healer", "Artillery", "Explosive" })
            {
                var habitat = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/" + kind + ".prefab").GetComponent<EnemyHabitat>();
                check(habitat.FlightHeightRange.x > 0.4f, kind + " retains its intended flying configuration");
            }

            check(EnemyAI.ActiveEnemies.SequenceEqual(originals), "Enemy registry is restored after fixtures");
            WriteReport(checks + " enemy locomotion checks passed in isolated Play Mode: actual NavMesh velocities, four directions, diagonal blend, cycle continuity, stop, grounded spawn/reuse and actual skin soles.");
        }
        finally
        {
            if (navigation.valid)
            {
                navigation.Remove();
            }

            if (data != null)
            {
                UnityEngine.Object.DestroyImmediate(data);
            }

            SceneManager.SetActiveScene(original);
            SceneManager.UnloadSceneAsync(scene);
        }
    }

    private static void Call(object target, string method) => target.GetType().GetMethod(method, Hidden).Invoke(target, null);

    public static float SkinBottom(SkinnedMeshRenderer renderer)
    {
        var mesh = renderer.sharedMesh;
        var matrices = renderer.bones.Select((b, i) => b.localToWorldMatrix * mesh.bindposes[i]).ToArray();
        var vertices = mesh.vertices;
        var weights = mesh.boneWeights;
        float bottom = float.PositiveInfinity;
        for (int i = 0; i < vertices.Length; i++)
        {
            var w = weights[i];
            Vector3 world = matrices[w.boneIndex0].MultiplyPoint3x4(vertices[i]) * w.weight0 + matrices[w.boneIndex1].MultiplyPoint3x4(vertices[i]) * w.weight1 + matrices[w.boneIndex2].MultiplyPoint3x4(vertices[i]) * w.weight2 + matrices[w.boneIndex3].MultiplyPoint3x4(vertices[i]) * w.weight3;
            bottom = Mathf.Min(bottom, world.y);
        }

        return bottom;
    }
}
