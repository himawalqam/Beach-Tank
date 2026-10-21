// MCP execute_code method body. Actual NavMesh/controller routes; no AI or measured playthrough time.
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
{
    throw new System.InvalidOperationException("Edit Mode required");
}

var hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var current = typeof(BeachChapterMission).GetField("current", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
object previousCurrent = current.GetValue(null);
var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var random = UnityEngine.Random.state;
bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
bool opened = false;
UnityEngine.SceneManagement.Scene battle = default(UnityEngine.SceneManagement.Scene);
UnityEngine.SceneManagement.Scene fixture = default(UnityEngine.SceneManagement.Scene);
BeachChapterMission mission = null;
int passed = 0;
int failed = 0;
var log = new System.Collections.Generic.List<string>();
System.Action<bool, string> check = (ok, label) =>
{
    if (ok)
    {
        passed++;
    }
    else
    {
        failed++;
    }

    log.Add((ok ? "PASS " : "FAIL ") + label);
};
try
{
    BeachTouchHitArea.SuspendEditorRefresh = true;
    foreach (int chapter in new[] { 2, 3, 7, 11, 13, 14, 15, 16, 19, 21 })
    {
        int wave = chapter == 15 ? 1 : chapter == 7 || chapter == 19 ? 2 : 3;
        var stage = BeachStageCatalog.Get(chapter, wave);
        string path = chapter <= 12 ? "Assets/Scenes/SampleScene.unity" : "Assets/Scenes/KingdomBattle.unity";
        battle = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
        opened = !battle.isLoaded;
        if (opened)
        {
            battle = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
        }

        BeachRunController source = null;
        foreach (var root in battle.GetRootGameObjects())
        {
            source = root.GetComponentInChildren<BeachRunController>(true);
            if (source != null) break;
        }

        var sourcePlayer = (PlayerController)typeof(BeachRunController).GetField("player", hidden).GetValue(source);
        var sourceMission = source.GetComponent<BeachChapterMission>();
        var layout = (BeachTownLayout)typeof(BeachChapterMission).GetField("townLayout", hidden).GetValue(sourceMission);
        var refuge = (PlayerWaterRefuge)typeof(BeachRunController).GetField("waterRefuge", hidden).GetValue(source);
        fixture = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Additive
        );
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(fixture);
        var avatar = new GameObject("Route capsule fixture");
        avatar.transform.localScale = sourcePlayer.transform.lossyScale;
        var cc = avatar.AddComponent<CharacterController>();
        UnityEditor.EditorUtility.CopySerialized(sourcePlayer.GetComponent<CharacterController>(), cc);
        cc.enabled = false;
        avatar.transform.position = layout.Route(chapter, wave > 1 ? wave - 1 : 1).center;
        cc.enabled = true;
        var hp = avatar.AddComponent<Health>();
        hp.SetEncounterMaxHealth(1000f);
        mission = new GameObject("Later chapter mission fixture").AddComponent<BeachChapterMission>();
        typeof(BeachChapterMission).GetField("townLayout", hidden).SetValue(mission, layout);
        mission.Configure(null, avatar.transform, hp, refuge);
        mission.Begin(chapter, wave);
        Physics.SyncTransforms();
        if (stage.Mission == BeachMissionType.Survive)
        {
            cc.enabled = false;
            avatar.transform.position = layout.Route(chapter, wave).center + Vector3.right * 1000f;
            cc.enabled = true;
            mission.Tick(1f);
            check(
                (float)typeof(BeachChapterMission).GetField("objectiveClock", hidden).GetValue(mission) == 0f,
                chapter + "/" + wave + " survival still waits for authored region"
            );
            cc.enabled = false;
            avatar.transform.position = layout.Route(chapter, wave).center;
            cc.enabled = true;
            mission.Tick(1f);
            check(
                (float)typeof(BeachChapterMission).GetField("objectiveClock", hidden).GetValue(mission) == 1f,
                chapter + "/" + wave + " survival advances in authored region"
            );
            for (int frame = 0; frame < 65 * 30; frame++)
            {
                mission.Tick(1f / 30f);
            }

            check(
                mission.ObjectiveComplete,
                chapter + "/" + wave + " survival timer can finish with hazards active and sufficient health"
            );
            log.Add("DETAIL " + chapter + "/" + wave + " duration=" + stage.Seconds + " rules=" + stage.Rules + " barrageWarning=" + typeof(BeachChapterMission).GetField("barrageWarning", hidden).GetValue(sourceMission) + " heatWarning=" + BeachMissionPacing.Warning(chapter, 0f, stage.Seconds));
        }
        else
        {
            var points = (System.Collections.Generic.List<GameObject>)typeof(BeachChapterMission).GetField("objectiveObjects", hidden).GetValue(mission);
            check(points.Count == stage.Count && points.Count > 0, chapter + "/" + wave + " creates all route points");
            float length = 0f;
            foreach (var point in points)
            {
                Vector3 away = avatar.transform.position - point.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f)
                {
                    away = Vector3.right;
                }

                UnityEngine.AI.NavMeshHit stand;
                UnityEngine.AI.NavMeshHit origin;
                var route = new UnityEngine.AI.NavMeshPath();
                Vector3 desired = point.transform.position + away.normalized * 1.5f;
                bool sampled = UnityEngine.AI.NavMesh.SamplePosition(desired, out stand, 3f, UnityEngine.AI.NavMesh.AllAreas);
                bool complete = sampled && UnityEngine.AI.NavMesh.SamplePosition(avatar.transform.position, out origin, 5f, UnityEngine.AI.NavMesh.AllAreas) && UnityEngine.AI.NavMesh.CalculatePath(origin.position, stand.position, UnityEngine.AI.NavMesh.AllAreas, route) && route.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
                check(complete, chapter + "/" + wave + " complete NavMesh route to " + point.name);
                if (!complete) continue;
                for (int i = 1; i < route.corners.Length; i++)
                {
                    length += Vector3.Distance(route.corners[i - 1], route.corners[i]);
                }

                typeof(BeachOperationV2Validation).GetMethod("Walk", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { cc, stand.position, check, chapter + "/" + wave + " " + point.name });
                mission.Tick(0.01f);
            }

            check(mission.ObjectiveComplete, chapter + "/" + wave + " actual controller arrivals finish all route objectives");
            float walk = (float)typeof(PlayerController).GetField("walkSpeed", hidden).GetValue(sourcePlayer);
            float run = (float)typeof(PlayerController).GetField("runSpeed", hidden).GetValue(sourcePlayer);
            log.Add("DETAIL " + chapter + "/" + wave + " navLength=" + length.ToString("F1") + " deadline=" + stage.Deadline + " sourceWalk=" + walk + " sourceRun=" + run + " movement0.9RunLowerBound=" + (length / (run * 0.9f)).ToString("F1") + " movement0.9WalkLowerBound=" + (length / (walk * 0.9f)).ToString("F1") + " rules=" + stage.Rules);
        }

        mission.End();
        mission = null;
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(fixture, true);
        fixture = default(UnityEngine.SceneManagement.Scene);
        if (opened)
        {
            UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
        }

        opened = false;
    }

    return "passed=" + passed + " failed=" + failed + "\n" + string.Join("\n", log.ToArray());
}
finally
{
    if (mission != null)
    {
        mission.End();
    }

    current.SetValue(null, previousCurrent);
    UnityEngine.Random.state = random;
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
    if (fixture.IsValid() && fixture.isLoaded)
    {
        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(fixture, true);
    }

    if (opened && battle.IsValid() && battle.isLoaded)
    {
        UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
    }

    BeachTouchHitArea.SuspendEditorRefresh = refresh;
}
