using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Two chapter energy bars. Energy numbers never appear on the HUD.</summary>
public sealed class BeachAbilityHUD : MonoBehaviour
{
    public const string DashEnergyName = "疾潮能量", SkillEnergyName = "技能能量";
    [SerializeField] private Image dashFill, skillFill, dashEmblem, skillEmblem;
    [SerializeField] private Button dashRefill, skillRefill;
    [SerializeField] private TextMeshProUGUI dashRefillLabel, skillRefillLabel;
    [SerializeField] private Sprite[] icons;
    private BeachAdventure adventure;
    public Sprite Icon(BeachCharacterSkill skill) => icons != null && (int)skill < icons.Length ? icons[(int)skill] : null;
    public void Bind(BeachAdventure source, Button dash, Button skill)
    {
        adventure = source;
        dashRefill.onClick.RemoveListener(RefillDash); dashRefill.onClick.AddListener(RefillDash);
        skillRefill.onClick.RemoveListener(RefillSkill); skillRefill.onClick.AddListener(RefillSkill);
        dashEmblem.sprite = icons[9]; skillEmblem.sprite = Icon(source.Skill);
        SetIcon(dash, dashEmblem.sprite); SetIcon(skill, skillEmblem.sprite);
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
        Row(dashFill,dashRefill,dashRefillLabel,energy.Dash,BeachAbilityEnergy.DashCost,energy.DashAdUsed,adventure.CanRefillEnergy(true),DashEnergyName);
        Row(skillFill,skillRefill,skillRefillLabel,energy.Skill,adventure.SkillCost,energy.SkillAdUsed,adventure.CanRefillEnergy(false),SkillEnergyName);
    }
    private static void Row(Image fill, Button refill, TextMeshProUGUI label, int energy, int cost, bool used, bool available, string title)
    {
        fill.fillAmount = energy / (float)BeachAbilityEnergy.Capacity;
        bool depleted = energy < cost;
        fill.transform.parent.gameObject.SetActive(!depleted); refill.gameObject.SetActive(depleted); refill.interactable = depleted && available;
        string text = used ? title + "已补充" : "获取" + title;
        if (label.text != text) label.text = text;
    }
    private void RefillDash() { if (adventure != null) adventure.RequestEnergyRefill(true); }
    private void RefillSkill() { if (adventure != null) adventure.RequestEnergyRefill(false); }
}
