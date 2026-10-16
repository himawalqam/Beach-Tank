using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Extend the two authored settings panels through native Editor serialization.</summary>
public static class BeachFrameRateSetup
{
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var original = SceneManager.GetActiveScene(); var opened = new System.Collections.Generic.List<Scene>();
        try
        {
            foreach (string path in new[]{"Assets/Scenes/BeachMainMenu.unity","Assets/Scenes/SampleScene.unity"})
            {
                var scene = SceneManager.GetSceneByPath(path);
                if (!scene.isLoaded) { scene = EditorSceneManager.OpenScene(path,OpenSceneMode.Additive); opened.Add(scene); }
                var editor = scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<BeachLayoutEditor>(true)).Single();
                Configure(editor); EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Cannot save "+path);
            }
            return "Both settings panels saved with three wired frame targets; no PlayerPrefs writes.";
        }
        finally { SceneManager.SetActiveScene(original); foreach (var scene in opened) EditorSceneManager.CloseScene(scene,true); }
    }
    private static void Configure(BeachLayoutEditor editor)
    {
        var panel = editor.transform; var prefs = panel.Find("Sensitivity");
        if (prefs == null) throw new InvalidOperationException("Missing authored preferences panel");
        Region(prefs,.11f,.27f,.89f,.88f);
        Region(prefs.Find("Summary"),.04f,.89f,.96f,.985f);
        string[] fields = {"mouseSlider","touchSlider","aimSlider","musicSlider","effectsSlider"};
        for (int i=0;i<fields.Length;i++)
        {
            bool right = i>=3; float x = right ? .52f : .035f, y = .745f-(right ? i-3 : i)*.17f;
            Region(prefs.Find(fields[i]+"Title"),x,y,x+.20f,y+.115f);
            Region(prefs.Find(fields[i]),x+.22f,y,x+.44f,y+.115f);
            var title = prefs.Find(fields[i]+"Title").GetComponent<TextMeshProUGUI>(); Fit(title,25,19);
            var slider = prefs.Find(fields[i]).GetComponent<UnityEngine.UI.Slider>();
            if (slider.handleRect != null) slider.handleRect.sizeDelta = new Vector2(66,66);
        }
        Region(prefs.Find("InvertY"),.52f,.405f,.745f,.535f);
        Region(prefs.Find("DualFire"),.75f,.405f,.975f,.535f);
        foreach (var toggle in prefs.GetComponentsInChildren<UnityEngine.UI.Toggle>(true)) Fit(toggle.GetComponentInChildren<TextMeshProUGUI>(true),24,18);
        var template = panel.Find("PreferencesTab").GetComponent<UnityEngine.UI.Button>();
        var tabLabel = template.GetComponentInChildren<TextMeshProUGUI>(true); tabLabel.text = "操作 / 声音 / 画面"; Fit(tabLabel,27,21);
        var titleNode = prefs.Find("FrameRateTitle");
        if (titleNode == null) { titleNode = UnityEngine.Object.Instantiate(prefs.Find("mouseSliderTitle").gameObject,prefs).transform; titleNode.name = "FrameRateTitle"; }
        Region(titleNode,.035f,.205f,.21f,.32f); titleNode.GetComponent<TextMeshProUGUI>().text = "目标帧率";
        var so = new SerializedObject(editor); var buttons = so.FindProperty("frameRateButtons"); buttons.arraySize = 3;
        for (int i=0;i<3;i++)
        {
            string name = "FrameRate"+(60+i*30); var node = prefs.Find(name);
            if (node == null) { node = UnityEngine.Object.Instantiate(template.gameObject,prefs).transform; node.name = name; }
            Region(node,.23f+i*.245f,.18f,.455f+i*.245f,.33f);
            var button = node.GetComponent<UnityEngine.UI.Button>(); button.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            var label = button.GetComponentInChildren<TextMeshProUGUI>(true); label.text = (i==0 ? "✓ " : "")+(60+i*30)+" FPS"; Fit(label,28,20);
            foreach (var graphic in button.GetComponentsInChildren<UnityEngine.UI.Graphic>(true)) graphic.raycastTarget = graphic.gameObject == button.gameObject;
            var touch = node.GetComponent<BeachTouchHitArea>(); if (touch == null) touch = node.gameObject.AddComponent<BeachTouchHitArea>();
            buttons.GetArrayElementAtIndex(i).objectReferenceValue = button;
        }
        var hintNode = prefs.Find("FrameRateHint");
        if (hintNode == null) { hintNode = UnityEngine.Object.Instantiate(prefs.Find("Summary").gameObject,prefs).transform; hintNode.name = "FrameRateHint"; }
        Region(hintNode,.035f,.025f,.965f,.145f);
        var hint = hintNode.GetComponent<TextMeshProUGUI>(); Fit(hint,22,17); hint.alignment = TextAlignmentOptions.Center;
        hint.text = "标准流畅 · 清晰画质 · 保存后生效\n高帧率需屏幕支持，实际帧率随设备负载变化";
        so.FindProperty("frameRateHint").objectReferenceValue = hint; so.ApplyModifiedPropertiesWithoutUndo();
        foreach (var text in prefs.GetComponentsInChildren<TextMeshProUGUI>(true)) text.raycastTarget = false;
        var modal = panel.GetComponent<BeachFullScreenModal>();
        if (modal != null)
        {
            var modalData = new SerializedObject(modal); var regions = modalData.FindProperty("safeRegions");
            for (int i=0;i<regions.arraySize;i++)
            {
                var region = regions.GetArrayElementAtIndex(i);
                if (region.FindPropertyRelative("rect").objectReferenceValue != prefs) continue;
                region.FindPropertyRelative("anchorMin").vector2Value = new Vector2(.11f,.27f);
                region.FindPropertyRelative("anchorMax").vector2Value = new Vector2(.89f,.88f);
            }
            modalData.ApplyModifiedPropertiesWithoutUndo(); modal.Refresh();
        }
    }
    private static void Fit(TextMeshProUGUI text,float maximum,float minimum)
    { text.enableAutoSizing = true; text.fontSize = maximum; text.fontSizeMax = maximum; text.fontSizeMin = minimum; }
    private static void Region(Transform target,float x0,float y0,float x1,float y1)
    {
        if (target == null) throw new InvalidOperationException("Missing preferences control");
        var rect = (RectTransform)target; rect.anchorMin = new Vector2(x0,y0); rect.anchorMax = new Vector2(x1,y1); rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
