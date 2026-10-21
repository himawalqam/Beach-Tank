using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Real Animator IK, lower-body isolation, fixed attack patterns and mission visibility in Edit Mode.
/// </summary>
public static class BeachCombatExperienceValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int checks;
    private static float maxGripError;

    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException("Combat experience: " + message);
        checks++;
    }

    private static void Field(object owner, string field, object value) => owner.GetType().GetField(field, Hidden).SetValue(owner, value);

    private static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Hidden).GetValue(owner);

    private static void Invoke(object owner, string method) => owner.GetType().GetMethod(method, Hidden).Invoke(owner, null);

    public static string ChapterDescriptions()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var menu = new GameObject("Old chapter copy").AddComponent<BeachChapterMenu>();
            var old = BeachChapterCatalog.CreateMenuEntries();
            foreach (var entry in old)
            {
                entry.description = "保护旧目标";
            }

            Field(menu, "entries", old);
            Field(menu, "entriesCurrent", false);
            int count = 0;
            for (int chapter = 1; chapter <= BeachChapterCatalog.ChapterCount; chapter++)
            {
                var definition = BeachChapterCatalog.Get(chapter);
                if (menu.Find(chapter).description != definition.Briefing)
                {
                    throw new InvalidOperationException("Stale chapter description: " + chapter);
                }

                count++;
                for (int wave = 1; wave <= 3; wave++)
                {
                    var stage = BeachStageCatalog.Get(chapter, wave);
                    if (stage.Operation != BeachOperationKind.None || stage.Mission != BeachMissionType.Eliminate) continue;
                    string title = definition.ObjectiveTitle(wave);
                    if (!title.Contains(wave == 3 && definition.BossTier > 0 ? "击败首领" : "清除敌人"))
                    {
                        throw new InvalidOperationException("Wrong kill-task title: " + chapter + "/" + wave);
                    }

                    count++;
                }
            }

            return count + " stale-menu and kill/Boss-title checks passed; Edit Mode, no save writes.";
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    public static string Players()
    {
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit Mode only");
        checks = 0;
        maxGripError = 0f;
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var camera = new GameObject("Pose capture", typeof(Camera)).GetComponent<Camera>();
            var light = new GameObject("Pose light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(30, 145, 0);
            light.intensity = 1.2f;
            var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/PlayerGameplay.controller");
            Check(
                AssetDatabase.GetAssetPath(controller.layers[1].avatarMask) == "Assets/Animations/UpperBodyWeaponNoHead.mask" && controller.layers[1].iKPass && !controller.layers[0].iKPass,
                "Head-isolated weapon mask and one final IK owner"
            );
            var mask = controller.layers[1].avatarMask;
            Check(
                !mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Head) && mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Body) && !mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Root) && !mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftLeg) && !mask.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightFootIK),
                "Torso enabled; root and lower body excluded"
            );
            foreach (var entry in catalog.characters.Where(e => e.id != "polyart"))
            {
                var actor = UnityEngine.Object.Instantiate(entry.playerPrefab);
                try
                {
                    foreach (var t in actor.GetComponentsInChildren<Transform>(true))
                    {
                        t.gameObject.layer = 31;
                    }

                    foreach (var lod in actor.GetComponentsInChildren<LODGroup>())
                    {
                        lod.ForceLOD(0);
                    }

                    var a = actor.GetComponent<Animator>();
                    var rig = actor.GetComponent<PlayerWeaponPose>();
                    var combat = actor.GetComponent<PlayerCombat>();
                    actor.GetComponent<Health>().ResetHealth();
                    Invoke(combat, "Awake");
                    Invoke(actor.GetComponent<PlayerAnimation>(), "Awake");
                    Check(a.isHuman && a.avatar.isValid && rig.HasGrip, "Valid shared hand rig " + entry.id);
                    a.Rebind();
                    a.Update(0);
                    rig.StepPose(1f);
                    foreach (string locomotion in new[] { "Idle_Guard_AR", "WalkFront_Shoot_AR", "WalkBack_Shoot_AR", "Run_guard_AR", "Jump" })
                    {
                        foreach (string upper in new[] { "Idle_Shoot_Ar", "Shoot_Autoshot_AR", "Shoot_SingleShot_AR", "Shoot_BurstShot_AR" })
                        {
                            for (int sample = 1; sample <= 4; sample++)
                            {
                                a.Play(locomotion, 0, sample * 0.2f);
                                a.Play(upper, 1, sample * 0.2f);
                                a.SetLayerWeight(1, 1f);
                                a.Update(0f);
                                Grip(a, rig, entry.id + "/" + locomotion + "/" + upper);
                                Check(
                                    Vector3.Dot(rig.LeftHandGrip.parent.forward, actor.transform.forward) > 0.995f,
                                    "Rifle forward " + entry.id
                                );
                            }
                        }
                    }
                    // Compare the same frame with and without the masked upper layer; no hip/leg animation contamination.
                    rig.enabled = false;
                    a.Play("Run_guard_AR", 0, 0.4f);
                    a.SetLayerWeight(1, 0f);
                    a.Update(0);
                    var hips = a.GetBoneTransform(HumanBodyBones.Hips);
                    var foot = a.GetBoneTransform(HumanBodyBones.LeftFoot);
                    Vector3 hp = hips.localPosition;
                    Vector3 fp = foot.position;
                    Quaternion hr = hips.localRotation;
                    a.Play("Run_guard_AR", 0, 0.4f);
                    a.Play("Shoot_Autoshot_AR", 1, 0.4f);
                    a.SetLayerWeight(1, 1f);
                    a.Update(0);
                    Check(
                        Vector3.Distance(hp, hips.localPosition) < 0.001f && Quaternion.Angle(hr, hips.localRotation) < 0.1f && Vector3.Distance(fp, foot.position) < 0.001f,
                        "Run hips and feet unchanged by Fire " + entry.id
                    );
                    rig.enabled = true;
                    rig.StepPose(1);
                    a.Play("Idle_Guard_AR", 0, 0.3f);
                    a.Play("Idle_Shoot_Ar", 1, 0.3f);
                    a.Update(0);
                    a.CrossFadeInFixedTime("Run_guard_AR", 0.2f, 0);
                    a.CrossFadeInFixedTime("Shoot_Autoshot_AR", 0.1f, 1);
                    for (int frame = 0; frame < 20; frame++)
                    {
                        rig.StepPose(0.016f);
                        a.Update(0.016f);
                        Grip(a, rig, "Blended run/fire " + entry.id);
                    }

                    Field(actor.GetComponent<PlayerController>(), "isAiming", true);
                    camera.transform.position = new Vector3(0, 1.4f, -3);
                    camera.transform.rotation = Quaternion.Euler(-22, 12, 0);
                    Field(combat, "aimCamera", camera);
                    rig.StepPose(1);
                    a.Update(0.016f);
                    Grip(a, rig, "Aimed pitch/yaw " + entry.id);
                    Check(
                        Vector3.Dot(rig.LeftHandGrip.parent.forward, camera.transform.forward) > 0.97f,
                        "Both hands follow aimed rifle " + entry.id
                    );
                    Field(combat, "<IsReloading>k__BackingField", true);
                    rig.StepPose(0.09f);
                    Check(rig.GripWeight > 0f && rig.GripWeight < 1f, "Reload grip fades instead of snapping " + entry.id);
                    rig.StepPose(1);
                    Check(rig.GripWeight == 0, "Reload left hand released " + entry.id);
                    a.Play("Reload", 1, 0.5f);
                    a.Update(0.01f);
                    Capture(camera, actor, ".utmp/combat-experience/" + entry.id + "-reload.png");
                    Field(combat, "<IsReloading>k__BackingField", false);
                    Field(actor.GetComponent<PlayerController>(), "isAiming", false);
                    actor.GetComponent<PlayerAnimation>().StopLayer(1);
                    rig.StepPose(1);
                    a.Play("Run_guard_AR", 0, 0.3f);
                    a.Play("Idle_Shoot_Ar", 1, 0.3f);
                    a.Update(0.01f);
                    Grip(a, rig, "Reload returns to hold " + entry.id);
                    Capture(camera, actor, ".utmp/combat-experience/" + entry.id + "-run.png");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }

            return checks + " animation/IK/lower-body/blend/reload checks; max left wrist error " + maxGripError.ToString("F6") + " m; no Play Mode";
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void Grip(Animator a, PlayerWeaponPose rig, string label)
    {
        float error = Vector3.Distance(a.GetBoneTransform(HumanBodyBones.LeftHand).position, rig.LeftHandGrip.position);
        maxGripError = Mathf.Max(error, maxGripError);
        Check(error < 0.005f, "Left wrist on foregrip " + label + " error=" + error);
        Check(
            Quaternion.Angle(a.GetBoneTransform(HumanBodyBones.LeftHand).rotation, rig.LeftHandGrip.rotation) < 0.5f,
            "Left wrist orientation " + label
        );
    }

    private static void Capture(Camera camera, GameObject actor, string path)
    {
        var bounds = BeachUserCharactersSetup.BakedBounds(actor);
        camera.orthographic = true;
        camera.orthographicSize = bounds.extents.y * 1.25f;
        camera.transform.position = bounds.center + new Vector3(-3, 1, 5).normalized * 8f;
        camera.transform.LookAt(bounds.center);
        camera.cullingMask = 1 << 31;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.65f, 0.79f, 0.84f);
        var previous = RenderTexture.active;
        var target = new RenderTexture(480, 640, 24);
        var image = new Texture2D(480, 640, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 480, 640), 0, 0);
            image.Apply();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }

    public static string AttackSchedules()
    {
        checks = 0;
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "No Play Mode");
        var schedule = new EnemyShotSchedule();
        Vector3 locked = Vector3.forward * 10;
        Vector3 point;
        schedule.Reset(0);
        Check(schedule.TryBegin(0, 1.5f, 0.5f, locked, 3, 0.22f), "Warned three-shot attack begins");
        Check(!schedule.TryRelease(0.49f, out point), "No damage before warning");
        foreach (float time in new[] { 0.5f, 0.73f, 0.96f })
        {
            Check(schedule.TryRelease(time, out point) && point == locked, "All burst shots share fixed aim");
        }

        Check(!schedule.TryRelease(1.3f, out point), "No duplicated fourth shot");
        schedule.Reset(0);
        schedule.TryBegin(0, 1.5f, 0.5f, locked, 3, 0.22f);
        schedule.CancelPending();
        Check(!schedule.TryRelease(2, out point), "Interrupt cancels entire burst");
        var barrage = new BeachBarrageSchedule();
        barrage.Begin(locked, 8, 0.22f, 1.1f, 6f);
        var snapshot = Enumerable.Range(0, barrage.Count).Select(barrage.Point).ToArray();
        int index;
        int issued = 0;
        int released = 0;
        float firstRelease = -1;
        float lastRelease = -1;
        for (int frame = 0; frame < 400; frame++)
        {
            barrage.Advance(0.01f);
            while (barrage.TryIssue(out index, out point))
            {
                issued++;
                Check(point == snapshot[index], "Fixed telegraph point");
            }

            while (barrage.TryRelease(out index, out point))
            {
                float now = (frame + 1) * 0.01f;
                if (released == 0)
                {
                    firstRelease = now;
                }

                lastRelease = now;
                released++;
                Check(
                    point == snapshot[index] && !BeachBossController.PulseHits(locked + Vector3.right * 20, point, 1.6f),
                    "Moving outside footprint avoids every strike"
                );
            }
        }

        Check(
            issued == 8 && released == 8 && !barrage.Active && firstRelease >= 1.1f && lastRelease - firstRelease < 1.6f,
            "Eight warned strikes finish rapidly"
        );
        barrage.Begin(locked, 12, 0.1f, 0.9f, 6f);
        barrage.Cancel();
        Check(!barrage.Active && !barrage.TryRelease(out index, out point), "Pause/end cancels all aerial damage");
        return checks + " burst / fixed-area rapid aerial schedule checks without Play Mode";
    }

    public static string GameplayAndGoals()
    {
        checks = 0;
        Check(!EditorApplication.isPlayingOrWillChangePlaymode, "No Play Mode");
        return BeachValidationStorageScope.Run(() =>
        {
            var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
            var roots = battle.GetRootGameObjects();
            var missionSource = roots.SelectMany(r => r.GetComponentsInChildren<BeachChapterMission>(true)).Single();
            var sourcePlayer = roots.SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)).Single();
            using (var ui = new BeachPhoneUIValidation.Fixture(false))
            {
                var temp = ui.Root.scene;
                SceneManager.SetActiveScene(temp);
                new GameObject("Fixture light", typeof(Light)).GetComponent<Light>().type = LightType.Directional;
                var actor = UnityEngine.Object.Instantiate(sourcePlayer.gameObject);
                var hp = actor.GetComponent<Health>();
                hp.ResetHealth();
                var mission = new GameObject("Mission fixture").AddComponent<BeachChapterMission>();
                EditorUtility.CopySerialized(missionSource, mission);
                mission.Configure(null, actor.transform, hp, actor.GetComponent<PlayerWaterRefuge>());
                mission.Begin(5, 1);
                Field(mission, "hazardClock", 9f);
                typeof(BeachChapterMission).GetMethod("TickHazard", Hidden).Invoke(mission, new object[] { 0.01f });
                var barrage = Get<BeachBarrageSchedule>(mission, "barrage");
                var fixedPoints = Enumerable.Range(0, barrage.Count).Select(barrage.Point).ToArray();
                Check(barrage.Count == 6 && barrage.Issued == 1, "First storm chapter teaches a six-strike sequence");
                actor.transform.position = fixedPoints[0] + Vector3.right * 25;
                for (int i = 0; i < 300; i++)
                {
                    mission.Tick(0.01f);
                }

                Check(
                    barrage.Released == 6 && hp.CurrentHealth == hp.MaxHealth && fixedPoints.SequenceEqual(Enumerable.Range(0, barrage.Count).Select(barrage.Point)),
                    "Actual storm does not follow moved player and escaped area causes no damage"
                );
                mission.End();
                actor.transform.position = sourcePlayer.transform.position;
                var bossRoot = new GameObject("Actual dragon air skill", typeof(Health), typeof(BeachBossController));
                bossRoot.transform.position = actor.transform.position + Vector3.forward * 10;
                var boss = bossRoot.GetComponent<BeachBossController>();
                boss.Configure(3, actor.transform, null, null, 24);
                float now = Time.time + 10;
                boss.TickEncounter(now, 0.01f);
                var air = Get<BeachBarrageSchedule>(boss, "airBarrage");
                var airPoints = Enumerable.Range(0, air.Count).Select(air.Point).ToArray();
                Check(boss.Telegraphing && air.Count == 8 && air.Issued == 1, "Actual dragon warns before rapid air strikes");
                actor.transform.position = airPoints[0] + Vector3.right * 25;
                for (int i = 0; i < 300; i++)
                {
                    boss.TickEncounter(now + (i + 1) * 0.01f, 0.01f);
                }

                Check(
                    !boss.Telegraphing && air.Released == 8 && hp.CurrentHealth == hp.MaxHealth && airPoints.SequenceEqual(Enumerable.Range(0, air.Count).Select(air.Point)),
                    "Actual dragon releases eight fixed-area avoidable strikes"
                );
                boss.TickEncounter(now + 12, 0.01f);
                boss.SetEncounterActive(false);
                float before = hp.CurrentHealth;
                boss.TickEncounter(now + 20, 2f);
                Check(!air.Active && hp.CurrentHealth == before, "Pause cancels entire live aerial sequence");
                UnityEngine.Object.DestroyImmediate(bossRoot);
                var director = roots.SelectMany(r => r.GetComponentsInChildren<EnemyDirector>(true)).Single();
                var settings = new SerializedObject(director);
                float minInterval = 100f;
                float maxInterval = 0f;
                foreach (string field in new[] { "enemyPrefabs", "bossPrefabs" })
                {
                    var prefabs = settings.FindProperty(field);
                    for (int i = 0; i < prefabs.arraySize; i++)
                    {
                        var prefab = (GameObject)prefabs.GetArrayElementAtIndex(i).objectReferenceValue;
                        var enemy = UnityEngine.Object.Instantiate(prefab);
                        var ai = enemy.GetComponent<EnemyAI>();
                        try
                        {
                            Invoke(ai, "Awake");
                            Invoke(ai, "OnEnable");
                            ai.ConfigureChapterPressure(1);
                            float early = ai.EffectiveFireInterval;
                            float warning = ai.EffectiveWindup;
                            ai.ConfigureChapterPressure(10);
                            Check(
                                early > ai.EffectiveFireInterval && warning >= ai.EffectiveWindup && ai.EffectiveWindup >= 0.4f,
                                "Gradual pressure with readable warnings " + prefab.name
                            );
                            minInterval = Mathf.Min(minInterval, ai.EffectiveFireInterval);
                            maxInterval = Mathf.Max(maxInterval, ai.EffectiveFireInterval);
                            var es = new SerializedObject(ai);
                            Check(
                                es.FindProperty("hitStunDuration").floatValue < es.FindProperty("hitReactionCooldown").floatValue,
                                "No permanent automatic-fire stun lock " + prefab.name
                            );
                            if (field == "bossPrefabs")
                            {
                                ai.ConfigureBossCombat(i + 1, false);
                                Check(
                                    ai.EffectiveBurstCount >= 3 && ai.EffectiveFireInterval <= 1.8f,
                                    "Configured boss burst " + prefab.name
                                );
                            }
                            else
                            {
                                ai.ConfigureChapterPressure(1);
                                Check(ai.EffectiveBurstCount == 1, "Opening chapters use single shots " + prefab.name);
                            }
                        }
                        finally
                        {
                            UnityEngine.Object.DestroyImmediate(enemy);
                        }
                    }
                }

                Check(maxInterval - minInterval > 0.3f, "Enemy profiles keep distinct cadence");
                {
                    var view = ui.Root.GetComponent<BeachRunUI>();
                    var widthFailures = new System.Collections.Generic.HashSet<string>();
                    for (int chapter = 1; chapter <= 25; chapter++)
                    {
                        for (int wave = 1; wave <= 3; wave++)
                        {
                            actor.transform.position = sourcePlayer.transform.position;
                            mission.Begin(chapter, wave);
                            var run = new BeachRunModel();
                            run.Begin(chapter);
                            for (int j = 1; j < wave; j++)
                            {
                                run.ClearWave();
                                run.SkipUpgrade();
                            }

                            view.UpdateEncounter(
                                run,
                                mission.ObjectiveStatus,
                                mission.ObjectivePosition,
                                mission.HasObjectiveMarker,
                                0,
                                run.LandCount + run.WaterCount + (run.BossTier > 0 ? 1 : 0),
                                false,
                                null,
                                actor.transform,
                                Quaternion.identity
                            );
                            var objective = ui.Safe.Find("GameplayHUD/Encounter").GetComponent<TMPro.TextMeshProUGUI>();
                            string goal = objective.text;
                            view.UpdateGuidance("左下摇杆移动", "入口增援");
                            Check(
                                goal.StartsWith("当前目标") && objective.text == goal && ui.Safe.Find("GameplayHUD/Wave").GetComponent<TMPro.TextMeshProUGUI>().text.Contains(BeachChapterCatalog.Get(chapter).ObjectiveTitle(wave)),
                                "Task survives tutorial/arrival hints " + chapter + "/" + wave
                            );
                            Check(
                                goal.All(c => c == '\n' || objective.font.HasCharacter(c)),
                                "All mission glyphs present " + chapter + "/" + wave
                            );
                            foreach (var size in new[] {
                                new Vector2Int(1280, 720),
                                new Vector2Int(2400, 1080),
                                new Vector2Int(1440, 1080)
                            })
                            {
                                ui.Resize(size.x, size.y, new Rect(0, 0, size.x, size.y));
                                objective.ForceMeshUpdate();
                                if (objective.preferredWidth > objective.rectTransform.rect.width + 1f)
                                {
                                    widthFailures.Add(goal + " (" + objective.preferredWidth.ToString("F0") + "/" + objective.rectTransform.rect.width.ToString("F0") + ")");
                                }
                                else
                                {
                                    Check(true, "Task text fits phone HUD");
                                }
                            }
                        }
                    }

                    Check(widthFailures.Count == 0, "Task text fits phone HUD: " + string.Join("; ", widthFailures));
                    mission.End();
                }

                foreach (var s in new[] {
                    battle,
                    SceneManager.GetSceneByPath("Assets/Scenes/BeachMainMenu.unity")
                })
                {
                    foreach (var audio in s.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachAudio>(true)))
                    {
                        Check(
                            audio.MusicEnabled && Get<AudioSource>(audio, "music").clip != null,
                            "Existing music restored; effects/settings preserved"
                        );
                    }
                }

                return checks + " real enemy / actual aerial skills / 75 mission goals / phone widths / BGM checks in Edit Mode";
            }
        });
    }
}
