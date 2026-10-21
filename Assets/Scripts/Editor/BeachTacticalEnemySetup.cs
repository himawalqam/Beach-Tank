using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class BeachTacticalEnemySetup
{
    private const string Folder = "Assets/Gameplay/TacticalEnemies";

    private static void Value(UnityEngine.Object obj, string key, int value)
    {
        var so = new SerializedObject(obj);
        so.FindProperty(key).intValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            AssetDatabase.CreateFolder("Assets/Gameplay", "TacticalEnemies");
        }

        string[] sources = { "Mushroom_Enemy", "Crab_Boss", "Ghost_Enemy", "Cactus_Enemy", "Bee_Enemy", "Bat_Enemy" };
        var prefabs = new GameObject[6];
        for (int i = 0; i < 6; i++)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/FreeArt/" + sources[i] + ".prefab");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(source);
            root.name = ((BeachEnemyKind)i).ToString();
            try
            {
                var boss = root.GetComponent<BeachBossController>();
                if (boss != null)
                {
                    UnityEngine.Object.DestroyImmediate(boss);
                }

                var actor = root.GetComponent<BeachEnemyArchetype>() ?? root.AddComponent<BeachEnemyArchetype>();
                Value(actor, "kind", i);
                if (root.GetComponent<BeachEnemyStatus>() == null)
                {
                    root.AddComponent<BeachEnemyStatus>();
                }

                var habitat = root.GetComponent<EnemyHabitat>() ?? root.AddComponent<EnemyHabitat>();
                Value(habitat, "region", 0);
                Value(habitat, "unlockChapter", BeachThreatPlan.Unlock((BeachEnemyKind)i));
                var hs = new SerializedObject(habitat);
                hs.FindProperty("groundedMovement").boolValue = i == 1 || i == 3;
                hs.FindProperty("populationLimit").intValue = i == 2 || i == 4 ? 2 : 4;
                hs.ApplyModifiedPropertiesWithoutUndo();
                var hp = new SerializedObject(root.GetComponent<Health>());
                hp.FindProperty("maxHealth").floatValue = i == 1 ? 80 : i == 2 ? 55 : i == 3 ? 100 : i == 4 ? 65 : i == 5 ? 40 : 55;
                hp.ApplyModifiedPropertiesWithoutUndo();
                if (i == 1)
                {
                    foreach (Transform child in root.transform)
                    {
                        child.localScale *= 0.65f;
                    }

                    var capsule = root.GetComponent<CapsuleCollider>();
                    if (capsule != null)
                    {
                        capsule.radius = 0.7f;
                        capsule.height = 1.6f;
                        capsule.center = Vector3.up * 0.8f;
                    }

                    var agent = root.GetComponent<NavMeshAgent>();
                    agent.radius = 0.65f;
                    agent.height = 1.6f;
                    agent.speed = 3.6f;
                }

                BeachEnemyWaterSetup.ConfigureVisual(root, i);
                prefabs[i] = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + ((BeachEnemyKind)i) + ".prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        var original = SceneManager.GetActiveScene();
        var loaded = SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool opened = !loaded.isLoaded;
        if (opened)
        {
            loaded = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        }

        try
        {
            var director = loaded.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EnemyDirector>(true)).Single();
            var so = new SerializedObject(director);
            var array = so.FindProperty("tacticalEnemyPrefabs");
            array.arraySize = 6;
            for (int i = 0; i < 6; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = prefabs[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(loaded);
            EditorSceneManager.SaveScene(loaded);
            AssetDatabase.SaveAssets();
            return "Six enemy prefabs authored (one shooter + five threats); SampleScene director wired. Existing CC0 rigs retained.";
        }
        finally
        {
            if (opened)
            {
                EditorSceneManager.CloseScene(loaded, true);
            }

            SceneManager.SetActiveScene(original);
        }
    }
}
