using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PresentationSmoke
{
    private static readonly List<BeachSkillVisual> skills = new List<BeachSkillVisual>();
    private static GameObject owner;
    private static BeachAttackWarning warning;
    private static float nextBurst;
    private static float nextArc;
    private static int bursts;
    private static int beginFrame;
    private static string[] saves;
    private static readonly string[] keys = { BeachSaveRepository.Key, BeachSaveRepository.BackupKey, BeachProfileRepository.Key, BeachProfileRepository.BackupKey };

    public static string Prepare()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Edit Mode required");
        var current = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (current.isDirty) throw new Exception("Refusing to close dirty original scene");
        File.WriteAllText(".utmp/presentation-smoke-original-scene.txt", current.path);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Presentation smoke camera").AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.transform.position = new Vector3(0f, 13f, -16f);
        camera.transform.LookAt(new Vector3(0f, 0f, 4f));
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.09f, 0.19f, 0.22f);
        camera.fieldOfView = 50f;
        var sun = new GameObject("Presentation smoke sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.1f;
        sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Neutral combat floor";
        ground.transform.position = new Vector3(0f, -0.05f, 4f);
        ground.transform.localScale = new Vector3(4f, 1f, 4f);
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.color = new Color(0.33f, 0.38f, 0.36f);
        ground.GetComponent<Renderer>().sharedMaterial = material;
        return "Prepared isolated visual scene; original saved scene recorded. No menu or persistence scripts present.";
    }

    public static string Begin()
    {
        if (!Application.isPlaying) throw new Exception("Play Mode required");
        saves = keys.Select(k => (PlayerPrefs.HasKey(k) ? "P:" : "A:") + PlayerPrefs.GetString(k, "")).ToArray();
        owner = new GameObject("Presentation smoke visual owner");
        beginFrame = Time.frameCount;
        nextBurst = nextArc = 0f;
        bursts = 0;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
        Tick();
        return "Live effects started at frame " + beginFrame;
    }

    private static void Tick()
    {
        if (!Application.isPlaying || owner == null) return;
        float now = Time.time;
        BeachAttackWarning.Show(ref warning, owner.transform, new Vector3(-6f, 0f, 3f), 3f, now % 3f >= 1.5f);
        if (now >= nextBurst)
        {
            var cues = new[] { BeachVfx.Cue.BossClaw, BeachVfx.Cue.BossRoar, BeachVfx.Cue.BossSlam, BeachVfx.Cue.BossRain, BeachVfx.Cue.BossGust, BeachVfx.Cue.BossCharge, BeachVfx.Cue.BossGuard, BeachVfx.Cue.BossBreath };
            BeachVfx.PlayBoss(cues[bursts % cues.Length], new Vector3(5f, 0.12f, 4f), Vector3.forward, 0.7f, owner.transform);
            BeachVfx.Play(BeachVfx.Cue.ArtilleryBurst, new Vector3(-6f, 0.1f, 3f));
            BeachAbilityRing.Create(new Vector3(-6f, 0f, 3f), new Color(1f, 0.42f, 0.12f), 3f);
            var coil = BeachSkillVisual.Create("Runtime overclock presentation", null, new Vector3(0f, 0f, 1f), new Color(1f, 0.6f, 0.15f, 0.8f), 1.8f);
            coil.Ring("Low coil", 0.9f, 0.5f, new Color(1f, 0.6f, 0.15f, 0.8f), false, true);
            coil.Ring("High coil", 1f, 1.4f, new Color(1f, 0.8f, 0.3f, 0.8f), false, true);
            skills.Add(coil);
            nextBurst = now + 2.1f;
            bursts++;
        }
        if (now >= nextArc)
        {
            BeachCombatBeam.Electric(new Vector3(-1f, 1f, 5f), new Vector3(2f, 1.6f, 5f));
            nextArc = now + 0.28f;
        }
        for (int i = skills.Count - 1; i >= 0; i--)
        {
            if (!skills[i].Advance(now))
            {
                UnityEngine.Object.Destroy(skills[i].gameObject);
                skills.RemoveAt(i);
            }
        }
    }

    public static string Inspect()
    {
        var fx = UnityEngine.Object.FindObjectsOfType<BeachVfx>(true);
        return "frame=" + Time.frameCount + "; advanced=" + (Time.frameCount > beginFrame + 10) + "; bursts=" + bursts + "; pooled=" + fx.Length + "; cap=" + BeachVfx.PoolLimit + "; warning=" + (warning != null && warning.isActiveAndEnabled) + "; savesUnchanged=" + saves.SequenceEqual(keys.Select(k => (PlayerPrefs.HasKey(k) ? "P:" : "A:") + PlayerPrefs.GetString(k, "")));
    }

    public static string End()
    {
        EditorApplication.update -= Tick;
        string result = Inspect();
        File.WriteAllText("Docs/Testing/Presentation-20261025/playmode-smoke.txt", result);
        return result;
    }

    public static string FinishCurrent()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var type = assembly.GetType("PresentationSmoke");
            if (type == null) continue;
            var field = type.GetField("owner", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (field != null && field.GetValue(null) is GameObject)
                return (string)type.GetMethod("End").Invoke(null, null);
        }
        throw new Exception("No live smoke session found");
    }

    public static string Restore()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Stop Play Mode first");
        string path = File.ReadAllText(".utmp/presentation-smoke-original-scene.txt");
        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        return "Restored " + path;
    }
}
