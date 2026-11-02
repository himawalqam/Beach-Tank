using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Author inspectable device clearings and separate regional arrival points without rebuilding a scene.</summary>
public static class BeachMissionPlacementTools
{
    public static string AuthorOpenScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.path != BeachEditorAssets.BattleScene && scene.path != BeachEditorAssets.KingdomScene)
        {
            throw new InvalidOperationException("Open a campaign scene in EditMode.");
        }
        GameObject[] roots = scene.GetRootGameObjects();
        var layout = roots.SelectMany(r => r.GetComponentsInChildren<BeachTownLayout>(true)).Single();
        var arena = roots.SelectMany(r => r.GetComponentsInChildren<ArenaBoundary>(true)).Single();
        var water = roots.SelectMany(r => r.GetComponentsInChildren<WaterRefugeZone>(true)).Single();
        var occupied = new List<Vector3>();
        var movedGates = new HashSet<BeachSpawnGate>();
        var report = new List<string>();
        Undo.RecordObject(layout, "Author safe mission areas");
        foreach (BeachTownLayout.Region region in layout.Regions)
        {
            occupied.Clear();
            var devices = new List<Vector3>();
            Vector3[] offsets = { new Vector3(-10f, 0f, -8f), new Vector3(10f, 0f, -8f), new Vector3(0f, 0f, 12f) };
            foreach (Vector3 offset in offsets)
            {
                if (!BeachMissionPlacement.TryFind(region.center + offset, region.center, arena, water, scene, occupied, out Vector3 point))
                {
                    throw new InvalidOperationException(region.title + ": no open device clearing.");
                }
                devices.Add(point);
                occupied.Add(point);
            }
            if (!BeachMissionPlacement.TryFind(region.center + new Vector3(0f, 0f, -17f), region.center,
                arena, water, scene, occupied, out Vector3 entry, 1.5f))
            {
                throw new InvalidOperationException(region.title + ": no safe player entry.");
            }
            region.facilityPoints = devices.ToArray();
            region.playerEntry = entry;
            region.hasPlayerEntry = true;
            occupied.Add(entry);
            int gateCount = 0;
            foreach (BeachSpawnGate gate in region.gates)
            {
                if (gate == null || !movedGates.Add(gate)) continue;
                if (!BeachMissionPlacement.TryFind(gate.transform.position, region.center, arena, water,
                    scene, occupied, out Vector3 arrival, 2f))
                {
                    throw new InvalidOperationException(region.title + ": no clear enemy entry for " + gate.title);
                }
                Undo.RecordObject(gate.transform, "Clear regional enemy entry");
                gate.transform.position = arrival;
                occupied.Add(arrival);
                gateCount++;
            }
            region.bossGates = region.gates;
            report.Add(region.title + ": 3 clearings, player " + entry.ToString("F2") + ", " + gateCount + " enemy entries");
        }
        if (scene.path == BeachEditorAssets.KingdomScene)
        {
            var routes = new List<BeachTownLayout.ChapterRoute>();
            for (int chapter = 13; chapter <= 25; chapter++)
            {
                int[] regions = Enumerable.Range(1, 3).Select(wave => layout.RegionFor(chapter, wave)).ToArray();
                routes.Add(new BeachTownLayout.ChapterRoute { chapter = chapter, entry = layout.Stage(regions[0]).playerEntry, regions = regions });
            }
            layout.ConfigureChapterRoutes(routes.ToArray());
        }
        EditorUtility.SetDirty(layout);
        EditorSceneManager.MarkSceneDirty(scene);
        return string.Join("\n", report);
    }
}
