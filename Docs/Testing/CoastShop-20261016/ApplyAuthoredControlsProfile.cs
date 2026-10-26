using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

public static class ApplyAuthoredControlsProfile
{
    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BeachPlatformStorage.EditorValidationStorage != null)
        {
            throw new InvalidOperationException("Real Edit Mode profile required, outside test storage scope");
        }

        string wallet = PlayerPrefs.GetString(BeachSaveRepository.Key, "");
        string raw = PlayerPrefs.GetString(BeachProfileRepository.Key, "");
        BeachProfile profile;
        bool future;
        if (!BeachProfileRepository.Decode(raw, out profile, out future)) return "No readable custom profile to migrate";
        var before = JObject.Parse(JsonUtility.ToJson(profile));
        before.Remove("controls");
        Directory.CreateDirectory("Temp/CoastShopBefore-20261016");
        File.WriteAllText("Temp/CoastShopBefore-20261016/Profile-before.json", raw);
        File.WriteAllText(
            "Temp/CoastShopBefore-20261016/Profile-backup-before.json",
            PlayerPrefs.GetString(BeachProfileRepository.BackupKey, "")
        );
        var defaults = AssetDatabase.LoadAssetAtPath<BeachControlDefaults>(BeachEditorAssets.DefaultsPath);
        var ids = defaults.poses.Select(p => p.id).Concat(new[] { "Crouch" }).ToArray();
        int removed = profile.controls.RemoveAll(p => ids.Contains(p.id));
        if (removed == 0) return "Already using the new authored defaults";
        var repository = new BeachProfileRepository(new BeachPlatformStorage());
        repository.Load();
        if (!repository.Save(profile)) throw new InvalidOperationException("Profile layout save failed; backup preserved");
        BeachProfile saved;
        if (!BeachProfileRepository.Decode(PlayerPrefs.GetString(BeachProfileRepository.Key), out saved, out future))
        {
            throw new InvalidOperationException("Saved profile did not decode");
        }

        var after = JObject.Parse(JsonUtility.ToJson(saved));
        after.Remove("controls");
        if (!JToken.DeepEquals(before, after) || wallet != PlayerPrefs.GetString(BeachSaveRepository.Key, ""))
        {
            throw new InvalidOperationException("Non-layout data changed");
        }

        string report = "Applied authored default layout to current local profile by removing " + removed + " outdated control overrides. All non-layout profile fields and wallet bytes unchanged. Sensitivity, audio, dual fire and progress preserved. Backup: Temp/CoastShopBefore-20261016.";
        File.WriteAllText("Docs/Testing/CoastShop-20261016/LocalControlsMigration.txt", report);
        return report;
    }
}
