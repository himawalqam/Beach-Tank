using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class UnarmedPortraitCapture
{
    private const string Folder = "Docs/Testing/CharacterProfile-20261026";

    public static string Mona() => Capture("mona");
    public static string Polyart() => Capture("polyart");
    public static string Run() => Capture(null);

    private static string Capture(string only)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        {
            throw new InvalidOperationException("Idle Edit Mode required.");
        }

        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
        var report = new List<string>();
        foreach (var entry in catalog.characters.Where(e => !e.Retired && (only == null || e.id == only)))
        {
            bool male = entry.id == "mike" || entry.id == "ryan" || entry.id == "tactical" || entry.id == "polyart";
            string gender = male ? "Male" : "Female";
            string model = male ? "HumanM" : "HumanF";
            string animationPath = "Assets/Kevin Iglesias/Human Animations/Animations/" + gender + "/Idles/" + model + "@Idle01.fbx";
            var idle = AssetDatabase.LoadAllAssetsAtPath(animationPath).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (idle == null || !idle.humanMotion) throw new InvalidOperationException("Missing Humanoid unarmed idle: " + animationPath);
            string path = AssetDatabase.GetAssetPath(entry.portrait);
            if (!path.StartsWith("Assets/UI/Beach/Portraits/", StringComparison.Ordinal) || !path.EndsWith(".png", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Unexpected portrait destination: " + path);
            }

            string guid = AssetDatabase.AssetPathToGUID(path);
            report.Add(Render(entry, idle, path));
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            if (guid != AssetDatabase.AssetPathToGUID(path)) throw new InvalidOperationException("Portrait GUID changed: " + path);
        }

        Directory.CreateDirectory(Folder);
        File.WriteAllLines(Folder + (only == null ? "/portrait-capture.txt" : "/portrait-mona-probe.txt"), report);
        return string.Join("\n", report);
    }

    private static string Render(BeachCharacterCatalog.Entry entry, AnimationClip idle, string path)
    {
        var original = SceneManager.GetActiveScene();
        int sceneCount = SceneManager.sceneCount;
        var temporary = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        RenderTexture previous = RenderTexture.active;
        RenderTexture target = null;
        Texture2D image = null;
        AnimatorOverrideController display = null;
        Camera camera = null;
        try
        {
            SceneManager.SetActiveScene(temporary);
            var actor = UnityEngine.Object.Instantiate(entry.playerPrefab);
            actor.name = "Unarmed portrait copy " + entry.id;
            actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var behaviour in actor.GetComponentsInChildren<MonoBehaviour>(true))
            {
                behaviour.enabled = false;
            }

            foreach (var child in actor.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = 31;
            }

            foreach (var lod in actor.GetComponentsInChildren<LODGroup>())
            {
                lod.ForceLOD(0);
            }

            foreach (var renderer in actor.GetComponentsInChildren<Renderer>(true).Where(r => r.name.EndsWith("_LOD1")))
            {
                renderer.enabled = false;
            }

            var combat = actor.GetComponent<PlayerCombat>();
            var weapon = combat != null ? new SerializedObject(combat).FindProperty("weaponVisual").objectReferenceValue as Transform : null;
            if (entry.id == "polyart")
            {
                // The native iron-guard rifle is not assigned to PlayerCombat's optional visual socket.
                weapon = actor.GetComponentsInChildren<Transform>(true).Single(t => t.name == "AssaultRifle");
            }

            if (weapon == null || weapon == actor.transform) throw new InvalidOperationException("Weapon root unresolved for " + entry.id);
            weapon.gameObject.SetActive(false);
            var variants = actor.GetComponent<BeachWeaponVisuals>();
            if (variants != null)
            {
                var fields = new SerializedObject(variants);
                var preview = fields.FindProperty("authoredPreview").objectReferenceValue as GameObject;
                if (preview != null) preview.SetActive(false);
            }

            var animator = actor.GetComponentInChildren<Animator>();
            if (!animator.isHuman || !animator.avatar.isValid) throw new InvalidOperationException("Invalid display avatar for " + entry.id);
            display = new AnimatorOverrideController(animator.runtimeAnimatorController);
            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            display.GetOverrides(overrides);
            display.ApplyOverrides(overrides.Select(p => new KeyValuePair<AnimationClip, AnimationClip>(p.Key, idle)).ToList());
            animator.runtimeAnimatorController = display;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            for (int layer = 1; layer < animator.layerCount; layer++)
            {
                animator.SetLayerWeight(layer, 0f);
            }
            animator.Play("Idle_Guard_AR", 0, 0.35f);
            animator.Update(0.01f);
            Vector3 leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand).position;
            Vector3 rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand).position;
            float hips = animator.GetBoneTransform(HumanBodyBones.Hips).position.y;
            if (leftHand.y > hips + 0.25f || rightHand.y > hips + 0.25f)
            {
                throw new InvalidOperationException("Unarmed idle still raises hands to firing height: " + entry.id);
            }

            var bounds = VisibleBounds(actor);
            camera = new GameObject("Portrait camera", typeof(Camera)).GetComponent<Camera>();
            camera.orthographic = true;
            camera.aspect = 512f / 896f;
            camera.orthographicSize = Mathf.Max(bounds.extents.y, bounds.extents.x / camera.aspect) * 1.07f;
            camera.cullingMask = 1 << 31;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 25f;
            camera.transform.position = bounds.center + new Vector3(1.1f, 0.25f, 5f).normalized * 10f;
            camera.transform.LookAt(bounds.center);
            var sun = new GameObject("Portrait sun", typeof(Light)).GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.cullingMask = 1 << 31;
            sun.intensity = 1.2f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.transform.rotation = Quaternion.Euler(35f, 160f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.62f, 0.66f);
            target = new RenderTexture(512, 896, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image = new Texture2D(512, 896, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, 512, 896), 0, 0);
            image.Apply();
            var pixels = image.GetPixels32();
            int left = image.width;
            int right = 0;
            int bottom = image.height;
            int top = 0;
            for (int y = 0; y < image.height; y++)
            {
                for (int x = 0; x < image.width; x++)
                {
                    if (pixels[y * image.width + x].a < 12) continue;
                    left = Mathf.Min(left, x);
                    right = Mathf.Max(right, x);
                    bottom = Mathf.Min(bottom, y);
                    top = Mathf.Max(top, y);
                }
            }

            if (right <= left || top <= bottom) throw new InvalidOperationException("Empty initial portrait: " + entry.id);
            // Imported rigs have different cached renderer bounds. Fit the actual silhouette, then render at full resolution.
            float verticalSpan = camera.orthographicSize * 2f;
            Vector2 center = new Vector2((left + right) * 0.5f / image.width - 0.5f, (bottom + top) * 0.5f / image.height - 0.5f);
            camera.transform.position += camera.transform.right * (center.x * verticalSpan * camera.aspect) + camera.transform.up * (center.y * verticalSpan);
            camera.orthographicSize *= Mathf.Max((right - left + 1f) / (image.width * 0.88f), (top - bottom + 1f) / (image.height * 0.93f));
            camera.Render();
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            image.Apply();
            pixels = image.GetPixels32();
            int visible = 0;
            int border = 0;
            for (int y = 0; y < image.height; y++)
            {
                for (int x = 0; x < image.width; x++)
                {
                    if (pixels[y * image.width + x].a < 12) continue;
                    visible++;
                    if (x < 3 || y < 3 || x >= image.width - 3 || y >= image.height - 3) border++;
                }
            }

            if (visible < 10000 || visible > pixels.Length * 0.8f || border > 0)
            {
                string renderers = string.Join("; ", actor.GetComponentsInChildren<Renderer>(true).Select(r => r.name + " enabled=" + r.enabled + " active=" + r.gameObject.activeInHierarchy + " " + r.bounds));
                throw new InvalidOperationException("Portrait alpha/framing invalid: " + entry.id + " visible=" + visible + " border=" + border + " baked=" + bounds + " ortho=" + camera.orthographicSize + " renderers=" + renderers);
            }

            File.WriteAllBytes(path, image.EncodeToPNG());
            return "PASS " + entry.id + " idle=" + idle.name + " hiddenWeapon=" + weapon.name + " hands=" + leftHand.y.ToString("F2") + "/" + rightHand.y.ToString("F2") + " hips=" + hips.ToString("F2") + " opaquePixels=" + visible + " edgePixels=" + border + " guid=" + AssetDatabase.AssetPathToGUID(path);
        }
        finally
        {
            if (camera != null) camera.targetTexture = null;
            RenderTexture.active = previous;
            if (target != null)
            {
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }

            if (image != null) UnityEngine.Object.DestroyImmediate(image);
            if (display != null) UnityEngine.Object.DestroyImmediate(display);
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(temporary, true);
            if (SceneManager.sceneCount != sceneCount) throw new InvalidOperationException("Temporary capture scene leaked.");
        }
    }

    private static Bounds VisibleBounds(GameObject actor)
    {
        var bounds = new Bounds();
        bool found = false;
        foreach (var renderer in actor.GetComponentsInChildren<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy))
        {
            var skin = renderer as SkinnedMeshRenderer;
            if (skin == null || actor.GetComponent<LODGroup>() == null)
            {
                if (!found) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                found = true;
                continue;
            }

            var mesh = new Mesh();
            try
            {
                skin.BakeMesh(mesh);
                foreach (var vertex in mesh.vertices)
                {
                    var point = skin.transform.TransformPoint(vertex);
                    if (!found) bounds = new Bounds(point, Vector3.zero);
                    else bounds.Encapsulate(point);
                    found = true;
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mesh);
            }
        }

        if (!found || bounds.size.y < 0.5f) throw new InvalidOperationException("No visible character geometry.");
        return bounds;
    }
}
