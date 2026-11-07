using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Asset, direction, bounded replay and cancellation checks without entering Play Mode.
/// </summary>
public static class BeachBossFeedbackValidation
{
    public const string Folder = "Docs/Testing/BossShop-20261017";

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        Directory.CreateDirectory(Folder);
        var report = new List<string>();
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok) throw new InvalidOperationException(label);
            report.Add("PASS " + label);
        };
        check(
            EnemyAI.IsBackingUp(new Vector3(0, 0, -3)) && !EnemyAI.IsBackingUp(new Vector3(0, 0, 3)) && !EnemyAI.IsBackingUp(new Vector3(3, 0, 0)),
            "Backward, forward and lateral motion select distinct directions"
        );
        foreach (string kind in new[] { "Nightmare", "SoulEater", "TerrorBringer", "Usurper" })
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Gameplay/BossDragons/Dragon" + kind + ".controller");
            var state = controller.layers[0].stateMachine.states.Single(s => s.state.name == "Walk Back").state;
            check(
                state.motion != null && (kind == "Nightmare" ? AssetDatabase.GetAssetPath(state.motion).EndsWith("walkBack.fbx") : state.speed < 0),
                kind + " uses native backward motion or a reversed walk state"
            );
        }

        foreach (BeachDragonKind kind in Enum.GetValues(typeof(BeachDragonKind)))
        {
            for (int i = 0; i < BeachBossController.DragonSkillCount(kind); i++)
            {
                var skill = BeachBossController.DragonSkillAt(kind, i);
                check(
                    Resources.Load<GameObject>("BeachBoss/" + BeachBossController.SkillEffect(skill)) != null,
                    kind + " / " + skill + " has an authored effect"
                );
                check(
                    AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Boss/" + BeachBossController.SkillSound(skill) + ".wav") != null,
                    kind + " / " + skill + " has matching audio"
                );
            }
        }

        var original = SceneManager.GetActiveScene();
        var fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(fixture);
        var random = UnityEngine.Random.state;
        try
        {
            var owner = new GameObject("Effect cancellation owner");
            foreach (string kind in new[] { "Nightmare", "SoulEater", "TerrorBringer", "Usurper" })
            {
                var actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/BossDragons/Dragon" + kind + "_Boss.prefab"));
                try
                {
                    var animator = (Animator)new SerializedObject(actor.GetComponent<BeachBossController>()).FindProperty("dragonAnimator").objectReferenceValue;
                    animator.enabled = true;
                    animator.speed = 1;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Rebind();
                    animator.Update(0);
                    animator.Play("Walk Back", 0, 0.8f);
                    animator.Update(0f);
                    animator.Update(0.1f);
                    float time = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                    var bones = animator.GetComponentsInChildren<Transform>();
                    var actual = bones.Select(b => b.localRotation).ToArray();
                    var controller = (AnimatorController)animator.runtimeAnimatorController;
                    var clip = (AnimationClip)controller.layers[0].stateMachine.states.Single(s => s.state.name == "Walk Back").state.motion;
                    clip.SampleAnimation(animator.gameObject, Mathf.Repeat(kind == "Nightmare" ? time : -time, 1) * clip.length);
                    float error = bones.Select((b, i) => Quaternion.Angle(actual[i], b.localRotation)).Average();
                    check(error < 0.1f, kind + " actual bone pose matches the native/reversed backward clip (mean error " + error + ")");
                }
                finally
                {
                    Object.DestroyImmediate(actor);
                }
            }

            foreach (BeachVfx.Cue cue in Enum.GetValues(typeof(BeachVfx.Cue)))
            {
                if (cue >= BeachVfx.Cue.BossClaw && cue <= BeachVfx.Cue.BossRain)
                {
                    string path = "Assets/Resources/BeachBoss/" + cue + ".prefab";
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    check(prefab != null, cue + " prefab exists");
                    check(
                        AssetDatabase.GetDependencies(path).Any(p => p.StartsWith("Assets/ThirdParty/KenneyBossSamples/")),
                        cue + " uses downloaded Kenney assets"
                    );
                    foreach (var ps in prefab.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        check(!ps.main.loop && ps.main.maxParticles <= 64, cue + " has bounded one-shot particles: " + ps.name);
                    }

                    foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
                    {
                        check(
                            renderer.sharedMaterial != null && renderer.sharedMaterial.shader != null && renderer.sharedMaterial.shader.isSupported,
                            cue + " has a supported material"
                        );
                    }
                }
            }

            var flags = BindingFlags.NonPublic | BindingFlags.Static;
            typeof(BeachVfx).GetMethod("WarmPool", flags).Invoke(null, null);
            var pool = (IList)typeof(BeachVfx).GetField("pool", flags).GetValue(null);
            int prewarmed = pool.Count;
            check(prewarmed >= 73 && prewarmed <= BeachVfx.PoolLimit, "Every authored effect prewarms within the shared cap");
            var activate = typeof(BeachVfx).GetMethod("Activate", flags);
            for (int i = 0; i < 20; i++)
            {
                activate.Invoke(
                    null,
                    new object[] { BeachVfx.Cue.BossRain, Vector3.zero, Vector3.forward, 100f, 1f, owner.transform, true });
            }

            check(pool.Count == prewarmed, "Overlapping air strikes reuse the prewarmed pool");
            check(
                pool.Cast<BeachVfx>().Count(p => p.gameObject.activeSelf) == 4,
                "Air-strike feedback has four concurrent slots under saturation"
            );
            BeachVfx.StopBoss(owner.transform);
            check(
                pool.Cast<BeachVfx>().All(p => !p.gameObject.activeSelf),
                "Boss cancellation immediately clears owned particles and meshes"
            );
            bool replay = (bool)activate.Invoke(
                null,
                new object[] { BeachVfx.Cue.BossRain, Vector3.zero, Vector3.forward, 101f, 0.5f, owner.transform, true });
            check(replay, "Cancelled effect slot can be reused without stale cooldown");
            BeachVfx.StopBoss(owner.transform);
            CaptureEffects(fixture);
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(fixture, true);
            UnityEngine.Random.state = random;
        }

        foreach (string path in new[] { "Assets/Scenes/BeachMainMenu.unity", "Assets/Scenes/SampleScene.unity" })
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            }

            try
            {
                foreach (var soundscape in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachAudio>(true)))
                {
                    var sounds = new SerializedObject(soundscape).FindProperty("sounds");
                    for (int cue = (int)BeachAudioCue.BossTell; cue < Enum.GetValues(typeof(BeachAudioCue)).Length; cue++)
                    {
                        var entries = Enumerable.Range(0, sounds.arraySize).Select(i => sounds.GetArrayElementAtIndex(i)).Where(p => p.FindPropertyRelative("cue").intValue == cue).ToArray();
                        check(
                            entries.Length == 1 && entries[0].FindPropertyRelative("clip").objectReferenceValue != null,
                            path + " binds one clip for " + (BeachAudioCue)cue
                        );
                        check(entries[0].FindPropertyRelative("gain").floatValue <= 0.45f, "Boss cue stays below the authored mix ceiling");
                    }
                }
            }
            finally
            {
                if (opened)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        check(!EditorApplication.isPlaying, "Play Mode was never entered");
        File.WriteAllText(Folder + "/BossFeedback-Validation.txt", string.Join("\n", report));
        return report.Count + " boss feedback checks passed in Edit Mode";
    }

    private static void CaptureEffects(Scene fixture)
    {
        var camera = new GameObject("Effects preview camera").AddComponent<Camera>();
        camera.transform.SetPositionAndRotation(new Vector3(0, 22, -22), Quaternion.Euler(45, 0, 0));
        camera.orthographic = true;
        camera.orthographicSize = 17;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.13f, 0.22f, 0.27f);
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 100;
        int i = 0;
        foreach (BeachVfx.Cue cue in Enum.GetValues(typeof(BeachVfx.Cue)))
        {
            if (cue >= BeachVfx.Cue.BossClaw && cue <= BeachVfx.Cue.BossRain)
            {
                var root = Object.Instantiate(
                    Resources.Load<GameObject>("BeachBoss/" + cue),
                    new Vector3((i % 3 - 1) * 12f, 0, (1 - i / 3) * 12f),
                    Quaternion.identity
                );
                i++;
                foreach (var mesh in root.GetComponentsInChildren<MeshFxPlayer>())
                {
                    mesh.Evaluate(0.28f);
                }

                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>())
                {
                    ps.useAutoRandomSeed = false;
                    ps.randomSeed = 137;
                    ps.Simulate(0.28f, false, true, true);
                }
            }
        }

        var target = new RenderTexture(1400, 1000, 24);
        camera.targetTexture = target;
        var previous = RenderTexture.active;
        var texture = new Texture2D(1400, 1000, TextureFormat.RGB24, false);
        try
        {
            camera.Render();
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, 1400, 1000), 0, 0);
            texture.Apply();
            File.WriteAllBytes(Folder + "/BossEffects.png", texture.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(texture);
        }
    }
}
