using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

public static class ValidateGraphs
{
    private static readonly List<string> log = new List<string>();

    private static void Check(bool ok, string text)
    {
        if (!ok) throw new InvalidOperationException(text);
        log.Add("PASS " + text);
    }

    private static void Call(object target, string name) => target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);

    private static void Step(PlayerAnimation animation, Animator animator, float seconds = 0.4f)
    {
        for (int i = 0; i < Mathf.CeilToInt(seconds / 0.02f); i++)
        {
            animation.StepLayerWeights(0.02f);
            animator.Update(0.02f);
        }
    }

    private static void State(Animator a, int layer, string expected, string label)
    {
        Check(
            a.GetCurrentAnimatorStateInfo(layer).IsName(expected) && !a.IsInTransition(layer),
            label + ": expected " + expected + ", actual hash " + a.GetCurrentAnimatorStateInfo(layer).shortNameHash
        );
    }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        log.Clear();
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
            foreach (var entry in catalog.characters.Where(e => e.Available))
            {
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(entry.playerPrefab, scene);
                try
                {
                    var a = actor.GetComponent<Animator>();
                    a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    a.applyRootMotion = false;
                    var animation = actor.GetComponent<PlayerAnimation>();
                    var combat = actor.GetComponent<PlayerCombat>();
                    actor.GetComponent<Health>().ResetHealth();
                    Call(combat, "Awake");
                    Call(actor.GetComponent<PlayerController>(), "Awake");
                    Call(animation, "Awake");
                    combat.ConfigureAdventure(0, 1);
                    combat.ApplyRunStats(new BeachRunModel(), 0);
                    Check(animation.UsesAnimatorGraph && a.GetBool("GraphEnabled"), entry.id + " actual graph enabled");
                    animation.ResetForRun();
                    Step(animation, a);
                    foreach (PlayerMovementAnimation movement in Enum.GetValues(typeof(PlayerMovementAnimation)))
                    {
                        if (movement == PlayerMovementAnimation.Walk)
                        {
                            animation.PlayLocomotion(Vector2.right);
                        }
                        else
                        {
                            animation.PlayMovement(movement);
                        }

                        Step(animation, a);
                        State(a, 0, animation.MovementStateName(movement), entry.id + " movement " + movement);
                    }

                    foreach (FireMode mode in Enum.GetValues(typeof(FireMode)))
                    {
                        animation.PlayMovement(PlayerMovementAnimation.Idle);
                        Step(animation, a);
                        animation.PlayShot(mode);
                        Step(animation, a);
                        string stationary = animation.UsesNativeWeaponAnimations ? PlayerAnimation.NativeIdleFireState : PlayerAnimation.StandingFireState;
                        State(
                            a,
                            0,
                            animation.UsesNativeWeaponAnimations ? "Idle_Guard_AR" : PlayerAnimation.StandingFireState,
                            entry.id + " stationary base " + mode
                        );
                        State(a, 1, stationary, entry.id + " stationary upper " + mode);
                        Check(animation.IsWeaponFiring, entry.id + " firing status " + mode);
                        float before = a.GetCurrentAnimatorStateInfo(1).normalizedTime;
                        animation.PlayShot(mode);
                        Step(animation, a, 0.04f);
                        Check(
                            a.GetCurrentAnimatorStateInfo(1).normalizedTime < before,
                            entry.id + " repeated shot restarts through trigger " + mode
                        );
                        animation.PlayLocomotion(Vector2.up);
                        Step(animation, a);
                        State(a, 0, animation.MovementStateName(PlayerMovementAnimation.Walk), entry.id + " firing walk base " + mode);
                        string moving = mode == FireMode.Single ? "Shoot_SingleShot_AR" : mode == FireMode.Burst ? "Shoot_BurstShot_AR" : "Shoot_Autoshot_AR";
                        State(a, 1, moving, entry.id + " firing walk upper " + mode);
                        animation.PlayMovement(PlayerMovementAnimation.Idle);
                        Step(animation, a);
                        State(a, 1, stationary, entry.id + " firing stop walk " + mode);
                        animation.StopLayer(1);
                        Step(animation, a);
                        State(a, 0, animation.MovementStateName(PlayerMovementAnimation.Idle), entry.id + " release restores base " + mode);
                        State(
                            a,
                            1,
                            animation.UsesNativeWeaponAnimations ? "Empty" : "Idle_Shoot_Ar",
                            entry.id + " release restores upper " + mode
                        );
                    }

                    animation.PlayForce("Reload", 1);
                    Step(animation, a);
                    State(a, 1, "Reload", entry.id + " reload connection");
                    animation.StopLayer(1);
                    Step(animation, a);
                    if (animation.PlayGetHit())
                    {
                        Step(animation, a, 0.1f);
                        State(a, 0, "GetHit", entry.id + " hit interrupt");
                        Step(animation, a, 1f);
                        State(a, 0, animation.MovementStateName(PlayerMovementAnimation.Idle), entry.id + " hit recovery connection");
                    }

                    animation.PlayShot(FireMode.Auto);
                    Step(animation, a);
                    animation.PlayForce("Die");
                    Step(animation, a);
                    State(a, 0, "Die", entry.id + " death interrupts fire");
                    State(a, 1, "Empty", entry.id + " death clears upper");
                    actor.GetComponent<Health>().ResetHealth();
                    animation.ResetForRun();
                    Step(animation, a);
                    State(a, 0, animation.MovementStateName(PlayerMovementAnimation.Idle), entry.id + " reset after death");
                    // Prove the controller can switch states from Inspector parameters without the adapter choosing state names.
                    a.SetInteger("Movement", 2);
                    for (int i = 0; i < 20; i++)
                    {
                        a.Update(0.02f);
                    }

                    State(
                        a,
                        0,
                        animation.MovementStateName(PlayerMovementAnimation.Run),
                        entry.id + " graph responds directly to Movement parameter"
                    );
                    a.SetBool("Dead", true);
                    for (int i = 0; i < 20; i++)
                    {
                        a.Update(0.02f);
                    }

                    State(a, 0, "Die", entry.id + " graph responds directly to Dead parameter");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }

            string source = File.ReadAllText("Assets/Scripts/Player/PlayerAnimation.cs");
            Check(
                !source.Contains("animator.Play(") && !source.Contains("animator.CrossFade"),
                "Runtime adapter never directly plays or crossfades Animator states"
            );
            string report = log.Count + " actual Animator graph checks passed.\n" + string.Join("\n", log);
            File.WriteAllText("Docs/Testing/MenuAmmoGraph-20261020/Graphs.txt", report);
            return report.Split('\n')[0];
        }
        catch (Exception e)
        {
            File.WriteAllText("Docs/Testing/MenuAmmoGraph-20261020/GraphFailure.txt", e + "\n" + string.Join("\n", log));
            throw;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}
