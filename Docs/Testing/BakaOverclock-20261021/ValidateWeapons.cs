// Execute as a method body in Unity MCP. Advances actual shot enumerators in Edit Mode.
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
{
    throw new System.InvalidOperationException("Edit Mode required");
}

var hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
    UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
    UnityEditor.SceneManagement.NewSceneMode.Additive
);
var random = UnityEngine.Random.state;
var cursor = Cursor.lockState;
bool visible = Cursor.visible;
bool simulation = Input.simulateMouseWithTouches;
int checks = 0;
System.Action<bool, string> check = (ok, label) =>
{
    if (!ok) throw new System.InvalidOperationException(label);
    checks++;
};
try
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
    var actor = new GameObject("Weapon free-ammo fixture");
    actor.transform.position = new Vector3(30000, 1000, 30000);
    var hp = actor.AddComponent<Health>();
    hp.ResetHealth();
    var input = actor.AddComponent<PlayerInputRouter>();
    typeof(PlayerInputRouter).GetMethod("Awake", hidden).Invoke(input, null);
    input.SetGameplayEnabled(true);
    Cursor.lockState = CursorLockMode.None;
    input.SetFire(true);
    input.Sample();
    var combat = actor.AddComponent<PlayerCombat>();
    typeof(PlayerCombat).GetMethod("Awake", hidden).Invoke(combat, null);
    combat.BindInput(input);
    var muzzle = new GameObject("Muzzle").transform;
    muzzle.SetParent(actor.transform, false);
    muzzle.localPosition = Vector3.up;
    typeof(PlayerCombat).GetField("firePoint", hidden).SetValue(combat, muzzle);
    var camera = new GameObject("Aiming camera").AddComponent<Camera>();
    camera.transform.position = muzzle.position + Vector3.back * 2;
    typeof(PlayerCombat).GetField("aimCamera", hidden).SetValue(combat, camera);
    var target = GameObject.CreatePrimitive(PrimitiveType.Cube);
    target.transform.position = muzzle.position + Vector3.forward * 8;
    target.transform.localScale = new Vector3(5, 5, 1);
    var targetHealth = target.AddComponent<Health>();
    targetHealth.SetEncounterMaxHealth(10000);
    Physics.SyncTransforms();
    System.Action<FireMode, int> fire = (mode, rounds) =>
    {
        typeof(PlayerCombat).GetField("currentFireMode", hidden).SetValue(combat, mode);
        var routine = (System.Collections.IEnumerator)typeof(PlayerCombat).GetMethod("FireHitscanRoutine", hidden).Invoke(combat, new object[] { rounds, 0f });
        int limit = 100;
        while (routine.MoveNext() && --limit > 0)
        {
        }

        check(limit > 0, "Shot enumerator completes");
    };
    var run = new BeachRunModel();
    run.Begin(1);
    for (int weapon = 0; weapon < 5; weapon++)
    {
        combat.ConfigureAdventure(weapon, 1);
        combat.ApplyRunStats(run, 0);
        foreach (FireMode mode in new[] { FireMode.Single, FireMode.Burst, FireMode.Auto })
        {
            string tag = "weapon=" + weapon + " mode=" + mode;
            combat.ClearCharacterSkills();
            combat.RestoreAmmo(6, 40);
            targetHealth.ResetHealth();
            int shots = combat.ShotsFired;
            fire(mode, 3);
            float finiteDamage = targetHealth.MaxHealth - targetHealth.CurrentHealth;
            check(
                combat.ShotsFired == shots + 3 && combat.CurrentAmmo == 3 && combat.ReserveAmmo == 40 && finiteDamage > 0,
                "Finite baseline: " + tag
            );
            combat.Overclock(8, true);
            combat.RestoreAmmo(6, 40);
            targetHealth.ResetHealth();
            shots = combat.ShotsFired;
            fire(mode, 3);
            check(
                combat.ShotsFired == shots + 3 && combat.CurrentAmmo == 6 && combat.ReserveAmmo == 40,
                "Free shots preserve inventory: " + tag
            );
            check(
                Mathf.Abs(targetHealth.MaxHealth - targetHealth.CurrentHealth - finiteDamage) < 0.05f,
                "Free shots preserve actual damage: " + tag
            );
            combat.RestoreAmmo(0, 0);
            targetHealth.ResetHealth();
            shots = combat.ShotsFired;
            fire(mode, 3);
            check(
                combat.ShotsFired == shots + 3 && combat.TotalAmmo == 0 && targetHealth.CurrentHealth < targetHealth.MaxHealth,
                "Empty free weapon damages target: " + tag
            );
            typeof(PlayerCombat).GetField("overclockUntil", hidden).SetValue(combat, Time.time - 1);
            shots = combat.ShotsFired;
            fire(mode, 1);
            check(combat.ShotsFired == shots && combat.TotalAmmo == 0, "Expired empty weapon stops: " + tag);
        }
    }

    combat.Overclock(8, true);
    combat.RestoreAmmo(0, 0);
    typeof(PlayerCombat).GetField("currentFireMode", hidden).SetValue(combat, FireMode.Auto);
    int beforeYield = combat.ShotsFired;
    var zeroInterval = (System.Collections.IEnumerator)typeof(PlayerCombat).GetMethod("FireHitscanRoutine", hidden).Invoke(combat, new object[] { 20, 0f });
    bool yielded = zeroInterval.MoveNext();
    check(yielded && combat.ShotsFired == beforeYield + 1, "Automatic fire yields after one shot even with a zero interval");
    BeachProgress decoded;
    bool future;
    bool decodedOld = BeachSaveRepository.Decode(BeachEconomyValidation.LegacyWallet(5, 91, 3, 15, 3, 4095), out decoded, out future);
    return checks + " real shot/physics checks passed across five Baka-compatible weapons and Single/Burst/Auto enumerators.\n" + "Existing economy assertion diagnostic: decoded=" + decodedOld + ", selected=" + decoded.SelectedWeapon + ", characterMask=" + decoded.CharacterMask + ", weaponMask=" + decoded.WeaponMask + " (legacy test expects15; owned IronGuard now grants bit32).";
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
    UnityEngine.Random.state = random;
    Cursor.lockState = cursor;
    Cursor.visible = visible;
    Input.simulateMouseWithTouches = simulation;
}
