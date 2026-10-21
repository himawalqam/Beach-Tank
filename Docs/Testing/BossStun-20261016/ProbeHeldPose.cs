using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BossHeldPoseProbe
{
    public static string Run()
    {
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var actor = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/BossDragons/DragonNightmare_Boss.prefab"));
            actor.SetActive(true);
            actor.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            var boss = actor.GetComponent<BeachBossController>();
            var rig = (Animator)new SerializedObject(boss).FindProperty("dragonAnimator").objectReferenceValue;
            var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
            rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            rig.Rebind();
            rig.Update(0);
            var rows = new List<string>();
            Vector3[] previous = null;
            Action<string> sample = name =>
            {
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                var points = mesh.vertices;
                float drift = previous == null ? 0 : points.Zip(previous, (a, b) => Vector3.Distance(a, b)).Max();
                rows.Add(name + " drift=" + drift + " norm=" + rig.GetCurrentAnimatorStateInfo(0).normalizedTime);
                previous = points;
                UnityEngine.Object.DestroyImmediate(mesh);
            };
            rig.Play("Idle", 0, 0.2f);
            rig.Update(0.1f);
            sample("idle");
            rig.speed = 0;
            rig.Play("Die", 0, 0.999f);
            rig.Update(0);
            sample("play + update0 frozen");
            rig.Update(0.1f);
            sample("update .1 frozen");
            rig.Update(0.5f);
            sample("update .5 frozen");
            rig.Update(0.5f);
            sample("repeat .5 frozen");
            rig.speed = 1;
            rig.Play("Idle", 0, 0.2f);
            rig.Update(0.1f);
            sample("idle again");
            rig.Play("Die", 0, 0.999f);
            rig.Update(0);
            rig.speed = 0;
            sample("play before freezing");
            rig.Update(0.1f);
            sample("after update .1");
            rig.Update(0.5f);
            sample("after update .5");
            actor.transform.position = new Vector3(10000, 0, 10000);
            var target = new GameObject("probe target", typeof(CapsuleCollider), typeof(Health));
            target.GetComponent<Health>().ResetHealth();
            target.transform.position = actor.transform.position + Vector3.forward * 12f;
            var ai = actor.GetComponent<EnemyAI>();
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            typeof(EnemyAI).GetMethod("Awake", flags).Invoke(ai, null);
            ai.ConfigureTarget(target.transform, null);
            rig.speed = 1;
            boss.Configure(1, target.transform, null, null, 4);
            rig.Play("Idle", 0, 0);
            rig.Update(0);
            sample("boss idle");
            boss.Health.TakeDamage(boss.Health.MaxHealth * 0.26f);
            sample("stun start");
            boss.SetEncounterActive(false);
            boss.TickEncounter(100, 1);
            rig.Update(1);
            sample("paused");
            boss.SetEncounterActive(true);
            boss.TickEncounter(101.21f, 1.21f);
            sample("stun final");
            var camera = new GameObject("probe camera").AddComponent<Camera>();
            camera.transform.position = actor.transform.position + new Vector3(8, 5, 10);
            camera.transform.LookAt(actor.transform.position + Vector3.up * 1.5f);
            var rt = new RenderTexture(900, 650, 24);
            camera.targetTexture = rt;
            camera.Render();
            sample("after render");
            ai.ArchetypeFace(-Vector3.forward);
            typeof(EnemyAI).GetMethod("Face", flags).Invoke(ai, new object[] { -Vector3.forward });
            typeof(EnemyAI).GetMethod("Update", flags).Invoke(ai, null);
            sample("after AI");
            boss.Health.TakeDamage(1);
            sample("after damage");
            rig.Update(0.5f);
            sample("after update .5");
            boss.TickEncounter(102.2f, 0.99f);
            sample("after tick .99");
            camera.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
            return string.Join("\n", rows);
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
