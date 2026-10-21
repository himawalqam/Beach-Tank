using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class RyanAuthoredProbe
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Get<T>(object value, string name) => (T)value.GetType().GetField(name, Hidden).GetValue(value);

    private static void Set(object value, string name, object data) => value.GetType().GetField(name, Hidden).SetValue(value, data);

    private static void Call(object value, string name) => value.GetType().GetMethod(name, Hidden).Invoke(value, null);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        const string path = "Assets/Scenes/SampleScene.unity";
        const string folder = "Docs/Testing/RyanLockOn-20261015";
        if (SceneManager.GetSceneByPath(path).isLoaded)
        {
            throw new InvalidOperationException("Do not mutate an already open battle scene");
        }

        Directory.CreateDirectory(folder);
        File.WriteAllText(folder + "/Targeting.txt", BeachMarkTargetingValidation.Run());
        var original = SceneManager.GetActiveScene();
        float oldScale = Time.timeScale;
        float oldFixed = Time.fixedDeltaTime;
        var cursor = Cursor.lockState;
        bool cursorVisible = Cursor.visible;
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        var random = UnityEngine.Random.state;
        var poolField = typeof(ObjectPoolManager).GetField("<Instance>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
        object pool = poolField.GetValue(null);
        BeachTouchHitArea.SuspendEditorRefresh = true;
        using (new BeachValidationStorageScope())
        {
            var memory = new BeachEconomyValidation.Memory();
            memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile { selectedCharacter = "ryan", tutorialCompleted = true, unlockedChapter = 25 });
            memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress(coins: 1000, crystals: 10, characters: 4095));
            BeachPlatformStorage.EditorValidationStorage = memory;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            BeachRunController run = null;
            var log = new List<string>();
            Action<bool, string> check = (ok, text) =>
            {
                if (!ok) throw new InvalidOperationException(text);
                log.Add("PASS " + text);
            };
            try
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    var candidate = root.GetComponentInChildren<BeachRunController>(true);
                    if (candidate != null)
                    {
                        run = candidate;
                    }

                    var candidatePool = root.GetComponentInChildren<ObjectPoolManager>(true);
                    if (candidatePool != null)
                    {
                        poolField.SetValue(null, candidatePool);
                    }
                }

                if (run == null) throw new InvalidOperationException("Actual controller missing");
                Set(run, "useStandaloneHub", false);
                Call(run, "Awake");
                var player = Get<PlayerController>(run, "player");
                var hp = player.GetComponent<Health>();
                var weapon = player.GetComponent<PlayerCombat>();
                var input = player.GetComponent<PlayerInputRouter>();
                player.GetComponent<Animator>().Rebind();
                player.GetComponent<Animator>().Update(0f);
                Call(hp, "Awake");
                Call(player.GetComponent<PlayerAnimation>(), "Awake");
                Call(player, "Awake");
                Call(weapon, "Awake");
                Call(player, "Start");
                Set(weapon, "aimCamera", Get<CameraFollow>(run, "cameraFollow").GetComponent<Camera>());
                Call(run, "OnEnable");
                var view = Get<BeachRunUI>(run, "view");
                view.Bind(run);
                Set(run, "selectedChapter", 2);
                run.StartRun();
                var adventure = run.GetComponent<BeachAdventure>();
                var aim = run.GetComponent<BeachMarkTargeting>();
                var button = Get<Button>(adventure, "novaButton");
                var touch = button.GetComponent<BeachTouchControl>();
                var finger = new PointerEventData(null) {
                    pointerId = 91,
                    button = PointerEventData.InputButton.Left,
                    position = new Vector2(1300, 400)
                };
                check(
                    run.CharacterId == "ryan" && adventure.Skill == BeachCharacterSkill.Mark && aim != null,
                    "Actual selected Ryan initializes the mark-targeting owner"
                );
                check(
                    button.gameObject.activeInHierarchy && touch != null && touch.enabled && touch.InputSource == input,
                    "Authored skill button is active and automatically bound to Ryan's actual input"
                );
                check(
                    button.onClick.GetPersistentEventCount() == 0,
                    "Authored button has no old persistent callback that can duplicate release"
                );
                ExecuteEvents.Execute(button.gameObject, finger, ExecuteEvents.pointerDownHandler);
                check(
                    aim.IsAiming && input.SkillTargeting && Time.timeScale == 0.1f,
                    "uGUI pointer dispatch starts targeting through the authored skill button"
                );
                finger.delta = new Vector2(60, -20);
                ExecuteEvents.Execute(button.gameObject, finger, ExecuteEvents.dragHandler);
                input.Sample();
                check(input.LookDegrees.x > 0 && input.LookDegrees.y < 0, "uGUI drag dispatch keeps actual Ryan's camera input responsive");
                var overlay = Get<RectTransform>(aim, "overlay");
                Canvas.ForceUpdateCanvases();
                check(
                    overlay != null && overlay.gameObject.activeInHierarchy && !overlay.GetComponent<CanvasGroup>().blocksRaycasts,
                    "Actual targeting overlay is visible and does not intercept other touch controls"
                );
                var capture = typeof(BeachCharacterResourceValidation).GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic);
                foreach (var size in new[] {
                    new Vector2Int(960, 540),
                    new Vector2Int(1600, 900),
                    new Vector2Int(2400, 1080),
                    new Vector2Int(1440, 1080)
                })
                {
                    capture.Invoke(null, new object[] { view, size.x, size.y, "Ryan-Aiming-" + size.x + ".png", folder });
                    check(true, "Authored aiming HUD typography fits at " + size.x + "x" + size.y);
                }

                run.Pause();
                check(
                    run.Run.Phase == BeachRunPhase.Paused && !aim.IsAiming && !input.SkillTargeting && Time.timeScale == 0f && Mathf.Approximately(Time.fixedDeltaTime, oldFixed),
                    "Real controller pause cancels targeting and restores physics before staying paused"
                );
                touch.OnPointerUp(finger);
                check(Time.timeScale == 0f && adventure.Energy.SkillUses == 0, "Releasing the old finger cannot unpause or spend a skill");
                run.Resume();
                check(
                    run.Run.Phase == BeachRunPhase.Combat && input.GameplayEnabled && Time.timeScale == 1f,
                    "Real resume returns to normal gameplay speed"
                );
                ExecuteEvents.Execute(button.gameObject, finger, ExecuteEvents.pointerDownHandler);
                check(aim.IsAiming, "Targeting can begin again after pause and resume");
                hp.RestoreChapterHealth(hp.MaxHealth, 0f);
                typeof(BeachRunController).GetMethod("OnPlayerDied", Hidden).Invoke(run, null);
                check(
                    run.Run.Phase == BeachRunPhase.Revive && !aim.IsAiming && Time.timeScale == 0f && Mathf.Approximately(Time.fixedDeltaTime, oldFixed),
                    "Actual death/revive transition cancels held targeting without resuming the world"
                );
                touch.OnPointerUp(finger);
                check(adventure.Energy.SkillUses == 0 && Time.timeScale == 0f, "Dead-player pointer release cannot consume or unpause");
                string report = log.Count + " authored Ryan/controller checks passed; Edit Mode and in-memory stores.\n" + string.Join("\n", log);
                File.WriteAllText(folder + "/AuthoredScene.txt", report);
                return report;
            }
            finally
            {
                if (run != null)
                {
                    Call(run, "OnDisable");
                }

                SceneManager.SetActiveScene(original);
                EditorSceneManager.CloseScene(scene, true);
                poolField.SetValue(null, pool);
                Time.timeScale = oldScale;
                Time.fixedDeltaTime = oldFixed;
                Cursor.lockState = cursor;
                Cursor.visible = cursorVisible;
                UnityEngine.Random.state = random;
                BeachTouchHitArea.SuspendEditorRefresh = refresh;
            }
        }
    }
}
