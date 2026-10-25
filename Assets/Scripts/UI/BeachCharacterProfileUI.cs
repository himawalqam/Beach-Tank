using TMPro;
using UnityEngine;

/// <summary>
/// A shared dossier shows the selected operator without changing ownership or equipment.
/// </summary>
public sealed class BeachCharacterProfileUI : MonoBehaviour
{
    [SerializeField]
    private GameObject panel;
    [SerializeField]
    private UnityEngine.UI.Image portrait;
    [SerializeField]
    private TextMeshProUGUI title;
    [SerializeField]
    private TextMeshProUGUI identity;
    [SerializeField]
    private TextMeshProUGUI story;
    [SerializeField]
    private TextMeshProUGUI skill;
    [SerializeField]
    private TextMeshProUGUI advice;
    [SerializeField]
    private TextMeshProUGUI common;
    [SerializeField]
    private UnityEngine.UI.Button close;
    private static readonly Color Ink = new Color32(24, 65, 79, 255);
    private static readonly Color Muted = new Color32(73, 104, 111, 255);

    public bool IsOpen => panel != null && panel.activeSelf;

    private void Start()
    {
        if (close != null) close.onClick.AddListener(Close);
        BeachUITransition.Set(panel, false, true);
    }

    public void Open(BeachCharacterCatalog.Entry entry)
    {
        if (entry == null || entry.Retired) return;
        var ability = BeachCharacterAbilities.Get(entry.id);
        var bio = BeachCharacterAbilities.Biography(entry.id);
        portrait.sprite = entry.portrait;
        title.text = entry.title;
        identity.text = bio[0];
        story.text = bio[1];
        advice.text = "行动建议\n" + bio[2];
        skill.text = ability.Title + "\n<size=85%>" + ability.Detail + "\n消耗 " + ability.Cost + " 技能能量 · 冷却 " + ability.Cooldown.ToString("0") + " 秒</size>";
        common.text = "基础冲刺\n<size=85%>短距离快速位移 · 消耗 5 疾潮能量\n冷却 3.5 秒 · 两种能量整章共用</size>";
        Layout();
        panel.transform.SetAsLastSibling();
        BeachUITransition.Set(panel, true);
    }

    public void Close() => BeachUITransition.Set(panel, false);

    private void Layout()
    {
        var body = title.transform.parent;
        var oldHeader = body.Find("MobileHeader");
        if (oldHeader != null) oldHeader.gameObject.SetActive(false);
        var subtitle = body.Find("Subtitle");
        if (subtitle != null) subtitle.gameObject.SetActive(false);
        var eyebrow = body.Find("Eyebrow");
        if (eyebrow != null) eyebrow.gameObject.SetActive(false);
        var oldRule = body.Find("Rule");
        if (oldRule != null) oldRule.gameObject.SetActive(false);
        Region(title.transform, 0.045f, 0.84f, 0.77f, 0.955f);
        Type(title, 50, 38);
        title.margin = new Vector4(4f, 2f, 4f, 2f);
        title.fontStyle = FontStyles.Bold;
        Region(identity.transform, 0.048f, 0.765f, 0.77f, 0.84f);
        Type(identity, 27, 23);
        identity.color = Muted;
        Region(close.transform, 0.815f, 0.875f, 0.965f, 0.955f);
        var closeLabel = close.GetComponentInChildren<TextMeshProUGUI>();
        if (closeLabel != null) Type(closeLabel, 26, 21, TextAlignmentOptions.Center);
        Region(portrait.transform, 0.045f, 0.175f, 0.375f, 0.735f);
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;
        Region(story.transform, 0.415f, 0.58f, 0.95f, 0.735f);
        Type(story, 26, 22);
        Region(skill.transform, 0.415f, 0.35f, 0.95f, 0.565f);
        Type(skill, 31, 25);
        Region(common.transform, 0.415f, 0.175f, 0.95f, 0.325f);
        Type(common, 26, 22);
        common.color = Muted;
        Region(advice.transform, 0.048f, 0.025f, 0.95f, 0.14f);
        Type(advice, 24, 21);
        advice.color = Muted;
        Rule(body, "DossierHeaderRule", 0.048f, 0.751f, 0.95f, 0.7523f);
        Rule(body, "DossierAdviceRule", 0.048f, 0.154f, 0.95f, 0.1553f);
    }

    private static void Rule(Transform parent, string name, float x, float y, float right, float top)
    {
        var line = parent.Find(name)?.GetComponent<UnityEngine.UI.Image>();
        if (line == null)
        {
            line = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
            line.transform.SetParent(parent, false);
        }

        line.color = new Color32(170, 185, 165, 255);
        line.raycastTarget = false;
        Region(line.transform, x, y, right, top);
    }

    private static void Type(TextMeshProUGUI label, float size, float minimum, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
    {
        label.color = Ink;
        label.fontSize = label.fontSizeMax = size;
        label.fontSizeMin = minimum;
        label.enableAutoSizing = true;
        label.enableWordWrapping = true;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.alignment = alignment;
        label.margin = Vector4.zero;
        label.raycastTarget = false;
    }

    private static void Region(Transform target, float x, float y, float right, float top)
    {
        if (target != null) BeachUILayout.Region((RectTransform)target, new Vector2(x, y), new Vector2(right, top));
    }
}
