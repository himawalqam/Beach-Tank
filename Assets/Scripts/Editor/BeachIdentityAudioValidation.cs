using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class BeachIdentityAudioValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private sealed class Memory : IBeachStorage
    {
        public string data;
        public bool fail;

        public bool TryRead(string key, out string value)
        {
            value = key == BeachProfileRepository.Key ? data : null;
            return true;
        }

        public bool TryWrite(string key, string value)
        {
            if (fail) return false;
            if (key == BeachProfileRepository.Key)
            {
                data = value;
            }

            return true;
        }
    }

    [Serializable]
    private sealed class Envelope
    {
        public int version = 2;
        public string data;
        public string checksum;
    }

    public static string Run()
    {
        return BeachValidationStorageScope.Run(() =>
        {
            int count = 0;
            Action<bool, string> check = (pass, message) =>
            {
                count++;
                if (!pass) throw new InvalidOperationException(message);
            };
            check(!EditorApplication.isPlayingOrWillChangePlaymode, "Never enter Play Mode");
            check(PlayerSettings.productName == "海岸行动", "App label");
            check(
                PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android) == "com.beach.operations",
                "Existing Android installation identity preserved"
            );
            foreach (var kind in PlayerSettings.GetSupportedIconKindsForPlatform(BuildTargetGroup.Android))
            {
                foreach (var icon in PlayerSettings.GetPlatformIcons(BuildTargetGroup.Android, kind))
                {
                    check(
                        icon.GetTextures().Length >= icon.minLayerCount && icon.GetTextures().All(t => t != null && AssetDatabase.GetAssetPath(t) == "Assets/Branding/CoastalOperationsIcon.png"),
                        "All legacy, round, adaptive density icons assigned"
                    );
                }
            }

            foreach (var scene in new[] {
                SceneManager.GetSceneByPath(BeachHubSetup.HubPath),
                SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity")
            })
            {
                var owners = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachAudio>(true)).ToArray();
                check(owners.Length == 1, "One soundscape per scene");
                var audio = owners[0];
                var so = new SerializedObject(audio);
                var music = (AudioSource)so.FindProperty("music").objectReferenceValue;
                check(music != null && music.clip != null && music.loop && !music.playOnAwake, "Looped, controlled background source");
                check(
                    music.clip.length > 10f && music.clip.loadType == AudioClipLoadType.Streaming,
                    "Music is streaming and has real audio data"
                );
                var voices = so.FindProperty("voices");
                check(voices.arraySize == 12, "Bounded twelve-voice pool");
                for (int i = 0; i < voices.arraySize; i++)
                {
                    check(voices.GetArrayElementAtIndex(i).objectReferenceValue is AudioSource, "All pooled voices bound");
                }

                var sounds = so.FindProperty("sounds");
                check(sounds.arraySize == Enum.GetValues(typeof(BeachAudioCue)).Length, "Every cue authored");
                var unique = new HashSet<int>();
                for (int i = 0; i < sounds.arraySize; i++)
                {
                    var sound = sounds.GetArrayElementAtIndex(i);
                    var clip = (AudioClip)sound.FindPropertyRelative("clip").objectReferenceValue;
                    check(unique.Add(sound.FindPropertyRelative("cue").enumValueIndex), "No duplicate cue");
                    check(clip != null && clip.samples > 0 && clip.length > 0, "Cue has real audio samples");
                    var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
                    check(
                        importer.forceToMono && importer.GetOverrideSampleSettings("Android").loadType == AudioClipLoadType.DecompressOnLoad,
                        "Android mono low-latency sound effects"
                    );
                }

                var ui = scene.GetRootGameObjects().Single(r => scene.name == "BeachMainMenu" ? r.GetComponent<BeachMainMenu>() != null : r.GetComponent<BeachRunUI>() != null);
                UnityEngine.Object controller = scene.name == "BeachMainMenu" ? (UnityEngine.Object)ui.GetComponent<BeachMainMenu>() : scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunController>(true)).Single();
                check(
                    new SerializedObject(controller).FindProperty("soundscape").objectReferenceValue == audio,
                    "Controller binds the scene audio"
                );
                foreach (var button in ui.GetComponentsInChildren<Button>(true))
                {
                    var feedback = button.GetComponent<BeachUIAudio>();
                    check(
                        feedback != null && new SerializedObject(feedback).FindProperty("soundscape").objectReferenceValue == audio,
                        "Every button has click feedback"
                    );
                }

                foreach (var settings in ui.GetComponentsInChildren<BeachLayoutEditor>(true))
                {
                    Settings(settings, audio, check);
                }

                check(
                    scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AudioListener>(true)).Count(l => l.enabled && l.gameObject.activeInHierarchy) == 1,
                    "One active audio listener"
                );
                foreach (var cue in (BeachAudioCue[])Enum.GetValues(typeof(BeachAudioCue)))
                {
                    audio.Play(cue);
                }

                check(
                    !music.isPlaying && audio.GetComponentsInChildren<AudioSource>().All(a => !a.isPlaying),
                    "Edit Mode never plays audio"
                );
            }

            var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
            var bars = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachEnemyBars>(true)).Single();
            var template = (RectTransform)new SerializedObject(bars).FindProperty("template").objectReferenceValue;
            check(!template.Find("Title").gameObject.activeSelf, "Enemy label disabled in source template");
            var barClone = UnityEngine.Object.Instantiate(template);
            try
            {
                check(!barClone.Find("Title").gameObject.activeSelf, "Pooled bar clones inherit health-only presentation");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(barClone.gameObject);
            }

            var view = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachRunUI>(true)).Single();
            check(
                !((TextMeshProUGUI)new SerializedObject(view).FindProperty("bossTitle").objectReferenceValue).gameObject.activeSelf,
                "Boss name also hidden"
            );
            var oldData = System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(new BeachProfile()), ",\"(?:musicVolume|effectsVolume)\":[^,}]+", "");
            check(!oldData.Contains("musicVolume") && !oldData.Contains("effectsVolume"), "Legacy fixture contains no audio fields");
            uint h = 2166136261;
            foreach (char c in oldData)
            {
                h ^= c;
                h = unchecked(h * 16777619);
            }

            BeachProfile decoded;
            bool future;
            check(
                BeachProfileRepository.Decode(
                    JsonUtility.ToJson(new Envelope { data = oldData, checksum = h.ToString(System.Globalization.CultureInfo.InvariantCulture) }),
                    out decoded,
                    out future
                ),
                "Old profile without audio fields loads"
            );
            check(
                Mathf.Abs(decoded.musicVolume - 0.55f) < 0.001f && Mathf.Abs(decoded.effectsVolume - 0.8f) < 0.001f,
                "Old saves receive audible defaults"
            );
            foreach (float invalid in new[] { -1f, 2f, float.NaN, float.PositiveInfinity })
            {
                check(
                    !BeachProfileRepository.Decode(
                        BeachProfileRepository.Encode(new BeachProfile { musicVolume = invalid }),
                        out decoded,
                        out future
                    ),
                    "Invalid volume rejected"
                );
            }

            check(
                BeachProfileRepository.Decode(
                    BeachProfileRepository.Encode(new BeachProfile { musicVolume = 0, effectsVolume = 0 }),
                    out decoded,
                    out future
                ),
                "Mute persists as a valid profile"
            );
            return count + " identity / audio / health-only / volume save-cancel-failure checks passed in Edit Mode";
        });
    }

    private static void Settings(BeachLayoutEditor source, BeachAudio audio, Action<bool, string> check)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        GameObject root = null;
        float originalMusic = audio.MusicVolume;
        float originalEffects = audio.EffectsVolume;
        var repositoryField = typeof(BeachProfileStore).GetField("repository", BindingFlags.NonPublic | BindingFlags.Static);
        var oldRepository = repositoryField.GetValue(null);
        try
        {
            root = UnityEngine.Object.Instantiate(source.gameObject);
            SceneManager.MoveGameObjectToScene(root, scene);
            var editor = root.GetComponent<BeachLayoutEditor>();
            var rect = (RectTransform)root.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(1800, 900);
            var memory = new Memory {
                data = BeachProfileRepository.Encode(new BeachProfile())
            };
            var repo = new BeachProfileRepository(memory);
            var profile = repo.Load();
            repositoryField.SetValue(null, repo);
            editor.Open(profile);
            var so = new SerializedObject(editor);
            var music = (Slider)so.FindProperty("musicSlider").objectReferenceValue;
            var effects = (Slider)so.FindProperty("effectsSlider").objectReferenceValue;
            check(
                music != null && effects != null && music.minValue == 0 && effects.maxValue == 1,
                "Both audio sliders bound with mute available"
            );
            music.value = 0.21f;
            effects.value = 0.43f;
            check(
                Mathf.Abs(audio.MusicVolume - 0.21f) < 0.001f && Mathf.Abs(audio.EffectsVolume - 0.43f) < 0.001f,
                "Draft volume previews immediately"
            );
            editor.Close();
            check(Mathf.Abs(audio.MusicVolume - 0.55f) < 0.001f && profile.musicVolume == 0.55f, "Cancel restores applied volume");
            editor.Open(profile);
            music.value = 0.31f;
            effects.value = 0.62f;
            ((Button)so.FindProperty("saveButton").objectReferenceValue).onClick.Invoke();
            var saved = repo.Load();
            check(
                Mathf.Abs(saved.musicVolume - 0.31f) < 0.001f && Mathf.Abs(saved.effectsVolume - 0.62f) < 0.001f,
                "Both volume values survive save and reload: " + saved.musicVolume + " / " + saved.effectsVolume + " profile=" + JsonUtility.ToJson(profile) + " status=" + repo.Status + " bound=" + typeof(BeachLayoutEditor).GetField("bound", Hidden).GetValue(editor)
            );
            memory.fail = true;
            editor.Open(profile);
            music.value = 0.9f;
            ((Button)so.FindProperty("saveButton").objectReferenceValue).onClick.Invoke();
            check(
                editor.IsOpen && Mathf.Abs(profile.musicVolume - 0.31f) < 0.001f && Mathf.Abs(audio.MusicVolume - 0.31f) < 0.001f,
                "Failed save restores original applied volume"
            );
        }
        finally
        {
            if (root != null)
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            EditorSceneManager.CloseScene(scene, true);
            audio.SetVolumes(originalMusic, originalEffects);
            repositoryField.SetValue(null, oldRepository);
        }
    }
}
