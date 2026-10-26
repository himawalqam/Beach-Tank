using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BreezeInspect
{
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var scene = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        if (!scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        }

        var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunUI>(true)).Single();
        var so = new SerializedObject(view);
        var hud = (GameObject)so.FindProperty("gameplayHud").objectReferenceValue;
        var lines = new List<string>();
        Action<Transform, int> walk = null;
        walk = (node, depth) =>
        {
            var r = node as RectTransform;
            lines.Add(new string(' ', depth * 2) + node.name + (r != null ? " size=" + r.sizeDelta + " pos=" + r.anchoredPosition + " anchors=" + r.anchorMin + "/" + r.anchorMax : "") + " active=" + node.gameObject.activeSelf + " components=" + string.Join(",", node.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name)));
            if (depth < 3)
            {
                foreach (Transform child in node)
                {
                    walk(child, depth + 1);
                }
            }
        };
        foreach (Transform child in hud.transform)
        {
            walk(child, 0);
        }

        lines.Add("\nMODALS");
        foreach (Transform child in view.transform.Find("SafeArea"))
        {
            if (child.name.EndsWith("Panel"))
            {
                walk(child, 0);
            }
        }

        var defaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(BeachEditorAssets.DefaultsPath);
        lines.Add("DEFAULTS\n" + EditorJsonUtility.ToJson(defaults, true));
        var profile = BeachProfileStore.Load();
        lines.Add("CUSTOM CONTROLS " + string.Join(",", profile.controls.Select(p => p.id)));
        Directory.CreateDirectory("Docs/Testing/BreezeHUD-20261016");
        File.WriteAllText("Docs/Testing/BreezeHUD-20261016/Before.txt", string.Join("\n", lines));
        return "Inspected " + lines.Count + " UI objects/records. Scene dirty=" + scene.isDirty + "; default IDs=" + string.Join(",", defaults.poses.Select(p => p.id)) + "; custom overrides=" + profile.controls.Count;
    }
}
