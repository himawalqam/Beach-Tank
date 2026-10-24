using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class MissionFeedbackCapture
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only.");
        var original = SceneManager.GetActiveScene();
        bool originalDirty = original.isDirty;
        int screenWidth = Screen.width;
        int screenHeight = Screen.height;
        var open = typeof(EditorSceneManager).GetMethods(BindingFlags.Static | BindingFlags.NonPublic).Single(m => m.Name == "OpenPreviewScene" && m.GetParameters().Length == 1);
        var scene = (Scene)open.Invoke(null, new object[] { Path.GetFullPath("Assets/Scenes/SampleScene.unity") });
        TMP_FontAsset font = null;
        RenderTexture texture = null;
        var beforeTexture = RenderTexture.active;
        try
        {
            var roots = scene.GetRootGameObjects();
            var view = roots.SelectMany(r => r.GetComponentsInChildren<BeachRunUI>(true)).Single();
            var root = view.gameObject;
            var source = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Beach/BeachSans.asset");
            font = TMP_FontAsset.CreateFontAsset(source.sourceFontFile, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            foreach (var label in root.GetComponentsInChildren<TextMeshProUGUI>(true)) label.font = font;
            var cameras = roots.SelectMany(r => r.GetComponentsInChildren<Camera>(true)).ToArray();
            var cameraObject = new GameObject("Isolated mission capture camera");
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.AddComponent<Camera>();
            camera.CopyFrom(cameras.First());
            camera.transform.SetPositionAndRotation(cameras.First().transform.position, cameras.First().transform.rotation);
            camera.enabled = false;
            camera.scene = scene;
            foreach (var other in cameras) other.enabled = false;
            var canvas = root.GetComponent<Canvas>();
            canvas.enabled = true;
            var safe = root.transform.Find("SafeArea") as RectTransform;
            var hud = safe.Find("GameplayHUD");
            var owner = new GameObject("Isolated mission state");
            owner.SetActive(false);
            SceneManager.MoveGameObjectToScene(owner, scene);
            var mission = owner.AddComponent<BeachChapterMission>();
            var controller = owner.AddComponent<BeachRunController>();
            Set(controller, "chapterMission", mission);
            Set(mission, "chapter", BeachChapterCatalog.Get(2));
            Set(mission, "stage", BeachStageCatalog.Get(2, 1));
            Set(mission, "missionType", BeachMissionType.Secure);
            Set(mission, "taskIndex", 1);
            var avatar = new GameObject("UI guide preview avatar");
            SceneManager.MoveGameObjectToScene(avatar, scene);
            avatar.transform.position = camera.transform.position;
            var run = new BeachRunModel();
            run.Begin(2);
            var progress = new BeachProgress(1800, crystals: 2);
            Set(controller, "progress", progress);
            view.Show(run, progress, new BeachBuild[3]);
            Set(view, "controller", controller);
            Invoke(view, "ConfigureMissionText");
            view.UpdateInteraction(null, null, null, "按住安装电池", "靠近供电站 · 按住推进，松开进度回退");
            var guide = (BeachObjectiveGuide)Get(view, "objectiveGuide");
            Set(guide, "view", camera);
            root.GetComponent<BeachBreezeSkin>()?.ApplyRuntimeButtons();
            foreach (Vector2Int size in new[] { new Vector2Int(1600, 900), new Vector2Int(960, 540) })
            {
                texture = new RenderTexture(size.x, size.y, 24);
                camera.targetTexture = texture;
                camera.aspect = (float)size.x / size.y;
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = camera.nearClipPlane + 0.3f;
                Invoke(root.GetComponent<CanvasScaler>(), "Handle");
                Canvas.ForceUpdateCanvases();
                safe.anchorMin = Vector2.zero;
                safe.anchorMax = Vector2.one;
                safe.offsetMin = safe.offsetMax = Vector2.zero;
                root.GetComponent<BeachHUDLayout>().Refresh();
                Vector3 point = camera.ViewportToWorldPoint(new Vector3(0.72f, 0.55f, 18f));
                view.UpdateEncounter(run, "安装电池 0/2", point, true, 4, 2, false, null, avatar.transform);
                root.GetComponent<BeachHUDLayout>().Refresh();
                Canvas.ForceUpdateCanvases();
                Invoke(guide, "LateUpdate");
                camera.Render();
                var bitmap = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                try
                {
                    RenderTexture.active = texture;
                    bitmap.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                    bitmap.Apply();
                    File.WriteAllBytes("Docs/Testing/Feedback-20261024/mission-HUD-" + size.x + "x" + size.y + ".png", bitmap.EncodeToPNG());
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(bitmap);
                    RenderTexture.active = beforeTexture;
                    camera.targetTexture = null;
                    texture.Release();
                    UnityEngine.Object.DestroyImmediate(texture);
                    texture = null;
                }
            }

            var pointer = (RectTransform)Get(guide, "pointer");
            run.Pause();
            view.Show(run, progress, new BeachBuild[3]);
            if (pointer.gameObject.activeInHierarchy) throw new InvalidOperationException("Mission marker leaked through pause UI.");
            run.Menu();
            view.Show(run, progress, new BeachBuild[3]);
            if (pointer.gameObject.activeInHierarchy) throw new InvalidOperationException("Mission marker leaked through menu UI.");
        }
        finally
        {
            RenderTexture.active = beforeTexture;
            EditorSceneManager.ClosePreviewScene(scene);
            if (texture != null)
            {
                texture.Release();
                UnityEngine.Object.DestroyImmediate(texture);
            }
            if (font != null)
            {
                foreach (var atlas in font.atlasTextures) UnityEngine.Object.DestroyImmediate(atlas);
                UnityEngine.Object.DestroyImmediate(font.material);
                UnityEngine.Object.DestroyImmediate(font);
            }
        }
        if (SceneManager.GetActiveScene() != original || original.isDirty != originalDirty) throw new InvalidOperationException("Active scene state changed.");
        if (Screen.width != screenWidth || Screen.height != screenHeight) throw new InvalidOperationException("Editor Game view size changed.");
        string report = "PASS Rendered the actual SampleScene HUD in an isolated preview at 1600x900 and 960x540\nPASS Marker hidden in actual pause and menu UI\nPASS Active scene and dirty flag unchanged\nPASS Editor Game view size unchanged\nNo Play Mode, source scene save, or real storage writes.\n";
        File.WriteAllText("Docs/Testing/Feedback-20261024/mission-capture-results.txt", report);
        return report;
    }

    private static object Get(object owner, string name) => owner.GetType().GetField(name, Flags).GetValue(owner);
    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Flags).SetValue(owner, value);
    private static void Invoke(object owner, string name) => owner.GetType().GetMethod(name, Flags).Invoke(owner, null);
}
