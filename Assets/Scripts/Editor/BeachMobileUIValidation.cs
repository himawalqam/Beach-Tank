using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Edit Mode assertions and static renders; never starts the game or writes player saves.
/// </summary>
public static class BeachMobileUIValidation
{
    private static T Single<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();

    public static string Run()
    {
        return BeachValidationStorageScope.Run(RunIsolated);
    }

    private static string RunIsolated()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("No Play Mode.");
        int count = 0;
        Action<bool, string> check = (pass, name) =>
        {
            if (!pass) throw new InvalidOperationException("Mobile check: " + name);
            count++;
        };
        var hub = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        var menu = Single<BeachMainMenu>(hub);
        var chapters = menu.GetComponentInChildren<BeachChapterMenu>(true);
        var so = new SerializedObject(chapters);
        var cards = so.FindProperty("cards");
        var scroll = (BeachChapterScroll)so.FindProperty("scroll").objectReferenceValue;
        check(cards.arraySize == 25 && chapters.ChapterCount == 25, "All chapters are authored in one strip");
        check(
            scroll != null && scroll.horizontal && !scroll.vertical && scroll.viewport.GetComponent<RectMask2D>() != null,
            "Horizontal swipe viewport and clipping"
        );
        check(scroll.content.parent == scroll.viewport && scroll.content.childCount == 25, "Single scroll content without duplicate cards");
        chapters.Rebind();
        chapters.Open(3, 1, null);
        Canvas.ForceUpdateCanvases();
        chapters.Layout();
        // The existing Editor preview unlocks all chapters; exercise the phone's three-chapter limit explicitly.
        typeof(BeachChapterMenu).GetField(
            "unlockedId",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
        ).SetValue(chapters, 3);
        check(scroll.content.rect.width > scroll.viewport.rect.width * 7f, "Strip actually extends beyond viewport");
        var locked = (Button)cards.GetArrayElementAtIndex(24).objectReferenceValue;
        locked.onClick.Invoke();
        check(chapters.SelectedId == 1, "Locked chapter refuses click without blocking drag");
        var third = (Button)cards.GetArrayElementAtIndex(2).objectReferenceValue;
        third.onClick.Invoke();
        check(chapters.SelectedId == 3, "Unlocked card selects the right chapter");
        chapters.Next();
        check(chapters.Page == 1 && scroll.content.anchoredPosition.x < -1f, "Arrow slides the same content");
        chapters.Previous();
        check(chapters.Page == 0 && Mathf.Abs(scroll.content.anchoredPosition.x) < 0.1f, "Previous arrow returns to origin");
        chapters.BeginSwipe();
        scroll.content.anchoredPosition += Vector2.left * 180f;
        chapters.EndSwipe(-25f);
        check(chapters.Page == 1, "Partial drag snaps forward");
        chapters.Open(25, 25, null);
        check(chapters.Page == 8, "Final chapter scrolls to final page");
        check(
            Mathf.Abs(scroll.content.anchoredPosition.x + scroll.content.rect.width - scroll.viewport.rect.width) < 1f,
            "Last card is reachable without blank overscroll"
        );
        int confirmed = 0;
        chapters.Open(25, 25, id => confirmed = id);
        chapters.Confirm();
        check(confirmed == 25, "Confirm reports selected chapter once");
        chapters.Close();
        var defaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(BeachHubSetup.DefaultsPath);
        check(defaults.poses.Length == 10 && defaults.sizes.Length == 10 && defaults.titles.Length == 10, "Ten stable control slots");
        var view = Single<BeachRunUI>(battle);
        var hud = view.transform.Find("SafeArea/GameplayHUD");
        var layout = hud.GetComponent<BeachControlLayout>();
        var targets = new SerializedObject(layout).FindProperty("targets");
        check(targets.arraySize == 10, "Battle layout includes skills");
        var editor = menu.GetComponentInChildren<BeachLayoutEditor>(true);
        check(
            new SerializedObject(editor).FindProperty("previews").arraySize == 10 && editor.GetComponentsInChildren<BeachControlDrag>(true).Length == 10,
            "Skills can be dragged in control settings"
        );
        check(editor.GetComponentsInChildren<BeachTouchControl>(true).Length == 0, "Preview cannot fire a weapon");
        foreach (string name in new[] { "Dash", "Nova" })
        {
            var skill = hud.Find(name);
            check(skill != null && skill.parent == hud, name + " lives in mobile action cluster");
            check(
                skill.GetComponent<Image>().sprite.name == "SkillShell" && skill.Find("ActionIcon") != null,
                name + " uses an icon shell"
            );
            check(skill.Find("Cooldown").GetComponent<Image>().fillMethod == Image.FillMethod.Radial360, name + " has radial cooldown");
            check(defaults.poses.First(p => p.id == name).x > 0.7f, name + " is in right thumb area");
        }

        foreach (var owner in new Component[] { menu, view })
        {
            var loader = owner.GetComponent<BeachSceneLoader>();
            var settings = new SerializedObject(loader);
            check(loader != null && settings.FindProperty("panel").objectReferenceValue != null, "Loading screen wired: " + owner.name);
            var crew = (Animator)settings.FindProperty("crewAnimator").objectReferenceValue;
            check(
                crew != null && crew.runtimeAnimatorController != null && crew.updateMode == AnimatorUpdateMode.UnscaledTime,
                "Crab loading animation is wired and runs while paused: " + owner.name
            );
            var safe = owner.transform.Find("SafeArea");
            foreach (Transform screen in safe)
            {
                if (screen.name.EndsWith("Panel") || screen.name == "GameplayHUD" || screen.name == "Home")
                {
                    check(screen.GetComponent<BeachUITransition>() != null, "Transition attached: " + screen.name);
                }
            }

            check(
                owner.GetComponentsInChildren<Button>(true).All(b => b.GetComponent<BeachButtonMotion>() != null),
                "Button press feedback wired: " + owner.name
            );
        }

        check(typeof(DG.Tweening.DOTween).Assembly.GetName().Name == "DOTween", "Real installed DOTween assembly");
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        foreach (char c in "海岸行动航线营地晴加载浏览险境")
        {
            check(font.HasCharacter(c), "Font glyph: " + c);
        }

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Gameplay/FreeArt", "Assets/Prefabs/Enemy" }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab.GetComponent<EnemyAI>() == null) continue;
            Bounds b;
            check(BeachCollisionGeometry.TryLocalBounds(prefab, out b), "Enemy has real bounds: " + prefab.name);
            var c = prefab.GetComponent<CapsuleCollider>();
            check(
                c != null && c.enabled && !c.isTrigger && (c.center - b.center).magnitude < 0.02f,
                "Enemy collider centered: " + prefab.name
            );
            check(c.height >= c.radius * 2f && c.radius > 0.1f, "Enemy collider valid: " + prefab.name);
        }

        foreach (var root in battle.GetRootGameObjects())
        {
            check(
                root.GetComponentsInChildren<Transform>(true).All(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0),
                "No missing scripts: " + root.name
            );
            foreach (var c in root.GetComponentsInChildren<MeshCollider>(true))
            {
                check(!c.enabled || c.sharedMesh != null, "No enabled empty mesh collider: " + c.name);
            }
        }

        check(!EditorApplication.isPlaying, "Editor stayed outside Play Mode");
        return count + " mobile UI / collision checks passed in Edit Mode; runtime and device tests remain with the user.";
    }

    public static string Capture(string scenePath, string path, int width = 1600, int height = 900)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("No Play Mode.");
        var scene = SceneManager.GetSceneByPath(scenePath);
        var camera = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First();
        var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>(true).Where(c => c.isRootCanvas).ToArray();
        var enabled = canvases.Select(c => c.enabled).ToArray();
        var modes = canvases.Select(c => c.renderMode).ToArray();
        var cameras = canvases.Select(c => c.worldCamera).ToArray();
        var distances = canvases.Select(c => c.planeDistance).ToArray();
        var target = new RenderTexture(width, height, 24);
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        float aspect = camera.aspect;
        Texture2D image = null;
        try
        {
            camera.targetTexture = target;
            camera.aspect = width / (float)height;
            foreach (var canvas in canvases)
            {
                canvas.enabled = canvas.gameObject.scene == scene;
                if (!canvas.enabled) continue;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = camera.nearClipPlane + 0.3f;
            }

            Canvas.ForceUpdateCanvases();
            ApplyPreviewControls(scene);
            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
            return path;
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++)
            {
                canvases[i].enabled = enabled[i];
                canvases[i].renderMode = modes[i];
                canvases[i].worldCamera = cameras[i];
                canvases[i].planeDistance = distances[i];
            }

            camera.targetTexture = previousTarget;
            camera.aspect = aspect;
            RenderTexture.active = previousActive;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            if (image != null)
            {
                UnityEngine.Object.DestroyImmediate(image);
            }

            Canvas.ForceUpdateCanvases();
            ApplyPreviewControls(scene);
        }
    }

    private static void ApplyPreviewControls(Scene scene)
    {
        foreach (var hud in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachHUDLayout>(true)))
        {
            typeof(BeachHUDLayout).GetMethod(
                "LateUpdate",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
            ).Invoke(hud, null);
        }

        var layouts = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachControlLayout>(true));
        foreach (var layout in layouts)
        {
            var so = new SerializedObject(layout);
            var safe = (RectTransform)so.FindProperty("safeArea").objectReferenceValue;
            var defaults = (BeachControlDefaults)so.FindProperty("defaults").objectReferenceValue;
            var targets = so.FindProperty("targets");
            for (int i = 0; i < targets.arraySize; i++)
            {
                BeachControlGeometry.Apply(
                    (RectTransform)targets.GetArrayElementAtIndex(i).objectReferenceValue,
                    safe,
                    defaults.poses[i].Copy(),
                    defaults.sizes[i]
                );
            }
        }

        foreach (var modal in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachFullScreenModal>(true)))
        {
            modal.Refresh();
        }

        foreach (var chapter in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachChapterMenu>(true)))
        {
            chapter.Layout();
        }

        foreach (var roster in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRosterStrip>(true)))
        {
            roster.Layout();
        }
    }
}
