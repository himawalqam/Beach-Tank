using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BeachEnemyWaterValidation
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    private const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;

    [MenuItem("Tools/Beach Game/Validate Detailed Enemies And Water Impact")]
    private static void Menu() => Debug.Log(Run());

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        string ballistics = BeachWeaponGameplayValidation.Run();
        int checks = 0;
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            checks++;
        };
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var mesh = new Mesh {
            name = "Disposable water surface"
        };
        try
        {
            Vector3 origin = new Vector3(10000, 0, 10000);
            var surface = new GameObject("Water surface");
            surface.layer = 2;
            surface.transform.position = origin;
            mesh.vertices = new[] {
                new Vector3(-10, 0, -10),
                new Vector3(-10, 0, 10),
                new Vector3(10, 0, 10),
                new Vector3(10, 0, -10)
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var probe = surface.AddComponent<MeshCollider>();
            probe.sharedMesh = mesh;
            var volume = surface.AddComponent<BoxCollider>();
            volume.isTrigger = true;
            volume.center = Vector3.down * 2;
            volume.size = new Vector3(20, 4, 20);
            var zone = surface.AddComponent<WaterRefugeZone>();
            var so = new SerializedObject(zone);
            so.FindProperty("surfaceProbe").objectReferenceValue = probe;
            so.FindProperty("refugeVolume").objectReferenceValue = volume;
            so.ApplyModifiedPropertiesWithoutUndo();
            var floor = Box("Seabed", origin + Vector3.down * 3, false);
            Physics.SyncTransforms();
            var cast = new BeachWeaponBallistics();
            var ray = new Ray(origin + Vector3.up * 5, Vector3.down);
            Vector3 end;
            Vector3 normal;
            bool hit;
            bool wet;
            int contacts = 0;
            cast.Cast(ray, 20, 0, 1 << 29, null, h => contacts++, out end, out normal, out hit, zone, out wet);
            check(
                wet && hit && Mathf.Abs(end.y) < 0.001f && normal.y > 0.99f && contacts == 1,
                "Water contact is on the surface, damage ray still reaches seabed"
            );
            var wall = Box("Cover above water", origin + Vector3.up * 2, false);
            Physics.SyncTransforms();
            cast.Cast(ray, 20, 0, 1 << 29, null, null, out end, out normal, out hit, zone, out wet);
            check(!wet && hit && end.y > 2, "Cover blocks a splash behind it");
            wall.SetActive(false);
            Physics.SyncTransforms();
            cast.Cast(ray, 1, 0, 1 << 29, null, null, out end, out normal, out hit, zone, out wet);
            check(!wet && !hit, "Water beyond weapon range has no splash");
            cast.Cast(
                new Ray(origin + new Vector3(12, 5, 0), Vector3.down),
                20,
                0,
                1 << 29,
                null,
                null,
                out end,
                out normal,
                out hit,
                zone,
                out wet
            );
            check(!wet, "No splash outside the real mesh");
            RaycastHit waterHit;
            check(
                zone.TryRaycastSurface(new Ray(origin - Vector3.up, Vector3.up), 3, out waterHit) && Mathf.Abs(waterHit.distance - 1) < 0.001f,
                "Shots exiting a one-sided water mesh also splash"
            );
            check(
                !zone.TryRaycastSurface(new Ray(origin + Vector3.up, Vector3.forward), 5, out waterHit),
                "Parallel shots above the water do not splash"
            );
            zone.enabled = false;
            check(!zone.TryRaycastSurface(ray, 20, out waterHit), "Disabled water zone is ignored");
            zone.enabled = true;
            var enemy = Box("Submerged enemy", origin - Vector3.up * 1.5f, true);
            Physics.SyncTransforms();
            var health = enemy.GetComponent<Health>();
            cast.Cast(ray, 20, 1, 1 << 29, null, h => HitscanWeapon.ApplyDamage(h, 20), out end, out normal, out hit, zone, out wet);
            check(
                wet && health.CurrentHealth == 80 && Mathf.Abs(end.y) < 0.001f,
                "Surface feedback preserves underwater enemy damage and penetration"
            );
            floor.SetActive(false);
            enemy.SetActive(false);
            var target = new GameObject("Hostile bolt target");
            target.layer = 29;
            target.transform.position = origin + Vector3.down * 2;
            var refuge = target.AddComponent<PlayerWaterRefuge>();
            refuge.BindEnvironment(zone, null);
            target.GetComponent<Health>().ResetHealth();
            var shooter = new GameObject("Hostile shooter");
            shooter.transform.position = origin + Vector3.up * 2;
            Physics.SyncTransforms();
            var boltPool = (IList)typeof(BeachEnemyBolt).GetField("pool", Static).GetValue(null);
            var previousBolts = boltPool.Cast<BeachEnemyBolt>().ToArray();
            try
            {
                check(
                    BeachEnemyBolt.Launch(
                        shooter.transform,
                        target.transform,
                        shooter.transform.position,
                        target.transform.position,
                        10,
                        1 << 29,
                        20
                    ),
                    "Hostile projectile launches"
                );
                var bolt = boltPool.Cast<BeachEnemyBolt>().Last(v => v.gameObject.activeSelf);
                bolt.Tick(0.14f);
                check(
                    (bool)typeof(BeachEnemyBolt).GetField("crossedWater", Private).GetValue(bolt),
                    "Hostile projectile also emits a water contact"
                );
                bolt.Tick(0.14f);
                check(
                    target.GetComponent<Health>().CurrentHealth == 90 && !bolt.gameObject.activeSelf,
                    "Hostile water feedback preserves target damage"
                );
                target.SetActive(false);
                var escort = Box("Escort target without a player refuge", origin + Vector3.down * 2, false);
                var escortHealth = escort.AddComponent<Health>();
                escortHealth.ResetHealth();
                Physics.SyncTransforms();
                check(
                    BeachEnemyBolt.Launch(
                        shooter.transform,
                        escort.transform,
                        shooter.transform.position,
                        escort.transform.position,
                        10,
                        1 << 29,
                        20,
                        zone
                    ),
                    "Explicit environment works for escort-directed fire"
                );
                bolt.Tick(0.14f);
                check((bool)typeof(BeachEnemyBolt).GetField("crossedWater", Private).GetValue(bolt), "Escort-directed bolt also splashes");
                bolt.Tick(0.14f);
                check(escortHealth.CurrentHealth == 90, "Escort damage is preserved after a water contact");
            }
            finally
            {
                foreach (var b in boltPool.Cast<BeachEnemyBolt>().ToArray())
                {
                    if (!previousBolts.Contains(b))
                    {
                        UnityEngine.Object.DestroyImmediate(b.gameObject);
                    }
                }
            }

            foreach (string kind in new[] { "Shooter", "Shield" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/" + kind + ".prefab");
                var actor = UnityEngine.Object.Instantiate(prefab);
                actor.transform.position = origin + Vector3.right * 50;
                var animator = actor.GetComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                animator.Update(0);
                check(
                    animator.avatar != null && animator.avatar.isValid && animator.isHuman && !animator.applyRootMotion,
                    kind + " humanoid rig and navigation-driven motion"
                );
                foreach (string state in new[] { "Idle", "Move", "Attack", "Hit", "Die" })
                {
                    check(animator.HasState(0, Animator.StringToHash(state)), kind + " " + state + " state");
                }

                var renderer = actor.GetComponentInChildren<SkinnedMeshRenderer>();
                check(
                    renderer.sharedMesh.triangles.Length / 3 > (kind == "Shooter" ? 30000 : 7000) && renderer.bones.All(b => b != null),
                    kind + " detailed mesh / valid skin bones"
                );
                check(
                    renderer.sharedMaterials.All(m => m != null && m.shader.name == "Universal Render Pipeline/Lit" && m.GetTexture("_BumpMap") != null),
                    kind + " textured URP materials"
                );
                var ai = new SerializedObject(actor.GetComponent<EnemyAI>());
                var muzzle = (Transform)ai.FindProperty("firePoint").objectReferenceValue;
                check(
                    muzzle != null && muzzle.IsChildOf(actor.transform) && ai.FindProperty("shotFeedback").objectReferenceValue != null,
                    kind + " muzzle / shot feedback references"
                );
                check(
                    muzzle.parent != actor.transform && Vector3.Dot(muzzle.forward, actor.transform.forward) > 0.9f,
                    kind + " muzzle follows the held weapon and faces forward"
                );
                check(
                    new SerializedObject(actor.GetComponent<Health>()).FindProperty("maxHealth").floatValue == (kind == "Shooter" ? 55 : 100),
                    kind + " original health preserved"
                );
                animator.SetFloat("MoveZ", 1f);
                animator.Play("Move", 0, 0.15f);
                animator.Update(0);
                var before = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg).rotation;
                animator.Play("Move", 0, 0.65f);
                animator.Update(0);
                check(
                    Quaternion.Angle(before, animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg).rotation) > 2,
                    kind + " walk retargeting moves the legs"
                );
                animator.Play("Idle", 0, 0);
                animator.Update(0);
                var chest = animator.GetBoneTransform(HumanBodyBones.Chest).localRotation;
                animator.Play("Hit", 0, 0.23f);
                animator.Update(0);
                check(
                    Quaternion.Angle(chest, animator.GetBoneTransform(HumanBodyBones.Chest).localRotation) > 2,
                    kind + " hit reaction bends the torso"
                );
                animator.Play("Die", 0, 0.95f);
                animator.Update(0);
                check(
                    Vector3.Dot(animator.GetBoneTransform(HumanBodyBones.Chest).up, actor.transform.up) < 0.6f,
                    kind + " death animation falls over"
                );
                UnityEngine.Object.DestroyImmediate(actor);
            }

            var effect = Resources.Load<GameObject>("BeachCombat/WaterImpact");
            check(
                effect != null && effect.GetComponentsInChildren<ParticleSystem>().Length == 3,
                "Water impact has droplets / foam / ripple"
            );
            check(
                effect.GetComponentsInChildren<ParticleSystem>().Sum(p => p.main.maxParticles) == 22 && effect.GetComponentsInChildren<ParticleSystem>().All(p => !p.main.loop && !p.collision.enabled),
                "Finite 22-particle splash without collision work"
            );
            var ripple = effect.transform.Find("Ripple").GetComponent<ParticleSystemRenderer>();
            check(ripple.alignment == ParticleSystemRenderSpace.Local, "Ripple lies in the water contact plane");
            check(ripple.sharedMaterial.GetFloat("_Cull") == 0, "Ripple is visible from above the water");
            var pool = (IList)typeof(BeachVfx).GetField("pool", Static).GetValue(null);
            var previous = pool.Cast<BeachVfx>().ToArray();
            try
            {
                var play = typeof(BeachVfx).GetMethod("PlayAt", Static);
                for (int i = 0; i < 100; i++)
                {
                    check(
                        (bool)play.Invoke(
                            null,
                            new object[] { BeachVfx.Cue.WaterImpact, origin + Vector3.right * i * 0.01f, Vector3.up, 1f }),
                        "Water splash saturation reuses the pool"
                    );
                }

                var bursts = pool.Cast<BeachVfx>().Where(v => (BeachVfx.Cue)typeof(BeachVfx).GetField("kind", Private).GetValue(v) == BeachVfx.Cue.WaterImpact).ToArray();
                check(bursts.Length == 12 && pool.Count <= BeachVfx.PoolLimit, "Water pool is capped at 12");
                check(bursts.All(v => Vector3.Dot(v.transform.forward, Vector3.up) > 0.99f), "Splash spray faces the surface normal");
            }
            finally
            {
                foreach (var v in pool.Cast<BeachVfx>().ToArray())
                {
                    if (!previous.Contains(v))
                    {
                        UnityEngine.Object.DestroyImmediate(v.gameObject);
                    }
                }
            }

            var feedback = new GameObject("Water tracer fixture").AddComponent<ShotFeedback>();
            var material = Resources.Load<Material>("BeachAnime/Warning");
            var feedbackSo = new SerializedObject(feedback);
            feedbackSo.FindProperty("effectMaterial").objectReferenceValue = material;
            feedbackSo.ApplyModifiedPropertiesWithoutUndo();
            var fire = new GameObject("Muzzle").transform;
            fire.position = origin + Vector3.up * 5;
            feedback.ShowShot(fire, origin, true, false, Vector3.up, false, true);
            var traces = (Array)typeof(ShotFeedback).GetField("traces", Private).GetValue(feedback);
            var trace = traces.GetValue(0);
            var traceType = trace.GetType();
            check(
                (BeachVfx.Cue)traceType.GetField("impactCue").GetValue(trace) == BeachVfx.Cue.WaterImpact && !(bool)traceType.GetField("impactShown").GetValue(trace),
                "Water feedback waits for tracer arrival"
            );
            float started = (float)traceType.GetField("startedAt").GetValue(trace);
            fire.position += Vector3.right * 30;
            feedback.TickVisuals(started + 0.25f);
            check(
                (bool)traceType.GetField("impactShown").GetValue(trace) && Vector3.Distance((Vector3)traceType.GetField("impactPoint").GetValue(trace), origin + Vector3.up * 0.04f) < 0.001f,
                "Moving muzzle does not drag surface feedback"
            );
            check(
                float.IsNegativeInfinity((float)typeof(ShotFeedback).GetField("impactAt", Private).GetValue(feedback)),
                "Water contact skips the yellow hard-surface flash"
            );
            feedback.ShowShot(fire, origin + Vector3.right, true, false, Vector3.up, false);
            feedback.TickVisuals(started + 0.3f);
            check(
                !float.IsNegativeInfinity((float)typeof(ShotFeedback).GetField("impactAt", Private).GetValue(feedback)),
                "Ordinary solid impacts retain their flash"
            );
            return checks + " detailed enemy / water checks passed; " + ballistics;
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            UnityEngine.Object.DestroyImmediate(mesh);
            Physics.SyncTransforms();
        }
    }

    private static GameObject Box(string name, Vector3 position, bool enemy)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.layer = 29;
        go.transform.position = position;
        if (enemy)
        {
            var hp = go.AddComponent<Health>();
            go.AddComponent<EnemyAI>();
            hp.ResetHealth();
        }

        return go;
    }

    public static string RenderPreview(string state = "Idle", float normalizedTime = 0.2f)
    {
        string folder = "Logs/EnemyWaterUpgrade-20261008/";
        System.IO.Directory.CreateDirectory(folder);
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var objects = new System.Collections.Generic.List<GameObject>();
        RenderTexture target = null;
        Texture2D image = null;
        try
        {
            foreach (var entry in new[] {
                new
                {
                    Kind = "Shooter",
                    X = -1.65f
                },
                new
                {
                    Kind = "Shield",
                    X = 1.65f
                }
            })
            {
                var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/" + entry.Kind + ".prefab"));
                SceneManager.MoveGameObjectToScene(go, scene);
                objects.Add(go);
                go.transform.position = new Vector3(entry.X, 0, 0);
                go.transform.rotation = Quaternion.Euler(0, 140, 0);
                var animator = go.GetComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                animator.Play(state, 0, normalizedTime);
                animator.Update(0);
                foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    r.updateWhenOffscreen = true;
                }

                foreach (var t in go.GetComponentsInChildren<Transform>())
                {
                    t.gameObject.layer = 30;
                }
            }

            var sun = new GameObject("Preview key light");
            SceneManager.MoveGameObjectToScene(sun, scene);
            objects.Add(sun);
            var light = sun.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.cullingMask = 1 << 30;
            sun.transform.rotation = Quaternion.Euler(35, -35, 0);
            var fill = new GameObject("Preview fill light");
            SceneManager.MoveGameObjectToScene(fill, scene);
            objects.Add(fill);
            var fillLight = fill.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.intensity = 0.5f;
            fillLight.cullingMask = 1 << 30;
            fill.transform.rotation = Quaternion.Euler(20, 145, 0);
            var cameraObject = new GameObject("Preview camera");
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            objects.Add(cameraObject);
            var camera = cameraObject.AddComponent<Camera>();
            camera.cullingMask = 1 << 30;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.13f, 0.22f, 0.28f);
            camera.fieldOfView = 36;
            camera.transform.position = new Vector3(0, 2.4f, -8.5f);
            camera.transform.LookAt(new Vector3(0, 0.95f, 0));
            target = new RenderTexture(1400, 900, 24);
            camera.targetTexture = target;
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            string file = state == "Idle" ? "enemies.png" : "enemies-" + state + ".png";
            System.IO.File.WriteAllBytes(folder + file, image.EncodeToPNG());
            return System.IO.Path.GetFullPath(folder + file);
        }
        finally
        {
            foreach (var go in objects)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            if (image != null)
            {
                UnityEngine.Object.DestroyImmediate(image);
            }

            if (target != null)
            {
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }

            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    public static string RenderWaterPreview()
    {
        string folder = "Logs/EnemyWaterUpgrade-20261008/";
        System.IO.Directory.CreateDirectory(folder);
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        Material water = null;
        RenderTexture target = null;
        Texture2D image = null;
        try
        {
            var plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
            plane.name = "Disposable water";
            plane.layer = 30;
            plane.transform.rotation = Quaternion.Euler(90, 0, 0);
            plane.transform.localScale = Vector3.one * 12;
            water = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            water.SetColor("_BaseColor", new Color(0.025f, 0.25f, 0.38f));
            plane.GetComponent<Renderer>().sharedMaterial = water;
            var splash = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("BeachCombat/WaterImpact"));
            splash.transform.SetPositionAndRotation(Vector3.up * 0.04f, Quaternion.LookRotation(Vector3.up));
            foreach (var t in splash.GetComponentsInChildren<Transform>())
            {
                t.gameObject.layer = 30;
            }

            foreach (var ps in splash.GetComponentsInChildren<ParticleSystem>())
            {
                ps.useAutoRandomSeed = false;
                ps.randomSeed = 42;
            }

            var camera = new GameObject("Water preview camera").AddComponent<Camera>();
            camera.cullingMask = 1 << 30;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.13f, 0.22f, 0.28f);
            camera.fieldOfView = 36;
            camera.transform.position = new Vector3(0, 1.5f, -3.1f);
            camera.transform.LookAt(new Vector3(0, 0.25f, 0));
            target = new RenderTexture(1000, 640, 24);
            camera.targetTexture = target;
            image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            foreach (float time in new[] { 0.08f, 0.22f, 0.55f })
            {
                foreach (var ps in splash.GetComponentsInChildren<ParticleSystem>())
                {
                    ps.Simulate(time, false, true, false);
                }

                camera.Render();
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                image.Apply();
                RenderTexture.active = previous;
                System.IO.File.WriteAllBytes(folder + "water-" + Mathf.RoundToInt(time * 1000) + ".png", image.EncodeToPNG());
            }

            return System.IO.Path.GetFullPath(folder + "water-220.png");
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            if (water != null)
            {
                UnityEngine.Object.DestroyImmediate(water);
            }

            if (image != null)
            {
                UnityEngine.Object.DestroyImmediate(image);
            }

            if (target != null)
            {
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }
}
