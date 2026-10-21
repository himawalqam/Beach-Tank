using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Updates authored phone UI in place, preserving scene object IDs and saved control IDs.
/// </summary>
public static class BeachPhoneUISetup
{
    [MenuItem("Tools/Beach Game/Repair Phone UI and Joystick")]
    public static void Menu() => Debug.Log(Install());

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var hub = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        if (!hub.isLoaded || !battle.isLoaded || hub.isDirty || battle.isDirty)
        {
            throw new InvalidOperationException("Load both saved scenes first");
        }

        System.IO.Directory.CreateDirectory(".utmp/phone-ui/backups");
        foreach (var scene in new[] { hub, battle })
        {
            string backup = ".utmp/phone-ui/backups/" + scene.name + ".unity";
            if (!System.IO.File.Exists(backup))
            {
                EditorSceneManager.SaveScene(scene, backup, true);
            }

            var owner = scene.GetRootGameObjects().First(r => r.GetComponent<BeachMainMenu>() != null || r.GetComponent<BeachRunUI>() != null);
            var scaler = owner.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            foreach (var selectable in owner.GetComponentsInChildren<UnityEngine.UI.Selectable>(true))
            {
                var graphic = selectable.GetComponent<UnityEngine.UI.Graphic>();
                if (graphic == null)
                {
                    var hit = selectable.gameObject.AddComponent<UnityEngine.UI.Image>();
                    hit.color = Color.clear;
                    hit.raycastTarget = true;
                }

                var touch = selectable.GetComponent<BeachTouchHitArea>() ?? selectable.gameObject.AddComponent<BeachTouchHitArea>();
                touch.Refresh();
            }

            var safe = (RectTransform)owner.transform.Find("SafeArea");
            foreach (Transform panel in safe)
            {
                if (!panel.name.EndsWith("Panel")) continue;
                var card = panel.Find("Card") as RectTransform ?? panel.Find("Body") as RectTransform;
                if (card != null)
                {
                    var size = card.rect.size;
                    card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
                    card.sizeDelta = size;
                }

                var modal = panel.GetComponent<BeachFullScreenModal>() ?? panel.gameObject.AddComponent<BeachFullScreenModal>();
                modal.Configure(safe, card, panel.name == "SupplyPanel" || panel.name == "AdPlaceholderPanel");
            }

            var settings = owner.GetComponentInChildren<BeachLayoutEditor>(true);
            if (settings != null)
            {
                var so = new SerializedObject(settings);
                var previews = so.FindProperty("previews");
                for (int i = 0; i < previews.arraySize; i++)
                {
                    var item = previews.GetArrayElementAtIndex(i).objectReferenceValue as RectTransform;
                    if (item != null && item.name == "Run")
                    {
                        item.gameObject.SetActive(false);
                    }
                }
            }
        }

        var view = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunUI>(true)).Single();
        var hud = view.transform.Find("SafeArea/GameplayHUD");
        hud.Find("Run").gameObject.SetActive(false);
        hud.Find("Run").GetComponent<BeachTouchControl>().enabled = false;
        hud.Find("Run").GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
        hud.Find("ObjectiveGuide").gameObject.SetActive(false);
        hud.Find("ObjectiveGuide").GetComponent<BeachObjectiveGuide>().enabled = false;
        var guide = hud.Find("ObjectiveGuide/Pointer");
        if (guide != null)
        {
            guide.gameObject.SetActive(false);
        }

        var look = (RectTransform)hud.Find("LookArea");
        look.anchorMin = Vector2.zero;
        look.anchorMax = Vector2.one;
        look.offsetMin = look.offsetMax = Vector2.zero;
        Box(hud.Find("WaveBackdrop"), new Vector2(0.5f, 1), new Vector2(0, -42), new Vector2(720, 64));
        hud.Find("WaveBackdrop").GetComponent<UnityEngine.UI.Image>().color = new Color(1, 1, 1, 0.78f);
        Box(hud.Find("Wave"), new Vector2(0.5f, 1), new Vector2(0, -25), new Vector2(696, 28));
        Box(hud.Find("Encounter"), new Vector2(0.5f, 1), new Vector2(0, -54), new Vector2(696, 30));
        foreach (string name in new[] { "Wave", "Encounter" })
        {
            var label = hud.Find(name).GetComponent<TextMeshProUGUI>();
            label.fontSizeMin = 17;
            label.fontSizeMax = name == "Wave" ? 18 : 20;
            label.fontSize = label.fontSizeMax;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.enableWordWrapping = false;
        }

        Box(hud.Find("Pause"), Vector2.one, new Vector2(-58, -114), new Vector2(80, 68));
        Box(hud.Find("CollectSupply"), new Vector2(0.5f, 0), new Vector2(0, 155), new Vector2(250, 64));
        var legacy = battle.GetRootGameObjects().FirstOrDefault(r => r.name == "Canvas");
        if (legacy != null)
        {
            legacy.GetComponent<Canvas>().enabled = false;
            legacy.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = false;
        }

        var defaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(BeachHubSetup.DefaultsPath);
        defaults.sizes = defaults.poses.Length == 10 ? new[] { 230f, 172f, 122f, 120f, 116f, 116f, 76f, 130f, 140f, 144f } : new[] { 210f, 152f, 102f, 100f, 96f, 96f, 76f, 110f, 120f };
        defaults.titles[0] = "移动摇杆 · 推满奔跑";
        EditorUtility.SetDirty(defaults);
        Canvas.ForceUpdateCanvases();
        // Author the same reference sizes used at runtime, without reading or rewriting player saves.
        var layout = hud.GetComponent<BeachControlLayout>();
        var profileField = typeof(BeachControlLayout).GetField("profile", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var previousProfile = profileField.GetValue(layout);
        try
        {
            profileField.SetValue(layout, new BeachProfile());
            layout.Apply();
        }
        finally
        {
            profileField.SetValue(layout, previousProfile);
        }

        var menu = hub.GetRootGameObjects().Single(r => r.GetComponent<BeachMainMenu>() != null);
        var controlEditor = menu.GetComponentInChildren<BeachLayoutEditor>(true);
        var editorSettings = new SerializedObject(controlEditor);
        var previewArea = (RectTransform)editorSettings.FindProperty("previewArea").objectReferenceValue;
        var previewItems = editorSettings.FindProperty("previews");
        for (int i = 0; i < previewItems.arraySize; i++)
        {
            BeachControlGeometry.Apply(
                (RectTransform)previewItems.GetArrayElementAtIndex(i).objectReferenceValue,
                previewArea,
                defaults.poses[i].Copy(),
                defaults.sizes[i]
            );
        }

        foreach (var modal in menu.GetComponentsInChildren<BeachFullScreenModal>(true).Concat(view.GetComponentsInChildren<BeachFullScreenModal>(true)))
        {
            modal.Refresh();
        }

        foreach (var scene in new[] { hub, battle })
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        AssetDatabase.SaveAssets();
        return "Phone scaling, full-screen modal shades, larger touch controls and stick sprint configured; no Play Mode";
    }

    private static void Box(Transform target, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)target;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
