using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>
/// Live scene authoring with standard serialized bindings/Undo, separate from player layout saves.
/// </summary>
public sealed class BeachButtonLayoutWindow : EditorWindow
{
    private ScrollView buttons;
    private VisualElement inspector;
    private Label selectionLabel;

    [MenuItem("Tools/Beach Game/Button Layout Editor")]
    public static void Open() => GetWindow<BeachButtonLayoutWindow>("按钮排版");

    private void OnEnable()
    {
        Selection.selectionChanged += ShowSelection;
        EditorApplication.hierarchyChanged += RefreshButtons;
    }

    private void OnDisable()
    {
        Selection.selectionChanged -= ShowSelection;
        EditorApplication.hierarchyChanged -= RefreshButtons;
    }

    public void CreateGUI()
    {
        var root = rootVisualElement;
        root.Clear();
        var style = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/UI/Beach/BeachButtonEditor.uss");
        if (style != null)
        {
            root.styleSheets.Add(style);
        }

        root.AddToClassList("beach-editor");
        root.Add(new Label("主界面 / HUD 按钮排版") { name = "heading" });
        root.Add(new Label("选择场景按钮，调整坐标和尺寸。支持 Ctrl+Z。手游个人布局请在大厅点“操作布局”。"));
        var refresh = new UnityEngine.UIElements.Button(RefreshButtons) {
            text = "刷新当前场景按钮"
        };
        root.Add(refresh);
        buttons = new ScrollView();
        buttons.AddToClassList("button-list");
        root.Add(buttons);
        selectionLabel = new Label("请选择按钮");
        root.Add(selectionLabel);
        inspector = new VisualElement();
        root.Add(inspector);
        var save = new UnityEngine.UIElements.Button(() =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var rect = Selection.activeTransform as RectTransform;
            if (rect != null && rect.gameObject.scene.IsValid())
            {
                EditorSceneManager.SaveScene(rect.gameObject.scene);
            }
        }) {
            text = "保存所选按钮所在 Scene"
        };
        root.Add(save);
        RefreshButtons();
        ShowSelection();
    }

    private void RefreshButtons()
    {
        if (buttons == null) return;
        buttons.Clear();
        Scene scene = SceneManager.GetActiveScene();
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
            {
                if (rect.GetComponent<UnityEngine.UI.Button>() == null && rect.GetComponent<BeachTouchControl>() == null) continue;
                RectTransform target = rect;
                var button = new UnityEngine.UIElements.Button(() =>
                {
                    Selection.activeGameObject = target.gameObject;
                    EditorGUIUtility.PingObject(target);
                }) {
                    text = rect.parent.name + " / " + rect.name
                };
                buttons.Add(button);
            }
        }
    }

    private void ShowSelection()
    {
        if (inspector == null) return;
        inspector.Unbind();
        inspector.Clear();
        var rect = Selection.activeTransform as RectTransform;
        if (rect == null)
        {
            selectionLabel.text = "请选择一个 UI 按钮";
            return;
        }

        selectionLabel.text = rect.name + " · 修改立即预览";
        var serialized = new SerializedObject(rect);
        inspector.Add(new PropertyField(serialized.FindProperty("m_AnchoredPosition"), "位置 X / Y"));
        inspector.Add(new PropertyField(serialized.FindProperty("m_SizeDelta"), "大小 宽 / 高"));
        inspector.Add(new PropertyField(serialized.FindProperty("m_AnchorMin"), "锚点最小值"));
        inspector.Add(new PropertyField(serialized.FindProperty("m_AnchorMax"), "锚点最大值"));
        inspector.Bind(serialized);
        inspector.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode);
    }
}
