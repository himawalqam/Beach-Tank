using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class VerifyFigmaDossier
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Folder = "Docs/Testing/FigmaProfile-20261026/";

    [Serializable]
    private sealed class Reference
    {
        public ReferenceFrame[] layouts = Array.Empty<ReferenceFrame>();
    }

    [Serializable]
    private sealed class ReferenceFrame
    {
        public ReferenceNode[] nodes = Array.Empty<ReferenceNode>();
    }

    [Serializable]
    private sealed class ReferenceNode
    {
        public string id = string.Empty;
        public float x = 0f;
        public float y = 0f;
        public float width = 0f;
        public float height = 0f;
    }

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required.");
        return BeachValidationStorageScope.Run(() =>
        {
            var fixtureType = typeof(BeachPhoneUIValidation).GetNestedType("Fixture", BindingFlags.NonPublic);
            var fixture = Activator.CreateInstance(fixtureType, new object[] { true });
            var lines = new List<string>();
            int checks = 0;
            int failures = 0;
            Action<bool, string> check = (ok, message) =>
            {
                checks++;
                if (!ok) failures++;
                lines.Add((ok ? "PASS " : "FAIL ") + message);
            };
            var reference = JsonConvert.DeserializeObject<Reference>("{\"layouts\":" + File.ReadAllText(Folder + "figma-geometry.json") + "}");
            try
            {
                var root = (GameObject)fixtureType.GetField("Root", Hidden).GetValue(fixture);
                var profile = root.GetComponent<BeachCharacterProfileUI>();
                typeof(BeachCharacterProfileUI).GetMethod("Start", Hidden).Invoke(profile, null);
                var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
                foreach (var size in new[] { new Vector2Int(1600, 900), new Vector2Int(1200, 900) })
                {
                    fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(0, 0, size.x, size.y) });
                    profile.Open(catalog.Find("mona"));
                    fixtureType.GetMethod("Layout").Invoke(fixture, null);
                    var camera = (Camera)fixtureType.GetField("Camera", Hidden).GetValue(fixture);
                    camera.Render();
                    var target = (RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture);
                    var previous = RenderTexture.active;
                    var image = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                    try
                    {
                        RenderTexture.active = target;
                        image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                        image.Apply();
                        File.WriteAllBytes(Folder + "Unity-" + size.x + "x" + size.y + ".png", image.EncodeToPNG());
                    }
                    finally
                    {
                        RenderTexture.active = previous;
                        UnityEngine.Object.DestroyImmediate(image);
                    }

                    var bindings = (IEnumerable)typeof(BeachCharacterProfileUI).GetField("bindings", Hidden).GetValue(profile);
                    foreach (var binding in bindings)
                    {
                        var type = binding.GetType();
                        var rect = (RectTransform)type.GetField("rect").GetValue(binding);
                        int node = (int)type.GetField("node").GetValue(binding);
                        var pixels = (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { rect });
                        var label = rect.GetComponent<TextMeshProUGUI>();
                        int frame = size.x == 1600 ? 0 : 1;
                        string id = "5:" + (node + (frame == 0 ? 0 : 60));
                        var expected = reference.layouts[frame].nodes.Single(n => n.id == id);
                        float error = Mathf.Max(Mathf.Abs(pixels.xMin - expected.x), Mathf.Abs(size.y - pixels.yMax - expected.y), Mathf.Abs(pixels.width - expected.width), Mathf.Abs(pixels.height - expected.height));
                        check(error < 0.02f, size.x + " Figma bounds " + rect.name + " maxError=" + error.ToString("F4"));
                        lines.Add(size.x + " node=" + node + " " + rect.name + " x=" + pixels.xMin.ToString("F3") + " y=" + (size.y - pixels.yMax).ToString("F3") + " w=" + pixels.width.ToString("F3") + " h=" + pixels.height.ToString("F3") + (label != null ? " font=" + label.font.name + " size=" + label.fontSize + " overflow=" + label.isTextOverflowing : ""));
                    }

                    profile.Close();
                }

                var fields = new SerializedObject(profile);
                var close = (Button)fields.FindProperty("close").objectReferenceValue;
                var title = (TextMeshProUGUI)fields.FindProperty("title").objectReferenceValue;
                var body = (RectTransform)title.transform.parent;
                var portrait = (Image)fields.FindProperty("portrait").objectReferenceValue;
                foreach (var size in new[] { new Vector2Int(1600, 900), new Vector2Int(1200, 900), new Vector2Int(2400, 1080), new Vector2Int(960, 640) })
                {
                    fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24) });
                    foreach (var entry in catalog.characters.Where(e => !e.Retired))
                    {
                        profile.Open(entry);
                        fixtureType.GetMethod("Layout").Invoke(fixture, null);
                        var camera = (Camera)fixtureType.GetField("Camera", Hidden).GetValue(fixture);
                        camera.Render();
                        check(profile.IsOpen && title.text == entry.title && portrait.sprite == entry.portrait, size + " correct character " + entry.id);
                        int nodes = profile.GetComponentsInChildren<Transform>(true).Length;
                        profile.Close();
                        profile.Open(entry);
                        check(nodes == profile.GetComponentsInChildren<Transform>(true).Length, "Repeated open reuses Figma nodes " + entry.id);
                        fixtureType.GetMethod("Layout").Invoke(fixture, null);
                        camera.Render();
                        var bounds = (Rect)fixtureType.GetMethod("Pixels").Invoke(fixture, new object[] { close.transform });
                        var hit = (GameObject)fixtureType.GetMethod("Raycast").Invoke(fixture, new object[] { bounds.center });
                        check(hit != null && hit.GetComponentInParent<Button>() == close, "Return center hit " + size + " " + entry.id);
                        var edge = new Vector2(bounds.center.x, bounds.yMax + 4f * root.GetComponent<Canvas>().scaleFactor);
                        var edgeHit = (GameObject)fixtureType.GetMethod("Raycast").Invoke(fixture, new object[] { edge });
                        check(edgeHit != null && edgeHit.GetComponentInParent<Button>() == close, "Expanded return edge hit " + size + " " + entry.id);
                        bool contained = true;
                        foreach (var text in body.GetComponentsInChildren<TextMeshProUGUI>(false))
                        {
                            text.ForceMeshUpdate();
                            foreach (var character in text.textInfo.characterInfo.Take(text.textInfo.characterCount).Where(c => c.isVisible))
                            {
                                Vector2 low = body.InverseTransformPoint(text.transform.TransformPoint(character.bottomLeft));
                                Vector2 high = body.InverseTransformPoint(text.transform.TransformPoint(character.topRight));
                                if (!body.rect.Contains(low) || !body.rect.Contains(high)) contained = false;
                            }
                        }

                        check(contained, "Visible glyphs remain inside dossier " + size + " " + entry.id);
                        var shadow = profile.transform.Find("SafeArea/CharacterProfilePanel/FigmaShadow") as RectTransform;
                        Vector2 position = shadow.anchoredPosition;
                        Vector2 delta = new Vector2(23f, -9f);
                        body.anchoredPosition += delta;
                        typeof(BeachCharacterProfileUI).GetMethod("LateUpdate", Hidden).Invoke(profile, null);
                        check((shadow.anchoredPosition - position - delta).sqrMagnitude < 0.01f, "Shadow follows recenter/transition " + entry.id);
                        body.anchoredPosition -= delta;
                        typeof(BeachCharacterProfileUI).GetMethod("LateUpdate", Hidden).Invoke(profile, null);
                        var pointer = (PointerEventData)fixtureType.GetMethod("Pointer").Invoke(fixture, new object[] { 90, bounds.center });
                        ExecuteEvents.Execute(close.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                        check(!profile.IsOpen, "Return pointer event closes dossier " + entry.id);
                    }
                }
            }
            finally
            {
                ((IDisposable)fixture).Dispose();
            }

            File.WriteAllLines(Folder + "unity-geometry.txt", lines);
            return "SUMMARY checks=" + checks + " failures=" + failures + "; exact Figma geometry, nine characters, pointer edges and shadow tracking.";
        });
    }
}
