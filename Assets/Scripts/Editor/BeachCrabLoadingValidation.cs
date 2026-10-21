using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Actual clip sampling, visible motion per crab and authored screen capture; never plays the game.
/// </summary>
public static class BeachCrabLoadingValidation
{
    private static List<string> checks;

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
        checks.Add("PASS " + message);
    }

    private static T Field<T>(Object target, string field) where T : Object => (T)new SerializedObject(target).FindProperty(field).objectReferenceValue;

    private static Texture2D Read(string path)
    {
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        texture.LoadImage(File.ReadAllBytes(path));
        return texture;
    }

    private static float Difference(Color32[] a, Color32[] b, int width, int height, Rect area)
    {
        long sum = 0;
        int count = 0;
        for (int y = (int)(area.yMin * height); y < (int)(area.yMax * height); y++)
        {
            for (int x = (int)(area.xMin * width); x < (int)(area.xMax * width); x++)
            {
                int n = y * width + x;
                sum += Math.Abs(a[n].r - b[n].r) + Math.Abs(a[n].g - b[n].g) + Math.Abs(a[n].b - b[n].b) + Math.Abs(a[n].a - b[n].a);
                count += 4;
            }
        }

        return sum / (255f * count);
    }

    public static string Frames()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        checks = new List<string>();
        Directory.CreateDirectory(BeachCrabLoadingSetup.Evidence);
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(BeachCrabLoadingSetup.ClipPath);
        Check(
            clip != null && Mathf.Abs(clip.length - 2) < 0.001f && clip.frameRate == 12 && clip.isLooping,
            "Clip is a two-second / 12 fps loop"
        );
        var curve = AnimationUtility.GetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(Image), "m_Sprite"));
        Check(
            curve.Length == 24 && curve.Select(k => k.value).Distinct().Count() == 24 && Mathf.Abs(curve[23].time + 1f / 12 - clip.length) < 0.001f,
            "Exactly 24 unique sprite holds fill the loop with no duplicate pause frame"
        );
        var go = new GameObject("Clip target fixture", typeof(RectTransform), typeof(Image), typeof(Animator));
        try
        {
            var image = go.GetComponent<Image>();
            for (int n = 0; n < 24; n++)
            {
                clip.SampleAnimation(go, (n + 0.1f) / 12);
                Check(image.sprite == curve[n].value, "Actual Image receives frame " + n);
            }

            float scale = Time.timeScale;
            try
            {
                Time.timeScale = 0;
                clip.SampleAnimation(go, 1.01f);
                Check(image.sprite == curve[12].value, "Clip remains sampleable with game time paused");
            }
            finally
            {
                Time.timeScale = scale;
            }

            clip.SampleAnimation(go, 0);
            Check(image.sprite == curve[0].value, "Reopening can restart at the first frame");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }

        var textures = Enumerable.Range(0, 24).Select(n => Read(BeachCrabLoadingSetup.Folder + "/Frames/CrabCrew_" + n.ToString("00") + ".png")).ToArray();
        try
        {
            var pixels = textures.Select(t => t.GetPixels32()).ToArray();
            int w = textures[0].width;
            int h = textures[0].height;
            Check(textures.All(t => t.width == 768 && t.height == 288), "All frames share a fixed 768 x 288 registration canvas");
            for (int n = 0; n < 24; n++)
            {
                bool edgeClear = true;
                for (int x = 0; x < w; x++)
                {
                    if (pixels[n][x].a > 8 || pixels[n][(h - 1) * w + x].a > 8)
                    {
                        edgeClear = false;
                    }
                }

                for (int y = 0; y < h; y++)
                {
                    if (pixels[n][y * w].a > 8 || pixels[n][y * w + w - 1].a > 8)
                    {
                        edgeClear = false;
                    }
                }

                Check(edgeClear, "No character/effect is cropped at the outer edge in frame " + n);
            }

            var regions = new[] {
                new Rect(0.1f, 0.11f, 0.28f, 0.63f),
                new Rect(0.69f, 0.09f, 0.23f, 0.48f),
                new Rect(0.43f, 0.66f, 0.15f, 0.3f)
            };
            string[] names = { "Pushing crab", "Pulling crab", "Lazy crab and claws" };
            for (int r = 0; r < regions.Length; r++)
            {
                float movement = Enumerable.Range(1, 23).Max(n => Difference(pixels[0], pixels[n], w, h, regions[r]));
                Check(movement > 0.015f, names[r] + " visibly changes across the loop: " + movement.ToString("F4"));
            }

            var whole = new Rect(0, 0, 1, 1);
            float seam = Difference(pixels[23], pixels[0], w, h, whole);
            float maximum = Enumerable.Range(0, 23).Max(n => Difference(pixels[n], pixels[n + 1], w, h, whole));
            Check(
                seam <= maximum * 1.25f,
                "Loop seam is no larger than ordinary adjacent-frame motion: " + seam.ToString("F4") + " / " + maximum.ToString("F4")
            );
        }
        finally
        {
            foreach (var t in textures)
            {
                Object.DestroyImmediate(t);
            }
        }

        var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(BeachCrabLoadingSetup.Folder + "/CrabCrew.spriteatlas");
        Check(
            atlas != null && atlas.GetPackables().Length == 24 && atlas.GetPlatformSettings("Android").format == TextureImporterFormat.ASTC_4x4,
            "All frames are atlas members with explicit Android ASTC 4x4 compression"
        );
        File.WriteAllText(BeachCrabLoadingSetup.Evidence + "/Frames.txt", string.Join("\n", checks));
        return checks.Count + " frame / clip / visible motion checks passed in Edit Mode";
    }

    private static bool Contains(Rect outer, Rect inner) => inner.xMin >= outer.xMin - 1 && inner.xMax <= outer.xMax + 1 && inner.yMin >= outer.yMin - 1 && inner.yMax <= outer.yMax + 1;

    public static string Screens()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        checks = new List<string>();
        Directory.CreateDirectory(BeachCrabLoadingSetup.Evidence + "/Frames");
        var original = SceneManager.GetActiveScene();
        var opened = new List<Scene>();
        foreach (string path in new[] { "Assets/Scenes/BeachMainMenu.unity", "Assets/Scenes/SampleScene.unity" })
        {
            var s = SceneManager.GetSceneByPath(path);
            if (!s.IsValid() || !s.isLoaded)
            {
                opened.Add(EditorSceneManager.OpenScene(path, OpenSceneMode.Additive));
            }
        }

        try
        {
            foreach (bool hub in new[] { true, false })
            {
                using (var fixture = new BeachPhoneUIValidation.Fixture(hub))
                {
                    var loader = fixture.Root.GetComponent<BeachSceneLoader>();
                    var panel = Field<GameObject>(loader, "panel");
                    var animator = Field<Animator>(loader, "crewAnimator");
                    var image = animator.GetComponent<Image>();
                    var clip = animator.runtimeAnimatorController.animationClips.Single();
                    var shade = Field<GameObject>(loader, "arrivalShade");
                    Check(
                        animator.updateMode == AnimatorUpdateMode.UnscaledTime && animator.cullingMode == AnimatorCullingMode.AlwaysAnimate && !animator.applyRootMotion,
                        (hub ? "Hub" : "Battle") + " has an unscaled, always-updating Animator with no root motion"
                    );
                    Check(
                        panel.transform.GetSiblingIndex() == panel.transform.parent.childCount - 1 && panel.GetComponent<Image>().color.a == 1,
                        "Loading is the final opaque screen above the old menu/HUD"
                    );
                    Check(
                        panel.GetComponentsInChildren<Image>(true).All(i => i.type != Image.Type.Filled),
                        "Loading contains no old filled progress bars"
                    );
                    foreach (var size in new[] {
                        new Vector2Int(960, 540),
                        new Vector2Int(1600, 900),
                        new Vector2Int(2400, 1080),
                        new Vector2Int(1440, 1080)
                    })
                    {
                        fixture.Resize(size.x, size.y, new Rect(52, 20, size.x - 76, size.y - 32));
                        BeachUITransition.Set(shade, false, true);
                        BeachUITransition.Set(panel, true, true);
                        fixture.Layout();
                        clip.SampleAnimation(animator.gameObject, 0.5f);
                        fixture.Camera.Render();
                        Rect screen = new Rect(0, 0, size.x, size.y);
                        Rect bounds = fixture.Pixels((RectTransform)panel.transform);
                        Rect art = fixture.Pixels(image.rectTransform);
                        Check(Contains(bounds, screen), "Opaque backdrop covers the full screen at " + size + " hub=" + hub);
                        Check(
                            Contains(screen, art) && art.width > size.x * 0.7f,
                            "Crab art stays on screen and prominent at " + size + " hub=" + hub
                        );
                        foreach (var text in panel.GetComponentsInChildren<TextMeshProUGUI>())
                        {
                            text.ForceMeshUpdate();
                            Check(
                                !text.isTextOverflowing && Contains(screen, fixture.Pixels(text.rectTransform)),
                                "Text fits: " + text.name + " " + size + " hub=" + hub
                            );
                        }

                        var hit = fixture.Raycast(new Vector2(2, 2));
                        Check(hit == panel, "Loading blocks taps outside the safe area at " + size + " hub=" + hub);
                        Save(
                            fixture,
                            BeachCrabLoadingSetup.Evidence + "/" + (hub ? "Hub" : "Battle") + "-" + size.x + "x" + size.y + ".png"
                        );
                        BeachUITransition.Set(panel, false, true);
                        Check(
                            !panel.activeSelf && !panel.GetComponent<CanvasGroup>().blocksRaycasts,
                            "Hidden loader releases its input blocker"
                        );
                    }

                    if (hub)
                    {
                        fixture.Resize(960, 540, new Rect(0, 0, 960, 540));
                        BeachUITransition.Set(panel, true, true);
                        fixture.Layout();
                        Field<TextMeshProUGUI>(loader, "title").text = "";
                        Field<TextMeshProUGUI>(loader, "tip").text = "";
                        for (int n = 0; n < 24; n++)
                        {
                            clip.SampleAnimation(animator.gameObject, (n + 0.1f) / 12);
                            fixture.Camera.Render();
                            Save(fixture, BeachCrabLoadingSetup.Evidence + "/Frames/Preview_" + n.ToString("00") + ".png");
                        }
                    }
                }
            }
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            foreach (var scene in opened)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        File.WriteAllText(BeachCrabLoadingSetup.Evidence + "/Screens.txt", string.Join("\n", checks));
        return checks.Count + " authored loading-screen layout / input checks passed in Edit Mode";
    }

    private static void Save(BeachPhoneUIValidation.Fixture fixture, string path)
    {
        var previous = RenderTexture.active;
        RenderTexture.active = fixture.Texture;
        var texture = new Texture2D(fixture.Texture.width, fixture.Texture.height, TextureFormat.RGB24, false);
        try
        {
            texture.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            Object.DestroyImmediate(texture);
            RenderTexture.active = previous;
        }
    }
}
