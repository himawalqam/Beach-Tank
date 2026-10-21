using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public static class BeachLoopValidation
{
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    [MenuItem("Tools/Beach Game/Validate Loop and Mobile UI (No Play Mode)")]
    private static void Menu() => Debug.Log(Run());

    public static string Run()
    {
        return BeachValidationStorageScope.Run(RunIsolated);
    }

    private static string RunIsolated()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        int checks = 0;
        Action<bool, string> check = (condition, name) =>
        {
            if (!condition) throw new InvalidOperationException("Beach check: " + name);
            checks++;
        };
        var run = new BeachRunModel();
        var bank = new BeachProgress();
        check(run.Phase == BeachRunPhase.Menu, "Starts at menu");
        check(run.ClearWave() == 0 && !run.Choose(BeachUpgrade.Damage), "No rewards outside combat");
        run.Begin();
        check(run.Wave == 1 && run.LandCount == 3 && run.WaterCount == 0, "First finite land wave");
        check(run.Pause() && !run.Pause() && run.ClearWave() == 0, "Pause blocks combat completion");
        check(run.Resume() && !run.Resume(), "Resume is idempotent");
        bank.AddCoins(run.ClearWave());
        check(run.Phase == BeachRunPhase.Upgrade && run.CompletedWaves == 1 && bank.Coins == 8, "First clear banks 8 coins");
        check(run.ClearWave() == 0 && run.EarnedCoins == 8, "Duplicate clear cannot duplicate reward");
        check(!run.Choose((BeachUpgrade)100), "Invalid upgrade rejected");
        var choices = new BeachUpgrade[3];
        run.GetChoices(choices, new System.Random(7));
        check(new HashSet<BeachUpgrade>(choices).Count == 3, "Three unique free choices");
        check(run.Choose(BeachUpgrade.Damage) && run.Wave == 2 && run.Level(BeachUpgrade.Damage) == 1, "Upgrade begins next wave");
        check(!run.Choose(BeachUpgrade.Magazine), "Double click cannot choose twice");
        check(run.LandCount == 4 && run.WaterCount == 0, "Opening patrol second stage has four land enemies");
        bank.AddCoins(run.ClearWave());
        check(run.EarnedCoins == 20 && bank.Coins == 20, "Rewards accumulate");
        run.Choose(BeachUpgrade.Magazine);
        check(run.Level(BeachUpgrade.Damage) == 1 && run.Level(BeachUpgrade.Magazine) == 1, "Previous buffs retained");
        check(run.LandCount == 5 && run.WaterCount == 1 && run.BossTier == 0, "Opening patrol ends with mixed land and water pressure");
        bank.AddCoins(run.ClearWave());
        check(run.Phase == BeachRunPhase.Victory && run.CompletedWaves == 3 && bank.Coins == 40, "Finite victory and exact total");
        check(run.ClearWave() == 0 && !run.Pause(), "Victory cannot award again");
        run.Fail();
        check(run.Phase == BeachRunPhase.Victory, "Late death cannot overwrite finalized victory");
        run.Begin();
        check(run.EarnedCoins == 0 && run.Level(BeachUpgrade.Damage) == 0 && bank.Coins == 40, "Restart resets run, not bank");
        bank.AddCoins(run.ClearWave());
        run.Choose(BeachUpgrade.Reload);
        run.Fail();
        check(run.Phase == BeachRunPhase.Defeat && run.EarnedCoins == 8 && bank.Coins == 48, "Failure keeps cleared-wave rewards");
        check(run.ClearWave() == 0, "No incomplete-wave reward on failure");
        check(!bank.BuyMastery() && bank.Coins == 48, "Cannot buy without funds");
        bank.AddCoins(100);
        check(
            bank.BuyMastery() && bank.Mastery(0) == 1 && bank.Coins == 48 && bank.UpgradeCost == 200,
            "Permanent upgrade price and effect"
        );
        check(!new BeachProgress(10000, mastery: new[] { 3, 0, 0, 0 }).BuyMastery(), "Permanent upgrade has a cap");
        check(new BeachProgress(-20, 100).Coins == 1250 && new BeachProgress(-20, 100).Mastery(0) == 0, "Invalid save values clamped");
        var capped = new BeachProgress(int.MaxValue);
        capped.AddCoins(100);
        check(capped.Coins == int.MaxValue, "Wallet does not overflow");
        var source = GameObject.Find("BeachGameUI");
        check(source != null && UnityEngine.Object.FindObjectsOfType<BeachRunController>(true).Length == 1, "One scene loop owner");
        var scaler = source.GetComponent<UnityEngine.UI.CanvasScaler>();
        check(
            scaler.uiScaleMode == UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize && scaler.referenceResolution == new Vector2(1600, 900) && scaler.matchWidthOrHeight == 1f && source.GetComponent<BeachHUDLayout>() != null,
            "Phone HUD scales with the screen's short dimension"
        );
        int eventSystems = 0;
        foreach (var events in UnityEngine.Object.FindObjectsOfType<EventSystem>(true))
        {
            if (events.gameObject.scene == source.scene)
            {
                eventSystems++;
            }
        }

        check(
            source.GetComponent<UnityEngine.UI.GraphicRaycaster>() != null && eventSystems == 1,
            "One battle EventSystem and UI raycaster"
        );
        var sourceView = source.GetComponent<BeachRunUI>();
        foreach (string name in new[] {
            "startButton",
            "pauseButton",
            "resumeButton",
            "restartButton",
            "menuAdButton",
            "resultAdButton",
            "closeAdButton"
        })
        {
            check(Ref<UnityEngine.UI.Button>(sourceView, name) != null, "Wired " + name);
        }

        var sourceInput = UnityEngine.Object.FindObjectOfType<PlayerInputRouter>();
        foreach (Type type in new[] {
            typeof(PlayerController),
            typeof(PlayerCombat),
            typeof(CameraFollow)
        })
        {
            check(
                Ref<PlayerInputRouter>(UnityEngine.Object.FindObjectOfType(type), "inputSource") == sourceInput,
                "Shared input " + type.Name
            );
        }

        var hud = UnityEngine.Object.FindObjectOfType<CombatHUD>(true);
        var ammoRect = (RectTransform)hud.transform;
        check(
            ammoRect.anchorMin == new Vector2(0.5f, 0) && ammoRect.anchorMax == ammoRect.anchorMin && Mathf.Approximately(ammoRect.pivot.x, 0.5f),
            "Ammo anchored at bottom center"
        );
        var reload = Ref<UnityEngine.UI.Image>(hud, "reloadFill");
        check(
            reload.type == UnityEngine.UI.Image.Type.Filled && reload.fillMethod == UnityEngine.UI.Image.FillMethod.Radial360,
            "One radial filled reload image"
        );
        check(source.GetComponentsInChildren<BeachTouchControl>(true).Length == 9, "Movement, look, legacy run and optional second fire");
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BeachGameSetup.FontPath);
        check(
            font.atlasPopulationMode == AtlasPopulationMode.Dynamic && font.sourceFontFile != null && font.fallbackFontAssetTable.Count == 1,
            "Complete-source dynamic font with shared CJK fallback"
        );
        bool glyphsCovered = true;
        foreach (var text in source.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            foreach (char c in text.text)
            {
                if (!char.IsControl(c) && !font.HasCharacter(c))
                {
                    glyphsCovered = false;
                }
            }
        }

        check(glyphsCovered, "All authored UI glyphs covered");
        Scene original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        float timeScale = Time.timeScale;
        CursorLockMode cursor = Cursor.lockState;
        bool cursorVisible = Cursor.visible;
        bool mouseSimulation = Input.simulateMouseWithTouches;
        try
        {
            SceneManager.SetActiveScene(scene);
            var clone = UnityEngine.Object.Instantiate(source);
            var view = clone.GetComponent<BeachRunUI>();
            var controller = new GameObject("SyntheticLoop").AddComponent<BeachRunController>();
            Field(controller, "view", view);
            Field(controller, "ads", controller.gameObject.AddComponent<BeachRewardedAds>());
            var syntheticBank = new BeachProgress(160);
            Field(controller, "progress", syntheticBank);
            view.Bind(controller);
            var preview = new BeachRunModel();
            view.Show(preview, syntheticBank, choices);
            check(
                Ref<GameObject>(view, "menuPanel").activeSelf && !Ref<GameObject>(view, "gameplayHud").activeSelf,
                "Menu hides combat input regions"
            );
            for (int i = 0; i < 5; i++)
            {
                var button = Ref<UnityEngine.UI.Button>(view, "menuAdButton");
                button.onClick.Invoke();
                check(!button.gameObject.activeSelf && !view.AdPlaceholderOpen, "Unused ad entry is hidden and inert");
                check(syntheticBank.Coins == 160, "Hidden ad entry cannot mutate wallet");
            }

            preview.Begin();
            view.Show(preview, syntheticBank, choices);
            check(
                Ref<GameObject>(view, "gameplayHud").activeSelf && !Ref<GameObject>(view, "menuPanel").activeSelf,
                "Combat shows HUD only"
            );
            preview.ClearWave();
            view.Show(preview, syntheticBank, choices);
            check(
                Ref<GameObject>(view, "upgradePanel").activeSelf && !Ref<GameObject>(view, "gameplayHud").activeSelf,
                "Upgrade hides touch regions"
            );
            preview.Choose(choices[0]);
            preview.Pause();
            view.Show(preview, syntheticBank, choices);
            check(Ref<GameObject>(view, "pausePanel").activeSelf, "Pause panel");
            preview.Fail();
            view.Show(preview, syntheticBank, choices);
            check(Ref<GameObject>(view, "resultPanel").activeSelf, "Failure settlement panel");
            var input = new GameObject("SyntheticInput").AddComponent<PlayerInputRouter>();
            Invoke(input, "Awake");
            input.SetGameplayEnabled(true);
            Cursor.lockState = CursorLockMode.None;
            // Real mouse input is excluded from deterministic touch checks.
            input.SetFire(true);
            input.Sample();
            check(input.FireHeld && input.FirePressed, "Touch fire rising edge");
            input.Sample();
            check(input.FireHeld && !input.FirePressed, "Held touch does not retrigger fire edge");
            input.SetFire(false);
            input.Sample();
            check(input.FireReleased && !input.FireHeld, "Touch fire release");
            input.SetMove(Vector2.one * 2);
            input.Sample();
            check(input.Move.magnitude <= 1.001f, "Joystick diagonal clamped");
            input.QueueJump();
            input.QueueReload();
            input.Sample();
            check(input.JumpPressed && input.ReloadPressed, "One-shot touch commands");
            input.Sample();
            check(!input.JumpPressed && !input.ReloadPressed, "Commands consumed once");
            input.ToggleAim();
            input.ToggleCrouch();
            input.Sample();
            check(input.Aim && input.Crouch && input.Run, "Aim/crouch toggles and fully extended stick run");
            input.AddLook(new Vector2(2, 3));
            input.Sample();
            check(input.LookDegrees == new Vector2(2, 3), "Touch look delta");
            input.Sample();
            check(input.LookDegrees == Vector2.zero, "Look consumed once");
            var fire = clone.transform.Find("SafeArea/GameplayHUD/Fire").GetComponent<BeachTouchControl>();
            fire.Configure(input, BeachTouchAction.Fire);
            var down = new PointerEventData(EventSystem.current) {
                pointerId = 12,
                button = PointerEventData.InputButton.Left
            };
            fire.OnPointerDown(down);
            input.Sample();
            check(input.FireHeld, "Fire pointer press");
            fire.OnPointerUp(new PointerEventData(EventSystem.current) { pointerId = 99 });
            input.Sample();
            check(input.FireHeld, "Unrelated finger cannot release firing finger");
            fire.OnPointerUp(down);
            input.Sample();
            check(!input.FireHeld, "Matching finger releases fire");
            preview.Begin();
            view.Show(preview, syntheticBank, choices);
            Canvas.ForceUpdateCanvases();
            var stick = clone.transform.Find("SafeArea/GameplayHUD/MoveArea").GetComponent<BeachTouchControl>();
            var knob = (RectTransform)stick.transform.Find("JoystickBase/JoystickKnob");
            stick.Configure(input, BeachTouchAction.Move, knob);
            Vector2 center = RectTransformUtility.WorldToScreenPoint(null, knob.position);
            var finger = new PointerEventData(EventSystem.current) {
                pointerId = 11,
                position = center,
                button = PointerEventData.InputButton.Left
            };
            stick.OnPointerDown(finger);
            finger.position += Vector2.right * 60f;
            stick.OnDrag(finger);
            input.Sample();
            check(input.Move.x > 0.1f && input.Move.magnitude <= 1.001f, "Floating joystick drag");
            fire.OnPointerDown(down);
            stick.OnPointerUp(finger);
            input.Sample();
            check(input.Move == Vector2.zero && input.FireHeld, "Movement finger release does not cancel shooting finger");
            fire.OnPointerUp(down);
            input.Sample();
            input.SetFire(true);
            input.QueueReload();
            input.SetGameplayEnabled(false);
            input.Sample();
            check(
                !input.FireHeld && input.Move == Vector2.zero && !input.Aim && !input.ReloadPressed,
                "Menu/pause clears held and queued input"
            );
            input.SetGameplayEnabled(true);
            Cursor.lockState = CursorLockMode.None;
            input.Sample();
            check(!input.FireHeld && !input.ReloadPressed, "Resume has no stale touch commands");
            var director = new GameObject("SyntheticDirector").AddComponent<EnemyDirector>();
            int cleared = 0;
            director.EncounterCleared += () => cleared++;
            director.BeginEncounter(0, 0);
            director.TickEncounter(0, 0);
            check(cleared == 0, "Pause does not complete encounter");
            director.SetEncounterActive(false);
            director.TickEncounter(0, 1);
            check(cleared == 0, "Explicit pause gate blocks a due encounter");
            director.SetEncounterActive(true);
            director.TickEncounter(0, 1);
            director.TickEncounter(1, 1);
            check(cleared == 1 && !director.EncounterRunning, "Encounter clear event once");
            director.BeginEncounter(4, 0);
            check(director.PendingCount == 4 && director.PendingLand == 4, "Finite land spawn quota");
            director.ClearEncounter();
            check(
                !director.EncounterRunning && director.PendingCount == 0 && director.LivingCount == 0,
                "Restart clears owned encounter state"
            );
            // Exercise actual player components on a clone, never mutate the live player's health or pose.
            var actualPlayer = UnityEngine.Object.FindObjectOfType<PlayerController>();
            var avatar = UnityEngine.Object.Instantiate(actualPlayer.gameObject);
            avatar.transform.position = Vector3.one * 15000f;
            var hp = avatar.GetComponent<Health>();
            var animation = avatar.GetComponent<PlayerAnimation>();
            var movement = avatar.GetComponent<PlayerController>();
            var weapon = avatar.GetComponent<PlayerCombat>();
            int baselineAmmo = weapon.MaxAmmo;
            float baselineDamage = weapon.Definition.Damage;
            avatar.GetComponent<Animator>().Rebind();
            avatar.GetComponent<Animator>().Update(0f);
            Invoke(hp, "Awake");
            Invoke(animation, "Awake");
            Invoke(movement, "Awake");
            Invoke(weapon, "Awake");
            Invoke(movement, "Start");
            hp.TakeDamage(hp.MaxHealth);
            check(hp.IsDead && !avatar.GetComponent<CharacterController>().enabled, "Actual death disables controller");
            hp.ResetHealth();
            movement.ResetForRun(Vector3.one * 16000f, Quaternion.Euler(0, 90, 0));
            check(
                !hp.IsDead && hp.CurrentHealth == hp.MaxHealth && avatar.GetComponent<CharacterController>().enabled,
                "Restart restores health and controller"
            );
            check(
                avatar.transform.position == Vector3.one * 16000f && Mathf.Abs(avatar.transform.eulerAngles.y - 90f) < 0.01f,
                "Restart resets position and rotation"
            );
            var stats = new BeachRunModel();
            stats.Begin();
            stats.ClearWave();
            stats.Choose(BeachUpgrade.Magazine);
            weapon.ApplyRunStats(stats, 2);
            check(weapon.MaxAmmo == baselineAmmo + 6 && weapon.CurrentAmmo == baselineAmmo, "Magazine buff adds capacity, not ammunition");
            check(
                Mathf.Abs((float)typeof(PlayerCombat).GetField("shotDamage", Private).GetValue(weapon) - baselineDamage) < 0.001f && Mathf.Approximately((float)typeof(PlayerCombat).GetField("runRecoilMultiplier", Private).GetValue(weapon), 0.75f),
                "Rifle mastery improves recoil without unconditional damage"
            );
            stats.ClearWave();
            stats.Choose(BeachUpgrade.Damage);
            weapon.ApplyRunStats(stats, 2);
            check(
                Mathf.Abs((float)typeof(PlayerCombat).GetField("shotDamage", Private).GetValue(weapon) - baselineDamage * 1.1f) < 0.001f,
                "Temporary damage uses weapon baseline"
            );
            weapon.ApplyRunStats(stats, 2);
            check(
                Mathf.Abs((float)typeof(PlayerCombat).GetField("shotDamage", Private).GetValue(weapon) - baselineDamage * 1.1f) < 0.001f,
                "Repeated stat application does not compound"
            );
            stats.Begin();
            weapon.ApplyRunStats(stats, 0);
            check(
                weapon.MaxAmmo == baselineAmmo && weapon.CurrentAmmo == baselineAmmo && Mathf.Abs((float)typeof(PlayerCombat).GetField("shotDamage", Private).GetValue(weapon) - baselineDamage) < 0.001f,
                "New run removes temporary buffs"
            );
            movement.SetRunMovementBonus(2);
            movement.ResetForRun(Vector3.one * 16000f, Quaternion.identity);
            check(
                Mathf.Approximately(
                    (float)typeof(PlayerController).GetField("runSpeedMultiplier", Private).GetValue(movement),
                    1f
                ),
                "Movement bonus resets on restart"
            );
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            Time.timeScale = timeScale;
            Cursor.lockState = cursor;
            Cursor.visible = cursorVisible;
            Input.simulateMouseWithTouches = mouseSimulation;
        }

        return "Beach loop: " + checks + " Edit Mode checks passed; no Play Mode or live wallet writes.";
    }

    public static string Capture(string phase, int width, int height, string output)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        Scene original = SceneManager.GetActiveScene();
        Camera sourceCamera = Camera.main;
        GameObject source = GameObject.Find("BeachGameUI");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        RenderTexture target = null;
        Camera previewCamera = null;
        Texture2D image = null;
        RenderTexture previous = RenderTexture.active;
        try
        {
            SceneManager.SetActiveScene(scene);
            var cameraObject = UnityEngine.Object.Instantiate(sourceCamera.gameObject);
            cameraObject.tag = "Untagged";
            var camera = cameraObject.GetComponent<Camera>();
            previewCamera = camera;
            var canvasObject = UnityEngine.Object.Instantiate(source);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            target = new RenderTexture(width, height, 24);
            camera.targetTexture = target;
            var run = new BeachRunModel();
            var choices = new[] { BeachUpgrade.Magazine, BeachUpgrade.Reload, BeachUpgrade.Movement };
            if (phase != "menu" && phase != "ad")
            {
                run.Begin();
            }

            if (phase == "upgrade")
            {
                run.ClearWave();
            }

            if (phase == "result")
            {
                run.Fail();
            }

            if (phase.StartsWith("supply"))
            {
                run.OpenSupply();
            }

            var view = canvasObject.GetComponent<BeachRunUI>();
            view.Show(run, new BeachProgress(160, 1), choices);
            view.UpdateEncounter(run, run.LandCount + run.WaterCount, 0, false);
            var healthLabel = canvasObject.transform.Find("SafeArea/GameplayHUD/HealthPanel/HealthTMP").GetComponent<TextMeshProUGUI>();
            var actualHealth = UnityEngine.Object.FindObjectOfType<PlayerController>().GetComponent<Health>();
            healthLabel.text = actualHealth.MaxHealth + " <size=55%>/ " + actualHealth.MaxHealth + "</size>";
            if (phase == "ad")
            {
                view.ShowAdPlaceholder();
            }

            if (phase.StartsWith("supply"))
            {
                var previewPlayer = UnityEngine.Object.FindObjectOfType<PlayerController>();
                // Render initialized preview values without invoking Awake on the live player.
                var previewAvatar = UnityEngine.Object.Instantiate(previewPlayer.gameObject);
                previewAvatar.transform.position = Vector3.one * 19000f;
                var previewHealth = previewAvatar.GetComponent<Health>();
                var previewCombat = previewAvatar.GetComponent<PlayerCombat>();
                Invoke(previewHealth, "Awake");
                Invoke(previewCombat, "Awake");
                previewHealth.TakeDamage(25f);
                if (phase == "supply-empty")
                {
                    var ledger = (WeaponAmmo)typeof(PlayerCombat).GetField("ammo", Private).GetValue(previewCombat);
                    ledger.Reset(30, 0);
                    for (int i = 0; i < 30; i++)
                    {
                        ledger.SpendRound();
                    }
                }

                view.ShowSupply(
                    previewCombat,
                    previewHealth,
                    previewAvatar.GetComponent<PlayerWaterRefuge>(),
                    phase == "supply-empty" ? "弹药已用尽，要补给吗？ · 观看广告领取 · 可以暂不领取" : "按需补给 · 观看广告领取 · 可以暂不领取"
                );
            }

            var safe = (RectTransform)canvasObject.transform.Find("SafeArea");
            safe.anchorMin = Vector2.zero;
            safe.anchorMax = Vector2.one;
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            Canvas.ForceUpdateCanvases();
            foreach (var text in canvasObject.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.ForceMeshUpdate(true);
            }

            camera.Render();
            RenderTexture.active = target;
            image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            System.IO.Directory.CreateDirectory("Captures");
            System.IO.File.WriteAllBytes(output, image.EncodeToPNG());
            return output;
        }
        finally
        {
            RenderTexture.active = previous;
            if (previewCamera != null)
            {
                previewCamera.targetTexture = null;
            }

            if (image != null)
            {
                UnityEngine.Object.DestroyImmediate(image);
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

    private static T Ref<T>(UnityEngine.Object target, string name) where T : UnityEngine.Object => new SerializedObject(target).FindProperty(name).objectReferenceValue as T;

    private static void Field(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);

    private static void Invoke(object target, string name) => target.GetType().GetMethod(name, Private).Invoke(target, null);
}
