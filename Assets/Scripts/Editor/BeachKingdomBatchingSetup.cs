using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Build-time batching for small, stationary town props. No runtime combining or quality changes.
/// </summary>
public static class BeachKingdomBatchingSetup
{
    public const string ScenePath = "Assets/Scenes/KingdomBattle.unity";
    public const int MaximumVertices = 256;
    private const string EvidenceFolder = "Docs/Testing/Feedback-20261024/";

    public static MeshRenderer[] Candidates(Scene scene)
    {
        return scene.GetRootGameObjects()
            .Where(root => root.GetComponentInChildren<PlayerController>(true) == null)
            .SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true))
            .Where(Eligible)
            .ToArray();
    }

    private static bool Eligible(MeshRenderer renderer)
    {
        var filter = renderer.GetComponent<MeshFilter>();
        if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || filter == null || filter.sharedMesh == null || filter.sharedMesh.vertexCount > MaximumVertices)
        {
            return false;
        }

        if (renderer.GetComponentsInParent<Animator>(true).Length > 0 || renderer.GetComponentsInParent<Animation>(true).Length > 0 || renderer.GetComponentsInParent<Rigidbody>(true).Length > 0)
        {
            return false;
        }

        // Imported environment props have no gameplay behaviour. NavMeshModifier is a static authoring marker.
        // Excluding every other scripted ancestor also excludes the demo's four Rotators and future movers.
        if (renderer.GetComponentsInParent<MonoBehaviour>(true).Any(behaviour => behaviour != null && !(behaviour is NavMeshModifier)))
        {
            return false;
        }

        var materials = renderer.sharedMaterials;
        return materials.Length > 0 && materials.All(material => material != null && material.shader != null && material.shader.name == "Universal Render Pipeline/Lit" && material.renderQueue < 3000);
    }

    private static void RequireAndroidBatching()
    {
        var values = new object[] { BuildTarget.Android, 0, 0 };
        typeof(PlayerSettings).GetMethod("GetBatchingForPlatform", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Invoke(null, values);
        if ((int)values[1] != 1) throw new InvalidOperationException("Android static batching must already be enabled.");
    }

    private static Dictionary<Component, string> Components(Scene scene)
    {
        return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Component>(true)).Where(component => component != null).ToDictionary(component => component, component => EditorJsonUtility.ToJson(component));
    }

    private static string[] ObjectState(Scene scene)
    {
        return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).Select(item => item.GetInstanceID() + ":" + item.name + ":" + item.gameObject.activeSelf + ":" + item.gameObject.layer + ":" + item.gameObject.tag).ToArray();
    }

    [MenuItem("Tools/Beach/Apply Small Town Prop Batching")]
    private static void Menu() => Debug.Log(Run());

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) throw new InvalidOperationException("Idle Edit Mode required.");
        RequireAndroidBatching();
        if (SceneManager.GetSceneByPath(ScenePath).isLoaded) throw new InvalidOperationException("Close the saved KingdomBattle scene first; this operation preserves other open scenes.");
        var original = SceneManager.GetActiveScene();
        bool dirty = original.isDirty;
        bool suspended = BeachTouchHitArea.SuspendEditorRefresh;
        Directory.CreateDirectory(EvidenceFolder);
        Scene scene = default(Scene);
        string report;
        try
        {
            BeachTouchHitArea.SuspendEditorRefresh = true;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var before = Components(scene);
            var objects = ObjectState(scene);
            var candidates = Candidates(scene);
            int changed = 0;
            foreach (var renderer in candidates)
            {
                var flags = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
                if ((flags & StaticEditorFlags.BatchingStatic) != 0) continue;
                GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags | StaticEditorFlags.BatchingStatic);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.gameObject);
                changed++;
            }

            var after = Components(scene);
            if (before.Count != after.Count || before.Any(pair => !after.ContainsKey(pair.Key) || after[pair.Key] != pair.Value) || !objects.SequenceEqual(ObjectState(scene)))
            {
                throw new InvalidOperationException("Unexpected component, transform, collision, navigation, material or object changes; scene was not saved.");
            }

            if (SceneManager.GetActiveScene() != original || original.isDirty != dirty) throw new InvalidOperationException("Active scene changed; target was not saved.");
            if (changed > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Cannot save KingdomBattle.");
            }

            report = candidates.Length + " eligible props, " + changed + " new BatchingStatic flags; " + before.Count + " component serializations and " + objects.Length + " object states unchanged. Android static batching already enabled. Only KingdomBattle saved; source meshes, materials, transforms, colliders, navigation, routes and gameplay components unchanged.";
            File.WriteAllText(EvidenceFolder + "performance-setup.txt", report);
        }
        finally
        {
            if (scene.IsValid()) EditorSceneManager.CloseScene(scene, true);
            BeachTouchHitArea.SuspendEditorRefresh = suspended;
        }

        return report;
    }

    public static string Validate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        RequireAndroidBatching();
        var original = SceneManager.GetActiveScene();
        bool dirty = original.isDirty;
        bool suspended = BeachTouchHitArea.SuspendEditorRefresh;
        var open = typeof(EditorSceneManager).GetMethods(BindingFlags.Static | BindingFlags.NonPublic).Single(method => method.Name == "OpenPreviewScene" && method.GetParameters().Length == 1);
        Scene scene = default(Scene);
        string report;
        try
        {
            BeachTouchHitArea.SuspendEditorRefresh = true;
            scene = (Scene)open.Invoke(null, new object[] { Path.GetFullPath(ScenePath) });
            var candidates = Candidates(scene);
            var marked = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true)).Where(renderer => (GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) & StaticEditorFlags.BatchingStatic) != 0).ToArray();
            if (candidates.Length == 0 || candidates.Length != marked.Length || candidates.Any(renderer => !marked.Contains(renderer)))
            {
                throw new InvalidOperationException("Saved static flags do not match the safe, limited candidate set.");
            }

            report = candidates.Length + " saved props match the stationary <=256-vertex Lit-only batching rule. Dynamic actors, animated ancestors, water/grass and larger geometry excluded; Android build batching enabled.";
        }
        finally
        {
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
            BeachTouchHitArea.SuspendEditorRefresh = suspended;
        }

        if (SceneManager.GetActiveScene() != original || original.isDirty != dirty) throw new InvalidOperationException("Active scene or dirty state changed.");
        return report;
    }
}
