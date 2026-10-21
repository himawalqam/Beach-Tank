using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class InstallationHoldSetup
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
        var fields = new SerializedObject(view);
        var button = (UnityEngine.UI.Button)fields.FindProperty("collectSupplyButton").objectReferenceValue;
        var hud = (GameObject)fields.FindProperty("gameplayHud").objectReferenceValue;
        var font = button.GetComponentInChildren<TextMeshProUGUI>(true).font;
        var existing = hud.transform.Find("InstallationProgress");
        var panel = existing != null ? (RectTransform)existing : Rect("InstallationProgress", hud.transform, new Vector2(180, 142), Vector2.zero);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
        panel.anchoredPosition = new Vector2(0, 475);
        var group = panel.GetComponent<CanvasGroup>();
        if (group == null)
        {
            group = panel.gameObject.AddComponent<CanvasGroup>();
        }

        group.blocksRaycasts = group.interactable = false;
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Beach/Mobile/CooldownRing.png");
        var track = Ring(panel, "Track", sprite);
        track.color = new Color(0.03f, 0.12f, 0.19f, 0.85f);
        var fill = Ring(panel, "Fill", sprite);
        fill.color = new Color32(96, 228, 237, 255);
        fill.type = UnityEngine.UI.Image.Type.Filled;
        fill.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
        fill.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
        fill.fillClockwise = true;
        fill.fillAmount = 0f;
        var percent = Label(panel, "Percent", font, "0%", 26, new Vector2(90, 48), new Vector2(0, 15));
        var caption = Label(panel, "Caption", font, "安装中", 23, new Vector2(174, 38), new Vector2(0, -51));
        if (button.GetComponent<BeachInteractionHold>() == null)
        {
            button.gameObject.AddComponent<BeachInteractionHold>();
        }

        fields.FindProperty("installationProgress").objectReferenceValue = panel.gameObject;
        fields.FindProperty("installationFill").objectReferenceValue = fill;
        fields.FindProperty("installationCaption").objectReferenceValue = caption;
        fields.FindProperty("installationPercent").objectReferenceValue = percent;
        fields.ApplyModifiedPropertiesWithoutUndo();
        panel.gameObject.SetActive(false);
        EditorUtility.SetDirty(view);
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Battle scene save failed");
        return "Saved native installation ring and hold input on existing CollectSupply button. Authored control positions preserved.";
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 offset)
    {
        var node = new GameObject(name, typeof(RectTransform));
        node.transform.SetParent(parent, false);
        var rect = (RectTransform)node.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = offset;
        return rect;
    }

    private static UnityEngine.UI.Image Ring(Transform panel, string name, Sprite sprite)
    {
        var child = panel.Find(name);
        var rect = child != null ? (RectTransform)child : Rect(name, panel, new Vector2(94, 94), new Vector2(0, 15));
        var image = rect.GetComponent<UnityEngine.UI.Image>();
        if (image == null)
        {
            image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
        }

        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI Label(
        Transform panel,
        string name,
        TMP_FontAsset font,
        string text,
        float size,
        Vector2 dimensions,
        Vector2 offset
    )
    {
        var child = panel.Find(name);
        var rect = child != null ? (RectTransform)child : Rect(name, panel, dimensions, offset);
        var label = rect.GetComponent<TextMeshProUGUI>();
        if (label == null)
        {
            label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        }

        label.font = font;
        label.fontSize = size;
        label.text = text;
        label.color = new Color32(255, 250, 235, 255);
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.raycastTarget = false;
        var shadow = rect.GetComponent<UnityEngine.UI.Shadow>();
        if (shadow == null)
        {
            shadow = rect.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        }

        shadow.effectColor = new Color(0, 0.05f, 0.1f, 0.9f);
        shadow.effectDistance = new Vector2(1, -2);
        return label;
    }
}
