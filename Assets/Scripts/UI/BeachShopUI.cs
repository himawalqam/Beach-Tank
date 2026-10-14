using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Crystal unlocks and coin mastery; developer selection never grants permanent ownership.</summary>
public sealed class BeachShopUI : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private TextMeshProUGUI wallet, message;
    [SerializeField] private Button close, upgrade;
    [SerializeField] private Button[] weapons, characters;
    [SerializeField] private ScrollRect characterScroll;
    private BeachMainMenu menu;
    public bool IsOpen => panel != null && panel.activeSelf;
    private void Start()
    {
        menu = GetComponent<BeachMainMenu>(); close.onClick.AddListener(Close);
        upgrade.onClick.AddListener(() => Done(menu.PurchaseUpgrade()));
        for (int i = 0; i < weapons.Length; i++) { int index = i; weapons[i].onClick.AddListener(() => menu.RequestPurchaseWeapon(index, Done)); }
        for (int i = 0; i < characters.Length; i++) { int index = i; characters[i].onClick.AddListener(() => menu.RequestPurchaseCharacter(index, Done)); }
        BeachUITransition.Set(panel, false, true);
    }
    public void Open() { if (menu == null) return; Layout(); BeachUITransition.Set(panel, true); message.text = BeachRuntimeCapabilities.DeveloperVersion ? "开发者测试 · 武器与角色免费使用" : "海晶解锁收藏 · 金币强化装备"; Render(); }
    public void Close() { BeachUITransition.Set(panel, false); menu.RefreshMenu(); }
    private void Update() { if (IsOpen && !menu.CrystalConfirmationOpen && Input.GetKeyDown(KeyCode.Escape)) Close(); }
    private void Done(bool success) { message.text = success ? BeachRuntimeCapabilities.DeveloperVersion ? "开发者测试 · 操作完成" : "已保存 · 下次出击生效" : "购买未完成 · " + BeachProgressStore.Status + " " + BeachProfileStore.Status; Render(); }
    private void Render()
    {
        var progress = menu.Progress; int selected = BeachEconomy.SelectedWeapon(progress);
        wallet.text = "金币 " + progress.Coins + "  ·  海晶 " + progress.Crystals + "  ·  当前武器熟练度 " + progress.Mastery(selected) + "/3";
        for (int i = 0; i < weapons.Length; i++)
        {
            bool owned = BeachEconomy.OwnsWeapon(progress,i);
            weapons[i].GetComponentInChildren<TextMeshProUGUI>().text = BeachWeaponCatalog.Title(i) + "\n<size=80%>" + BeachWeaponCatalog.Description(i)
                + "\n" + (selected == i ? "已装备" : owned ? "点击装备" : BeachWeaponCatalog.Cost(i) + " 海晶解锁") + "</size>";
            weapons[i].interactable = selected != i && (owned || progress.Crystals >= BeachWeaponCatalog.Cost(i));
            BeachUIVariant.State(weapons[i], !owned, selected == i);
        }
        for (int i = 0; i < characters.Length; i++)
        {
            var entry = menu.Characters.characters[i]; bool owned = menu.OwnsCharacter(i);
            characters[i].gameObject.SetActive(!entry.Retired);
            if (entry.Retired) continue;
            var portrait = characters[i].transform.Find("Portrait"); if (portrait != null) portrait.GetComponent<Image>().sprite = entry.portrait;
            characters[i].GetComponentInChildren<TextMeshProUGUI>().text = entry.title + "\n<size=80%>"
                + BeachCharacterAbilities.CardSummary(entry.id) + "\n" + (menu.Profile.selectedCharacter == entry.id ? "正在使用" : owned ? "点击使用" : BeachMainMenu.CharacterCost(i) + " " + BeachEconomy.CharacterCurrency(i) + "收藏") + "</size>";
            characters[i].interactable = entry.Available && menu.Profile.selectedCharacter != entry.id && (owned || BeachEconomy.CanBuyCharacter(progress, i));
            BeachUIVariant.State(characters[i], !owned, menu.Profile.selectedCharacter == entry.id);
        }
        if (characterScroll is BeachRosterStrip strip) strip.Layout();
        upgrade.GetComponentInChildren<TextMeshProUGUI>().text = !progress.OwnsWeapon(selected) ? "测试武器可直接使用\n正式解锁后可强化" : progress.Mastery(selected) >= BeachProgress.MaxMastery ? "本枪熟练度已满级"
            : BeachWeaponCatalog.MasteryDescription(selected, progress.Mastery(selected)) + "\n" + BeachEconomy.UpgradeCost(progress) + " 金币";
        upgrade.interactable = BeachEconomy.CanUpgrade(progress);
    }
    private void Layout()
    {
        var card = (RectTransform)panel.transform.Find("Card");
        var safe = panel.transform.parent as RectTransform;
        Vector2 available = safe != null ? safe.rect.size : ((RectTransform)panel.transform).rect.size;
        card.sizeDelta = new Vector2(Mathf.Min(1240, available.x * .92f), Mathf.Min(800, available.y * .92f));
        Region(card.Find("Title"), .05f, .83f, .95f, .96f);
        Region(wallet.transform, .05f, .75f, .95f, .81f);
        float slot = .93f / Mathf.Max(1, weapons.Length);
        for (int i = 0; i < weapons.Length; i++)
            Region(weapons[i].transform, .04f + i * slot, .565f, .04f + (i + 1) * slot - .01f, .735f);
        if (characterScroll != null) Region(characterScroll.transform, .04f, .26f, .96f, .53f);
        for (int i = 0; i < characters.Length; i++)
        {
            Region(characters[i].transform.Find("Portrait"), .08f, .02f, .92f, .59f);
            Region(characters[i].GetComponentInChildren<TextMeshProUGUI>().transform, .04f, .60f, .96f, .98f);
        }
        Region(upgrade.transform, .055f, .07f, .48f, .21f);
        Region(close.transform, .52f, .07f, .945f, .21f);
        Region(message.transform, .04f, .015f, .96f, .055f);
        foreach (var label in card.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            label.enableAutoSizing = false; label.enableWordWrapping = true;
            label.fontSize = label.name == "Title" ? 40 : label == wallet ? 28 : label == message ? 20 : 26;
        }
        foreach (var button in new[]{upgrade, close}) button.GetComponentInChildren<TextMeshProUGUI>().fontSize = 30;
        foreach (var button in characters) button.GetComponentInChildren<TextMeshProUGUI>().fontSize = 24;
        Canvas.ForceUpdateCanvases();
        if (characterScroll is BeachRosterStrip strip) strip.Layout();
    }
    private static void Region(Transform rect, float x, float y, float x1, float y1)
    { if (rect != null) BeachUILayout.Region((RectTransform)rect, new Vector2(x,y), new Vector2(x1,y1)); }
}
