// MCP execute_code method body. Edit Mode only; no project assets or player storage are written.
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
{
    throw new System.InvalidOperationException("Edit Mode required");
}

var log = new System.Collections.Generic.List<string>();
int passed = 0;
int failed = 0;
System.Action<bool, string> check = (ok, label) =>
{
    log.Add((ok ? "PASS " : "FAIL ") + label);
    if (ok)
    {
        passed++;
    }
    else
    {
        failed++;
    }
};
var hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var random = UnityEngine.Random.state;
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
GameObject actor = null;
try
{
    actor = new GameObject("Baka ammunition fixture");
    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(actor, scene);
    var hp = actor.AddComponent<Health>();
    hp.ResetHealth();
    var combat = actor.AddComponent<PlayerCombat>();
    typeof(PlayerCombat).GetMethod("Awake", hidden).Invoke(combat, null);
    var runtime = actor.AddComponent<BeachCharacterSkillRuntime>();
    System.Action<string> configure = id =>
    {
        var method = typeof(BeachCharacterSkillRuntime).GetMethod(
            "Configure",
            new[] { typeof(PlayerCombat), typeof(Health), typeof(BeachCharacterAbilities.Definition) });
        if (method != null)
        {
            method.Invoke(runtime, new object[] { combat, hp, BeachCharacterAbilities.Get(id) });
        }
        else
        {
            runtime.Configure(combat, hp);
        }
    };
    System.Action<int> shoot = rounds =>
    {
        typeof(PlayerCombat).GetField("currentFireMode", hidden).SetValue(combat, FireMode.Single);
        var routine = (System.Collections.IEnumerator)typeof(PlayerCombat).GetMethod("FireHitscanRoutine", hidden).Invoke(combat, new object[] { rounds, 0f });
        int limit = 100;
        while (routine.MoveNext() && --limit > 0)
        {
        }

        if (limit <= 0) throw new System.InvalidOperationException("Unexpected asynchronous wait in zero-interval fixture");
    };
    configure("baka");
    combat.RestoreAmmo(7, 60);
    check(runtime.TryActivate(BeachCharacterSkill.Overclock), "Baka activates existing Overclock entry");
    check(
        combat.OverclockRemaining > 7.9f && Mathf.Approximately(combat.SkillIntervalFactor, 1f / 1.35f),
        "Duration and cadence remain unchanged"
    );
    int before = combat.ShotsFired;
    shoot(20);
    check(
        combat.ShotsFired == before + 20 && combat.CurrentAmmo == 7 && combat.ReserveAmmo == 60,
        "Overclock fires past magazine size without spending rounds"
    );
    combat.RestoreAmmo(0, 0);
    before = combat.ShotsFired;
    shoot(3);
    check(combat.ShotsFired == before + 3 && combat.TotalAmmo == 0, "Empty magazine and reserve can fire during Overclock");
    combat.RestoreAmmo(7, 60);
    check(!combat.CanReload, "Manual and automatic reload are unavailable during Overclock");
    check(
        combat.TacticalReload() == 0 && combat.CurrentAmmo == 7 && combat.ReserveAmmo == 60,
        "Tactical reload cannot transfer rounds during Overclock"
    );
    typeof(PlayerCombat).GetField("<IsReloading>k__BackingField", hidden).SetValue(combat, true);
    runtime.TryActivate(BeachCharacterSkill.Overclock);
    check(!combat.IsReloading, "Activating Overclock cancels an in-progress reload");
    combat.CancelActions();
    combat.RestoreAmmo(7, 60);
    combat.ClearCharacterSkills();
    before = combat.ShotsFired;
    shoot(1);
    check(
        combat.ShotsFired == before + 1 && combat.CurrentAmmo == 6 && combat.ReserveAmmo == 60,
        "Clearing skill restores ordinary finite ammunition"
    );
    runtime.TryActivate(BeachCharacterSkill.Overclock);
    typeof(PlayerCombat).GetField("overclockUntil", hidden).SetValue(combat, Time.time - 1f);
    combat.RestoreAmmo(7, 60);
    before = combat.ShotsFired;
    shoot(1);
    check(
        combat.ShotsFired == before + 1 && combat.CurrentAmmo == 6 && combat.CanReload,
        "Expiry restores finite shots and reload eligibility without a refill"
    );
    combat.RestoreAmmo(0, 0);
    before = combat.ShotsFired;
    shoot(1);
    check(combat.ShotsFired == before, "Empty weapon stops firing after expiry");
    configure("tide");
    combat.RestoreAmmo(7, 60);
    runtime.TryActivate(BeachCharacterSkill.Overclock);
    before = combat.ShotsFired;
    shoot(1);
    check(combat.ShotsFired == before + 1 && combat.CurrentAmmo == 6, "Legacy non-Baka Overclock remains finite");
    var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
    int bakaIndex = System.Array.IndexOf(catalog.characters, catalog.Find("baka"));
    check(
        bakaIndex >= 0 && BeachEconomy.CharacterUsesCrystals(bakaIndex) && BeachEconomy.CharacterCost(bakaIndex) == 5,
        "Baka costs exactly five sea crystals at its actual catalog slot"
    );
    int[] expectedPrices = { 0, 0, 0, 2, 15, 0, 5, 5, 6, 8, 9, 11 };
    bool otherPricesUnchanged = catalog.characters.Length == expectedPrices.Length;
    for (int i = 0; i < catalog.characters.Length && i < expectedPrices.Length; i++)
    {
        if (i != bakaIndex && BeachEconomy.CharacterCost(i) != expectedPrices[i])
        {
            otherPricesUnchanged = false;
        }
    }

    check(otherPricesUnchanged, "Every other character price is unchanged");
    check(
        BeachCharacterAbilities.Get("baka").Detail.Contains("不耗弹") && BeachCharacterAbilities.CardSummary("baka").Contains("不耗弹"),
        "Ability and collection summaries describe free ammunition"
    );
    configure("baka");
    combat.ClearCharacterSkills();
    combat.RestoreAmmo(7, 60);
    var panel = new GameObject("ammo HUD", typeof(RectTransform));
    panel.transform.SetParent(actor.transform, false);
    var labelObject = new GameObject("AmmoValue", typeof(RectTransform));
    labelObject.transform.SetParent(panel.transform, false);
    var label = labelObject.AddComponent<TMPro.TextMeshProUGUI>();
    var hud = panel.AddComponent<CombatHUD>();
    hud.BindPlayer(combat);
    typeof(CombatHUD).GetField("ammoLabel", hidden).SetValue(hud, label);
    var refresh = typeof(CombatHUD).GetMethod("UpdateAmmoLabel", hidden);
    refresh.Invoke(hud, new object[] { true });
    string ordinary = label.text;
    runtime.TryActivate(BeachCharacterSkill.Overclock);
    refresh.Invoke(hud, new object[] { false });
    check(
        label.text.Contains("不耗弹") && label.text != ordinary,
        "HUD updates on free-ammo activation even when inventory values do not change"
    );
    combat.ClearCharacterSkills();
    refresh.Invoke(hud, new object[] { false });
    check(label.text == ordinary, "HUD restores finite display when free ammunition ends");
}
finally
{
    if (actor != null)
    {
        UnityEngine.Object.DestroyImmediate(actor);
    }

    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
    UnityEngine.Random.state = random;
}

return "passed=" + passed + " failed=" + failed + "\n" + string.Join("\n", log.ToArray());
