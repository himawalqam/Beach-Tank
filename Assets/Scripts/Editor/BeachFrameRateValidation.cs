using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Versioned preferences, actual button callbacks, native URP clones and four-size settings previews.
/// </summary>
public static class BeachFrameRateValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Folder = "Docs/Testing/FrameRate-20261016";

    private static T Get<T>(object owner, string field) => (T)owner.GetType().GetField(field, Hidden).GetValue(owner);

    private static void Set(object owner, string field, object value) => owner.GetType().GetField(field, Hidden).SetValue(owner, value);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        Directory.CreateDirectory(Folder);
        var log = new List<string>();
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            log.Add("PASS " + name);
        };
        var original = SceneManager.GetActiveScene();
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !battle.isLoaded;
        string[] keys = {
            BeachProfileRepository.Key,
            BeachProfileRepository.BackupKey,
            BeachSaveRepository.Key,
            BeachSaveRepository.BackupKey
        };
        var saved = keys.Select(k => PlayerPrefs.GetString(k, "<missing>")).ToArray();
        var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        int frameTarget = Application.targetFrameRate;
        int sync = QualitySettings.vSyncCount;
        float fixedStep = Time.fixedDeltaTime;
        float timeScale = Time.timeScale;
        try
        {
            using (new BeachValidationStorageScope())
            {
                if (opened)
                {
                    battle = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
                }

                ValidateProfiles(check);
                ValidateRendering(check);
                foreach (bool hub in new[] { true, false })
                {
                    using (var f = new BeachPhoneUIValidation.Fixture(hub))
                    {
                        var editor = f.Root.GetComponentInChildren<BeachLayoutEditor>(true);
                        Set(editor, "soundscape", null);
                        var buttons = Get<Button[]>(editor, "frameRateButtons");
                        check(buttons.Length == 3 && buttons.All(b => b != null), "Three authored frame buttons are wired " + hub);
                        var memory = new BeachEconomyValidation.Memory();
                        var repo = new BeachProfileRepository(memory);
                        repo.Load();
                        typeof(BeachProfileStore).GetField("repository", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, repo);
                        var profile = new BeachProfile {
                            targetFrameRate = 60,
                            unlockedChapter = 13,
                            touchSensitivity = 1.4f,
                            musicVolume = 0.42f,
                            dualFire = true
                        };
                        check(repo.Save(profile), "Seed isolated settings save " + hub);
                        int callbacks = 0;
                        editor.Open(profile, p => callbacks++);
                        editor.ShowPreferences(true);
                        buttons[2].onClick.Invoke();
                        check(
                            profile.targetFrameRate == 60 && Get<int>(editor, "draftFrameRate") == 120,
                            "Picking a frame target edits only the draft " + hub
                        );
                        memory.FailWrite = true;
                        Get<Button>(editor, "saveButton").onClick.Invoke();
                        memory.FailWrite = false;
                        check(
                            editor.IsOpen && profile.targetFrameRate == 60 && callbacks == 0 && repo.Load().targetFrameRate == 60,
                            "Failed save keeps original frame target and does not apply " + hub
                        );
                        Get<Button>(editor, "saveButton").onClick.Invoke();
                        check(
                            !editor.IsOpen && profile.targetFrameRate == 120 && callbacks == 1 && repo.Load().targetFrameRate == 120,
                            "Successful real Save callback persists and applies selected target once " + hub
                        );
                        check(
                            profile.unlockedChapter == 13 && profile.touchSensitivity == 1.4f && profile.musicVolume == 0.42f && profile.dualFire,
                            "Frame save preserves progress, sensitivity, sound and dual fire " + hub
                        );
                        editor.Open(profile);
                        editor.ShowPreferences(true);
                        buttons[1].onClick.Invoke();
                        Get<Button>(editor, "cancelButton").onClick.Invoke();
                        check(
                            profile.targetFrameRate == 120 && repo.Load().targetFrameRate == 120,
                            "Cancel discards a different frame target " + hub
                        );
                        editor.Open(profile);
                        editor.ShowPreferences(true);
                        Get<Button>(editor, "resetButton").onClick.Invoke();
                        check(
                            Get<int>(editor, "draftFrameRate") == 60 && profile.targetFrameRate == 120,
                            "Restore defaults previews 60 FPS without changing saved selection " + hub
                        );
                        editor.Close();
                        foreach (var size in new[] {
                            new Vector2Int(960, 540),
                            new Vector2Int(1600, 900),
                            new Vector2Int(2400, 1080),
                            new Vector2Int(1440, 1080)
                        })
                        {
                            f.Resize(size.x, size.y, new Rect(24, 12, size.x - 60, size.y - 12));
                            editor.Open(profile);
                            editor.ShowPreferences(true);
                            f.Layout();
                            for (int i = 0; i < 3; i++)
                            {
                                buttons[i].onClick.Invoke();
                                f.Layout();
                                var rect = f.Pixels((RectTransform)buttons[i].transform);
                                check(
                                    rect.width >= 44f && rect.height >= 44f,
                                    "Frame buttons have phone-sized touch artwork " + hub + " " + size + " " + i
                                );
                                f.Camera.Render();
                                var point = rect.center;
                                var hit = f.Raycast(point);
                                if (hit == null || hit.transform != buttons[i].transform && !hit.transform.IsChildOf(buttons[i].transform))
                                {
                                    Capture(f, "Raycast-Diagnostic.png");
                                }

                                check(
                                    hit != null && (hit.transform == buttons[i].transform || hit.transform.IsChildOf(buttons[i].transform)),
                                    "Native raycaster reaches the intended FPS button " + hub + " " + size + " " + i + " actual=" + (hit != null ? hit.name : "none") + " rect=" + rect
                                );
                                foreach (var label in editor.transform.Find("Sensitivity").GetComponentsInChildren<TextMeshProUGUI>())
                                {
                                    label.ForceMeshUpdate();
                                    check(!label.isTextOverflowing, "Settings text fits " + hub + " " + size + " " + i + " " + label.name);
                                }
                            }

                            var preference = f.Pixels((RectTransform)editor.transform.Find("Sensitivity"));
                            var toolbar = f.Pixels((RectTransform)editor.transform.Find("Toolbar"));
                            check(!preference.Overlaps(toolbar), "Preferences do not overlap Save/Cancel toolbar " + hub + " " + size);
                            Capture(f, (hub ? "Home" : "Battle") + "-" + size.x + "x" + size.y + ".png");
                            editor.Close();
                        }
                    }
                }
            }

            check(
                saved.SequenceEqual(keys.Select(k => PlayerPrefs.GetString(k, "<missing>"))),
                "All real wallet and settings save snapshots remain unchanged"
            );
            BeachPerformance.ApplySettings(new BeachProfile { targetFrameRate = 120 });
            check(
                Application.targetFrameRate == frameTarget && QualitySettings.vSyncCount == sync && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == pipeline,
                "Editor remains on original frame target and shared pipeline"
            );
            check(
                Time.fixedDeltaTime == fixedStep && Time.timeScale == timeScale,
                "Frame selection leaves physics step and world speed unchanged"
            );
            check(!EditorApplication.isPlaying, "No Play Mode entered");
            string report = log.Count + " frame-rate settings checks passed in Edit Mode\n" + string.Join("\n", log);
            File.WriteAllText(Folder + "/Validation.txt", report);
            return report.Split('\n')[0];
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            if (opened)
            {
                EditorSceneManager.CloseScene(battle, true);
            }
        }
    }

    private static void ValidateProfiles(Action<bool, string> check)
    {
        foreach (int rate in new[] { 60, 90, 120 })
        {
            var profile = new BeachProfile {
                targetFrameRate = rate,
                unlockedChapter = 18,
                touchSensitivity = 1.35f,
                selectedCharacter = BeachCharacterCatalog.DefaultId
            };
            profile.controls.Add(new BeachControlPose { id = "Fire", x = 0.87f, y = 0.2f, scale = 1.15f });
            BeachProfile decoded;
            bool future;
            check(
                BeachProfileRepository.Decode(BeachProfileRepository.Encode(profile), out decoded, out future) && decoded.targetFrameRate == rate && decoded.FindControl("Fire").scale == 1.15f && decoded.unlockedChapter == 18,
                "Frame preference roundtrip preserves existing layout and chapter " + rate
            );
        }

        string current = BeachProfileRepository.Encode(new BeachProfile { unlockedChapter = 12, touchSensitivity = 1.7f });
        var envelope = JsonUtility.FromJson<Envelope>(current);
        envelope.version = 5;
        envelope.data = envelope.data.Replace(",\"targetFrameRate\":60", "");
        envelope.checksum = (string)typeof(BeachProfileRepository).GetMethod("Hash", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { envelope.data });
        BeachProfile old;
        bool isFuture;
        check(
            BeachProfileRepository.Decode(JsonUtility.ToJson(envelope), out old, out isFuture) && old.targetFrameRate == 60 && old.unlockedChapter == 12 && old.touchSensitivity == 1.7f,
            "Existing v5 settings migrate to 60 FPS without losing progress"
        );
        foreach (int invalid in new[] { 0, 30, 144, -1 })
        {
            check(
                !BeachProfileRepository.Decode(
                    BeachProfileRepository.Encode(new BeachProfile { targetFrameRate = invalid }),
                    out old,
                    out isFuture
                ),
                "Unsupported persisted target is rejected " + invalid
            );
        }

        envelope.version = 7;
        check(
            !BeachProfileRepository.Decode(JsonUtility.ToJson(envelope), out old, out isFuture) && isFuture,
            "Future profile remains protected"
        );
    }

    [Serializable]
    private sealed class Envelope
    {
        public int version;
        public string data;
        public string checksum;
    }

    private static void ValidateRendering(Action<bool, string> check)
    {
        const string path = "Assets/Settings/URP-Balanced.asset";
        var before = File.ReadAllBytes(path);
        var source = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
        var clone = UnityEngine.Object.Instantiate(source);
        var light = new GameObject("Native shadow test").AddComponent<Light>();
        light.shadows = LightShadows.Soft;
        try
        {
            foreach (int rate in new[] { 60, 90, 120, 60 })
            {
                BeachPerformance.ConfigureMobilePipeline(clone, source, rate);
                light.shadows = BeachPerformance.ShadowsFor(rate, LightShadows.Soft);
                check(
                    Mathf.Approximately(clone.renderScale, source.renderScale * BeachPerformance.RenderScaleFor(rate)) && clone.shadowDistance == Mathf.Min(source.shadowDistance, BeachPerformance.ShadowDistanceFor(rate)),
                    "Native runtime URP clone applies rendering budget " + rate
                );
                check(
                    light.shadows == (rate == 60 ? LightShadows.Soft : LightShadows.Hard) && BeachPerformance.ShadowsFor(rate, LightShadows.None) == LightShadows.None,
                    "High FPS uses hard shadows and standard restores soft shadows " + rate
                );
                check(
                    clone.supportsHDR == source.supportsHDR && clone.msaaSampleCount == source.msaaSampleCount,
                    "Rendering profile preserves HDR and existing antialiasing " + rate
                );
            }

            check(before.SequenceEqual(File.ReadAllBytes(path)), "Shared source pipeline asset is unchanged");
            check(
                BeachAndroidRefreshRate.Matches(89.999f, 90) && BeachAndroidRefreshRate.Matches(120, 60) && !BeachAndroidRefreshRate.Matches(120, 90) && !BeachAndroidRefreshRate.Matches(60, 120),
                "Android mode filter handles fractional Hz, integer multiples and unsupported frame targets"
            );
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(clone);
            UnityEngine.Object.DestroyImmediate(light.gameObject);
        }
    }

    private static void Capture(BeachPhoneUIValidation.Fixture f, string name)
    {
        f.Camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = f.Texture;
        var image = new Texture2D(f.Texture.width, f.Texture.height, TextureFormat.RGB24, false);
        try
        {
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Folder + "/" + name, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
