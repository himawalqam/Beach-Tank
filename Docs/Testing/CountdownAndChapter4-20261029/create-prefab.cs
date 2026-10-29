if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode only.");
const string folder = "Assets/Resources/BeachCountdown";
const string path = folder + "/WaitCountdown.prefab";
if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) throw new System.InvalidOperationException("Preserve the existing countdown prefab.");
if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Resources", "BeachCountdown");
var circle = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Beach/Breeze/Circle.png");
var ring = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Beach/Mobile/CooldownRing.png");
var surface = Resources.Load<Sprite>("BeachCoastalKit/Surface");
var font = Resources.Load<TMPro.TMP_FontAsset>("BeachDossier/NotoSansSC-Regular SDF");
if (circle == null || ring == null || surface == null || font == null) throw new System.InvalidOperationException("An existing UI asset is missing.");
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
try
{
    var root = new GameObject("WaitCountdown", typeof(RectTransform), typeof(CanvasGroup), typeof(BeachWaitCountdown));
    var rect = (RectTransform)root.transform;
    rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
    rect.pivot = new Vector2(0.5f, 1f);
    rect.sizeDelta = new Vector2(232f, 212f);
    var group = root.GetComponent<CanvasGroup>();
    group.blocksRaycasts = false;
    group.interactable = false;
    System.Action<RectTransform, Vector2, Vector2> box = (target, position, size) =>
    {
        target.anchorMin = target.anchorMax = new Vector2(0.5f, 1f);
        target.pivot = new Vector2(0.5f, 0.5f);
        target.sizeDelta = size;
        target.anchoredPosition = position;
    };
    System.Func<string, Sprite, Vector2, Vector2, UnityEngine.UI.Image> image = (name, sprite, position, size) =>
    {
        var item = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
        item.transform.SetParent(root.transform, false);
        box((RectTransform)item.transform, position, size);
        var graphic = item.GetComponent<UnityEngine.UI.Image>();
        graphic.sprite = sprite;
        graphic.raycastTarget = false;
        graphic.preserveAspect = true;
        return graphic;
    };
    System.Func<Transform, string, float, TMPro.TextMeshProUGUI> label = (parent, name, size) =>
    {
        var item = new GameObject(name, typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
        item.transform.SetParent(parent, false);
        var text = item.GetComponent<TMPro.TextMeshProUGUI>();
        text.font = font;
        text.fontSize = size;
        text.fontSizeMax = size;
        text.fontSizeMin = size - 2f;
        text.enableAutoSizing = true;
        text.raycastTarget = false;
        text.alignment = TMPro.TextAlignmentOptions.Center;
        text.color = BeachBreezeSkin.Text;
        return text;
    };
    image("Dial", circle, new Vector2(0f, -76f), new Vector2(132f, 132f));
    var track = image("Track", ring, new Vector2(0f, -76f), new Vector2(148f, 148f));
    track.color = new Color(0.35f, 0.5f, 0.5f, 0.55f);
    var fill = image("Fill", ring, new Vector2(0f, -76f), new Vector2(148f, 148f));
    fill.type = UnityEngine.UI.Image.Type.Filled;
    fill.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
    fill.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;
    fill.fillClockwise = true;
    fill.fillAmount = 1f;
    var seconds = label(root.transform, "Seconds", 44f);
    seconds.enableWordWrapping = false;
    seconds.text = "0";
    box(seconds.rectTransform, new Vector2(0f, -65f), new Vector2(108f, 56f));
    var unit = label(root.transform, "Unit", 18f);
    unit.text = "秒";
    box(unit.rectTransform, new Vector2(0f, -106f), new Vector2(80f, 24f));
    var captionSurface = image("ActionSurface", surface, new Vector2(0f, -182f), new Vector2(232f, 52f));
    captionSurface.type = UnityEngine.UI.Image.Type.Sliced;
    captionSurface.preserveAspect = false;
    captionSurface.color = BeachShopPresentation.Paper;
    var caption = label(captionSurface.transform, "Action", 23f);
    caption.color = BeachBreezeSkin.Ink;
    BeachUILayout.Region(caption.rectTransform, new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.98f));
    var blockedSurface = image("BlockedSurface", surface, new Vector2(0f, -240f), new Vector2(232f, 52f));
    blockedSurface.type = UnityEngine.UI.Image.Type.Sliced;
    blockedSurface.preserveAspect = false;
    blockedSurface.color = BeachShopPresentation.Paper;
    var blocked = label(blockedSurface.transform, "Blocked", 19f);
    blocked.color = BeachBreezeSkin.Ink;
    BeachUILayout.Region(blocked.rectTransform, new Vector2(0.03f, 0.02f), new Vector2(0.97f, 0.98f));
    var serialized = new SerializedObject(root.GetComponent<BeachWaitCountdown>());
    serialized.FindProperty("fill").objectReferenceValue = fill;
    serialized.FindProperty("caption").objectReferenceValue = caption;
    serialized.FindProperty("seconds").objectReferenceValue = seconds;
    serialized.FindProperty("unit").objectReferenceValue = unit;
    serialized.FindProperty("blocked").objectReferenceValue = blocked;
    serialized.ApplyModifiedPropertiesWithoutUndo();
    blockedSurface.gameObject.SetActive(false);
    root.SetActive(false);
    var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
    if (prefab == null) throw new System.InvalidOperationException("Could not save the countdown prefab.");
    return path;
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
}
