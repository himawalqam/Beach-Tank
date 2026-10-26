using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class WarmProfileValidation
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Folder = "Docs/Testing/CharacterProfile-20261026";

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        var fixtureType = typeof(BeachPhoneUIValidation).GetNestedType("Fixture", BindingFlags.NonPublic);
        var log = new List<string>();
        int failures = 0;
        Action<bool, string> check = (ok, message) =>
        {
            log.Add((ok ? "PASS " : "FAIL ") + message);
            if (!ok) failures++;
        };

        BeachValidationStorageScope.Run(() =>
        {
            var fixture = Activator.CreateInstance(fixtureType, new object[] { true });
            try
            {
                var root = (GameObject)fixtureType.GetField("Root", Fields).GetValue(fixture);
                var profile = root.GetComponent<BeachCharacterProfileUI>();
                typeof(BeachCharacterProfileUI).GetMethod("Start", Fields).Invoke(profile, null);
                var data = new SerializedObject(profile);
                var title = (TextMeshProUGUI)data.FindProperty("title").objectReferenceValue;
                var body = (RectTransform)title.transform.parent;
                var close = (Button)data.FindProperty("close").objectReferenceValue;
                var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
                foreach (var size in new[] { new Vector2Int(1600, 900), new Vector2Int(1440, 1080), new Vector2Int(2400, 1080), new Vector2Int(960, 640) })
                {
                    fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24) });
                    foreach (var entry in catalog.characters.Where(e => !e.Retired))
                    {
                        profile.Open(entry);
                        fixtureType.GetMethod("Layout").Invoke(fixture, null);
                        check(profile.IsOpen && title.text == entry.title, size + " opens " + entry.title);
                        check(body.Find("DossierHeading") != null && body.Find("PortraitStage") != null, "Warm dossier structure for " + entry.id);
                        check(body.Find("SkillDetails") != null && body.Find("SkillMetrics") != null && body.Find("StoryHeading") != null, "Separate effects, costs and story for " + entry.id);
                        var backdrop = body.Find("PortraitStage")?.GetComponent<Graphic>();
                        check(backdrop != null && backdrop.canvasRenderer != null && !backdrop.raycastTarget, "Portrait backdrop renders without intercepting touch " + entry.id);
                        var labels = body.GetComponentsInChildren<TextMeshProUGUI>(false);
                        foreach (var label in labels)
                        {
                            label.ForceMeshUpdate();
                            check(!label.isTextOverflowing, size + " readable " + entry.id + "/" + label.name);
                            Rect rect = label.rectTransform.rect;
                            Bounds ink = label.textBounds;
                            check(ink.min.x >= rect.xMin - 1f && ink.max.x <= rect.xMax + 1f && ink.min.y >= rect.yMin - 1f && ink.max.y <= rect.yMax + 1f,
                                size + " glyph bounds " + entry.id + "/" + label.name);
                        }

                        int nodes = body.GetComponentsInChildren<Transform>(true).Length;
                        profile.Close();
                        profile.Open(entry);
                        check(nodes == body.GetComponentsInChildren<Transform>(true).Length, "Repeated open reuses nodes " + entry.id);
                        var previewCamera = (Camera)fixtureType.GetField("Camera", Fields).GetValue(fixture);
                        previewCamera.Render();
                        var closeRect = (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { close.transform });
                        var hit = (GameObject)fixtureType.GetMethod("Raycast").Invoke(fixture, new object[] { closeRect.center });
                        check(hit != null && hit.GetComponentInParent<Button>() == close, size + " return button receives touch");
                        if (entry.id == "mona")
                        {
                            var camera = (Camera)fixtureType.GetField("Camera", Fields).GetValue(fixture);
                            var texture = (RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture);
                            camera.Render();
                            var previous = RenderTexture.active;
                            var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                            try
                            {
                                RenderTexture.active = texture;
                                image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                                image.Apply();
                                Directory.CreateDirectory(Folder);
                                File.WriteAllBytes(Folder + "/Profile-" + size.x + "x" + size.y + ".png", image.EncodeToPNG());
                            }
                            finally
                            {
                                RenderTexture.active = previous;
                                UnityEngine.Object.DestroyImmediate(image);
                            }
                        }

                        var pointer = (PointerEventData)fixtureType.GetMethod("Pointer").Invoke(fixture, new object[] { 90, closeRect.center });
                        ExecuteEvents.Execute(close.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                        check(!profile.IsOpen, "Return button closes dossier " + entry.id);
                    }
                }
            }
            finally
            {
                ((IDisposable)fixture).Dispose();
            }

            return "validation complete";
        });
        Directory.CreateDirectory(Folder);
        File.WriteAllLines(Folder + "/profile-validation.txt", log);
        return "SUMMARY checks=" + log.Count + " failures=" + failures;
    }

    public static string Surfaces()
    {
        return BeachValidationStorageScope.Run(() =>
        {
            var fixtureType = typeof(BeachPhoneUIValidation).GetNestedType("Fixture", BindingFlags.NonPublic);
            var fixture = Activator.CreateInstance(fixtureType, new object[] { true });
            var log = new List<string>();
            try
            {
                fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { 1600, 900, new Rect(24, 12, 1552, 876) });
                var root = (GameObject)fixtureType.GetField("Root", Fields).GetValue(fixture);
                var menu = root.GetComponent<BeachMainMenu>();
                typeof(BeachMainMenu).GetMethod("Start", Fields).Invoke(menu, null);
                typeof(BeachShopUI).GetMethod("Start", Fields).Invoke(root.GetComponent<BeachShopUI>(), null);
                typeof(BeachMainMenu).GetField("progress", Fields).SetValue(menu, new BeachProgress(coins: 5000, crystals: 20, characters: -1));
                typeof(BeachMainMenu).GetField("profile", Fields).SetValue(menu, new BeachProfile { selectedCharacter = "mona", tutorialCompleted = true, campaignIntroSeen = true });
                typeof(BeachMainMenu).GetMethod("Render", Fields).Invoke(menu, null);
                var fields = new SerializedObject(menu);
                var hero = (Image)fields.FindProperty("heroPortrait").objectReferenceValue;
                if (hero.sprite != menu.Characters.Find("mona").portrait) throw new InvalidOperationException("Lobby portrait mismatch.");
                var weapon = root.GetComponentsInChildren<RawImage>(true).Single(i => i.name == "WeaponArtwork");
                if (weapon.texture == null) throw new InvalidOperationException("Independent lobby weapon artwork missing.");
                log.Add("PASS lobby uses the unarmed portrait and retains independent weapon artwork.");
                SaveFixture(fixtureType, fixture, "Lobby-1600x900.png");
                ((Button)fields.FindProperty("charactersButton").objectReferenceValue).onClick.Invoke();
                var buttons = fields.FindProperty("characterButtons");
                for (int i = 0; i < menu.Characters.characters.Length; i++)
                {
                    var entry = menu.Characters.characters[i];
                    if (entry.Retired) continue;
                    var button = (Button)buttons.GetArrayElementAtIndex(i).objectReferenceValue;
                    var image = button.transform.Find("Portrait").GetComponent<Image>();
                    if (image.sprite != entry.portrait) throw new InvalidOperationException("Collection portrait mismatch: " + entry.id);
                    log.Add("PASS collection binding " + entry.id + "=" + AssetDatabase.GetAssetPath(image.sprite));
                }

                SaveFixture(fixtureType, fixture, "Collection-1600x900.png");
            }
            finally
            {
                ((IDisposable)fixture).Dispose();
            }

            File.WriteAllLines(Folder + "/surface-validation.txt", log);
            return "SUMMARY surface checks=" + log.Count + " failures=0";
        });
    }

    private static void SaveFixture(Type fixtureType, object fixture, string name)
    {
        fixtureType.GetMethod("Layout").Invoke(fixture, null);
        var camera = (Camera)fixtureType.GetField("Camera", Fields).GetValue(fixture);
        var target = (RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture);
        camera.Render();
        var previous = RenderTexture.active;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(Folder + "/" + name, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
