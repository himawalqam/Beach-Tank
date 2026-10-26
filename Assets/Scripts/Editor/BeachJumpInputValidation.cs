using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Real prefab regression checks for input-owned jump animations, without saving scenes or entering Play Mode.
/// </summary>
public static class BeachJumpInputValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Hidden).SetValue(target, value);

    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Hidden).GetValue(target);

    private static void Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Hidden).Invoke(target, args);

    [MenuItem("Tools/Beach/Validate Input Only Jump (Edit Mode)")]
    private static void Menu() => Debug.Log(Validate());

    public static string Validate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Idle Edit Mode required.");
        int checks = 0;
        int avatars = 0;
        Action<bool, string> check = (valid, label) =>
        {
            if (!valid) throw new InvalidOperationException("Input-only jump: " + label);
            checks++;
        };
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            foreach (var source in BeachEditorAssets.CharacterSources)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeachEditorAssets.CharacterFolder + "User_" + source.slug + "_Player.prefab");
                check(prefab != null, source.slug + " prefab");
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                try
                {
                    var movement = actor.GetComponent<PlayerController>();
                    var animation = actor.GetComponent<PlayerAnimation>();
                    var animator = actor.GetComponent<Animator>();
                    actor.GetComponent<Health>().ResetHealth();
                    Call(actor.GetComponent<PlayerCombat>(), "Awake");
                    Call(movement, "Awake");
                    Call(animation, "Awake");
                    animation.ResetForRun();
                    var kind = typeof(PlayerController).GetNestedType("MovementState", BindingFlags.NonPublic);
                    Action<string> state = name => Set(movement, "movementState", Enum.Parse(kind, name));
                    Action<PlayerMovementAnimation, string> expect = (expected, label) =>
                    {
                        Call(movement, "UpdateAnimation");
                        for (int i = 0; i < 16; i++)
                        {
                            animation.StepLayerWeights(0.02f);
                            animator.Update(0.02f);
                        }

                        check(
                            animator.GetCurrentAnimatorStateInfo(0).IsName(animation.MovementStateName(expected)),
                            source.slug + " " + label
                        );
                    };
                    movement.ResetForRun(actor.transform.position, actor.transform.rotation);
                    expect(PlayerMovementAnimation.Idle, "spawn settling stays idle");
                    state("Grounded");
                    Call(movement, "UpdateMovementState", CollisionFlags.None);
                    check(
                        movement.IsAirborne && !Get<bool>(movement, "isJumping"),
                        source.slug + " ledge keeps falling physics without jump input"
                    );
                    Call(movement, "CalculateGravityAndJump", false);
                    check(Get<float>(movement, "verticalVelocity") <= 0f, source.slug + " no passive upward impulse");
                    expect(PlayerMovementAnimation.Idle, "passive drop stays idle");
                    Set(movement, "planarVelocity", Vector3.forward * 2f);
                    expect(PlayerMovementAnimation.Walk, "uneven walking stays walk");
                    Set(movement, "isRunning", true);
                    expect(PlayerMovementAnimation.Run, "uneven running stays run");
                    Set(movement, "isDucking", true);
                    expect(PlayerMovementAnimation.Crouch, "passive drop keeps crouch");
                    Set(movement, "isDucking", false);
                    Set(movement, "isRunning", false);
                    Set(movement, "planarVelocity", Vector3.zero);
                    state("Grounded");
                    Set(movement, "verticalVelocity", -2f);
                    Call(movement, "CalculateGravityAndJump", true);
                    check(
                        Get<bool>(movement, "isJumping") && Get<bool>(movement, "jumpConsumed") && Get<float>(movement, "verticalVelocity") > 0f,
                        source.slug + " pressed jump starts ascent"
                    );
                    expect(PlayerMovementAnimation.Jump, "accepted jump plays jump");
                    float ascent = Get<float>(movement, "verticalVelocity");
                    Call(movement, "TryStartJump");
                    check(Get<float>(movement, "verticalVelocity") == ascent, source.slug + " no repeated midair jump");
                    Set(movement, "verticalVelocity", 0f);
                    Call(movement, "CalculateGravityAndJump", false);
                    expect(PlayerMovementAnimation.Fall, "manual jump apex plays fall");
                    state("Jumping");
                    Set(movement, "verticalVelocity", 1f);
                    Call(movement, "UpdateMovementState", CollisionFlags.Above);
                    check(Get<float>(movement, "verticalVelocity") == 0f, source.slug + " ceiling stops ascent");
                    expect(PlayerMovementAnimation.Fall, "ceiling keeps manual fall");
                    Call(movement, "UpdateMovementState", CollisionFlags.Below);
                    check(
                        !movement.IsAirborne && !Get<bool>(movement, "isJumping") && !Get<bool>(movement, "jumpConsumed"),
                        source.slug + " landing clears manual jump ownership"
                    );
                    expect(PlayerMovementAnimation.Idle, "landing returns to idle");
                    Call(movement, "UpdateMovementState", CollisionFlags.None);
                    expect(PlayerMovementAnimation.Idle, "next ledge cannot reuse previous jump");
                    var profile = animation.Profile;
                    Set(animation, "profile", null);
                    check(
                        animation.MovementStateName(PlayerMovementAnimation.Jump) == "Jump" && animation.MovementStateName(PlayerMovementAnimation.Fall) == "Fall",
                        source.slug + " fallback separates jump and fall"
                    );
                    Set(animation, "profile", profile);
                    check(
                        animator.HasState(0, Animator.StringToHash(animation.MovementStateName(PlayerMovementAnimation.Fall))),
                        source.slug + " actual fall state exists"
                    );
                    avatars++;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }

        return checks + " input-only jump checks passed across " + avatars + " real avatar prefabs; no scene, wallet or profile writes.";
    }
}
