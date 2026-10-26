using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

public static class FigmaDossierAssets
{
    private const string Root = "Assets/Resources/BeachDossier/";

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach (string file in Directory.GetFiles(Root, "*.png").Concat(new[] { "Assets/UI/Beach/Portraits/monaIdle.png" }))
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(file);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.spriteBorder = file.EndsWith("soft-shadow.png") ? new Vector4(96f, 96f, 96f, 96f) : Vector4.zero;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);
            var platform = importer.GetDefaultPlatformTextureSettings();
            platform.maxTextureSize = 2048;
            platform.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(platform);
            importer.SaveAndReimport();
        }

        string source = File.ReadAllText("Assets/Scripts/Gameplay/BeachCharacterAbilities.cs") + File.ReadAllText(Root + "layout.json");
        string characters = new string(source.Where(c => !char.IsControl(c)).Distinct().ToArray());
        var regular = Font("NotoSansSC-Regular", characters);
        var bold = Font("NotoSansSC-Bold", characters);
        var name = Font("Nunito-ExtraBold", "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .-·");
        var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Beach/Fonts/BeachChineseFallback.asset");
        regular.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { fallback };
        bold.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { fallback };
        name.fallbackFontAssetTable = new System.Collections.Generic.List<TMP_FontAsset> { bold };
        foreach (var font in new[] { regular, bold, name })
        {
            EditorUtility.SetDirty(font);
            AssetDatabase.SaveAssetIfDirty(font);
        }

        return "Imported original Figma icons/artwork and exact Noto Sans SC 400/700 + Nunito 800 fonts; " + characters.Length + " source characters.";
    }

    private static TMP_FontAsset Font(string name, string characters)
    {
        string path = Root + name + " SDF.asset";
        var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (asset != null) return asset;
        var source = AssetDatabase.LoadAssetAtPath<Font>(Root + name + ".ttf");
        if (source == null) throw new InvalidOperationException("Font source missing: " + name);
        asset = TMP_FontAsset.CreateFontAsset(source, 64, 6, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
        asset.name = name + " SDF";
        asset.TryAddCharacters(characters, out string missing);
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.AddObjectToAsset(asset.material, asset);
        foreach (var texture in asset.atlasTextures)
        {
            if (texture != null && !AssetDatabase.Contains(texture)) AssetDatabase.AddObjectToAsset(texture, asset);
        }

        AssetDatabase.SaveAssetIfDirty(asset);
        return asset;
    }
}
