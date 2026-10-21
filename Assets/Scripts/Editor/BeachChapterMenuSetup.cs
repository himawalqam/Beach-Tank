using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class BeachChapterMenuSetup
{
    [MenuItem("Tools/Beach Game/Install Chapter Selection")]
    public static void InstallMenu()
    {
        Debug.Log(Install());
    }

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");
        var owner = UnityEngine.Object.FindObjectOfType<BeachMainMenu>(true);
        if (owner == null || owner.gameObject.scene.path != "Assets/Scenes/BeachMainMenu.unity")
        {
            throw new InvalidOperationException("Open BeachMainMenu first.");
        }

        var safe = owner.transform.Find("SafeArea");
        if (safe.Find("ChapterPanel") != null) return "Chapter selection already installed; scene preserved.";
        Undo.SetCurrentGroupName("Install chapter selection");
        var settings = new SerializedObject(owner);
        var template = (Button)settings.FindProperty("startButton").objectReferenceValue;
        var font = template.GetComponentInChildren<TextMeshProUGUI>().font;
        var overlay = Rect("ChapterPanel", safe);
        Stretch(overlay, Vector2.zero, Vector2.zero);
        var shade = overlay.gameObject.AddComponent<Image>();
        shade.color = new Color(0.055f, 0.22f, 0.3f, 0.88f);
        var body = Rect("Body", overlay);
        Stretch(body, new Vector2(64, 48), new Vector2(-64, -48));
        var background = body.gameObject.AddComponent<Image>();
        background.color = new Color32(255, 247, 223, 255);
        background.raycastTarget = false;
        var heading = Label("Heading", body, "选择章节", font, 42);
        Place(heading.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -58), new Vector2(500, 70));
        var page = Label("Page", body, "章节 1—3   /   1 · 1", font, 25);
        Place(page.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -124), new Vector2(1000, 45));
        var close = ButtonCopy(template, "Close", body, "返回大厅", new Vector2(1, 1), new Vector2(-130, -58), new Vector2(210, 56), false);
        var slots = new Button[5];
        var labels = new TextMeshProUGUI[5];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = ButtonCopy(
                template,
                "ChapterSlot" + (i + 1),
                body,
                "第 " + (i + 1) + " 章",
                new Vector2(0.5f, 0.5f),
                new Vector2((i - 2) * 250, 70),
                new Vector2(230, 180),
                false
            );
            labels[i] = slots[i].GetComponentInChildren<TextMeshProUGUI>();
            labels[i].fontSize = 27;
            labels[i].rectTransform.offsetMin = new Vector2(12, 12);
            labels[i].rectTransform.offsetMax = new Vector2(-12, -12);
        }

        var detail = Label("Detail", body, "选择章节查看目标", font, 26);
        Place(detail.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(1240, 135));
        var previous = ButtonCopy(
            template,
            "Previous",
            body,
            "上一页",
            new Vector2(0.5f, 0),
            new Vector2(-465, 138),
            new Vector2(240, 64),
            false
        );
        var confirm = ButtonCopy(template, "Confirm", body, "选择此章节", new Vector2(0.5f, 0), new Vector2(0, 138), new Vector2(380, 72), true);
        var next = ButtonCopy(template, "Next", body, "下一页", new Vector2(0.5f, 0), new Vector2(465, 138), new Vector2(240, 64), false);
        var note = Label("Note", body, "选择后返回大厅 · 通关上一章解锁下一章", font, 23);
        Place(note.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 58), new Vector2(1200, 50));
        var menu = Undo.AddComponent<BeachChapterMenu>(overlay.gameObject);
        Set(menu, "pageLabel", page);
        Set(menu, "detailLabel", detail);
        Set(menu, "previousButton", previous);
        Set(menu, "nextButton", next);
        Set(menu, "confirmButton", confirm);
        Set(menu, "closeButton", close);
        SetArray(menu, "cards", slots);
        SetArray(menu, "cardLabels", labels);
        var so = new SerializedObject(menu);
        var entries = so.FindProperty("entries");
        entries.arraySize = 3;
        string[] titles = { "初夏海岸", "潮汐追击", "深海警报" };
        string[] descriptions = {
            "清理岸线敌人 · 三波挑战\n首领：巨蟹守卫 · 留意蓄力，熟悉走位",
            "迎战海陆敌人 · 三波挑战\n首领：潮汐海怪 · 半血召唤护卫，优先清理小怪",
            "迎战海陆敌人 · 三波挑战\n首领：烈焰幼龙 · 留意红圈，移动躲避冲击"
        };
        for (int i = 0; i < 3; i++)
        {
            var entry = entries.GetArrayElementAtIndex(i);
            entry.FindPropertyRelative("id").intValue = i + 1;
            entry.FindPropertyRelative("title").stringValue = titles[i];
            entry.FindPropertyRelative("description").stringValue = descriptions[i];
        }

        so.ApplyModifiedProperties();
        var voyage = safe.Find("Home/VoyageCard");
        var select = ButtonCopy(
            template,
            "ChooseChapters",
            voyage,
            "选择章节",
            new Vector2(0.5f, 0.5f),
            new Vector2(0, -4),
            new Vector2(526, 62),
            false
        );
        Set(owner, "chapterMenu", menu);
        Set(owner, "chapterSelectButton", select);
        var old = settings.FindProperty("chapters");
        for (int i = 0; i < old.arraySize; i++)
        {
            var button = old.GetArrayElementAtIndex(i).objectReferenceValue as Button;
            if (button != null)
            {
                Undo.RecordObject(button.gameObject, "Move chapter choices to page");
                button.gameObject.SetActive(false);
            }
        }

        Undo.RecordObject(template.GetComponentInChildren<TextMeshProUGUI>(), "Label continue action");
        template.GetComponentInChildren<TextMeshProUGUI>().text = "继续挑战";
        foreach (var label in overlay.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            string missing;
            if (font.atlasPopulationMode == AtlasPopulationMode.Dynamic)
            {
                font.TryAddCharacters(label.text, out missing);
            }
        }

        menu.Open(1, 1, null);
        menu.Close();
        EditorSceneManager.MarkSceneDirty(owner.gameObject.scene);
        EditorSceneManager.SaveScene(owner.gameObject.scene);
        AssetDatabase.SaveAssets();
        return "Installed separate five-card paged chapter selection. Three existing playable chapters; no save/terrain/build changes.";
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Create chapter UI");
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, string text, TMP_FontAsset font, float size)
    {
        var rect = Rect(name, parent);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.font = font;
        label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color32(34, 76, 96, 255);
        label.raycastTarget = false;
        return label;
    }

    private static Button ButtonCopy(
        Button template,
        string name,
        Transform parent,
        string text,
        Vector2 anchor,
        Vector2 position,
        Vector2 size,
        bool primary
    )
    {
        var clone = UnityEngine.Object.Instantiate(template, parent);
        clone.name = name;
        clone.gameObject.SetActive(true);
        Undo.RegisterCreatedObjectUndo(clone.gameObject, "Create chapter button");
        Place((RectTransform)clone.transform, anchor, position, size);
        clone.onClick = new Button.ButtonClickedEvent();
        clone.interactable = true;
        clone.image.color = primary ? new Color32(226, 116, 98, 255) : new Color32(42, 145, 180, 255);
        var label = clone.GetComponentInChildren<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = 27;
        return clone;
    }

    private static void Set(UnityEngine.Object target, string name, UnityEngine.Object value)
    {
        Undo.RecordObject(target, "Wire chapter page");
        var so = new SerializedObject(target);
        so.FindProperty(name).objectReferenceValue = value;
        so.ApplyModifiedProperties();
    }

    private static void SetArray(UnityEngine.Object target, string name, UnityEngine.Object[] values)
    {
        var so = new SerializedObject(target);
        var property = so.FindProperty(name);
        property.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        so.ApplyModifiedProperties();
    }
}
