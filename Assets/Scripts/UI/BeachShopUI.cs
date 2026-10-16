using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class BeachShopUI : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private TextMeshProUGUI wallet, message, itemTitle, itemDetail, equippedLabel;
    [SerializeField] private Button close, upgrade, coinPurchase, crystalPurchase, equip, trial;
    [SerializeField] private Button[] tabs, entries, weapons;
    private BeachMainMenu menu;
    private BeachShopPresentation presentation;
    private readonly List<int> keys = new List<int>();
    private int tab, selected;
    private Vector2 lastSize;
    public bool IsOpen => panel != null && panel.activeSelf;
    private void Start()
    {
        menu = GetComponent<BeachMainMenu>(); presentation = GetComponent<BeachShopPresentation>(); close.onClick.AddListener(Close);
        upgrade.onClick.AddListener(() => Done(menu.PurchaseUpgrade()));
        coinPurchase.onClick.AddListener(() => Buy(true)); crystalPurchase.onClick.AddListener(() => Buy(false));
        equip.onClick.AddListener(Equip); trial.onClick.AddListener(Trial);
        for (int i = 0; i < tabs.Length; i++) { int n = i; tabs[i].onClick.AddListener(() => SelectTab(n)); }
        for (int i = 0; i < entries.Length; i++) { int n = i; entries[i].onClick.AddListener(() => Select(n)); }
        BeachUITransition.Set(panel, false, true);
    }
    public void Open()
    {
        if (menu == null) menu = GetComponent<BeachMainMenu>();
        Layout(); SelectTab(0); BeachUITransition.Set(panel, true);
        message.text = "";
    }
    public void Close() { BeachUITransition.Set(panel, false); menu.RefreshMenu(); }
    private void Update()
    {
        if (!IsOpen) return;
        var safe = panel.transform.parent as RectTransform;
        if (safe != null && safe.rect.size != lastSize) Layout();
        if (!menu.CrystalConfirmationOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
    }
    public void SelectTab(int index)
    {
        tab = Mathf.Clamp(index, 0, 2); keys.Clear();
        if (tab == 0) { for (int i = 0; i < BeachWeaponCatalog.Count; i++) keys.Add(i); for (int i = 0; i < 4; i++) keys.Add(100 + i); }
        else if (tab == 1) { for (int i = 4; i < BeachLoadoutCatalog.Count; i++) keys.Add(100 + i); }
        else { for (int i = 0; i < 5; i++) keys.Add(200 + i); }
        selected = 0; message.text = ""; Render();
    }
    private void Select(int index) { if (index < 0 || index >= keys.Count) return; selected = index; message.text = ""; Render(); }
    private int Key => keys.Count == 0 ? 0 : keys[selected];
    private BeachLoadoutState Gear => BeachLoadoutAccess.Current(menu.Progress);
    private void Done(bool success)
    {
        message.text = success ? "已保存 · 装备下次出击生效" : "未完成 · 请检查余额、前置武器与保存状态";
        Render();
    }
    private void Buy(bool coins)
    {
        int key = Key;
        if (key >= 200) { Done(menu.CommitShop(p => p.Loadout.ClaimContract(key - 200, p))); return; }
        int crystals = key < 100 ? BeachWeaponCatalog.Cost(key) : BeachLoadoutCatalog.Get(key - 100).Crystals;
        System.Action pay = () => Done(menu.CommitShop(p => key < 100 ? p.BuyWeapon(key, coins) : p.BuyEquipment(key - 100)));
        if (!coins && crystals > 0) menu.ConfirmShop(Title(key), crystals, pay); else pay();
    }
    private void Equip()
    {
        int key = Key;
        if (key < 100) { Done(menu.PurchaseWeapon(key)); return; }
        if (key >= 200) return;
        int id = key - 100, weapon = BeachLoadoutCatalog.Get(id).Weapon;
        if (BeachRuntimeCapabilities.DeveloperVersion)
        {
            bool changed = Gear.Equip(id);
            if (changed && weapon >= 0) BeachRuntimeCapabilities.SelectTestWeapon(weapon);
            Done(changed); return;
        }
        Done(menu.CommitShop(p => { if (!p.Loadout.Equip(id)) return false; if (weapon >= 0) p.SelectWeapon(weapon); return true; }));
    }
    public BeachShopTrialSpec BuildTrial()
    {
        int key = Key, weapon = BeachEconomy.SelectedWeapon(menu.Progress);
        var state = Gear.Copy();
        if (key < 100) weapon = key;
        else
        {
            int id = key >= 200 ? BeachLoadoutCatalog.ContractItem(key - 200) : key - 100;
            state.Unlock(id); if (!state.Equipped(id)) state.Equip(id);
            int required = BeachLoadoutCatalog.Get(id).Weapon; if (required >= 0) weapon = required;
        }
        return new BeachShopTrialSpec(weapon, state);
    }
    private void Trial()
    {
        if (!Application.isPlaying) return;
        if (BeachSceneFlow.LaunchPractice(BuildTrial()) == null) message.text = "试用场加载失败，请稍后重试";
    }
    private string Title(int key) => key < 100 ? BeachWeaponCatalog.Title(key) : key < 200 ? BeachLoadoutCatalog.Get(key - 100).Title : BeachLoadoutCatalog.ContractTitle(key - 200);
    private void Render()
    {
        if (menu == null || keys.Count == 0) return;
        var p = menu.Progress; int current = BeachEconomy.SelectedWeapon(p), key = Key;
        wallet.text = "金币 " + p.Coins + "   ·   海晶 " + p.Crystals + (BeachRuntimeCapabilities.DeveloperVersion ? "   ·   开发测试配装" : "");
        for (int i = 0; i < tabs.Length; i++) BeachUIVariant.State(tabs[i], false, tab == i);
        for (int i = 0; i < entries.Length; i++)
        {
            entries[i].gameObject.SetActive(i < keys.Count); if (i >= keys.Count) continue;
            int k = keys[i]; bool owned = k < 100 ? p.OwnsWeapon(k) : k < 200 ? p.Loadout.Owns(k - 100) : p.Loadout.ContractClaimed(k - 200);
            string status;
            if (k < 100) status = current == k ? "当前武器" : owned ? "已解锁" : BeachWeaponCatalog.CoinCost(k) + " 金币" + (BeachWeaponCatalog.Cost(k) > 0 ? " / " + BeachWeaponCatalog.Cost(k) + " 海晶" : "");
            else if (k < 200) { var item = BeachLoadoutCatalog.Get(k - 100); status = Gear.Equipped(k - 100) ? "已装备" : owned ? "已解锁" : item.Coins > 0 ? item.Coins + " 金币" : item.Crystals + " 海晶"; }
            else status = owned ? "已领取" : p.Loadout.ContractReady(k - 200) ? "可领取" : "查看目标";
            entries[i].GetComponentInChildren<TextMeshProUGUI>().text = Title(k) + "\n<size=76%>" + status + "</size>";
            BeachUIVariant.State(entries[i], !owned, selected == i);
        }
        itemTitle.text = Title(key);
        coinPurchase.gameObject.SetActive(false); crystalPurchase.gameObject.SetActive(false); equip.gameObject.SetActive(key < 200);
        trial.gameObject.SetActive(true); trial.interactable = true;
        string equipText = "装备";
        if (key < 100)
        {
            bool owned = p.OwnsWeapon(key), allowed = BeachEconomy.OwnsWeapon(p, key);
            itemDetail.text = BeachWeaponCatalog.Description(key) + "\n" + BeachWeaponCatalog.MasteryDescription(key, p.Mastery(key))
                + (key == 4 ? "\n普通敌人：2秒内3次命中，电击打断0.6秒；免疫4秒。首领免疫控制。" : "\n金币或海晶任选一种解锁；原有武器权益保留。");
            PurchaseButton(coinPurchase, "金币解锁", BeachWeaponCatalog.CoinCost(key), !owned && BeachWeaponCatalog.CoinCost(key) > 0, p.Coins);
            PurchaseButton(crystalPurchase, "海晶解锁", BeachWeaponCatalog.Cost(key), !owned && BeachWeaponCatalog.Cost(key) > 0, p.Crystals);
            equip.interactable = allowed && current != key; equipText = current == key ? "正在使用" : "装备武器";
        }
        else if (key < 200)
        {
            int id = key - 100; var item = BeachLoadoutCatalog.Get(id); bool owned = p.Loadout.Owns(id), baseOwned = item.Weapon < 0 || p.OwnsWeapon(item.Weapon);
            itemDetail.text = item.Description + (item.Weapon >= 0 ? "\n需先解锁：" + BeachWeaponCatalog.Title(item.Weapon) : "\n鞋子、工具各装备一件，可随时切换。") + (id == 0 ? "\n在石墙或金属掩体上借角度命中目标。" : "");
            PurchaseButton(coinPurchase, "金币解锁", item.Coins, !owned && item.Coins > 0, baseOwned ? p.Coins : -1);
            PurchaseButton(crystalPurchase, "海晶解锁", item.Crystals, !owned && item.Crystals > 0, baseOwned ? p.Crystals : -1);
            equip.interactable = Gear.Owns(id) && (baseOwned || BeachRuntimeCapabilities.DeveloperVersion); equipText = Gear.Equipped(id) ? "卸下装备" : "装备";
        }
        else
        {
            int id = key - 200; bool claimed = p.Loadout.ContractClaimed(id);
            itemDetail.text = BeachLoadoutCatalog.ContractDescription(id) + "\n奖励：" + BeachLoadoutCatalog.Get(BeachLoadoutCatalog.ContractItem(id)).Title + "\n已有该装备则获得100金币；每项仅可领取一次。";
            coinPurchase.gameObject.SetActive(true); coinPurchase.interactable = !claimed && p.Loadout.ContractReady(id);
            coinPurchase.GetComponentInChildren<TextMeshProUGUI>().text = claimed ? "已领取" : "领取奖励";
        }
        equip.GetComponentInChildren<TextMeshProUGUI>().text = equipText;
        var gear = Gear; int module = current < 4 && gear.Module(current) ? current : -1;
        equippedLabel.text = "当前：" + BeachWeaponCatalog.Title(current) + (module >= 0 ? " · " + BeachLoadoutCatalog.Get(module).Title : "") + "\n" + (gear.Shoe >= 0 ? BeachLoadoutCatalog.Get(gear.Shoe).Title : "基础鞋 · 跳跃70%") + " / " + (gear.Tool >= 0 ? BeachLoadoutCatalog.Get(gear.Tool).Title : "未带工具");
        upgrade.GetComponentInChildren<TextMeshProUGUI>().text = p.Mastery(current) >= 3 ? "当前武器熟练度已满" : "强化当前武器 · " + BeachEconomy.UpgradeCost(p) + " 金币";
        upgrade.interactable = BeachEconomy.CanUpgrade(p);
        if (presentation != null) presentation.Render(p, keys, selected, tab);
    }
    private static void PurchaseButton(Button button, string title, int price, bool visible, int balance)
    {
        button.gameObject.SetActive(visible); button.interactable = visible && balance >= price;
        button.GetComponentInChildren<TextMeshProUGUI>().text = title + "\n<size=78%>" + price + "</size>";
    }
    public void Layout()
    {
        var card = (RectTransform)panel.transform.Find("Card"); var safe = panel.transform.parent as RectTransform;
        lastSize = safe != null ? safe.rect.size : ((RectTransform)panel.transform).rect.size;
        card.sizeDelta = new Vector2(Mathf.Min(1560, lastSize.x * .96f), Mathf.Min(820, lastSize.y * .92f));
        Region(card.Find("Title"), .085f,.865f,.265f,.955f); Region(close.transform,.855f,.865f,.96f,.945f);
        Region(wallet.transform,.305f,.865f,.43f,.955f);
        for (int i = 0; i < tabs.Length; i++) Region(tabs[i].transform,.028f,.695f-i*.14f,.19f,.825f-i*.14f);
        for (int i = 0; i < entries.Length; i++) { float x=.213f+(i%2)*.232f, top=.815f-(i/2)*.137f; Region(entries[i].transform,x,top-.126f,x+.222f,top); }
        Region(itemTitle.transform,.715f,.728f,.96f,.807f); Region(itemDetail.transform,.705f,.305f,.96f,.485f);
        Region(coinPurchase.transform,.705f,.22f,.825f,.29f); Region(crystalPurchase.transform,.84f,.22f,.96f,.29f);
        Region(equip.transform,.705f,.132f,.825f,.215f); Region(trial.transform,.84f,.132f,.96f,.215f);
        Region(upgrade.transform,.695f,.055f,.965f,.14f); Region(equippedLabel.transform,.07f,.055f,.66f,.12f);
        Region(message.transform,.04f,.18f,.185f,.37f);
    }
    private static void Region(Transform rect, float x, float y, float x1, float y1)
    { if (rect != null) BeachUILayout.Region((RectTransform)rect, new Vector2(x,y), new Vector2(x1,y1)); }
}
