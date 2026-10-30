using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Renders the authored UI clones at wide and 4:3 sizes without saving scenes, fonts or player data.
/// </summary>
public static class BeachStoryLayoutValidation
{
    private const string Output = "Docs/Testing/CoastalAdventure-20261030/";
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        Directory.CreateDirectory(Output);
        var original = SceneManager.GetActiveScene();
        var opened = new List<Scene>();
        var errors = new List<string>();
        var report = new List<string>();
        int checks = 0;
        try
        {
            foreach (string path in new[] { BeachEditorAssets.HubScene, BeachEditorAssets.BattleScene })
            {
                var scene = SceneManager.GetSceneByPath(path);
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    opened.Add(EditorSceneManager.OpenScene(path, OpenSceneMode.Additive));
                }
            }

            foreach (var size in new[] { new Vector2Int(1600, 900), new Vector2Int(1200, 900) })
            {
                using (var fixture = new BeachValidationUI.Fixture(true))
                {
                    fixture.Resize(size.x, size.y, new Rect(24f, 12f, size.x - 60f, size.y - 12f));
                    var presentation = fixture.Root.GetComponent<BeachCampaignPresentation>();
                    var detail = Get<TextMeshProUGUI>(presentation, "dialogDetail");
                    foreach (int chapter in Enumerable.Range(1, 25).OrderByDescending(c => BeachCampaignCatalog.Briefing(c).Length).Take(2))
                    {
                        Get<GameObject>(presentation, "dialog").SetActive(false);
                        presentation.ShowBriefing(chapter, null);
                        fixture.Layout();
                        Inspect(fixture, detail, "Briefing-" + chapter, errors, report, ref checks);
                        CheckConflicts(fixture, detail, detail.transform.parent, "Briefing-" + chapter, errors, ref checks);
                        Capture(fixture, "Story-Briefing-" + chapter + "-" + size.x + "x" + size.y + ".png");
                    }

                    Get<GameObject>(presentation, "dialog").SetActive(false);
                    var hint = Get<TextMeshProUGUI>(presentation, "actHint");
                    foreach (int cleared in Enumerable.Range(0, 26).OrderByDescending(c => BeachStoryCatalog.HubStatus(c).Length).Take(2))
                    {
                        var progress = new BeachProgress();
                        if (cleared > 0) progress.Loadout.RecordVictory(cleared, 0);
                        presentation.RefreshHub(new BeachProfile { unlockedChapter = Mathf.Min(25, cleared + 1) }, progress);
                        fixture.Layout();
                        Inspect(fixture, hint, "Hub-" + cleared, errors, report, ref checks);
                        CheckConflicts(fixture, hint, hint.transform.parent, "Hub-" + cleared, errors, ref checks);
                        Capture(fixture, "Story-Hub-" + cleared + "-" + size.x + "x" + size.y + ".png");
                    }
                }

                using (var fixture = new BeachValidationUI.Fixture(false))
                {
                    fixture.Resize(size.x, size.y, new Rect(24f, 12f, size.x - 60f, size.y - 12f));
                    var view = fixture.Root.GetComponent<BeachRunUI>();
                    typeof(BeachRunUI).GetField("controller", Hidden).SetValue(view, null);
                    var presentation = fixture.Root.GetComponent<BeachCampaignPresentation>();
                    var result = Get<TextMeshProUGUI>(presentation, "resultSummary");
                    var progress = new BeachProgress();
                    foreach (int chapter in Enumerable.Range(1, 25).OrderByDescending(c => BeachStoryCatalog.Resolution(c).Length).Take(2))
                    {
                        var run = new BeachRunModel();
                        run.Begin(chapter);
                        for (int wave = 1; wave <= 3; wave++)
                        {
                            run.ClearWave();
                            if (wave < 3) run.CompleteBuild();
                        }

                        view.Show(run, progress, new BeachBuild[3]);
                        presentation.ShowRun(run, chapter, true);
                        fixture.Layout();
                        Inspect(fixture, result, "Result-" + chapter, errors, report, ref checks);
                        CheckConflicts(fixture, result, result.transform.parent, "Result-" + chapter, errors, ref checks);
                        Capture(fixture, "Story-Result-" + chapter + "-" + size.x + "x" + size.y + ".png");
                    }

                    var candidates = Enumerable.Range(0, 75).OrderByDescending(i => BeachStoryCatalog.StageLine(i / 3 + 1, i % 3 + 1).Length).Take(2);
                    foreach (int candidate in candidates)
                    {
                        int chapter = candidate / 3 + 1;
                        int wave = candidate % 3 + 1;
                        var run = new BeachRunModel();
                        run.Begin(chapter);
                        for (int stage = 1; stage < wave; stage++)
                        {
                            run.ClearWave();
                            run.CompleteBuild();
                        }

                        view.Show(run, progress, new BeachBuild[3]);
                        view.UpdateEncounter(run, BeachStageCatalog.Get(chapter, wave).Title, Vector3.zero, false, 2, 0, false);
                        fixture.Layout();
                        var communication = Get<TextMeshProUGUI>(presentation, "memoryLabel");
                        string state = "Communication-" + chapter + "-" + wave;
                        Inspect(fixture, communication, state, errors, report, ref checks);
                        foreach (string field in new[] { "encounterLabel", "waveLabel", "walletLabel" })
                        {
                            var other = Get<TextMeshProUGUI>(view, field);
                            CheckPair(fixture, communication, other, state, errors, ref checks);
                        }

                        Capture(fixture, "Story-" + state + "-" + size.x + "x" + size.y + ".png");
                    }
                }
            }
        }
        finally
        {
            if (original.IsValid() && original.isLoaded) SceneManager.SetActiveScene(original);
            for (int i = opened.Count - 1; i >= 0; i--)
            {
                if (opened[i].IsValid() && opened[i].isLoaded) EditorSceneManager.CloseScene(opened[i], true);
            }

            File.WriteAllLines(Output + "StoryLayout.txt", report.Concat(errors));
        }

        if (errors.Count > 0) throw new InvalidOperationException("Story layout: " + errors.Count + " failures; " + string.Join("; ", errors.Take(5)));
        return "Story layout: " + checks + " checks passed; 1600x900 / 1200x900; previews in " + Output;
    }

    private static T Get<T>(object owner, string field) where T : class => owner.GetType().GetField(field, Hidden).GetValue(owner) as T;

    private static void Inspect(BeachValidationUI.Fixture fixture, TextMeshProUGUI label, string state, List<string> errors, List<string> report, ref int checks)
    {
        label.ForceMeshUpdate();
        float alpha = label.color.a;
        for (Transform parent = label.transform; parent != null; parent = parent.parent)
        {
            foreach (var group in parent.GetComponents<CanvasGroup>())
            {
                alpha *= group.alpha;
            }
        }

        checks++;
        var rect = label.rectTransform.rect;
        bool outside = label.textInfo.characterInfo.Take(label.textInfo.characterCount).Any(c => c.isVisible
            && (c.bottomLeft.x < rect.xMin - 1f || c.topRight.x > rect.xMax + 1f || c.bottomLeft.y < rect.yMin - 1f || c.topRight.y > rect.yMax + 1f));
        if (!label.isActiveAndEnabled || alpha < 0.9f || label.isTextOverflowing || outside)
        {
            errors.Add(state + " invisible/overflow: " + label.name + " alpha=" + alpha + " rect=" + rect.size + " font=" + label.fontSize);
        }

        checks++;
        if (label.textInfo.characterInfo.Take(label.textInfo.characterCount).Any(c => c.isVisible
            && (c.textElement == null || c.textElement.unicode != c.character)))
        {
            errors.Add(state + " missing or substituted glyph: " + label.name);
        }

        checks++;
        var pixels = fixture.Pixels(label.rectTransform);
        if (pixels.xMin < -1f || pixels.yMin < -1f || pixels.xMax > fixture.Texture.width + 1f || pixels.yMax > fixture.Texture.height + 1f)
        {
            errors.Add(state + " outside screen: " + pixels);
        }

        report.Add(state + " " + fixture.Texture.width + "x" + fixture.Texture.height + " rect=" + rect.size
            + " font=" + label.fontSize + " alpha=" + alpha + " overflowing=" + label.isTextOverflowing + " text=" + label.text.Replace("\n", " | "));
    }

    private static void CheckConflicts(BeachValidationUI.Fixture fixture, TextMeshProUGUI label, Transform panel, string state, List<string> errors, ref int checks)
    {
        foreach (var other in panel.GetComponentsInChildren<TextMeshProUGUI>(false))
        {
            if (other != label) CheckPair(fixture, label, other, state, errors, ref checks);
        }
    }

    private static void CheckPair(BeachValidationUI.Fixture fixture, TextMeshProUGUI label, TextMeshProUGUI other, string state, List<string> errors, ref int checks)
    {
        if (other == null || !other.isActiveAndEnabled) return;
        other.ForceMeshUpdate();
        checks++;
        if (Ink(fixture, label).Overlaps(Ink(fixture, other))) errors.Add(state + " text collision: " + label.name + " / " + other.name);
    }

    private static Rect Ink(BeachValidationUI.Fixture fixture, TextMeshProUGUI label)
    {
        var visible = label.textInfo.characterInfo.Take(label.textInfo.characterCount).Where(c => c.isVisible).ToArray();
        if (visible.Length == 0) return new Rect(-10000f, -10000f, 0f, 0f);
        var low = new Vector3(visible.Min(c => c.bottomLeft.x), visible.Min(c => c.bottomLeft.y), 0f);
        var high = new Vector3(visible.Max(c => c.topRight.x), visible.Max(c => c.topRight.y), 0f);
        Vector2 a = RectTransformUtility.WorldToScreenPoint(fixture.Camera, label.rectTransform.TransformPoint(low));
        Vector2 b = RectTransformUtility.WorldToScreenPoint(fixture.Camera, label.rectTransform.TransformPoint(high));
        return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
    }

    private static void Capture(BeachValidationUI.Fixture fixture, string name)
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
            File.WriteAllBytes(Output + name, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            if (image != null) UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
