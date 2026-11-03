var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var fixtureType = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
int checks = 0;
Action<bool, string> check = (passed, message) =>
{
    if (!passed) throw new Exception(message);
    checks++;
};
Action<object, string> capture = (fixture, name) =>
{
    var camera = (Camera)fixtureType.GetField("Camera").GetValue(fixture);
    var target = (RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture, null);
    var previous = RenderTexture.active;
    var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
    try
    {
        camera.Render();
        RenderTexture.active = target;
        pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        pixels.Apply();
        System.IO.File.WriteAllBytes("Docs/Testing/ElectricDefeat-20261103/" + name + ".png", pixels.EncodeToPNG());
    }
    finally
    {
        RenderTexture.active = previous;
        UnityEngine.Object.DestroyImmediate(pixels);
    }
};
check(BeachWeaponCatalog.Cost(4) == 3 && BeachWeaponCatalog.CoinCost(4) == 0, "Electric catalog prices");
var bank = new BeachProgress(coins: 10000, crystals: 3);
check(bank.BuyWeapon(4), "Exactly 3 crystals buys electric weapon");
check(bank.Coins == 10000 && bank.Crystals == 0 && bank.OwnsWeapon(4) && bank.SelectedWeapon == 4, "Electric purchase spends only crystals and equips");
check(!bank.BuyWeapon(4) && bank.Coins == 10000 && bank.Crystals == 0, "No repeat payment");
foreach (int crystals in new[] { 0, 2, 3, 9 })
{
    var wallet = new BeachProgress(coins: 10000, crystals: crystals);
    check(!wallet.BuyWeapon(4, true), "Electric coin payment rejected");
    check(wallet.Coins == 10000 && wallet.Crystals == crystals && !wallet.OwnsWeapon(4), "Coin rejection preserves wallet");
    if (crystals < 3)
    {
        check(!wallet.BuyWeapon(4) && !wallet.OwnsWeapon(4) && wallet.Coins == 10000 && wallet.Crystals == crystals, "Insufficient crystals never spend coins");
    }
}
var owned = new BeachProgress(weapons: 17, crystals: 3);
check(owned.OwnsWeapon(4) && !owned.BuyWeapon(4) && owned.Crystals == 3, "Existing ownership retained");
for (int weapon = 1; weapon <= 3; weapon++)
{
    var coins = new BeachProgress(coins: 10000, crystals: 10);
    check(coins.BuyWeapon(weapon, true) && coins.Coins == 10000 - BeachWeaponCatalog.CoinCost(weapon) && coins.Crystals == 10, "Other weapon coin option preserved");
    var crystals = new BeachProgress(coins: 10000, crystals: 10);
    check(crystals.BuyWeapon(weapon) && crystals.Crystals == 10 - BeachWeaponCatalog.Cost(weapon) && crystals.Coins == 10000, "Other weapon crystal option preserved");
}
using (new BeachValidationStorageScope())
{
    var fixture = Activator.CreateInstance(fixtureType, new object[] { true });
    try
    {
        var root = (GameObject)fixtureType.GetField("Root").GetValue(fixture);
        var menu = root.GetComponent<BeachMainMenu>();
        typeof(BeachMainMenu).GetMethod("Start", flags).Invoke(menu, null);
        typeof(BeachMainMenu).GetField("progress", flags).SetValue(menu, new BeachProgress(coins: 10000, crystals: 3));
        menu.Profile.selectedCharacter = BeachCharacterCatalog.DefaultId;
        var shop = root.GetComponent<BeachShopUI>();
        typeof(BeachShopUI).GetMethod("Start", flags).Invoke(shop, null);
        shop.Open();
        var entries = (UnityEngine.UI.Button[])typeof(BeachShopUI).GetField("entries", flags).GetValue(shop);
        entries[4].onClick.Invoke();
        var coin = (UnityEngine.UI.Button)typeof(BeachShopUI).GetField("coinPurchase", flags).GetValue(shop);
        var crystal = (UnityEngine.UI.Button)typeof(BeachShopUI).GetField("crystalPurchase", flags).GetValue(shop);
        check(!coin.gameObject.activeSelf && crystal.gameObject.activeSelf && crystal.interactable, "Shop offers crystal payment only");
        var priceText = entries[4].GetComponentInChildren<TMPro.TextMeshProUGUI>().text;
        check(priceText.Contains("3 海晶") && !priceText.Contains("金币"), "Card price has no coin option");
        fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { 960, 540, new Rect(0, 0, 960, 540) });
        capture(fixture, "Shop-Electric-960x540");
        crystal.onClick.Invoke();
        check(menu.CrystalConfirmationOpen && menu.Progress.Crystals == 3, "Confirmation before payment");
        var confirmation = (BeachCrystalConfirmation)typeof(BeachMainMenu).GetField("crystalConfirmation", flags).GetValue(menu);
        confirmation.Close();
        check(!menu.Progress.OwnsWeapon(4) && menu.Progress.Crystals == 3, "Cancel never pays");
        crystal.onClick.Invoke();
        confirmation.Confirm();
        check(menu.Progress.OwnsWeapon(4) && menu.Progress.Crystals == 0 && menu.Progress.Coins == 10000, "Shop confirmed purchase spends exactly 3 crystals");
    }
    finally
    {
        ((IDisposable)fixture).Dispose();
    }
    foreach (var size in new[] { new Vector2Int(960, 540), new Vector2Int(1600, 900), new Vector2Int(1440, 1080), new Vector2Int(2400, 1080) })
    {
        fixture = Activator.CreateInstance(fixtureType, new object[] { false });
        try
        {
            var root = (GameObject)fixtureType.GetField("Root").GetValue(fixture);
            var view = root.GetComponent<BeachRunUI>();
            typeof(BeachRunUI).GetField("controller", flags).SetValue(view, null);
            var run = new BeachRunModel();
            run.Begin(13);
            run.Fail();
            fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { size.x, size.y, new Rect(24, 12, size.x - 48, size.y - 24) });
            foreach (var reason in new[] { "", "护送船只已被摧毁", "任务超时：接应船只尚未抵达安全区域，请先清除岸边敌人，再沿蓝色岸线护送船只并在受损时及时维修。" })
            {
                view.Show(run, new BeachProgress(coins: 10000), new BeachBuild[3]);
                if (reason.Length > 0) view.ShowMissionFailure(reason);
                fixtureType.GetMethod("Layout").Invoke(fixture, null);
                var detail = (TMPro.TextMeshProUGUI)typeof(BeachRunUI).GetField("resultDetail", flags).GetValue(view);
                detail.ForceMeshUpdate();
                check(detail.alignment == TMPro.TextAlignmentOptions.Center && !detail.isTextOverflowing, "Centered defeat without overflow " + size);
                foreach (var glyph in detail.textInfo.characterInfo)
                {
                    if (!glyph.isVisible) continue;
                    check(detail.rectTransform.rect.Contains(glyph.bottomLeft) && detail.rectTransform.rect.Contains(glyph.topRight), "Glyph inside text box " + size);
                }
                check(detail.rectTransform.anchorMin.y >= 0.33f && detail.rectTransform.anchorMax.y <= 0.83f, "Defeat stays in body above actions");
                if (reason == "护送船只已被摧毁") capture(fixture, "Defeat-" + size.x + "x" + size.y);
            }
            var victory = new BeachRunModel();
            victory.Begin(1);
            for (int wave = 1; wave <= 3; wave++)
            {
                victory.ClearWave();
                if (wave < 3) victory.CompleteBuild();
            }
            view.Show(victory, new BeachProgress(), new BeachBuild[3]);
            var victoryDetail = (TMPro.TextMeshProUGUI)typeof(BeachRunUI).GetField("resultDetail", flags).GetValue(view);
            check(victoryDetail.rectTransform.anchorMax.y == 0.49f, "Victory still reserves stars");
        }
        finally
        {
            ((IDisposable)fixture).Dispose();
        }
    }
}
string result = checks + " checks passed; crystal purchase, rejected coins, insufficient funds, existing ownership, other weapons, shop confirmation/cancellation and defeat typography at four aspect ratios. Edit Mode only.";
System.IO.File.WriteAllText("Docs/Testing/ElectricDefeat-20261103/Validation.txt", result);
return result;
