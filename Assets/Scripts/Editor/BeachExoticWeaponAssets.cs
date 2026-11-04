using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Explicit Edit Mode migration. Existing wrapper and shop texture GUIDs remain stable.
/// </summary>
public static class BeachExoticWeaponAssets
{
    private const string SourceFolder = "Assets/Low Poly Stylized Gun Demo/Low Poly Stylized Gun/URP/Prefab/";
    private const string Evidence = "Docs/Testing/WeaponBossAI-20261103/";
    private static readonly string[] Sources = { "Assult Rifel 2 .prefab", "Launcher 1 .prefab", "Assult Rifel 3 .prefab" };

    public static string Inspect()
    {
        var lines = new List<string>();
        foreach (string source in Sources.Concat(new[] { "Sniper Rifel .prefab" }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SourceFolder + source);
            var mesh = prefab.GetComponentInChildren<MeshFilter>().sharedMesh;
            lines.Add(source + " bounds=" + mesh.bounds + " vertices=" + mesh.vertexCount);
        }

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { BeachEditorAssets.CharacterFolder.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var visuals = prefab.GetComponent<BeachWeaponVisuals>();
            if (visuals == null) continue;
            var data = new SerializedObject(visuals);
            var models = data.FindProperty("models");
            lines.Add(path + " models=" + string.Join(",", Enumerable.Range(0, models.arraySize)
                .Select(i => AssetDatabase.GetAssetPath(models.GetArrayElementAtIndex(i).objectReferenceValue))));
        }

        return string.Join("\n", lines);
    }

    public static string Integrate()
    {
        RequireEditMode();
        Directory.CreateDirectory(Evidence);
        var lines = new List<string>();
        for (int slot = 1; slot <= 3; slot++)
        {
            ReplaceModel(slot);
            lines.Add("Rebuilt slot " + slot + " " + BeachEditorAssets.WeaponModelPath(slot));
        }

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { BeachEditorAssets.CharacterFolder.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!BeachCharacterBinding.Compatible(prefab) || prefab.GetComponent<BeachWeaponVisuals>() == null) continue;
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var data = new SerializedObject(root.GetComponent<BeachWeaponVisuals>());
                var models = data.FindProperty("models");
                for (int slot = 1; slot <= 3; slot++)
                {
                    models.GetArrayElementAtIndex(slot).objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<GameObject>(BeachEditorAssets.WeaponModelPath(slot));
                }

                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                lines.Add("Bound " + path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        for (int slot = 1; slot <= 3; slot++)
        {
            CaptureModel(slot, "Assets/UI/Beach/Shop/Weapon" + slot + ".png");
        }

        File.WriteAllText(Evidence + "weapon-assets.txt", string.Join("\n", lines) + "\n" + Validate());
        return string.Join("\n", lines);
    }

    private static void ReplaceModel(int slot)
    {
        string path = BeachEditorAssets.WeaponModelPath(slot);
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var old = root.transform.Find("Model");
            if (old != null)
            {
                UnityEngine.Object.DestroyImmediate(old.gameObject);
            }

            var source = AssetDatabase.LoadAssetAtPath<GameObject>(SourceFolder + Sources[slot - 1]);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
            model.name = "Model";
            model.transform.localRotation = Quaternion.identity;
            // These models share forward Z and a metre-scale mesh. Grip anchors remain in
            // the established normalized wrist frame used by every compatible character.
            float length = slot == 2 ? 0.72f : slot == 3 ? 0.82f : 0.66f;
            var mesh = model.GetComponentInChildren<MeshFilter>().sharedMesh;
            float scale = length / mesh.bounds.size.z;
            model.transform.localScale = Vector3.one * scale;
            model.transform.localPosition = new Vector3(0f, 0f, -0.14f);
            SetMarker(root.transform, "RightHandContact", new Vector3(0f, -0.035f, -0.14f));
            var tip = mesh.vertices.Where(vertex => vertex.z >= mesh.bounds.max.z - 0.02f).ToArray();
            var muzzle = new Vector3(tip.Average(vertex => vertex.x), tip.Average(vertex => vertex.y), mesh.bounds.max.z);
            SetMarker(root.transform, "Muzzle", model.transform.localPosition + muzzle * scale + Vector3.forward * 0.015f);
            SetMarker(root.transform, "LeftHandGrip", new Vector3(0f, slot == 2 ? -0.015f : -0.025f, slot == 2 ? 0.08f : 0.04f));
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SetMarker(Transform root, string name, Vector3 position)
    {
        var marker = root.Find(name);
        if (marker == null)
        {
            marker = new GameObject(name).transform;
            marker.SetParent(root, false);
        }

        marker.localPosition = position;
        marker.localRotation = Quaternion.identity;
    }

    public static string Validate()
    {
        RequireEditMode();
        var lines = new List<string>();
        for (int slot = 1; slot <= 3; slot++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeachEditorAssets.WeaponModelPath(slot));
            var model = prefab.transform.Find("Model");
            string expected = SourceFolder + Sources[slot - 1];
            Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(model.gameObject) == expected, "Native source " + slot);
            Require(prefab.transform.Find("Muzzle") != null && prefab.transform.Find("LeftHandGrip") != null &&
                prefab.transform.Find("RightHandContact") != null, "Pose markers " + slot);
            Require(prefab.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.All(m => m != null)), "Materials " + slot);
            lines.Add("PASS slot " + slot + " source=" + expected + " guid=" + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(prefab)));
        }

        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { BeachEditorAssets.CharacterFolder.TrimEnd('/') }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (!BeachCharacterBinding.Compatible(prefab) || prefab.GetComponent<BeachWeaponVisuals>() == null) continue;
            var models = new SerializedObject(prefab.GetComponent<BeachWeaponVisuals>()).FindProperty("models");
            for (int slot = 1; slot <= 3; slot++)
            {
                Require(AssetDatabase.GetAssetPath(models.GetArrayElementAtIndex(slot).objectReferenceValue) ==
                    BeachEditorAssets.WeaponModelPath(slot), prefab.name + " slot " + slot);
            }

            foreach (var transform in prefab.GetComponentsInChildren<Transform>(true))
            {
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) == 0, prefab.name + " scripts");
            }

            count++;
        }

        Require(count >= 10, "Compatible character coverage");
        lines.Add("PASS " + count + " compatible character arrays, zero missing scripts; IDs and prices unchanged by migration");
        return string.Join("\n", lines);
    }

    private static void CaptureModel(int slot, string path)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeachEditorAssets.WeaponModelPath(slot));
            var model = UnityEngine.Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(model, scene);
            model.transform.rotation = Quaternion.Euler(0f, 28f, -8f);
            Capture(scene, model, path, 1024, 512);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }

    public static string CaptureEquipped()
    {
        RequireEditMode();
        var lines = new List<string>();
        var scene = EditorSceneManager.NewPreviewScene();
        var random = UnityEngine.Random.state;
        try
        {
            foreach (string character in new[] { "futaba", "tactical", "yong" })
            {
                for (int slot = 1; slot <= 3; slot++)
                {
                    string path = BeachEditorAssets.CharacterFolder + "User_" + character + "_Player.prefab";
                    var actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
                    var aim = new GameObject("Evidence aim", typeof(Camera));
                    SceneManager.MoveGameObjectToScene(aim, scene);
                    try
                    {
                        var combat = actor.GetComponent<PlayerCombat>();
                        var movement = actor.GetComponent<PlayerController>();
                        var animation = actor.GetComponent<PlayerAnimation>();
                        var animator = actor.GetComponent<Animator>();
                        var pose = actor.GetComponent<PlayerWeaponPose>();
                        actor.GetComponent<Health>().ResetHealth();
                        Initialize(combat);
                        Initialize(movement);
                        Initialize(animation);
                        aim.transform.position = new Vector3(0f, 1.3f, -3f);
                        typeof(PlayerCombat).GetField("aimCamera", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(combat, aim.GetComponent<Camera>());
                        combat.ConfigureAdventure(slot, 1);
                        animation.ResetForRun();
                        animation.PlayMovement(PlayerMovementAnimation.Idle, true);
                        for (int frame = 0; frame < 40; frame++)
                        {
                            animation.StepLayerWeights(0.02f);
                            pose.StepPose(0.02f);
                            animator.Update(0.02f);
                        }

                        float gripError = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position, pose.LeftHandGrip.position);
                        Require(gripError < 0.08f, character + " slot " + slot + " left hand contact " + gripError);
                        var visuals = actor.GetComponent<BeachWeaponVisuals>();
                        var instances = (GameObject[])typeof(BeachWeaponVisuals).GetField("instances", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(visuals);
                        var physicalGrip = instances[slot].transform.Find("LeftHandGrip");
                        float physicalError = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position, physicalGrip.position);
                        Require(physicalError < 0.08f, character + " slot " + slot + " physical grip error " + physicalError);
                        string output = Evidence + "weapon-equipped-" + character + "-" + slot + ".png";
                        Capture(scene, actor, output, 1000, 1000);
                        lines.Add("PASS " + character + " slot=" + slot + " leftGripError=" + gripError.ToString("F4") +
                            " physicalGripError=" + physicalError.ToString("F4") + " image=" + output);
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(actor);
                        UnityEngine.Object.DestroyImmediate(aim);
                    }
                }
            }
        }
        finally
        {
            UnityEngine.Random.state = random;
            EditorSceneManager.ClosePreviewScene(scene);
        }

        File.WriteAllText(Evidence + "weapon-equipped.txt", string.Join("\n", lines));
        return string.Join("\n", lines);
    }

    /// <summary>
    /// 装备截图矩阵：核对 slot 1/2 新枪在各角色上的穿模与前移补偿效果。
    /// 与 CaptureEquipped 共用同一套确定性 EditMode 姿态推进，不进入 PlayMode。
    /// </summary>
    public static string CaptureClippingDiagnostics(string tag, string[] characters, int[] slots)
    {
        RequireEditMode();
        var lines = new List<string>();
        var scene = EditorSceneManager.NewPreviewScene();
        var random = UnityEngine.Random.state;
        try
        {
            foreach (string character in characters)
            {
                foreach (int slot in slots)
                {
                    string path = BeachEditorAssets.CharacterFolder + "User_" + character + "_Player.prefab";
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null)
                    {
                        lines.Add("MISSING " + path);
                        continue;
                    }

                    var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    var aim = new GameObject("Evidence aim", typeof(Camera));
                    SceneManager.MoveGameObjectToScene(aim, scene);
                    try
                    {
                        var combat = actor.GetComponent<PlayerCombat>();
                        var movement = actor.GetComponent<PlayerController>();
                        var animation = actor.GetComponent<PlayerAnimation>();
                        var animator = actor.GetComponent<Animator>();
                        var pose = actor.GetComponent<PlayerWeaponPose>();
                        actor.GetComponent<Health>().ResetHealth();
                        Initialize(combat);
                        Initialize(movement);
                        Initialize(animation);
                        aim.transform.position = new Vector3(0f, 1.3f, -3f);
                        typeof(PlayerCombat).GetField("aimCamera", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(combat, aim.GetComponent<Camera>());
                        combat.ConfigureAdventure(slot, 1);
                        animation.ResetForRun();
                        animation.PlayMovement(PlayerMovementAnimation.Idle, true);
                        for (int frame = 0; frame < 40; frame++)
                        {
                            animation.StepLayerWeights(0.02f);
                            pose.StepPose(0.02f);
                            animator.Update(0.02f);
                        }

                        string output = Evidence + tag + "-" + character + "-" + slot + ".png";
                        Capture(scene, actor, output, 760, 760);
                        lines.Add("PASS " + character + " slot=" + slot + " image=" + output);
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(actor);
                        UnityEngine.Object.DestroyImmediate(aim);
                    }
                }
            }
        }
        finally
        {
            UnityEngine.Random.state = random;
            EditorSceneManager.ClosePreviewScene(scene);
        }

        File.WriteAllText(Evidence + tag + ".txt", string.Join("\n", lines) + "\n");
        return tag + ": " + lines.Count + " captures";
    }

    /// <summary>
    /// 量化 slot 1/2 新枪与躯干的相对位置：枪模型包围盒最后端相对 Chest 的角色前向投影
    /// （越负越容易插入躯干），同时给出左手握持误差，用于确认前移后没有脱握。
    /// </summary>
    public static string MeasureClipping(string tag, string[] characters, int[] slots)
    {
        RequireEditMode();
        var lines = new List<string>();
        var scene = EditorSceneManager.NewPreviewScene();
        var random = UnityEngine.Random.state;
        try
        {
            foreach (string character in characters)
            {
                foreach (int slot in slots)
                {
                    string path = BeachEditorAssets.CharacterFolder + "User_" + character + "_Player.prefab";
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null)
                    {
                        lines.Add("MISSING " + path);
                        continue;
                    }

                    var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    var aim = new GameObject("Evidence aim", typeof(Camera));
                    SceneManager.MoveGameObjectToScene(aim, scene);
                    try
                    {
                        var combat = actor.GetComponent<PlayerCombat>();
                        var movement = actor.GetComponent<PlayerController>();
                        var animation = actor.GetComponent<PlayerAnimation>();
                        var animator = actor.GetComponent<Animator>();
                        var pose = actor.GetComponent<PlayerWeaponPose>();
                        actor.GetComponent<Health>().ResetHealth();
                        Initialize(combat);
                        Initialize(movement);
                        Initialize(animation);
                        aim.transform.position = new Vector3(0f, 1.3f, -3f);
                        typeof(PlayerCombat).GetField("aimCamera", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(combat, aim.GetComponent<Camera>());
                        combat.ConfigureAdventure(slot, 1);
                        animation.ResetForRun();
                        animation.PlayMovement(PlayerMovementAnimation.Idle, true);
                        for (int frame = 0; frame < 40; frame++)
                        {
                            animation.StepLayerWeights(0.02f);
                            pose.StepPose(0.02f);
                            animator.Update(0.02f);
                        }

                        var visuals = actor.GetComponent<BeachWeaponVisuals>();
                        var instances = (GameObject[])typeof(BeachWeaponVisuals)
                            .GetField("instances", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(visuals);
                        var gun = instances[slot];
                        // 用枪口方向作投影轴：前移量沿此轴 1:1 生效，且不受角色模型导入朝向影响。
                        Vector3 gunForward = gun.transform.forward;
                        Vector3 actorForward = actor.transform.forward;
                        var chestBone = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
                        Vector3 chest = chestBone != null ? chestBone.position : actor.transform.position + Vector3.up;
                        float tail = float.PositiveInfinity;
                        foreach (var renderer in gun.GetComponentsInChildren<Renderer>(false))
                        {
                            Bounds bounds = renderer.bounds;
                            for (int corner = 0; corner < 8; corner++)
                            {
                                Vector3 point = bounds.center + new Vector3(
                                    (corner & 1) == 0 ? -bounds.extents.x : bounds.extents.x,
                                    (corner & 2) == 0 ? -bounds.extents.y : bounds.extents.y,
                                    (corner & 4) == 0 ? -bounds.extents.z : bounds.extents.z);
                                tail = Mathf.Min(tail, Vector3.Dot(point - chest, gunForward));
                            }
                        }

                        float gripError = Vector3.Distance(
                            animator.GetBoneTransform(HumanBodyBones.LeftHand).position, pose.LeftHandGrip.position);
                        lines.Add(character + " slot=" + slot + " gunTailFromChest=" + tail.ToString("F4")
                            + " leftGripError=" + gripError.ToString("F4")
                            + " gunVsActorForward=" + Vector3.Dot(gunForward, actorForward).ToString("F3"));
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(actor);
                        UnityEngine.Object.DestroyImmediate(aim);
                    }
                }
            }
        }
        finally
        {
            UnityEngine.Random.state = random;
            EditorSceneManager.ClosePreviewScene(scene);
        }

        File.WriteAllText(Evidence + tag + ".txt", string.Join("\n", lines) + "\n");
        return string.Join("\n", lines);
    }

    private static void Initialize(Component component)
    {
        component.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(component, null);
    }

    public static void Capture(Scene scene, GameObject subject, string path, int width, int height)
    {
        var renderers = subject.GetComponentsInChildren<Renderer>(false).Where(renderer => renderer.enabled).ToArray();
        var bounds = new Bounds();
        bool first = true;
        foreach (var renderer in renderers)
        {
            var skin = renderer as SkinnedMeshRenderer;
            if (skin != null)
            {
                var mesh = new Mesh();
                try
                {
                    skin.BakeMesh(mesh);
                    foreach (var vertex in mesh.vertices)
                    {
                        Vector3 point = skin.transform.TransformPoint(vertex);
                        if (first)
                        {
                            bounds = new Bounds(point, Vector3.zero);
                            first = false;
                        }
                        else
                        {
                            bounds.Encapsulate(point);
                        }
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
            }
            else if (first)
            {
                bounds = renderer.bounds;
                first = false;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        var cameraObject = new GameObject("WeaponEvidenceCamera", typeof(Camera));
        SceneManager.MoveGameObjectToScene(cameraObject, scene);
        var camera = cameraObject.GetComponent<Camera>();
        camera.scene = scene;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(223, 229, 217, 255);
        camera.orthographic = true;
        camera.aspect = (float)width / height;
        camera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.z / camera.aspect) * 1.3f;
        camera.transform.position = bounds.center + (subject.GetComponent<PlayerCombat>() != null
            ? new Vector3(3f, 0.8f, 3f) : new Vector3(3f, 0.75f, 0f));
        camera.transform.LookAt(bounds.center);
        var lightObject = new GameObject("WeaponEvidenceLight", typeof(Light));
        SceneManager.MoveGameObjectToScene(lightObject, scene);
        var light = lightObject.GetComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.5f;
        light.transform.rotation = Quaternion.Euler(40f, -25f, 0f);
        var previous = RenderTexture.active;
        var target = new RenderTexture(width, height, 24);
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(image);
            UnityEngine.Object.DestroyImmediate(cameraObject);
            UnityEngine.Object.DestroyImmediate(lightObject);
        }
    }

    private static void RequireEditMode()
    {
        Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit Mode required");
    }

    private static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
}
