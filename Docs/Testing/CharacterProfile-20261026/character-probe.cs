using System;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CharacterPresentationProbe
{
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        var report = new StringBuilder();
        report.AppendLine("Project=" + Application.dataPath);
        report.AppendLine("Compiling=" + EditorApplication.isCompiling);
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            var scene = SceneManager.GetSceneAt(i);
            report.AppendLine("Scene=" + scene.path + " dirty=" + scene.isDirty);
        }

        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
        foreach (var entry in catalog.characters.Where(e => !e.Retired))
        {
            var animator = entry.playerPrefab.GetComponentInChildren<Animator>();
            report.AppendLine(entry.id + " portrait=" + AssetDatabase.GetAssetPath(entry.portrait) + " prefab=" + AssetDatabase.GetAssetPath(entry.playerPrefab));
            report.AppendLine("  humanoid=" + animator.isHuman + " clips=" + string.Join(", ", animator.runtimeAnimatorController.animationClips.Select(c => c.name).Distinct()));
        }

        foreach (var source in BeachEditorAssets.CharacterSources.Where(s => catalog.characters.Any(e => !e.Retired && e.id == s.id)))
        {
            report.AppendLine("Source=" + source.id + " path=" + source.path);
        }

        var profile = Resources.FindObjectsOfTypeAll<BeachCharacterProfileUI>().FirstOrDefault(p => p.gameObject.scene.IsValid());
        if (profile != null)
        {
            var data = new SerializedObject(profile);
            var title = (TMPro.TextMeshProUGUI)data.FindProperty("title").objectReferenceValue;
            report.AppendLine("Profile body=" + title.transform.parent.name + " size=" + ((RectTransform)title.transform.parent).rect.size);
            report.AppendLine("Body children=" + string.Join(", ", title.transform.parent.Cast<Transform>().Select(t => t.name)));
        }

        return report.ToString();
    }
}
