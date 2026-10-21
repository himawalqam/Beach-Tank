using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Behavior assertions and reversible Play Mode save isolation.
/// </summary>
public static class BeachAdventureValidation
{
    private sealed class Memory : IBeachStorage
    {
        public readonly Dictionary<string, string> values = new Dictionary<string, string>();
        public bool fail;

        public bool TryRead(string key, out string value)
        {
            values.TryGetValue(key, out value);
            return true;
        }

        public bool TryWrite(string key, string value)
        {
            if (fail) return false;
            values[key] = value;
            return true;
        }
    }

    [Serializable]
    private sealed class Pref
    {
        public string key;
        public string value;
        public bool existed;
    }

    [Serializable]
    private sealed class Prefs
    {
        public Pref[] values;
    }

    private const string BackupPath = ".utmp/adventure-qa/prefs-before.json";

    public static float FilledWidth(Image image)
    {
        using (var vertices = new VertexHelper())
        {
            typeof(Image).GetMethod(
                "OnPopulateMesh",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
                null,
                new[] { typeof(VertexHelper) },
                null
            ).Invoke(image, new object[] { vertices });
            float minimum = float.PositiveInfinity;
            float maximum = float.NegativeInfinity;
            var vertex = new UIVertex();
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref vertex, i);
                minimum = Mathf.Min(minimum, vertex.position.x);
                maximum = Mathf.Max(maximum, vertex.position.x);
            }

            return vertices.currentVertCount > 0 ? maximum - minimum : 0f;
        }
    }

    public static string CaptureLive(string path, int width = 1600, int height = 900)
    {
        var camera = Camera.main;
        if (camera == null) throw new InvalidOperationException("Main camera required.");
        var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>().Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray();
        var previousCameras = canvases.Select(c => c.worldCamera).ToArray();
        var previousDistances = canvases.Select(c => c.planeDistance).ToArray();
        var target = new RenderTexture(width, height, 24);
        var previousTarget = camera.targetTexture;
        var previousActive = RenderTexture.active;
        float previousAspect = camera.aspect;
        Texture2D image = null;
        try
        {
            camera.targetTexture = target;
            camera.aspect = width / (float)height;
            foreach (var canvas in canvases)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = camera.nearClipPlane + 0.3f;
            }

            Canvas.ForceUpdateCanvases();
            camera.Render();
            RenderTexture.active = target;
            image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.WriteAllBytes(path, image.EncodeToPNG());
            return path;
        }
        finally
        {
            for (int i = 0; i < canvases.Length; i++)
            {
                canvases[i].renderMode = RenderMode.ScreenSpaceOverlay;
                canvases[i].worldCamera = previousCameras[i];
                canvases[i].planeDistance = previousDistances[i];
            }

            camera.targetTexture = previousTarget;
            camera.aspect = previousAspect;
            RenderTexture.active = previousActive;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            if (image != null)
            {
                UnityEngine.Object.DestroyImmediate(image);
            }

            Canvas.ForceUpdateCanvases();
        }
    }

    public static string IsolateSaves()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Back up before Play Mode.");
        if (System.IO.File.Exists(BackupPath))
        {
            throw new InvalidOperationException("Restore the previous QA backup before starting another session.");
        }

        string[] keys = {
            BeachSaveRepository.Key,
            BeachSaveRepository.BackupKey,
            BeachProfileRepository.Key,
            BeachProfileRepository.BackupKey
        };
        var snapshot = new Prefs {
            values = keys.Select(key => new Pref { key = key, value = PlayerPrefs.GetString(key, ""), existed = PlayerPrefs.HasKey(key) }).ToArray()
        };
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(BackupPath));
        System.IO.File.WriteAllText(BackupPath, JsonUtility.ToJson(snapshot, true));
        string progress = BeachSaveRepository.Encode(new BeachProgress(500));
        string profile = BeachProfileRepository.Encode(new BeachProfile());
        PlayerPrefs.SetString(keys[0], progress);
        PlayerPrefs.SetString(keys[1], progress);
        PlayerPrefs.SetString(keys[2], profile);
        PlayerPrefs.SetString(keys[3], profile);
        PlayerPrefs.Save();
        return "User save keys backed up with presence flags; isolated QA wallet 500 and default swimmer enabled.";
    }

    public static string RestoreSaves()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before restoring.");
        var snapshot = JsonUtility.FromJson<Prefs>(System.IO.File.ReadAllText(BackupPath));
        foreach (var item in snapshot.values)
        {
            if (item.existed)
            {
                PlayerPrefs.SetString(item.key, item.value);
            }
            else
            {
                PlayerPrefs.DeleteKey(item.key);
            }
        }

        PlayerPrefs.Save();
        System.IO.File.Move(BackupPath, BackupPath + ".restored-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"));
        return "Original user save keys and their original presence restored exactly.";
    }

    public static string Run()
    {
        return BeachValidationStorageScope.Run(RunIsolated);
    }

    private static string RunIsolated()
    {
        int count = 0;
        Action<bool, string> check = (pass, name) =>
        {
            if (!pass) throw new InvalidOperationException("Adventure: " + name);
            count++;
        };
        var model = new BeachAdventureModel();
        check(model.Level == 1 && model.Needed == 25, "Initial level");
        check(model.Defeat(false) == 2 && model.Experience == 10 && model.Coins == 2, "Ordinary kill pays immediately");
        model.Defeat(false);
        model.Defeat(false);
        check(model.Level == 2 && model.Experience == 5 && model.Kills == 3, "XP rollover on third kill");
        check(model.Defeat(true) == 15 && model.Level == 3 && model.Experience == 10, "Boss XP and reward");
        for (int i = 0; i < 1000; i++)
        {
            model.Defeat(true);
        }

        check(model.Level == 15 && model.Experience == 0, "Level cap");
        model.Reset();
        check(model.Level == 1 && model.Kills == 0 && model.Coins == 0, "Session reset");
        var run = new BeachRunModel();
        run.AddKillReward(5);
        check(run.EarnedCoins == 0, "Menu cannot receive kills");
        run.Begin();
        run.AddKillReward(15);
        run.Fail();
        check(run.EarnedCoins == 15, "Defeat retains kill earnings");
        var bank = new BeachProgress(500);
        check(bank.BuyWeapon(1) && bank.Coins == 380 && bank.SelectedWeapon == 1, "Buy and equip rapid weapon");
        check(!bank.BuyWeapon(1) && bank.Coins == 380, "Owned purchase cannot charge twice");
        check(bank.BuyCharacter(1, 180) && bank.Coins == 200 && bank.OwnsCharacter(1), "Character purchase");
        check(!bank.BuyWeapon(2) && bank.Coins == 200 && !bank.OwnsWeapon(2), "Insufficient funds retain wallet and inventory");
        check(!bank.SelectWeapon(2) && bank.SelectWeapon(0), "Equip requires ownership");
        check(!bank.BuyCharacter(-1, 5) && !bank.BuyCharacter(2, -5), "Invalid purchases rejected");
        var memory = new Memory();
        var repository = new BeachSaveRepository(memory);
        repository.Load(null);
        check(repository.Save(bank), "Save one inventory-wallet snapshot");
        var reloaded = new BeachSaveRepository(memory).Load(null);
        check(
            reloaded.Coins == 200 && reloaded.OwnsWeapon(1) && reloaded.OwnsCharacter(1) && reloaded.SelectedWeapon == 0,
            "Reload purchased inventory"
        );
        string snapshot = BeachSaveRepository.Encode(bank);
        BeachProgress decoded;
        bool future;
        check(
            !BeachSaveRepository.Decode(snapshot.Replace("\"coins\":200", "\"coins\":201"), out decoded, out future),
            "Coin corruption rejected"
        );
        check(
            !BeachSaveRepository.Decode(snapshot.Replace("\"weaponMask\":3", "\"weaponMask\":7"), out decoded, out future),
            "Inventory corruption rejected"
        );
        string checksum;
        unchecked
        {
            checksum = ((uint)160 * 16777619u ^ (uint)2 * 2166136261u ^ 0xBEAC0002u).ToString("X8");
        }

        check(
            BeachSaveRepository.Decode(
                "{\"version\":2,\"coins\":160,\"weaponLevel\":2,\"checksum\":\"" + checksum + "\"}",
                out decoded,
                out future
            ) && decoded.Coins == 435 && decoded.Mastery(0) == 0 && decoded.OwnsWeapon(0) && !decoded.OwnsWeapon(1),
            "v2 save migrates without losing coins"
        );
        check(!BeachSaveRepository.Decode("{\"version\":7}", out decoded, out future) && future, "Future version detected");
        string before = memory.values[BeachSaveRepository.Key];
        memory.fail = true;
        check(
            !repository.Save(new BeachProgress(1)) && memory.values[BeachSaveRepository.Key] == before,
            "Failed save preserves last committed snapshot"
        );
        var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>(BeachHubSetup.CharactersPath);
        foreach (var id in new[] { "default", "summer" })
        {
            var entry = catalog.Find(id);
            check(
                entry.Available && entry.portrait != null && BeachCharacterBinding.Compatible(entry.playerPrefab),
                "Swimmer integrated " + id
            );
            var animator = entry.playerPrefab.GetComponent<Animator>();
            check(animator.avatar.isHuman && animator.avatar.isValid, "Swimmer animation rig " + id);
            check(entry.playerPrefab.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh.vertexCount > 0, "Swimmer real mesh " + id);
        }

        var crab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Quaternius/Monsters/Crab.fbx");
        check(crab.GetComponentInChildren<Renderer>().sharedMaterial.mainTexture != null, "Crab source material has texture");
        var view = UnityEngine.Object.FindObjectOfType<BeachRunUI>(true);
        check(view != null, "Battle scene loaded");
        foreach (var image in view.GetComponentsInChildren<Image>(true).Where(i => i.type == Image.Type.Filled))
        {
            check(image.sprite != null, "Filled image has source sprite " + image.name);
        }

        var healthHud = UnityEngine.Object.FindObjectOfType<UIManager>(true);
        var healthFill = (Image)new SerializedObject(healthHud).FindProperty("healthFill").objectReferenceValue;
        float previous = healthFill.fillAmount;
        try
        {
            healthFill.fillAmount = 0.75f;
            check(
                Mathf.Abs(FilledWidth(healthFill) / ((RectTransform)healthFill.transform).rect.width - 0.75f) < 0.001f,
                "Health bar geometry really shrinks to 75 percent"
            );
        }
        finally
        {
            healthFill.fillAmount = previous;
        }

        check(
            UnityEngine.Object.FindObjectOfType<BeachAdventure>(true) != null && UnityEngine.Object.FindObjectOfType<BeachShopUI>(true) != null,
            "Shop and adventure authored"
        );
        return count + " adventure checks passed: progression, purchase ownership, atomic snapshots, v2 migration, corruption/future protection, actor rigs, Crab and filled bars.";
    }
}
