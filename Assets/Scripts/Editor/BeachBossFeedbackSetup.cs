using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// Focused, repeatable asset authoring through Editor APIs; never starts Play Mode.
/// </summary>
public static class BeachBossFeedbackSetup
{
    private const string Output = "Assets/Resources/BeachBoss";
    private const string Vendor = "Assets/ThirdParty/KenneyBossSamples";
    private static readonly Color Sand = new Color(1f, 0.73f, 0.34f, 0.8f);
    private static readonly Color Sea = new Color(0.34f, 0.86f, 0.91f, 0.65f);

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        Directory.CreateDirectory(Output);
        Directory.CreateDirectory(Output + "/Materials");
        AssetDatabase.Refresh();
        PrepareVendor();
        AuthorEffects();
        AuthorAudio();
        AuthorAnimations();
        var original = SceneManager.GetActiveScene();
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        try
        {
            foreach (var path in new[] { "Assets/Scenes/BeachMainMenu.unity", "Assets/Scenes/SampleScene.unity" })
            {
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened)
                {
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                }

                try
                {
                    foreach (var root in scene.GetRootGameObjects())
                    {
                        foreach (var shop in root.GetComponentsInChildren<BeachShopUI>(true))
                        {
                            StyleShop(shop);
                        }

                        foreach (var audio in root.GetComponentsInChildren<BeachAudio>(true))
                        {
                            BindAudio(audio);
                        }
                    }

                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                finally
                {
                    if (opened)
                    {
                        EditorSceneManager.CloseScene(scene, true);
                    }
                }
            }
        }
        finally
        {
            if (original.IsValid() && original.isLoaded)
            {
                SceneManager.SetActiveScene(original);
            }

            BeachTouchHitArea.SuspendEditorRefresh = refresh;
        }

        AssetDatabase.SaveAssets();
        return "Authored eight bounded boss effects, fireball, seven sound cues, four backward states and both shop scenes. Play Mode remains stopped.";
    }

    private static void PrepareVendor()
    {
        const string imported = "Assets/Kenney/Particle samples";
        if (!AssetDatabase.IsValidFolder(Vendor))
        {
            string error = AssetDatabase.MoveAsset(imported, Vendor);
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
        }

        var keep = new HashSet<string>();
        foreach (string name in new[] { "Fire", "Smoke", "Sparks", "Magic" })
        {
            foreach (string p in AssetDatabase.GetDependencies(Vendor + "/Prefabs/" + name + ".prefab"))
            {
                keep.Add(p);
            }
        }

        foreach (string path in AssetDatabase.FindAssets("", new[] { Vendor }).Select(AssetDatabase.GUIDToAssetPath).ToArray())
        {
            if (!AssetDatabase.IsValidFolder(path) && !keep.Contains(path) && !path.EndsWith("License.txt"))
            {
                AssetDatabase.DeleteAsset(path);
            }
        }

        File.WriteAllText(
            Vendor + "/License.txt",
            "Kenney Particle Pack — CC0 1.0\nhttps://kenney.nl/assets/particle-pack\nOriginal Fire, Smoke, Sparks and Magic Unity sample presets and their dependencies.\nGame variants use URP materials, bounded counts and one-shot durations.\n"
        );
        if (AssetDatabase.IsValidFolder("Assets/Kenney") && Directory.GetFileSystemEntries("Assets/Kenney").Length == 0)
        {
            AssetDatabase.DeleteAsset("Assets/Kenney");
        }

        AssetDatabase.Refresh();
    }

    private static ParticleSystem Sample(
        string name,
        Transform parent,
        Color color,
        float size,
        float speed,
        float life,
        int count,
        float duration = 0.35f
    )
    {
        var original = AssetDatabase.LoadAssetAtPath<GameObject>(Vendor + "/Prefabs/" + name + ".prefab");
        var go = Object.Instantiate(original, parent, false);
        go.name = "Kenney " + name;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        var ps = go.GetComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = duration;
        main.startDelay = 0;
        main.startLifetime = life;
        main.startSize = size;
        main.startSpeed = speed;
        main.startColor = color;
        main.maxParticles = 64;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.stopAction = ParticleSystemStopAction.None;
        var emission = ps.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        var source = renderer.sharedMaterial;
        string matPath = Output + "/Materials/Kenney" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Resources.Load<Material>(name == "Smoke" ? "BeachAnime/circle_05 Alpha" : "BeachAnime/fire_01 Add"));
            var texture = source.mainTexture;
            mat.SetTexture("_BaseMap", texture);
            if (mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", texture);
            }

            AssetDatabase.CreateAsset(mat, matPath);
        }

        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return ps;
    }

    private static void Mesh(string name, Transform parent, float scale, Color? tint = null)
    {
        var go = Object.Instantiate(
            AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Free3DVFXSamplerVol2/Prefabs/" + name + ".prefab"),
            parent,
            false
        );
        go.name = "Imported " + name;
        go.transform.localScale = Vector3.one * scale;
        foreach (var player in go.GetComponentsInChildren<MeshFxPlayer>(true))
        {
            player.loop = false;
            player.playOnEnable = false;
            player.replayDelay = 0;
        }

        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.maxParticles = Mathf.Min(48, main.maxParticles);
            main.duration = 0.45f;
        }

        if (tint.HasValue)
        {
            foreach (var renderer in go.GetComponentsInChildren<Renderer>(true))
            {
                var source = renderer.sharedMaterial;
                if (source == null) continue;
                string path = Output + "/Materials/" + name + "-" + source.name + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(source);
                    if (mat.HasProperty("_Color"))
                    {
                        mat.SetColor("_Color", tint.Value);
                    }

                    AssetDatabase.CreateAsset(mat, path);
                }

                renderer.sharedMaterial = mat;
            }
        }
    }

    private static void Effect(BeachVfx.Cue cue, Action<Transform> author)
    {
        var root = new GameObject(cue.ToString());
        try
        {
            author(root.transform);
            PrefabUtility.SaveAsPrefabAsset(root, Output + "/" + cue + ".prefab");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static void AuthorEffects()
    {
        Effect(BeachVfx.Cue.BossClaw, t =>
        {
            Mesh("SwordSlash", t, 2.1f);
            var p = Sample("Sparks", t, Sand, 0.12f, 5f, 0.45f, 22);
            p.transform.localPosition = new Vector3(0, 1, 3);
        });
        Effect(BeachVfx.Cue.BossSlam, t =>
        {
            Mesh("Explosion", t, 1.6f);
            Sample("Smoke", t, new Color(0.86f, 0.75f, 0.55f, 0.38f), 1.1f, 3f, 0.8f, 16);
        });
        Effect(BeachVfx.Cue.BossRoar, t =>
        {
            Mesh("FrostAura", t, 2.6f, new Color(1f, 0.7f, 0.27f, 0.65f));
            Sample("Magic", t, Sand, 0.13f, 6f, 0.7f, 24);
        });
        Effect(BeachVfx.Cue.BossGust, t =>
        {
            var p = Sample("Sparks", t, new Color(0.55f, 1f, 1f, 0.85f), 0.18f, 0f, 0.55f, 40);
            p.transform.localPosition = Vector3.up * 0.5f;
            var shape = p.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(8.2f, 0.2f, 1f);
            var velocity = p.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = 0;
            velocity.y = 2;
            velocity.z = 8;
            var renderer = p.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 3f;
            renderer.velocityScale = 0.15f;
            var main = p.main;
            main.startSpeed = 0;
            var glints = Sample("Magic", t, new Color(0.7f, 1f, 1f, 0.8f), 0.13f, 0, 0.5f, 20);
            var gs = glints.shape;
            gs.shapeType = ParticleSystemShapeType.Box;
            gs.scale = new Vector3(8.2f, 1f, 1f);
        });
        Effect(BeachVfx.Cue.BossCharge, t =>
        {
            var p = Sample("Smoke", t, new Color(0.86f, 0.75f, 0.55f, 0.4f), 0.8f, 4f, 0.7f, 32);
            var shape = p.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 25;
            shape.rotation = new Vector3(0, 180, 0);
        });
        Effect(BeachVfx.Cue.BossGuard, t =>
        {
            Mesh("MagicCircle", t, 1.3f, Sea);
            Sample("Magic", t, Sea, 0.16f, 2f, 1f, 24);
        });
        Effect(BeachVfx.Cue.BossBreath, t =>
        {
            var p = Sample("Fire", t, new Color(2f, 1f, 0.24f, 0.85f), 0.9f, 24f, 0.65f, 0, 0.65f);
            var colors = p.colorOverLifetime;
            colors.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1f, 0.3f, 0.05f), 1) },
                new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0, 1) });
            colors.color = gradient;
            var emission = p.emission;
            emission.rateOverTime = 105;
            emission.burstCount = 0;
            var shape = p.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 27;
            shape.radius = 0.25f;
            Sample("Sparks", t, Sand, 0.12f, 18, 0.5f, 22);
        });
        Effect(BeachVfx.Cue.BossRain, t =>
        {
            Mesh("Explosion", t, 0.85f);
            var p = Sample("Sparks", t, Sand, 0.12f, 8f, 0.6f, 24);
            p.transform.localRotation = Quaternion.Euler(-90, 0, 0);
        });
        var root = new GameObject("Fireball");
        try
        {
            Mesh("Fireball", root.transform, 0.7f);
            foreach (var mesh in root.GetComponentsInChildren<MeshFxPlayer>())
            {
                mesh.loop = true;
                mesh.playOnEnable = true;
            }

            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>())
            {
                var main = ps.main;
                main.loop = true;
                main.playOnAwake = true;
                main.maxParticles = 32;
            }

            PrefabUtility.SaveAsPrefabAsset(root, Output + "/Fireball.prefab");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static float[] ReadAudio(string name)
    {
        string path = "Assets/Audio/Boss/" + name + ".ogg";
        var importer = (AudioImporter)AssetImporter.GetAtPath(path);
        importer.forceToMono = true;
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.PCM;
        importer.defaultSampleSettings = settings;
        importer.SaveAndReimport();
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        clip.LoadAudioData();
        var raw = new float[clip.samples * clip.channels];
        if (!clip.GetData(raw, 0)) throw new InvalidOperationException("Cannot decode " + path);
        var data = new float[Mathf.CeilToInt(clip.length * 22050)];
        for (int i = 0; i < data.Length; i++)
        {
            float f = (float)i * clip.frequency / 22050f;
            int a = Mathf.Min(clip.samples - 1, (int)f);
            int b = Mathf.Min(clip.samples - 1, a + 1);
            data[i] = Mathf.Lerp(raw[a * clip.channels], raw[b * clip.channels], f - a);
        }

        return data;
    }

    private static void Wav(string name, float[] data, float seconds, float pitch = 1f)
    {
        int count = Mathf.Min((int)(seconds * 22050), (int)(data.Length / pitch));
        float peak = data.Max(v => Mathf.Abs(v));
        using (var writer = new BinaryWriter(File.Create("Assets/Audio/Boss/" + name + ".wav")))
        {
            writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(36 + count * 2);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(22050);
            writer.Write(44100);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            writer.Write(count * 2);
            for (int i = 0; i < count; i++)
            {
                float f = i * pitch;
                int a = (int)f;
                float v = Mathf.Lerp(data[a], data[Mathf.Min(a + 1, data.Length - 1)], f - a) / Mathf.Max(0.01f, peak) * 0.72f;
                v *= Mathf.Min(1f, i / 220f, (count - 1 - i) / 2200f);
                writer.Write((short)(Mathf.Clamp(v, -1, 1) * 32767));
            }
        }
    }

    private static void AuthorAudio()
    {
        // Source clips are decoded only once; retained sources make authoring reproducible.
        var wind = ReadAudio("WindSource");
        Wav("BossWind", wind, 1.15f, 1.15f);
        Wav("BossTell", wind, 0.55f, 1.6f);
        Wav("BossFire", wind, 0.8f, 0.8f);
        var punch = ReadAudio("ClawSource");
        var metal = ReadAudio("SlamSource");
        var slam = new float[Math.Max(punch.Length, metal.Length)];
        for (int i = 0; i < slam.Length; i++)
        {
            slam[i] = (i < punch.Length ? punch[i] * 0.8f : 0) + (i < metal.Length ? metal[i] * 0.35f : 0);
        }

        Wav("BossClaw", punch, 0.65f, 1.12f);
        Wav("BossSlam", slam, 0.95f, 0.82f);
        Wav("BossGuard", ReadAudio("GuardSource"), 1.25f, 1.05f);
        File.WriteAllText(
            "Assets/Audio/Boss/License.txt",
            "Boss audio sources (CC0 1.0):\nKenney Impact Sounds: https://kenney.nl/assets/impact-sounds\nDeep monster roar by trazzz123: https://opengameart.org/content/cc0-deep-monster-roar\nWind whoosh loop by SketchMan3: https://opengameart.org/content/wind-whoosh-loop\nShort mono edits, pitch adjustment, fades and gain adapted for the coastal game.\n"
        );
        AssetDatabase.Refresh();
        foreach (string path in Directory.GetFiles("Assets/Audio/Boss", "*.wav"))
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            importer.forceToMono = true;
            var settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.ADPCM;
            settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
            settings.sampleRateOverride = 22050;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }
    }

    private static void AuthorAnimations()
    {
        foreach (string kind in new[] { "Nightmare", "SoulEater", "TerrorBringer", "Usurper" })
        {
            string path = "Assets/Gameplay/BossDragons/Dragon" + kind + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            var machine = controller.layers[0].stateMachine;
            var walk = machine.states.First(s => s.state.name == "Walk").state;
            var back = machine.states.FirstOrDefault(s => s.state.name == "Walk Back").state;
            if (back == null)
            {
                back = machine.AddState("Walk Back");
                back.motion = walk.motion;
                back.speed = -1f;
                back.cycleOffset = 1f;
                EditorUtility.SetDirty(controller);
            }

            string prefab = "Assets/Gameplay/BossDragons/Dragon" + kind + "_Boss.prefab";
            var root = PrefabUtility.LoadPrefabContents(prefab);
            try
            {
                var so = new SerializedObject(root.GetComponent<EnemyAI>());
                so.FindProperty("backwardMoveAnimation").stringValue = "Walk Back";
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, prefab);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    private static void BindAudio(BeachAudio audio)
    {
        var so = new SerializedObject(audio);
        var sounds = so.FindProperty("sounds");
        foreach (var cue in new[] {
            BeachAudioCue.BossTell,
            BeachAudioCue.BossRoar,
            BeachAudioCue.BossClaw,
            BeachAudioCue.BossSlam,
            BeachAudioCue.BossWind,
            BeachAudioCue.BossFire,
            BeachAudioCue.BossGuard
        })
        {
            SerializedProperty entry = null;
            for (int i = 0; i < sounds.arraySize; i++)
            {
                if (sounds.GetArrayElementAtIndex(i).FindPropertyRelative("cue").intValue == (int)cue)
                {
                    entry = sounds.GetArrayElementAtIndex(i);
                }
            }

            if (entry == null)
            {
                sounds.arraySize++;
                entry = sounds.GetArrayElementAtIndex(sounds.arraySize - 1);
            }

            entry.FindPropertyRelative("cue").intValue = (int)cue;
            entry.FindPropertyRelative("clip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Boss/" + cue + ".wav");
            entry.FindPropertyRelative("gain").floatValue = cue == BeachAudioCue.BossRoar ? 0.38f : cue == BeachAudioCue.BossTell ? 0.22f : 0.42f;
            entry.FindPropertyRelative("cooldown").floatValue = cue == BeachAudioCue.BossRoar ? 1f : 0.15f;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Region(Transform t, float x, float y, float x1, float y1) => BeachUILayout.Region((RectTransform)t, new Vector2(x, y), new Vector2(x1, y1));

    private static Image Paper(Transform card, string name, float x, float y, float x1, float y1, Color color, int sibling)
    {
        var t = card.Find(name);
        var image = t != null ? t.GetComponent<Image>() : new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(card, false);
        image.sprite = null;
        image.color = color;
        image.raycastTarget = false;
        Region(image.transform, x, y, x1, y1);
        image.transform.SetSiblingIndex(sibling);
        return image;
    }

    private static void StyleShop(BeachShopUI shop)
    {
        var so = new SerializedObject(shop);
        var card = ((GameObject)so.FindProperty("panel").objectReferenceValue).transform.Find("Card");
        var cream = new Color32(249, 245, 228, 255);
        Paper(card, "WorkspacePaper", 0.027f, 0.045f, 0.974f, 0.861f, cream, 1);
        var detail = card.Find("DetailPanel");
        if (detail != null)
        {
            Region(detail, 0.673f, 0.067f, 0.969f, 0.851f);
            detail.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.64f);
            var watermark = detail.Find("Watermark");
            if (watermark != null)
            {
                watermark.gameObject.SetActive(false);
            }

            detail.SetSiblingIndex(2);
        }

        Paper(card, "DisplayWell", 0.697f, 0.537f, 0.956f, 0.767f, new Color32(236, 239, 224, 255), 3);
        Paper(card, "LoadoutPaper", 0.045f, 0.055f, 0.633f, 0.218f, new Color32(237, 237, 216, 255), 4);
        foreach (string name in new[] { "ShelfLine", "CurrentLine" })
        {
            var t = card.Find(name);
            if (t != null)
            {
                t.gameObject.SetActive(false);
            }
        }

        var divider = Paper(card, "ShopDivider", 0.655f, 0.07f, 0.656f, 0.84f, new Color(0.3f, 0.52f, 0.5f, 0.25f), 5);
        var description = (TextMeshProUGUI)so.FindProperty("itemDetail").objectReferenceValue;
        description.alignment = TextAlignmentOptions.TopLeft;
        description.fontSizeMax = 23;
        description.fontSizeMin = 17;
        var current = (TextMeshProUGUI)so.FindProperty("equippedLabel").objectReferenceValue;
        current.fontSizeMax = 22;
        current.fontSizeMin = 16;
        foreach (string field in new[] { "upgrade", "equip", "trial", "coinPurchase", "crystalPurchase" })
        {
            var button = (Button)so.FindProperty(field).objectReferenceValue;
            var outline = button.GetComponent<Outline>();
            if (outline != null)
            {
                outline.enabled = false;
            }

            var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            label.fontSizeMax = 24;
            label.fontSizeMin = 16;
        }

        shop.Layout();
        EditorUtility.SetDirty(shop);
    }
}
