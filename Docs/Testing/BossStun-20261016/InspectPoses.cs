using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BossStunPoseInspection
{
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Edit Mode required";
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        GameObject actor = null;
        RenderTexture texture = null;
        try
        {
            SceneManager.SetActiveScene(scene);
            actor = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/BossDragons/DragonNightmare_Boss.prefab"));
            actor.SetActive(true);
            actor.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            foreach (var t in actor.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = 30;
            }

            var boss = actor.GetComponent<BeachBossController>();
            var rig = (Animator)new SerializedObject(boss).FindProperty("dragonAnimator").objectReferenceValue;
            rig.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            rig.applyRootMotion = false;
            rig.Rebind();
            rig.Update(0);
            var camera = new GameObject("Pose preview").AddComponent<Camera>();
            camera.cullingMask = 1 << 30;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.11f, 0.14f);
            camera.orthographic = true;
            camera.orthographicSize = 5f;
            camera.transform.position = new Vector3(8, 5, 10);
            camera.transform.LookAt(Vector3.up * 1.5f);
            var light = new GameObject("Pose light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.cullingMask = 1 << 30;
            light.transform.rotation = Quaternion.Euler(40, -35, 0);
            texture = new RenderTexture(900, 650, 24);
            camera.targetTexture = texture;
            var rows = new List<string>();
            foreach (string state in new[] { "Idle", "Get Hit", "Sleep", "Die" })
            {
                rig.Play(state, 0, state == "Idle" ? 0.2f : 0.999f);
                rig.Update(0);
                camera.Render();
                var previous = RenderTexture.active;
                RenderTexture.active = texture;
                var image = new Texture2D(900, 650, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 900, 650), 0, 0);
                image.Apply();
                string path = "Docs/Testing/BossStun-20261016/Pose-" + state.Replace(" ", "") + ".png";
                File.WriteAllBytes(path, image.EncodeToPNG());
                Object.DestroyImmediate(image);
                RenderTexture.active = previous;
                var mesh = new Mesh();
                var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
                skin.BakeMesh(mesh, true);
                var points = mesh.vertices.Select(skin.transform.TransformPoint).ToArray();
                var bounds = new Bounds(points[0], Vector3.zero);
                foreach (var p in points)
                {
                    bounds.Encapsulate(p);
                }

                rows.Add(state + " bounds=" + bounds);
                Object.DestroyImmediate(mesh);
            }

            return string.Join("\n", rows);
        }
        finally
        {
            foreach (var camera in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>()))
            {
                camera.targetTexture = null;
            }

            if (texture != null)
            {
                texture.Release();
                Object.DestroyImmediate(texture);
            }

            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
