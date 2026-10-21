using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Targeted roster restoration and decorative thinning through the Editor.
/// </summary>
public static class BeachCharacterTownRevisionSetup
{
    public const string Evidence = "Docs/Testing/CharacterTown-20261020/";

    private static void Guard()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        Directory.CreateDirectory(Evidence);
    }

    public static string RestoreRoster()
    {
        Guard();
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        foreach (var source in BeachUserCharactersSetup.Sources.Where(s => s.id == "default" || s.id == "summer" || s.id == "tide"))
        {
            var entry = catalog.characters.Single(e => e.id == source.id);
            entry.playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BeachUserCharactersSetup.Output + "User_" + source.slug + "_Player.prefab");
            entry.portrait = AssetDatabase.LoadAssetAtPath<Sprite>(BeachUserCharactersSetup.Output + source.slug + ".png");
            if (!BeachCharacterBinding.Compatible(entry.playerPrefab) || entry.portrait == null)
            {
                throw new InvalidOperationException("Missing restored character " + source.slug);
            }

            var skill = BeachCharacterAbilities.Get(entry.id);
            entry.novaTitle = skill.Title;
            entry.novaCooldown = skill.Cooldown;
            entry.specialty = BeachCharacterAbilities.CardSummary(entry.id);
        }

        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();
        var scene = SceneManager.GetSceneByPath(BeachHubSetup.HubPath);
        bool opened = !scene.isLoaded;
        if (opened)
        {
            scene = EditorSceneManager.OpenScene(BeachHubSetup.HubPath, OpenSceneMode.Additive);
        }
        else if (scene.isDirty) throw new InvalidOperationException("Menu has unsaved edits; save before roster authoring");
        try
        {
            var menu = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachMainMenu>(true)).Single();
            var menuFields = new SerializedObject(menu);
            var array = menuFields.FindProperty("characterButtons");
            if (array.arraySize != catalog.characters.Length) throw new InvalidOperationException("Roster wiring mismatch");
            for (int i = 0; i < 3; i++)
            {
                var button = (Button)array.GetArrayElementAtIndex(i).objectReferenceValue;
                button.gameObject.SetActive(true);
                button.interactable = true;
                button.transform.Find("Portrait").GetComponent<Image>().sprite = catalog.characters[i].portrait;
                button.GetComponentInChildren<TextMeshProUGUI>(true).text = catalog.characters[i].title + "\n<size=80%>" + catalog.characters[i].specialty + "</size>";
            }

            foreach (var text in menu.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (text.name == "ModelCredits")
                {
                    text.text = "Arisa / Souta / Yong / Baka / Elle / Futaba\nMona / Mike / Ryan / Aoi / Tactical / Polyart";
                }

                if (text.text.StartsWith("角色收藏 /"))
                {
                    text.text = "角色收藏 / 12";
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            if (opened)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        return "Character0/1/2 restored as Arisa/Souta/Yong; original IDs, ownership bits and default Futaba retained";
    }

    private static string PropPath(GameObject go) => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);

    private static bool SmallDecoration(GameObject go)
    {
        string path = PropPath(go);
        if (!path.StartsWith("Assets/Stylized Medieval Kingdom URP/Prefabs/")) return false;
        string name = Path.GetFileNameWithoutExtension(path);
        bool flora = name.StartsWith("Flower") || name.StartsWith("Mushroom") || name.StartsWith("Reed");
        bool goods = path.Contains("/Market/") && !name.StartsWith("Market") && !name.StartsWith("Canopy");
        bool loose = new[] {
            "Bag_",
            "Barrel",
            "Bucket",
            "Plank_",
            "Mug",
            "Stool",
            "LeatherBag",
            "Shield_",
            "Nail",
            "Hay_",
            "Cuted Wood"
        }.Any(name.StartsWith);
        return flora || goods || loose;
    }

    public static string ThinTown()
    {
        Guard();
        const string path = "Assets/Scenes/KingdomBattle.unity";
        var original = SceneManager.GetActiveScene();
        var scene = SceneManager.GetSceneByPath(path);
        bool opened = !scene.isLoaded;
        if (opened)
        {
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        if (scene.isDirty) throw new InvalidOperationException("Town has unsaved edits; save before thinning");
        string backup = ".utmp/town-before-thinning-20261020.unity";
        if (!File.Exists(backup))
        {
            File.Copy(path, backup);
        }

        try
        {
            SceneManager.SetActiveScene(scene);
            var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).Where(PrefabUtility.IsAnyPrefabInstanceRoot).ToArray();
            var candidates = all.Where(SmallDecoration).Where(g =>
            {
                var p = g.transform.position;
                return p.x > -90 && p.x < 65 && p.z > -140 && p.z < 30;
            }).ToArray();
            var remove = new List<GameObject>();
            foreach (var group in candidates.GroupBy(g => PropPath(g) + ":" + Mathf.FloorToInt(g.transform.position.x / 12) + ":" + Mathf.FloorToInt(g.transform.position.z / 12)))
            {
                var ordered = group.OrderBy(g => g.transform.position.x).ThenBy(g => g.transform.position.z).ThenBy(g => g.transform.position.y).ToArray();
                for (int i = 1; i < ordered.Length; i++)
                {
                    if (i % 3 != 0)
                    {
                        remove.Add(ordered[i]);
                    }
                }
            }

            var lines = remove.Select(g => PropPath(g) + " | " + g.name + " | " + g.transform.position.ToString("F3")).ToList();
            foreach (var go in remove)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }

            Physics.SyncTransforms();
            // Deleted colliders must also disappear from the navigation data.
            var surface = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<NavMeshSurface>()).Single();
            var data = surface.navMeshData;
            surface.RemoveData();
            surface.navMeshData = null;
            surface.BuildNavMesh();
            var baked = surface.navMeshData;
            if (baked == null) throw new InvalidOperationException("Town navigation bake failed");
            surface.RemoveData();
            EditorUtility.CopySerialized(baked, data);
            UnityEngine.Object.DestroyImmediate(baked);
            surface.navMeshData = data;
            surface.AddData();
            EditorUtility.SetDirty(data);
            EditorUtility.SetDirty(surface);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            lines.Insert(0, "Removed " + remove.Count + " of " + candidates.Length + " small decoration instances; backup=" + backup);
            File.WriteAllLines(Evidence + "RemovedProps.txt", lines);
            return lines[0];
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            if (opened)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
