// Execute with the existing Unity execute_code tool in Edit Mode. No scene/save changes.
var report = new System.Collections.Generic.List<string>();
int checks = 0;
System.Action<bool, string> check = (ok, label) =>
{
    checks++;
    if (!ok) throw new System.Exception("FAIL " + label);
    report.Add("PASS " + label);
};
var applied = typeof(Health).GetEvent("DamageApplied", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
check(applied != null, "Health publishes actual HP loss for every damage path");
var root = new UnityEngine.GameObject("Isolated damage health validation");
var hp = root.AddComponent<Health>();
int received = 0;
float loss = -1f;
bool appliedBeforeCallbacks = false;
System.Action<Health, float> listener = (target, amount) =>
{
    if (target != hp) return;
    received++;
    loss = amount;
    appliedBeforeCallbacks = true;
};
applied.AddEventHandler(null, listener);
try
{
    hp.SetEncounterMaxHealth(100f);
    hp.TakeDamage(30f);
    check(received == 1 && loss == 30f && hp.CurrentHealth == 70f, "ordinary hit reports only the HP actually removed");
    hp.ResetHealth();
    hp.GiveShield(25f, 100f);
    hp.TakeDamage(20f);
    check(received == 1 && hp.CurrentHealth == 100f && hp.Shield == 5f, "fully absorbed shield hit publishes no loss");
    hp.TakeDamage(12f);
    check(received == 2 && loss == 7f && hp.CurrentHealth == 93f, "partial shield reports the seven HP remainder");

    hp.ResetHealth();
    hp.ReduceDamage(0.4f, 100f);
    hp.SetMissionDamageScale(() => 0.5f);
    hp.TakeDamage(25f);
    check(received == 3 && loss == 5f && hp.CurrentHealth == 95f, "mission and armor mitigation apply before actual-loss publication");
    hp.SetMissionDamageScale(null);
    hp.ResetHealth();
    hp.TakeDamage(0.375f);
    check(received == 4 && loss == 0.375f && hp.CurrentHealth == 99.625f, "fractional HP loss is preserved");

    int before = received;
    hp.SetStageSafe(true);
    hp.TakeDamage(10f);
    hp.SetStageSafe(false);
    hp.SetMissionDamageGate(() => false);
    hp.TakeDamage(10f);
    hp.SetMissionDamageGate(null);
    hp.Protect(100f);
    hp.TakeDamage(10f);
    hp.ResetHealth();
    foreach (float invalid in new[] { -1f, 0f, float.NaN, float.PositiveInfinity, float.NegativeInfinity }) hp.TakeDamage(invalid);
    check(received == before && hp.CurrentHealth == 100f, "safe, mission-gated, protected and invalid hits publish nothing");
    hp.RestoreChapterHealth(100f, 7f);
    hp.Heal(3f);
    hp.RestoreChapterHealth(100f, 7f);
    check(received == before, "heal, reset and chapter restoration are never damage events");

    appliedBeforeCallbacks = false;
    bool publishedBeforeHit = false;
    bool publishedBeforeHealth = false;
    bool publishedBeforeDeath = false;
    hp.OnTakeDamageEvent += amount => publishedBeforeHit = appliedBeforeCallbacks;
    hp.OnHealthChanged += fraction => publishedBeforeHealth = appliedBeforeCallbacks;
    hp.OnDeath += () => { publishedBeforeDeath = appliedBeforeCallbacks && root.activeSelf; root.SetActive(false); };
    hp.TakeDamage(1000f);
    check(received == before + 1 && loss == 7f && hp.CurrentHealth == 0f, "lethal overkill reports seven remaining HP, never raw attack damage");
    check(publishedBeforeHit && publishedBeforeHealth && publishedBeforeDeath && !root.activeSelf, "loss event is delivered before hit, health and disabling death listeners");
    hp.TakeDamage(1f);
    check(received == before + 1, "dead targets cannot publish duplicate damage");
    return "PASS damage health: " + checks + " checks\n" + string.Join("\n", report);
}
finally
{
    applied.RemoveEventHandler(null, listener);
    UnityEngine.Object.DestroyImmediate(root);
}
