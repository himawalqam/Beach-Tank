using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class BeachStylizedGunSetup
{
    public const string Output = "Assets/Gameplay/Weapons/CoastalDemo/";
    private const string Source = "Assets/Low Poly Stylized Gun Demo/Low Poly Stylized Gun/URP/Prefab/";
    public static readonly string[] Slugs = { "Assult Rifel 1 ", "Assult Rifel 3 ", "Assult Rifel 2 ", "Sniper Rifel ", "Assult Rifel 4 " };
    private static readonly string[] Names = { "CoastalRifle", "SurfSMG", "CoralShotgun", "CoastalPrecision", "TidalElectric" };
    private static readonly float[] Lengths = { 0.86f, 0.62f, 0.86f, 1.1f, 0.76f };

    public static string ModelPath(int index) => index == BeachWeaponCatalog.IronGuard ? Output + "IronGuard.prefab" : index == 1 ? "Assets/Gameplay/Weapons/Styloo/mac10.prefab" : index == 2 ? "Assets/Gameplay/Weapons/Styloo/shotgun.prefab" : index == 3 ? "Assets/Gameplay/Weapons/Styloo/awp.prefab" : Output + Names[index] + ".prefab";

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        Directory.CreateDirectory(Output);
        Directory.CreateDirectory("Assets/UI/Beach/Shop");
        AssetDatabase.Refresh();
        var models = Enumerable.Range(0, BeachWeaponCatalog.Count).Select(i => i == BeachWeaponCatalog.IronGuard ? CreateIronModel() : i == 0 || i == 4 ? CreateModel(i) : AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(i))).ToArray();
        if (models.Any(m => m == null)) throw new InvalidOperationException("Every catalog weapon requires its own authored model.");
        var paths = AssetDatabase.FindAssets("t:Prefab", new[] { BeachUserCharactersSetup.Output }).Select(AssetDatabase.GUIDToAssetPath).Where(p => AssetDatabase.LoadAssetAtPath<GameObject>(p).GetComponent<PlayerCombat>() != null).Distinct().ToArray();
        foreach (string path in paths)
        {
            var actor = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Bind(actor, models);
                PrefabUtility.SaveAsPrefabAsset(actor, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(actor);
            }
        }

        RenderPictures(models);
        return models.Length + " catalog weapon models installed on " + paths.Length + " player prefabs; native Iron Guard rifle and matching shop renders included.";
    }

    private static GameObject CreateIronModel()
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var actor = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/SciFiWarriorPBRHPPolyart/Prefabs/PolyartCharacter.prefab"),
            scene
        );
        var root = new GameObject("IronGuard");
        try
        {
            var a = actor.GetComponent<Animator>();
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.Rebind();
            a.Update(0);
            a.Play("Idle_Guard_AR", 0, 0.3f);
            a.SetLayerWeight(1, 1);
            a.Play("Idle_Shoot_Ar", 1, 0.3f);
            a.Update(0.01f);
            var right = a.GetBoneTransform(HumanBodyBones.RightHand);
            var left = a.GetBoneTransform(HumanBodyBones.LeftHand);
            var renderer = actor.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "AssaultRifle");
            var source = renderer.sharedMesh;
            var weights = source.boneWeights;
            var raw = source.vertices;
            var matrices = renderer.bones.Select((bone, i) => bone.localToWorldMatrix * source.bindposes[i]).ToArray();
            // Freeze the original weapon skin in its authored hold pose, without the source renderer's import-scale offset.
            var rotation = Quaternion.FromToRotation(left.position - right.position, Vector3.forward);
            var vertices = raw.Select((v, i) => rotation * (matrices[weights[i].boneIndex0].MultiplyPoint3x4(v) * weights[i].weight0 + matrices[weights[i].boneIndex1].MultiplyPoint3x4(v) * weights[i].weight1 + matrices[weights[i].boneIndex2].MultiplyPoint3x4(v) * weights[i].weight2 + matrices[weights[i].boneIndex3].MultiplyPoint3x4(v) * weights[i].weight3 - right.position)).ToArray();
            float minimum = vertices.Min(v => v.z);
            float maximum = vertices.Max(v => v.z);
            float scale = 0.98f / (maximum - minimum);
            var contact = new Vector3(0, -0.035f, -0.14f);
            var mesh = Object.Instantiate(source);
            mesh.name = "IronGuardRifle";
            mesh.vertices = vertices.Select(v => v * scale + contact).ToArray();
            mesh.boneWeights = Array.Empty<BoneWeight>();
            mesh.bindposes = Array.Empty<Matrix4x4>();
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            string meshPath = Output + "IronGuardMesh.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            else
            {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                mesh = existing;
                EditorUtility.SetDirty(mesh);
            }

            var visual = new GameObject("Model", typeof(MeshFilter), typeof(MeshRenderer));
            visual.transform.SetParent(root.transform, false);
            visual.GetComponent<MeshFilter>().sharedMesh = mesh;
            visual.GetComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            var tip = vertices.Where(v => v.z > maximum - (maximum - minimum) * 0.01f).ToArray();
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = tip.Aggregate(Vector3.zero, (sum, v) => sum + v) / tip.Length * scale + contact + Vector3.forward * 0.005f;
            var grip = new GameObject("LeftHandGrip").transform;
            grip.SetParent(root.transform, false);
            Vector3 support = rotation * (left.position - right.position);
            grip.localPosition = vertices.OrderBy(v => (v - support).sqrMagnitude).First() * scale + contact;
            var hand = new GameObject("RightHandContact").transform;
            hand.SetParent(root.transform, false);
            hand.localPosition = contact;
            return PrefabUtility.SaveAsPrefabAsset(root, ModelPath(BeachWeaponCatalog.IronGuard));
        }
        finally
        {
            Object.DestroyImmediate(root);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static GameObject CreateModel(int index)
    {
        var root = new GameObject(Names[index]);
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Source + Slugs[index] + ".prefab"));
        try
        {
            visual.transform.SetParent(root.transform, false);
            visual.name = "Model";
            var points = visual.GetComponentsInChildren<MeshFilter>().SelectMany(m => m.sharedMesh.vertices.Select(v => m.transform.TransformPoint(v))).ToArray();
            if (points.Length == 0) throw new InvalidOperationException("Mesh required: " + Slugs[index]);
            float zMin = points.Min(p => p.z);
            float zMax = points.Max(p => p.z);
            float scale = Lengths[index] / (zMax - zMin);
            Vector3 contact = new Vector3(0, -0.08f, 0);
            Vector3 offset = new Vector3(0, -0.035f, -0.14f) - contact * scale;
            visual.transform.localScale *= scale;
            visual.transform.localPosition = offset;
            var end = points.Where(p => p.z > zMax - (zMax - zMin) * 0.006f).ToArray();
            Vector3 tip = end.Aggregate(Vector3.zero, (sum, p) => sum + p) / end.Length;
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(root.transform, false);
            muzzle.localPosition = tip * scale + offset + Vector3.forward * 0.005f;
            var desired = new Vector3(0, -0.02f, 0.27f);
            var front = points.OrderBy(p => (p - desired).sqrMagnitude).First();
            var grip = new GameObject("LeftHandGrip").transform;
            grip.SetParent(root.transform, false);
            grip.localPosition = front * scale + offset;
            var right = new GameObject("RightHandContact").transform;
            right.SetParent(root.transform, false);
            right.localPosition = new Vector3(0, -0.035f, -0.14f);
            foreach (var c in root.GetComponentsInChildren<Collider>())
            {
                Object.DestroyImmediate(c);
            }

            return PrefabUtility.SaveAsPrefabAsset(root, Output + Names[index] + ".prefab");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void Set(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static void Bind(GameObject actor, GameObject[] models)
    {
        if (actor.GetComponent<Animator>().avatar.name == "Polyart_MeshAvatar") return;
        models = models.Take(BeachWeaponCatalog.IronGuard).ToArray();
        var component = actor.GetComponent<BeachWeaponVisuals>();
        Transform weapon;
        Transform muzzle;
        Transform grip;
        Renderer renderer;
        if (component != null)
        {
            var old = new SerializedObject(component);
            weapon = (Transform)old.FindProperty("weaponRoot").objectReferenceValue;
            muzzle = (Transform)old.FindProperty("firePoint").objectReferenceValue;
            grip = (Transform)old.FindProperty("leftHandGrip").objectReferenceValue;
            renderer = (Renderer)old.FindProperty("originalRenderer").objectReferenceValue;
            var preview = (GameObject)old.FindProperty("authoredPreview").objectReferenceValue;
            if (preview != null)
            {
                Object.DestroyImmediate(preview);
            }
        }
        else
        {
            var anim = actor.GetComponent<Animator>();
            var hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            weapon = new GameObject("CoastalWeaponSocket").transform;
            weapon.SetPositionAndRotation(hand.position, actor.transform.rotation);
            weapon.SetParent(hand, true);
            muzzle = (Transform)new SerializedObject(actor.GetComponent<PlayerCombat>()).FindProperty("firePoint").objectReferenceValue;
            muzzle.SetParent(weapon, true);
            grip = new GameObject("CoastalLeftGrip").transform;
            grip.SetParent(weapon, false);
            renderer = actor.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "AssaultRifle");
            component = actor.AddComponent<BeachWeaponVisuals>();
            Set(component, "weaponRoot", weapon);
            Set(component, "firePoint", muzzle);
            Set(component, "leftHandGrip", grip);
            Set(component, "originalRenderer", renderer);
        }

        var so = new SerializedObject(component);
        var list = so.FindProperty("models");
        list.arraySize = models.Length;
        so.FindProperty("normalizeModelScale").boolValue = true;
        for (int i = 0; i < models.Length; i++)
        {
            list.GetArrayElementAtIndex(i).objectReferenceValue = models[i];
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        var child = (GameObject)PrefabUtility.InstantiatePrefab(models[0], weapon);
        child.name = "AuthoredWeaponPreview";
        BeachWeaponVisuals.FitModel(child.transform, weapon);
        Set(component, "authoredPreview", child);
        if (renderer != null)
        {
            renderer.enabled = false;
        }

        muzzle.position = child.transform.Find("Muzzle").position;
        grip.position = child.transform.Find("LeftHandGrip").position;
        if (actor.GetComponent<PlayerWeaponPose>() == null)
        {
            weapon.name = "IronWeaponMount";
            var combat = actor.GetComponent<PlayerCombat>();
            Set(combat, "weaponVisual", weapon);
            Set(combat, "rightArmBone", null);
            Set(combat, "leftArmBone", null);
            BeachCombatExperienceSetup.ConfigurePlayer(actor);
            var calibrated = actor.GetComponent<PlayerWeaponPose>().LeftHandGrip;
            Set(component, "leftHandGrip", calibrated);
            if (grip != calibrated)
            {
                Object.DestroyImmediate(grip.gameObject);
            }

            grip = calibrated;
            grip.position = child.transform.Find("LeftHandGrip").position;
        }

        if (renderer != null && models.All(m => m != null))
        {
            Set(component, "originalRenderer", null);
            if (renderer is SkinnedMeshRenderer)
            {
                Object.DestroyImmediate(renderer.gameObject);
            }
            else
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter != null)
                {
                    Object.DestroyImmediate(filter);
                }

                Object.DestroyImmediate(renderer);
            }

            foreach (var lod in actor.GetComponentsInChildren<LODGroup>(true))
            {
                var levels = lod.GetLODs();
                for (int i = 0; i < levels.Length; i++)
                {
                    levels[i].renderers = levels[i].renderers.Where(r => r != null).ToArray();
                }

                lod.SetLODs(levels);
                lod.RecalculateBounds();
            }
        }
    }

    private static void RenderPictures(GameObject[] models)
    {
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var cam = new GameObject("Gun catalog camera").AddComponent<Camera>();
            cam.orthographic = true;
            cam.cullingMask = 1 << 30;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.clear;
            var light = new GameObject("Softbox").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.transform.rotation = Quaternion.Euler(35, 35, 0);
            light.cullingMask = 1 << 30;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.gray;
            var rt = new RenderTexture(1024, 512, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            try
            {
                for (int i = 0; i < models.Length; i++)
                {
                    var go = Object.Instantiate(models[i]);
                    foreach (var t in go.GetComponentsInChildren<Transform>())
                    {
                        t.gameObject.layer = 30;
                    }

                    var renderers = go.GetComponentsInChildren<Renderer>();
                    var bounds = renderers[0].bounds;
                    foreach (var r in renderers)
                    {
                        bounds.Encapsulate(r.bounds);
                    }

                    cam.transform.position = bounds.center + new Vector3(-1, 0.14f, -0.16f) * bounds.size.magnitude * 2;
                    cam.transform.LookAt(bounds.center);
                    cam.orthographicSize = Mathf.Max(bounds.size.y * 0.7f, bounds.size.z * 0.31f);
                    cam.Render();
                    var previous = RenderTexture.active;
                    RenderTexture.active = rt;
                    var image = new Texture2D(1024, 512, TextureFormat.RGBA32, false);
                    try
                    {
                        image.ReadPixels(new Rect(0, 0, 1024, 512), 0, 0);
                        image.Apply();
                        File.WriteAllBytes("Assets/UI/Beach/Shop/Weapon" + i + ".png", image.EncodeToPNG());
                    }
                    finally
                    {
                        Object.DestroyImmediate(image);
                        RenderTexture.active = previous;
                        Object.DestroyImmediate(go);
                    }
                }
            }
            finally
            {
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }

        AssetDatabase.Refresh();
    }
}
