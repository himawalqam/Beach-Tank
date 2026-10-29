if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode only.");
var report = new System.Collections.Generic.List<string>();
int failed = 0;
System.Action<bool, string> check = (ok, name) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + name);
    if (!ok) failed++;
};
var choicesMethod = typeof(BeachBuildState).GetMethod("Choices");
System.Action<BeachBuildState, BeachBuild[], System.Random, BeachBuild[], int> roll = (build, targetCards, random, exclude, chapter) =>
{
    if (choicesMethod.GetParameters().Length == 4)
    {
        choicesMethod.Invoke(build, new object[] { targetCards, random, exclude, chapter });
    }
    else
    {
        build.Choices(targetCards, random, exclude);
    }
};
var state = new BeachBuildState();
var cards = new BeachBuild[3];
bool guaranteed = true;
bool reroll = true;
bool distinct = true;
bool owned = true;
bool otherChapterRandom = false;
for (int seed = 0; seed < 256; seed++)
{
    state.Reset();
    roll(state, cards, new System.Random(seed), null, 4);
    guaranteed &= System.Array.IndexOf(cards, BeachBuild.EmergencySupply) >= 0;
    var old = (BeachBuild[])cards.Clone();
    roll(state, cards, new System.Random(seed + 500), old, 4);
    reroll &= System.Array.IndexOf(cards, BeachBuild.EmergencySupply) >= 0;
    distinct &= cards[0] != cards[1] && cards[0] != cards[2] && cards[1] != cards[2];
    state.Pick(BeachBuild.EmergencySupply);
    roll(state, cards, new System.Random(seed + 1000), null, 4);
    owned &= System.Array.IndexOf(cards, BeachBuild.EmergencySupply) < 0;
    state.Reset();
    roll(state, cards, new System.Random(seed), null, 3);
    otherChapterRandom |= System.Array.IndexOf(cards, BeachBuild.EmergencySupply) < 0;
}
check(guaranteed, "fourth-chapter three choices include the supply card across 256 seeds");
check(reroll && distinct, "fourth-chapter reroll retains supply and three distinct choices");
check(owned, "already-owned supply card is never offered again");
check(otherChapterRandom, "other chapters retain ordinary random choices");
int[] expectedFirst = { 140, 252, 43, 60, 72, 40 };
int[] expectedSecond = { 140, 224, 37, 53, 64, 40 };
for (int weapon = 0; weapon < 6; weapon++)
{
    int available = BeachWeaponCatalog.Get(weapon).Magazine * 2;
    int first = BeachChapterMission.BossAmmoAmount(0, weapon, 1290f, available);
    int second = BeachChapterMission.BossAmmoAmount(1, weapon, 1290f, available);
    check(first == expectedFirst[weapon], "weapon " + weapon + " first crate expected " + expectedFirst[weapon] + ", actual " + first);
    check(second == expectedSecond[weapon], "weapon " + weapon + " second crate expected " + expectedSecond[weapon] + ", actual " + second);
}
check(BeachChapterMission.BossAmmoAmount(0, 0, 1290f, 0) == 180, "zero-ammo rifle crate reduces 270 to180 instead of zero or one");
check(BeachChapterMission.BossAmmoAmount(0, 0, 1290f, 900) == 20, "minimum rifle crate reduces30 to20 without rounding back to a magazine");
check(BeachBossController.ClosedArmorFactor == 0.4f && BeachBossController.ArmorStunDuration == 4f, "Boss armor and stun retain the approved B settings");
var defeatMethod = typeof(BeachBuildCombat).GetMethod("RecordDefeat");
check(defeatMethod != null, "supply card has a death-event entry point for skill and secondary kills");
report.Add("Failed=" + failed);
System.IO.File.WriteAllLines("Docs/Testing/Chapter4Refraction-20261029/balance-latest.txt", report.ToArray());
return report;
