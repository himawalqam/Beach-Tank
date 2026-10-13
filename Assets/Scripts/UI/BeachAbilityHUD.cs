using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Chapter energy bars and remaining uses in the lower-left panel.</summary>
public sealed class BeachAbilityHUD : MonoBehaviour
{
    public const string DashEnergyName = "疾潮能量", SkillEnergyName = "技能能量";
    [SerializeField] private Image dashFill, skillFill, dashEmblem, skillEmblem;
    [SerializeField] private Button dashRefill, skillRefill;
    [SerializeField] private TextMeshProUGUI dashRefillLabel, skillRefillLabel;
    [SerializeField] private Sprite[] icons;
    private BeachAdventure adventure;
    private TextMeshProUGUI dashUsesLabel, skillUsesLabel;
    public Sprite Icon(BeachCharacterSkill skill) => icons != null && (int)skill < icons.Length ? icons[(int)skill] : null;
    public void Bind(BeachAdventure source, Button dash, Button skill)
    {
        adventure = source;
        dashRefill.onClick.RemoveListener(RefillDash); dashRefill.onClick.AddListener(RefillDash);
        skillRefill.onClick.RemoveListener(RefillSkill); skillRefill.onClick.AddListener(RefillSkill);
        dashEmblem.sprite = icons[9]; skillEmblem.sprite = Icon(source.Skill);
        SetIcon(dash, dashEmblem.sprite); SetIcon(skill, skillEmblem.sprite);
        dashUsesLabel = UsesLabel(dashRefillLabel, dashFill, dashRefill);
        skillUsesLabel = UsesLabel(skillRefillLabel, skillFill, skillRefill);
    }
    private static TextMeshProUGUI UsesLabel(TextMeshProUGUI template, Image fill, Button refill)
    {
        var row = fill.transform.parent.parent;
        var existing = row.Find("RemainingUses");
        var label = existing != null ? existing.GetComponent<TextMeshProUGUI>() : Instantiate(template, row);
        label.name = "RemainingUses"; label.gameObject.SetActive(true); label.raycastTarget = false;
        label.color = new Color(1f,.96f,.87f); label.fontSize = 24f; label.enableAutoSizing = false;
        BeachUILayout.Region(label.rectTransform, new Vector2(.73f,0f), Vector2.one);
        BeachUILayout.Region((RectTransform)fill.transform.parent, new Vector2(.14f,.14f), new Vector2(.70f,.86f));
        BeachUILayout.Region((RectTransform)refill.transform, new Vector2(.14f,0f), new Vector2(.70f,1f));
        template.enableAutoSizing = true; template.fontSizeMax = 24f; template.fontSizeMin = 18f;
        return label;
    }
    private static void SetIcon(Button button, Sprite sprite)
    {
        if (button == null) return;
        var icon = button.transform.Find("ActionIcon").GetComponent<Image>(); icon.sprite = sprite; icon.color = Color.white; icon.preserveAspect = true;
    }
    public void Refresh()
    {
        if (adventure == null) return;
        var energy = adventure.Energy;
        Row(dashFill,dashRefill,dashRefillLabel,energy.Dash,BeachAbilityEnergy.DashCost,energy.DashUsesRemaining,energy.DashAdUsed,adventure.CanRefillEnergy(true),DashEnergyName);
        Row(skillFill,skillRefill,skillRefillLabel,energy.Skill,adventure.SkillCost,energy.SkillUsesRemaining,energy.SkillAdUsed,adventure.CanRefillEnergy(false),SkillEnergyName);
        if (dashUsesLabel != null) dashUsesLabel.text = energy.DashUsesRemaining + "/" + BeachAbilityEnergy.DashUseLimit + "次";
        if (skillUsesLabel != null) skillUsesLabel.text = energy.SkillUsesRemaining + "/" + BeachAbilityEnergy.SkillUseLimit + "次";
    }
    private static void Row(Image fill, Button refill, TextMeshProUGUI label, int energy, int cost, int uses, bool used, bool available, string title)
    {
        fill.fillAmount = energy / (float)BeachAbilityEnergy.Capacity;
        bool depleted = energy < cost || uses == 0;
        fill.transform.parent.gameObject.SetActive(!depleted); refill.gameObject.SetActive(depleted); refill.interactable = depleted && uses > 0 && available;
        string text = uses == 0 ? "次数已用尽" : used ? title + "已补充" : "获取" + title;
        if (label.text != text) label.text = text;
    }
    private void RefillDash() { if (adventure != null) adventure.RequestEnergyRefill(true); }
    private void RefillSkill() { if (adventure != null) adventure.RequestEnergyRefill(false); }
}
