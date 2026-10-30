using System;
using System.Collections.Generic;
using System.Reflection;
#if UNITY_EDITOR
using TMPro;
using UnityEngine;
#endif

/// <summary>
/// Pure catalog checks. Does not enter Play Mode, touch scenes, or write profile data.
/// </summary>
public static class BeachStoryValidation
{
    public static string Validate()
    {
        Type catalog = FindType("BeachStoryCatalog");
        if (catalog == null) throw new InvalidOperationException("Missing campaign story catalog");
        int checks = 0;
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok) throw new InvalidOperationException(label);
            checks++;
        };
        var briefings = new HashSet<string>();
        var resolutions = new HashSet<string>();
        for (int chapter = 1; chapter <= 25; chapter++)
        {
            string briefing = Read(catalog, "Briefing", chapter);
            string resolution = Read(catalog, "Resolution", chapter);
            check(!string.IsNullOrWhiteSpace(briefing), "Chapter briefing " + chapter);
            check(!string.IsNullOrWhiteSpace(resolution), "Chapter resolution " + chapter);
            check(briefings.Add(briefing), "Distinct chapter cause " + chapter);
            check(resolutions.Add(resolution), "Distinct chapter consequence " + chapter);
            for (int wave = 1; wave <= 3; wave++)
            {
                string line = Read(catalog, "StageLine", chapter, wave);
                string aftermath = Read(catalog, "Aftermath", chapter, wave);
                check(!string.IsNullOrWhiteSpace(line), "Stage communication " + chapter + "/" + wave);
                check(!string.IsNullOrWhiteSpace(aftermath), "Stage consequence " + chapter + "/" + wave);
                check(line.Length <= 36, "Communication fits short hint " + chapter + "/" + wave);
                check(aftermath.Length <= 62, "Consequence fits handoff " + chapter + "/" + wave);
            }
        }

        foreach (int chapter in new[] { int.MinValue, -1, 0, 26, int.MaxValue })
        {
            int expected = chapter < 1 ? 1 : 25;
            check(Read(catalog, "Briefing", chapter) == Read(catalog, "Briefing", expected), "Briefing chapter clamp");
            check(Read(catalog, "Resolution", chapter) == Read(catalog, "Resolution", expected), "Resolution chapter clamp");
            foreach (int wave in new[] { int.MinValue, 0, 1, 2, 3, 4, int.MaxValue })
            {
                int expectedWave = wave < 1 ? 1 : wave > 3 ? 3 : wave;
                check(Read(catalog, "StageLine", chapter, wave) == Read(catalog, "StageLine", expected, expectedWave), "Stage chapter/wave clamp");
                check(Read(catalog, "Aftermath", chapter, wave) == Read(catalog, "Aftermath", expected, expectedWave), "Aftermath chapter/wave clamp");
            }
        }

        for (int cleared = 0; cleared <= 25; cleared++)
        {
            check(!string.IsNullOrWhiteSpace(Read(catalog, "HubStatus", cleared)), "Hub progression " + cleared);
        }

        check(Read(catalog, "HubStatus", int.MinValue) == Read(catalog, "HubStatus", 0), "Hub lower clamp");
        check(Read(catalog, "HubStatus", int.MaxValue) == Read(catalog, "HubStatus", 25), "Hub upper clamp");
        check(Read(catalog, "HubStatus", 24) != Read(catalog, "HubStatus", 25), "Evacuation and island-heart outcomes remain distinct");
#if UNITY_EDITOR
        ValidatePresentation(check);
#endif
        return "Story: " + checks + " checks passed; 25 chapters / 75 stages; no profile writes or Play Mode";
    }

#if UNITY_EDITOR
    private static void ValidatePresentation(Action<bool, string> check)
    {
        if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var root = new GameObject("Temporary story validation");
        try
        {
            var presentation = root.AddComponent<BeachCampaignPresentation>();
            var memory = AddLabel(root, presentation, "memoryLabel");
            var toast = AddLabel(root, presentation, "stageToast");
            var result = AddLabel(root, presentation, "resultSummary");
            var aftermath = AddLabel(root, presentation, "upgradeMemory");
            for (int chapter = 1; chapter <= 25; chapter++)
            {
                check(BeachChapterCatalog.Get(chapter).Story == BeachStoryCatalog.Briefing(chapter), "Loading story entry " + chapter);
                check(BeachCampaignCatalog.Briefing(chapter).Contains(BeachStoryCatalog.Briefing(chapter)), "Briefing story entry " + chapter);
                var run = new BeachRunModel();
                run.Begin(chapter);
                for (int wave = 1; wave <= 3; wave++)
                {
                    presentation.BeginStage(run);
                    check(memory.gameObject.activeSelf && !toast.gameObject.activeSelf, "One nonmodal communication " + chapter + "/" + wave);
                    check(memory.text == BeachStoryCatalog.StageLine(chapter, wave) && !memory.raycastTarget, "Communication is readable without blocking input");
                    memory.gameObject.SetActive(false);
                    presentation.BeginStage(run);
                    check(!memory.gameObject.activeSelf, "Redraw cannot replay already dismissed communication");
                    run.ClearWave();
                    presentation.ShowRun(run, chapter - 1);
                    presentation.BeginStage(run);
                    check(!memory.gameObject.activeSelf && !toast.gameObject.activeSelf, "Safe staging and results do not show next objective communication");
                    check(aftermath.text == BeachStoryCatalog.Aftermath(chapter, wave), "Stage handoff consequence");
                    if (wave < 3) run.CompleteBuild();
                }

                check(result.text == BeachStoryCatalog.Resolution(chapter), "Chapter outcome shown only at victory");
                presentation.ShowRun(run, chapter, true);
                check(!result.text.Contains("+1 海晶"), "Successful settlement cannot display removed chapter crystals");
                presentation.ShowRun(run, chapter, false);
                check(!result.text.Contains("+1 海晶"), "Redraw cannot invent a settlement");
            }

            var trial = new BeachRunModel();
            trial.BeginShopTrial();
            presentation.ShowRun(trial, 0, true);
            presentation.BeginStage(trial);
            check(string.IsNullOrEmpty(result.text) && !memory.gameObject.activeSelf, "Shop trial hides campaign story and rewards");
            trial.BeginTacticalPrototype();
            presentation.ShowRun(trial, 0, true);
            presentation.BeginStage(trial);
            check(string.IsNullOrEmpty(result.text) && !memory.gameObject.activeSelf, "Tactical sample hides campaign story and rewards");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static TextMeshProUGUI AddLabel(GameObject root, BeachCampaignPresentation presentation, string field)
    {
        var labelObject = new GameObject(field, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(root.transform, false);
        var label = labelObject.GetComponent<TextMeshProUGUI>();
        typeof(BeachCampaignPresentation).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(presentation, label);
        return label;
    }
#endif

    private static Type FindType(string name)
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type type = assembly.GetType(name);
            if (type != null) return type;
        }

        return null;
    }

    private static string Read(Type catalog, string name, params int[] values)
    {
        var types = new Type[values.Length];
        var arguments = new object[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            types[i] = typeof(int);
            arguments[i] = values[i];
        }

        MethodInfo method = catalog.GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, types, null);
        if (method == null) throw new InvalidOperationException("Missing story API " + name);
        return method.Invoke(null, arguments) as string;
    }
}
