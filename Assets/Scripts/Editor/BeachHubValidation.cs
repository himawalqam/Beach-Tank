using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public static class BeachHubValidation
{
    private sealed class Memory : IBeachStorage
    {
        public readonly Dictionary<string, string> values = new Dictionary<string, string>();
        public bool failRead;
        public bool failWrite;

        public bool TryRead(string key, out string value)
        {
            values.TryGetValue(key, out value);
            return !failRead;
        }

        public bool TryWrite(string key, string value)
        {
            if (failWrite) return false;
            values[key] = value;
            return true;
        }
    }

    [MenuItem("Tools/Beach Game/Validate Hub Boss and Layout (No Play Mode)")]
    public static void Menu() => Debug.Log(Run());

    public static string Run()
    {
        return BeachValidationStorageScope.Run(RunIsolated);
    }

    private static string RunIsolated()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        var original = SceneManager.GetActiveScene();
        var battle = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !battle.isLoaded;
        if (opened)
        {
            battle = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        }

        SceneManager.SetActiveScene(battle);
        try
        {
            return RunLoaded();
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

    private static string RunLoaded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        int count = 0;
        Action<bool, string> check = (value, name) =>
        {
            if (!value) throw new InvalidOperationException("Hub check: " + name);
            count++;
        };
        var run = new BeachRunModel();
        for (int chapter = 1; chapter <= BeachChapterCatalog.ChapterCount; chapter++)
        {
            BeachChapterDefinition definition = BeachChapterCatalog.Get(chapter);
            run.Begin(chapter);
            check(run.Chapter == chapter && run.BossTier == 0, "Chapter starts normally");
            run.ClearWave();
            check(
                run.SkipUpgrade() && run.Level(BeachUpgrade.Damage) == 0 && !run.SkipUpgrade(),
                "Skipping gives no free power and advances once"
            );
            run.ClearWave();
            run.SkipUpgrade();
            check(
                run.BossTier == definition.BossTier && run.WaterCount == definition.WaterCount(3) && run.LandCount == definition.LandCount(3),
                "Chapter encounter and Boss configuration"
            );
            check(run.ClearWave() == 20 && run.Phase == BeachRunPhase.Victory && run.ClearWave() == 0, "Boss clear finalizes once");
        }

        run.Begin(999);
        check(run.Chapter == BeachChapterCatalog.ChapterCount, "Invalid chapter clamped");
        check(BeachBossController.PulseHits(Vector3.zero, Vector3.zero, 4.5f), "Pulse hits locked ground target");
        check(!BeachBossController.PulseHits(Vector3.right * 5, Vector3.zero, 4.5f), "Walking outside warning evades pulse");
        check(!BeachBossController.PulseHits(Vector3.up * 1.5f, Vector3.zero, 4.5f), "Jumping clear evades pulse");
        var profile = new BeachProfile();
        profile.CompleteChapter(1);
        profile.CompleteChapter(1);
        check(profile.unlockedChapter == 2, "Chapter progress doesn't duplicate");
        profile.CompleteChapter(BeachChapterCatalog.ChapterCount);
        check(profile.unlockedChapter == BeachChapterCatalog.ChapterCount, "Final chapter cap");
        var owned = new BeachProgress();
        check(owned.GrantCharacter(1) && !owned.GrantCharacter(1), "Character unlock once");
        profile.selectedCharacter = "summer";
        profile.controls.Add(new BeachControlPose { id = "Fire", x = 0.8f, y = 0.2f, scale = 1.3f });
        var memory = new Memory();
        var repo = new BeachProfileRepository(memory);
        repo.Load();
        check(repo.Save(profile), "Fresh profile save");
        string first = memory.values[BeachProfileRepository.Key];
        profile.controls[0].scale = 1.4f;
        check(repo.Save(profile) && memory.values[BeachProfileRepository.BackupKey] == first, "Profile backup before overwrite");
        var loaded = new BeachProfileRepository(memory).Load();
        check(
            loaded.unlockedChapter == BeachChapterCatalog.ChapterCount && loaded.selectedCharacter == "summer" && loaded.FindControl("Fire").scale == 1.4f,
            "Complete profile round trip"
        );
        check(!memory.values.ContainsKey(BeachSaveRepository.Key), "Existing wallet namespace untouched");
        memory.values[BeachProfileRepository.Key] = "broken";
        repo = new BeachProfileRepository(memory);
        loaded = repo.Load();
        check(loaded.FindControl("Fire").scale == 1.3f && repo.Status.Contains("恢复"), "Corrupt profile backup recovery");
        memory.failWrite = true;
        check(!repo.Save(loaded) && repo.Status.Contains("未保存"), "Storage failure visible");
        memory.failWrite = false;
        memory.values[BeachProfileRepository.Key] = "{\"version\":4}";
        repo = new BeachProfileRepository(memory);
        repo.Load();
        check(!repo.Save(profile) && memory.values[BeachProfileRepository.Key] == "{\"version\":4}", "Future profile never overwritten");
        memory.failRead = true;
        repo = new BeachProfileRepository(memory);
        repo.Load();
        check(!repo.Save(profile), "Unreadable storage preserved");
        BeachProfile decoded;
        bool future;
        profile.controls[0].scale = float.NaN;
        check(
            !BeachProfileRepository.Decode(BeachProfileRepository.Encode(profile), out decoded, out future),
            "Invalid saved scale rejected"
        );
        var ad = new BeachAdGate();
        int granted = 0;
        int pending = ad.Begin(w =>
        {
            if (w)
            {
                granted++;
            }
        });
        check(granted == 0, "Ad opening doesn't grant");
        ad.Cancel();
        check(!ad.Complete(pending, true) && granted == 0, "Skip rejects late ad callback");
        pending = ad.Begin(w =>
        {
            if (w)
            {
                granted++;
            }
        });
        check(ad.Complete(pending, true) && !ad.Complete(pending, true) && granted == 1, "Completion exact once");
        var defaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(BeachHubSetup.DefaultsPath);
        check(
            defaults != null && defaults.poses.Length == 10 && defaults.sizes.Length == 10,
            "Ten stable control slots including optional left fire"
        );
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        check(
            catalog != null && catalog.characters.Length == 6 && catalog.characters[0].Available && catalog.characters[1].Available,
            "Three downloaded compatible characters are actually available"
        );
        check(!BeachCharacterBinding.Compatible(null), "Unavailable art still cannot be unlocked");
        check(
            EditorBuildSettings.scenes.Length >= 2 && EditorBuildSettings.scenes[0].path == BeachHubSetup.HubPath && EditorBuildSettings.scenes[1].path == "Assets/Scenes/SampleScene.unity",
            "Independent startup scene order"
        );
        var original = SceneManager.GetActiveScene();
        Scene hub = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        bool opened = !hub.isLoaded;
        if (opened)
        {
            hub = EditorSceneManager.OpenScene(BeachHubSetup.HubPath, OpenSceneMode.Additive);
        }

        try
        {
            int systems = 0;
            int owners = 0;
            int missing = 0;
            foreach (var root in hub.GetRootGameObjects())
            {
                systems += root.GetComponentsInChildren<EventSystem>(true).Length;
                owners += root.GetComponentsInChildren<BeachMainMenu>(true).Length;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    missing += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                }
            }

            check(systems == 1 && owners == 1 && missing == 0, "Hub components and single EventSystem");
            BeachMainMenu main = null;
            foreach (var root in hub.GetRootGameObjects())
            {
                if (root.GetComponent<BeachMainMenu>() != null)
                {
                    main = root.GetComponent<BeachMainMenu>();
                }
            }

            var so = new SerializedObject(main);
            foreach (string name in new[] {
                "characters",
                "ads",
                "layoutEditor",
                "startButton",
                "layoutButton",
                "charactersButton",
                "unlockCharacter",
                "skipAd",
                "simulateAd",
                "weaponReward"
            })
            {
                check(so.FindProperty(name).objectReferenceValue != null, "Wired lobby " + name);
            }

            var editor = (BeachLayoutEditor)so.FindProperty("layoutEditor").objectReferenceValue;
            check(
                editor.GetComponentsInChildren<BeachControlDrag>(true).Length == 10 && editor.GetComponentsInChildren<BeachTouchControl>(true).Length == 0,
                "Preview drag cannot shoot or move player"
            );
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
            foreach (var text in main.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                string clean = System.Text.RegularExpressions.Regex.Replace(text.text, "<[^>]+>", "");
                foreach (char c in clean)
                {
                    if (!char.IsWhiteSpace(c))
                    {
                        check(font.HasCharacter(c), "Font glyph " + c);
                    }
                }
            }

            check(
                BeachCharacterBinding.Compatible(UnityEngine.Object.FindObjectOfType<PlayerController>().gameObject),
                "Current player satisfies future-character contract"
            );
            var temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var storeField = typeof(BeachProfileStore).GetField("repository", BindingFlags.Static | BindingFlags.NonPublic);
            var originalStore = storeField.GetValue(null);
            try
            {
                SceneManager.SetActiveScene(temp);
                var clone = UnityEngine.Object.Instantiate(main.gameObject);
                var layout = clone.GetComponentInChildren<BeachLayoutEditor>(true);
                var synthetic = new BeachProfile();
                var layoutStorage = new Memory();
                var layoutRepo = new BeachProfileRepository(layoutStorage);
                layoutRepo.Load();
                storeField.SetValue(null, layoutRepo);
                layout.Open(synthetic);
                Canvas.ForceUpdateCanvases();
                var layoutSettings = new SerializedObject(layout);
                var preview = (RectTransform)layoutSettings.FindProperty("previewArea").objectReferenceValue;
                var fire = (RectTransform)layoutSettings.FindProperty("previews").GetArrayElementAtIndex(1).objectReferenceValue;
                Vector3 point = preview.TransformPoint(new Vector3(
                    preview.rect.xMin + preview.rect.width * 0.52f,
                    preview.rect.yMin + preview.rect.height * 0.42f
                ));
                fire.GetComponent<BeachControlDrag>().OnDrag(new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, point), button = PointerEventData.InputButton.Left });
                ((UnityEngine.UI.Slider)layoutSettings.FindProperty("sizeSlider").objectReferenceValue).value = 1.6f;
                ((UnityEngine.UI.Button)layoutSettings.FindProperty("saveButton").objectReferenceValue).onClick.Invoke();
                var saved = new BeachProfileRepository(layoutStorage).Load().FindControl("Fire");
                check(
                    saved != null && Mathf.Abs(saved.x - 0.52f) < 0.001f && Mathf.Abs(saved.y - 0.42f) < 0.001f && saved.scale == 1.6f,
                    "Real drag/slider/save controls round trip"
                );
                layout.Open(synthetic);
                ((UnityEngine.UI.Slider)layoutSettings.FindProperty("sizeSlider").objectReferenceValue).value = 0.7f;
                ((UnityEngine.UI.Button)layoutSettings.FindProperty("cancelButton").objectReferenceValue).onClick.Invoke();
                check(synthetic.FindControl("Fire").scale == 1.6f, "Cancel discards layout draft");
                layout.Open(synthetic);
                ((UnityEngine.UI.Button)layoutSettings.FindProperty("resetButton").objectReferenceValue).onClick.Invoke();
                ((UnityEngine.UI.Button)layoutSettings.FindProperty("saveButton").objectReferenceValue).onClick.Invoke();
                var restoredDefault = BeachControlGeometry.DefaultPose(defaults.poses[1], preview);
                check(
                    synthetic.FindControl("Fire").scale == 1 && Mathf.Abs(synthetic.FindControl("Fire").x - restoredDefault.x) < 0.001f && Mathf.Abs(synthetic.FindControl("Fire").y - restoredDefault.y) < 0.001f,
                    "Restore default uses safe-area thumb placement and is saveable"
                );
                var sourcePlayer = UnityEngine.Object.FindObjectOfType<PlayerController>();
                var oldAvatar = UnityEngine.Object.Instantiate(sourcePlayer.gameObject);
                oldAvatar.transform.position = Vector3.one * 19000f;
                var fakeCharacters = ScriptableObject.CreateInstance<BeachCharacterCatalog>();
                try
                {
                    fakeCharacters.characters = new[] {
                        new BeachCharacterCatalog.Entry {
                            id = "fixture",
                            title = "fixture",
                            playerPrefab = sourcePlayer.gameObject
                        }
                    };
                    var loop = new GameObject("CharacterBindingFixture").AddComponent<BeachRunController>();
                    var viewSource = UnityEngine.Object.FindObjectOfType<BeachRunUI>(true);
                    var view = UnityEngine.Object.Instantiate(viewSource.gameObject).GetComponent<BeachRunUI>();
                    var camera = new GameObject("CharacterCamera", typeof(Camera), typeof(CameraFollow)).GetComponent<CameraFollow>();
                    var director = new GameObject("CharacterDirector").AddComponent<EnemyDirector>();
                    var healthHud = new GameObject("CharacterHealthHUD").AddComponent<UIManager>();
                    var combatHud = view.GetComponentInChildren<CombatHUD>(true);
                    var apply = view.GetComponentInChildren<BeachControlLayout>(true);
                    synthetic.FindControl("Fire").x = 0.52f;
                    synthetic.FindControl("Fire").y = 0.42f;
                    synthetic.FindControl("Fire").scale = 1.6f;
                    synthetic.FindControl("JoystickBase").x = 0.25f;
                    synthetic.FindControl("JoystickBase").y = 0.2f;
                    Field(apply, "profile", synthetic);
                    foreach (var control in view.GetComponentsInChildren<BeachTouchControl>(true))
                    {
                        control.BindInput(new GameObject("LayoutInputFixture").AddComponent<PlayerInputRouter>());
                    }

                    view.transform.Find("SafeArea/GameplayHUD").gameObject.SetActive(true);
                    Canvas.ForceUpdateCanvases();
                    apply.Apply();
                    var hud = (RectTransform)view.transform.Find("SafeArea/GameplayHUD");
                    var appliedFire = (RectTransform)hud.Find("Fire");
                    Vector3 fireLocal = hud.InverseTransformPoint(appliedFire.position);
                    check(
                        Mathf.Abs((fireLocal.x - hud.rect.xMin) / hud.rect.width - 0.52f) < 0.001f && appliedFire.localScale == defaults.ScaleAt(1) && Mathf.Abs(appliedFire.sizeDelta.x - defaults.SizeAt(1).x * 1.6f) < 0.001f,
                        "Saved control size multiplies the authored dimensions and retains its authored scale"
                    );
                    var moveArea = (RectTransform)hud.Find("MoveArea");
                    check(
                        moveArea.anchorMin == new Vector2(0.25f, 0.2f) && moveArea.anchorMax == moveArea.anchorMin,
                        "Actual joystick hit region follows its saved position"
                    );
                    var p = new BeachProfile();
                    p.selectedCharacter = "fixture";
                    Field(loop, "characters", fakeCharacters);
                    Field(loop, "profile", p);
                    Field(loop, "player", oldAvatar.GetComponent<PlayerController>());
                    Field(loop, "view", view);
                    Field(loop, "director", director);
                    Field(loop, "cameraFollow", camera);
                    Field(loop, "combatHud", combatHud);
                    Field(loop, "healthHud", healthHud);
                    typeof(BeachRunController).GetMethod("BindSelectedCharacter", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(loop, null);
                    var avatar = (PlayerController)typeof(BeachRunController).GetField("player", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(loop);
                    var input = avatar.GetComponent<PlayerInputRouter>();
                    check(
                        avatar != sourcePlayer && avatar.transform.position == Vector3.one * 19000f,
                        "Compatible selected prefab replaces only the player at the authored start"
                    );
                    check(
                        new SerializedObject(camera).FindProperty("target").objectReferenceValue == avatar.transform,
                        "Character camera rebind"
                    );
                    check(
                        new SerializedObject(combatHud).FindProperty("playerCombat").objectReferenceValue == avatar.GetComponent<PlayerCombat>(),
                        "Character ammo HUD rebind"
                    );
                    foreach (var control in view.GetComponentsInChildren<BeachTouchControl>(true))
                    {
                        check(control.InputSource == input, "Character touch control rebind");
                    }

                    check(
                        avatar.GetComponent<PlayerWaterRefuge>().WaterZone == sourcePlayer.GetComponent<PlayerWaterRefuge>().WaterZone,
                        "Character inherits scene water configuration"
                    );
                    var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemy/Swarm09PA.prefab");
                    for (int tier = 1; tier <= 3; tier++)
                    {
                        var enemy = UnityEngine.Object.Instantiate(enemyPrefab);
                        enemy.transform.position = Vector3.one * 20000f;
                        var boss = enemy.AddComponent<BeachBossController>();
                        boss.Configure(tier, avatar.transform, avatar.GetComponent<PlayerWaterRefuge>());
                        check(
                            boss.Health.MaxHealth == BeachBossController.MaxHealthFor(tier, 1) && boss.Tier == tier,
                            "Boss tier health configured on an instance only"
                        );
                        check(
                            (enemy.GetComponentInChildren<LineRenderer>(true) != null) == (tier != 2),
                            "Crab and dragon own dodgeable ground-attack telegraphs"
                        );
                    }

                    check(enemyPrefab.GetComponent<Health>().MaxHealth == 100f, "Original enemy prefab health untouched");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(fakeCharacters);
                }
            }
            finally
            {
                storeField.SetValue(null, originalStore);
                SceneManager.SetActiveScene(original);
                EditorSceneManager.CloseScene(temp, true);
            }
        }
        finally
        {
            if (opened)
            {
                EditorSceneManager.CloseScene(hub, true);
            }

            SceneManager.SetActiveScene(original);
        }

        return "Hub/Boss/layout: " + count + " Edit Mode checks passed. No Play Mode or live save writes.";
    }

    private static void Field(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    public static string CaptureEnvironment(int width, int height, string output)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        var original = SceneManager.GetActiveScene();
        var cameraObject = new GameObject("TemporaryBeachCaptureCamera", typeof(Camera));
        var camera = cameraObject.GetComponent<Camera>();
        camera.transform.position = new Vector3(34, 7, -103);
        camera.transform.LookAt(new Vector3(18, -10, -48));
        camera.fieldOfView = 58;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 260;
        camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().requiresDepthTexture = true;
        var target = new RenderTexture(width, height, 24);
        camera.targetTexture = target;
        var previous = RenderTexture.active;
        Texture2D bitmap = null;
        try
        {
            camera.Render();
            RenderTexture.active = target;
            bitmap = new Texture2D(width, height, TextureFormat.RGB24, false);
            bitmap.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            bitmap.Apply();
            System.IO.Directory.CreateDirectory("Captures");
            System.IO.File.WriteAllBytes(output, bitmap.EncodeToPNG());
            return output;
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(cameraObject);
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            if (bitmap != null)
            {
                UnityEngine.Object.DestroyImmediate(bitmap);
            }
        }
    }

    public static string Capture(string mode, int width, int height, string output)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        Scene hub = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        if (!hub.isLoaded) throw new InvalidOperationException("Open the authored lobby to capture.");
        Scene original = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        RenderTexture target = null;
        Texture2D bitmap = null;
        Camera camera = null;
        RenderTexture previous = RenderTexture.active;
        try
        {
            SceneManager.SetActiveScene(scene);
            GameObject source = null;
            foreach (var root in hub.GetRootGameObjects())
            {
                if (root.GetComponent<BeachMainMenu>() != null)
                {
                    source = root;
                }
            }

            var clone = UnityEngine.Object.Instantiate(source);
            var cameraObject = new GameObject("CaptureCamera", typeof(Camera));
            camera = cameraObject.GetComponent<Camera>();
            camera.transform.position = Vector3.back * 10;
            camera.clearFlags = CameraClearFlags.SolidColor;
            target = new RenderTexture(width, height, 24);
            camera.targetTexture = target;
            var canvas = clone.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            var safe = (RectTransform)clone.transform.Find("SafeArea");
            safe.anchorMin = Vector2.zero;
            safe.anchorMax = Vector2.one;
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            if (mode == "layout")
            {
                var editor = clone.GetComponentInChildren<BeachLayoutEditor>(true);
                editor.Open(new BeachProfile());
            }

            if (mode == "ad")
            {
                clone.transform.Find("SafeArea/AdPlaceholderPanel").gameObject.SetActive(true);
            }

            if (mode == "characters")
            {
                clone.transform.Find("SafeArea/CharacterPanel").gameObject.SetActive(true);
            }

            Canvas.ForceUpdateCanvases();
            foreach (var text in clone.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.ForceMeshUpdate(true);
            }

            camera.Render();
            RenderTexture.active = target;
            bitmap = new Texture2D(width, height, TextureFormat.RGB24, false);
            bitmap.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            bitmap.Apply();
            System.IO.Directory.CreateDirectory("Captures");
            System.IO.File.WriteAllBytes(output, bitmap.EncodeToPNG());
            return output;
        }
        finally
        {
            RenderTexture.active = previous;
            if (camera != null)
            {
                camera.targetTexture = null;
            }

            if (bitmap != null)
            {
                UnityEngine.Object.DestroyImmediate(bitmap);
            }

            if (target != null)
            {
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }

            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
