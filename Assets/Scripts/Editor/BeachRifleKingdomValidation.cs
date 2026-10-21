using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.AI;

public static class BeachRifleKingdomValidation
{
    public const string Folder = "Docs/Testing/RifleKingdom-20261019/";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    public static Bounds Geometry(GameObject actor)
    {
        var bounds = new Bounds();
        bool first = true;
        foreach (var r in actor.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            var skin = r as SkinnedMeshRenderer;
            if (skin != null)
            {
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                foreach (var v in mesh.vertices)
                {
                    var p = r.transform.TransformPoint(v);
                    if (first)
                    {
                        bounds = new Bounds(p, Vector3.zero);
                        first = false;
                    }
                    else
                    {
                        bounds.Encapsulate(p);
                    }
                }

                UnityEngine.Object.DestroyImmediate(mesh);
            }
            else if (first)
            {
                bounds = r.bounds;
                first = false;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }

        return bounds;
    }

    public static void Save(Camera camera, string name, int width = 1200, int height = 900)
    {
        Directory.CreateDirectory(Folder);
        var before = camera.targetTexture;
        var active = RenderTexture.active;
        var target = new RenderTexture(width, height, 24);
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.aspect = (float)width / height;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Folder + name + ".png", image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = before;
            RenderTexture.active = active;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }

    public static string Actor(string slug, int weapon = 0, string state = "Idle", float time = 0.3f, bool close = false)
    {
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(BeachUserCharactersSetup.Output + "User_" + slug + "_Player.prefab"),
                scene
            );
            foreach (var m in actor.GetComponentsInChildren<MonoBehaviour>())
            {
                m.enabled = m is PlayerWeaponPose;
            }

            foreach (var c in actor.GetComponentsInChildren<Collider>())
            {
                c.enabled = false;
            }

            foreach (var t in actor.GetComponentsInChildren<Transform>())
            {
                t.gameObject.layer = 30;
            }

            actor.GetComponent<Health>().ResetHealth();
            var combat = actor.GetComponent<PlayerCombat>();
            typeof(PlayerCombat).GetMethod("Awake", Hidden).Invoke(combat, null);
            typeof(PlayerAnimation).GetMethod("Awake", Hidden).Invoke(actor.GetComponent<PlayerAnimation>(), null);
            var aim = new GameObject("Aim reference", typeof(Camera)).GetComponent<Camera>();
            aim.enabled = false;
            aim.transform.position = actor.transform.position + new Vector3(0, 1.4f, -3);
            typeof(PlayerCombat).GetField("aimCamera", Hidden).SetValue(combat, aim);
            combat.ConfigureAdventure(weapon, 1);
            var a = actor.GetComponent<Animator>();
            a.enabled = false;
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.applyRootMotion = false;
            a.Rebind();
            a.Update(0);
            var rig = actor.GetComponent<PlayerWeaponPose>();
            for (int frame = 0; frame < 12; frame++)
            {
                rig.StepPose(1f / 30f);
                a.Play(state, 0, time);
                a.SetLayerWeight(1, state == "Jump" || state == "Fall" ? 0 : 1);
                a.Play("Idle_Shoot_Ar", 1, time);
                a.Update(0);
            }

            var meshes = new List<Mesh>();
            foreach (var s in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!s.enabled) continue;
                var mesh = new Mesh();
                s.BakeMesh(mesh, true);
                meshes.Add(mesh);
                var frozen = new GameObject("Sampled skin", typeof(MeshFilter), typeof(MeshRenderer));
                frozen.layer = 30;
                frozen.transform.SetParent(s.transform, false);
                frozen.GetComponent<MeshFilter>().sharedMesh = mesh;
                frozen.GetComponent<MeshRenderer>().sharedMaterials = s.sharedMaterials;
                s.enabled = false;
            }

            var bounds = Geometry(actor);
            var center = close ? (a.GetBoneTransform(HumanBodyBones.LeftHand).position + a.GetBoneTransform(HumanBodyBones.RightHand).position) * 0.5f : bounds.center;
            var camera = new GameObject("Validation camera", typeof(Camera)).GetComponent<Camera>();
            camera.enabled = false;
            camera.cullingMask = 1 << 30;
            camera.orthographic = true;
            camera.orthographicSize = close ? 0.36f : bounds.extents.y * 1.12f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.16f, 0.2f);
            camera.transform.position = center + new Vector3(2, 0.3f, 3);
            camera.transform.LookAt(center);
            var light = new GameObject("Validation light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.cullingMask = 1 << 30;
            light.transform.rotation = Quaternion.Euler(35, -30, 0);
            string name = slug + "-" + weapon + "-" + state + (close ? "-Hands" : "");
            Save(camera, name);
            foreach (var mesh in meshes)
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }

            return name;
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    public static string EnemySizes()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        var lines = new List<string>();
        try
        {
            var director = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EnemyDirector>()).Single();
            var so = new SerializedObject(director);
            foreach (string field in new[] { "enemyPrefabs", "bossPrefabs" })
            {
                var list = so.FindProperty(field);
                for (int i = 0; i < list.arraySize; i++)
                {
                    var prefab = list.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                    if (prefab == null) continue;
                    var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    try
                    {
                        lines.Add(field + "/" + i + " " + AssetDatabase.GetAssetPath(prefab) + " geometry=" + Geometry(actor));
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(actor);
                    }
                }
            }

            foreach (int chapter in new[] { 18, 19, 20, 21, 22 })
            {
                lines.Add("Chapter " + chapter + " bossTier=" + BeachChapterCatalog.Get(chapter).BossTier);
            }

            Directory.CreateDirectory(Folder);
            File.WriteAllLines(Folder + "EnemySizes.txt", lines);
            return string.Join("\n", lines);
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    public static string Town(bool enforce = true)
    {
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.OpenScene(BeachKingdomTownSetup.ScenePath, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        var lines = new List<string>();
        int failures = 0;
        try
        {
            var roots = scene.GetRootGameObjects();
            var layout = roots.SelectMany(r => r.GetComponentsInChildren<BeachTownLayout>()).Single();
            var spawn = roots.SelectMany(r => r.GetComponentsInChildren<PlayerController>()).Single().transform.position;
            var gates = roots.SelectMany(r => r.GetComponentsInChildren<BeachSpawnGate>()).Where(g => !g.water);
            var points = layout.Regions.SelectMany((r, index) => r.objectivePoints.Select((p, i) => new KeyValuePair<string, Vector3>("region" + (index + 1) + "/objective" + i, p))).Concat(gates.Select(g => new KeyValuePair<string, Vector3>("gate/" + g.name, g.transform.position)));
            foreach (var point in points)
            {
                NavMeshHit from;
                NavMeshHit to;
                var path = new NavMeshPath();
                bool valid = NavMesh.SamplePosition(spawn, out from, 2, NavMesh.AllAreas) && NavMesh.SamplePosition(point.Value, out to, 2, NavMesh.AllAreas) && NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
                lines.Add((valid ? "PASS " : "FAIL ") + point.Key + " " + point.Value);
                if (!valid)
                {
                    failures++;
                }
            }

            foreach (var canvas in roots.SelectMany(r => r.GetComponentsInChildren<Canvas>(true)))
            {
                canvas.enabled = false;
            }

            foreach (var root in roots)
            {
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(root) != 0)
                {
                    failures++;
                    lines.Add("FAIL missing script " + root.name);
                }
            }

            lines.Add("Scene routing 12=" + BeachSceneFlow.BattleSceneFor(12) + "; 13=" + BeachSceneFlow.BattleSceneFor(13));
            File.WriteAllLines(Folder + "TownValidation.txt", lines);
            if (enforce && failures > 0)
            {
                throw new InvalidOperationException(failures + " kingdom navigation/configuration failures; see TownValidation.txt");
            }

            return (lines.Count - 1) + " town checks; failures=" + failures;
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static Dictionary<string, string> EnvironmentState()
    {
        var values = new Dictionary<string, string> {
            {
                "skybox",
                AssetDatabase.GetAssetPath(RenderSettings.skybox)
            },
            {
                "sun",
                RenderSettings.sun != null ? RenderSettings.sun.name : "null"
            },
            {
                "ambientMode",
                RenderSettings.ambientMode.ToString()
            },
            {
                "ambientIntensity",
                RenderSettings.ambientIntensity.ToString("R")
            },
            {
                "ambientLight",
                JsonUtility.ToJson(RenderSettings.ambientLight)
            },
            {
                "ambientSky",
                JsonUtility.ToJson(RenderSettings.ambientSkyColor)
            },
            {
                "ambientEquator",
                JsonUtility.ToJson(RenderSettings.ambientEquatorColor)
            },
            {
                "ambientGround",
                JsonUtility.ToJson(RenderSettings.ambientGroundColor)
            },
            {
                "fog",
                RenderSettings.fog.ToString()
            },
            {
                "fogMode",
                RenderSettings.fogMode.ToString()
            },
            {
                "fogColor",
                JsonUtility.ToJson(RenderSettings.fogColor)
            },
            {
                "fogDensity",
                RenderSettings.fogDensity.ToString("R")
            },
            {
                "fogStart",
                RenderSettings.fogStartDistance.ToString("R")
            },
            {
                "fogEnd",
                RenderSettings.fogEndDistance.ToString("R")
            },
            {
                "reflectionMode",
                RenderSettings.defaultReflectionMode.ToString()
            },
            {
                "reflectionIntensity",
                RenderSettings.reflectionIntensity.ToString("R")
            },
            {
                "reflectionBounces",
                RenderSettings.reflectionBounces.ToString()
            },
            {
                "reflectionResolution",
                RenderSettings.defaultReflectionResolution.ToString()
            }
        };
        return values;
    }

    private static void RenderScene(Scene scene, Camera template, string prefix)
    {
        var objects = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var layers = objects.Select(t => t.gameObject.layer).ToArray();
        var lights = UnityEngine.Object.FindObjectsOfType<Light>().Where(l => l.gameObject.scene != scene && l.enabled).ToArray();
        var otherRenderers = UnityEngine.Object.FindObjectsOfType<Renderer>().Where(r => r.gameObject.scene != scene && r.enabled).ToArray();
        var otherTerrains = Terrain.activeTerrains.Where(t => t.gameObject.scene != scene).ToArray();
        var terrainDrawing = otherTerrains.Select(t => new[] { t.drawHeightmap, t.drawTreesAndFoliage }).ToArray();
        var camera = new GameObject("Isolated scene comparison", typeof(Camera)).GetComponent<Camera>();
        SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
        camera.CopyFrom(template);
        camera.enabled = false;
        camera.cullingMask = 1 << 30;
        var extra = camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        var source = template.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (source != null)
        {
            EditorUtility.CopySerialized(source, extra);
        }

        extra.cameraStack.Clear();
        extra.volumeLayerMask = 1 << 30;
        try
        {
            foreach (var light in lights)
            {
                light.enabled = false;
            }

            foreach (var renderer in otherRenderers)
            {
                renderer.enabled = false;
            }

            foreach (var terrain in otherTerrains)
            {
                terrain.drawHeightmap = false;
                terrain.drawTreesAndFoliage = false;
            }

            foreach (var t in objects)
            {
                t.gameObject.layer = 30;
            }

            camera.orthographic = true;
            camera.orthographicSize = 105;
            camera.nearClipPlane = 0.1f;
            camera.transform.position = new Vector3(120, 165, 90);
            camera.transform.LookAt(new Vector3(-15, 12, -55));
            Save(camera, prefix + "-overview", 1600, 1000);
            camera.orthographic = false;
            camera.fieldOfView = 65;
            camera.transform.position = new Vector3(0.7f, 16, 40);
            camera.transform.LookAt(new Vector3(0.7f, 15, -8));
            Save(camera, prefix + "-arrival", 1600, 1000);
            camera.transform.position = new Vector3(-2, 15, 5);
            camera.transform.LookAt(new Vector3(-4, 15, -45));
            Save(camera, prefix + "-market", 1600, 1000);
        }
        finally
        {
            for (int i = 0; i < objects.Length; i++)
            {
                objects[i].gameObject.layer = layers[i];
            }

            foreach (var renderer in otherRenderers)
            {
                renderer.enabled = true;
            }

            for (int i = 0; i < otherTerrains.Length; i++)
            {
                otherTerrains[i].drawHeightmap = terrainDrawing[i][0];
                otherTerrains[i].drawTreesAndFoliage = terrainDrawing[i][1];
            }

            foreach (var light in lights)
            {
                light.enabled = true;
            }

            UnityEngine.Object.DestroyImmediate(camera.gameObject);
        }
    }

    public static string DemoAlignment()
    {
        var original = SceneManager.GetActiveScene();
        Scene demo = default(Scene);
        Scene scene = default(Scene);
        var lines = new List<string>();
        int checks = 0;
        Action<bool, string> check = (valid, message) =>
        {
            if (!valid) throw new InvalidOperationException(message);
            checks++;
        };
        try
        {
            demo = EditorSceneManager.OpenScene(BeachKingdomTownSetup.DemoPath, OpenSceneMode.Additive);
            scene = EditorSceneManager.OpenScene(BeachKingdomTownSetup.ScenePath, OpenSceneMode.Additive);
            var roots = scene.GetRootGameObjects().ToDictionary(r => r.name);
            SceneManager.SetActiveScene(demo);
            var environment = EnvironmentState();
            var template = demo.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>()).Single();
            foreach (var root in demo.GetRootGameObjects())
            {
                if (root == template.transform.root.gameObject) continue;
                check(roots.ContainsKey(root.name), "Missing demo root " + root.name);
                var target = roots[root.name];
                var expected = root.GetComponentsInChildren<Transform>(true);
                var actual = target.GetComponentsInChildren<Transform>(true);
                check(expected.Length == actual.Length, "Changed demo hierarchy " + root.name);
                for (int i = 0; i < expected.Length; i++)
                {
                    check(
                        expected[i].name == actual[i].name && expected[i].gameObject.activeSelf == actual[i].gameObject.activeSelf,
                        "Changed demo object " + expected[i].name
                    );
                    check(
                        Vector3.Distance(expected[i].position, actual[i].position) < 0.0001f && Quaternion.Angle(expected[i].rotation, actual[i].rotation) < 0.01f && Vector3.Distance(expected[i].lossyScale, actual[i].lossyScale) < 0.0001f,
                        "Changed demo placement " + expected[i].name
                    );
                    var a = expected[i].GetComponent<Renderer>();
                    var b = actual[i].GetComponent<Renderer>();
                    if (a != null)
                    {
                        check(b != null && a.sharedMaterials.SequenceEqual(b.sharedMaterials), "Changed demo materials " + a.name);
                    }

                    var mesh = expected[i].GetComponent<MeshFilter>();
                    if (mesh != null)
                    {
                        check(actual[i].GetComponent<MeshFilter>().sharedMesh == mesh.sharedMesh, "Changed demo mesh " + mesh.name);
                    }
                }

                lines.Add("PASS original hierarchy/placement/scale/meshes/materials " + root.name + " (" + expected.Length + " transforms)");
            }

            SceneManager.SetActiveScene(scene);
            var current = EnvironmentState();
            foreach (var value in environment)
            {
                check(current[value.Key] == value.Value, "Changed lighting " + value.Key);
                lines.Add("PASS " + value.Key + "=" + value.Value);
            }

            var sourceLight = demo.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>()).Single();
            var light = roots[sourceLight.transform.root.name].GetComponentInChildren<Light>();
            check(
                light.type == sourceLight.type && light.color == sourceLight.color && light.intensity == sourceLight.intensity && light.useColorTemperature == sourceLight.useColorTemperature && light.colorTemperature == sourceLight.colorTemperature && light.shadows == sourceLight.shadows && light.shadowStrength == sourceLight.shadowStrength && light.shadowBias == sourceLight.shadowBias && light.shadowNormalBias == sourceLight.shadowNormalBias && light.bounceIntensity == sourceLight.bounceIntensity,
                "Changed demo sun"
            );
            foreach (var sourceVolume in demo.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<UnityEngine.Rendering.Volume>()))
            {
                var volume = sourceVolume.gameObject == template.gameObject ? scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>()).Single().GetComponent<UnityEngine.Rendering.Volume>() : roots[sourceVolume.transform.root.name].GetComponent<UnityEngine.Rendering.Volume>();
                check(
                    volume != null && volume.sharedProfile == sourceVolume.sharedProfile && volume.weight == sourceVolume.weight && volume.priority == sourceVolume.priority && volume.isGlobal == sourceVolume.isGlobal,
                    "Changed demo post-processing " + sourceVolume.name
                );
            }

            var terrain = roots["Terrain"].GetComponent<Terrain>();
            check(
                terrain.terrainData == demo.GetRootGameObjects().Single(r => r.name == "Terrain").GetComponent<Terrain>().terrainData,
                "Changed demo terrain"
            );
            int components = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                {
                    check(component != null, "Missing script " + root.name);
                    components++;
                    var property = new SerializedObject(component).GetIterator();
                    while (property.NextVisible(true))
                    {
                        if (property.propertyType == SerializedPropertyType.ObjectReference)
                        {
                            check(
                                property.objectReferenceInstanceIDValue == 0 || property.objectReferenceValue != null,
                                "Missing reference " + component.name + "/" + property.propertyPath
                            );
                            var reference = property.objectReferenceValue as Component;
                            if (reference != null && !EditorUtility.IsPersistent(reference))
                            {
                                check(
                                    reference.gameObject.scene == scene,
                                    "Cross-scene reference " + component.name + "/" + property.propertyPath
                                );
                            }
                        }
                    }
                }
            }

            var mission = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachChapterMission>()).Single();
            check(new SerializedObject(mission).FindProperty("preserveSceneLighting").boolValue, "Mission would override demo lighting");
            lines.Add("PASS sunlight, original Volume profile, terrain and lighting-preservation setting");
            lines.Add("PASS " + components + " components without missing/cross-scene references");
            RenderScene(scene, template, "Kingdom");
            SceneManager.SetActiveScene(demo);
            RenderScene(demo, template, "Demo-reference");
            lines.Add(checks + " demo fidelity/configuration checks passed; no Play Mode");
            File.WriteAllLines(Folder + "DemoAlignment.txt", lines);
            return lines.Last();
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            if (scene.IsValid() && scene.isLoaded && scene != original)
            {
                EditorSceneManager.CloseScene(scene, true);
            }

            if (demo.IsValid() && demo.isLoaded && demo != original)
            {
                EditorSceneManager.CloseScene(demo, true);
            }
        }
    }

    public static string Missions()
    {
        return BeachValidationStorageScope.Run(() =>
        {
            var original = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.OpenScene(BeachKingdomTownSetup.ScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var lines = new List<string>();
            BeachChapterMission mission = null;
            try
            {
                var roots = scene.GetRootGameObjects();
                var source = roots.SelectMany(r => r.GetComponentsInChildren<BeachChapterMission>()).Single();
                var director = roots.SelectMany(r => r.GetComponentsInChildren<EnemyDirector>()).Single();
                var actor = roots.SelectMany(r => r.GetComponentsInChildren<PlayerController>()).Single();
                actor.GetComponent<Health>().ResetHealth();
                mission = new GameObject("Isolated kingdom mission validation").AddComponent<BeachChapterMission>();
                EditorUtility.CopySerialized(source, mission);
                mission.Configure(
                    director,
                    actor.transform,
                    actor.GetComponent<Health>(),
                    actor.GetComponent<PlayerWaterRefuge>(),
                    actor.GetComponent<PlayerCombat>()
                );
                var zone = actor.GetComponent<PlayerWaterRefuge>().WaterZone;
                Vector3 start = actor.transform.position;
                for (int chapter = 13; chapter <= 25; chapter++)
                {
                    for (int wave = 1; wave <= 3; wave++)
                    {
                        actor.transform.position = start;
                        director.SetStage(chapter, wave);
                        mission.ResetOperationCampaign(chapter, null);
                        mission.Begin(chapter, wave);
                        Physics.SyncTransforms();
                        if (!string.IsNullOrEmpty(mission.FailureReason))
                        {
                            throw new InvalidOperationException(chapter + "/" + wave + " " + mission.FailureReason);
                        }

                        if (string.IsNullOrEmpty(mission.ObjectiveStatus))
                        {
                            throw new InvalidOperationException("Missing objective text " + chapter + "/" + wave);
                        }

                        lines.Add("PASS mission resources, reachable route and visible objective " + chapter + "/" + wave);
                        var props = (List<GameObject>)typeof(BeachChapterMission).GetField("objectiveObjects", Hidden).GetValue(mission);
                        foreach (var prop in props)
                        {
                            if (prop == null || !prop.activeSelf) continue;
                            NavMeshHit hit;
                            if (chapter == 24 && wave == 3 && prop.GetComponent<Health>() == (Health)typeof(BeachChapterMission).GetField("taskFacility", Hidden).GetValue(mission))
                            {
                                if (!zone.IsWaterGround(prop.transform.position)) throw new InvalidOperationException("Rescue vessel is not afloat");
                                lines.Add("PASS protected rescue vessel afloat 24/3");
                                continue;
                            }

                            if (!NavMesh.SamplePosition(prop.transform.position, out hit, 2, NavMesh.AllAreas) || !zone.IsDryGround(hit.position, 0.5f))
                            {
                                throw new InvalidOperationException("Unsafe mission prop " + chapter + "/" + wave + " " + prop.name);
                            }

                            lines.Add("PASS dry objective " + chapter + "/" + wave + " " + prop.name);
                        }

                        var route = ((BeachEscortRoutes)typeof(BeachChapterMission).GetField("escortRoutes", Hidden).GetValue(source)).Find(chapter, wave);
                        if (BeachStageCatalog.Get(chapter, wave).Mission == BeachMissionType.Escort)
                        {
                            if (route == null) throw new InvalidOperationException("Missing kingdom escort " + chapter + "/" + wave);
                            for (int i = 0; i < route.waterPoints.Length; i++)
                            {
                                Vector3 surface;
                                if (!zone.TryGetSurfacePoint(route.waterPoints[i], out surface) || !zone.IsDryGround(route.shorePoints[i], 0.4f))
                                {
                                    throw new InvalidOperationException("Escort shore/water mismatch " + chapter + "/" + wave + "/" + i);
                                }
                            }

                            lines.Add("PASS continuous water/shore escort " + chapter + "/" + wave);
                        }

                        mission.End();
                    }
                }

                foreach (var t in roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
                {
                    if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0)
                    {
                        throw new InvalidOperationException("Missing script " + t.name);
                    }
                }

                File.WriteAllLines(Folder + "Missions.txt", lines);
                return lines.Count + " kingdom mission/resource/escort checks passed across all 39 stages; no save writes or Play Mode";
            }
            finally
            {
                if (mission != null)
                {
                    mission.End();
                }

                SceneManager.SetActiveScene(original);
                EditorSceneManager.CloseScene(scene, true);
            }
        });
    }
}
