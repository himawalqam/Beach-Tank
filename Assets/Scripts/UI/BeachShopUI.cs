using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class BeachShopUI : MonoBehaviour
{
    [SerializeField]
    private GameObject panel;
    [SerializeField]
    private TextMeshProUGUI wallet;
    [SerializeField]
    private TextMeshProUGUI message;
    [SerializeField]
    private TextMeshProUGUI itemTitle;
    [SerializeField]
    private TextMeshProUGUI itemDetail;
    [SerializeField]
    private TextMeshProUGUI equippedLabel;
    [SerializeField]
    private Button close;
    [SerializeField]
    private Button upgrade;
    [SerializeField]
    private Button coinPurchase;
    [SerializeField]
    private Button crystalPurchase;
    [SerializeField]
    private Button equip;
    [SerializeField]
    private Button trial;
    [SerializeField]
    private Button[] tabs;
    [SerializeField]
    private Button[] entries;
    [SerializeField]
    private Button[] weapons;
    private BeachMainMenu menu;
    private BeachShopPresentation presentation;
    private readonly List<int> keys = new List<int>();
    private int tab;
    private int selected;
    private Vector2 lastSize;
    private ScrollRect itemScroll;
    private GridLayoutGroup itemGrid;
    private bool resetScroll;
    private float previousScrollRange;

    public bool IsOpen => panel != null && panel.activeSelf;

    private void Start()
    {
        menu = GetComponent<BeachMainMenu>();
        presentation = GetComponent<BeachShopPresentation>();
        close.onClick.AddListener(Close);
        upgrade.onClick.AddListener(() => Done(menu.PurchaseUpgrade()));
        coinPurchase.onClick.AddListener(() => Buy(true));
        crystalPurchase.onClick.AddListener(() => Buy(false));
        equip.onClick.AddListener(Equip);
        trial.onClick.AddListener(Trial);
        for (int i = 0; i < tabs.Length; i++)
        {
            int n = i;
            tabs[i].onClick.AddListener(() => SelectTab(n));
        }

        for (int i = 0; i < entries.Length; i++)
        {
            int n = i;
            entries[i].onClick.AddListener(() => Select(n));
        }

        BeachUITransition.Set(panel, false, true);
    }

    public void Open()
    {
        if (menu == null)
        {
            menu = GetComponent<BeachMainMenu>();
        }

        Layout();
        SelectTab(0);
        BeachUITransition.Set(panel, true);
        message.text = "";
    }

    public void Close()
    {
        BeachUITransition.Set(panel, false);
        menu.RefreshMenu();
    }

    private void Update()
    {
        if (!IsOpen) return;
        var safe = panel.transform.parent as RectTransform;
        if (safe != null && safe.rect.size != lastSize)
        {
            Layout();
        }

        if (!menu.CrystalConfirmationOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
        }
    }

    public void SelectTab(int index)
    {
        tab = Mathf.Clamp(index, 0, 2);
        resetScroll = true;
        keys.Clear();
        if (tab == 0)
        {
            for (int i = 0; i < BeachWeaponCatalog.Count; i++)
            {
                keys.Add(i);
            }

            for (int i = 0; i < 4; i++)
            {
                keys.Add(100 + i);
            }
        }
        else if (tab == 1)
        {
            for (int i = 4; i < BeachLoadoutCatalog.Count; i++)
            {
                keys.Add(100 + i);
            }
        }
        else
        {
            for (int i = 0; i < 5; i++)
            {
                keys.Add(200 + i);
            }
        }

        selected = 0;
        message.text = "";
        Layout();
        Render();
    }

    private void Select(int index)
    {
        if (index < 0 || index >= keys.Count) return;
        selected = index;
        message.text = "";
        Render();
    }

    private int Key => keys.Count == 0 ? 0 : keys[selected];

    private bool CanUseItem(int key)
    {
        int weapon = key < 100 ? key : BeachLoadoutCatalog.Get(key >= 200 ? BeachLoadoutCatalog.ContractItem(key - 200) : key - 100).Weapon;
        return weapon < 0 || BeachWeaponCatalog.CanUse(menu.CharacterId, weapon);
    }

    private BeachLoadoutState Gear => BeachLoadoutAccess.Current(menu.Progress);

    private void Done(bool success)
    {
        message.text = success ? "配装已更新" : "暂时无法购买，请检查余额与解锁条件";
        Render();
    }

    private void Buy(bool coins)
    {
        int key = Key;
        if (key >= 200)
        {
            Done(menu.CommitShop(p => p.Loadout.ClaimContract(key - 200, p)));
            return;
        }

        int crystals = key < 100 ? BeachWeaponCatalog.Cost(key) : BeachLoadoutCatalog.Get(key - 100).Crystals;
        System.Action pay = () => Done(menu.CommitShop(p => key < 100 ? p.BuyWeapon(key, coins) : p.BuyEquipment(key - 100)));
        if (!coins && crystals > 0)
        {
            menu.ConfirmShop(Title(key), crystals, pay);
        }
        else
        {
            pay();
        }
    }

    private void Equip()
    {
        int key = Key;
        if (!CanUseItem(key)) return;
        if (key < 100)
        {
            Done(menu.PurchaseWeapon(key));
            return;
        }

        if (key >= 200) return;
        int id = key - 100;
        int weapon = BeachLoadoutCatalog.Get(id).Weapon;
        if (BeachRuntimeCapabilities.DeveloperVersion)
        {
            bool changed = Gear.Equip(id);
            if (changed && weapon >= 0)
            {
                BeachRuntimeCapabilities.SelectTestWeapon(weapon);
            }

            Done(changed);
            return;
        }

        Done(menu.CommitShop(p =>
        {
            if (!p.Loadout.Equip(id)) return false;
            if (weapon >= 0)
            {
                p.SelectWeapon(weapon);
            }

            return true;
        }));
    }

    public BeachShopTrialSpec BuildTrial()
    {
        if (!CanUseItem(Key)) return null;
        int key = Key;
        int weapon = BeachEconomy.SelectedWeapon(menu.Progress, menu.CharacterId);
        var state = Gear.Copy();
        if (key < 100)
        {
            weapon = key;
        }
        else
        {
            int id = key >= 200 ? BeachLoadoutCatalog.ContractItem(key - 200) : key - 100;
            state.Unlock(id);
            if (!state.Equipped(id))
            {
                state.Equip(id);
            }

            int required = BeachLoadoutCatalog.Get(id).Weapon;
            if (required >= 0)
            {
                weapon = required;
            }
        }

        return new BeachShopTrialSpec(weapon, state);
    }

    private void Trial()
    {
        if (!Application.isPlaying || !CanUseItem(Key)) return;
        if (BeachSceneFlow.LaunchPractice(BuildTrial()) == null)
        {
            message.text = "试用场加载失败，请稍后重试";
        }
    }

    private string Title(int key) => key < 100 ? BeachWeaponCatalog.Title(key) : key < 200 ? BeachLoadoutCatalog.Get(key - 100).Title : BeachLoadoutCatalog.ContractTitle(key - 200);

    private void Render()
    {
        if (menu == null || keys.Count == 0) return;
        var p = menu.Progress;
        int current = BeachEconomy.SelectedWeapon(p, menu.CharacterId);
        int key = Key;
        wallet.text = "金币 " + p.Coins + "   ·   海晶 " + p.Crystals + (BeachRuntimeCapabilities.DeveloperVersion ? "   ·   开发测试配装" : "");
        for (int i = 0; i < tabs.Length; i++)
        {
            BeachUIVariant.State(tabs[i], false, tab == i);
        }

        for (int i = 0; i < entries.Length; i++)
        {
            entries[i].gameObject.SetActive(i < keys.Count);
            if (i >= keys.Count) continue;
            int k = keys[i];
            bool owned = k < 100 ? p.OwnsWeapon(k) : k < 200 ? p.Loadout.Owns(k - 100) : p.Loadout.ContractClaimed(k - 200);
            string status;
            if (k < 100)
            {
                int coinPrice = BeachWeaponCatalog.CoinCost(k);
                int crystalPrice = BeachWeaponCatalog.Cost(k);
                string price = coinPrice > 0 ? coinPrice + " 金币" + (crystalPrice > 0 ? " / " + crystalPrice + " 海晶" : "")
                    : crystalPrice + " 海晶";
                status = current == k ? "当前武器" : owned ? "已解锁" : price;
            }
            else if (k < 200)
            {
                var item = BeachLoadoutCatalog.Get(k - 100);
                status = Gear.Equipped(k - 100) ? "已装备" : owned ? "已解锁" : item.Coins > 0 ? item.Coins + " 金币" : item.Crystals + " 海晶";
            }
            else
            {
                status = owned ? "已领取" : p.Loadout.ContractReady(k - 200) ? "可领取" : "查看目标";
            }

            if (k == BeachWeaponCatalog.IronGuard)
            {
                status = p.OwnsCharacter(4) ? "铁卫专属 · 已获赠" : "解锁铁卫赠送";
            }

            entries[i].GetComponentInChildren<TextMeshProUGUI>().text = "<b>" + Title(k) + "</b>\n<size=76%>" + status + "</size>";
            BeachUIVariant.State(entries[i], !owned, selected == i);
        }

        itemTitle.text = Title(key);
        coinPurchase.gameObject.SetActive(false);
        crystalPurchase.gameObject.SetActive(false);
        equip.gameObject.SetActive(key < 200);
        trial.gameObject.SetActive(true);
        trial.interactable = CanUseItem(key);
        string equipText = "装备";
        if (key < 100)
        {
            bool owned = p.OwnsWeapon(key);
            bool allowed = BeachEconomy.OwnsWeapon(p, key) && CanUseItem(key);
            itemDetail.text = BeachWeaponCatalog.Description(key) + "\n" + BeachWeaponCatalog.MasteryDescription(key, p.Mastery(key));
            PurchaseButton(coinPurchase, "金币解锁", BeachWeaponCatalog.CoinCost(key), !owned && BeachWeaponCatalog.CoinCost(key) > 0, p.Coins);
            PurchaseButton(crystalPurchase, "海晶解锁", BeachWeaponCatalog.Cost(key), !owned && BeachWeaponCatalog.Cost(key) > 0, p.Crystals);
            equip.interactable = allowed && current != key;
            equipText = current == key ? "正在使用" : !CanUseItem(key) ? key == BeachWeaponCatalog.IronGuard ? "铁卫专属" : "铁卫使用专武" : "装备武器";
        }
        else if (key < 200)
        {
            int id = key - 100;
            var item = BeachLoadoutCatalog.Get(id);
            bool owned = p.Loadout.Owns(id);
            bool baseOwned = item.Weapon < 0 || p.OwnsWeapon(item.Weapon);
            itemDetail.text = item.Description + (item.Weapon >= 0 ? "\n需先解锁：" + BeachWeaponCatalog.Title(item.Weapon) : "\n鞋子、工具各装备一件，可随时切换。") + (id == 0 ? "\n在石墙或金属掩体上借角度命中目标。" : "");
            PurchaseButton(coinPurchase, "金币解锁", item.Coins, !owned && item.Coins > 0, baseOwned ? p.Coins : -1);
            PurchaseButton(crystalPurchase, "海晶解锁", item.Crystals, !owned && item.Crystals > 0, baseOwned ? p.Crystals : -1);
            equip.interactable = CanUseItem(key) && Gear.Owns(id) && (baseOwned || BeachRuntimeCapabilities.DeveloperVersion);
            equipText = Gear.Equipped(id) ? "卸下装备" : "装备";
        }
        else
        {
            int id = key - 200;
            bool claimed = p.Loadout.ContractClaimed(id);
            itemDetail.text = BeachLoadoutCatalog.ContractDescription(id) + "\n奖励：" + BeachLoadoutCatalog.Get(BeachLoadoutCatalog.ContractItem(id)).Title + "\n已有该装备则获得100金币；每项仅可领取一次。";
            coinPurchase.gameObject.SetActive(true);
            coinPurchase.interactable = !claimed && p.Loadout.ContractReady(id);
            coinPurchase.GetComponentInChildren<TextMeshProUGUI>().text = claimed ? "已领取" : "领取奖励";
        }

        equip.GetComponentInChildren<TextMeshProUGUI>().text = equipText;
        var gear = Gear;
        int module = current < 4 && gear.Module(current) ? current : -1;
        equippedLabel.text = "当前：" + BeachWeaponCatalog.Title(current) + (module >= 0 ? " · " + BeachLoadoutCatalog.Get(module).Title : "") + "\n" + (gear.Shoe >= 0 ? BeachLoadoutCatalog.Get(gear.Shoe).Title : "基础鞋 · 跳跃70%") + " / " + (gear.Tool >= 0 ? BeachLoadoutCatalog.Get(gear.Tool).Title : "未带工具");
        upgrade.GetComponentInChildren<TextMeshProUGUI>().text = p.Mastery(current) >= 3 ? "当前武器熟练度已满" : "强化当前武器 · " + BeachEconomy.UpgradeCost(p, menu.CharacterId) + " 金币";
        upgrade.interactable = BeachEconomy.CanUpgrade(p, menu.CharacterId);
        LayoutClaim(key >= 200);
        if (presentation != null)
        {
            presentation.Render(p, keys, selected, tab);
        }
    }

    private static void PurchaseButton(Button button, string title, int price, bool visible, int balance)
    {
        button.gameObject.SetActive(visible);
        button.interactable = visible && balance >= price;
        button.GetComponentInChildren<TextMeshProUGUI>().text = title + " · " + price;
    }

    public void Layout()
    {
        var card = (RectTransform)panel.transform.Find("Card");
        var safe = panel.transform.parent as RectTransform;
        lastSize = safe != null ? safe.rect.size : ((RectTransform)panel.transform).rect.size;
        card.sizeDelta = new Vector2(Mathf.Min(1640, lastSize.x * 0.96f), Mathf.Min(850, lastSize.y * 0.94f));
        Region(card.Find("Title"), 0.035f, 0.892f, 0.285f, 0.974f);
        Region(close.transform, 0.86f, 0.893f, 0.969f, 0.968f);
        Region(wallet.transform, 0.433f, 0.895f, 0.585f, 0.96f);
        for (int i = 0; i < tabs.Length; i++)
        {
            float x = 0.024f + i * 0.195f;
            Region(tabs[i].transform, x, 0.782f, x + 0.185f, 0.857f);
        }

        LayoutEntries(card);

        Region(itemTitle.transform, 0.641f, 0.779f, 0.965f, 0.85f);
        Region(itemDetail.transform, 0.641f, 0.303f, 0.968f, 0.48f);
        LayoutClaim(keys.Count > 0 && keys[Mathf.Clamp(selected, 0, keys.Count - 1)] >= 200);
        Region(crystalPurchase.transform, 0.811f, 0.208f, 0.971f, 0.286f);
        Region(equip.transform, 0.641f, 0.108f, 0.801f, 0.186f);
        Region(trial.transform, 0.811f, 0.108f, 0.971f, 0.186f);
        Region(upgrade.transform, 0.038f, 0.028f, 0.582f, 0.11f);
        Region(equippedLabel.transform, 0.039f, 0.115f, 0.582f, 0.198f);
        Region(message.transform, 0.641f, 0.031f, 0.97f, 0.094f);
        if (presentation == null)
        {
            presentation = GetComponent<BeachShopPresentation>();
        }

        if (presentation != null)
        {
            presentation.Layout(card);
            presentation.StyleActions(close, upgrade, coinPurchase, crystalPurchase, equip, trial, itemTitle, itemDetail, equippedLabel, message);
        }
    }

    private void LayoutEntries(Transform card)
    {
        float position = itemScroll != null && previousScrollRange > 0f
            ? 1f - itemScroll.content.anchoredPosition.y / previousScrollRange
            : 1f;
        EnsureItemScroll(card);
        Region(itemScroll.transform, 0.024f, 0.216f, 0.6f, 0.764f);
        for (int i = 0; i < entries.Length; i++)
        {
            entries[i].gameObject.SetActive(i < keys.Count);
        }

        Canvas.ForceUpdateCanvases();
        const int padding = 8;
        const float gap = 12f;
        Vector2 size = itemScroll.viewport.rect.size;
        float rowHeight = Mathf.Max(208f, (size.y - padding * 2f - gap) * 0.5f);
        itemGrid.cellSize = new Vector2(Mathf.Max(1f, (size.x - padding * 2f - gap) * 0.5f), rowHeight);
        LayoutRebuilder.ForceRebuildLayoutImmediate(itemScroll.content);
        previousScrollRange = Mathf.Max(0f, itemScroll.content.rect.height - size.y);
        itemScroll.StopMovement();
        itemScroll.verticalNormalizedPosition = resetScroll ? 1f : Mathf.Clamp01(position);
        resetScroll = false;
    }

    private void EnsureItemScroll(Transform card)
    {
        if (itemScroll != null) return;
        var scrollObject = new GameObject("ItemScroll", typeof(RectTransform), typeof(ScrollRect));
        scrollObject.transform.SetParent(card, false);
        itemScroll = scrollObject.GetComponent<ScrollRect>();
        itemScroll.horizontal = false;
        itemScroll.vertical = true;
        itemScroll.movementType = ScrollRect.MovementType.Clamped;
        itemScroll.scrollSensitivity = 48f;

        var viewportObject = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        viewportObject.transform.SetParent(scrollObject.transform, false);
        itemScroll.viewport = (RectTransform)viewportObject.transform;
        Region(itemScroll.viewport, 0f, 0f, 1f, 1f);
        itemScroll.viewport.offsetMax = new Vector2(-18f, 0f);
        var viewportImage = viewportObject.GetComponent<Image>();
        viewportImage.color = Color.clear;
        viewportImage.raycastTarget = true;

        var contentObject = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
        contentObject.transform.SetParent(viewportObject.transform, false);
        itemScroll.content = (RectTransform)contentObject.transform;
        itemScroll.content.anchorMin = new Vector2(0f, 1f);
        itemScroll.content.anchorMax = Vector2.one;
        itemScroll.content.pivot = new Vector2(0.5f, 1f);
        itemScroll.content.anchoredPosition = Vector2.zero;
        itemScroll.content.sizeDelta = Vector2.zero;
        itemGrid = contentObject.GetComponent<GridLayoutGroup>();
        itemGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        itemGrid.constraintCount = 2;
        itemGrid.spacing = new Vector2(12f, 12f);
        itemGrid.padding = new RectOffset(8, 8, 8, 8);
        itemGrid.childAlignment = TextAnchor.UpperLeft;
        var fitter = contentObject.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        foreach (var entry in entries)
        {
            entry.transform.SetParent(contentObject.transform, false);
        }

        var railObject = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        railObject.transform.SetParent(scrollObject.transform, false);
        var rail = (RectTransform)railObject.transform;
        rail.anchorMin = new Vector2(1f, 0f);
        rail.anchorMax = Vector2.one;
        rail.pivot = new Vector2(1f, 0.5f);
        rail.offsetMin = new Vector2(-10f, 4f);
        rail.offsetMax = new Vector2(0f, -4f);
        railObject.GetComponent<Image>().color = BeachShopPresentation.Stock;
        var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handle.transform.SetParent(rail, false);
        Region(handle.transform, 0f, 0f, 1f, 1f);
        var handleImage = handle.GetComponent<Image>();
        handleImage.color = BeachShopPresentation.Sea;
        itemScroll.verticalScrollbar = railObject.GetComponent<Scrollbar>();
        itemScroll.verticalScrollbar.handleRect = (RectTransform)handle.transform;
        itemScroll.verticalScrollbar.targetGraphic = handleImage;
        itemScroll.verticalScrollbar.direction = Scrollbar.Direction.BottomToTop;
        itemScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    private static void Region(Transform rect, float x, float y, float x1, float y1)
    {
        if (rect != null)
        {
            BeachUILayout.Region((RectTransform)rect, new Vector2(x, y), new Vector2(x1, y1));
        }
    }

    private void LayoutClaim(bool contract) => Region(coinPurchase.transform, 0.641f, contract ? 0.108f : 0.208f, 0.801f, contract ? 0.186f : 0.286f);
}
