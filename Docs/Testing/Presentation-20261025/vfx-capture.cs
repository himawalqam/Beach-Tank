using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class CombatPresentationCapture
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private const string Output = "Docs/Testing/Presentation-20261025/Vfx";
    private static readonly Vector3 Origin = new Vector3(30000f, 1000f, 30000f);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode capture only");
        Directory.CreateDirectory(Output);
        var original = SceneManager.GetActiveScene();
        var fixture = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        var random = UnityEngine.Random.state;
        NavMeshData nav = null;
        NavMeshDataInstance navigation = default;
        Material sand = null;
        var paths = new List<string>();
        try
        {
            SceneManager.SetActiveScene(fixture);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Isolated visual walkable floor";
            floor.transform.position = Origin + Vector3.down * 0.3f;
            floor.transform.localScale = new Vector3(100f, 0.6f, 100f);
            floor.AddComponent<BeachSkillSurface>();
            sand = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            sand.SetColor("_BaseColor", new Color(0.64f, 0.57f, 0.4f));
            floor.GetComponent<Renderer>().sharedMaterial = sand;
            nav = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), new List<NavMeshBuildSource> {
                new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, transform = floor.transform.localToWorldMatrix, size = Vector3.one }
            }, new Bounds(Origin, new Vector3(105f, 10f, 105f)), Vector3.zero, Quaternion.identity);
            navigation = NavMesh.AddNavMeshData(nav);
            var light = new GameObject("Capture key light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.25f;
            light.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
            var camera = new GameObject("Combat presentation camera", typeof(Camera)).GetComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.18f, 0.28f, 0.32f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 150f;
            camera.cullingMask = 1 << 30;
            light.cullingMask = 1 << 30;

            foreach (var cue in new[] { BeachVfx.Cue.BossClaw, BeachVfx.Cue.BossSlam, BeachVfx.Cue.BossRoar, BeachVfx.Cue.BossGust, BeachVfx.Cue.BossCharge, BeachVfx.Cue.BossGuard, BeachVfx.Cue.BossBreath, BeachVfx.Cue.BossRain, BeachVfx.Cue.ArtilleryBurst })
            {
                string resource = (cue >= BeachVfx.Cue.BossClaw ? "BeachBoss/" : "BeachCombat/") + cue;
                var before = Object.Instantiate(Resources.Load<GameObject>(resource), Origin + Vector3.left * 7f, Quaternion.identity);
                var owner = new GameObject("Actual pooled effect owner");
                typeof(BeachVfx).GetMethod("Activate", Hidden).Invoke(null, new object[] { cue, Origin + Vector3.right * 7f, Vector3.forward, 10f, 1f, owner.transform, cue >= BeachVfx.Cue.BossClaw });
                var pool = (IList)typeof(BeachVfx).GetField("pool", Hidden).GetValue(null);
                var after = pool.Cast<BeachVfx>().Last(v => v != null && v.gameObject.activeSelf && (BeachVfx.Cue)typeof(BeachVfx).GetField("kind", Hidden).GetValue(v) == cue);
                try
                {
                    foreach (var root in new[] { before, after.gameObject })
                    {
                        foreach (var mesh in root.GetComponentsInChildren<MeshFxPlayer>(true)) mesh.Evaluate(0.24f);
                        int seed = 137;
                        foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                        {
                            ps.useAutoRandomSeed = false;
                            ps.randomSeed = (uint)seed++;
                            ps.Simulate(0.24f, false, true, true);
                        }
                    }

                    typeof(BeachVfx).GetMethod("DrawAccents", Hidden).Invoke(after, new object[] { 10.24f });
                    Frame(camera, Origin, cue == BeachVfx.Cue.BossRoar ? 9f : 7f);
                    paths.Add(Capture(camera, fixture, "Compare-" + cue));
                }
                finally
                {
                    Object.DestroyImmediate(before);
                    Object.DestroyImmediate(after.gameObject);
                    Object.DestroyImmediate(owner);
                }
            }

            var warningOwner = new GameObject("Actual trap warnings owner");
            BeachAttackWarning tracking = null;
            BeachAttackWarning locked = null;
            BeachAttackWarning.Show(ref tracking, warningOwner.transform, Origin + Vector3.left * 3.5f, 2.5f, false);
            BeachAttackWarning.Show(ref locked, warningOwner.transform, Origin + Vector3.right * 3.5f, 2.5f, true);
            foreach (var warning in new[] { tracking, locked }) typeof(BeachAttackWarning).GetMethod("Draw", Hidden).Invoke(warning, new object[] { Time.time + 0.55f });
            Frame(camera, Origin, 4.4f);
            paths.Add(Capture(camera, fixture, "Trap-Tracking-And-Locked"));
            Object.DestroyImmediate(warningOwner);

            var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
            var avatar = Object.Instantiate(catalog.Find("casual").playerPrefab);
            foreach (var behaviour in avatar.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
            avatar.GetComponent<CharacterController>().enabled = false;
            avatar.transform.position = Origin;
            var animator = avatar.GetComponent<Animator>();
            animator.Rebind();
            animator.Update(0f);
            var hp = avatar.GetComponent<Health>();
            hp.ResetHealth();
            var combat = avatar.GetComponent<PlayerCombat>();
            typeof(PlayerCombat).GetMethod("Awake", Hidden).Invoke(combat, null);
            var aim = new GameObject("Skill aim fixture", typeof(Camera)).GetComponent<Camera>();
            aim.enabled = false;
            aim.transform.position = Origin + Vector3.up;
            aim.transform.rotation = Quaternion.identity;
            typeof(PlayerCombat).GetField("aimCamera", Hidden).SetValue(combat, aim);
            var runtime = avatar.AddComponent<BeachCharacterSkillRuntime>();
            runtime.enabled = false;
            runtime.Configure(combat, hp);
            foreach (var skill in new[] { BeachCharacterSkill.Pulse, BeachCharacterSkill.Overclock, BeachCharacterSkill.Medic, BeachCharacterSkill.Shield, BeachCharacterSkill.Decoy, BeachCharacterSkill.Frost, BeachCharacterSkill.Turret })
            {
                runtime.ClearWorld();
                combat.ClearCharacterSkills();
                hp.ResetHealth();
                Physics.SyncTransforms();
                if (!runtime.TryActivate(skill)) throw new InvalidOperationException("Actual skill did not activate: " + skill + " / " + runtime.FailureMessage);
                runtime.Tick(Time.time + 0.32f);
                Vector3 focus = Origin;
                string field = skill == BeachCharacterSkill.Frost ? "frost" : skill == BeachCharacterSkill.Turret ? "turret" : skill == BeachCharacterSkill.Decoy ? "decoy" : null;
                if (field != null)
                {
                    var world = (GameObject)typeof(BeachCharacterSkillRuntime).GetField(field, Hidden).GetValue(runtime);
                    if (world != null) focus = world.transform.position;
                }

                Frame(camera, focus + Vector3.up * 0.6f, skill == BeachCharacterSkill.Frost ? 7.4f : skill == BeachCharacterSkill.Pulse ? 5.2f : 2.4f);
                paths.Add(Capture(camera, fixture, "Character-" + skill));
            }

            runtime.ClearWorld();
        }
        finally
        {
            if (navigation.valid) navigation.Remove();
            if (nav != null) Object.DestroyImmediate(nav);
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(fixture, true);
            if (sand != null) Object.DestroyImmediate(sand);
            UnityEngine.Random.state = random;
        }

        File.WriteAllText(Output + "/CaptureNotes.txt", "Isolated Edit Mode renders. Compare images: left is original authored prefab; right is current real pooled effect. Both sampled at 0.24 seconds with identical particle seeds. Skill images use actual TryActivate/Tick on the starter prefab with a temporary nav floor. Trap tracking/locked use actual Show calls. These are staged renders, not frame-time or device measurements.\n" + string.Join("\n", paths));
        return paths.Count + " real effect/skill captures in " + Output;
    }

    private static void Frame(Camera camera, Vector3 focus, float size)
    {
        camera.orthographicSize = size;
        camera.transform.position = focus + new Vector3(5f, 12f, -15f);
        camera.transform.LookAt(focus);
    }

    private static string Capture(Camera camera, Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects()) foreach (var child in root.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 30;
        var previous = RenderTexture.active;
        var target = new RenderTexture(1400, 900, 24);
        var image = new Texture2D(1400, 900, TextureFormat.RGB24, false);
        try
        {
            camera.aspect = 1400f / 900f;
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0f, 0f, 1400f, 900f), 0, 0);
            image.Apply();
            string path = Output + "/" + name + ".png";
            File.WriteAllBytes(path, image.EncodeToPNG());
            return path;
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
        }
    }
}
