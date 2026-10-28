using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Settings reuse the coastal shop palette without changing their saved values.
/// </summary>
[DisallowMultipleComponent]
public sealed class BeachSettingsPresentation : MonoBehaviour
{
    private Transform pane;
    private Sprite surface;
    private bool styled;

    public void Apply(bool android)
    {
        pane = transform.Find("Sensitivity");
        if (pane == null) return;
        surface = Resources.Load<Sprite>("BeachCoastalKit/Surface");
        SetVisible("mouseSlider", !android);
        SetVisible("mouseSliderTitle", !android);
        SetVisible("InvertY", false);
        Place("touchSliderTitle", 0.05f, android ? 0.69f : 0.57f, 0.25f, android ? 0.82f : 0.70f);
        Place("touchSlider", 0.27f, android ? 0.69f : 0.57f, 0.47f, android ? 0.82f : 0.70f);
        Place("aimSliderTitle", 0.05f, android ? 0.47f : 0.39f, 0.25f, android ? 0.60f : 0.52f);
        Place("aimSlider", 0.27f, android ? 0.47f : 0.39f, 0.47f, android ? 0.60f : 0.52f);
        Place("DualFire", 0.54f, 0.39f, 0.95f, 0.53f);
        if (styled) return;
        styled = true;
        Paint(pane, BeachShopPresentation.Paper);
        var toolbar = transform.Find("Toolbar");
        Paint(toolbar, BeachShopPresentation.Stock);
        if (toolbar != null)
        {
            foreach (var text in toolbar.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.color = BeachBreezeSkin.Ink;
            }
        }
        foreach (string name in new[] { "LayoutTab", "PreferencesTab", "CloseSettings", "Toolbar/Reset", "Toolbar/Save", "Toolbar/Cancel" })
        {
            var target = transform.Find(name);
            if (target == null) continue;
            Paint(target, name.EndsWith("Save") ? new Color32(214, 181, 124, 255) : BeachShopPresentation.Sea);
            foreach (var text in target.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.color = name.EndsWith("Save") ? BeachBreezeSkin.Ink : BeachShopPresentation.Paper;
            }
        }
        foreach (var text in pane.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            text.color = BeachBreezeSkin.Ink;
            text.raycastTarget = false;
            text.fontSizeMin = Mathf.Max(text.fontSizeMin, 23f);
        }
        foreach (var depth in pane.GetComponentsInChildren<BeachPanelDepth>(true))
        {
            depth.enabled = false;
        }
        foreach (var shadow in pane.GetComponentsInChildren<Shadow>(true))
        {
            shadow.enabled = false;
        }
        foreach (var slider in GetComponentsInChildren<Slider>(true))
        {
            StyleSlider(slider);
        }
        foreach (var button in pane.GetComponentsInChildren<Button>(true))
        {
            Paint(button.transform, BeachShopPresentation.Sea);
            foreach (var text in button.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.color = BeachShopPresentation.Paper;
            }
        }
        var toggle = pane.Find("DualFire");
        Paint(toggle, BeachShopPresentation.Stock);
        if (toggle != null)
        {
            foreach (var text in toggle.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                text.color = BeachBreezeSkin.Ink;
            }
        }
        RefreshValues();
    }

    public void RefreshValues()
    {
        if (pane == null) return;
        Value("mouseSlider", "鼠标转向");
        Value("touchSlider", "屏幕滑动");
        Value("aimSlider", "瞄准倍率");
    }

    private void Value(string name, string caption)
    {
        var target = pane.Find(name);
        var title = pane.Find(name + "Title");
        if (target == null || title == null) return;
        title.GetComponent<TextMeshProUGUI>().text = caption + " " + Mathf.RoundToInt(target.GetComponent<Slider>().value * 100f) + "%";
    }

    private void StyleSlider(Slider slider)
    {
        var track = slider.transform.Find("Track") as RectTransform;
        if (track == null || slider.handleRect == null) return;
        BeachUILayout.Region(track, new Vector2(0f, 0.40f), new Vector2(1f, 0.60f));
        Paint(track, new Color32(188, 200, 186, 255));
        if (slider.fillRect == null)
        {
            var area = new GameObject("FillArea", typeof(RectTransform));
            area.transform.SetParent(slider.transform, false);
            BeachUILayout.Region((RectTransform)area.transform, new Vector2(0f, 0.40f), new Vector2(1f, 0.60f));
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(area.transform, false);
            BeachUILayout.Region((RectTransform)fill.transform, Vector2.zero, Vector2.one);
            slider.fillRect = (RectTransform)fill.transform;
        }
        Paint(slider.fillRect, BeachShopPresentation.Sea);
        slider.fillRect.GetComponent<Image>().raycastTarget = false;
        var handle = slider.handleRect;
        var handleArea = handle.parent as RectTransform;
        if (handleArea != null)
        {
            handleArea.anchorMin = new Vector2(0f, 0.5f);
            handleArea.anchorMax = new Vector2(1f, 0.5f);
            handleArea.sizeDelta = new Vector2(-32f, 40f);
            handleArea.anchoredPosition = Vector2.zero;
        }
        handle.sizeDelta = new Vector2(32f, 0f);
        Paint(handle, new Color32(214, 181, 124, 255));
        var grip = new GameObject("Grip", typeof(RectTransform), typeof(Image));
        grip.transform.SetParent(handle, false);
        var rect = (RectTransform)grip.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(3f, 18f);
        grip.GetComponent<Image>().color = BeachShopPresentation.Sea;
        grip.GetComponent<Image>().raycastTarget = false;
        slider.transition = Selectable.Transition.ColorTint;
        var colors = slider.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.96f, 0.85f);
        colors.pressedColor = new Color(0.82f, 0.88f, 0.82f);
        slider.colors = colors;
        // A transparent full-height target keeps the thin track easy to touch.
        var hit = slider.GetComponent<Image>();
        if (hit == null) hit = slider.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        hit.raycastTarget = true;
        handle.SetAsLastSibling();
    }

    private void Paint(Transform target, Color color)
    {
        if (target == null) return;
        var image = target.GetComponent<Image>();
        if (image == null) return;
        image.sprite = surface;
        image.type = Image.Type.Sliced;
        image.color = color;
    }

    private void SetVisible(string name, bool value)
    {
        var target = pane.Find(name);
        if (target != null) target.gameObject.SetActive(value);
    }

    private void Place(string name, float x0, float y0, float x1, float y1)
    {
        var target = pane.Find(name) as RectTransform;
        if (target != null) BeachUILayout.Region(target, new Vector2(x0, y0), new Vector2(x1, y1));
    }
}
