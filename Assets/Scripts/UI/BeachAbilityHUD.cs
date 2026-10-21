using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Compact chapter-energy cards and refill controls below the joystick.
/// </summary>
public sealed class BeachAbilityHUD : MonoBehaviour
{
    public const string DashEnergyName = "疾潮能量";
    public const string SkillEnergyName = "技能能量";
    [SerializeField]
    private Image dashFill;
    [SerializeField]
    private Image skillFill;
    [SerializeField]
    private Image dashEmblem;
    [SerializeField]
    private Image skillEmblem;
    [SerializeField]
    private Button dashRefill;
    [SerializeField]
    private Button skillRefill;
    [SerializeField]
    private TextMeshProUGUI dashRefillLabel;
    [SerializeField]
    private TextMeshProUGUI skillRefillLabel;
    [SerializeField]
    private Sprite[] icons;
    private BeachAdventure adventure;
    private TextMeshProUGUI dashUsesLabel;
    private TextMeshProUGUI skillUsesLabel;
    private TextMeshProUGUI dashTitle;
    private TextMeshProUGUI skillTitle;

    public Sprite Icon(BeachCharacterSkill skill) => icons != null && (int)skill < icons.Length ? icons[(int)skill] : null;

    public void Bind(BeachAdventure source, Button dash, Button skill)
    {
        adventure = source;
        dashRefill.onClick.RemoveListener(RefillDash);
        dashRefill.onClick.AddListener(RefillDash);
        skillRefill.onClick.RemoveListener(RefillSkill);
        skillRefill.onClick.AddListener(RefillSkill);
        dashEmblem.sprite = icons[9];
        skillEmblem.sprite = Icon(source.Skill);
        SetIcon(dash, dashEmblem.sprite);
        SetIcon(skill, skillEmblem.sprite);
        Layout();
    }

    public void Layout()
    {
        dashUsesLabel = PrepareCard(dashFill, dashEmblem, dashRefill, dashRefillLabel, "冲刺", 0, out dashTitle);
        skillUsesLabel = PrepareCard(skillFill, skillEmblem, skillRefill, skillRefillLabel, "技能", 1, out skillTitle);
        if (adventure == null)
        {
            dashUsesLabel.text = "5/5次";
            skillUsesLabel.text = "3/3次";
        }
    }

    private static TextMeshProUGUI PrepareCard(
        Image fill,
        Image emblem,
        Button refill,
        TextMeshProUGUI template,
        string title,
        int slot,
        out TextMeshProUGUI actionTitle
    )
    {
        var row = fill.transform.parent.parent;
        var card = (RectTransform)row;
        BeachUILayout.Region(card, new Vector2(slot * 0.5f, 0f), new Vector2((slot + 1) * 0.5f, 1f));
        card.offsetMin = new Vector2(slot == 0 ? 0f : 6f, 0f);
        card.offsetMax = new Vector2(slot == 0 ? -6f : 0f, 0f);
        var existing = row.Find("RemainingUses");
        var label = existing != null ? existing.GetComponent<TextMeshProUGUI>() : Instantiate(template, row);
        label.name = "RemainingUses";
        label.gameObject.SetActive(true);
        label.raycastTarget = false;
        label.color = new Color(1f, 0.96f, 0.87f);
        label.fontSize = 16f;
        label.enableAutoSizing = false;
        label.margin = Vector4.zero;
        label.alignment = TextAlignmentOptions.Center;
        BeachUILayout.Region(label.rectTransform, new Vector2(0.05f, 0.76f), new Vector2(0.95f, 0.95f));
        existing = row.Find("ActionTitle");
        actionTitle = existing != null ? existing.GetComponent<TextMeshProUGUI>() : Instantiate(label, row);
        actionTitle.name = "ActionTitle";
        actionTitle.text = title;
        actionTitle.fontSize = 18f;
        BeachUILayout.Region(actionTitle.rectTransform, new Vector2(0.04f, 0.24f), new Vector2(0.96f, 0.44f));
        BeachUILayout.Region((RectTransform)emblem.transform, new Vector2(0.30f, 0.48f), new Vector2(0.70f, 0.76f));
        emblem.preserveAspect = true;
        emblem.raycastTarget = false;
        BeachUILayout.Region((RectTransform)fill.transform.parent, new Vector2(0.12f, 0.14f), new Vector2(0.88f, 0.20f));
        fill.rectTransform.offsetMin = new Vector2(2f, 1f);
        fill.rectTransform.offsetMax = new Vector2(-2f, -1f);
        BeachUILayout.Region((RectTransform)refill.transform, Vector2.zero, Vector2.one);
        refill.transform.SetAsFirstSibling();
        BeachUILayout.Region(template.rectTransform, new Vector2(0.04f, 0.12f), new Vector2(0.96f, 0.48f));
        template.enableAutoSizing = false;
        template.fontSize = 16f;
        template.enableWordWrapping = false;
        template.margin = Vector4.zero;
        template.color = label.color;
        template.text = "1 海晶\n恢复50%";
        return label;
    }

    private static void SetIcon(Button button, Sprite sprite)
    {
        if (button == null) return;
        var icon = button.transform.Find("ActionIcon").GetComponent<Image>();
        icon.sprite = sprite;
        icon.color = Color.white;
        icon.preserveAspect = true;
    }

    public void Refresh()
    {
        if (adventure == null) return;
        var energy = adventure.Energy;
        Row(
            dashFill,
            dashRefill,
            dashRefillLabel,
            dashTitle,
            energy.Dash,
            BeachAbilityEnergy.DashCost,
            energy.DashUsesRemaining,
            adventure.CanRefillEnergy(true)
        );
        Row(
            skillFill,
            skillRefill,
            skillRefillLabel,
            skillTitle,
            energy.Skill,
            adventure.SkillCost,
            energy.SkillUsesRemaining,
            adventure.CanRefillEnergy(false)
        );
        if (dashUsesLabel != null)
        {
            dashUsesLabel.text = energy.DashUsesRemaining + "/" + BeachAbilityEnergy.DashUseLimit + "次";
        }

        if (skillUsesLabel != null)
        {
            skillUsesLabel.text = energy.SkillUsesRemaining + "/" + BeachAbilityEnergy.SkillUseLimit + "次";
        }
    }

    private static void Row(
        Image fill,
        Button refill,
        TextMeshProUGUI label,
        TextMeshProUGUI title,
        int energy,
        int cost,
        int uses,
        bool available
    )
    {
        fill.fillAmount = energy / (float)BeachAbilityEnergy.Capacity;
        bool depleted = energy < cost || uses == 0;
        fill.transform.parent.gameObject.SetActive(!depleted);
        refill.gameObject.SetActive(depleted);
        refill.interactable = depleted && available;
        if (title != null)
        {
            title.gameObject.SetActive(!depleted);
        }

        string text = "1 海晶\n恢复50%";
        if (label.text != text)
        {
            label.text = text;
        }
    }

    private void RefillDash()
    {
        if (adventure != null)
        {
            adventure.RequestEnergyRefill(true);
        }
    }

    private void RefillSkill()
    {
        if (adventure != null)
        {
            adventure.RequestEnergyRefill(false);
        }
    }
}
