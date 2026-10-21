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

    public bool IsOpen => panel != null && panel.activeSelf;

    private void Start()
    {
        close.onClick.AddListener(Close);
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
        panel.transform.SetAsLastSibling();
        BeachUITransition.Set(panel, true);
    }

    public void Close() => BeachUITransition.Set(panel, false);
}
