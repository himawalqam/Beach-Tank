using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class CoastTraversalProbe
{
    public static string Run()
    {
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        try
        {
            var checks = new List<string>();
            checks.AddRange(BeachAsianTownValidation.Traversal());
            string result = string.Join("\n", checks);
            File.WriteAllText("Docs/Testing/CoastShop-20261016/Traversal.txt", result);
            return result;
        }
        finally
        {
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }
}
