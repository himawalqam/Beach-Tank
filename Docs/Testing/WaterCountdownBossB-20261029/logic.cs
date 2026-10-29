if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode only.");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
System.Action<object, string, object> set = (owner, name, value) => owner.GetType().GetField(name, flags).SetValue(owner, value);
var report = new System.Collections.Generic.List<string>();
int failed = 0;
System.Action<bool, string> check = (ok, message) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + message);
    if (!ok) failed++;
};
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
UnityEngine.AI.NavMeshData navData = null;
UnityEngine.AI.NavMeshDataInstance nav = default(UnityEngine.AI.NavMeshDataInstance);
try
{
    var root = new GameObject("Isolated B and task prompt checks");
    var avatar = new GameObject("Player");
    avatar.transform.SetParent(root.transform, false);
    avatar.transform.position = new Vector3(12000f, 0f, 12000f);
    var health = avatar.AddComponent<Health>();
    health.SetEncounterMaxHealth(100f);
    var combat = avatar.AddComponent<PlayerCombat>();
    combat.enabled = false;
    var ammo = (WeaponAmmo)typeof(PlayerCombat).GetField("ammo", flags).GetValue(combat);
    var enemies = root.AddComponent<EnemyDirector>();
    enemies.enabled = false;
    var bossObject = new GameObject("Fourth boss");
    bossObject.transform.SetParent(root.transform, false);
    var hp = bossObject.AddComponent<Health>();
    var boss = bossObject.AddComponent<BeachBossController>();
    boss.enabled = false;
    boss.Configure(1, avatar.transform, null, enemies, 4);
    typeof(EnemyDirector).GetProperty("ActiveBoss").SetValue(enemies, boss);
    check(hp.MaxHealth == 1290f, "B retains the fourth boss's 1290 health");
    check(Mathf.Abs(boss.DamageFactorFrom(avatar.transform.position) - 0.4f) < 0.001f, "closed armor allows 40 percent of incoming damage");
    hp.TakeDamage(hp.MaxHealth * 0.25f);
    check(boss.ArmorStunned && boss.DamageFactorFrom(avatar.transform.position) == 1f, "real health threshold opens full-damage stun");
    typeof(BeachBossController).GetMethod("TickArmorStun", flags).Invoke(boss, new object[] { 3.1f });
    check(boss.ArmorStunned, "stun remains open beyond the old three-second window");
    typeof(BeachBossController).GetMethod("TickArmorStun", flags).Invoke(boss, new object[] { 1f });
    check(!boss.ArmorStunned && Mathf.Abs(boss.DamageFactorFrom(avatar.transform.position) - 0.4f) < 0.001f,
        "armor returns after the new four-second window");

    var sources = new System.Collections.Generic.List<UnityEngine.AI.NavMeshBuildSource>();
    sources.Add(new UnityEngine.AI.NavMeshBuildSource {
        shape = UnityEngine.AI.NavMeshBuildSourceShape.Box,
        transform = Matrix4x4.TRS(avatar.transform.position + Vector3.down * 0.2f, Quaternion.identity, Vector3.one),
        size = new Vector3(60f, 0.2f, 60f)
    });
    navData = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(UnityEngine.AI.NavMesh.GetSettingsByID(0), sources,
        new Bounds(avatar.transform.position, new Vector3(65f, 10f, 65f)), Vector3.zero, Quaternion.identity);
    nav = UnityEngine.AI.NavMesh.AddNavMeshData(navData);
    var mission = root.AddComponent<BeachChapterMission>();
    mission.enabled = false;
    set(mission, "player", avatar.transform);
    set(mission, "playerHealth", health);
    set(mission, "combat", combat);
    set(mission, "enemies", enemies);
    set(mission, "chapter", BeachChapterCatalog.Get(4));
    set(mission, "stageWave", 3);
    set(mission, "missionRoot", root);
    var props = (System.Collections.Generic.List<BeachInteractiveProp>)typeof(BeachChapterMission).GetField("props", flags).GetValue(mission);
    var tick = typeof(BeachChapterMission).GetMethod("TickBossSupplies", flags);
    foreach (var row in new[] {
        new[] { 0, 968, 180, 0 }, new[] { 0, 904, 180, 0 }, new[] { 0, 903, 180, 1 }, new[] { 0, 1225, 60, 1 },
        new[] { 0, 1225, 61, 0 }, new[] { 1, 658, 0, 1 }, new[] { 1, 645, 180, 2 }, new[] { 2, 300, 0, 2 }
    })
    {
        foreach (var prop in props)
        {
            if (prop != null) UnityEngine.Object.DestroyImmediate(prop.gameObject);
        }
        props.Clear();
        boss.Configure(1, avatar.transform, null, enemies, 4);
        hp.TakeDamage(hp.MaxHealth - row[1]);
        ammo.Reset(30, 0);
        combat.RestoreAmmo(Mathf.Min(30, row[2]), Mathf.Max(0, row[2] - 30));
        set(mission, "bossAmmoSpawned", row[0]);
        set(mission, "nextBossAmmoAttempt", 0f);
        tick.Invoke(mission, null);
        check(mission.BossAmmoSpawned == row[3], "supply count " + row[0] + ", health " + row[1] + ", ammo " + row[2] + " => " + row[3]);
    }

    set(mission, "active", true);
    set(mission, "stage", new BeachStageDefinition(BeachMissionType.Secure, "test", seconds: 9f));
    set(mission, "missionType", BeachMissionType.Secure);
    set(mission, "objectiveGoal", 2);
    set(mission, "zoneClock", 3f);
    set(mission, "contested", false);
    check(mission.Prompt.Action == mission.Wait.BlockedBy, "task bar explains why a capture clock is paused");
    set(mission, "repairActive", true);
    set(mission, "repairClock", 1f);
    check(mission.Prompt.Action.Contains("修复装置"), "task bar identifies the work whose countdown is shown");
    set(mission, "repairActive", false);
    set(mission, "stage", new BeachStageDefinition(BeachMissionType.Recover, "test", deadline: 120f));
    set(mission, "missionType", BeachMissionType.Recover);
    set(mission, "objectiveClock", 11f);
    check(mission.Prompt.Progress.Contains("限时") && !mission.Prompt.Progress.Contains("秒"), "deadline meaning stays in the task bar without repeating seconds");
    check(mission.Wait.Remaining == 109f, "three-digit countdown retains the real mission clock");
}
finally
{
    if (nav.valid) nav.Remove();
    if (navData != null) UnityEngine.Object.DestroyImmediate(navData);
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
}
System.IO.File.WriteAllLines("Docs/Testing/WaterCountdownBossB-20261029/logic-latest.txt", report.ToArray());
return new { checks = report.Count, failed, failures = report.FindAll(line => line.StartsWith("FAIL ", System.StringComparison.Ordinal)) };
