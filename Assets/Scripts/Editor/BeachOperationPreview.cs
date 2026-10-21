using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Disposable static art/placement captures; never plays the game or saves scenes.
/// </summary>
public static class BeachOperationPreview
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    public static string Capture()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var original = SceneManager.GetActiveScene();
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !battle.isLoaded;
        if (opened)
        {
            battle = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        }

        var host = new GameObject("Operation static preview");
        var avatar = new GameObject("Static preview avatar");
        var cameraRoot = new GameObject("Operation preview camera");
        var target = new RenderTexture(1600, 900, 24);
        var oldTarget = RenderTexture.active;
        GameObject dragon = null;
        try
        {
            var source = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunController>(true)).Single();
            var mission = host.AddComponent<BeachChapterMission>();
            foreach (var field in typeof(BeachChapterMission).GetFields(Hidden))
            {
                if (field.IsDefined(typeof(SerializeField), false))
                {
                    field.SetValue(mission, field.GetValue(source.GetComponent<BeachChapterMission>()));
                }
            }

            var hp = avatar.AddComponent<Health>();
            hp.ResetHealth();
            avatar.transform.position = Get<PlayerController>(source, "player").transform.position;
            mission.Configure(Get<EnemyDirector>(source, "director"), avatar.transform, hp, Get<PlayerWaterRefuge>(source, "waterRefuge"));
            var camera = cameraRoot.AddComponent<Camera>();
            camera.enabled = false;
            camera.fieldOfView = 42f;
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 180f;
            camera.targetTexture = target;
            Directory.CreateDirectory("Builds/Android/OperationsV2-0.5.0/Previews");
            foreach (int chapter in new[] { 5, 6, 8, 25 })
            {
                int wave = chapter == 5 || chapter == 25 ? 2 : 1;
                mission.ResetOperationCampaign(chapter, null);
                mission.Begin(chapter, wave);
                var center = Get<BeachTownLayout>(mission, "townLayout").Route(chapter, wave).center;
                cameraRoot.transform.position = center + new Vector3(24f, 30f, -29f);
                cameraRoot.transform.LookAt(center + Vector3.up * 2f);
                if (chapter == 25)
                {
                    var prefab = Get<GameObject[]>(Get<EnemyDirector>(source, "director"), "bossPrefabs")[2];
                    dragon = UnityEngine.Object.Instantiate(prefab, center + new Vector3(1f, 2f, 7f), Quaternion.Euler(0, 150, 0));
                    foreach (var behaviour in dragon.GetComponentsInChildren<MonoBehaviour>())
                    {
                        behaviour.enabled = false;
                    }

                    foreach (var agent in dragon.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>())
                    {
                        agent.enabled = false;
                    }
                }

                foreach (var text in Get<GameObject>(mission, "missionRoot").GetComponentsInChildren<TMPro.TextMeshPro>())
                {
                    text.transform.rotation = camera.transform.rotation;
                    text.ForceMeshUpdate();
                }

                camera.Render();
                RenderTexture.active = target;
                var pixels = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                pixels.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                pixels.Apply();
                File.WriteAllBytes("Builds/Android/OperationsV2-0.5.0/Previews/chapter-" + chapter + ".png", pixels.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(pixels);
                if (dragon != null)
                {
                    UnityEngine.Object.DestroyImmediate(dragon);
                    dragon = null;
                }
            }

            return "Four static real-scene captures saved; no Play Mode.";
        }
        finally
        {
            var mission = host.GetComponent<BeachChapterMission>();
            if (mission != null)
            {
                mission.End();
            }

            if (dragon != null)
            {
                UnityEngine.Object.DestroyImmediate(dragon);
            }

            RenderTexture.active = oldTarget;
            cameraRoot.GetComponent<Camera>().targetTexture = null;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(avatar);
            UnityEngine.Object.DestroyImmediate(cameraRoot);
            SceneManager.SetActiveScene(original);
            if (opened)
            {
                EditorSceneManager.CloseScene(battle, true);
            }
        }
    }
}
