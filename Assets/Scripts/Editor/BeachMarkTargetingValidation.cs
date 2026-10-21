using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Actual pointer, visibility and resource checks in an isolated Edit Mode scene.
/// </summary>
public static class BeachMarkTargetingValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Set(object source, string field, object value) => source.GetType().GetField(field, Hidden).SetValue(source, value);

    private static T Get<T>(object source, string field) => (T)source.GetType().GetField(field, Hidden).GetValue(source);

    private static void Call(object source, string method, params object[] args) => source.GetType().GetMethod(method, Hidden).Invoke(source, args);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var original = SceneManager.GetActiveScene();
        float scale = Time.timeScale;
        float fixedStep = Time.fixedDeltaTime;
        var cursor = Cursor.lockState;
        bool cursorVisible = Cursor.visible;
        bool oldRefresh = BeachTouchHitArea.SuspendEditorRefresh;
        var random = UnityEngine.Random.state;
        var enemies = (List<EnemyAI>)typeof(EnemyAI).GetField("activeEnemies", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        var createdEnemies = new List<EnemyAI>();
        var log = new List<string>();
        Action<bool, string> check = (ok, text) =>
        {
            if (!ok) throw new InvalidOperationException(text);
            log.Add("PASS " + text);
        };
        BeachTouchHitArea.SuspendEditorRefresh = true;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        using (new BeachValidationStorageScope())
        {
            try
            {
                Time.timeScale = 1f;
                Time.fixedDeltaTime = 0.02f;
                var actor = new GameObject("Ryan fixture", typeof(PlayerController), typeof(PlayerInputRouter));
                actor.transform.position = new Vector3(4000f, 0f, 4000f);
                var hp = actor.GetComponent<Health>();
                hp.ResetHealth();
                var weapon = actor.GetComponent<PlayerCombat>();
                var input = actor.GetComponent<PlayerInputRouter>();
                var camera = new GameObject("Fixture camera", typeof(Camera)).GetComponent<Camera>();
                camera.transform.position = actor.transform.position + new Vector3(0f, 1f, -5f);
                camera.transform.rotation = Quaternion.identity;
                camera.pixelRect = new Rect(0, 0, 1600, 900);
                camera.aspect = 1600f / 900f;
                Set(weapon, "aimCamera", camera);
                var canvas = new GameObject("Fixture canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster)).GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                var crosshair = new GameObject("Crosshair", typeof(RectTransform)).GetComponent<RectTransform>();
                crosshair.SetParent(canvas.transform, false);
                weapon.BindCrosshair(crosshair);
                var button = new GameObject("Skill", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
                button.transform.SetParent(canvas.transform, false);
                var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
                label.transform.SetParent(button.transform, false);
                label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Beach/BeachSans.asset");
                var owner = new GameObject("Run fixture", typeof(BeachRunController), typeof(BeachAdventure)).GetComponent<BeachRunController>();
                var profile = new BeachProfile {
                    selectedCharacter = "ryan"
                };
                Set(owner, "profile", profile);
                var adventure = owner.GetComponent<BeachAdventure>();
                Set(adventure, "novaButton", button);
                Set(adventure, "novaLabel", label);
                adventure.Configure(owner, actor.GetComponent<PlayerController>(), weapon, hp, input);
                owner.Run.Begin();
                input.SetGameplayEnabled(true);
                var aim = owner.GetComponent<BeachMarkTargeting>();
                var touch = button.GetComponent<BeachTouchControl>();
                Action ready = () =>
                {
                    aim.Cancel();
                    Time.timeScale = 1f;
                    Time.fixedDeltaTime = 0.02f;
                    owner.Run.Resume();
                    input.SetGameplayEnabled(true);
                    adventure.Energy.Reset();
                    Set(adventure, "novaReady", 0f);
                };
                var target = new GameObject("Visible hostile", typeof(EnemyAI), typeof(CapsuleCollider));
                var collider = target.GetComponent<CapsuleCollider>();
                collider.center = Vector3.up;
                collider.height = 2f;
                target.transform.position = actor.transform.position + Vector3.forward * 12f;
                var enemy = target.GetComponent<EnemyAI>();
                createdEnemies.Add(enemy);
                if (!enemies.Contains(enemy))
                {
                    enemies.Add(enemy);
                }

                var targetHp = target.GetComponent<Health>();
                targetHp.ResetHealth();
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "Opaque wall";
                wall.transform.position = actor.transform.position + new Vector3(0f, 1f, 6f);
                wall.transform.localScale = new Vector3(4f, 4f, 1f);
                wall.SetActive(false);
                Physics.SyncTransforms();
                var finger = new PointerEventData(null) {
                    pointerId = 17,
                    button = PointerEventData.InputButton.Left,
                    position = new Vector2(1450, 450)
                };
                var other = new PointerEventData(null) {
                    pointerId = 18,
                    button = PointerEventData.InputButton.Left
                };
                check(
                    adventure.Skill == BeachCharacterSkill.Mark && touch.Action == BeachTouchAction.Mark && touch.InputSource == input,
                    "Ryan automatically receives the held-skill touch binding"
                );
                button.onClick.Invoke();
                check(adventure.Energy.SkillUses == 0, "Click alone cannot double-cast Ryan's held skill");
                touch.OnPointerDown(finger);
                check(
                    aim.IsAiming && input.SkillTargeting && Mathf.Approximately(Time.timeScale, 0.1f) && Mathf.Approximately(Time.fixedDeltaTime, 0.002f),
                    "Pointer press slows world to ten percent and scales physics consistently"
                );
                check(
                    adventure.Energy.SkillUses == 0 && adventure.Energy.Skill == 100 && adventure.NovaRemaining == 0f,
                    "Aiming reserves neither energy nor a skill activation"
                );
                check(aim.Target == targetHp, "Visible hostile near the crosshair is selected");
                touch.OnPointerDown(other);
                touch.OnPointerUp(other);
                check(aim.IsAiming && touch.IsPressed, "A second finger cannot take ownership or release the first finger's skill");
                finger.delta = new Vector2(120f, -30f);
                touch.OnDrag(finger);
                input.SetFire(true, 42);
                input.Sample();
                check(
                    input.LookDegrees.x > 0f && input.LookDegrees.y < 0f && !input.FireHeld,
                    "Held-skill drag feeds the camera while gunfire is suppressed"
                );
                wall.SetActive(true);
                Physics.SyncTransforms();
                aim.RefreshTarget();
                check(aim.Target == null, "Opaque cover rejects the target during selection");
                wall.SetActive(false);
                target.transform.position = actor.transform.position + Vector3.forward * 45f;
                Physics.SyncTransforms();
                aim.RefreshTarget();
                check(aim.Target == null, "Enemies beyond the original forty-metre mark range are rejected");
                target.transform.position = actor.transform.position - Vector3.forward * 12f;
                Physics.SyncTransforms();
                aim.RefreshTarget();
                check(aim.Target == null, "Targets behind the camera cannot be selected");
                target.transform.position = actor.transform.position + Vector3.forward * 12f;
                Physics.SyncTransforms();
                aim.RefreshTarget();
                touch.OnPointerUp(finger);
                check(
                    !aim.IsAiming && !input.SkillTargeting && !touch.IsPressed && Time.timeScale == 1f && Mathf.Approximately(Time.fixedDeltaTime, 0.02f),
                    "Releasing the owning finger restores world and physics speed"
                );
                check(
                    adventure.Energy.SkillUses == 1 && adventure.Energy.Skill == 80 && adventure.NovaRemaining > 11f,
                    "One valid release consumes exactly one activation, twenty energy and the original cooldown"
                );
                check(
                    Get<Health>(weapon, "markedTarget") == targetHp && enemy.State == EnemyAI.AIState.Hit,
                    "Release applies the original mark and attack interruption to the selected enemy"
                );
                button.onClick.Invoke();
                touch.OnPointerUp(finger);
                check(
                    adventure.Energy.SkillUses == 1 && !aim.BeginAim(0),
                    "The following click/release cannot cast twice or bypass cooldown"
                );
                ready();
                target.SetActive(false);
                touch.OnPointerDown(finger);
                touch.OnPointerUp(finger);
                check(
                    adventure.Energy.SkillUses == 0 && adventure.NovaRemaining == 0f && Time.timeScale == 1f,
                    "An empty lock cancels with no cost or cooldown"
                );
                target.SetActive(true);
                targetHp.ResetHealth();
                Physics.SyncTransforms();
                touch.OnPointerDown(finger);
                targetHp.RestoreChapterHealth(100f, 0f);
                touch.OnPointerUp(finger);
                check(adventure.Energy.SkillUses == 0 && Time.timeScale == 1f, "An enemy dying before release cannot consume the skill");
                targetHp.ResetHealth();
                Physics.SyncTransforms();
                touch.OnPointerDown(finger);
                wall.SetActive(true);
                Physics.SyncTransforms();
                touch.OnPointerUp(finger);
                check(adventure.Energy.SkillUses == 0, "Release revalidates visibility if a wall appears after selection");
                wall.SetActive(false);
                Physics.SyncTransforms();
                touch.OnPointerDown(finger);
                owner.Run.Pause();
                Time.timeScale = 0f;
                adventure.CancelSkillTargeting();
                input.SetGameplayEnabled(false);
                touch.OnPointerUp(finger);
                check(
                    Time.timeScale == 0f && Mathf.Approximately(Time.fixedDeltaTime, 0.02f) && !aim.IsAiming && adventure.Energy.SkillUses == 0,
                    "Paused gameplay stays paused when the held finger is released"
                );
                ready();
                touch.OnPointerDown(finger);
                Call(aim, "OnApplicationFocus", false);
                touch.OnPointerUp(finger);
                check(
                    Time.timeScale == 1f && !aim.IsAiming && adventure.Energy.SkillUses == 0,
                    "Focus loss cancels without spending or leaving slow motion behind"
                );
                touch.OnPointerDown(finger);
                Call(aim, "OnApplicationPause", true);
                touch.OnPointerUp(finger);
                check(
                    Time.timeScale == 1f && !aim.IsAiming && adventure.Energy.SkillUses == 0,
                    "Application suspension cancels without spending"
                );
                touch.OnPointerDown(finger);
                Call(touch, "OnDisable");
                check(
                    Time.timeScale == 1f && !aim.IsAiming && !touch.IsPressed,
                    "Disabling the skill button releases touch ownership and slow motion"
                );
                touch.OnPointerDown(finger);
                adventure.EndStage();
                touch.OnPointerUp(finger);
                check(
                    Time.timeScale == 1f && !aim.IsAiming && adventure.Energy.SkillUses == 0,
                    "Stage teardown cancels targeting without casting"
                );
                touch.OnPointerDown(finger);
                Time.timeScale = 0.5f;
                aim.Cancel();
                touch.OnPointerUp(finger);
                check(Time.timeScale == 0.5f, "Cancellation preserves a different time owner's speed");
                Time.timeScale = 0.5f;
                Time.fixedDeltaTime = 0.01f;
                touch.OnPointerDown(finger);
                aim.Cancel();
                touch.OnPointerUp(finger);
                check(
                    Time.timeScale == 0.5f && Mathf.Approximately(Time.fixedDeltaTime, 0.01f),
                    "Cancellation restores the captured non-default time and physics settings"
                );
                ready();
                adventure.Energy.Restore(100, 100, false, false, 0, 3);
                check(!aim.BeginAim(0) && Time.timeScale == 1f, "An exhausted chapter skill cannot start free slow motion");
                ready();
                check(
                    aim.BeginAim(0) && !aim.ReleaseAim(77) && aim.IsAiming,
                    "A different input owner cannot release a keyboard targeting session"
                );
                aim.Cancel();
                for (int i = 0; i < 3; i++)
                {
                    adventure.Configure(owner, actor.GetComponent<PlayerController>(), weapon, hp, input);
                }

                profile.selectedCharacter = "casual";
                adventure.Configure(owner, actor.GetComponent<PlayerController>(), weapon, hp, input);
                ready();
                button.onClick.Invoke();
                check(
                    adventure.Skill == BeachCharacterSkill.Pulse && !aim.enabled && !touch.enabled && adventure.Energy.SkillUses == 1 && Time.timeScale == 1f,
                    "Rebinding to another character retains one normal click activation and disables held marking"
                );
                return log.Count + " Ryan targeting checks passed; isolated Edit Mode, no PlayerPrefs writes.\n" + string.Join("\n", log);
            }
            finally
            {
                foreach (var enemy in createdEnemies)
                {
                    enemies.Remove(enemy);
                }

                SceneManager.SetActiveScene(original);
                EditorSceneManager.CloseScene(scene, true);
                Time.timeScale = scale;
                Time.fixedDeltaTime = fixedStep;
                Cursor.lockState = cursor;
                Cursor.visible = cursorVisible;
                BeachTouchHitArea.SuspendEditorRefresh = oldRefresh;
                UnityEngine.Random.state = random;
            }
        }
    }
}
