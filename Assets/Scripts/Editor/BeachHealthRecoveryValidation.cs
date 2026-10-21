using System;
using System.Collections.Generic;
using System.IO;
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
/// Low-health rules, verified rewards, checkpoint compatibility and authored UI in disposable Edit Mode fixtures.
/// </summary>
public static class BeachHealthRecoveryValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    private static T Get<T>(object owner, string name) => (T)owner.GetType().GetField(name, Hidden).GetValue(owner);

    private static void Set(object owner, string name, object value) => owner.GetType().GetField(name, Hidden).SetValue(owner, value);

    private static object Invoke(object owner, string name) => owner.GetType().GetMethod(name, Hidden).Invoke(owner, null);

    private static void Check(bool value, string label, List<string> log)
    {
        if (!value) throw new InvalidOperationException(label);
        log.Add("PASS " + label);
    }

    private static void RequireEditMode()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Health recovery validation requires Edit Mode");
        }
    }

    private static string[] SaveSnapshots() => new[] {
        BeachSaveRepository.Key,
        BeachSaveRepository.BackupKey,
        BeachProfileRepository.Key,
        BeachProfileRepository.BackupKey
    }.Select(key => PlayerPrefs.HasKey(key) ? "present:" + PlayerPrefs.GetString(key) : "missing").ToArray();

    private static string Isolated(Func<string> validation)
    {
        RequireEditMode();
        var before = SaveSnapshots();
        string result = BeachValidationStorageScope.Run(validation);
        if (!before.SequenceEqual(SaveSnapshots()))
        {
            throw new InvalidOperationException("Health recovery validation changed real player saves");
        }

        return result + "; real player saves unchanged";
    }

    [MenuItem("Tools/Beach Game/Validate Low Health Recovery")]
    private static void Menu() => Debug.Log(Run());

    public static string Run(string outputDirectory = null) => Rules() + "\n" + Flow(outputDirectory);

    public static string Rules() => Isolated(ValidateRules);

    private static string ValidateRules()
    {
        var log = new List<string>();
        var original = SceneManager.GetActiveScene();
        float originalScale = Time.timeScale;
        var random = UnityEngine.Random.state;
        var cursor = Cursor.lockState;
        bool cursorVisible = Cursor.visible;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var recovery = new BeachHealthRecovery();
            Check(BeachHealthRecovery.Threshold == 20f, "Recovery threshold uses absolute 20 HP", log);
            foreach (float health in new[] { 20f, 21f, 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
            {
                Check(
                    !recovery.TryOffer(true, 1, health) && recovery.OfferedMask == 0,
                    "No invitation at invalid or non-low health " + health,
                    log
                );
            }

            Check(
                !recovery.TryOffer(false, 1, 19f) && !recovery.TryOffer(true, 0, 19f) && !recovery.TryOffer(true, 4, 19f) && recovery.OfferedMask == 0,
                "Non-combat and invalid stages do not spend invitation",
                log
            );
            var hp = new GameObject("Isolated health recovery rules").AddComponent<Health>();
            hp.RestoreChapterHealth(130f, 19.99f);
            Check(
                !recovery.TryHeal(1, hp) && hp.CurrentHealth == 19.99f && recovery.UsedMask == 0,
                "Recovery cannot grant before an invitation",
                log
            );
            Check(
                recovery.TryOffer(true, 1, hp.CurrentHealth) && recovery.OfferedMask == 1 && recovery.UsedMask == 0,
                "First stage invites below 20 HP",
                log
            );
            Check(!recovery.TryOffer(true, 1, 1f), "Repeated low health cannot reopen the same stage invitation", log);
            Check(
                recovery.CanHeal(1, hp.CurrentHealth, hp.MaxHealth) && !recovery.CanHeal(2, hp.CurrentHealth, hp.MaxHealth),
                "Only the offered stage can receive recovery",
                log
            );
            foreach (float health in new[] { 0f, -1f, 130f, float.NaN, float.PositiveInfinity })
            {
                Check(!recovery.CanHeal(1, health, 130f), "Recovery rejects dead, full or invalid HP " + health, log);
            }

            foreach (float maximum in new[] { 0f, -1f, 10f, float.NaN, float.PositiveInfinity })
            {
                Check(!recovery.CanHeal(1, 19f, maximum), "Recovery rejects invalid maximum " + maximum, log);
            }

            Check(!recovery.TryHeal(1, null) && recovery.UsedMask == 0, "Missing health cannot consume recovery", log);
            var bank = new BeachProgress(coins: 17, crystals: 2);
            var rewards = new BeachRewardService(bank, p => true);
            rewards.BeginRun();
            int day = 20261013;
            int applications = 0;
            Func<BeachRewardPlacement, bool> grant = placement =>
            {
                applications++;
                return placement == BeachRewardPlacement.HealthRecovery && recovery.TryHeal(1, hp);
            };
            int token = rewards.TryBegin(BeachRewardPlacement.HealthRecovery, day);
            Check(
                token != 0 && rewards.TryBegin(BeachRewardPlacement.Revive, day) == 0,
                "Health reward shares the one-pending-request gate",
                log
            );
            Check(
                !rewards.Complete(token, false, day, grant) && applications == 0 && hp.CurrentHealth == 19.99f && recovery.UsedMask == 0,
                "Incomplete video grants no health and consumes no recovery",
                log
            );
            token = rewards.TryBegin(BeachRewardPlacement.HealthRecovery, day);
            rewards.Cancel();
            Check(
                !rewards.Complete(token, true, day, grant) && applications == 0 && hp.CurrentHealth == 19.99f,
                "Cancelled reward callback cannot heal",
                log
            );
            token = rewards.TryBegin(BeachRewardPlacement.HealthRecovery, day);
            Check(
                rewards.Complete(token, true, day, grant) && hp.CurrentHealth == 130f && recovery.UsedMask == 1 && applications == 1,
                "Verified reward restores the character's actual maximum HP",
                log
            );
            Check(!rewards.Complete(token, true, day, grant) && applications == 1, "Duplicate callback applies health exactly once", log);
            Check(
                !rewards.ReviveUsed && !rewards.RerollUsed && !rewards.ResultUsed && bank.Coins == 17 && bank.Crystals == 2,
                "Health recovery consumes no revival, reroll, result or wallet quota",
                log
            );
            hp.RestoreChapterHealth(130f, 1f);
            Check(!recovery.TryHeal(1, hp) && hp.CurrentHealth == 1f, "Already used stage cannot recover twice after damage", log);
            Check(recovery.TryOffer(true, 2, 1f) && recovery.OfferedMask == 3, "Second stage has its own invitation", log);
            token = rewards.TryBegin(BeachRewardPlacement.HealthRecovery, day);
            rewards.BeginRun();
            Check(
                !rewards.Complete(token, true, day, p => recovery.TryHeal(2, hp)) && hp.CurrentHealth == 1f && recovery.UsedMask == 1,
                "Previous chapter token cannot apply recovery",
                log
            );
            token = rewards.TryBegin(BeachRewardPlacement.HealthRecovery, day);
            Check(
                !rewards.Complete(token, true, day, p => false) && recovery.UsedMask == 1 && hp.CurrentHealth == 1f,
                "Rejected application does not consume stage recovery",
                log
            );
            token = rewards.TryBegin(BeachRewardPlacement.HealthRecovery, day);
            Check(
                rewards.Complete(token, true, day, p => recovery.TryHeal(2, hp)) && recovery.UsedMask == 3,
                "Failed application permits a fresh verified attempt",
                log
            );
            hp.RestoreChapterHealth(130f, 19f);
            recovery.TryOffer(true, 3, 19f);
            hp.RestoreChapterHealth(130f, 0f);
            Check(!recovery.TryHeal(3, hp) && hp.IsDead && recovery.UsedMask == 3, "Recovery cannot revive a dead character", log);
            hp.RestoreChapterHealth(130f, 19f);
            Check(
                recovery.TryHeal(3, hp) && recovery.OfferedMask == 7 && recovery.UsedMask == 7,
                "All three stages have independent single recovery",
                log
            );
            recovery.Restore(5, 1);
            Check(
                recovery.OfferedMask == 5 && recovery.UsedMask == 1 && !recovery.TryOffer(true, 3, 19f) && recovery.TryOffer(true, 2, 19f),
                "Resume retains offered and used stages without spending an unoffered stage",
                log
            );
            recovery.Reset();
            Check(
                recovery.OfferedMask == 0 && recovery.UsedMask == 0 && recovery.TryOffer(true, 1, 19f),
                "New chapter renews recovery invitations",
                log
            );
            ValidateCheckpoints(log);
            Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Rules remained in Edit Mode", log);
            return log.Count + " low-health rule/reward/checkpoint checks passed.\n" + string.Join("\n", log);
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
            Time.timeScale = originalScale;
            UnityEngine.Random.state = random;
            Cursor.lockState = cursor;
            Cursor.visible = cursorVisible;
        }
    }

    private static void ValidateCheckpoints(List<string> log)
    {
        var checkpoint = new BeachChapterCheckpoint {
            chapter = 4,
            wave = 2,
            resourceVersion = 1,
            characterId = "casual",
            playerMaxHealth = 100f,
            playerHealth = 19f,
            loadedAmmo = 7,
            reserveAmmo = 23,
            healthRecoveryOfferedMask = 3,
            healthRecoveryUsedMask = 1
        };
        Check(checkpoint.Valid, "Recovery checkpoint remains valid alongside existing resources", log);
        var profile = new BeachProfile();
        profile.PutCheckpoint(checkpoint);
        string raw = BeachProfileRepository.Encode(profile);
        BeachProfile restored;
        bool future;
        Check(
            BeachProfileRepository.Decode(raw, out restored, out future) && !future,
            "Existing profile envelope accepts additive recovery fields",
            log
        );
        Check(restored.FindCheckpoint(4) == null && !raw.Contains("checkpoints"), "Profile roundtrip discards chapter resources", log);
        var saved = checkpoint;
        var model = new BeachHealthRecovery();
        model.Restore(saved.healthRecoveryOfferedMask, saved.healthRecoveryUsedMask);
        Check(
            !model.TryOffer(true, 2, 19f) && !model.CanHeal(1, 19f, 100f) && model.CanHeal(2, 19f, 100f),
            "Resume does not renew offered or completed recovery",
            log
        );
        var old = JsonUtility.FromJson<BeachChapterCheckpoint>("{\"chapter\":4,\"wave\":2,\"level\":1,\"upgrades\":[0,0,0,0,0,0],\"resourceVersion\":1,\"characterId\":\"casual\",\"playerMaxHealth\":100,\"playerHealth\":19,\"dashEnergy\":100,\"skillEnergy\":100}");
        Check(
            old.Valid && old.healthRecoveryOfferedMask == 0 && old.healthRecoveryUsedMask == 0,
            "Independent legacy checkpoint defaults recovery masks to zero",
            log
        );
        foreach (int offered in new[] { -1, 8 })
        {
            checkpoint.healthRecoveryOfferedMask = offered;
            checkpoint.healthRecoveryUsedMask = 0;
            Check(!checkpoint.Valid, "Checkpoint rejects invalid offered mask " + offered, log);
        }

        checkpoint.healthRecoveryOfferedMask = 7;
        foreach (int used in new[] { -1, 8 })
        {
            checkpoint.healthRecoveryUsedMask = used;
            Check(!checkpoint.Valid, "Checkpoint rejects invalid used mask " + used, log);
        }

        for (int offered = 0; offered <= 7; offered++)
        {
            for (int used = 0; used <= 7; used++)
            {
                checkpoint.healthRecoveryOfferedMask = offered;
                checkpoint.healthRecoveryUsedMask = used;
                Check(
                    checkpoint.Valid == ((used & ~offered) == 0),
                    "Used recovery must be a subset of offered stages " + offered + "/" + used,
                    log
                );
            }
        }
    }

    public static string Flow(string outputDirectory = null) => Isolated(() => ValidateFlow(outputDirectory));

    private static string ValidateFlow(string outputDirectory)
    {
        var log = new List<string>();
        var original = SceneManager.GetActiveScene();
        float originalScale = Time.timeScale;
        var random = UnityEngine.Random.state;
        var cursor = Cursor.lockState;
        bool cursorVisible = Cursor.visible;
        bool oldRefresh = BeachTouchHitArea.SuspendEditorRefresh;
        var source = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !source.isLoaded;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        try
        {
            if (opened)
            {
                source = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
            }

            using (var fixture = new BeachPhoneUIValidation.Fixture(false))
            {
                var view = fixture.Root.GetComponent<BeachRunUI>();
                var host = new GameObject("Isolated low-health controller");
                var owner = host.AddComponent<BeachRunController>();
                var director = host.AddComponent<EnemyDirector>();
                var avatar = new GameObject("Isolated recovery player");
                var player = avatar.AddComponent<PlayerController>();
                var hp = avatar.GetComponent<Health>();
                var combat = avatar.GetComponent<PlayerCombat>();
                var input = avatar.AddComponent<PlayerInputRouter>();
                Invoke(combat, "Awake");
                combat.BindInput(input);
                player.BindInput(input);
                hp.RestoreChapterHealth(130f, 20f);
                var bank = new BeachProgress(coins: 100, crystals: 2);
                var rewards = new BeachRewardService(bank, p => true);
                rewards.BeginRun();
                var ads = host.AddComponent<BeachRewardedAds>();
                Set(ads, "placeholderOnly", true);
                Set(ads, "adUnitId", "");
                Set(ads, "configuration", ScriptableObject.CreateInstance<BeachAdConfiguration>());
                Set(owner, "player", player);
                Set(owner, "combat", combat);
                Set(owner, "playerHealth", hp);
                Set(owner, "input", input);
                Set(owner, "director", director);
                Set(owner, "view", view);
                Set(owner, "ads", ads);
                Set(owner, "progress", bank);
                Set(owner, "rewards", rewards);
                Set(owner, "profile", new BeachProfile { selectedCharacter = "casual", tutorialCompleted = true });
                Set(owner, "initialTimeScale", 1f);
                Set(owner, "useStandaloneHub", false);
                Set(owner, "initialized", true);
                Set(owner, "started", true);
                Action died = () => Invoke(owner, "OnPlayerDied");
                hp.OnDeath += died;
                try
                {
                    owner.Run.Begin(2);
                    view.Bind(owner);
                    Invoke(owner, "Present");
                    var recovery = Get<BeachHealthRecovery>(owner, "healthRecovery");
                    var panel = view.GetComponentsInChildren<RectTransform>(true).Single(item => item.name == "HealthRecoveryPanel");
                    var watch = panel.GetComponentsInChildren<Button>(true).Single(button => button.name == "WatchHealthRecovery");
                    var skip = panel.GetComponentsInChildren<Button>(true).Single(button => button.name == "SkipHealthRecovery");
                    var adPanel = Get<GameObject>(view, "adPanel");
                    var closeAd = Get<Button>(view, "closeAdButton");
                    Check(
                        !(bool)Invoke(owner, "TryOfferHealthRecovery") && !owner.HealthRecoveryOpen && owner.Run.Phase == BeachRunPhase.Combat,
                        "Actual controller does not pause at exactly 20 HP",
                        log
                    );
                    hp.RestoreChapterHealth(130f, 19.5f);
                    Check(
                        (bool)Invoke(owner, "TryOfferHealthRecovery") && owner.HealthRecoveryOpen && owner.Run.Phase == BeachRunPhase.Paused && Time.timeScale == 0f && !input.GameplayEnabled && Get<bool>(director, "encounterSuspended"),
                        "Low-health invitation pauses gameplay, input and encounter",
                        log
                    );
                    Check(
                        panel.gameObject.activeSelf && !Get<GameObject>(view, "pausePanel").activeSelf && panel.GetComponentsInChildren<Button>(false).Length == 2,
                        "Recovery owns a separate modal with exactly two active buttons",
                        log
                    );
                    Check(
                        !owner.CanRequestHealthRecovery && !watch.interactable,
                        "Unconfigured advertising leaves recovery optional and disabled",
                        log
                    );
                    ExecuteEvents.Execute(watch.gameObject, fixture.Pointer(10, Vector2.zero), ExecuteEvents.pointerClickHandler);
                    Check(
                        !owner.AdPlaceholderOpen && hp.CurrentHealth == 19.5f && recovery.UsedMask == 0,
                        "Disabled watch click grants no health and opens no ad",
                        log
                    );
                    owner.Resume();
                    Check(
                        owner.Run.Phase == BeachRunPhase.Paused && owner.HealthRecoveryOpen,
                        "Normal resume cannot bypass recovery modal",
                        log
                    );
                    ValidateLayout(fixture, view, panel, watch, skip, log, outputDirectory);
                    view.ShowHealthRecovery(owner.CanRequestHealthRecovery);
                    fixture.Layout();
                    Click(fixture, skip, log, "Recovery decline receives its own pointer");
                    Check(
                        !owner.HealthRecoveryOpen && !panel.gameObject.activeSelf && owner.Run.Phase == BeachRunPhase.Combat && Time.timeScale == 1f && input.GameplayEnabled && !Get<bool>(director, "encounterSuspended") && hp.CurrentHealth == 19.5f && recovery.UsedMask == 0,
                        "Declining resumes combat without healing or spending recovery",
                        log
                    );
                    skip.onClick.Invoke();
                    Check(
                        !(bool)Invoke(owner, "TryOfferHealthRecovery") && recovery.OfferedMask == 1 && hp.CurrentHealth == 19.5f,
                        "Repeated decline and low HP do not reopen first-stage offer",
                        log
                    );
                    owner.Run.ClearWave();
                    owner.Run.CompleteBuild();
                    Check(
                        (bool)Invoke(owner, "TryOfferHealthRecovery") && recovery.OfferedMask == 3,
                        "Next stage offers recovery without resetting prior invitation",
                        log
                    );
                    int day = 20261013;
                    int token = rewards.TryBegin(BeachRewardPlacement.HealthRecovery, day);
                    int callbacks = 0;
                    var gate = Get<BeachAdGate>(ads, "gate");
                    int adId = gate.Begin(watched => callbacks++);
                    Set(owner, "healthRecoveryAdOpen", true);
                    view.ShowRewardAd(ads, "Isolated cancellation fixture");
                    fixture.Layout();
                    Check(
                        owner.AdPlaceholderOpen && adPanel.transform.GetSiblingIndex() > panel.GetSiblingIndex(),
                        "Reward ad covers the recovery modal",
                        log
                    );
                    owner.DismissHealthRecovery();
                    Check(
                        owner.HealthRecoveryOpen && owner.Run.Phase == BeachRunPhase.Paused,
                        "Recovery cannot be declined through an open ad",
                        log
                    );
                    Click(fixture, closeAd, log, "Ad cancellation receives its own pointer");
                    Check(
                        !owner.AdPlaceholderOpen && owner.HealthRecoveryOpen && panel.gameObject.activeSelf && owner.Run.Phase == BeachRunPhase.Paused && Time.timeScale == 0f && hp.CurrentHealth == 19.5f && !ads.Pending,
                        "Closing ad returns to confirmation while battle stays paused",
                        log
                    );
                    Check(
                        !gate.Complete(adId, true) && callbacks == 0 && !rewards.Complete(token, true, day, p => recovery.TryHeal(2, hp)) && recovery.UsedMask == 0 && hp.CurrentHealth == 19.5f,
                        "Cancelled ad and reward tokens cannot apply late recovery",
                        log
                    );
                    token = rewards.TryBegin(BeachRewardPlacement.HealthRecovery, day);
                    rewards.Complete(token, false, day);
                    Set(owner, "healthRecoveryAdOpen", true);
                    view.ShowAdError("Isolated failed verification; no SDK request was started");
                    fixture.Layout();
                    Check(
                        adPanel.transform.GetSiblingIndex() > panel.GetSiblingIndex(),
                        "Ad failure details remain above confirmation",
                        log
                    );
                    Click(fixture, closeAd, log, "Error close receives its own pointer");
                    Check(
                        owner.HealthRecoveryOpen && !owner.AdPlaceholderOpen && owner.Run.Phase == BeachRunPhase.Paused && recovery.UsedMask == 0,
                        "Closing failed verification returns to an unspent confirmation",
                        log
                    );
                    var checkpoint = owner.CaptureCheckpoint();
                    BeachProfile restored;
                    bool future;
                    var profile = new BeachProfile();
                    profile.PutCheckpoint(checkpoint);
                    Check(
                        checkpoint.Valid && BeachProfileRepository.Decode(BeachProfileRepository.Encode(profile), out restored, out future) && restored.FindCheckpoint(2).healthRecoveryOfferedMask == 3 && restored.FindCheckpoint(2).healthRecoveryUsedMask == 0,
                        "Actual controller captures dismissed and pending invitation masks through profile storage",
                        log
                    );
                    Click(fixture, skip, log, "Confirmation remains clickable after failed ad");
                    owner.Run.ClearWave();
                    owner.Run.CompleteBuild();
                    Check(
                        (bool)Invoke(owner, "TryOfferHealthRecovery") && recovery.OfferedMask == 7,
                        "Final stage also offers one recovery",
                        log
                    );
                    token = rewards.TryBegin(BeachRewardPlacement.HealthRecovery, day);
                    adId = gate.Begin(watched => callbacks++);
                    Set(owner, "healthRecoveryAdOpen", true);
                    view.ShowRewardAd(ads, "Isolated death race fixture");
                    hp.TakeDamage(1000f);
                    Check(
                        hp.IsDead && owner.Run.Phase == BeachRunPhase.Revive && !owner.HealthRecoveryOpen && !panel.gameObject.activeSelf && !owner.AdPlaceholderOpen,
                        "Lethal damage wins over pending low-health recovery and opens original revival",
                        log
                    );
                    Check(
                        !gate.Complete(adId, true) && callbacks == 0 && !rewards.Complete(token, true, day, p => recovery.TryHeal(3, hp)) && hp.IsDead && hp.CurrentHealth == 0f && recovery.UsedMask == 0,
                        "Late callbacks after death cannot resurrect or spend recovery",
                        log
                    );
                    Check(
                        !rewards.ReviveUsed && owner.CaptureCheckpoint().Valid && owner.CaptureCheckpoint().revivePending,
                        "Death preserves original revival quota and valid dead checkpoint",
                        log
                    );
                    Check(!EditorApplication.isPlayingOrWillChangePlaymode, "Controller and UI checks remained in Edit Mode", log);
                }
                finally
                {
                    hp.OnDeath -= died;
                    Invoke(owner, "OnDisable");
                    Set(owner, "initialized", false);
                    var configuration = Get<BeachAdConfiguration>(ads, "configuration");
                    Set(ads, "configuration", null);
                    UnityEngine.Object.DestroyImmediate(configuration);
                }
            }

            return log.Count + " isolated low-health controller/UI checks passed.\n" + string.Join("\n", log);
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            if (opened && source.IsValid() && source.isLoaded)
            {
                EditorSceneManager.CloseScene(source, true);
            }

            BeachTouchHitArea.SuspendEditorRefresh = oldRefresh;
            Time.timeScale = originalScale;
            UnityEngine.Random.state = random;
            Cursor.lockState = cursor;
            Cursor.visible = cursorVisible;
        }
    }

    private static void Click(BeachPhoneUIValidation.Fixture fixture, Button button, List<string> log, string label)
    {
        fixture.Layout();
        fixture.Camera.Render();
        var point = fixture.Pixels((RectTransform)button.transform).center;
        var hit = fixture.Raycast(point);
        Check(hit != null && hit.GetComponentInParent<Button>() == button && button.interactable, label, log);
        ExecuteEvents.Execute(button.gameObject, fixture.Pointer(11, point), ExecuteEvents.pointerClickHandler);
    }

    private static void ValidateLayout(
        BeachPhoneUIValidation.Fixture fixture,
        BeachRunUI view,
        RectTransform panel,
        Button watch,
        Button skip,
        List<string> log,
        string outputDirectory
    )
    {
        foreach (var size in new[] {
            new Vector2Int(960, 540),
            new Vector2Int(1600, 900),
            new Vector2Int(2400, 1080),
            new Vector2Int(1440, 1080)
        })
        {
            fixture.Resize(size.x, size.y, new Rect(32, 12, size.x - 48, size.y - 12));
            foreach (string message in new[] { null, "广告失败 · 未恢复生命 · 可重试或关闭", "视频未完整观看 · 未恢复生命 · 可重试或关闭" })
            {
                view.ShowHealthRecovery(true, message);
                fixture.Layout();
                fixture.Camera.Render();
                Rect shade = fixture.Pixels(panel);
                Rect safe = fixture.Pixels(fixture.Safe);
                Rect card = fixture.Pixels((RectTransform)panel.Find("Card"));
                Check(
                    Mathf.Abs(shade.xMin) < 1f && Mathf.Abs(shade.yMin) < 1f && Mathf.Abs(shade.xMax - size.x) < 1f && Mathf.Abs(shade.yMax - size.y) < 1f,
                    "Recovery shade covers screen and cutout edges " + size,
                    log
                );
                Check(
                    card.xMin >= safe.xMin - 1f && card.xMax <= safe.xMax + 1f && card.yMin >= safe.yMin - 1f && card.yMax <= safe.yMax + 1f,
                    "Recovery card fits usable safe area " + size,
                    log
                );
                Rect watchRect = fixture.Pixels((RectTransform)watch.transform);
                Rect skipRect = fixture.Pixels((RectTransform)skip.transform);
                Check(
                    !watchRect.Overlaps(skipRect) && watchRect.width >= 44f && watchRect.height >= 44f && skipRect.width >= 44f && skipRect.height >= 44f,
                    "Recovery actions remain separate with usable touch dimensions " + size,
                    log
                );
                foreach (var button in new[] { watch, skip })
                {
                    var hit = fixture.Raycast(fixture.Pixels((RectTransform)button.transform).center);
                    Check(
                        hit != null && hit.GetComponentInParent<Button>() == button,
                        "Recovery action wins actual raycast " + size + " " + button.name,
                        log
                    );
                }

                int labels = 0;
                var errors = new List<string>();
                BeachPhoneUIValidation.InspectTypography(panel, size + " health recovery", ref labels, errors);
                Check(
                    labels > 0 && errors.Count == 0,
                    "Recovery text fits in available card " + size + " " + string.Join("; ", errors),
                    log
                );
            }

            view.ShowHealthRecovery(false);
            fixture.Layout();
            Check(!watch.interactable && skip.interactable, "Unavailable advertisement retains a usable dismiss action " + size, log);
            if (!string.IsNullOrEmpty(outputDirectory))
            {
                Capture(fixture, Path.Combine(outputDirectory, "HealthRecovery-" + size.x + "x" + size.y + ".png"));
            }
        }
    }

    private static void Capture(BeachPhoneUIValidation.Fixture fixture, string path)
    {
        var previous = RenderTexture.active;
        Texture2D image = null;
        try
        {
            fixture.Camera.Render();
            RenderTexture.active = fixture.Texture;
            image = new Texture2D(fixture.Texture.width, fixture.Texture.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            image.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            if (image != null)
            {
                UnityEngine.Object.DestroyImmediate(image);
            }
        }
    }
}
