using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Bakes a consistent cutout cast into 24 sprites; runtime uses a normal Animator flipbook.
/// </summary>
public static class BeachCrabLoadingSetup
{
    public const string Folder = "Assets/UI/Beach/Loading";
    public const string Evidence = "Docs/Testing/CrabLoading-20261017";
    public const string ClipPath = Folder + "/CrabCrewLoop.anim";
    public const string ControllerPath = Folder + "/CrabCrew.controller";
    public const int FrameCount = 24;
    public const int FrameRate = 12;
    private const int Width = 768;
    private const int Height = 288;
    private static readonly string[] PartNames = {
        "PushBody",
        "PullBody",
        "LazyBody",
        "SupplyCase",
        "PushClaw",
        "PullClaw",
        "LazyLeft",
        "LazyRight",
        "PushLegA",
        "PushLegB",
        "PullLegA",
        "PullLegB",
        "Sweat",
        "Dust",
        "Cheers",
        "Sand"
    };

    private static void RequireEdit()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
    }

    private static void Set(Object target, string key, Object value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(key);
        if (p == null) throw new InvalidOperationException(key);
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Color ColorOf(string value)
    {
        ColorUtility.TryParseHtmlString("#" + value, out var color);
        return color;
    }

    private static Sprite Frame(int n) => AssetDatabase.LoadAssetAtPath<Sprite>(Folder + "/Frames/CrabCrew_" + n.ToString("00") + ".png");

    private static GameObject Node(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.layer = 30;
        go.transform.SetParent(parent, false);
        return go;
    }

    private sealed class Rig : IDisposable
    {
        public GameObject Root;
        public Transform Push;
        public Transform Pull;
        public Transform Case;
        public Transform Lazy;
        public Transform PushClaw;
        public Transform PullClaw;
        public Transform LazyLeft;
        public Transform LazyRight;
        public Transform Cheers;
        public readonly Transform[] PushLegs = new Transform[4];
        public readonly Transform[] PullLegs = new Transform[4];
        public readonly Transform[] Drops = new Transform[4];
        public readonly Transform[] Dust = new Transform[3];
        private readonly List<Sprite> pieces = new List<Sprite>();
        private readonly List<Material> materials = new List<Material>();
        private LineRenderer rope;
        private int order;
        private Sprite[] sprites;

        public Rig()
        {
            Root = new GameObject("Crab cutout bake");
            Root.layer = 30;
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            image.LoadImage(File.ReadAllBytes(Folder + "/Source/CrabCrewParts.png"));
            sprites = new Sprite[16];
            var pixels = image.GetPixels32();
            // Generated art is evenly arranged visually, but crosses mathematical tile lines slightly.
            // Use audited source-space windows, then trim only empty margins within each window.
            var windows = new[] {
                new Rect(30, 50, 320, 310),
                new Rect(360, 125, 280, 235),
                new Rect(660, 198, 230, 140),
                new Rect(925, 70, 320, 290),
                new Rect(95, 400, 235, 235),
                new Rect(385, 470, 225, 165),
                new Rect(685, 450, 175, 180),
                new Rect(1010, 485, 200, 155),
                new Rect(65, 705, 210, 220),
                new Rect(400, 705, 200, 215),
                new Rect(710, 740, 165, 170),
                new Rect(1015, 740, 170, 175),
                new Rect(110, 1040, 130, 135),
                new Rect(350, 1030, 265, 165),
                new Rect(660, 1010, 230, 150),
                new Rect(935, 1080, 310, 105)
            };
            // Transient Sprite.Create rectangles do not edit importer sprite metadata or source pixels.
            for (int n = 0; n < 16; n++)
            {
                var window = windows[n];
                int x0 = Mathf.FloorToInt(window.xMin * image.width / 1254);
                int x1 = Mathf.CeilToInt(window.xMax * image.width / 1254);
                int y0 = image.height - Mathf.CeilToInt(window.yMax * image.height / 1254);
                int y1 = image.height - Mathf.FloorToInt(window.yMin * image.height / 1254);
                int left = x1;
                int right = x0;
                int bottom = y1;
                int top = y0;
                for (int y = y0; y < y1; y++)
                {
                    for (int x = x0; x < x1; x++)
                    {
                        if (pixels[y * image.width + x].a >= 96)
                        {
                            left = Math.Min(left, x);
                            right = Math.Max(right, x);
                            bottom = Math.Min(bottom, y);
                            top = Math.Max(top, y);
                        }
                    }
                }

                if (right <= left || top <= bottom) throw new InvalidOperationException("Empty sprite part " + PartNames[n]);
                var rect = new Rect(
                    Math.Max(x0, left - 2),
                    Math.Max(y0, bottom - 2),
                    Math.Min(x1, right + 3) - Math.Max(x0, left - 2),
                    Math.Min(y1, top + 3) - Math.Max(y0, bottom - 2)
                );
                sprites[n] = Sprite.Create(image, rect, new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
                sprites[n].name = PartNames[n];
                pieces.Add(sprites[n]);
            }

            Source = image;
            for (int i = 0; i < 4; i++)
            {
                var ground = Part(Root.transform, "Ground" + i, 15, 255, new Vector2(-410 + 270 * i, -175), new Vector2(0.5f, 0.5f));
                var art = ground.GetChild(0);
                art.localScale = Vector3.Scale(art.localScale, new Vector3(1, 0.35f, 1));
            }

            Push = Node("Pusher", Root.transform).transform;
            Pull = Node("Puller", Root.transform).transform;
            Case = Node("Case", Root.transform).transform;
            for (int i = 0; i < 4; i++)
            {
                PushLegs[i] = Part(
                    Push,
                    "Leg" + i,
                    8 + i % 2,
                    69,
                    new Vector2(-108 + i * 61, -77 - (i == 1 || i == 2 ? 18 : 0)),
                    new Vector2(i % 2 == 0 ? 0.78f : 0.22f, 0.85f)
                );
                PullLegs[i] = Part(
                    Pull,
                    "Leg" + i,
                    10 + i % 2,
                    56,
                    new Vector2(-77 + i * 48, -47 - (i == 1 || i == 2 ? 17 : 0)),
                    new Vector2(i % 2 == 0 ? 0.78f : 0.22f, 0.85f)
                );
            }

            Part(Push, "Body", 0, 310, new Vector2(0, 20), Vector2.one * 0.5f);
            Part(Pull, "Body", 1, 230, Vector2.zero, Vector2.one * 0.5f);
            for (int i = 1; i <= 2; i++)
            {
                PushLegs[i].GetComponentInChildren<SpriteRenderer>().sortingOrder += 40;
                PullLegs[i].GetComponentInChildren<SpriteRenderer>().sortingOrder += 40;
            }

            PushClaw = Part(Push, "Claw", 4, 115, new Vector2(123, -2), new Vector2(0.2f, 0.18f));
            PushClaw.GetComponentInChildren<SpriteRenderer>().sortingOrder = 35;
            PullClaw = Part(Pull, "Claw", 5, 110, new Vector2(-40, -28), new Vector2(0.85f, 0.5f));
            Part(Case, "CaseArt", 3, 348, Vector2.zero, Vector2.one * 0.5f);
            Lazy = Node("Lazy", Case).transform;
            LazyLeft = Part(Lazy, "LeftClaw", 6, 50, new Vector2(-38, 23), new Vector2(0.77f, 0.13f));
            Part(Lazy, "Body", 2, 110, Vector2.zero, Vector2.one * 0.5f);
            LazyRight = Part(Lazy, "RightClaw", 7, 48, new Vector2(40, -10), new Vector2(0.15f, 0.8f));
            Cheers = Part(Lazy, "Cheers", 14, 58, new Vector2(6, 70), Vector2.one * 0.5f);
            for (int i = 0; i < Drops.Length; i++)
            {
                Drops[i] = Part(Root.transform, "Sweat" + i, 12, 30 - i % 2 * 7, Vector2.zero, Vector2.one * 0.5f);
            }

            for (int i = 0; i < Dust.Length; i++)
            {
                Dust[i] = Part(Root.transform, "Dust" + i, 13, 95 + i * 12, Vector2.zero, Vector2.one * 0.5f);
            }

            rope = Node("Rope", Root.transform).AddComponent<LineRenderer>();
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", ColorOf("BD8B45"));
            materials.Add(material);
            rope.sharedMaterial = material;
            rope.positionCount = 4;
            rope.widthMultiplier = 0.035f;
            rope.numCapVertices = 4;
            rope.sortingOrder = 18;
            rope.useWorldSpace = false;
            Pose(0);
        }

        private Texture2D Source;

        private Transform Part(Transform parent, string name, int index, float width, Vector2 position, Vector2 pivot)
        {
            var joint = Node(name, parent).transform;
            joint.localPosition = (Vector3)position / 100;
            var art = Node("Art", joint).AddComponent<SpriteRenderer>();
            art.sprite = sprites[index];
            art.sortingOrder = ++order;
            float height = width * art.sprite.rect.height / art.sprite.rect.width;
            art.transform.localPosition = new Vector3((0.5f - pivot.x) * width, (0.5f - pivot.y) * height, 0) / 100;
            art.transform.localScale = Vector3.one * (width / art.sprite.rect.width);
            return joint;
        }

        private static void Place(Transform t, float x, float y, float angle = 0, float sx = 1, float sy = 1)
        {
            t.localPosition = new Vector3(x, y, 0) / 100;
            t.localRotation = Quaternion.Euler(0, 0, angle);
            t.localScale = new Vector3(sx, sy, 1);
        }

        private static float Wave(float phase) => Mathf.Sin(phase * Mathf.PI * 2);

        public void Pose(float t)
        {
            float p = t / 2;
            float step = Wave(p * 2);
            float lean = Wave(p);
            Place(Push, -327 + lean * 11, -11 + Mathf.Abs(step) * 9, -2 - lean * 4, 1 + step * 0.015f, 1 - step * 0.025f);
            Place(Pull, 382 + Wave(p + 0.18f) * 12, -70 + Mathf.Abs(Wave(p * 2 + 0.25f)) * 10, -5 + Wave(p + 0.15f) * 8);
            Place(Case, 0, -21 + Wave(p * 2 - 0.15f) * 5, 3 * Wave(p));
            Place(Lazy, 0, 148 + Wave(p + 0.12f) * 6, -Wave(p) * 5, 1 + Wave(p) * 0.025f, 1 - Wave(p) * 0.03f);
            PushClaw.localRotation = Quaternion.Euler(0, 0, -10 + lean * 12);
            PullClaw.localRotation = Quaternion.Euler(0, 0, 8 + Wave(p + 0.15f) * 13);
            LazyLeft.localRotation = Quaternion.Euler(0, 0, -8 + Wave(p * 2 + 0.1f) * 27);
            LazyRight.localRotation = Quaternion.Euler(0, 0, Wave(p + 0.3f) * 20);
            for (int i = 0; i < 4; i++)
            {
                float a = p * 2 + i * 0.5f;
                float b = p * 2 + i * 0.5f + 0.25f;
                Place(
                    PushLegs[i],
                    -108 + i * 61 + Wave(a) * 8,
                    -77 - (i == 1 || i == 2 ? 18 : 0) + Mathf.Max(0, Wave(a)) * 16,
                    Wave(a) * 25
                );
                Place(
                    PullLegs[i],
                    -77 + i * 48 + Wave(b) * 7,
                    -47 - (i == 1 || i == 2 ? 17 : 0) + Mathf.Max(0, Wave(b)) * 13,
                    Wave(b) * 28
                );
            }

            for (int i = 0; i < Drops.Length; i++)
            {
                float a = Mathf.Repeat(p * 2 + i * 0.24f, 1);
                bool left = i < 2;
                Place(
                    Drops[i],
                    (left ? -490 : 508) + (i % 2) * 25,
                    (left ? 90 : 32) + a * 27,
                    left ? 15 : -35,
                    1 - a * 0.25f,
                    1 - a * 0.25f
                );
                Drops[i].GetComponentInChildren<SpriteRenderer>().color = new Color(1, 1, 1, 1 - a * 0.8f);
            }

            for (int i = 0; i < Dust.Length; i++)
            {
                float a = Mathf.Repeat(p * 2 + i / 3f, 1);
                Place(Dust[i], 470 + a * 78, -145 + a * 12, 0, 0.6f + a * 0.5f, 0.6f + a * 0.5f);
                Dust[i].GetComponentInChildren<SpriteRenderer>().color = new Color(1, 1, 1, (1 - a) * 0.85f);
            }

            Cheers.localScale = Vector3.one * (0.9f + 0.12f * Wave(p * 2));
            Vector3 start = Case.TransformPoint(new Vector3(1.53f, -0.02f, 0));
            Vector3 end = PullClaw.TransformPoint(new Vector3(-0.8f, 0.03f, 0));
            rope.SetPositions(new[] { start, Vector3.Lerp(start, end, 0.33f) + Vector3.down * 0.035f, Vector3.Lerp(start, end, 0.66f) + Vector3.down * 0.035f, end });
        }

        public void Dispose()
        {
            Object.DestroyImmediate(Root);
            foreach (var sprite in pieces)
            {
                Object.DestroyImmediate(sprite);
            }

            foreach (var mat in materials)
            {
                Object.DestroyImmediate(mat);
            }

            Object.DestroyImmediate(Source);
        }
    }

    private static void ImportSingle(string path)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = 1024;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        var android = importer.GetPlatformTextureSettings("Android");
        android.name = "Android";
        android.overridden = true;
        android.maxTextureSize = 1024;
        android.format = TextureImporterFormat.ASTC_4x4;
        android.compressionQuality = 100;
        importer.SetPlatformTextureSettings(android);
        importer.SaveAndReimport();
    }

    public static string Bake()
    {
        RequireEdit();
        Directory.CreateDirectory(Folder + "/Frames");
        Directory.CreateDirectory(Evidence + "/Frames");
        AssetDatabase.Refresh();
        var previous = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        var beforeRT = RenderTexture.active;
        try
        {
            using (var rig = new Rig())
            {
                var camera = new GameObject("Sprite bake camera").AddComponent<Camera>();
                camera.enabled = false;
                camera.orthographic = true;
                camera.orthographicSize = 2.4f;
                camera.transform.position = new Vector3(0, 0, -10);
                camera.cullingMask = 1 << 30;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.targetTexture = rt;
                camera.aspect = (float)Width / Height;
                for (int n = 0; n < FrameCount; n++)
                {
                    rig.Pose((float)n / FrameRate);
                    camera.Render();
                    RenderTexture.active = rt;
                    var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
                    texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    texture.Apply();
                    try
                    {
                        File.WriteAllBytes(Folder + "/Frames/CrabCrew_" + n.ToString("00") + ".png", texture.EncodeToPNG());
                    }
                    finally
                    {
                        Object.DestroyImmediate(texture);
                    }
                }

                camera.targetTexture = null;
            }
        }
        finally
        {
            RenderTexture.active = beforeRT;
            rt.Release();
            Object.DestroyImmediate(rt);
            SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);
        }

        for (int n = 0; n < FrameCount; n++)
        {
            ImportSingle(Folder + "/Frames/CrabCrew_" + n.ToString("00") + ".png");
        }

        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, ClipPath);
        }

        clip.frameRate = FrameRate;
        // Unity gives a PPtr curve's final key one frame of duration; duplicating key zero at 2s would add a 25th hold.
        var keys = Enumerable.Range(0, FrameCount).Select(n => new ObjectReferenceKeyframe { time = (float)n / FrameRate, value = Frame(n) }).ToArray();
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(Image), "m_Sprite"), keys);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = true;
        settings.startTime = 0;
        settings.stopTime = (float)FrameCount / FrameRate;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        clip.wrapMode = WrapMode.Loop;
        EditorUtility.SetDirty(clip);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        }

        var machine = controller.layers[0].stateMachine;
        var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "CrabCrew");
        if (state == null)
        {
            state = machine.AddState("CrabCrew");
        }

        state.motion = clip;
        machine.defaultState = state;
        EditorUtility.SetDirty(controller);
        string atlasPath = Folder + "/CrabCrew.spriteatlas";
        var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
        if (atlas == null)
        {
            atlas = new SpriteAtlas();
            AssetDatabase.CreateAsset(atlas, atlasPath);
        }

        atlas.Remove(atlas.GetPackables());
        atlas.Add(Enumerable.Range(0, FrameCount).Select(n => (Object)Frame(n)).ToArray());
        var packing = atlas.GetPackingSettings();
        packing.enableRotation = false;
        packing.enableTightPacking = false;
        packing.padding = 4;
        atlas.SetPackingSettings(packing);
        var tex = atlas.GetTextureSettings();
        tex.generateMipMaps = false;
        tex.readable = false;
        tex.filterMode = FilterMode.Bilinear;
        atlas.SetTextureSettings(tex);
        var android = atlas.GetPlatformSettings("Android");
        android.name = "Android";
        android.overridden = true;
        android.maxTextureSize = 4096;
        android.format = TextureImporterFormat.ASTC_4x4;
        android.compressionQuality = 100;
        atlas.SetPlatformSettings(android);
        atlas.SetIncludeInBuild(true);
        EditorUtility.SetDirty(atlas);
        AssetDatabase.SaveAssets();
        return "Baked 24 unique transparent frames, 12 fps / 2 second looping Image animation, Animator Controller and mobile-compressed SpriteAtlas.";
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Region(RectTransform r, float x0, float y0, float x1, float y1)
    {
        r.anchorMin = new Vector2(x0, y0);
        r.anchorMax = new Vector2(x1, y1);
        r.offsetMin = r.offsetMax = Vector2.zero;
        r.localScale = Vector3.one;
    }

    private static TextMeshProUGUI Label(Transform parent, string name, string text, float size, string color)
    {
        var child = parent.Find(name);
        var t = child != null ? child.GetComponent<TextMeshProUGUI>() : Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        t.fontSize = size;
        t.fontSizeMax = size;
        t.fontSizeMin = size * 0.7f;
        t.enableAutoSizing = true;
        t.enableWordWrapping = true;
        t.color = ColorOf(color);
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    public static BeachSceneLoader Configure(BeachSceneLoader loader)
    {
        RequireEdit();
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        if (controller == null || Frame(0) == null) throw new InvalidOperationException("Bake crab animation first");
        var so = new SerializedObject(loader);
        var panel = (GameObject)so.FindProperty("panel").objectReferenceValue;
        if (panel == null)
        {
            panel = Rect("LoadingPanel", loader.transform).gameObject;
            panel.AddComponent<Image>();
            Region((RectTransform)panel.transform, 0, 0, 1, 1);
            Set(loader, "panel", panel);
        }

        var backdrop = panel.GetComponent<Image>();
        backdrop.sprite = null;
        backdrop.type = Image.Type.Simple;
        backdrop.color = ColorOf("FFFBF0");
        backdrop.raycastTarget = true;
        panel.transform.SetAsLastSibling();
        var body = panel.transform.Find("Card") as RectTransform;
        if (body == null)
        {
            body = Rect("Card", panel.transform);
        }

        var bodyImage = body.GetComponent<Image>();
        if (bodyImage != null)
        {
            bodyImage.sprite = null;
            bodyImage.color = Color.clear;
            bodyImage.raycastTarget = false;
        }

        Region(body, 0.025f, 0.025f, 0.975f, 0.975f);
        foreach (string legacy in new[] { "Chart", "ProgressTrack" })
        {
            var t = body.Find(legacy);
            if (t != null)
            {
                Object.DestroyImmediate(t.gameObject);
            }
        }

        var headline = Label(body, "Headline", "小队正在搬补给", 64, "0B4C58");
        headline.fontStyle = FontStyles.Bold;
        Region(headline.rectTransform, 0.08f, 0.77f, 0.92f, 0.91f);
        var title = Label(body, "Title", "准备前往海岸", 22, "446A6F");
        Region(title.rectTransform, 0.08f, 0.11f, 0.92f, 0.16f);
        var tip = Label(body, "Tip", "左手移动 · 右侧拖动转向", 18, "567478");
        Region(tip.rectTransform, 0.08f, 0.035f, 0.92f, 0.095f);
        var progress = Label(body, "Progress", "正在加载…", 30, "0B4C58");
        Region(progress.rectTransform, 0.1f, 0.19f, 0.9f, 0.27f);
        var art = body.Find("CrabCrew") as RectTransform;
        if (art == null)
        {
            art = Rect("CrabCrew", body);
        }

        Region(art, 0.055f, 0.29f, 0.945f, 0.745f);
        var image = art.GetComponent<Image>();
        if (image == null)
        {
            image = art.gameObject.AddComponent<Image>();
        }

        image.sprite = Frame(0);
        image.color = Color.white;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.raycastTarget = false;
        var animator = art.GetComponent<Animator>();
        if (animator == null)
        {
            animator = art.gameObject.AddComponent<Animator>();
        }

        animator.runtimeAnimatorController = controller;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;
        Set(loader, "crewAnimator", animator);
        Set(loader, "title", title);
        Set(loader, "tip", tip);
        Set(loader, "progressLabel", progress);
        var modal = panel.GetComponent<BeachFullScreenModal>();
        if (modal != null)
        {
            var ownerSafe = loader.transform.Find("SafeArea") as RectTransform;
            if (ownerSafe != null)
            {
                modal.Configure(ownerSafe, body, true);
            }
        }

        var transition = panel.GetComponent<BeachUITransition>();
        if (transition == null)
        {
            transition = panel.AddComponent<BeachUITransition>();
        }

        transition.ConfigureInput(true);
        panel.SetActive(false);
        return loader;
    }

    public static string Install()
    {
        RequireEdit();
        var original = SceneManager.GetActiveScene();
        int count = 0;
        foreach (string path in new[] { "Assets/Scenes/BeachMainMenu.unity", "Assets/Scenes/SampleScene.unity" })
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool close = !scene.IsValid() || !scene.isLoaded;
            if (close)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            }

            try
            {
                foreach (var loader in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachSceneLoader>(true)))
                {
                    Configure(loader);
                    count++;
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (close)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        SceneManager.SetActiveScene(original);
        AssetDatabase.SaveAssets();
        return "Crab loading animation installed on " + count + " departing-scene loaders; old progress bars removed.";
    }
}
