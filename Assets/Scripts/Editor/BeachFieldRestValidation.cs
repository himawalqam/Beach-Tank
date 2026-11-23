using System;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine.AI;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BeachFieldRestValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    public static string Validate()
    {
        Type type = typeof(BeachRunController).Assembly.GetType("BeachFieldRest");
        Require(type != null, "Completed missions must offer a real, safe field rest before the next wave.");
        MethodInfo canBegin = type.GetMethod("CanBegin", BindingFlags.Public | BindingFlags.Static);
        Require(canBegin != null, "Field rest exposes its eligibility rules.");
        Require((bool)canBegin.Invoke(null, new object[] { 1, 1, true, false, false, false }), "First completed wave offers rest.");
        Require((bool)canBegin.Invoke(null, new object[] { 24, 2, true, false, false, false }), "Second completed wave offers rest.");
        Require(!(bool)canBegin.Invoke(null, new object[] { 7, 2, true, false, false, false }), "Chapter seven offers stage cards directly after escort.");
        Require(!(bool)canBegin.Invoke(null, new object[] { 1, 1, false, false, false, false }), "Unfinished objectives cannot enter rest.");
        Require(!(bool)canBegin.Invoke(null, new object[] { 1, 3, true, false, false, false }), "Final wave retains normal victory settlement.");
        Require(!(bool)canBegin.Invoke(null, new object[] { 6, 1, true, true, false, false }), "Tactical prototype retains its own result flow.");
        Require(!(bool)canBegin.Invoke(null, new object[] { 1, 1, true, false, true, false }), "Shop practice cannot earn field support.");
        Require(!(bool)canBegin.Invoke(null, new object[] { 25, 1, true, false, false, true }), "Continuous dragon phases remain continuous.");

        object rest = Activator.CreateInstance(type);
        Require(Call(rest, "Begin", 2, 1, 0), "A rest starts once.");
        Require(!Call(rest, "Begin", 2, 1, 0), "Duplicate completion cannot restart an active rest.");
        Require(Value<bool>(rest, "Active"), "Rest remains freely explorable until an explicit decision.");
        Require(!Value<bool>(rest, "ContinueRequested"), "Entering rest never automatically starts the next wave.");
        Require(!Call(rest, "SelectSupport", 0) && !Call(rest, "SelectSupport", 3), "Only the two authored support choices are accepted.");
        Require(Call(rest, "SelectSupport", 1), "Medical detour can be selected.");
        Require(Value<int>(rest, "Choice") == 1, "Selected medical support is recorded.");
        Require(!Call(rest, "SelectSupport", 1) && !Call(rest, "SelectSupport", 2), "Support is paid once and the other detour closes.");
        Require(Call(rest, "RequestContinue"), "The handoff remains available after a detour.");
        Require(!Call(rest, "RequestContinue"), "Continue is a one-shot action.");
        Require(!Call(rest, "SelectSupport", 2), "No support may be claimed after leaving.");
        type.GetMethod("End").Invoke(rest, null);
        Require(!Value<bool>(rest, "Active"), "Cleanup ends the rest.");

        object skipped = Activator.CreateInstance(type);
        Require(Call(skipped, "Begin", 2, 2, 0) && Call(skipped, "RequestContinue"), "Both optional detours can be skipped immediately.");
        Require(Value<int>(skipped, "Choice") == 0, "Skipping does not silently claim a reward.");
        object restored = Activator.CreateInstance(type);
        Require(Call(restored, "Begin", 2, 1, 2), "An existing local support choice can be reconstructed.");
        Require(!Call(restored, "SelectSupport", 1) && !Call(restored, "SelectSupport", 2), "Reconstructed resources are never paid twice.");
        type.GetMethod("End").Invoke(skipped, null);
        type.GetMethod("End").Invoke(restored, null);
        return "PASS field rest eligibility, explicit exit, optional detours, one-shot support and cleanup.";
    }

    public static string ValidateScene()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Field rest validation requires Edit Mode.");
        Type type = typeof(BeachRunController).Assembly.GetType("BeachFieldRest");
        Require(type != null, "Missing field rest world implementation.");
        var player = UnityEngine.Object.FindObjectOfType<PlayerController>(true);
        Require(player != null, "Open a battle scene to validate safe field rest points.");
        var water = UnityEngine.Object.FindObjectOfType<WaterRefugeZone>(true);
        var label = UnityEngine.Object.FindObjectOfType<TMP_Text>(true);
        var fixture = new GameObject("Field rest validation fixture");
        var avatar = new GameObject("Field rest validation avatar").transform;
        avatar.SetParent(fixture.transform, false);
        avatar.position = player.transform.position;
        avatar.rotation = player.transform.rotation;
        object rest = Activator.CreateInstance(type);
        try
        {
            Require(Call(rest, "Begin", 2, 1, 0), "Scene fixture starts.");
            type.GetMethod("BuildWorld").Invoke(rest, new object[] { fixture.transform, avatar, water, label != null ? label.font : null });
            Vector3 exit = Value<Vector3>(rest, "ExitPosition");
            if (Value<bool>(rest, "ExitIsFallback"))
            {
                Require(Vector3.Distance(player.transform.position, exit) <= 2.5f, "Fallback handoff stays within interaction reach.");
            }
            else
            {
                CheckPoint(player.transform.position, exit, water);
            }

            if (Value<bool>(rest, "HasMedicalPoint")) CheckPoint(player.transform.position, Value<Vector3>(rest, "MedicalPosition"), water);
            if (Value<bool>(rest, "HasSupplyPoint")) CheckPoint(player.transform.position, Value<Vector3>(rest, "SupplyPosition"), water);
            Require(!Value<bool>(rest, "ContinueRequested") && Value<int>(rest, "Choice") == 0, "Creating world points cannot auto-exit or auto-reward.");
            avatar.position = exit + Vector3.up * 4f;
            Require((int)type.GetMethod("TryInteract").Invoke(rest, null) == 0, "A point on another floor cannot be used remotely.");
            avatar.position = exit + Vector3.forward * 30f;
            Require((int)type.GetMethod("TryInteract").Invoke(rest, null) == 0, "A distant handoff cannot advance the wave.");
            if (Value<bool>(rest, "HasMedicalPoint"))
            {
                avatar.position = Value<Vector3>(rest, "MedicalPosition");
                Require((int)type.GetMethod("TryInteract").Invoke(rest, null) == 1, "Explicit nearby rescue records medical support.");
                Require((int)type.GetMethod("TryInteract").Invoke(rest, null) == 0, "Repeated rescue interaction grants nothing.");
            }

            avatar.position = exit;
            Require((int)type.GetMethod("TryInteract").Invoke(rest, null) == -1, "Exit can always be explicitly used at the handoff.");
            Require(Value<bool>(rest, "ContinueRequested"), "Only interacting with the handoff releases settlement.");
        }
        finally
        {
            type.GetMethod("End").Invoke(rest, null);
            UnityEngine.Object.DestroyImmediate(fixture);
        }

        return "PASS field rest reachable dry points, guaranteed fallback handoff, explicit actions and disposable scene cleanup.";
    }

    private static void CheckPoint(Vector3 player, Vector3 point, WaterRefugeZone water)
    {
        NavMeshHit origin;
        Require(NavMesh.SamplePosition(player, out origin, 3f, NavMesh.AllAreas), "Player origin is on the navigation mesh.");
        var path = new NavMeshPath();
        Require(NavMesh.CalculatePath(origin.position, point, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete,
            "Every offered exploration point has a complete player path.");
        Require(water == null || water.IsDryGround(point), "Exploration points stay on dry ground.");
        Require(Vector3.Distance(player, point) <= 14f, "Exploration uses a short local detour.");
    }

    public static string Flow(string outputDirectory = null)
    {
        return BeachValidationStorageScope.Run(() => ValidateController(outputDirectory));
    }

    private static string ValidateController(string outputDirectory)
    {
        var original = SceneManager.GetActiveScene();
        var source = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !source.isLoaded;
        float timeScale = Time.timeScale;
        var random = UnityEngine.Random.state;
        bool suspendedRefresh = BeachTouchHitArea.SuspendEditorRefresh;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        try
        {
            if (opened) source = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
            Vector3 spawn = source.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<PlayerController>(true)).First().transform.position;
            using (var fixture = new BeachValidationUI.Fixture(false))
            {
                var view = fixture.Root.GetComponent<BeachRunUI>();
                var host = new GameObject("Isolated field rest controller");
                var owner = host.AddComponent<BeachRunController>();
                var director = host.AddComponent<EnemyDirector>();
                var mission = host.AddComponent<BeachChapterMission>();
                var avatar = new GameObject("Isolated field rest player");
                avatar.transform.position = spawn;
                var player = avatar.AddComponent<PlayerController>();
                var health = avatar.GetComponent<Health>();
                var combat = avatar.GetComponent<PlayerCombat>();
                var input = avatar.AddComponent<PlayerInputRouter>();
                Invoke(combat, "Awake");
                combat.BindInput(input);
                player.BindInput(input);
                health.RestoreChapterHealth(100f, 20f);
                combat.RestoreAmmo(0, 0);
                var progress = new BeachProgress(coins: 100, crystals: 2);
                var rewards = new BeachRewardService(progress, next => true);
                rewards.BeginRun();
                Set(owner, "player", player);
                Set(owner, "combat", combat);
                Set(owner, "playerHealth", health);
                Set(owner, "input", input);
                Set(owner, "director", director);
                Set(owner, "view", view);
                Set(owner, "chapterMission", mission);
                Set(owner, "progress", progress);
                Set(owner, "rewards", rewards);
                Set(owner, "profile", new BeachProfile { selectedCharacter = "casual", tutorialCompleted = true });
                Set(owner, "initialTimeScale", 1f);
                Set(owner, "useStandaloneHub", false);
                Set(owner, "initialized", true);
                Set(owner, "started", true);
                mission.Configure(director, player.transform, health, null, combat);
                director.UseEncounterControl();
                owner.Run.Begin(2);
                view.Bind(owner);
                try
                {
                    SetCompletedMission(mission, false);
                    Invoke(owner, "OnEncounterCleared");
                    Require(!owner.IsFieldRestActive && owner.Run.CompletedWaves == 0, "An incomplete real mission cannot enter rest or settle rewards.");
                    SetCompletedMission(mission, true);
                    Set(director, "pendingLand", 3);
                    Set(director, "pendingWater", 1);
                    Set(director, "encounterRunning", true);
                    Invoke(owner, "OnEncounterCleared");
                    Require(owner.IsFieldRestActive && owner.Run.Phase == BeachRunPhase.Combat && owner.Run.CompletedWaves == 0,
                        "Actual mission completion opens walking exploration before wave settlement.");
                    Require(director.PendingCount == 0 && director.LivingCount == 0 && !director.EncounterRunning,
                        "Rest cancels the actual pending enemies and encounter.");
                    Require(input.GameplayEnabled && Time.timeScale > 0f, "Walking and camera input remain live during rest.");
                    health.TakeDamage(1000f);
                    Require(!health.IsDead && Mathf.Approximately(health.CurrentHealth, 20f), "The player is safe from delayed combat damage.");
                    Require(!owner.AmmoRefillAvailable && !owner.OpenSupply() && owner.InteractionMission == null && !owner.CanHoldInteraction,
                        "Empty ammunition cannot open an ad invitation or revive the old mission prompt.");
                    var rest = Get<BeachFieldRest>(owner, "fieldRest");
                    Invoke(owner, "OnEncounterCleared");
                    Require(ReferenceEquals(rest, Get<BeachFieldRest>(owner, "fieldRest")), "Repeated completion keeps the same rest and one support allowance.");
                    owner.Pause();
                    Require(owner.IsFieldRestActive && owner.Run.Phase == BeachRunPhase.Paused && !input.GameplayEnabled && Time.timeScale == 0f,
                        "Pause retains the quiet exploration session.");
                    owner.Resume();
                    Require(owner.IsFieldRestActive && input.GameplayEnabled && Get<bool>(director, "encounterSuspended") && !Get<bool>(mission, "operationRunning"),
                        "Resume restores walking while enemy AI and mission hazards remain stopped.");
                    if (!string.IsNullOrEmpty(outputDirectory))
                    {
                        foreach (var size in new[] { new Vector2Int(1600, 900), new Vector2Int(1440, 1080) })
                        {
                            fixture.Resize(size.x, size.y, new Rect(0, 0, size.x, size.y));
                            Invoke(owner, "UpdateFieldRestHUD");
                            rest.Tick(0.1f);
                            fixture.Layout();
                            var guide = fixture.Root.GetComponentInChildren<BeachObjectiveGuide>(true);
                            if (guide != null)
                            {
                                Set(guide, "view", fixture.Camera);
                                Invoke(guide, "LateUpdate");
                            }

                            Capture(fixture, Path.Combine(outputDirectory, "FieldRest-" + size.x + "x" + size.y + ".png"));
                        }
                    }

                    ArrangeSupportPoints(rest, avatar.transform);
                    Invoke(owner, "UpdateFieldRestHUD");
                    var interact = Get<UnityEngine.UI.Button>(view, "collectSupplyButton");
                    Require(interact.gameObject.activeSelf, "The authored touch interaction button appears near a support point.");
                    interact.onClick.Invoke();
                    Require(Mathf.Approximately(health.CurrentHealth, 45f) && rest.Choice == 1, "Real interaction grants exactly 25% maximum health.");
                    owner.CollectNearbySupply();
                    avatar.transform.position = rest.SupplyPosition;
                    owner.CollectNearbySupply();
                    Require(Mathf.Approximately(health.CurrentHealth, 45f) && combat.ReserveAmmo == 0, "Medical support cannot repeat or also grant ammunition.");
                    avatar.transform.position = rest.ExitPosition;
                    owner.CollectNearbySupply();
                    Require(!owner.IsFieldRestActive && owner.Run.Phase == BeachRunPhase.Upgrade && owner.Run.CompletedWaves == 1,
                        "The explicit handoff performs the original wave settlement once.");
                    Invoke(owner, "OnEncounterCleared");
                    Require(owner.Run.CompletedWaves == 1 && owner.Run.EarnedCoins == 0, "A second completion callback cannot advance the wave or award stage coins.");

                    owner.Run.Begin(2);
                    Set(owner, "fieldRestStage", 0);
                    SetCompletedMission(mission, true);
                    health.RestoreChapterHealth(100f, 20f);
                    Invoke(owner, "OnEncounterCleared");
                    rest = Get<BeachFieldRest>(owner, "fieldRest");
                    ArrangeSupportPoints(rest, avatar.transform);
                    avatar.transform.position = rest.SupplyPosition;
                    owner.CollectNearbySupply();
                    owner.CollectNearbySupply();
                    Require(combat.ReserveAmmo == 30 && Mathf.Approximately(health.CurrentHealth, 20f) && rest.Choice == 2,
                        "Real recovery interaction grants exactly 30 reserve rounds once, without healing.");
                    owner.ReturnToMenu();
                    Require(!owner.IsFieldRestActive && owner.Run.Phase == BeachRunPhase.Menu,
                        "Returning to the lobby removes rest objects and keeps the existing chapter restart policy.");
                    Require(!Application.isPlaying, "All controller checks run in Edit Mode.");
                }
                finally
                {
                    Invoke(owner, "OnDisable");
                    Set(owner, "initialized", false);
                }
            }

            return "PASS actual field rest controller: completion gate, safe walking, pause/resume, no supply invitation, medical/ammo exclusivity, explicit one-shot settlement and lobby cleanup.";
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            if (opened && source.IsValid() && source.isLoaded) EditorSceneManager.CloseScene(source, true);
            BeachTouchHitArea.SuspendEditorRefresh = suspendedRefresh;
            Time.timeScale = timeScale;
            UnityEngine.Random.state = random;
        }
    }

    private static void SetCompletedMission(BeachChapterMission mission, bool complete)
    {
        Set(mission, "active", true);
        Set(mission, "pressureRelieved", false);
        Set(mission, "chapter", BeachChapterCatalog.Get(2));
        Set(mission, "stage", BeachStageCatalog.Get(2, 1));
        Set(mission, "missionType", BeachMissionType.Secure);
        typeof(BeachChapterMission).GetProperty("ObjectiveComplete").SetValue(mission, complete);
    }

    private static void ArrangeSupportPoints(BeachFieldRest rest, Transform avatar)
    {
        // Deterministic interaction fixtures; real navigation placement is verified separately by ValidateScene.
        var points = Get<GameObject[]>(rest, "points");
        Vector3 origin = avatar.position;
        for (int i = 0; i < points.Length; i++)
        {
            if (points[i] == null)
            {
                points[i] = new GameObject("Field support interaction fixture " + i);
                points[i].transform.SetParent(Get<GameObject>(rest, "root").transform, false);
            }

            points[i].transform.position = origin + Vector3.right * (i == 1 ? 6f : i == 2 ? -6f : 0f);
        }

        typeof(BeachFieldRest).GetProperty("ExitPosition").SetValue(rest, points[0].transform.position);
        typeof(BeachFieldRest).GetProperty("MedicalPosition").SetValue(rest, points[1].transform.position);
        typeof(BeachFieldRest).GetProperty("SupplyPosition").SetValue(rest, points[2].transform.position);
        avatar.position = rest.MedicalPosition;
    }

    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Hidden).GetValue(target);

    private static void Set(object target, string field, object value) => target.GetType().GetField(field, Hidden).SetValue(target, value);

    private static object Invoke(object target, string method) => target.GetType().GetMethod(method, Hidden).Invoke(target, null);

    private static void Capture(BeachValidationUI.Fixture fixture, string path)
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
            if (image != null) UnityEngine.Object.DestroyImmediate(image);
        }
    }

    private static bool Call(object target, string method, params object[] args)
    {
        return (bool)target.GetType().GetMethod(method).Invoke(target, args);
    }

    private static T Value<T>(object target, string property)
    {
        return (T)target.GetType().GetProperty(property).GetValue(target);
    }

    private static void Require(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }
}
