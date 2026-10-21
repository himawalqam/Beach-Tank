using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Targeted revision; preserves authored button positions, touch defaults and scenery.
/// </summary>
public static class BeachIdentityAudioSetup
{
    private const string AudioPath = "Assets/Audio/CoastalOperations/";

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var hub = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        if (!hub.isLoaded || !battle.isLoaded || hub.isDirty || battle.isDirty)
        {
            throw new InvalidOperationException("Load both saved scenes first");
        }

        ImportAudio();
        Brand();
        foreach (var scene in new[] { hub, battle })
        {
            var ui = scene.GetRootGameObjects().Single(r => scene == hub ? r.GetComponent<BeachMainMenu>() != null : r.GetComponent<BeachRunUI>() != null);
            var existing = scene.GetRootGameObjects().Select(r => r.GetComponent<BeachAudio>()).FirstOrDefault(a => a != null);
            bool alreadyTuned = existing != null && new SerializedObject(existing).FindProperty("voices").arraySize == 12;
            var soundscape = AudioRoot(scene, scene == hub);
            Wire(
                scene == hub ? (UnityEngine.Object)ui.GetComponent<BeachMainMenu>() : scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunController>(true)).Single(),
                "soundscape",
                soundscape
            );
            foreach (var loader in ui.GetComponentsInChildren<BeachSceneLoader>(true))
            {
                Wire(loader, "soundscape", soundscape);
            }

            if (!alreadyTuned)
            {
                Typography(ui);
            }

            foreach (var editor in ui.GetComponentsInChildren<BeachLayoutEditor>(true))
            {
                Settings(editor, soundscape);
            }

            foreach (var selectable in ui.GetComponentsInChildren<Selectable>(true))
            {
                if (!(selectable is Button) && !(selectable is Toggle)) continue;
                Wire(
                    selectable.GetComponent<BeachUIAudio>() ?? selectable.gameObject.AddComponent<BeachUIAudio>(),
                    "soundscape",
                    soundscape
                );
            }

            if (scene == battle)
            {
                Gameplay(ui);
            }

            foreach (var modal in ui.GetComponentsInChildren<BeachFullScreenModal>(true))
            {
                modal.Refresh();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        AssetDatabase.SaveAssets();
        return "海岸行动 / custom Android icons / health bars only / tuned typography / two scene-owned audio pools / audio sliders installed without Play Mode";
    }

    private static void ImportAudio()
    {
        foreach (var path in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioPath.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(path);
            bool music = path.EndsWith("Lobby.wav") || path.EndsWith("Combat.ogg");
            importer.forceToMono = !music;
            importer.loadInBackground = music;
            var sample = importer.defaultSampleSettings;
            sample.preloadAudioData = !music;
            sample.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            sample.compressionFormat = AudioCompressionFormat.Vorbis;
            sample.quality = music ? 0.8f : 0.75f;
            sample.sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate;
            importer.defaultSampleSettings = sample;
            importer.SetOverrideSampleSettings("Android", sample);
            importer.SaveAndReimport();
        }
    }

    private static void Brand()
    {
        const string path = "Assets/Branding/CoastalOperationsIcon.png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.mipmapEnabled = false;
        importer.alphaSource = TextureImporterAlphaSource.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 1024;
        importer.SaveAndReimport();
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        PlayerSettings.productName = "海岸行动";
        PlayerSettings.bundleVersion = "0.1.1";
        PlayerSettings.Android.bundleVersionCode = 2;
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { icon }, IconKind.Any);
        foreach (var kind in PlayerSettings.GetSupportedIconKindsForPlatform(BuildTargetGroup.Android))
        {
            var icons = PlayerSettings.GetPlatformIcons(BuildTargetGroup.Android, kind);
            foreach (var platformIcon in icons)
            {
                platformIcon.SetTextures(Enumerable.Repeat(icon, platformIcon.minLayerCount).ToArray());
            }

            PlayerSettings.SetPlatformIcons(BuildTargetGroup.Android, kind, icons);
        }
    }

    private static BeachAudio AudioRoot(Scene scene, bool lobby)
    {
        var root = scene.GetRootGameObjects().FirstOrDefault(r => r.GetComponent<BeachAudio>() != null);
        if (root == null)
        {
            root = new GameObject("Coastal Soundscape");
            SceneManager.MoveGameObjectToScene(root, scene);
        }

        var owner = root.GetComponent<BeachAudio>() ?? root.AddComponent<BeachAudio>();
        var music = Source(root.transform, "Music");
        music.clip = Clip(lobby ? "Lobby" : "Combat");
        music.loop = true;
        music.priority = 128;
        music.volume = 0.55f * 0.42f;
        var voices = Enumerable.Range(0, 12).Select(i => Source(root.transform, "Voice" + i)).ToArray();
        foreach (var voice in voices)
        {
            voice.priority = Array.IndexOf(voices, voice) < 2 ? 32 : 80;
            voice.minDistance = 4f;
            voice.maxDistance = 28f;
            voice.rolloffMode = AudioRolloffMode.Linear;
        }

        Wire(owner, "music", music);
        var so = new SerializedObject(owner);
        var pool = so.FindProperty("voices");
        pool.arraySize = voices.Length;
        so.FindProperty("musicEnabled").boolValue = true;
        for (int i = 0; i < voices.Length; i++)
        {
            pool.GetArrayElementAtIndex(i).objectReferenceValue = voices[i];
        }

        var cueNames = Enum.GetNames(typeof(BeachAudioCue));
        var sounds = so.FindProperty("sounds");
        sounds.arraySize = cueNames.Length;
        for (int i = 0; i < cueNames.Length; i++)
        {
            var sound = sounds.GetArrayElementAtIndex(i);
            sound.FindPropertyRelative("cue").enumValueIndex = i;
            sound.FindPropertyRelative("clip").objectReferenceValue = Clip(cueNames[i]);
            float gain = cueNames[i].StartsWith("Step") ? 0.14f : cueNames[i] == "UiClick" ? 0.22f : cueNames[i].StartsWith("Shot") ? 0.36f : 0.5f;
            if (cueNames[i] == "WorldHit")
            {
                gain = 0.15f;
            }

            if (cueNames[i] == "EnemyAttack")
            {
                gain = 0.24f;
            }

            sound.FindPropertyRelative("gain").floatValue = gain;
            sound.FindPropertyRelative("cooldown").floatValue = cueNames[i] == "Hit" ? 0.08f : cueNames[i] == "PlayerHurt" ? 0.18f : cueNames[i] == "EnemyDeath" ? 0.10f : cueNames[i] == "EnemyAttack" ? 0.06f : 0.025f;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        return owner;
    }

    private static AudioClip Clip(string name)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioPath + name + (name == "Lobby" ? ".wav" : ".ogg"));
        if (clip == null) throw new InvalidOperationException("Missing licensed audio " + name);
        return clip;
    }

    private static AudioSource Source(Transform parent, string name)
    {
        var child = parent.Find(name);
        if (child == null)
        {
            child = new GameObject(name).transform;
            child.SetParent(parent, false);
        }

        var source = child.GetComponent<AudioSource>();
        if (source == null)
        {
            source = child.gameObject.AddComponent<AudioSource>();
        }

        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        return source;
    }

    private static void Typography(GameObject owner)
    {
        foreach (var label in owner.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (label.GetComponentsInParent<Transform>(true).Any(t => t.GetComponent<BeachTouchControl>() != null || t.name == "PreviewArea" || t.name == "Dash" || t.name == "Nova"))
            {
                continue;
            }

            float size = label.fontSize;
            if (label.name == "AmmoValue")
            {
                size = 32f;
            }
            else if (size >= 70f)
            {
                size *= 0.95f;
            }
            else if (size >= 40f)
            {
                size *= 0.90f;
            }
            else if (size >= 30f)
            {
                size *= 0.94f;
            }
            else if (size >= 26f)
            {
                size *= 0.96f;
            }

            Type(label, Mathf.Round(size));
        }
    }

    private static void Gameplay(GameObject ui)
    {
        var hud = ui.transform.Find("SafeArea/GameplayHUD");
        var backdrop = (RectTransform)hud.Find("WaveBackdrop");
        backdrop.sizeDelta = new Vector2(backdrop.sizeDelta.x, 66);
        backdrop.anchoredPosition = new Vector2(backdrop.anchoredPosition.x, -43);
        var wave = hud.Find("Wave").GetComponent<TextMeshProUGUI>();
        var encounter = hud.Find("Encounter").GetComponent<TextMeshProUGUI>();
        Type(wave, 24);
        Type(encounter, 25);
        wave.rectTransform.sizeDelta = new Vector2(wave.rectTransform.sizeDelta.x, 29);
        wave.rectTransform.anchoredPosition = new Vector2(wave.rectTransform.anchoredPosition.x, -26);
        encounter.rectTransform.sizeDelta = new Vector2(encounter.rectTransform.sizeDelta.x, 32);
        encounter.rectTransform.anchoredPosition = new Vector2(encounter.rectTransform.anchoredPosition.x, -59);
        var boss = hud.Find("BossHUD");
        HideName(boss);
        ((RectTransform)boss).sizeDelta = new Vector2(230, 18);
        Region(boss.Find("Track"), 0.02f, 0.16f, 0.98f, 0.84f);
        var bars = ui.GetComponentInChildren<BeachEnemyBars>(true);
        var template = (RectTransform)new SerializedObject(bars).FindProperty("template").objectReferenceValue;
        HideName(template);
        template.sizeDelta = new Vector2(template.sizeDelta.x, 16);
        Region(template.Find("Track"), 0.02f, 0.12f, 0.98f, 0.88f);
        var escort = hud.Find("EscortHUD/Title");
        if (escort != null)
        {
            Type(escort.GetComponent<TextMeshProUGUI>(), 22);
        }
    }

    private static void HideName(Transform root)
    {
        var title = root.Find("Title");
        if (title != null)
        {
            title.gameObject.SetActive(false);
        }
    }

    private static void Settings(BeachLayoutEditor editor, BeachAudio soundscape)
    {
        Wire(editor, "soundscape", soundscape);
        var prefs = editor.transform.Find("Sensitivity");
        Region(prefs, 0.20f, 0.16f, 0.81f, 0.72f);
        Region(prefs.Find("Summary"), 0.04f, 0.86f, 0.96f, 0.98f);
        var music = CopySlider(prefs, "musicSlider");
        var effects = CopySlider(prefs, "effectsSlider");
        var musicLabel = CopyTitle(prefs, "musicSliderTitle", "音乐 55%");
        var effectsLabel = CopyTitle(prefs, "effectsSliderTitle", "音效 80%");
        string[] fields = { "mouseSlider", "touchSlider", "aimSlider", "musicSlider", "effectsSlider" };
        for (int i = 0; i < fields.Length; i++)
        {
            float y = 0.72f - i * 0.13f;
            Region(prefs.Find(fields[i] + "Title"), 0.04f, y, 0.30f, y + 0.10f);
            Type(prefs.Find(fields[i] + "Title").GetComponent<TextMeshProUGUI>(), 28);
            Region(prefs.Find(fields[i]), 0.35f, y, 0.94f, y + 0.10f);
            var hit = prefs.Find(fields[i]).GetComponent<BeachTouchHitArea>();
            if (hit != null)
            {
                hit.Refresh();
            }
        }

        Region(prefs.Find("InvertY"), 0.035f, 0.04f, 0.485f, 0.15f);
        Region(prefs.Find("DualFire"), 0.515f, 0.04f, 0.965f, 0.15f);
        Wire(editor, "musicSlider", music);
        Wire(editor, "effectsSlider", effects);
        Wire(editor, "musicLabel", musicLabel);
        Wire(editor, "effectsLabel", effectsLabel);
        editor.transform.Find("PreferencesTab").GetComponentInChildren<TextMeshProUGUI>(true).text = "操作 / 声音";
    }

    private static Slider CopySlider(Transform parent, string name)
    {
        var child = parent.Find(name);
        var slider = child != null ? child.GetComponent<Slider>() : UnityEngine.Object.Instantiate(parent.Find("mouseSlider").GetComponent<Slider>(), parent);
        slider.name = name;
        slider.onValueChanged = new Slider.SliderEvent();
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.wholeNumbers = false;
        slider.SetValueWithoutNotify(name == "musicSlider" ? 0.55f : 0.8f);
        return slider;
    }

    private static TextMeshProUGUI CopyTitle(Transform parent, string name, string text)
    {
        var child = parent.Find(name);
        var label = child != null ? child.GetComponent<TextMeshProUGUI>() : UnityEngine.Object.Instantiate(parent.Find("mouseSliderTitle").GetComponent<TextMeshProUGUI>(), parent);
        label.name = name;
        label.text = text;
        return label;
    }

    private static void Wire(UnityEngine.Object owner, string field, UnityEngine.Object value)
    {
        var so = new SerializedObject(owner);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Type(TextMeshProUGUI label, float size)
    {
        label.enableAutoSizing = false;
        label.fontSize = label.fontSizeMin = label.fontSizeMax = size;
        label.raycastTarget = false;
    }

    private static void Region(Transform target, float x0, float y0, float x1, float y1)
    {
        if (target == null) return;
        var r = (RectTransform)target;
        r.anchorMin = new Vector2(x0, y0);
        r.anchorMax = new Vector2(x1, y1);
        r.offsetMin = r.offsetMax = Vector2.zero;
    }
}
