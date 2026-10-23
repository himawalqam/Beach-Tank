using System;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Exercises actual pointer feedback, settings saves and result-button routing in Edit Mode.
/// </summary>
public static class BeachMobileComfortValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Field(object owner, string name, object value) => owner.GetType().GetField(name, Hidden).SetValue(owner, value);

    private static void Invoke(object owner, string name) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, null);

    [Serializable]
    private sealed class Envelope
    {
        public int version;
        public string data;
        public string checksum;
    }

    public static string Run() => BeachValidationStorageScope.Run(Isolated);

    private static string Isolated()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("No Play Mode");
        int checks = 0;
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok) throw new InvalidOperationException("Mobile comfort: " + label);
            checks++;
        };
        var old = JsonUtility.FromJson<Envelope>(BeachProfileRepository.Encode(new BeachProfile { unlockedChapter = 12, controls = new System.Collections.Generic.List<BeachControlPose> { new BeachControlPose { id = "Reload", x = 0.8f, y = 0.3f, scale = 1.3f } } }));
        old.data = old.data.Replace(",\"hidden\":false", "");
        old.checksum = (string)typeof(BeachProfileRepository).GetMethod("Hash", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { old.data });
        BeachProfile decoded;
        bool future;
        check(
            BeachProfileRepository.Decode(JsonUtility.ToJson(old), out decoded, out future) && decoded.unlockedChapter == 12 && !decoded.FindControl("Reload").hidden && decoded.FindControl("Reload").scale == 1.3f,
            "Old layout migrates without changing progress or visibility"
        );
        float timeScale = Time.timeScale;
        try
        {
            using (var f = new BeachPhoneUIValidation.Fixture(false))
            {
                var view = f.Root.GetComponent<BeachRunUI>();
                var hud = f.Safe.Find("GameplayHUD");
                var layout = hud.GetComponent<BeachControlLayout>();
                var profile = new BeachProfile();
                var model = new BeachRunModel();
                model.Begin(11);
                view.Show(model, new BeachProgress(150), new BeachUpgrade[3]);
                foreach (var resolution in new[] {
                    new Vector2Int(1280, 720),
                    new Vector2Int(1920, 1080),
                    new Vector2Int(2400, 1080),
                    new Vector2Int(2960, 1440)
                })
                {
                    foreach (bool flipped in new[] { false, true })
                    {
                        var safe = new Rect(flipped ? 32 : 88, 24, resolution.x - 120, resolution.y - 24);
                        f.Resize(resolution.x, resolution.y, safe);
                        layout.ApplyProfile(profile);
                        f.Layout();
                        f.Camera.Render();
                        foreach (string name in new[] { "Fire", "Aim", "Jump", "Crouch", "Reload", "Dash", "Nova" })
                        {
                            var r = (RectTransform)hud.Find(name);
                            var bounds = f.Pixels(r);
                            var authored = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(BeachHubSetup.DefaultsPath);
                            int slot = Array.FindIndex(authored.poses, p => p.id == name);
                            var size = Vector2.Scale(authored.SizeAt(slot), (Vector2)authored.ScaleAt(slot));
                            check(
                                Mathf.Abs(bounds.width / resolution.y - size.x / 900f) < 0.001f && Mathf.Abs(bounds.height / resolution.y - size.y / 900f) < 0.001f,
                                "User-authored button dimensions and scale " + name + " " + resolution
                            );
                            check(
                                bounds.xMin >= safe.xMin - 1 && bounds.xMax <= safe.xMax + 1 && bounds.yMin >= safe.yMin - 1 && bounds.yMax <= safe.yMax + 1,
                                "Button fits both cutout orientations " + name
                            );
                            var hit = f.Raycast(bounds.center);
                            check(
                                hit != null && (hit.transform == r || hit.transform.IsChildOf(r)),
                                "Thumb target receives its own touch " + name
                            );
                        }

                        var touchNames = new[] { "Fire", "Aim", "Jump", "Crouch", "Reload", "Dash", "Nova" };
                        for (int a = 0; a < touchNames.Length; a++)
                        {
                            for (int b = a + 1; b < touchNames.Length; b++)
                            {
                                check(
                                    !f.Pixels((RectTransform)hud.Find(touchNames[a])).Overlaps(f.Pixels((RectTransform)hud.Find(touchNames[b]))),
                                    "Default thumb buttons do not overlap " + touchNames[a] + "/" + touchNames[b]
                                );
                            }
                        }

                        var health = f.Pixels((RectTransform)hud.Find("HealthPanel"));
                        var weapon = f.Pixels((RectTransform)hud.Find("CombatHUD"));
                        check(
                            !health.Overlaps(weapon) && health.height / resolution.y > 0.11f && weapon.width / weapon.height < 3,
                            "Bottom cards are separate and tall"
                        );
                    }
                }

                f.Resize(1920, 1080, new Rect(80, 24, 1808, 1056));
                layout.ApplyProfile(profile);
                f.Layout();
                var defaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(BeachHubSetup.DefaultsPath);
                var oldLayout = new BeachProfile();
                oldLayout.controls.Add(new BeachControlPose { id = "Fire", x = 0.92625f, y = 0.16222f, scale = 1 });
                var migrated = BeachControlGeometry.Resolve(oldLayout, defaults, 1, f.Safe);
                check(
                    Mathf.Abs(migrated.y - 225f / f.Safe.rect.height) < 0.001f,
                    "Saved old default fire position moves to the new thumb arc"
                );
                oldLayout.controls[0].x = 0.75f;
                oldLayout.controls[0].scale = 1.3f;
                var custom = BeachControlGeometry.Resolve(oldLayout, defaults, 1, f.Safe);
                check(custom.x == 0.75f && custom.scale == 1.3f, "Custom placement and size remain intact");
                var input = new GameObject("Held input").AddComponent<PlayerInputRouter>();
                Invoke(input, "Awake");
                input.SetGameplayEnabled(true);
                Cursor.lockState = CursorLockMode.None;
                var fire = hud.Find("Fire").GetComponent<BeachTouchControl>();
                fire.Configure(input, BeachTouchAction.Fire);
                var finger = f.Pointer(11, f.Pixels((RectTransform)fire.transform).center);
                var face = (RectTransform)fire.transform.Find("PressFace");
                var originalHit = f.Pixels((RectTransform)fire.transform);
                fire.OnPointerDown(finger);
                input.Sample();
                check(
                    fire.IsPressed && input.FireHeld && face.localScale.x < 0.95f && fire.transform.Find("PressedHalo").gameObject.activeSelf,
                    "Held fire has a persistent depressed face and halo"
                );
                check(f.Pixels((RectTransform)fire.transform) == originalHit, "Depression leaves the touch target unchanged");
                fire.OnPointerUp(f.Pointer(99, finger.position));
                check(fire.IsPressed && face.localScale.x < 0.95f, "Unrelated finger cannot release the visual");
                finger.position += Vector2.one * 600;
                fire.OnDrag(finger);
                check(fire.IsPressed, "Dragging out keeps fire depressed until release");
                fire.OnPointerUp(finger);
                input.Sample();
                check(
                    !input.FireHeld && !fire.IsPressed && face.localScale == Vector3.one && !fire.transform.Find("PressedHalo").gameObject.activeSelf,
                    "Release restores fire artwork and input"
                );
                fire.OnPointerDown(finger);
                typeof(BeachTouchControl).GetMethod("OnApplicationFocus", Hidden).Invoke(fire, new object[] { false });
                input.Sample();
                check(!input.FireHeld && !fire.IsPressed && face.localScale == Vector3.one, "Focus loss releases visual and input");
                var editor = view.ControlsEditor;
                editor.Open(profile, p => layout.ApplyProfile(p));
                editor.Select(3);
                var fields = new SerializedObject(editor);
                ((UnityEngine.UI.Toggle)fields.FindProperty("visibleToggle").objectReferenceValue).isOn = false;
                ((UnityEngine.UI.Button)fields.FindProperty("saveButton").objectReferenceValue).onClick.Invoke();
                check(
                    profile.FindControl("Jump").hidden && !hud.Find("Jump").gameObject.activeSelf && BeachProfileStore.Load().FindControl("Jump").hidden,
                    "Optional key hides immediately and survives save/load"
                );
                editor.Open(profile);
                editor.Select(3);
                check(
                    editor.transform.Find("PreviewArea/Jump").gameObject.activeSelf && editor.transform.Find("PreviewArea/Jump").GetComponent<CanvasGroup>().alpha < 0.5f,
                    "Hidden key remains selectable for recovery"
                );
                ((UnityEngine.UI.Toggle)fields.FindProperty("visibleToggle").objectReferenceValue).isOn = true;
                ((UnityEngine.UI.Button)fields.FindProperty("cancelButton").objectReferenceValue).onClick.Invoke();
                check(profile.FindControl("Jump").hidden, "Cancel does not apply visibility draft");
                editor.Open(profile, p => layout.ApplyProfile(p));
                editor.Select(3);
                ((UnityEngine.UI.Toggle)fields.FindProperty("visibleToggle").objectReferenceValue).isOn = true;
                ((UnityEngine.UI.Button)fields.FindProperty("saveButton").objectReferenceValue).onClick.Invoke();
                check(
                    hud.Find("Jump").gameObject.activeSelf && !BeachProfileStore.Load().FindControl("Jump").hidden,
                    "Hidden key can be restored"
                );
                editor.Open(profile);
                editor.Select(1);
                check(
                    !((UnityEngine.UI.Toggle)fields.FindProperty("visibleToggle").objectReferenceValue).interactable,
                    "Main fire stays available"
                );
                editor.Close();
                ResultFlow(f, check);
                BossFlow(check);
            }
        }
        finally
        {
            Time.timeScale = timeScale;
        }

        check(
            PlayerSettings.defaultInterfaceOrientation == UIOrientation.AutoRotation && PlayerSettings.allowedAutorotateToLandscapeLeft && PlayerSettings.allowedAutorotateToLandscapeRight && !PlayerSettings.allowedAutorotateToPortrait && !PlayerSettings.allowedAutorotateToPortraitUpsideDown,
            "APK supports both landscape directions only"
        );
        check(
            PlayerSettings.Android.autoRotationBehavior == AndroidAutoRotationBehavior.Sensor,
            "Landscape rotation follows the sensor even when system auto-rotate is locked"
        );
        var shader = Shader.Find("Beach/Cartoon Sand");
        check(shader != null && !ShaderUtil.ShaderHasError(shader), "Cartoon terrain shader compiles");
        foreach (string name in new[] { "CoastalDrySand", "CoastalWetSand" })
        {
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(BeachOverhaulSetup.Art + name + ".terrainlayer");
            check(
                layer.normalMapTexture == null && layer.normalScale == 0 && layer.smoothness == 0 && !AssetDatabase.GetAssetPath(layer.diffuseTexture).Contains("PolyHaven"),
                "Sand uses painted matte colour without wet normal ripples"
            );
        }

        check(!EditorApplication.isPlaying, "Editor remained in Edit Mode");
        return checks + " mobile comfort checks passed; real player storage isolated";
    }

    private static void ResultFlow(BeachPhoneUIValidation.Fixture f, Action<bool, string> check)
    {
        var avatar = new GameObject("Result flow avatar");
        var player = avatar.AddComponent<PlayerController>();
        var input = avatar.AddComponent<PlayerInputRouter>();
        var combat = avatar.GetComponent<PlayerCombat>();
        var hp = avatar.GetComponent<Health>();
        Invoke(hp, "Awake");
        Invoke(input, "Awake");
        Invoke(player, "Awake");
        Invoke(combat, "Awake");
        // ResetForRun is exercised without sampling an animation on the bare fixture actor.
        Field(player, "playerAnimation", null);
        player.BindInput(input);
        combat.BindInput(input);
        var director = new GameObject("Result flow director").AddComponent<EnemyDirector>();
        director.BindPlayer(avatar.transform);
        var owner = new GameObject("Result flow owner").AddComponent<BeachRunController>();
        var view = f.Root.GetComponent<BeachRunUI>();
        var profile = BeachProfileStore.Load();
        var wallet = BeachProgressStore.Load();
        Field(owner, "player", player);
        Field(owner, "combat", combat);
        Field(owner, "playerHealth", hp);
        Field(owner, "input", input);
        Field(owner, "director", director);
        Field(owner, "view", view);
        Field(owner, "profile", profile);
        Field(owner, "progress", wallet);
        Field(owner, "initialized", true);
        Field(owner, "selectedChapter", 1);
        view.Bind(owner);
        owner.Run.Begin(1);
        Invoke(owner, "OnEncounterCleared");
        owner.Run.SkipUpgrade();
        Invoke(owner, "OnEncounterCleared");
        owner.Run.SkipUpgrade();
        Invoke(owner, "OnEncounterCleared");
        var button = (UnityEngine.UI.Button)new SerializedObject(view).FindProperty("restartButton").objectReferenceValue;
        check(
            owner.Run.Phase == BeachRunPhase.Victory && profile.unlockedChapter == 2 && button.GetComponentInChildren<TextMeshProUGUI>().text.Contains("下一章"),
            "Victory unlocks and presents next chapter"
        );
        int earned = wallet.Coins;
        button.onClick.Invoke();
        check(
            owner.Run.Chapter == 2 && owner.Run.Wave == 1 && owner.Run.Phase == BeachRunPhase.Combat && wallet.Coins == earned && hp.CurrentHealth == hp.MaxHealth && combat.CurrentAmmo == combat.MaxAmmo,
            "Actual result button starts next chapter, resets run resources and preserves wallet"
        );
        button.onClick.Invoke();
        check(
            owner.Run.Chapter == 2 && owner.Run.Wave == 1 && wallet.Coins == earned,
            "Repeated result activation cannot skip another chapter"
        );
        owner.Run.Fail();
        view.Show(owner.Run, wallet, new BeachUpgrade[3]);
        button.onClick.Invoke();
        check(owner.Run.Chapter == 2 && owner.Run.Phase == BeachRunPhase.Combat, "Defeat action retries the same chapter");
        var final = new BeachRunModel();
        final.Begin(25);
        final.ClearWave();
        final.SkipUpgrade();
        final.ClearWave();
        final.SkipUpgrade();
        final.ClearWave();
        view.Show(final, wallet, new BeachUpgrade[3]);
        check(
            BeachRunController.ResultChapter(final.Phase, 25) == 0 && button.GetComponentInChildren<TextMeshProUGUI>().text == "返回营地",
            "Final chapter offers the camp instead of nonexistent chapter 26"
        );
    }

    private static void BossFlow(Action<bool, string> check)
    {
        var target = new GameObject("Boss target");
        var hp = target.AddComponent<Health>();
        hp.ResetHealth();
        target.transform.position = new Vector3(1000, 0, 1003);
        foreach (int tier in new[] { 1, 2, 3 })
        {
            var go = new GameObject("Boss balance fixture");
            go.transform.position = new Vector3(1000, 0, 1000);
            go.AddComponent<Health>();
            var boss = go.AddComponent<BeachBossController>();
            boss.Configure(tier, target.transform, null, null, 12);
            check(
                boss.Health.MaxHealth == BeachBossController.MaxHealthFor(tier, 12) && boss.Health.MaxHealth > 500,
                "Boss durability scales conservatively with chapter"
            );
            boss.Health.TakeDamage(boss.Health.MaxHealth * 0.51f);
            boss.TickEncounter(10000, 0.02f);
            check(boss.Enraged, "Half-health boss escalates");
            if (tier != 2)
            {
                check(boss.Telegraphing, "Crab and dragon attacks telegraph before damage");
                boss.SetEncounterActive(false);
                check(!boss.Telegraphing, "Pause cancels pending boss damage");
            }

            float health = hp.CurrentHealth;
            boss.TickEncounter(10010, 0.02f);
            check(hp.CurrentHealth == health, "Suspended boss cannot damage player");
            UnityEngine.Object.DestroyImmediate(go);
        }

        check(
            !BeachBossController.PulseHits(Vector3.up * 1.5f, Vector3.zero, 4.5f) && !BeachBossController.PulseHits(Vector3.right * 5, Vector3.zero, 4.5f),
            "Jumping or moving outside the warning evades pulse"
        );
    }
}
