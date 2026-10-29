if (EditorApplication.isPlayingOrWillChangePlaymode)
{
    throw new System.InvalidOperationException("Edit Mode only; this fixture does not spawn runtime ammo pickups.");
}

var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
System.Action<object, string, object> set = (owner, field, value) => owner.GetType().GetField(field, flags).SetValue(owner, value);
var counter = typeof(BeachBuildCombat).GetField("kills", flags);
var notify = typeof(BeachEnemyReward).GetMethod("Defeated", flags);
var registry = (System.Collections.Generic.List<EnemyAI>)typeof(EnemyAI).GetField("activeEnemies",
    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
var temporaryEnemies = new System.Collections.Generic.List<EnemyAI>();
var report = new System.Collections.Generic.List<string>();
int failed = 0;
System.Action<bool, string> check = (ok, message) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + message);
    if (!ok)
    {
        failed++;
    }
};
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
    UnityEditor.SceneManagement.NewSceneMode.Additive);
UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
float originalTimeScale = Time.timeScale;
try
{
    // Inactive, disabled fixture components avoid scene startup and real profile initialization.
    var root = new GameObject("Death reward integration fixture");
    root.SetActive(false);
    root.transform.position = new Vector3(35000f, 0f, 35000f);
    var owner = root.AddComponent<BeachRunController>();
    owner.enabled = false;
    owner.Run.Begin(4);
    var player = new GameObject("Player");
    player.transform.SetParent(root.transform, false);
    var health = player.AddComponent<Health>();
    health.SetEncounterMaxHealth(100f);
    var combat = player.AddComponent<PlayerCombat>();
    combat.enabled = false;
    var ammo = (WeaponAmmo)typeof(PlayerCombat).GetField("ammo", flags).GetValue(combat);
    ammo.Reset(30, 100);
    var effects = player.AddComponent<BeachBuildCombat>();
    effects.enabled = false;
    effects.Bind(owner.Build, combat, health);
    var adventure = root.AddComponent<BeachAdventure>();
    adventure.enabled = false;
    set(adventure, "owner", owner);
    set(adventure, "health", health);
    set(adventure, "combat", combat);
    set(adventure, "buildCombat", effects);
    // Keep XP at its cap so these domain tests need no HUD, player movement, save or level-up setup.
    adventure.Model.Restore(15, 0);
    System.Func<int> kills = () => (int)counter.GetValue(effects);
    int ordinal = 0;
    System.Func<string, Vector3, Health> enemy = (name, localPosition) =>
    {
        var target = new GameObject(name + " " + ordinal++);
        target.transform.SetParent(root.transform, false);
        target.transform.localPosition = localPosition;
        var hp = target.AddComponent<Health>();
        hp.SetEncounterMaxHealth(5f);
        var ai = target.AddComponent<EnemyAI>();
        ai.enabled = false;
        registry.Add(ai);
        temporaryEnemies.Add(ai);
        var reward = target.AddComponent<BeachEnemyReward>();
        reward.Configure(adventure, false);
        return hp;
    };
    System.Func<string, Health> isolated = name => enemy(name, new Vector3(ordinal * 10f, 0f, 0f));

    var beforeA = isolated("Before choosing supply");
    var beforeB = isolated("Second kill before choosing supply");
    beforeA.TakeDamage(10f);
    beforeB.TakeDamage(10f);
    check(adventure.Model.Kills == 2 && kills() == 0, "pre-card deaths award normal progression without banking supply kills");
    check(owner.Build.Pick(BeachBuild.EmergencySupply), "existing supply card is selected normally");

    var primary = isolated("Primary weapon death");
    int reserveBefore = combat.ReserveAmmo;
    primary.TakeDamage(10f);
    effects.Hit(primary, 10f, true);
    var primaryReward = primary.GetComponent<BeachEnemyReward>();
    check(primary.IsDead && primaryReward.PaidOrSuppressed && kills() == 1 && adventure.Model.Kills == 3,
        "real primary death plus direct-hit callback counts exactly once after card selection");
    check(combat.ReserveAmmo == reserveBefore + 2, "ordinary death still grants its original two-round reward");
    primary.TakeDamage(10f);
    notify.Invoke(primaryReward, null);
    check(kills() == 1 && adventure.Model.Kills == 3 && combat.ReserveAmmo == reserveBefore + 2,
        "repeated damage and duplicate death notification cannot pay or count twice");

    var skillTarget = isolated("Skill-style health death");
    skillTarget.TakeDamage(10f);
    check(kills() == 2 && adventure.Model.Kills == 4,
        "death without any weapon-hit callback advances the same supply counter");
    var blastTarget = isolated("Fish blast death");
    BeachBuildCombat.Explode(blastTarget.transform.position, 1f, 18f, false, BeachVfx.Cue.FishBlast);
    check(blastTarget.IsDead && kills() == 3 && adventure.Model.Kills == 5,
        "actual non-weapon blast death reaches the third-kill supply interval");
    check(UnityEngine.Object.FindObjectsOfType<BeachAmmoPickup>(true).Length == 0,
        "Edit Mode pickup guard remains active; this test does not claim a runtime box spawn");

    var suppressed = isolated("Removed or suppressed enemy");
    var suppressedReward = suppressed.GetComponent<BeachEnemyReward>();
    suppressedReward.Suppress();
    suppressed.TakeDamage(10f);
    notify.Invoke(suppressedReward, null);
    check(suppressedReward.PaidOrSuppressed && kills() == 3 && adventure.Model.Kills == 5,
        "suppressed enemy death and duplicate notification neither count nor reward");
    suppressed.ResetHealth();
    suppressedReward.Configure(adventure, false);
    suppressed.TakeDamage(10f);
    check(kills() == 4 && adventure.Model.Kills == 6,
        "a reused enemy life counts once after normal Configure rearming");

    health.TakeDamage(100f);
    var afterPlayerDeath = isolated("Enemy after player death");
    afterPlayerDeath.TakeDamage(10f);
    check(kills() == 4 && adventure.Model.Kills == 6, "dead-player gate blocks supply and progression rewards");
    health.Revive(100f, 0f);
    owner.Run.Pause();
    var whilePaused = isolated("Enemy outside active combat");
    whilePaused.TakeDamage(10f);
    check(kills() == 4 && adventure.Model.Kills == 6, "non-combat gate blocks supply and progression rewards");
    owner.Run.Resume();

    effects.ResetRun();
    check(kills() == 0 && owner.Build.Has(BeachBuild.EmergencySupply), "run reset clears the supply interval without changing the selected inventory");
    isolated("First kill after reset").TakeDamage(10f);
    isolated("Second kill after reset").TakeDamage(10f);
    check(kills() == 2, "new interval accumulates two deaths after reset");
    effects.ResetRun();
    isolated("First kill after second reset").TakeDamage(10f);
    check(kills() == 1, "partial prior interval cannot leak through another run reset");

    effects.ResetRun();
    owner.Build.Reset();
    owner.Build.Pick(BeachBuild.EmergencySupply);
    owner.Build.Pick(BeachBuild.PowderRounds);
    var powderPrimary = enemy("Powder primary", new Vector3(1000f, 0f, 0f));
    var powderSecondary = enemy("Powder secondary", new Vector3(1001f, 0f, 0f));
    int modelBefore = adventure.Model.Kills;
    powderPrimary.TakeDamage(10f);
    effects.Hit(powderPrimary, 10f, true);
    check(powderPrimary.IsDead && powderSecondary.IsDead && kills() == 2 && adventure.Model.Kills == modelBefore + 2,
        "actual primary kill proc and its powder secondary death each count once");
    notify.Invoke(powderPrimary.GetComponent<BeachEnemyReward>(), null);
    notify.Invoke(powderSecondary.GetComponent<BeachEnemyReward>(), null);
    check(kills() == 2 && adventure.Model.Kills == modelBefore + 2,
        "repeating both notifications cannot double-count secondary damage rewards");
}
finally
{
    foreach (var ai in temporaryEnemies)
    {
        registry.Remove(ai);
    }

    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
    if (original.IsValid() && original.isLoaded)
    {
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    }

    Time.timeScale = originalTimeScale;
}

System.IO.File.WriteAllLines("Docs/Testing/Chapter4Refraction-20261029/death-latest.txt", report.ToArray());
return new { checks = report.Count, failed = failed, lines = report.ToArray(), note = "Edit Mode death integration only; runtime pickup spawn/pickup remains untested." };
