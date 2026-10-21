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

/// <summary>
/// Checks actual bound ability UI in the existing disposable controller fixture, without Play Mode or player-save writes.
/// </summary>
public static class BeachAbilityUIValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    private const string Output = "Docs/Testing/AbilityEnergyUI-20261009/";

    public static string Check(BeachRunUI view, BeachAdventure adventure, string outputDirectory = null)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        string output = outputDirectory ?? Output;
        Directory.CreateDirectory(output);
        int checks = 0;
        int labels = 0;
        Action<bool, string> check = (ok, message) =>
        {
            if (!ok) throw new InvalidOperationException(message);
            checks++;
        };
        var panel = view.transform.Find("SafeArea/GameplayHUD/AbilityEnergy");
        var hud = panel.GetComponent<BeachAbilityHUD>();
        var fields = new SerializedObject(adventure);
        var dash = (Button)fields.FindProperty("dashButton").objectReferenceValue;
        var skill = (Button)fields.FindProperty("novaButton").objectReferenceValue;
        var dashFill = panel.Find("DashEnergy/Track/Fill").GetComponent<Image>();
        var skillFill = panel.Find("SkillEnergy/Track/Fill").GetComponent<Image>();
        var dashRefill = panel.Find("DashEnergy/Refill").GetComponent<Button>();
        var skillRefill = panel.Find("SkillEnergy/Refill").GetComponent<Button>();
        var ammoRefill = panel.parent.Find("RefillAmmo").GetComponent<Button>();
        var original = typeof(BeachAdventure).GetField("ability", Hidden).GetValue(adventure);
        var title = typeof(BeachAdventure).GetField("novaTitle", Hidden).GetValue(adventure);
        var sprites = new HashSet<Sprite>();
        var canvas = view.GetComponent<Canvas>();
        var oldMode = canvas.renderMode;
        var oldCamera = canvas.worldCamera;
        float oldDistance = canvas.planeDistance;
        var camera = new GameObject("Ability UI preview camera").AddComponent<Camera>();
        var events = new GameObject("Ability UI preview events").AddComponent<EventSystem>();
        var safe = (RectTransform)view.transform.Find("SafeArea");
        var min = safe.anchorMin;
        var max = safe.anchorMax;
        var previous = RenderTexture.active;
        RenderTexture target = null;
        try
        {
            check(dashFill.type == Image.Type.Filled && skillFill.type == Image.Type.Filled, "Both pools use horizontal image progress");
            for (int i = 0; i < 9; i++)
            {
                check(
                    hud.Icon((BeachCharacterSkill)i) != null && sprites.Add(hud.Icon((BeachCharacterSkill)i)),
                    "Every skill has its own sprite " + i
                );
            }

            camera.transform.position = new Vector3(0, 10000, -10);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.12f, 0.17f);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            string[] characters = { "casual", "pirate", "baka", "mike", "mona", "ryan", "stylized", "tactical", "polyart" };
            foreach (var size in new[] {
                new Vector2Int(960, 540),
                new Vector2Int(1600, 900),
                new Vector2Int(2400, 1080),
                new Vector2Int(1440, 1080)
            })
            {
                camera.targetTexture = null;
                if (target != null)
                {
                    target.Release();
                    UnityEngine.Object.DestroyImmediate(target);
                }

                target = new RenderTexture(size.x, size.y, 24);
                camera.targetTexture = target;
                camera.aspect = size.x / (float)size.y;
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                typeof(CanvasScaler).GetMethod("Handle", Hidden).Invoke(view.GetComponent<CanvasScaler>(), null);
                Canvas.ForceUpdateCanvases();
                safe.anchorMin = new Vector2(24f / size.x, 12f / size.y);
                safe.anchorMax = new Vector2(1 - 36f / size.x, 1);
                safe.offsetMin = safe.offsetMax = Vector2.zero;
                foreach (string id in characters)
                {
                    var definition = BeachCharacterAbilities.Get(id);
                    typeof(BeachAdventure).GetField("ability", Hidden).SetValue(adventure, definition);
                    typeof(BeachAdventure).GetField("novaTitle", Hidden).SetValue(adventure, definition.Title);
                    hud.Bind(adventure, dash, skill);
                    adventure.Energy.Restore(60, 35, false, false);
                    Refresh(view, adventure);
                    view.UpdateAmmoRefill(false);
                    check(
                        skill.transform.Find("ActionIcon").GetComponent<Image>().sprite == hud.Icon(definition.Skill),
                        "Selected skill button binds correct icon " + id
                    );
                    check(
                        !sprites.Contains(dash.transform.Find("ActionIcon").GetComponent<Image>().sprite),
                        "Dash icon differs from all skills " + id
                    );
                    check(
                        Mathf.Abs(dashFill.fillAmount - 0.6f) < 0.001f && Mathf.Abs(skillFill.fillAmount - 0.35f) < 0.001f && !dashRefill.gameObject.activeSelf && !skillRefill.gameObject.activeSelf,
                        "Independent bars show remaining energy " + id
                    );
                    check(
                        dashFill.rectTransform.rect.height > 0f && skillFill.rectTransform.rect.height > 0f,
                        "Compact energy fills retain positive height " + size
                    );
                    check(
                        panel.GetComponentsInChildren<TextMeshProUGUI>(false).Length == 4 && !panel.GetComponentsInChildren<TextMeshProUGUI>(false).Any(label => label.text.Contains("/100")),
                        "Compact cards show names and remaining uses without energy numbers " + id
                    );
                    check(
                        !dash.GetComponentInChildren<TextMeshProUGUI>().text.Contains("次") && !skill.GetComponentInChildren<TextMeshProUGUI>().text.Contains("次"),
                        "Ability buttons retain names or cooldowns without use counts " + id
                    );
                    check(
                        panel.Find("DashEnergy/RemainingUses").GetComponent<TextMeshProUGUI>().text == "5/5次" && panel.Find("SkillEnergy/RemainingUses").GetComponent<TextMeshProUGUI>().text == "3/3次",
                        "Lower-left panel exposes remaining chapter uses " + id
                    );
                    Inspect(view, size, id, ref labels);
                    if (id == "casual" && (size.x == 960 || size.x == 1600))
                    {
                        Capture(target, camera, "Bars-" + size.x + ".png", output);
                    }

                    if (size.x == 1600)
                    {
                        Capture(target, camera, "Skill-" + definition.Skill + ".png", output);
                    }

                    adventure.Energy.Restore(0, definition.Cost - 1, false, false);
                    Refresh(view, adventure);
                    view.UpdateAmmoRefill(true);
                    check(
                        dashRefill.gameObject.activeSelf && skillRefill.gameObject.activeSelf && !dashFill.transform.parent.gameObject.activeSelf && !skillFill.transform.parent.gameObject.activeSelf,
                        "Exhausted or unusable remainder switches both rows " + id
                    );
                    check(
                        dashRefill.interactable == adventure.CanRefillEnergy(true) && skillRefill.interactable == adventure.CanRefillEnergy(false),
                        "Reward buttons respect actual ad availability " + id
                    );
                    Inspect(view, size, id + " refill", ref labels);
                    camera.Render();
                    var dashBounds = Bounds((RectTransform)dash.transform, camera);
                    var skillBounds = Bounds((RectTransform)skill.transform, camera);
                    check(!dashBounds.Overlaps(skillBounds), "Larger ability buttons remain separate " + size);
                    foreach (string action in new[] { "Fire", "Aim", "Jump", "Crouch", "Reload" })
                    {
                        var other = Bounds((RectTransform)view.transform.Find("SafeArea/GameplayHUD/" + action), camera);
                        check(!dashBounds.Overlaps(other) && !skillBounds.Overlaps(other), "Larger abilities avoid " + action + " " + size);
                    }

                    foreach (var button in new[] { dashRefill, skillRefill, ammoRefill })
                    {
                        var point = RectTransformUtility.WorldToScreenPoint(camera, button.transform.position);
                        var hits = new List<RaycastResult>();
                        view.GetComponent<GraphicRaycaster>().Raycast(new PointerEventData(events) { position = point }, hits);
                        check(
                            hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == button,
                            "Energy refill wins over joystick/look touch " + id + " " + size + " " + button.transform.parent.name + " hits=" + string.Join(",", hits.ConvertAll(h => h.gameObject.name))
                        );
                    }

                    var energyBounds = Bounds((RectTransform)panel, camera);
                    var water = Bounds((RectTransform)view.transform.Find("SafeArea/GameplayHUD/WaterRecoveryIcon"), camera);
                    var stick = Bounds((RectTransform)view.transform.Find("SafeArea/GameplayHUD/MoveArea/JoystickBase"), camera);
                    var safeBounds = Bounds(safe, camera);
                    check(
                        !energyBounds.Overlaps(water) && !energyBounds.Overlaps(stick) && energyBounds.xMin >= safeBounds.xMin && energyBounds.xMax <= safeBounds.xMax,
                        "Energy rows fit safe area without joystick or water overlap " + size + " energy=" + energyBounds + " stick=" + stick + " water=" + water + " safe=" + safeBounds
                    );
                    check(
                        dashRefill.transform.position.x < skillRefill.transform.position.x && skillRefill.transform.position.x < ammoRefill.transform.position.x && Mathf.Abs(dashRefill.transform.position.y - ammoRefill.transform.position.y) < 0.01f,
                        "Three refill buttons share one bottom-left row"
                    );
                    var quick = new[] {
                        Bounds((RectTransform)dashRefill.transform, camera),
                        Bounds((RectTransform)skillRefill.transform, camera),
                        Bounds((RectTransform)ammoRefill.transform, camera)
                    };
                    for (int i = 0; i < quick.Length; i++)
                    {
                        check(
                            !quick[i].Overlaps(stick) && !quick[i].Overlaps(water) && quick[i].xMin >= safeBounds.xMin && quick[i].yMin >= safeBounds.yMin,
                            "Quick action clears joystick, water icon and safe edges " + size + " slot " + i
                        );
                        check(
                            Mathf.Abs(quick[i].height - quick[0].height) < 0.1f && Mathf.Abs(quick[i].width - quick[0].width) < 0.1f,
                            "Quick action card sizes match " + size + " slot " + i + " reference=" + quick[0] + " actual=" + quick[i]
                        );
                        if (i > 0)
                        {
                            check(!quick[i].Overlaps(quick[i - 1]), "Quick action cards do not overlap " + size + " slot " + i);
                        }

                        var card = i == 2 ? (RectTransform)ammoRefill.transform : (RectTransform)(i == 0 ? dashRefill : skillRefill).transform.parent;
                        foreach (var text in card.GetComponentsInChildren<TextMeshProUGUI>(false))
                        {
                            text.ForceMeshUpdate();
                            foreach (var character in text.textInfo.characterInfo.Take(text.textInfo.characterCount).Where(c => c.isVisible))
                            {
                                var low = card.InverseTransformPoint(text.transform.TransformPoint(character.bottomLeft));
                                var high = card.InverseTransformPoint(text.transform.TransformPoint(character.topRight));
                                check(
                                    low.x >= card.rect.xMin + 2f && high.x <= card.rect.xMax - 2f && low.y >= card.rect.yMin + 2f && high.y <= card.rect.yMax - 2f,
                                    "Quick action glyph stays inside card " + size + " " + text.text + " glyph=" + character.character
                                );
                            }
                        }
                    }

                    if (id == "casual" && (size.x == 960 || size.x == 2400))
                    {
                        Capture(target, camera, "Refill-" + size.x + ".png", output);
                    }
                }
            }

            adventure.Energy.Restore(0, 0, true, true);
            Refresh(view, adventure);
            check(
                dashRefill.interactable == adventure.CanRefillEnergy(true) && skillRefill.interactable == adventure.CanRefillEnergy(false) && dashRefill.GetComponentInChildren<TextMeshProUGUI>().text.Contains("海晶"),
                "Paid refill remains available after previous ads"
            );
            Inspect(view, new Vector2Int(1440, 1080), "used quota", ref labels);
            adventure.Energy.Restore(0, 70, false, false);
            Refresh(view, adventure);
            check(
                dashRefill.gameObject.activeSelf && !skillRefill.gameObject.activeSelf && skillFill.transform.parent.gameObject.activeSelf,
                "Only depleted pool offers refill"
            );
            foreach (var size in new[] {
                new Vector2Int(960, 540),
                new Vector2Int(1600, 900),
                new Vector2Int(2400, 1080),
                new Vector2Int(1440, 1080)
            })
            {
                camera.targetTexture = null;
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
                target = new RenderTexture(size.x, size.y, 24);
                camera.targetTexture = target;
                camera.aspect = size.x / (float)size.y;
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                typeof(CanvasScaler).GetMethod("Handle", Hidden).Invoke(view.GetComponent<CanvasScaler>(), null);
                Canvas.ForceUpdateCanvases();
                safe.anchorMin = new Vector2(24f / size.x, 12f / size.y);
                safe.anchorMax = new Vector2(1 - 36f / size.x, 1);
                safe.offsetMin = safe.offsetMax = Vector2.zero;
                adventure.Energy.Restore(100, 100, false, false, 5, 3);
                Refresh(view, adventure);
                check(
                    !dash.interactable && !skill.interactable && dashRefill.interactable == adventure.CanRefillEnergy(true) && skillRefill.interactable == adventure.CanRefillEnergy(false),
                    "Exhausted chapter quota disables actions and offers crystal refill " + size
                );
                check(
                    dashRefill.gameObject.activeSelf && skillRefill.gameObject.activeSelf && !dash.GetComponentInChildren<TextMeshProUGUI>().text.Contains("次") && !skill.GetComponentInChildren<TextMeshProUGUI>().text.Contains("次"),
                    "Exhausted action buttons stay disabled without numeric labels " + size
                );
                check(
                    panel.Find("DashEnergy/RemainingUses").GetComponent<TextMeshProUGUI>().text == "0/5次" && panel.Find("SkillEnergy/RemainingUses").GetComponent<TextMeshProUGUI>().text == "0/3次",
                    "Lower-left panel displays exhausted chapter counts " + size
                );
                check(
                    dashRefill.GetComponentInChildren<TextMeshProUGUI>().text.Contains("恢复50%") && skillRefill.GetComponentInChildren<TextMeshProUGUI>().text.Contains("恢复50%"),
                    "Energy rows show the paid half refill " + size
                );
                Inspect(view, size, "chapter uses exhausted", ref labels);
                view.UpdateAmmoRefill(true);
                Capture(target, camera, "UsesExhausted-" + size.x + ".png", output);
                adventure.Energy.Restore(80, 70, false, false, 4, 2);
                Refresh(view, adventure);
                check(
                    panel.Find("DashEnergy/RemainingUses").GetComponent<TextMeshProUGUI>().text == "1/5次" && panel.Find("SkillEnergy/RemainingUses").GetComponent<TextMeshProUGUI>().text == "1/3次",
                    "Last remaining shared chapter uses are readable in the panel " + size
                );
                Inspect(view, size, "one chapter use left", ref labels);
            }

            string result = checks + " ability icon, energy state, safe-area and touch checks; " + labels + " text bounds checked; no Play Mode.";
            File.WriteAllText(output + "Validation.txt", result);
            return result;
        }
        finally
        {
            typeof(BeachAdventure).GetField("ability", Hidden).SetValue(adventure, original);
            typeof(BeachAdventure).GetField("novaTitle", Hidden).SetValue(adventure, title);
            adventure.Energy.Reset();
            hud.Bind(adventure, dash, skill);
            Refresh(view, adventure);
            view.UpdateAmmoRefill(false);
            safe.anchorMin = min;
            safe.anchorMax = max;
            canvas.renderMode = oldMode;
            canvas.worldCamera = oldCamera;
            canvas.planeDistance = oldDistance;
            camera.targetTexture = null;
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
            UnityEngine.Object.DestroyImmediate(events.gameObject);
            if (target != null)
            {
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
            }
        }
    }

    private static void Refresh(BeachRunUI view, BeachAdventure adventure)
    {
        typeof(BeachAdventure).GetMethod("Refresh", Hidden).Invoke(adventure, null);
        Canvas.ForceUpdateCanvases();
        typeof(BeachHUDLayout).GetMethod("LateUpdate", Hidden).Invoke(view.GetComponent<BeachHUDLayout>(), null);
        Canvas.ForceUpdateCanvases();
        view.transform.Find("SafeArea/GameplayHUD").GetComponent<BeachControlLayout>().Apply();
        Canvas.ForceUpdateCanvases();
    }

    private static void Inspect(BeachRunUI view, Vector2Int size, string state, ref int count)
    {
        foreach (var text in view.GetComponentsInChildren<TextMeshProUGUI>(false))
        {
            text.ForceMeshUpdate();
        }

        var errors = new List<string>();
        BeachPhoneUIValidation.InspectTypography(view.transform, size + " " + state, ref count, errors);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
    }

    private static Rect Bounds(RectTransform item, Camera camera)
    {
        var corners = new Vector3[4];
        item.GetWorldCorners(corners);
        var min = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
        var max = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private static void Capture(RenderTexture target, Camera camera, string file, string output)
    {
        var old = RenderTexture.active;
        Texture2D image = null;
        try
        {
            camera.Render();
            RenderTexture.active = target;
            image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(output + file, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = old;
            if (image != null)
            {
                UnityEngine.Object.DestroyImmediate(image);
            }
        }
    }
}
