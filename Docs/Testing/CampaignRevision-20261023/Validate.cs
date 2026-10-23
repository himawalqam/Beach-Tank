var failures = new List<string>();
int checks = 0;
Action<bool, string> check = (valid, message) =>
{
    checks++;
    if (!valid) failures.Add(message);
};
check(!Application.isPlaying, "Validation must stay in EditMode");
check(BeachEconomy.AmmoCost == 150, "Ammo costs 150 coins");
check(BeachEconomy.HealingCost == 24, "Healing costs 24 coins");
check(BeachEconomy.WaterRecoveryCost == 54, "Water recovery costs 54 coins");
check(BeachEconomy.BoatRepairCost == 45, "Boat repair costs 45 coins");
for (int i = 0; i < BeachProgress.MaxMastery; i++)
{
    check(BeachEconomy.MasteryCost(i) == (i + 1) * 150, "Mastery price " + i);
}
var masteryWallet = new BeachProgress(coins: 900);
check(masteryWallet.BuyMastery() && masteryWallet.Coins == 750, "First mastery payment");
check(masteryWallet.BuyMastery() && masteryWallet.Coins == 450, "Second mastery payment");
check(masteryWallet.BuyMastery() && masteryWallet.Coins == 0, "Third mastery payment");
int[] weaponCoins = { 0, 450, 750, 600, 1800, 0 };
for (int i = 0; i < weaponCoins.Length; i++)
{
    check(BeachWeaponCatalog.CoinCost(i) == weaponCoins[i], "Weapon price " + i);
    if (weaponCoins[i] == 0) continue;
    var wallet = new BeachProgress(coins: weaponCoins[i] - 1);
    check(!wallet.BuyWeapon(i, true), "Insufficient weapon payment " + i);
    wallet.AddCoins(1);
    check(wallet.BuyWeapon(i, true) && wallet.Coins == 0, "Exact weapon payment " + i);
}
int[] equipmentCoins = { 225, 225, 0, 0, 240, 180, 0, 150, 180, 0 };
for (int i = 0; i < equipmentCoins.Length; i++)
{
    check(BeachLoadoutCatalog.Get(i).Coins == equipmentCoins[i], "Equipment price " + i);
    if (equipmentCoins[i] == 0) continue;
    var wallet = new BeachProgress(coins: equipmentCoins[i] - 1, weapons: 31);
    check(!wallet.BuyEquipment(i), "Insufficient equipment payment " + i);
    wallet.AddCoins(1);
    check(wallet.BuyEquipment(i) && wallet.Coins == 0, "Exact equipment payment " + i);
}
foreach (BeachBuild card in Enum.GetValues(typeof(BeachBuild)))
{
    int expected = card == BeachBuild.Recovery ? 0 : card == BeachBuild.ElectricEel || card == BeachBuild.PowderRounds || card == BeachBuild.PiercingRounds ? 30 : card == BeachBuild.TacticalReload || card == BeachBuild.ShoreHunter || card == BeachBuild.HuntingInstinct || card == BeachBuild.LastStand ? 23 : 15;
    check(BeachEconomy.BuildCost(card) == expected, "Build price " + card);
}
check(BeachEconomy.EnergyCrystalCost == 1 && BeachEconomy.ReviveCrystalCost == 2, "Crystal supplies unchanged");
check(BeachWeaponCatalog.Cost(1) == 2 && BeachWeaponCatalog.Cost(2) == 4 && BeachWeaponCatalog.Cost(3) == 3, "Crystal weapons unchanged");
check(BeachEconomy.CoinPrice(0) == 0 && BeachEconomy.CoinPrice(15) == 23, "Free entries remain free and fractional coin prices round up");
for (int wave = 1; wave <= 3; wave++)
{
    check(!BeachThreatPlan.Create(4, wave).Contains(BeachEnemyKind.Shield), "No chapter four shield guards " + wave);
}
foreach (int first in new[] { 0, 1 })
{
    var operation = new BeachOperationState(BeachOperationKind.TowerChoice);
    check(operation.DestroyFacility(first), "First local facility can be destroyed " + first);
    check(first == 0 ? operation.LocalArtilleryStopped : operation.LocalGridReinforcementsStopped, "Corresponding threat disabled " + first);
    check(!operation.Complete, "Local facility leaves main-grid objective active");
    check(operation.DestroyFacility(1 - first), "Second local facility can be destroyed");
    check(operation.LocalArtilleryStopped && operation.LocalGridReinforcementsStopped, "Both threats disabled");
    check(!operation.DestroyFacility(first), "Repeated facility destruction rejected");
    check(operation.DisableMainGrid(first) && operation.Complete, "Existing main-grid objective still completes");
}
return new { checks, passed = checks - failures.Count, failures };
