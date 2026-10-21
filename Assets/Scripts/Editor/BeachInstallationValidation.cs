using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Real mission clocks, pointer events and authored HUD, without Play Mode or player save writes.
/// </summary>
public static class BeachInstallationValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Folder = "Docs/Testing/InstallationHold-20261016";

    private static T Get<T>(object o, string field) => (T)o.GetType().GetField(field, Hidden).GetValue(o);

    private static void Set(object o, string field, object value) => o.GetType().GetField(field, Hidden).SetValue(o, value);

    private static void Call(object o, string method, params object[] args) => o.GetType().GetMethod(method, Hidden).Invoke(o, args);

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var log = new List<string>();
        Action<bool, string> check = (ok, text) =>
        {
            if (!ok) throw new InvalidOperationException(text);
            log.Add("PASS " + text);
        };
        bool refresh = BeachTouchHitArea.SuspendEditorRefresh;
        BeachTouchHitArea.SuspendEditorRefresh = true;
        try
        {
            using (new BeachValidationStorageScope())
            {
                using (var ui = new BeachPhoneUIValidation.Fixture(false))
                {
                    ui.Resize(1600, 900, new Rect(0, 0, 1600, 900));
                    using (var f = new MissionFixture(2))
                    {
                        f.Move(0);
                        check(f.Mission.TryInteract(), "Battery pickup remains a click action");
                        f.Move(1);
                        check(!f.Mission.TryInteract(), "A click alone cannot auto-install the battery");
                        f.Mission.Tick(2f);
                        check(f.Mission.InteractionProgress == 0f && f.Points[1].gameObject.activeSelf, "No hold means no installation");
                        f.Mission.SetInteractionHeld(true);
                        f.Mission.Tick(0.4f);
                        f.Mission.SetInteractionHeld(true);
                        f.Mission.Tick(0.1f);
                        check(
                            Mathf.Abs(f.Mission.InteractionProgress - 0.5f) < 0.001f,
                            "Repeated held input advances without resetting the clock"
                        );
                        f.Mission.SetInteractionHeld(false);
                        f.Mission.Tick(0.2f);
                        check(
                            Mathf.Abs(f.Mission.InteractionProgress - 0.3f) < 0.001f && !f.Mission.InteractionAdvancing,
                            "Release rolls progress back smoothly"
                        );
                        f.Mission.SetInteractionHeld(true);
                        f.Mission.Tick(0.69f);
                        check(f.Points[1].gameObject.activeSelf, "Second chapter does not complete before one accumulated second");
                        f.Mission.Tick(0.02f);
                        check(
                            !f.Points[1].gameObject.activeSelf && !f.Mission.ObjectiveComplete,
                            "One second installs the first station; the second remains required"
                        );
                        f.Mission.SetInteractionHeld(false);
                        f.Move(2);
                        check(f.Mission.TryInteract(), "Second battery remains available");
                        f.Move(3);
                        f.Mission.SetInteractionHeld(true);
                        f.Mission.Tick(1f);
                        check(
                            f.Mission.ObjectiveComplete && f.Mission.InteractionProgress == 0f,
                            "Both stations complete and retire the progress indicator"
                        );
                    }

                    foreach (int chapter in new[] { 7, 22 })
                    {
                        using (var f = new MissionFixture(chapter))
                        {
                            float seconds = chapter == 7 ? 1.5f : 2f;
                            check(
                                f.Mission.InteractionSeconds == seconds,
                                "Chapter " + chapter + " scales duration to " + seconds + " seconds"
                            );
                            f.Move(0);
                            f.Mission.SetInteractionHeld(true);
                            f.Mission.Tick(seconds - 0.01f);
                            check(f.Points[0].gameObject.activeSelf, "Later installation cannot finish early: chapter " + chapter);
                            f.Mission.Tick(0.02f);
                            check(
                                !f.Points[0].gameObject.activeSelf,
                                "Later installation completes at its authored duration: chapter " + chapter
                            );
                            f.Mission.SetInteractionHeld(false);
                            f.Move(1);
                            f.Mission.SetInteractionHeld(true);
                            f.Mission.Tick(seconds);
                            check(f.Mission.ObjectiveComplete, "Later linked/repair objective still completes: chapter " + chapter);
                        }
                    }

                    using (var f = new MissionFixture(7))
                    {
                        f.Move(0);
                        f.Mission.SetInteractionHeld(true);
                        f.Mission.Tick(1.5f);
                        f.Mission.SetInteractionHeld(false);
                        f.Move(1);
                        f.Mission.SetInteractionHeld(true);
                        f.Mission.Tick(0.3f);
                        f.Mission.Tick(21f);
                        check(
                            f.Points[0].gameObject.activeSelf && f.Mission.InteractionProgress == 0f && !f.Mission.ObjectiveComplete,
                            "Linked-device timeout still resets its own node sequence"
                        );
                    }

                    using (var f = new MissionFixture(2))
                    {
                        var input = f.Avatar.AddComponent<PlayerInputRouter>();
                        input.SetGameplayEnabled(true);
                        var owner = f.Root.AddComponent<BeachRunController>();
                        Set(owner, "chapterMission", f.Mission);
                        Set(owner, "input", input);
                        Set(owner, "playerHealth", f.Health);
                        Set(owner, "progress", new BeachProgress());
                        owner.Run.Begin(2);
                        var view = ui.Root.GetComponent<BeachRunUI>();
                        Set(owner, "view", view);
                        view.Bind(owner);
                        view.Show(owner.Run, owner.Progress, new BeachBuild[3]);
                        var button = Get<Button>(view, "collectSupplyButton");
                        var hold = button.GetComponent<BeachInteractionHold>();
                        var panel = Get<GameObject>(view, "installationProgress");
                        var fill = Get<Image>(view, "installationFill");
                        var caption = Get<TextMeshProUGUI>(view, "installationCaption");
                        f.Move(0);
                        f.Mission.TryInteract();
                        f.Move(1);
                        view.UpdateInteraction(null, null, null, f.Mission.OperationAction, f.Mission.OperationHint);
                        ui.Layout();
                        var finger = ui.Pointer(71, ui.Pixels((RectTransform)button.transform).center);
                        hold.OnPointerDown(finger);
                        f.Mission.Tick(0.4f);
                        view.UpdateInstallationProgress();
                        check(
                            hold.IsPressed && panel.activeSelf && Mathf.Abs(fill.fillAmount - 0.4f) < 0.001f && caption.text == "安装中",
                            "Authored hold button drives the real radial indicator"
                        );
                        hold.OnPointerUp(ui.Pointer(99, finger.position));
                        f.Mission.Tick(0.1f);
                        check(
                            hold.IsPressed && Mathf.Abs(f.Mission.InteractionProgress - 0.5f) < 0.001f,
                            "An unrelated finger cannot release installation"
                        );
                        hold.OnPointerUp(finger);
                        f.Mission.Tick(0.2f);
                        view.UpdateInstallationProgress();
                        button.onClick.Invoke();
                        check(
                            !hold.IsPressed && caption.text == "进度回退" && Mathf.Abs(fill.fillAmount - 0.3f) < 0.001f,
                            "Matching release rolls back; its trailing click cannot restart installation"
                        );
                        hold.OnPointerDown(finger);
                        f.Mission.Tick(0.1f);
                        hold.OnPointerExit(finger);
                        f.Mission.Tick(0.1f);
                        check(
                            !hold.IsPressed && Mathf.Abs(f.Mission.InteractionProgress - 0.3f) < 0.001f,
                            "Sliding off the button releases the hold"
                        );
                        hold.OnPointerDown(finger);
                        f.Mission.Tick(0.1f);
                        Call(hold, "OnApplicationFocus", false);
                        f.Mission.Tick(0.1f);
                        check(!hold.IsPressed && !f.Mission.InteractionAdvancing, "Focus loss releases the owning finger");
                        hold.OnPointerDown(finger);
                        f.Mission.Tick(0.1f);
                        owner.Run.Pause();
                        Call(owner, "CancelInteractionHold");
                        view.Show(owner.Run, owner.Progress, new BeachBuild[3]);
                        view.UpdateInstallationProgress();
                        check(
                            !panel.activeSelf && !hold.IsPressed && !owner.BeginInteractionHold(),
                            "Pause hides the ring and rejects new holds"
                        );
                        owner.Run.Resume();
                        view.Show(owner.Run, owner.Progress, new BeachBuild[3]);
                        float before = f.Mission.InteractionProgress;
                        f.Mission.Tick(0.1f);
                        check(
                            f.Mission.InteractionProgress < before && !f.Mission.InteractionAdvancing,
                            "Resume does not restore a stale held gesture"
                        );
                        f.Mission.Tick(2f);
                        view.UpdateInstallationProgress();
                        check(!panel.activeSelf, "A fully rolled-back installation hides the ring");
                        view.UpdateInteraction(null, null, null, f.Mission.OperationAction, f.Mission.OperationHint);
                        hold.OnPointerDown(finger);
                        f.Mission.Tick(0.5f);
                        foreach (var size in new[] {
                            new Vector2Int(960, 540),
                            new Vector2Int(1600, 900),
                            new Vector2Int(2400, 1080),
                            new Vector2Int(1440, 1080)
                        })
                        {
                            ui.Resize(size.x, size.y, new Rect(0, 0, size.x, size.y));
                            view.UpdateEncounter(
                                owner.Run,
                                f.Mission.CompactStatus,
                                f.Mission.ObjectivePosition,
                                false,
                                0,
                                0,
                                false,
                                null,
                                f.Avatar.transform,
                                Quaternion.identity
                            );
                            view.UpdateInteraction(null, null, null, f.Mission.OperationAction, f.Mission.OperationHint);
                            view.UpdateInstallationProgress();
                            ui.Layout();
                            Rect bounds = ui.Pixels((RectTransform)panel.transform);
                            Rect safe = ui.Pixels(ui.Safe);
                            check(
                                safe.Contains(bounds.min) && safe.Contains(bounds.max),
                                "Installation ring stays within the safe area at " + size
                            );
                            check(
                                !ui.Pixels(fill.rectTransform).Overlaps(ui.Pixels(Get<TextMeshProUGUI>(view, "supplyHint").rectTransform)),
                                "Ring does not overlap the interaction hint at " + size
                            );
                            foreach (var label in panel.GetComponentsInChildren<TextMeshProUGUI>())
                            {
                                label.ForceMeshUpdate();
                                check(!label.isTextOverflowing, label.name + " fits at " + size);
                            }

                            check(
                                panel.GetComponentsInChildren<Graphic>().Length == 4 && Array.TrueForAll(panel.GetComponentsInChildren<Graphic>(), g => !g.raycastTarget),
                                "Ring cannot intercept gameplay touches at " + size
                            );
                            Capture(ui, "Installing-" + size.x + "x" + size.y + ".png");
                        }

                        hold.OnPointerUp(finger);
                        f.Mission.Tick(0.1f);
                        view.UpdateInstallationProgress();
                        Capture(ui, "Rollback-1440x1080.png");
                        hold.OnPointerDown(finger);
                        f.Avatar.transform.position += Vector3.right * 9;
                        f.Mission.Tick(0.1f);
                        check(
                            !f.Mission.InteractionAdvancing && !f.Mission.ObjectiveComplete,
                            "Leaving station range rolls back instead of installing remotely"
                        );
                        hold.OnPointerUp(finger);
                        f.Move(1);
                        hold.OnPointerDown(finger);
                        f.Mission.Tick(1f);
                        hold.OnPointerUp(finger);
                        button.onClick.Invoke();
                        check(
                            !f.Points[1].gameObject.activeSelf && f.Points[2].gameObject.activeSelf,
                            "Successful release cannot collect the next battery automatically"
                        );
                        var ammo = Get<Button>(view, "ammoRefillButton").GetComponent<BeachInteractionHold>();
                        check(ammo == null || !ammo.enabled, "Cloned ammo-refill button never inherits installation input");
                    }
                }
            }
        }
        finally
        {
            BeachTouchHitArea.SuspendEditorRefresh = refresh;
        }

        string report = log.Count + " installation checks passed in Edit Mode.\n" + string.Join("\n", log);
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Folder + "/Validation.txt", report);
        return report;
    }

    private static void Capture(BeachPhoneUIValidation.Fixture ui, string name)
    {
        Directory.CreateDirectory(Folder);
        ui.Camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = ui.Texture;
        var image = new Texture2D(ui.Texture.width, ui.Texture.height, TextureFormat.RGB24, false);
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

    private sealed class MissionFixture : IDisposable
    {
        public readonly GameObject Root;
        public readonly GameObject Avatar;
        public readonly Health Health;
        public readonly BeachChapterMission Mission;
        public readonly List<Transform> Points;

        public MissionFixture(int chapter)
        {
            Root = new GameObject("Installation validation " + chapter);
            Avatar = new GameObject("Player");
            Avatar.transform.SetParent(Root.transform);
            Health = Avatar.AddComponent<Health>();
            Health.ResetHealth();
            Mission = Root.AddComponent<BeachChapterMission>();
            Mission.Configure(Root.AddComponent<EnemyDirector>(), Avatar.transform, Health, null);
            Set(Mission, "chapter", BeachChapterCatalog.Get(chapter));
            Set(Mission, "stage", BeachStageCatalog.Get(chapter, 1));
            Set(Mission, "missionType", BeachMissionType.Secure);
            Set(Mission, "active", true);
            var props = new GameObject("Task props");
            props.transform.SetParent(Root.transform);
            Set(Mission, "missionRoot", props);
            Points = Get<List<Transform>>(Mission, "taskPoints");
            for (int i = 0; i < (chapter == 2 ? 4 : 2); i++)
            {
                var point = new GameObject("Node " + i);
                point.transform.SetParent(props.transform);
                point.transform.position = new Vector3(i * 10, 10000, 0);
                Points.Add(point.transform);
            }
        }

        public void Move(int index)
        {
            Avatar.transform.position = Points[index].position;
            Physics.SyncTransforms();
        }

        public void Dispose() => UnityEngine.Object.DestroyImmediate(Root);
    }
}
