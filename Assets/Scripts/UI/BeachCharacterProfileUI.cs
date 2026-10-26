using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The approved Figma dossier, using its measured layouts and original artwork.
/// </summary>
[DefaultExecutionOrder(200)]
public sealed class BeachCharacterProfileUI : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private Image portrait;
    [SerializeField] private TextMeshProUGUI title;
    [SerializeField] private TextMeshProUGUI identity;
    [SerializeField] private TextMeshProUGUI story;
    [SerializeField] private TextMeshProUGUI skill;
    [SerializeField] private TextMeshProUGUI advice;
    [SerializeField] private TextMeshProUGUI common;
    [SerializeField] private Button close;

    [Serializable]
    private sealed class Catalog
    {
        public Design[] layouts;
    }

    [Serializable]
    private sealed class Design
    {
        public Node[] nodes;
    }

    [Serializable]
    private sealed class Node
    {
        public string id;
        public float x;
        public float y;
        public float width;
        public float height;
        public string text;
        public float size;
        public Face font;
        public float[] render;
    }

    [Serializable]
    private sealed class Face
    {
        public string family;
        public string style;
    }

    private sealed class Binding
    {
        public RectTransform rect;
        public int node;
        public int parent;
        public TextMeshProUGUI text;
    }

    private static readonly Color Ink = new Color32(35, 75, 80, 255);
    private static readonly Color Muted = new Color32(90, 106, 97, 255);
    private static readonly Color Gold = new Color32(137, 97, 44, 255);
    private static readonly Color Paper = new Color32(250, 244, 227, 255);
    private static readonly Color Line = new Color32(214, 197, 161, 255);
    private readonly Dictionary<int, Node> wide = new Dictionary<int, Node>();
    private readonly Dictionary<int, Node> narrow = new Dictionary<int, Node>();
    private readonly List<Binding> bindings = new List<Binding>();
    private RectTransform body;
    private RectTransform safe;
    private Image shadow;
    private Image waves;
    private GameObject medicBadge;
    private GameObject skillIcon;
    private TextMeshProUGUI skillDetails;
    private TextMeshProUGUI energy;
    private TextMeshProUGUI cooldown;
    private TMP_FontAsset regularFont;
    private TMP_FontAsset boldFont;
    private TMP_FontAsset nameFont;
    private Vector2 lastView;
    private Vector2 lastSafe;
    private float blend;

    public bool IsOpen => panel != null && panel.activeSelf;

    private void Start()
    {
        close.onClick.AddListener(Close);
        BeachUITransition.Set(panel, false, true);
    }

    private void OnDestroy()
    {
        if (close != null) close.onClick.RemoveListener(Close);
    }

    private void LateUpdate()
    {
        if (!IsOpen || body == null) return;
        if (((RectTransform)panel.transform).rect.size != lastView || safe.rect.size != lastSafe) Layout();
        FollowShadow();
    }

    public void Open(BeachCharacterCatalog.Entry entry)
    {
        if (entry == null || entry.Retired) return;
        PrepareVisuals();
        var ability = BeachCharacterAbilities.Get(entry.id);
        var biography = BeachCharacterAbilities.Biography(entry.id);
        portrait.sprite = entry.portrait;
        title.text = entry.title;
        identity.text = biography[0].Replace(" · ", "  ·  ");
        story.text = biography[1];
        advice.text = biography[2];
        skill.text = ability.Title;
        skillDetails.text = SkillDescription(ability.Detail);
        energy.text = "技能能量 " + ability.Cost;
        cooldown.text = "冷却 " + ability.Cooldown.ToString("0") + " 秒";
        bool medical = ability.Skill == BeachCharacterSkill.Medic;
        medicBadge.SetActive(medical);
        skillIcon.SetActive(medical);
        panel.transform.SetAsLastSibling();
        BeachUITransition.Set(panel, true);
        Layout();
    }

    public void Close() => BeachUITransition.Set(panel, false);

    private void PrepareVisuals()
    {
        if (body != null) return;
        body = (RectTransform)title.transform.parent;
        safe = (RectTransform)panel.transform.parent;
        var data = JsonUtility.FromJson<Catalog>(Resources.Load<TextAsset>("BeachDossier/layout").text);
        foreach (var node in data.layouts[0].nodes)
        {
            wide[int.Parse(node.id.Substring(2))] = node;
        }

        foreach (var node in data.layouts[1].nodes)
        {
            narrow[int.Parse(node.id.Substring(2)) - 60] = node;
        }

        regularFont = Resources.Load<TMP_FontAsset>("BeachDossier/NotoSansSC-Regular SDF");
        boldFont = Resources.Load<TMP_FontAsset>("BeachDossier/NotoSansSC-Bold SDF");
        nameFont = Resources.Load<TMP_FontAsset>("BeachDossier/Nunito-ExtraBold SDF");
        if (regularFont == null || boldFont == null || nameFont == null)
        {
            throw new InvalidOperationException("The Figma dossier font assets have not been imported.");
        }

        foreach (string name in new[] { "MobileHeader", "Subtitle", "Eyebrow", "Rule", "DossierHeaderRule", "DossierAdviceRule" })
        {
            var old = body.Find(name);
            if (old != null) old.gameObject.SetActive(false);
        }

        var shade = panel.GetComponent<Image>();
        shade.sprite = null;
        shade.color = new Color32(30, 66, 74, 255);
        body.GetComponent<Image>().enabled = false;
        shadow = Picture("FigmaShadow", "soft-shadow", panel.transform);
        shadow.transform.SetSiblingIndex(body.GetSiblingIndex());
        var paper = Surface("FigmaPaper", body, Paper, 20f, 2f);
        paper.transform.SetAsFirstSibling();
        var stage = Surface("PortraitStage", body, new Color32(233, 223, 198, 255), 14f);
        Bind(stage.rectTransform, 23);
        stage.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        waves = Picture("FigmaCoastalLines", "waves-wide", stage.transform);
        portrait.transform.SetParent(stage.transform, false);
        portrait.color = Color.white;
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;
        Bind(portrait.rectTransform, 29, 23);
        var badge = Surface("MedicBadge", stage.transform, Paper, 24f);
        Bind(badge.rectTransform, 30, 23);
        medicBadge = badge.gameObject;
        Icon("FigmaMedicBadge", "medic-badge", badge.transform, 31, 30, new Vector2(20.55f, 20.55f));

        Register(title, 36);
        Register(identity, 37, Muted);
        Register(story, 69, Muted);
        Register(skill, 43);
        Register(common, 64);
        Register(advice, 72);
        Label("DossierHeading", 16);
        Label("SkillType", 44, Muted);
        skillDetails = Label("SkillDetails", 45);
        energy = Label("SkillMetrics", 51, Gold);
        cooldown = Label("CooldownValue", 57, Muted);
        Label("CommonMetrics", 65, Muted);
        Label("CommonDetails", 66, Muted);
        Label("StoryHeading", 68);
        var footer = Surface("AdviceBackground", body, new Color32(241, 234, 214, 255), 10f);
        Bind(footer.rectTransform, 70);
        footer.transform.SetSiblingIndex(2);
        Label("AdviceHeading", 71, Gold);
        var rule = new GameObject("DossierSkillRule", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        rule.transform.SetParent(body, false);
        rule.color = Line;
        rule.raycastTarget = false;
        Bind(rule.rectTransform, 58);
        skillIcon = Icon("FigmaMedicSkill", "medic-title", body, 40, 14, new Vector2(23.55f, 23.55f)).gameObject;
        Icon("FigmaEnergy", "energy", body, 48, 14, new Vector2(16.4667f, 20.1335f));
        Icon("FigmaCooldown", "clock", body, 53, 14, new Vector2(18.3f, 18.3f));
        Icon("FigmaDash", "dash", body, 61, 14, new Vector2(22.6333f, 18.4667f), -1.0417f);
        StyleClose();
    }

    private void StyleClose()
    {
        // Keep the authored root graphic available to BeachTouchHitArea's enlarged touch bounds.
        var hitGraphic = close.GetComponent<Image>();
        hitGraphic.sprite = null;
        hitGraphic.color = Color.clear;
        hitGraphic.enabled = true;
        hitGraphic.raycastTarget = true;
        var oldArrow = close.transform.Find("BackArrow");
        if (oldArrow != null) oldArrow.gameObject.SetActive(false);
        var background = Surface("FigmaReturnPaper", close.transform, new Color32(241, 234, 214, 255), 9f, 1f);
        background.transform.SetAsFirstSibling();
        background.raycastTarget = true;
        BeachUILayout.Region(background.rectTransform, Vector2.zero, Vector2.one);
        close.targetGraphic = background;
        Bind((RectTransform)close.transform, 17);
        var label = close.GetComponentInChildren<TextMeshProUGUI>(true);
        Register(label, 21, Ink, 17);
        var arrow = Picture("FigmaBackArrow", "back", close.transform);
        Bind(arrow.rectTransform, 18, 17);
        var colors = close.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color32(242, 248, 243, 255);
        colors.pressedColor = new Color32(220, 232, 222, 255);
        colors.selectedColor = Color.white;
        close.colors = colors;
    }

    private void Layout()
    {
        var modal = panel.GetComponent<BeachFullScreenModal>();
        if (modal != null) modal.Refresh();
        lastView = ((RectTransform)panel.transform).rect.size;
        lastSafe = safe.rect.size;
        float designWidth = Mathf.Clamp(lastView.x * 900f / Mathf.Max(1f, lastView.y), 1200f, 1600f);
        blend = (designWidth - 1200f) / 400f;
        float scale = Mathf.Min(lastView.x / designWidth, lastView.y / 900f);
        scale = Mathf.Min(scale, lastSafe.x / (designWidth - 112f), lastSafe.y / 812f);
        body.anchorMin = body.anchorMax = new Vector2(0.5f, 0.5f);
        body.pivot = new Vector2(0.5f, 0.5f);
        body.sizeDelta = new Vector2(designWidth - 112f, 812f);
        body.localScale = Vector3.one * scale;
        var background = (RectTransform)body.Find("FigmaPaper");
        BeachUILayout.Region(background, Vector2.zero, Vector2.one);
        TopLeft(shadow.rectTransform, new Rect(0f, 0f, body.sizeDelta.x + 80f, 892f));
        shadow.transform.localScale = Vector3.one * scale;
        foreach (var binding in bindings)
        {
            var rect = Geometry(binding.node);
            var parent = Geometry(binding.parent);
            TopLeft(binding.rect, new Rect(rect.x - parent.x, rect.y - parent.y, rect.width, rect.height));
            if (binding.rect == portrait.rectTransform)
            {
                // Unity's aspect preservation follows the pivot; Figma object-fit centers the artwork.
                binding.rect.pivot = new Vector2(0.5f, 0.5f);
                binding.rect.anchoredPosition += new Vector2(rect.width * 0.5f, -rect.height * 0.5f);
            }

            if (binding.text != null) StyleText(binding);
        }

        var wave = Geometry(24);
        var stage = Geometry(23);
        float width = Mathf.Lerp(593.621f, 802.361f, blend);
        float height = Mathf.Lerp(97.7465f, 131.727f, blend);
        waves.sprite = Resources.Load<Sprite>(blend < 0.5f ? "BeachDossier/waves-compact" : "BeachDossier/waves-wide");
        float top = wave.y - stage.y + wave.height * 0.4198f - 0.6f;
        TopLeft(waves.rectTransform, new Rect(wave.x - stage.x - wave.width * 0.1f, top, width, height));
        FollowShadow();
        Canvas.ForceUpdateCanvases();
    }

    private void FollowShadow()
    {
        var panelRect = (RectTransform)panel.transform;
        Vector2 origin = panelRect.InverseTransformPoint(body.TransformPoint(new Vector3(body.rect.xMin, body.rect.yMax)));
        origin = new Vector2(origin.x - panelRect.rect.xMin, panelRect.rect.yMax - origin.y);
        float scale = body.localScale.x;
        Vector2 position = new Vector2(origin.x - 40f * scale, -origin.y + 26f * scale);
        if (shadow.rectTransform.anchoredPosition != position) shadow.rectTransform.anchoredPosition = position;
    }

    private void StyleText(Binding binding)
    {
        var a = narrow[binding.node];
        var b = wide[binding.node];
        var label = binding.text;
        label.font = b.font.family == "Nunito" ? nameFont : b.font.style == "Bold" ? boldFont : regularFont;
        label.fontSize = Mathf.Lerp(a.size, b.size, blend);
        label.fontStyle = FontStyles.Normal;
        label.enableAutoSizing = false;
        label.enableWordWrapping = binding.node == 45 || binding.node == 69 || binding.node == 72;
        label.overflowMode = TextOverflowModes.Overflow;
        label.alignment = TextAlignmentOptions.TopLeft;
        label.characterSpacing = 0f;
        label.wordSpacing = 0f;
        label.margin = Vector4.zero;
        float fontScale = label.fontSize / label.font.faceInfo.pointSize * label.font.faceInfo.scale;
        label.lineSpacing = label.fontSize * 1.45f / fontScale - label.font.faceInfo.lineHeight;
        string value = label.text;
        label.text = b.text;
        label.ForceMeshUpdate(true);
        Rect ink = InkBounds(label);
        float expectedX = Mathf.Lerp(a.render[0] - a.x, b.render[0] - b.x, blend);
        float expectedY = Mathf.Lerp(a.render[1] - a.y, b.render[1] - b.y, blend);
        label.margin = new Vector4(expectedX - (ink.xMin - label.rectTransform.rect.xMin),
            expectedY - (label.rectTransform.rect.yMax - ink.yMax), 0f, 0f);
        label.text = value;
    }

    private static Rect InkBounds(TextMeshProUGUI label)
    {
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < label.textInfo.characterCount; i++)
        {
            var character = label.textInfo.characterInfo[i];
            if (!character.isVisible || character.textElement == null || character.textElement.glyph == null) continue;
            var metrics = character.textElement.glyph.metrics;
            float x = character.origin + metrics.horizontalBearingX * character.scale;
            float y = character.baseLine + metrics.horizontalBearingY * character.scale;
            min = Vector2.Min(min, new Vector2(x, y - metrics.height * character.scale));
            max = Vector2.Max(max, new Vector2(x + metrics.width * character.scale, y));
        }

        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private Rect Geometry(int id)
    {
        var a = narrow[id];
        var b = wide[id];
        return new Rect(Mathf.Lerp(a.x, b.x, blend), Mathf.Lerp(a.y, b.y, blend),
            Mathf.Lerp(a.width, b.width, blend), Mathf.Lerp(a.height, b.height, blend));
    }

    private void Bind(RectTransform rect, int node, int parent = 14)
    {
        bindings.Add(new Binding { rect = rect, node = node, parent = parent });
    }

    private void Register(TextMeshProUGUI label, int node, Color? color = null, int parent = 14)
    {
        label.color = color ?? Ink;
        label.raycastTarget = false;
        var face = wide[node].font;
        label.font = face.family == "Nunito" ? nameFont : face.style == "Bold" ? boldFont : regularFont;
        label.text = wide[node].text;
        bindings.Add(new Binding { rect = label.rectTransform, node = node, parent = parent, text = label });
    }

    private TextMeshProUGUI Label(string name, int node, Color? color = null)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(body, false);
        Register(label, node, color);
        return label;
    }

    private static BeachDossierDecoration Surface(string name, Transform parent, Color color, float radius, float border = 0f)
    {
        var graphic = new GameObject(name, typeof(RectTransform), typeof(BeachDossierDecoration)).GetComponent<BeachDossierDecoration>();
        graphic.transform.SetParent(parent, false);
        graphic.Configure(color, radius, border, Line);
        graphic.raycastTarget = false;
        return graphic;
    }

    private static Image Picture(string name, string asset, Transform parent)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = Resources.Load<Sprite>("BeachDossier/" + asset);
        image.type = asset == "soft-shadow" ? Image.Type.Sliced : Image.Type.Simple;
        image.raycastTarget = false;
        return image;
    }

    private Image Icon(string name, string asset, Transform parent, int node, int parentNode, Vector2 intrinsic, float shift = 0f)
    {
        var image = Picture(name, asset, parent);
        var wrapper = new GameObject(name + "Slot", typeof(RectTransform)).GetComponent<RectTransform>();
        wrapper.SetParent(parent, false);
        image.transform.SetParent(wrapper, false);
        Bind(wrapper, node, parentNode);
        image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        image.rectTransform.anchoredPosition = new Vector2(shift, 0f);
        image.rectTransform.sizeDelta = intrinsic;
        return image;
    }

    private static void TopLeft(RectTransform rect, Rect value)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(value.x, -value.y);
        rect.sizeDelta = value.size;
    }

    private static string SkillDescription(string detail)
    {
        if (detail.Contains("修复附近友方设施")) return detail.Replace(" · 修复附近友方设施", "\n修复附近的友方设施");
        string[] parts = detail.Split(new[] { " · " }, StringSplitOptions.None);
        if (parts.Length < 3) return detail;
        return string.Join(" · ", parts, 0, 2) + "\n" + string.Join(" · ", parts, 2, parts.Length - 2);
    }
}
