if (EditorApplication.isPlaying) throw new Exception("EditMode required");
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
var failures = new System.Collections.Generic.List<string>();
var samples = new System.Collections.Generic.List<object>();
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
int checks = 0;
Action<bool, string> check = (passed, detail) =>
{
    checks++;
    if (!passed) failures.Add(detail);
};
try
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
    var director = new GameObject("Isolated deployment director").AddComponent<EnemyDirector>();
    typeof(EnemyDirector).GetField("chapter", flags).SetValue(director, 25);
    foreach (var kind in new[] { BeachEnemyKind.ConduitWarden, BeachEnemyKind.SiegeBomber, BeachEnemyKind.BurrowHunter })
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/Specialists/" + kind + ".prefab");
        check(prefab != null, kind + " prefab exists");
        if (prefab == null) continue;
        scene.name = "SampleScene";
        check(!director.CanDeployPrefab(prefab), kind + " must not deploy in SampleScene even at chapter25");
        var resolver = typeof(EnemyDirector).GetMethod("DeploymentKind", flags);
        var expected = kind == BeachEnemyKind.ConduitWarden ? BeachEnemyKind.Healer
            : kind == BeachEnemyKind.SiegeBomber ? BeachEnemyKind.Artillery : BeachEnemyKind.Leaper;
        check(resolver != null && (BeachEnemyKind)resolver.Invoke(director, new object[] { kind }) == expected,
            kind + " first-scene queue retains a compatible ordinary enemy instead of stalling");
        scene.name = BeachSceneFlow.KingdomScene;
        check(director.CanDeployPrefab(prefab), kind + " must remain deployable in KingdomBattle at chapter25");
        check(resolver != null && (BeachEnemyKind)resolver.Invoke(director, new object[] { kind }) == kind,
            kind + " KingdomBattle plan keeps the specialist");
        if (kind != BeachEnemyKind.ConduitWarden)
        {
            var fit = typeof(EnemyDirector).GetMethod("GroundedSpawnFits", flags);
            Vector3 entry = new Vector3(12000f, 0f, 12000f);
            Func<Vector3, bool> fits = candidate => fit != null && (bool)fit.Invoke(director, new object[] { prefab, candidate, entry });
            check(fits(entry), kind + " can enter open ground");
            check(!fits(entry + Vector3.up * 3f), kind + " rejects a roof above the announced ground entry");
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                wall.transform.position = entry + new Vector3(0.95f, 1.4f, 0f);
                wall.transform.localScale = new Vector3(0.2f, 2.8f, 4f);
                Physics.SyncTransforms();
                check(!fits(entry), kind + " rejects a wall outside the old narrow gate capsule");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(wall);
                Physics.SyncTransforms();
            }
            if (kind == BeachEnemyKind.SiegeBomber)
            {
                var spiderPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/Specialists/BurrowHunter.prefab");
                var neighbor = UnityEngine.Object.Instantiate(spiderPrefab);
                try
                {
                    neighbor.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
                    neighbor.GetComponent<Health>().ResetHealth();
                    neighbor.transform.position = entry + Vector3.right * 2.3f;
                    Physics.SyncTransforms();
                    check(!fits(entry), "grounded body rejects a living spider 2.3m away along its long axis");
                    neighbor.transform.position = entry + Vector3.right * 6f;
                    Physics.SyncTransforms();
                    check(fits(entry), "grounded body allows a living spider beyond its footprint");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(neighbor);
                    Physics.SyncTransforms();
                }
            }
        }
        var body = UnityEngine.Object.Instantiate(prefab);
        try
        {
            var agent = body.GetComponent<UnityEngine.AI.NavMeshAgent>();
            agent.enabled = false;
            var ai = body.GetComponent<EnemyAI>();
            typeof(EnemyAI).GetMethod("Awake", flags).Invoke(ai, null);
            typeof(EnemyAI).GetMethod("OnEnable", flags).Invoke(ai, null);
            try
            {
                check(kind == BeachEnemyKind.ConduitWarden ? agent.baseOffset >= 0.7f && agent.baseOffset <= 1.1f : Mathf.Abs(agent.baseOffset) < 0.001f,
                    kind + " spawn height matches hover/ground configuration");
            }
            finally
            {
                typeof(EnemyAI).GetMethod("OnDisable", flags).Invoke(ai, null);
            }
            var rig = body.transform.Find("SpecialistModel");
            foreach (string state in new[] { "Idle", "Walk", "Attack", "Hit", "Death" })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Gameplay/TacticalEnemies/Specialists/" + kind + "_" + state + ".anim");
                for (int sample = 0; sample < 5; sample++)
                {
                    clip.SampleAnimation(rig.gameObject, clip.length * sample / 5f);
                    float low = float.PositiveInfinity;
                    foreach (var skin in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        var mesh = new Mesh();
                        try
                        {
                            skin.BakeMesh(mesh, false);
                            foreach (var vertex in mesh.vertices)
                            {
                                low = Mathf.Min(low, (skin.transform.position + skin.transform.rotation * vertex).y);
                            }
                        }
                        finally
                        {
                            UnityEngine.Object.DestroyImmediate(mesh);
                        }
                    }
                    samples.Add(new { kind = kind.ToString(), state, sample, footHeight = low });
                    check(low > -0.3f && low < 0.35f, kind + "/" + state + "/" + sample + " mesh foot is airborne or buried: " + low);
                }
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(body);
        }
    }
    var defer = typeof(EnemyDirector).GetMethod("DeferGroundedArrival", flags);
    check(defer != null, "grounded arrival supports deferral");
    if (defer != null)
    {
        typeof(EnemyDirector).GetField("pendingLand", flags).SetValue(director, 3);
        typeof(EnemyDirector).GetField("arrivalAnnounced", flags).SetValue(director, true);
        typeof(EnemyDirector).GetField("clockNow", flags).SetValue(director, 10f);
        defer.Invoke(director, new object[] { "Isolated blocked-body check" });
        check((int)typeof(EnemyDirector).GetField("pendingLand", flags).GetValue(director) == 3, "blocked bodies retain the entire arrival quota");
        check(!(bool)typeof(EnemyDirector).GetField("arrivalAnnounced", flags).GetValue(director)
            && (bool)typeof(EnemyDirector).GetField("groundedArrivalDeferred", flags).GetValue(director),
            "blocked bodies cancel the arrival and stop this batch");
        check((float)typeof(EnemyDirector).GetField("nextEncounterSpawn", flags).GetValue(director) >= 11f,
            "blocked bodies wait before announcing another entry");
    }
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
}
var result = new { checks, failures, samples };
System.IO.File.WriteAllText("Docs/Testing/KingdomExpansion-20261102/specialist-grounding-results.json", Newtonsoft.Json.JsonConvert.SerializeObject(result, Newtonsoft.Json.Formatting.Indented));
return result;
