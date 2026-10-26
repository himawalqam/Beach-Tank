using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HudDesignCapture
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Call(object o, string name) => o.GetType().GetMethod(name, Hidden).Invoke(o, null);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var original = SceneManager.GetActiveScene();
        var cursor = Cursor.lockState;
        bool visible = Cursor.visible;
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            foreach (var canvas in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true)))
            {
                canvas.enabled = false;
            }

            var source = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)).Single();
            var camera = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First(c => c.CompareTag("MainCamera"));
            var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachEditorAssets.CharactersPath);
            var actor = UnityEngine.Object.Instantiate(catalog.Find(BeachCharacterCatalog.DefaultId).playerPrefab);
            actor.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            source.gameObject.SetActive(false);
            var a = actor.GetComponent<Animator>();
            a.Rebind();
            a.Update(0);
            actor.GetComponent<Health>().ResetHealth();
            var anim = actor.GetComponent<PlayerAnimation>();
            var combat = actor.GetComponent<PlayerCombat>();
            var player = actor.GetComponent<PlayerController>();
            Call(anim, "Awake");
            Call(combat, "Awake");
            Call(player, "Awake");
            typeof(PlayerCombat).GetField("aimCamera", Hidden).SetValue(combat, camera);
            combat.ConfigureAdventure(0, 1);
            var rig = actor.GetComponent<PlayerWeaponPose>();
            for (int i = 0; i < 30; i++)
            {
                anim.StepLayerWeights(0.02f);
                if (rig != null)
                {
                    rig.StepPose(0.02f);
                }

                a.Play(anim.MovementStateName(PlayerMovementAnimation.Idle), 0, 0.3f);
                a.Play("Idle_Shoot_Ar", 1, 0.4f);
                a.Update(0.02f);
            }

            var target = new RenderTexture(1600, 900, 24);
            var previousTarget = camera.targetTexture;
            var previous = RenderTexture.active;
            var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                Directory.CreateDirectory("Docs/Design/HUD-20261016");
                File.WriteAllBytes("Docs/Design/HUD-20261016/Gameplay-Background.jpg", image.EncodeToJPG(83));
            }
            finally
            {
                camera.targetTexture = previousTarget;
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(image);
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }

            return "Captured clean gameplay background with default character; no scene or asset saved.";
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            Cursor.lockState = cursor;
            Cursor.visible = visible;
            BeachTouchHitArea.SuspendEditorRefresh = refresh;
        }
    }
}
