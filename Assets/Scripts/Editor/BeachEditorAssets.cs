using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Shared asset locations and source metadata, independent of retired asset generators.
/// </summary>
public static class BeachEditorAssets
{
    public const string HubScene = "Assets/Scenes/BeachMainMenu.unity";
    public const string BattleScene = "Assets/Scenes/SampleScene.unity";
    public const string KingdomScene = "Assets/Scenes/KingdomBattle.unity";
    public const string CharactersPath = "Assets/Gameplay/BeachCharacters.asset";
    public const string DefaultsPath = "Assets/UI/Beach/ControlDefaults.asset";
    public const string CharacterFolder = "Assets/Gameplay/UserCharacters/";
    private const string WeaponFolder = "Assets/Gameplay/Weapons/CoastalDemo/";
    private static readonly string[] WeaponNames = { "CoastalRifle", "SurfSMG", "CoralShotgun", "CoastalPrecision", "TidalElectric" };

    [Serializable]
    public sealed class Binding
    {
        public string material;
        public string texture;
    }

    [Serializable]
    public sealed class CharacterSource
    {
        public string slug;
        public string id;
        public string title;
        public string path;
        public string textures;
        public Binding[] bindings;
    }

    [Serializable]
    private sealed class Manifest
    {
        public CharacterSource[] sources;
    }

    public static CharacterSource[] CharacterSources => JsonUtility.FromJson<Manifest>(File.ReadAllText("Assets/ThirdParty/UserCharacters/manifest.json")).sources;

    public static string WeaponModelPath(int index)
    {
        if (index == BeachWeaponCatalog.IronGuard) return WeaponFolder + "IronGuard.prefab";
        if (index == 1) return "Assets/Gameplay/Weapons/Styloo/mac10.prefab";
        if (index == 2) return "Assets/Gameplay/Weapons/Styloo/shotgun.prefab";
        if (index == 3) return "Assets/Gameplay/Weapons/Styloo/awp.prefab";
        return WeaponFolder + WeaponNames[index] + ".prefab";
    }
}
