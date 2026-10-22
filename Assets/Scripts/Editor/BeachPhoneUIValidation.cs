using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Real Canvas geometry, raycasts and multi-pointer events in disposable Edit Mode scenes.
/// </summary>
public static class BeachPhoneUIValidation
{
    [Serializable]
    private sealed class ProfileEnvelope
    {
        public int version;
        public string data;
        public string checksum;
    }

    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void Field(object owner, string name, object value) => owner.GetType().GetField(name, Hidden).SetValue(owner, value);

    private static void Invoke(object owner, string method) => owner.GetType().GetMethod(method, Hidden).Invoke(owner, null);

    private static T Single<T>(Scene scene) where T : Component => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true)).Single();

    private static string[] SaveStrings() => new[] {
        BeachSaveRepository.Key,
        BeachSaveRepository.BackupKey,
        BeachProfileRepository.Key,
        BeachProfileRepository.BackupKey
    }.Select(k => PlayerPrefs.GetString(k, "<missing>")).ToArray();

    public static string Run()
    {
        string[] before = SaveStrings();
        string result = BeachValidationStorageScope.Run(Isolated);
        if (!before.SequenceEqual(SaveStrings())) throw new InvalidOperationException("Real player storage changed");
        return result + "; four real save snapshots unchanged";
    }

    private static string Isolated()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("No Play Mode");
        int count = 0;
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok) throw new InvalidOperationException("Phone UI check: " + label);
            count++;
        };
        var oldEnvelope = JsonUtility.FromJson<ProfileEnvelope>(BeachProfileRepository.Encode(new BeachProfile { unlockedChapter = 3, touchSensitivity = 1.4f }));
        oldEnvelope.data = oldEnvelope.data.Replace("\"dualFire\":false,", "");
        oldEnvelope.checksum = (string)typeof(BeachProfileRepository).GetMethod("Hash", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { oldEnvelope.data });
        BeachProfile migrated;
        bool future;
        check(
            BeachProfileRepository.Decode(JsonUtility.ToJson(oldEnvelope), out migrated, out future) && !migrated.dualFire && migrated.unlockedChapter == 3 && migrated.touchSensitivity == 1.4f,
            "Old profile without dual fire migrates without losing progress or sensitivity"
        );
        var round = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        check(
            round.faceInfo.familyName == "BeachRound" && round.atlasPopulationMode == AtlasPopulationMode.Dynamic && round.sourceFontFile != null && round.fallbackFontAssetTable.Count == 1,
            "Existing rounded CJK style uses complete dynamic source and shared fallback"
        );
        using (var fixture = new Fixture(false))
        {
            var source = fixture.Root.GetComponent<BeachRunUI>();
            var safe = fixture.Safe;
            var hud = safe.Find("GameplayHUD");
            var profile = new BeachProfile();
            var layout = hud.GetComponent<BeachControlLayout>();
            Field(layout, "profile", profile);
            var model = new BeachRunModel();
            model.Begin(11);
            source.Show(model, new BeachProgress(150), new BeachUpgrade[3]);
            var avatar = new GameObject("Pointer avatar");
            source.UpdateEncounter(
                model,
                "占领信标 1/3 · 靠近光圈完成占领",
                Vector3.forward * 48,
                true,
                3,
                0,
                false,
                null,
                avatar.transform,
                Quaternion.identity
            );
            check(
                hud.Find("ObjectiveGuide").gameObject.activeSelf && hud.Find("ObjectiveGuide").GetComponent<BeachObjectiveGuide>().enabled,
                "Existing objective navigation is enabled when a mission target is tracked"
            );
            check(
                hud.Find("Encounter").GetComponent<TextMeshProUGUI>().text.Contains("48m"),
                "Compact mission text retains direction and distance"
            );
            check(!hud.Find("Encounter").GetComponent<TextMeshProUGUI>().text.Contains("\n"), "Mission instruction uses one concise line");
            check(
                !hud.Find("Run").gameObject.activeSelf && !hud.Find("Run").GetComponent<BeachTouchControl>().enabled,
                "Legacy run button hidden and inert"
            );
            foreach (var resolution in new[] {
                new Vector2Int(1280, 720),
                new Vector2Int(1920, 1080),
                new Vector2Int(2400, 1080),
                new Vector2Int(2960, 1440)
            })
            {
                fixture.Resize(resolution.x, resolution.y, new Rect(80, 24, resolution.x - 112, resolution.y - 24));
                layout.Apply();
                fixture.Layout();
                string tag = resolution.ToString();
                check(
                    Mathf.Abs(fixture.Canvas.scaleFactor - resolution.y / 900f) < 0.001f,
                    "Native CanvasScaler proportional scale " + tag
                );
                var fire = (RectTransform)hud.Find("Fire");
                var authoredDefaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(BeachHubSetup.DefaultsPath);
                check(
                    Mathf.Abs(fixture.Pixels(fire).height / resolution.y - authoredDefaults.SizeAt(1).y * authoredDefaults.ScaleAt(1).y / 900f) < 0.001f,
                    "Fire button keeps the authored screen-height proportion " + tag
                );
                check(((RectTransform)hud.Find("MoveArea")).rect.width >= 420f, "Joystick has a forgiving touch area " + tag);
                check(
                    !fixture.Pixels((RectTransform)hud.Find("WaveBackdrop")).Overlaps(fixture.Pixels((RectTransform)hud.Find("HealthPanel"))) && !fixture.Pixels((RectTransform)hud.Find("WaveBackdrop")).Overlaps(fixture.Pixels((RectTransform)safe.Find("WalletBackdrop"))),
                    "Mission strip avoids health and wallet " + tag
                );
                check(
                    fixture.Pixels((RectTransform)hud.Find("Encounter")).yMin > resolution.y * 0.82f,
                    "Mission text remains at the top " + tag
                );
                check(
                    fixture.Pixels((RectTransform)hud.Find("WaveBackdrop")).height >= resolution.y * 0.09f && fixture.Pixels((RectTransform)hud.Find("WaveBackdrop")).height < resolution.y * 0.18f,
                    "Mission card stays compact when optional hints are absent " + tag
                );
                foreach (string label in new[] { "Wave", "Encounter" })
                {
                    var text = hud.Find(label).GetComponent<TextMeshProUGUI>();
                    text.ForceMeshUpdate();
                    check(
                        text.textInfo.characterInfo.Any(c => c.isVisible) && !text.isTextOverflowing,
                        "Compact mission text fits its bounds: " + label + " " + tag
                    );
                }

                foreach (var modal in fixture.Root.GetComponentsInChildren<BeachFullScreenModal>(true))
                {
                    modal.Refresh();
                    var page = (RectTransform)modal.transform;
                    Rect shade = fixture.Pixels(page);
                    check(
                        Mathf.Abs(shade.xMin) < 1 && Mathf.Abs(shade.yMin) < 1 && Mathf.Abs(shade.xMax - resolution.x) < 1 && Mathf.Abs(shade.yMax - resolution.y) < 1,
                        "Shade covers cutout edges: " + page.name + " " + tag + " actual " + shade + " root " + fixture.Pixels((RectTransform)fixture.Root.transform)
                    );
                    var card = page.Find("Card") as RectTransform ?? page.Find("Body") as RectTransform;
                    if (card == null) continue;
                    Rect cardBounds = fixture.Pixels(card);
                    Rect safeBounds = fixture.Pixels(safe);
                    check(
                        cardBounds.xMin >= safeBounds.xMin - 1 && cardBounds.xMax <= safeBounds.xMax + 1 && cardBounds.yMin >= safeBounds.yMin - 1 && cardBounds.yMax <= safeBounds.yMax + 1,
                        "Card respects asymmetric safe area: " + page.name + " " + tag
                    );
                    if (page.name == "SupplyPanel" || page.name == "AdPlaceholderPanel")
                    {
                        check(
                            cardBounds.height > safeBounds.height * 0.78f && cardBounds.width / cardBounds.height < 1.8f,
                            "Supply/ads use taller capped mobile cards " + tag
                        );
                    }
                }
            }

            fixture.Resize(2400, 1080, new Rect(80, 24, 2288, 1056));
            layout.Apply();
            fixture.Layout();
            var input = new GameObject("Touch input fixture").AddComponent<PlayerInputRouter>();
            Invoke(input, "Awake");
            input.SetGameplayEnabled(true);
            Cursor.lockState = CursorLockMode.None;
            var move = hud.Find("MoveArea").GetComponent<BeachTouchControl>();
            var stick = (RectTransform)move.transform.Find("JoystickBase");
            var knob = (RectTransform)stick.Find("JoystickKnob");
            move.Configure(input, BeachTouchAction.Move, knob);
            move.RefreshStickHome();
            var fireControl = hud.Find("Fire").GetComponent<BeachTouchControl>();
            fireControl.Configure(input, BeachTouchAction.Fire);
            var look = hud.Find("LookArea").GetComponent<BeachTouchControl>();
            look.Configure(input, BeachTouchAction.Look);
            Vector2 home = RectTransformUtility.WorldToScreenPoint(fixture.Camera, stick.position);
            var finger = fixture.Pointer(11, home);
            move.OnPointerDown(finger);
            finger.position += Vector2.up * 300;
            move.OnDrag(finger);
            input.Sample();
            check(input.Run && input.Move.y > 0.99f, "Actual joystick drag to its edge enters sprint");
            move.OnPointerUp(fixture.Pointer(99, home));
            input.Sample();
            check(input.Run, "Unrelated finger cannot release movement");
            var fireFinger = fixture.Pointer(12, fixture.Pixels((RectTransform)fireControl.transform).center);
            fireControl.OnPointerDown(fireFinger);
            var lookFinger = fixture.Pointer(13, new Vector2(1300, 550));
            look.OnPointerDown(lookFinger);
            lookFinger.delta = new Vector2(80, -24);
            look.OnDrag(lookFinger);
            input.Sample();
            check(
                input.Move.y > 0.99f && input.Run && input.FireHeld && input.LookDegrees.x > 0,
                "Movement, fire and look have independent simultaneous fingers"
            );
            look.OnDrag(fixture.Pointer(99, new Vector2(100, 100)));
            input.Sample();
            check(input.LookDegrees == Vector2.zero, "Other fingers cannot inject look deltas");
            move.OnPointerUp(finger);
            input.Sample();
            check(input.Move == Vector2.zero && !input.Run && input.FireHeld, "Releasing movement stops sprint and keeps shooting");
            fireControl.OnPointerUp(fireFinger);
            look.OnPointerUp(lookFinger);
            input.Sample();
            check(!input.FireHeld, "Firing finger release stops fire");
            var leftFire = hud.Find("FireLeft").GetComponent<BeachTouchControl>();
            leftFire.Configure(input, BeachTouchAction.Fire);
            var leftFinger = fixture.Pointer(31, new Vector2(300, 650));
            fireControl.OnPointerDown(fireFinger);
            input.Sample();
            check(input.FirePressed, "First fire finger produces one rising edge");
            leftFire.OnPointerDown(leftFinger);
            input.Sample();
            check(input.FireHeld && !input.FirePressed, "Second fire finger does not duplicate the rising edge");
            fireControl.OnPointerUp(fireFinger);
            input.Sample();
            check(input.FireHeld && !input.FireReleased, "Releasing right fire preserves held left fire");
            leftFinger.delta = Vector2.one * 80;
            leftFire.OnDrag(leftFinger);
            input.Sample();
            check(input.LookDegrees == Vector2.zero, "Three-finger left fire does not drag the camera");
            leftFire.OnPointerUp(leftFinger);
            input.Sample();
            check(!input.FireHeld && input.FireReleased, "Releasing the last fire finger ends fire");
            var crouch = hud.Find("Crouch").GetComponent<BeachTouchControl>();
            crouch.Configure(input, BeachTouchAction.Crouch);
            var crouchFinger = fixture.Pointer(32, new Vector2(1700, 100));
            crouch.OnPointerDown(crouchFinger);
            input.Sample();
            check(input.Crouch, "Holding crouch crouches");
            crouch.OnPointerUp(fixture.Pointer(99, crouchFinger.position));
            input.Sample();
            check(input.Crouch, "Unrelated finger cannot release crouch");
            crouch.OnPointerUp(crouchFinger);
            input.Sample();
            check(!input.Crouch, "Releasing crouch stands up");
            crouch.OnPointerDown(crouchFinger);
            Invoke(crouch, "OnDisable");
            input.Sample();
            check(!input.Crouch, "Disabling crouch clears the hold");
            var moveBounds = fixture.Pixels((RectTransform)move.transform);
            var edgeFinger = fixture.Pointer(15, new Vector2(moveBounds.xMax - 8, moveBounds.yMax - 8));
            move.OnPointerDown(edgeFinger);
            input.Sample();
            check(input.Move == Vector2.zero && !input.Run, "Pressing near the joystick region edge does not immediately move or sprint");
            edgeFinger.position += Vector2.right * 2;
            move.OnDrag(edgeFinger);
            input.Sample();
            check(input.Move == Vector2.zero, "Small finger jitter stays inside the dead zone at the region edge");
            move.OnPointerUp(edgeFinger);
            foreach (float magnitude in new[] { 0f, 0.1f, 0.5f, 0.91f, 0.93f, 0.90f, 0.84f, 1f, 0f })
            {
                input.SetMove(Vector2.up * magnitude);
                input.Sample();
                bool expected = magnitude >= 0.93f || Mathf.Approximately(magnitude, 0.90f);
                check(input.Run == expected, "Sprint hysteresis at " + magnitude);
            }

            check(
                BeachTouchMath.Stick(Vector2.one * 0.03f) == Vector2.zero && Mathf.Abs(BeachTouchMath.Stick(Vector2.right * 0.55f).magnitude - 0.5f) < 0.001f,
                "Stick dead zone suppresses tiny movement and preserves analog speed"
            );
            input.SetMove(Vector2.up);
            input.SetFire(true);
            input.SetGameplayEnabled(false);
            input.Sample();
            check(!input.Run && !input.FireHeld && input.Move == Vector2.zero, "Pause clears held movement and fire");
            input.SetGameplayEnabled(true);
            input.SetMove(Vector2.up);
            InvokeFocus(input);
            input.Sample();
            check(!input.Run && input.Move == Vector2.zero, "Focus loss clears sprint");
            input.SetGameplayEnabled(false);
            Vector2 drag = new Vector2(108, 54);
            check(
                BeachTouchMath.LookDelta(drag, 1920, 1080, 160) == BeachTouchMath.LookDelta(drag, 2400, 1080, 160) && (BeachTouchMath.LookDelta(drag * 2, 4800, 2160, 160) - BeachTouchMath.LookDelta(drag, 2400, 1080, 160)).sqrMagnitude < 0.0001f,
                "Touch look stays consistent across long screens and resolutions"
            );
            fixture.Camera.Render();
            fixture.Layout();
            var fireHit = fixture.Raycast(fixture.Pixels((RectTransform)fireControl.transform).center);
            check(
                fireHit != null && fireHit.GetComponentInParent<BeachTouchControl>() == fireControl,
                "Fire icon routes touches to its button"
            );
            check(fixture.Raycast(new Vector2(1300, 450)) == look.gameObject, "Free battlefield space can drag the camera");
            var moveHit = fixture.Raycast(home);
            check(
                moveHit != null && moveHit.GetComponentInParent<BeachTouchControl>() == move,
                "Joystick touch region wins over camera look"
            );
            foreach (string name in new[] { "SupplyPanel", "AdPlaceholderPanel" })
            {
                var modal = safe.Find(name);
                BeachUITransition.Set(modal.gameObject, true, true);
                fixture.Layout();
                fixture.Camera.Render();
                var hit = fixture.Raycast(new Vector2(3, 3));
                check(
                    hit == modal.gameObject || (hit != null && hit.transform.IsChildOf(modal)),
                    "Fullscreen popup blocks gameplay even outside safe area: " + name
                );
                BeachUITransition.Set(modal.gameObject, false, true);
            }

            var paused = new GameObject("Paused controls owner").AddComponent<BeachRunController>();
            var settingsProfile = BeachProfileStore.Load();
            BeachProgressStore.Load(
                settingsProfile,
                AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset")
            );
            string checkpointSnapshot = string.Join("|", settingsProfile.checkpoints.Select(c => JsonUtility.ToJson(c)));
            Field(paused, "profile", settingsProfile);
            Field(paused, "input", input);
            Field(paused, "view", source);
            paused.Run.Begin(11);
            paused.Run.Pause();
            input.SetGameplayEnabled(false);
            var controlsEditor = source.ControlsEditor;
            check(controlsEditor != null, "Pause owns a serialized controls editor");
            check(
                !settingsProfile.dualFire && !hud.Find("FireLeft").gameObject.activeSelf,
                "Older saves retain a single fire key by default"
            );
            paused.OpenControls();
            check(controlsEditor.IsOpen, "Paused session opens controls");
            paused.Resume();
            check(paused.Run.Phase == BeachRunPhase.Paused && !input.GameplayEnabled, "Resume cannot bypass open settings");
            var controlFields = new SerializedObject(controlsEditor);
            controlsEditor.Select(1);
            ((Slider)controlFields.FindProperty("sizeSlider").objectReferenceValue).value = 1.35f;
            ((Slider)controlFields.FindProperty("touchSlider").objectReferenceValue).value = 1.6f;
            ((Toggle)controlFields.FindProperty("dualFireToggle").objectReferenceValue).isOn = true;
            ((Button)controlFields.FindProperty("saveButton").objectReferenceValue).onClick.Invoke();
            check(
                !controlsEditor.IsOpen && paused.Run.Phase == BeachRunPhase.Paused && !input.GameplayEnabled,
                "Saving settings returns to pause: " + BeachProfileStore.Status
            );
            check(
                settingsProfile.dualFire && hud.Find("FireLeft").gameObject.activeSelf && Mathf.Abs(input.TouchSensitivity - 1.6f) < 0.001f,
                "Dual fire and sensitivity apply immediately"
            );
            check(
                Mathf.Abs(((RectTransform)fireControl.transform).rect.width - 244f * 1.35f) < 0.01f,
                "Paused fire-button size applies immediately"
            );
            check(
                BeachProfileStore.Load().dualFire && string.Join("|", settingsProfile.checkpoints.Select(c => JsonUtility.ToJson(c))) == checkpointSnapshot,
                "Settings roundtrip preserves mission checkpoints"
            );
            paused.OpenControls();
            ((Toggle)controlFields.FindProperty("dualFireToggle").objectReferenceValue).isOn = false;
            ((Button)controlFields.FindProperty("cancelButton").objectReferenceValue).onClick.Invoke();
            check(settingsProfile.dualFire && hud.Find("FireLeft").gameObject.activeSelf, "Cancel leaves the active layout unchanged");
        }

        using (var fixture = new Fixture(true))
        {
            foreach (var resolution in new[] {
                new Vector2Int(1280, 720),
                new Vector2Int(2400, 1080)
            })
            {
                fixture.Resize(resolution.x, resolution.y, new Rect(70, 24, resolution.x - 96, resolution.y - 24));
                fixture.Layout();
                check(Mathf.Abs(fixture.Canvas.scaleFactor - resolution.y / 900f) < 0.001f, "Hub uses the same screen scaling as battle");
                foreach (var modal in fixture.Root.GetComponentsInChildren<BeachFullScreenModal>(true))
                {
                    Rect bounds = fixture.Pixels((RectTransform)modal.transform);
                    check(
                        bounds.xMin < 1 && bounds.yMin < 1 && bounds.xMax > resolution.x - 1 && bounds.yMax > resolution.y - 1,
                        "Hub fullscreen shade: " + modal.name
                    );
                }
            }

            var settings = fixture.Root.GetComponentInChildren<BeachLayoutEditor>(true);
            settings.Open(new BeachProfile());
            fixture.Layout();
            Rect previewBounds = fixture.Pixels((RectTransform)settings.transform.Find("PreviewArea"));
            Rect safeBounds = fixture.Pixels(fixture.Safe);
            check(
                (previewBounds.min - safeBounds.min).magnitude < 1 && (previewBounds.max - safeBounds.max).magnitude < 1,
                "Control preview uses the same usable safe area as battle"
            );
            check(
                !settings.transform.Find("PreviewArea/Run").gameObject.activeSelf,
                "Removed sprint control does not appear in customization"
            );
            var selection = typeof(BeachLayoutEditor).GetField("selected", Hidden);
            settings.Select(1);
            settings.Select(6);
            check((int)selection.GetValue(settings) == 1, "Legacy sprint slot cannot be selected");
            fixture.Camera.Render();
            var slider = settings.GetComponentsInChildren<Slider>(true).First();
            var sliderBounds = fixture.Pixels((RectTransform)slider.transform);
            var sliderHit = fixture.Raycast(new Vector2(sliderBounds.center.x, sliderBounds.center.y + 24 * fixture.Canvas.scaleFactor));
            check(
                sliderHit != null && sliderHit.GetComponentInParent<Slider>() == slider,
                "Slider accepts finger touches around its thin track"
            );
            var choose = fixture.Safe.Find("Home/VoyageCard/ChooseChapters").GetComponent<Button>();
            BeachUITransition.Set(settings.gameObject, false, true);
            fixture.Camera.Render();
            var chooseRect = (RectTransform)choose.transform;
            var buttonBounds = fixture.Pixels(chooseRect);
            var buttonHit = fixture.Raycast(new Vector2(buttonBounds.center.x, buttonBounds.yMin - 2 * fixture.Canvas.scaleFactor));
            check(
                buttonHit != null && buttonHit.GetComponentInParent<Button>() == choose,
                "Small chapter button has a larger finger hit area"
            );
        }

        check(!EditorApplication.isPlaying, "Editor stayed outside Play Mode");
        return count + " phone scaling / fullscreen / multi-touch checks passed in Edit Mode";
    }

    private static void InvokeFocus(PlayerInputRouter input) => typeof(PlayerInputRouter).GetMethod("OnApplicationFocus", Hidden).Invoke(input, new object[] { false });

    public static string Capture(bool hub, string screen, string path, int width = 2400, int height = 1080, int characterIndex = -1)
    {
        return BeachValidationStorageScope.Run(() =>
        {
            using (var fixture = new Fixture(hub))
            {
                fixture.Resize(width, height, new Rect(80, 24, width - 112, height - 24));
                var safe = fixture.Safe;
                foreach (Transform child in safe)
                {
                    if (child.name.EndsWith("Panel"))
                    {
                        BeachUITransition.Set(child.gameObject, false, true);
                    }
                }

                if (hub)
                {
                    var menu = fixture.Root.GetComponent<BeachMainMenu>();
                    Invoke(menu, "Start");
                    Invoke(fixture.Root.GetComponent<BeachShopUI>(), "Start");
                    if (screen == "CharacterPanel")
                    {
                        ((Button)new SerializedObject(menu).FindProperty("charactersButton").objectReferenceValue).onClick.Invoke();
                    }

                    if (screen == "CharacterPanel" && characterIndex >= 0)
                    {
                        menu.SelectCharacter(characterIndex);
                    }

                    if (screen == "CharacterProfilePanel")
                    {
                        fixture.Root.GetComponent<BeachCharacterProfileUI>().Open(menu.Characters.characters[characterIndex >= 0 ? characterIndex : 3]);
                    }

                    if (screen == "ChapterPanel")
                    {
                        ((Button)new SerializedObject(menu).FindProperty("chapterSelectButton").objectReferenceValue).onClick.Invoke();
                    }

                    if (screen == "ShopPanel")
                    {
                        ((Button)new SerializedObject(menu).FindProperty("weaponReward").objectReferenceValue).onClick.Invoke();
                    }
                }

                if (!hub)
                {
                    var model = new BeachRunModel();
                    model.Begin(11);
                    var view = fixture.Root.GetComponent<BeachRunUI>();
                    var owner = new GameObject("Capture reward controller").AddComponent<BeachRunController>();
                    var rewardProgress = new BeachProgress(150);
                    Field(owner, "rewards", new BeachRewardService(rewardProgress, p => true));
                    owner.Rewards.BeginRun();
                    view.Bind(owner);
                    view.Show(model, new BeachProgress(150), new BeachUpgrade[3]);
                    var avatar = new GameObject("Capture avatar");
                    view.UpdateEncounter(
                        model,
                        "占领信标 1/3 · 靠近光圈完成占领",
                        Vector3.forward * 48,
                        true,
                        3,
                        0,
                        false,
                        null,
                        avatar.transform,
                        Quaternion.identity
                    );
                    var layout = safe.Find("GameplayHUD").GetComponent<BeachControlLayout>();
                    Field(layout, "profile", BeachProfileStore.Load());
                    layout.Apply();
                    safe.Find("GameplayHUD/HealthPanel/HealthTMP").GetComponent<TextMeshProUGUI>().text = "100 / 100";
                    safe.Find("GameplayHUD/CombatHUD/AmmoValue").GetComponent<TextMeshProUGUI>().text = "24 / 30";
                    if (screen == "RevivePanel")
                    {
                        model.OpenRevive();
                        view.Show(model, new BeachProgress(30, crystals: 2), new BeachUpgrade[3]);
                        view.SetReviveOffer(true, true, 2);
                        view.UpdateRevive(15);
                    }

                    if (screen == "UpgradePanel")
                    {
                        model.OpenBuild();
                        view.Show(
                            model,
                            rewardProgress,
                            new[] { BeachBuild.TideRounds, BeachBuild.ElectricEel, BeachBuild.TacticalReload });
                    }

                    if (screen == "ResultPanel" || screen == "VictoryPanel")
                    {
                        model.ClearWave();
                        model.SkipUpgrade();
                        model.ClearWave();
                        model.SkipUpgrade();
                        if (screen == "VictoryPanel")
                        {
                            model.ClearWave();
                        }
                        else
                        {
                            model.Fail();
                        }

                        owner.Rewards.SealResult(model.EarnedCoins);
                        view.Show(model, new BeachProgress(150), new BeachUpgrade[3]);
                    }

                    if (screen == "SupplyPanel")
                    {
                        var supplyAvatar = new GameObject("Supply capture avatar");
                        var combat = supplyAvatar.AddComponent<PlayerCombat>();
                        var hp = supplyAvatar.AddComponent<Health>();
                        var ledger = (WeaponAmmo)typeof(PlayerCombat).GetField("ammo", Hidden).GetValue(combat);
                        ledger.Reset(30, 50);
                        Invoke(hp, "Awake");
                        hp.TakeDamage(30);
                        var refuge = supplyAvatar.AddComponent<PlayerWaterRefuge>();
                        model.OpenSupply();
                        view.Show(model, new BeachProgress(30), new BeachUpgrade[3]);
                        view.ShowSupply(combat, hp, refuge, "每次购买一项 · 钱包 30 金币", false, 30);
                    }
                    else if (screen == "AdPlaceholderPanel")
                    {
                        view.ShowAdPlaceholder();
                    }
                }

                string panelName = screen == "ControlPreferences" ? "ControlLayoutPanel" : screen == "VictoryPanel" ? "ResultPanel" : screen;
                if (screen != "GameplayHUD" && screen != "Home")
                {
                    BeachUITransition.Set(safe.Find(panelName).gameObject, true, true);
                }

                if (panelName == "ControlLayoutPanel")
                {
                    var settings = fixture.Root.GetComponentInChildren<BeachLayoutEditor>(true);
                    var profile = BeachProfileStore.Load();
                    profile.dualFire = true;
                    settings.Open(profile);
                    if (screen == "ControlPreferences")
                    {
                        settings.ShowPreferences(true);
                    }
                }

                fixture.Layout();
                foreach (var roster in fixture.Root.GetComponentsInChildren<BeachRosterStrip>(true))
                {
                    roster.Layout();
                }

                if (hub && screen == "CharacterPanel")
                {
                    fixture.Root.GetComponentInChildren<BeachRosterStrip>(true).Show(Mathf.Max(0, characterIndex));
                }

                fixture.Camera.Render();
                var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
                var previous = RenderTexture.active;
                try
                {
                    RenderTexture.active = fixture.Texture;
                    image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    image.Apply();
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                    System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active = previous;
                    UnityEngine.Object.DestroyImmediate(image);
                }

                return path;
            }
        });
    }

    public static string TypographyReport()
    {
        return BeachValidationStorageScope.Run(() =>
        {
            var report = new System.Text.StringBuilder();
            int checkedLabels = 0;
            foreach (bool hub in new[] { true, false })
            {
                using (var fixture = new Fixture(hub))
                {
                    foreach (var resolution in new[] {
                        new Vector2Int(1920, 1080),
                        new Vector2Int(2712, 1220),
                        new Vector2Int(3200, 1440)
                    })
                    {
                        fixture.Resize(resolution.x, resolution.y, new Rect(80, 24, resolution.x - 112, resolution.y - 24));
                        foreach (Transform child in fixture.Safe)
                        {
                            if (child.name.EndsWith("Panel"))
                            {
                                BeachUITransition.Set(child.gameObject, false, true);
                            }
                        }

                        foreach (Transform panel in fixture.Safe)
                        {
                            if (!panel.name.EndsWith("Panel") && panel.name != "Home") continue;
                            BeachUITransition.Set(panel.gameObject, true, true);
                            var settings = panel.GetComponent<BeachLayoutEditor>();
                            if (settings != null)
                            {
                                settings.Open(new BeachProfile { dualFire = true });
                                settings.ShowPreferences(true);
                            }

                            fixture.Layout();
                            foreach (var roster in panel.GetComponentsInChildren<BeachRosterStrip>(true))
                            {
                                roster.Layout();
                            }

                            Canvas.ForceUpdateCanvases();
                            foreach (var text in panel.GetComponentsInChildren<TextMeshProUGUI>(false))
                            {
                                text.ForceMeshUpdate();
                                checkedLabels++;
                                if (text.isTextOverflowing)
                                {
                                    report.AppendLine((hub ? "hub" : "battle") + " " + resolution + " " + panel.name + "/" + text.transform.parent.name + "/" + text.name + " " + ((RectTransform)text.transform).rect.size + " font=" + text.fontSize + " " + text.text.Replace("\n", "|"));
                                }
                            }

                            BeachUITransition.Set(panel.gameObject, false, true);
                        }
                    }
                }
            }

            System.IO.File.WriteAllText(".utmp/controls-ui/typography.txt", report.ToString());
            if (report.Length > 0) throw new InvalidOperationException("Typography overflow: " + report);
            return checkedLabels + " labels passed: no overflow at desktop / 1.5K / 2K sizes";
        });
    }

    public static string FeedbackRegression()
    {
        return BeachValidationStorageScope.Run(() =>
        {
            int count = 0;
            Action<bool, string> check = (ok, label) =>
            {
                if (!ok) throw new InvalidOperationException(label);
                count++;
            };
            using (var fixture = new Fixture(false))
            {
                var view = fixture.Root.GetComponent<BeachRunUI>();
                var fields = new SerializedObject(view);
                var owner = new GameObject("Feedback UI owner").AddComponent<BeachRunController>();
                var bank = new BeachProgress(1000, crystals: 2);
                Field(owner, "rewards", new BeachRewardService(bank, p => true));
                owner.Rewards.BeginRun();
                view.Bind(owner);
                foreach (var size in new[] {
                    new Vector2Int(1280, 720),
                    new Vector2Int(2400, 1080),
                    new Vector2Int(3200, 1440)
                })
                {
                    foreach (string panel in new[] { "ResultPanel", "UpgradePanel", "RevivePanel" })
                    {
                        BeachUITransition.Set(fixture.Safe.Find(panel).gameObject, false, true);
                    }

                    fixture.Resize(size.x, size.y, new Rect(70, 24, size.x - 96, size.y - 24));
                    foreach (int chapter in new[] { 1, 25 })
                    {
                        var model = new BeachRunModel();
                        model.Begin(chapter);
                        model.ClearWave();
                        model.CompleteBuild();
                        model.ClearWave();
                        model.CompleteBuild();
                        model.ClearWave();
                        owner.Rewards.SealResult(model.EarnedCoins);
                        view.Show(model, bank, new BeachBuild[3]);
                        BeachUITransition.Set(fixture.Safe.Find("ResultPanel").gameObject, true, true);
                        fixture.Layout();
                        fixture.Camera.Render();
                        var buttons = new Button[4];
                        int index = 0;
                        foreach (string key in new[] { "restartButton", "resultAdButton", "resultMenuButton", "resultUpgradeButton" })
                        {
                            buttons[index++] = (Button)fields.FindProperty(key).objectReferenceValue;
                        }

                        for (int i = 0; i < buttons.Length; i++)
                        {
                            var bounds = fixture.Pixels((RectTransform)buttons[i].transform);
                            for (int j = i + 1; j < buttons.Length; j++)
                            {
                                check(
                                    !bounds.Overlaps(fixture.Pixels((RectTransform)buttons[j].transform)),
                                    "Result actions overlap " + size + " " + buttons[i].name + "/" + buttons[j].name
                                );
                            }

                            var hit = fixture.Raycast(bounds.center);
                            check(
                                hit != null && hit.GetComponentInParent<Button>() == buttons[i],
                                "Result action cannot receive its own touch " + buttons[i].name
                            );
                        }

                        foreach (var label in fixture.Safe.Find("ResultPanel").GetComponentsInChildren<TextMeshProUGUI>(false))
                        {
                            label.ForceMeshUpdate();
                            check(!label.isTextOverflowing, "Result text overflow: " + label.name);
                        }
                    }

                    var upgrade = new BeachRunModel();
                    upgrade.Begin();
                    upgrade.ClearWave();
                    for (int first = 0; first < 12; first += 3)
                    {
                        view.Show(upgrade, bank, new[] { (BeachBuild)first, (BeachBuild)(first + 1), (BeachBuild)(first + 2) });
                        BeachUITransition.Set(fixture.Safe.Find("UpgradePanel").gameObject, true, true);
                        fixture.Layout();
                        foreach (var label in fixture.Safe.Find("UpgradePanel").GetComponentsInChildren<TextMeshProUGUI>(false))
                        {
                            label.ForceMeshUpdate();
                            check(!label.isTextOverflowing, "Build text overflow: " + label.text);
                        }
                    }

                    var revive = new BeachRunModel();
                    revive.Begin();
                    revive.OpenRevive();
                    view.Show(revive, bank, new BeachBuild[3]);
                    var crystalButton = (Button)fields.FindProperty("reviveButton").objectReferenceValue;
                    view.SetReviveOffer(true, true, 1);
                    check(!crystalButton.interactable, "One crystal cannot buy rescue");
                    view.SetReviveOffer(true, true, 2);
                    check(
                        crystalButton.interactable && crystalButton.GetComponentInChildren<TextMeshProUGUI>().text.Contains("2 海晶"),
                        "Rescue shows two-crystal price"
                    );
                    BeachUITransition.Set(fixture.Safe.Find("RevivePanel").gameObject, true, true);
                    fixture.Layout();
                    foreach (var label in fixture.Safe.Find("RevivePanel").GetComponentsInChildren<TextMeshProUGUI>(false))
                    {
                        label.ForceMeshUpdate();
                        check(!label.isTextOverflowing, "Available revive text overflow: " + label.text);
                    }
                }

                var crab = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/Charge.prefab"));
                try
                {
                    foreach (var direction in new[] { Vector3.back, Vector3.left, Vector3.right })
                    {
                        crab.GetComponent<EnemyAI>().ArchetypeFace(direction);
                        check(Vector3.Dot(crab.transform.forward, direction) > 0.999f, "Charge did not face locked direction");
                        var bones = crab.GetComponentsInChildren<Transform>();
                        var brow = bones.Single(t => t.name == "Eyebrow.L");
                        var head = bones.Single(t => t.name == "Head");
                        Vector3 front = brow.position - head.position;
                        front.y = 0;
                        check(Vector3.Dot(front.normalized, direction) > 0.5f, "Crab visual front opposes charge");
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(crab);
                }
            }

            var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
            var stored = BeachProfileStore.Load();
            BeachProgressStore.Load(stored, catalog);
            stored.selectedCharacter = "default";
            check(BeachProfileStore.Save(stored), "Save restored selection in isolated store");
            using (var fixture = new Fixture(true))
            {
                var menu = fixture.Root.GetComponent<BeachMainMenu>();
                Invoke(menu, "Start");
                Invoke(fixture.Root.GetComponent<BeachShopUI>(), "Start");
                check(
                    menu.Profile.selectedCharacter == "default" && menu.OwnsCharacter(0),
                    "Restored Arisa selection survives menu startup"
                );
                ((Button)new SerializedObject(menu).FindProperty("charactersButton").objectReferenceValue).onClick.Invoke();
                fixture.Layout();
                var strip = fixture.Safe.Find("CharacterPanel").GetComponentInChildren<BeachRosterStrip>(true);
                check(strip.content.Cast<Transform>().Count(t => t.gameObject.activeSelf) == 12, "Collection shows all twelve cards");
                var menuFields = new SerializedObject(menu);
                string walletBefore = BeachSaveRepository.Encode(menu.Progress);
                for (int i = 0; i < 3; i++)
                {
                    check(
                        ((Button)menuFields.FindProperty("characterButtons").GetArrayElementAtIndex(i).objectReferenceValue).gameObject.activeSelf && menu.PurchaseCharacter(i) && menu.Profile.selectedCharacter == catalog.characters[i].id && catalog.Find(catalog.characters[i].id) != null,
                        "Restored character can be selected " + i
                    );
                }

                check(
                    BeachSaveRepository.Encode(menu.Progress) == walletBefore,
                    "Restored starter selection preserves wallet and ownership bits"
                );
            }

            return count + " feedback regression checks passed in Edit Mode";
        });
    }

    public static string RestoredRoster()
    {
        return BeachValidationStorageScope.Run(() =>
        {
            int checks = 0;
            Action<bool, string> check = (valid, label) =>
            {
                if (!valid) throw new InvalidOperationException(label);
                checks++;
            };
            using (var fixture = new Fixture(true))
            {
                var menu = fixture.Root.GetComponent<BeachMainMenu>();
                Invoke(menu, "Start");
                Invoke(fixture.Root.GetComponent<BeachShopUI>(), "Start");
                ((Button)new SerializedObject(menu).FindProperty("charactersButton").objectReferenceValue).onClick.Invoke();
                var buttons = (Button[])typeof(BeachMainMenu).GetField("characterButtons", Hidden).GetValue(menu);
                check(buttons.Length == 12 && buttons.All(b => b.gameObject.activeSelf), "All twelve collection cards are visible");
                string wallet = BeachSaveRepository.Encode(menu.Progress);
                foreach (var size in new[] {
                    new Vector2Int(1920, 1080),
                    new Vector2Int(2712, 1220),
                    new Vector2Int(1440, 1080)
                })
                {
                    fixture.Resize(size.x, size.y, new Rect(0, 0, size.x, size.y));
                    for (int i = 0; i < 3; i++)
                    {
                        buttons[i].onClick.Invoke();
                        fixture.Layout();
                        check(
                            menu.Profile.selectedCharacter == menu.Characters.characters[i].id,
                            "Actual restored card click selects " + i
                        );
                        check(
                            BeachProfileStore.Load().selectedCharacter == menu.Characters.characters[i].id,
                            "Restored selection survives reload " + i
                        );
                        check(BeachSaveRepository.Encode(menu.Progress) == wallet, "Selection preserves wallet and ownership bits " + i);
                        check(
                            buttons[i].transform.Find("Portrait").GetComponent<Image>().sprite == menu.Characters.characters[i].portrait,
                            "Restored portrait " + i
                        );
                        var text = buttons[i].GetComponentInChildren<TextMeshProUGUI>();
                        text.ForceMeshUpdate();
                        check(!text.isTextOverflowing, "Card text fits " + i + "/" + size);
                        fixture.Root.GetComponent<BeachCharacterProfileUI>().Open(menu.Characters.characters[i]);
                        fixture.Layout();
                        foreach (var label in fixture.Safe.Find("CharacterProfilePanel").GetComponentsInChildren<TextMeshProUGUI>(false))
                        {
                            label.ForceMeshUpdate();
                            check(!label.isTextOverflowing, "Dossier text fits: " + label.text);
                        }

                        BeachUITransition.Set(fixture.Safe.Find("CharacterProfilePanel").gameObject, false, true);
                    }
                }
            }

            return checks + " restored roster selection/persistence/portrait/typography checks; isolated storage only";
        });
    }

    public static string CharacterTypographyReport()
    {
        return BeachValidationStorageScope.Run(() =>
        {
            int count = 0;
            var report = new List<string>();
            using (var fixture = new Fixture(true))
            {
                var menu = fixture.Root.GetComponent<BeachMainMenu>();
                var shop = fixture.Root.GetComponent<BeachShopUI>();
                Invoke(menu, "Start");
                Invoke(shop, "Start");
                foreach (var size in new[] {
                    new Vector2Int(960, 540),
                    new Vector2Int(1920, 1080),
                    new Vector2Int(2400, 1080),
                    new Vector2Int(3200, 1440)
                })
                {
                    fixture.Resize(size.x, size.y, new Rect(32, 12, size.x - 48, size.y - 12));
                    foreach (bool owned in new[] { false, true })
                    {
                        Field(menu, "progress", new BeachProgress(1000, characters: owned ? 4095 : 1, crystals: 100));
                        foreach (var entry in menu.Characters.characters.Where(e => e.Available))
                        {
                            Field(menu, "selectedCharacter", Array.IndexOf(menu.Characters.characters, entry));
                            Invoke(menu, "RenderCharacter");
                            foreach (Transform panel in fixture.Safe)
                            {
                                if (panel.name.EndsWith("Panel"))
                                {
                                    BeachUITransition.Set(panel.gameObject, false, true);
                                }
                            }

                            var collection = fixture.Safe.Find("CharacterPanel");
                            BeachUITransition.Set(collection.gameObject, true, true);
                            fixture.Layout();
                            var strip = collection.GetComponentInChildren<BeachRosterStrip>();
                            int index = Array.IndexOf(menu.Characters.characters, entry);
                            strip.Show(index);
                            Rect card = fixture.Pixels((RectTransform)strip.content.GetChild(index));
                            Rect viewport = fixture.Pixels(strip.viewport);
                            if (card.xMin < viewport.xMin - 1f || card.xMax > viewport.xMax + 1f)
                            {
                                report.Add(size + " selected card clipped: " + entry.id);
                            }

                            InspectTypography(collection, size + " collection " + entry.id + " owned=" + owned, ref count, report);
                        }

                        BeachUITransition.Set(fixture.Safe.Find("CharacterPanel").gameObject, false, true);
                        shop.Open();
                        BeachUITransition.Set(fixture.Safe.Find("ShopPanel").gameObject, true, true);
                        fixture.Layout();
                        InspectTypography(fixture.Safe.Find("ShopPanel"), size + " shop owned=" + owned, ref count, report);
                    }
                }
            }

            System.IO.Directory.CreateDirectory("Docs/Testing/CharacterPrices-20261009");
            string result = count + " rendered character/shop labels checked; overflow=" + report.Count + "\n" + string.Join("\n", report);
            System.IO.File.WriteAllText("Docs/Testing/CharacterPrices-20261009/CharacterTypography.txt", result);
            return result;
        });
    }

    public static string CharacterDossiers()
    {
        return BeachValidationStorageScope.Run(() =>
        {
            int checks = 0;
            int labels = 0;
            var errors = new List<string>();
            Action<bool, string> check = (ok, text) =>
            {
                if (!ok) throw new InvalidOperationException(text);
                checks++;
            };
            using (var fixture = new Fixture(true))
            {
                var menu = fixture.Root.GetComponent<BeachMainMenu>();
                Invoke(menu, "Start");
                var dossier = fixture.Root.GetComponent<BeachCharacterProfileUI>();
                Invoke(dossier, "Start");
                var menuFields = new SerializedObject(menu);
                var cards = menuFields.FindProperty("characterButtons");
                Field(menu, "progress", new BeachProgress(characters: 4095));
                ((Button)menuFields.FindProperty("charactersButton").objectReferenceValue).onClick.Invoke();
                foreach (var size in new[] {
                    new Vector2Int(960, 540),
                    new Vector2Int(1600, 900),
                    new Vector2Int(2400, 1080),
                    new Vector2Int(1440, 1080)
                })
                {
                    fixture.Resize(size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24));
                    foreach (var entry in menu.Characters.characters.Where(e => e.Available))
                    {
                        int i = Array.IndexOf(menu.Characters.characters, entry);
                        ((Button)cards.GetArrayElementAtIndex(i).objectReferenceValue).onClick.Invoke();
                        fixture.Layout();
                        check(
                            menu.Profile.selectedCharacter == entry.id && BeachProfileStore.Load().selectedCharacter == entry.id,
                            "One unlocked-card click equips " + entry.id
                        );
                        ((Button)menuFields.FindProperty("characterInfo").objectReferenceValue).onClick.Invoke();
                        BeachUITransition.Set(fixture.Safe.Find("CharacterProfilePanel").gameObject, true, true);
                        fixture.Layout();
                        var panel = fixture.Safe.Find("CharacterProfilePanel");
                        var close = panel.Find("Card/Close").GetComponent<Button>();
                        InspectTypography(panel, size + " dossier " + entry.id, ref labels, errors);
                        check(
                            panel.Find("Card/Skill").GetComponent<TextMeshProUGUI>().text.Contains(BeachCharacterAbilities.Get(entry.id).Title),
                            "Dossier skill matches actual ability " + entry.id
                        );
                        fixture.Camera.Render();
                        var hit = fixture.Raycast(fixture.Pixels((RectTransform)close.transform).center);
                        check(hit != null && hit.GetComponentInParent<Button>() == close, "Dossier return receives touch " + size);
                        close.onClick.Invoke();
                        check(!dossier.IsOpen, "Dossier closes into collection");
                    }
                }

                bool developer = EditorUserBuildSettings.development;
                try
                {
                    EditorUserBuildSettings.development = false;
                    Field(menu, "progress", new BeachProgress(crystals: 100));
                    string previous = menu.Profile.selectedCharacter;
                    menu.SelectCharacter(4);
                    check(
                        menu.Profile.selectedCharacter == previous && menu.Progress.Crystals == 100,
                        "Locked card is preview only, never an automatic purchase"
                    );
                }
                finally
                {
                    EditorUserBuildSettings.development = developer;
                }
            }

            if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
            return checks + " dossier/card/touch checks; " + labels + " labels fit across four aspect ratios; no Play Mode.";
        });
    }

    internal static void InspectTypography(Transform panel, string state, ref int count, List<string> report)
    {
        foreach (var text in panel.GetComponentsInChildren<TextMeshProUGUI>(false))
        {
            text.ForceMeshUpdate();
            count++;
            var rect = text.rectTransform.rect;
            bool outside = text.textInfo.characterInfo.Take(text.textInfo.characterCount).Any(c => c.isVisible && (c.bottomLeft.x < rect.xMin - 1f || c.topRight.x > rect.xMax + 1f || c.bottomLeft.y < rect.yMin - 1f || c.topRight.y > rect.yMax + 1f));
            if (text.isTextOverflowing || outside)
            {
                report.Add(state + " " + text.transform.parent.name + "/" + text.name + " rect=" + rect.size + " font=" + text.fontSize + " content=" + text.text.Replace("\n", "|"));
            }
        }
    }

    public static string DynamicTypographyReport()
    {
        return BeachValidationStorageScope.Run(() =>
        {
            int count = 0;
            using (var fixture = new Fixture(false))
            {
                var view = fixture.Root.GetComponent<BeachRunUI>();
                var fields = new SerializedObject(view);
                var actor = new GameObject("Dynamic text avatar");
                var combat = actor.AddComponent<PlayerCombat>();
                var health = actor.AddComponent<Health>();
                Invoke(health, "Awake");
                health.TakeDamage(30);
                ((WeaponAmmo)typeof(PlayerCombat).GetField("ammo", Hidden).GetValue(combat)).Reset(30, 50);
                var refuge = actor.AddComponent<PlayerWaterRefuge>();
                var ads = actor.AddComponent<BeachRewardedAds>();
                foreach (var resolution in new[] {
                    new Vector2Int(1920, 1080),
                    new Vector2Int(2712, 1220),
                    new Vector2Int(3200, 1440)
                })
                {
                    fixture.Resize(resolution.x, resolution.y, new Rect(80, 24, resolution.x - 112, resolution.y - 24));
                    foreach (string screen in new[] { "SupplyPanel", "RevivePanel", "AdPlaceholderPanel", "GameplayHUD" })
                    {
                        var model = new BeachRunModel();
                        model.Begin(11);
                        if (screen == "SupplyPanel")
                        {
                            model.OpenSupply();
                        }

                        if (screen == "RevivePanel")
                        {
                            model.OpenRevive();
                        }

                        view.Show(model, new BeachProgress(30), new BeachUpgrade[3]);
                        if (screen == "SupplyPanel")
                        {
                            view.ShowSupply(combat, health, refuge, "每次购买一项 · 钱包 30 金币", false, 30);
                        }

                        if (screen == "RevivePanel")
                        {
                            view.SetReviveOffer(true, false, 30);
                            view.UpdateRevive(15);
                        }

                        if (screen == "AdPlaceholderPanel")
                        {
                            view.ShowRewardAd();
                            ((TextMeshProUGUI)fields.FindProperty("adDetail").objectReferenceValue).text = ads.ConsentNotice;
                        }

                        if (screen == "GameplayHUD")
                        {
                            var hud = fixture.Safe.Find(screen);
                            hud.Find("CombatHUD/AmmoValue").GetComponent<TextMeshProUGUI>().text = "90 / 90";
                            hud.Find("CombatHUD/ReserveValue").GetComponent<TextMeshProUGUI>().text = "备弹 900";
                            view.UpdateEncounter(
                                model,
                                "占领信标 3/3 · 站进蓝色大圈守住信标",
                                Vector3.forward * 999,
                                true,
                                3,
                                0,
                                false,
                                null,
                                actor.transform,
                                Quaternion.identity
                            );
                        }

                        BeachUITransition.Set(fixture.Safe.Find(screen).gameObject, true, true);
                        fixture.Layout();
                        foreach (var label in fixture.Safe.Find(screen).GetComponentsInChildren<TextMeshProUGUI>(false))
                        {
                            label.ForceMeshUpdate();
                            count++;
                            if (label.isTextOverflowing)
                            {
                                throw new InvalidOperationException("Dynamic text overflow " + resolution + " " + screen + "/" + label.name + ": " + label.text);
                            }
                        }

                        BeachUITransition.Set(fixture.Safe.Find(screen).gameObject, false, true);
                    }
                }
            }

            return count + " dynamic supply prices / paid rescue / ad consent / ammo labels fit desktop, 1.5K and 2K";
        });
    }

    internal sealed class Fixture : IDisposable
    {
        private readonly Scene original;
        private readonly Scene scene;
        private readonly Canvas[] sourceCanvases;
        private readonly bool[] canvasEnabled;
        private readonly CursorLockMode cursor;
        private readonly bool cursorVisible;
        private readonly bool mouseSimulation;
        private readonly float previousTimeScale;
        public readonly GameObject Root;
        public readonly Camera Camera;
        public readonly Canvas Canvas;
        public readonly RectTransform Safe;
        public readonly EventSystem Events;

        public RenderTexture Texture { get; private set; }

        public Fixture(bool hub)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
            original = SceneManager.GetActiveScene();
            cursor = Cursor.lockState;
            cursorVisible = Cursor.visible;
            mouseSimulation = Input.simulateMouseWithTouches;
            previousTimeScale = Time.timeScale;
            var sourceScene = SceneManager.GetSceneByPath(hub ? BeachHubSetup.HubPath : "Assets/Scenes/SampleScene.unity");
            var source = hub ? Single<BeachMainMenu>(sourceScene).gameObject : Single<BeachRunUI>(sourceScene).gameObject;
            sourceCanvases = UnityEngine.Object.FindObjectsOfType<Canvas>(true).Where(c => c.isRootCanvas).ToArray();
            canvasEnabled = sourceCanvases.Select(c => c.enabled).ToArray();
            foreach (var canvas in sourceCanvases)
            {
                canvas.enabled = false;
            }

            try
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            }
            catch
            {
                for (int i = 0; i < sourceCanvases.Length; i++)
                {
                    sourceCanvases[i].enabled = canvasEnabled[i];
                }

                throw;
            }

            SceneManager.SetActiveScene(scene);
            Root = UnityEngine.Object.Instantiate(source);
            Root.name = "Phone UI disposable fixture";
            Canvas = Root.GetComponent<Canvas>();
            Canvas.enabled = true;
            Camera = new GameObject("Phone preview camera").AddComponent<Camera>();
            var sourceCamera = sourceScene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)).First();
            Camera.CopyFrom(sourceCamera);
            Camera.transform.SetPositionAndRotation(sourceCamera.transform.position, sourceCamera.transform.rotation);
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.worldCamera = Camera;
            Canvas.planeDistance = Camera.nearClipPlane + 0.3f;
            Safe = (RectTransform)Root.transform.Find("SafeArea");
            // PointerEventData holds this fixture's EventSystem directly; Edit Mode does not register it globally.
            Events = new GameObject("Phone preview events").AddComponent<EventSystem>();
        }

        public void Resize(int width, int height, Rect safePixels)
        {
            Camera.targetTexture = null;
            if (Texture != null)
            {
                Texture.Release();
                UnityEngine.Object.DestroyImmediate(Texture);
            }

            Texture = new RenderTexture(width, height, 24);
            Camera.targetTexture = Texture;
            Camera.aspect = width / (float)height;
            // In Edit Mode there is no frame loop to refresh the native root-canvas pixel rectangle.
            Canvas.renderMode = RenderMode.WorldSpace;
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.worldCamera = Camera;
            Invoke(Root.GetComponent<CanvasScaler>(), "Handle");
            Canvas.ForceUpdateCanvases();
            Safe.anchorMin = new Vector2(safePixels.xMin / width, safePixels.yMin / height);
            Safe.anchorMax = new Vector2(safePixels.xMax / width, safePixels.yMax / height);
            Safe.offsetMin = Safe.offsetMax = Vector2.zero;
            Layout();
        }

        public void Layout()
        {
            Canvas.ForceUpdateCanvases();
            var hud = Root.GetComponent<BeachHUDLayout>();
            if (hud != null)
            {
                Invoke(hud, "LateUpdate");
            }

            var cards = Root.GetComponent<BeachMobilePanelLayout>();
            if (cards != null)
            {
                Invoke(cards, "LateUpdate");
            }

            foreach (var modal in Root.GetComponentsInChildren<BeachFullScreenModal>(true))
            {
                modal.Refresh();
            }

            foreach (var touch in Root.GetComponentsInChildren<BeachTouchHitArea>(true))
            {
                touch.Refresh();
            }

            Canvas.ForceUpdateCanvases();
        }

        public Rect Pixels(RectTransform item)
        {
            var corners = new Vector3[4];
            item.GetWorldCorners(corners);
            Vector2 low = RectTransformUtility.WorldToScreenPoint(Camera, corners[0]);
            Vector2 high = RectTransformUtility.WorldToScreenPoint(Camera, corners[2]);
            return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
        }

        public PointerEventData Pointer(int id, Vector2 point) => new PointerEventData(Events) {
            pointerId = id,
            button = PointerEventData.InputButton.Left,
            position = point,
            pointerPressRaycast = new RaycastResult {
                module = Root.GetComponent<GraphicRaycaster>()
            }
        };

        public GameObject Raycast(Vector2 point)
        {
            var hits = new List<RaycastResult>();
            foreach (var raycaster in Root.GetComponentsInChildren<GraphicRaycaster>())
            {
                raycaster.Raycast(Pointer(90, point), hits);
            }

            return hits.OrderByDescending(h => h.sortingOrder).ThenByDescending(h => h.depth).ThenBy(h => h.distance).Select(h => h.gameObject).FirstOrDefault();
        }

        public void Dispose()
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            if (Texture != null)
            {
                Texture.Release();
                UnityEngine.Object.DestroyImmediate(Texture);
            }

            for (int i = 0; i < sourceCanvases.Length; i++)
            {
                sourceCanvases[i].enabled = canvasEnabled[i];
            }

            Input.simulateMouseWithTouches = mouseSimulation;
            Cursor.lockState = cursor;
            Cursor.visible = cursorVisible;
            Time.timeScale = previousTimeScale;
        }
    }
}
