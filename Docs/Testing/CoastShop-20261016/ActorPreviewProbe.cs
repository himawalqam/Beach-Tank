using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CoastActorPreviewProbe
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Call(object o, string name) => o.GetType().GetMethod(name, Hidden).Invoke(o, null);

    public static string Run()
    {
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        var log = new System.Collections.Generic.List<string>();
        var cursor = Cursor.lockState;
        bool visible = Cursor.visible;
        try
        {
            var camera = new GameObject("Actor render").AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 1.2f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.75f, 0.84f, 0.87f);
            camera.cullingMask = 1 << 30;
            var aim = new GameObject("Aim camera").AddComponent<Camera>();
            aim.enabled = false;
            aim.transform.position = new Vector3(0, 1.4f, -3);
            var light = new GameObject("Softbox").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.5f;
            light.transform.rotation = Quaternion.Euler(35, -40, 0);
            light.cullingMask = 1 << 30;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.gray;
            var target = new RenderTexture(720, 720, 24);
            camera.targetTexture = target;
            var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachEditorAssets.CharactersPath);
            try
            {
                foreach (string id in new[] { BeachCharacterCatalog.DefaultId, "polyart" })
                {
                    var actor = UnityEngine.Object.Instantiate(catalog.Find(id).playerPrefab);
                    actor.transform.position = Vector3.zero;
                    actor.transform.rotation = Quaternion.identity;
                    try
                    {
                        var a = actor.GetComponent<Animator>();
                        a.Rebind();
                        a.Update(0);
                        var combat = actor.GetComponent<PlayerCombat>();
                        var player = actor.GetComponent<PlayerController>();
                        var anim = actor.GetComponent<PlayerAnimation>();
                        var rig = actor.GetComponent<PlayerWeaponPose>();
                        actor.GetComponent<Health>().ResetHealth();
                        Call(anim, "Awake");
                        Call(combat, "Awake");
                        Call(player, "Awake");
                        typeof(PlayerCombat).GetField("aimCamera", Hidden).SetValue(combat, aim);
                        for (int weapon = 0; weapon < 5; weapon++)
                        {
                            combat.ConfigureAdventure(weapon, 1);
                            for (int frame = 0; frame < 30; frame++)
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

                            foreach (var t in actor.GetComponentsInChildren<Transform>(true))
                            {
                                t.gameObject.layer = 30;
                            }

                            var so = new SerializedObject(actor.GetComponent<BeachWeaponVisuals>());
                            var root = (Transform)so.FindProperty("weaponRoot").objectReferenceValue;
                            log.Add(id + " weapon=" + weapon + " forward=" + root.forward + " muzzle=" + ((Transform)so.FindProperty("firePoint").objectReferenceValue).position);
                            camera.transform.position = new Vector3(2.6f, 1.8f, 3.2f);
                            camera.transform.LookAt(new Vector3(0, 1, 0));
                            camera.Render();
                            var previous = RenderTexture.active;
                            RenderTexture.active = target;
                            var image = new Texture2D(720, 720, TextureFormat.RGB24, false);
                            try
                            {
                                image.ReadPixels(new Rect(0, 0, 720, 720), 0, 0);
                                image.Apply();
                                File.WriteAllBytes("Docs/Testing/CoastShop-20261016/Actor-" + id + "-" + weapon + ".png", image.EncodeToPNG());
                            }
                            finally
                            {
                                RenderTexture.active = previous;
                                UnityEngine.Object.DestroyImmediate(image);
                            }
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(actor);
                    }
                }
            }
            finally
            {
                camera.targetTexture = null;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }

            string report = string.Join("\n", log);
            File.WriteAllText("Docs/Testing/CoastShop-20261016/ActorPreview.txt", report);
            return report;
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            Cursor.lockState = cursor;
            Cursor.visible = visible;
        }
    }
}
