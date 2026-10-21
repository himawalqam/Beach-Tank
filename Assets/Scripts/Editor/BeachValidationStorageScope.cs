using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Test fixtures use copied, in-memory stores; their teardown cannot overwrite PlayerPrefs.
/// </summary>
public sealed class BeachValidationStorageScope : IDisposable
{
    private sealed class Memory : IBeachStorage
    {
        public readonly Dictionary<string, string> data = new Dictionary<string, string>();

        public bool TryRead(string key, out string value)
        {
            data.TryGetValue(key, out value);
            return true;
        }

        public bool TryWrite(string key, string value)
        {
            data[key] = value;
            return true;
        }
    }

    private static readonly FieldInfo Wallet = typeof(BeachProgressStore).GetField("repository", BindingFlags.Static | BindingFlags.NonPublic);
    private static readonly FieldInfo Profile = typeof(BeachProfileStore).GetField("repository", BindingFlags.Static | BindingFlags.NonPublic);
    private static readonly FieldInfo TestWeapon = typeof(BeachRuntimeCapabilities).GetField("<TestWeapon>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
    private readonly object previousWallet;
    private readonly object previousProfile;
    private readonly IBeachStorage previousStorage;
    private readonly int previousWeapon;

    public BeachValidationStorageScope()
    {
        if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Validation requires Edit Mode.");
        }

        previousWallet = Wallet.GetValue(null);
        previousProfile = Profile.GetValue(null);
        previousStorage = BeachPlatformStorage.EditorValidationStorage;
        previousWeapon = BeachRuntimeCapabilities.TestWeapon;
        TestWeapon.SetValue(null, -1);
        var memory = new Memory();
        foreach (string key in new[] {
            BeachSaveRepository.Key,
            BeachSaveRepository.BackupKey,
            BeachProfileRepository.Key,
            BeachProfileRepository.BackupKey
        })
        {
            if (PlayerPrefs.HasKey(key))
            {
                memory.data[key] = PlayerPrefs.GetString(key);
            }
        }

        BeachPlatformStorage.EditorValidationStorage = memory;
        var wallet = new BeachSaveRepository(memory);
        wallet.Load(null);
        Wallet.SetValue(null, wallet);
        var profile = new BeachProfileRepository(memory);
        profile.Load();
        Profile.SetValue(null, profile);
    }

    public void Dispose()
    {
        BeachPlatformStorage.EditorValidationStorage = previousStorage;
        Wallet.SetValue(null, previousWallet);
        Profile.SetValue(null, previousProfile);
        TestWeapon.SetValue(null, previousWeapon);
    }

    public static string Run(Func<string> validation)
    {
        using (new BeachValidationStorageScope())
        {
            return validation();
        }
    }
}
