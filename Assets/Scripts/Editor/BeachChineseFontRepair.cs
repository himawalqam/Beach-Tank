using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Repairs the existing font GUID/material without changing any Canvas or scene.
/// </summary>
public static class BeachChineseFontRepair
{
    public const string MainPath = "Assets/UI/Beach/BeachSans.asset";
    public const string RoundSource = "Assets/UI/Beach/Fonts/ChillRoundF-v3.ttf";
    public const string FallbackSource = "Assets/UI/Beach/Fonts/NotoSansCJKsc-Regular.otf";
    public const string FallbackPath = "Assets/UI/Beach/Fonts/BeachChineseFallback.asset";
    public const string CorpusPath = "Assets/UI/Beach/BeachFontCharacters.txt";

    public static string[] CurrentTexts()
    {
        var texts = new List<string>();
        // Includes generated HUD/objective messages, weapon/character names and settings strings.
        foreach (string path in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories).Where(p => !p.Replace('\\', '/').Contains("/Editor/")))
        {
            string source = File.ReadAllText(path);
            foreach (Match match in Regex.Matches(source, "@?\"(?:\\\\.|[^\"\\\\])*\""))
            {
                texts.Add(match.Value);
            }
        }

        foreach (string path in Directory.GetFiles("Assets/Gameplay", "*.asset", SearchOption.AllDirectories))
        {
            // Serialized strings may contain YAML Unicode escapes.
            string content = Regex.Replace(
                File.ReadAllText(path),
                @"\\u([0-9a-fA-F]{4})",
                m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString()
            );
            if (content.StartsWith("%YAML"))
            {
                texts.Add(content);
            }
        }

        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs", "Assets/Resources", "Assets/Gameplay" }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab != null)
            {
                texts.AddRange(prefab.GetComponentsInChildren<TMP_Text>(true).Select(t => t.text));
            }
        }

        foreach (string path in new[] { "Assets/Scenes/BeachMainMenu.unity", "Assets/Scenes/SampleScene.unity" })
        {
            bool suspended = BeachTouchHitArea.SuspendEditorRefresh;
            BeachTouchHitArea.SuspendEditorRefresh = true;
            var open = typeof(EditorSceneManager).GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).Single(m => m.Name == "OpenPreviewScene" && m.GetParameters().Length == 1);
            var scene = (UnityEngine.SceneManagement.Scene)open.Invoke(null, new object[] { Path.GetFullPath(path) });
            try
            {
                texts.AddRange(scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<TMP_Text>(true)).Select(t => t.text));
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                BeachTouchHitArea.SuspendEditorRefresh = suspended;
            }
        }

        return texts.ToArray();
    }

    public static string Characters(IEnumerable<string> texts)
    {
        // ASCII + all non-ASCII visible BMP characters currently used by first-party content.
        return new string(texts.SelectMany(t => t).Concat(Enumerable.Range(32, 95).Select(i => (char)i)).Where(c => !char.IsControl(c) && !char.IsSurrogate(c)).Distinct().OrderBy(c => c).ToArray());
    }

    private static void SetSource(TMP_FontAsset asset, Font source)
    {
        var so = new SerializedObject(asset);
        so.FindProperty("m_SourceFontFile_EditorRef").objectReferenceValue = source;
        so.FindProperty("m_SourceFontFile").objectReferenceValue = source;
        so.FindProperty("m_SourceFontFileGUID").stringValue = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(source));
        so.FindProperty("m_ClearDynamicDataOnBuild").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();
        asset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
        asset.isMultiAtlasTexturesEnabled = true;
    }

    public static string Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var main = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MainPath);
        var round = AssetDatabase.LoadAssetAtPath<Font>(RoundSource);
        var noto = AssetDatabase.LoadAssetAtPath<Font>(FallbackSource);
        if (main == null || round == null || noto == null)
        {
            throw new InvalidOperationException("Import complete font sources before repair");
        }

        string corpus = Characters(CurrentTexts());
        FontEngine.UnloadAllFontFaces();
        SetSource(main, round);
        if (FontEngine.LoadFontFace(round, 40) != FontEngineError.Success)
        {
            throw new InvalidOperationException("Cannot load complete round face");
        }
        // Retain existing line metrics, material style, padding and atlas size: same typeface, complete source.
        main.ClearFontAssetData();
        var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackPath);
        if (fallback == null)
        {
            fallback = TMP_FontAsset.CreateFontAsset(noto, 40, 4, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fallback.name = "Beach Chinese Fallback";
            AssetDatabase.CreateAsset(fallback, FallbackPath);
            fallback.material.name = "Beach Chinese Fallback Material";
            AssetDatabase.AddObjectToAsset(fallback.material, fallback);
            foreach (var atlas in fallback.atlasTextures)
            {
                atlas.name = "Beach Chinese Fallback Atlas";
                AssetDatabase.AddObjectToAsset(atlas, fallback);
            }
        }

        SetSource(fallback, noto);
        main.fallbackFontAssetTable = new List<TMP_FontAsset> {
            fallback
        };
        string missing;
        main.TryAddCharacters(corpus, out missing);
        if (!string.IsNullOrEmpty(missing))
        {
            string unsupported;
            if (!fallback.TryAddCharacters(missing, out unsupported))
            {
                throw new InvalidOperationException("Unsupported current text: " + unsupported);
            }
        }

        uint[] unresolved;
        if (!main.HasCharacters(corpus, out unresolved, true, true))
        {
            throw new InvalidOperationException("Font chain still has missing characters");
        }
        // Fonts used by legacy labels also reach the same main + fallback chain; no label reassignment.
        var settings = new SerializedObject(TMP_Settings.instance);
        var global = settings.FindProperty("m_fallbackFontAssets");
        var existing = TMP_Settings.fallbackFontAssets.Where(f => f != null && f != main).ToList();
        existing.Insert(0, main);
        global.arraySize = existing.Count;
        for (int i = 0; i < existing.Count; i++)
        {
            global.GetArrayElementAtIndex(i).objectReferenceValue = existing[i];
        }

        settings.ApplyModifiedPropertiesWithoutUndo();
        File.WriteAllText(CorpusPath, corpus, new UTF8Encoding(false));
        foreach (var asset in new[] { main, fallback })
        {
            EditorUtility.SetDirty(asset);
            EditorUtility.SetDirty(asset.material);
            foreach (var atlas in asset.atlasTextures)
            {
                EditorUtility.SetDirty(atlas);
            }
        }

        AssetDatabase.SaveAssets();
        TMPro.TMPro_EventManager.ON_FONT_PROPERTY_CHANGED(true, main);
        return "Current corpus " + corpus.Length + " characters; complete round Dynamic main + Noto Dynamic fallback; existing GUID/material/layout preserved";
    }

    public static string Validate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var main = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MainPath);
        var fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackPath);
        string corpus = Characters(CurrentTexts());
        uint[] missing;
        if (!main.HasCharacters(corpus, out missing, true, true))
        {
            throw new InvalidOperationException("Corpus missing " + string.Join(",", missing));
        }

        if (main.atlasPopulationMode != AtlasPopulationMode.Dynamic || fallback.atlasPopulationMode != AtlasPopulationMode.Dynamic || !main.fallbackFontAssetTable.Contains(fallback) || !TMP_Settings.fallbackFontAssets.Contains(main))
        {
            throw new InvalidOperationException("Dynamic/fallback configuration invalid");
        }

        foreach (var font in new[] { main, fallback })
        {
            var importer = (TrueTypeFontImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(font.sourceFontFile));
            if (!importer.includeFontData || !new SerializedObject(font).FindProperty("m_ClearDynamicDataOnBuild").boolValue)
            {
                throw new InvalidOperationException("Dynamic build source/data configuration invalid");
            }
        }

        var scene = EditorSceneManager.NewPreviewScene();
        int checkedCharacters = 0;
        try
        {
            var canvasObject = new GameObject("Glyph fixture Canvas", typeof(Canvas));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObject, scene);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var labelObject = new GameObject("Chinese glyph validation", typeof(RectTransform), typeof(TextMeshProUGUI));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(labelObject, scene);
            labelObject.transform.SetParent(canvasObject.transform, false);
            var label = labelObject.GetComponent<TextMeshProUGUI>();
            label.font = main;
            label.fontSize = 32;
            label.richText = false;
            label.rectTransform.sizeDelta = new Vector2(1200, 1200);
            // A new common-character sample AND a rare character absent from the round source exercise growth/fallback.
            string probe = "海滩清理 樱花庭院 护送补给 神社防守 击败区域首领 当前目标 下一关 设置 技能 武器 人物 解锁 暂停 跳跃 换弹 丂";
            foreach (string text in new[] { corpus, probe })
            {
                label.text = text;
                label.ForceMeshUpdate(true, true);
                if (label.textInfo.characterCount != text.Length)
                {
                    throw new InvalidOperationException("TMP character count " + label.textInfo.characterCount + " != " + text.Length);
                }

                for (int i = 0; i < label.textInfo.characterCount; i++)
                {
                    var c = label.textInfo.characterInfo[i];
                    if (c.textElement == null || c.textElement.unicode != (uint)text[i])
                    {
                        throw new InvalidOperationException("TMP replaced glyph U+" + ((uint)text[i]).ToString("X4"));
                    }

                    checkedCharacters++;
                }
            }

            if (!label.textInfo.characterInfo.Any(c => c.character == '丂' && c.fontAsset == fallback))
            {
                throw new InvalidOperationException("Fallback probe did not use Noto");
            }
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }

        return checkedCharacters + " actual TMP mesh characters correct; corpus=" + corpus.Length + "; no replacement glyph; Dynamic source embedded and build clearing enabled; no Play Mode";
    }
}
