if (EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("EditMode only");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
Func<object, string, object> get = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
Action<object, string, object> set = (owner, name, value) =>
{
    var field = owner.GetType().GetField(name, flags);
    if (field != null) field.SetValue(owner, value);
    else owner.GetType().GetProperty(name, flags).SetValue(owner, value);
};
var failures = new List<string>();
var activeActors = (List<EnemyAI>)typeof(EnemyAI).GetField("activeEnemies", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
var addedActors = new List<EnemyAI>();
int checks = 0;
Action<bool, string> check = (valid, message) =>
{
    checks++;
    if (!valid) failures.Add(message);
};
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
var root = new GameObject("Campaign revision fixture");
UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
Func<string, GameObject> make = name =>
{
    var go = new GameObject(name);
    go.transform.SetParent(root.transform);
    return go;
};
Func<BeachEnemyKind, GameObject> actor = kind =>
{
    var go = make(kind.ToString());
    var ai = go.AddComponent<EnemyAI>();
    ai.enabled = false;
    go.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
    var hp = go.GetComponent<Health>();
    hp.SetEncounterMaxHealth(100f);
    var archetype = go.AddComponent<BeachEnemyArchetype>();
    archetype.enabled = false;
    set(archetype, "kind", kind);
    set(archetype, "ai", ai);
    set(archetype, "health", hp);
    return go;
};
try
{
    var player = make("Player");
    var playerHealth = player.AddComponent<Health>();
    playerHealth.SetEncounterMaxHealth(100f);
    var director = make("Director").AddComponent<EnemyDirector>();
    director.enabled = false;
    var shooter = actor(BeachEnemyKind.Shooter);
    var charge = actor(BeachEnemyKind.Charge);
    var healer = actor(BeachEnemyKind.Healer);
    var healerHabitat = healer.AddComponent<EnemyHabitat>();
    set(healerHabitat, "unlockChapter", 6);
    var prefabs = new GameObject[8];
    prefabs[0] = shooter;
    prefabs[1] = charge;
    prefabs[2] = healer;
    set(director, "tacticalEnemyPrefabs", prefabs);
    set(director, "enemyPrefabs", new[] { shooter });
    set(director, "playerTransform", player.transform);
    director.SetStage(4, 3);
    director.BeginEncounter(0, 0, 1);
    check(director.PendingCount == 3, "Boss opens with two guards queued");
    check(((BeachEnemyKind[])get(director, "threatPlan")).SequenceEqual(new[] { BeachEnemyKind.Shooter, BeachEnemyKind.Charge }), "Opening guards are shooter and charge");
    check(director.CanDeployPrefab(healer), "Chapter four boss permits healer despite chapter-six unlock");
    var bossObject = actor(BeachEnemyKind.Charge);
    var boss = bossObject.AddComponent<BeachBossController>();
    boss.enabled = false;
    var bossHealth = bossObject.GetComponent<Health>();
    bossHealth.SetEncounterMaxHealth(1000f);
    set(boss, "Health", bossHealth);
    set(boss, "EncounterChapter", 4);
    set(director, "ActiveBoss", boss);
    var owned = (List<GameObject>)get(director, "ownedEnemies");
    owned.AddRange(new[] { bossObject, shooter, charge });
    set(director, "currentEnemiesAlive", 3);
    set(director, "pendingBoss", false);
    set(director, "pendingLand", 0);
    set(director, "nextEncounterSpawn", float.PositiveInfinity);
    float start = Time.time;
    director.TickEncounter(start + 8f, 0.1f);
    check(director.PendingCount == 0, "No extra ordinary guards when both are alive");
    shooter.GetComponent<Health>().TakeDamage(1000f);
    director.TickEncounter(start + 9f, 0.1f);
    check(director.PendingCount == 1 && ((BeachEnemyKind[])get(director, "threatPlan"))[0] == BeachEnemyKind.Shooter, "Dead shooter is replaced");
    director.TickEncounter(start + 10f, 0.1f);
    check(director.PendingCount == 1, "Pending replacement does not duplicate");
    set(director, "pendingLand", 0);
    shooter.GetComponent<Health>().ResetHealth();
    charge.GetComponent<Health>().TakeDamage(1000f);
    director.TickEncounter(start + 11f, 0.1f);
    check(director.PendingCount == 1 && ((BeachEnemyKind[])get(director, "threatPlan"))[0] == BeachEnemyKind.Charge, "Dead charge guard is replaced");
    set(director, "pendingLand", 0);
    charge.GetComponent<Health>().ResetHealth();
    director.TickEncounter(start + 21f, 0.1f);
    check(director.PendingCount == 0, "No early healer");
    director.TickEncounter(start + 22f, 0.1f);
    check(director.PendingCount == 1 && ((BeachEnemyKind[])get(director, "threatPlan"))[0] == BeachEnemyKind.Healer, "Healer scheduled after 22 seconds");
    owned.Add(healer);
    set(director, "pendingLand", 0);
    check(director.LivingThreat == 11 && director.ThreatLimit >= director.LivingThreat, "Boss plus two guards plus healer fit threat budget");
    director.TickEncounter(start + 80f, 0.1f);
    check(director.PendingCount == 0, "Living healer does not duplicate");
    healer.GetComponent<Health>().TakeDamage(1000f);
    director.SetEncounterActive(false);
    director.TickEncounter(start + 81f, 0.1f);
    check(director.PendingCount == 0, "Pause prevents support queues");
    director.SetEncounterActive(true);
    director.TickEncounter(start + 82f, 0.1f);
    check(director.PendingCount == 1, "Healer returns after interval and death");
    set(director, "pendingLand", 0);
    healer.GetComponent<Health>().ResetHealth();
    bossHealth.RestoreChapterHealth(1000f, 990f);
    shooter.GetComponent<Health>().RestoreChapterHealth(100f, 10f);
    foreach (var go in new[] { bossObject, shooter, charge, healer })
    {
        var ai = go.GetComponent<EnemyAI>();
        if (activeActors.Contains(ai)) continue;
        activeActors.Add(ai);
        addedActors.Add(ai);
    }
    var healing = typeof(BeachEnemyArchetype).GetMethod("Heal", flags);
    healing.Invoke(healer.GetComponent<BeachEnemyArchetype>(), new object[] { start + 83f });
    check(bossHealth.CurrentHealth > 990f && shooter.GetComponent<Health>().CurrentHealth == 10f, "Healer prioritizes damaged fourth-chapter boss");
    float healed = bossHealth.CurrentHealth;
    healing.Invoke(healer.GetComponent<BeachEnemyArchetype>(), new object[] { start + 83.01f });
    check(bossHealth.CurrentHealth == healed, "Healing cadence prevents duplicate tick");
    bossHealth.ResetHealth();
    healing.Invoke(healer.GetComponent<BeachEnemyArchetype>(), new object[] { start + 84f });
    check(bossHealth.CurrentHealth == 1000f && shooter.GetComponent<Health>().CurrentHealth > 10f, "Full boss cannot overheal; support can heal guards");
    foreach (var ai in addedActors) activeActors.Remove(ai);
    addedActors.Clear();
    bossHealth.TakeDamage(10000f);
    director.TickEncounter(start + 120f, 0.1f);
    check(director.PendingCount == 0, "Boss death stops support");
    owned.Clear();
    director.ClearEncounter();
    director.SetStage(4, 2);
    check(!director.CanDeployPrefab(healer), "Ordinary fourth-chapter waves retain healer unlock rule");

    foreach (int first in new[] { 0, 1 })
    {
        var mission = make("Operation " + first).AddComponent<BeachChapterMission>();
        mission.enabled = false;
        var operation = new BeachOperationState(BeachOperationKind.TowerChoice);
        set(mission, "chapter", BeachChapterCatalog.Get(8));
        set(mission, "stageWave", 1);
        set(mission, "stage", BeachStageCatalog.Get(8, 1));
        set(mission, "operation", operation);
        set(mission, "active", true);
        set(mission, "operationRunning", true);
        set(mission, "player", player.transform);
        set(mission, "playerHealth", playerHealth);
        set(mission, "enemies", director);
        director.BindMission(mission);
        director.SetStage(8, 1);
        director.BeginEncounter(0, 0);
        set(director, "nextEncounterSpawn", float.PositiveInfinity);
        var emitter = make("Cannon");
        set(mission, "operationEmitter", emitter.transform);
        Func<bool> hasBeam = () => (bool)typeof(BeachChapterMission).GetProperty("OperationHasBeam", flags).GetValue(mission);
        check(hasBeam(), "Cannon initially produces traps " + first);
        check(!director.OperationReinforcementsStopped && director.PendingCount > 0, "Receiver initially supplies enemies " + first);
        set(director, "pendingLand", 0);
        set(director, "threatCursor", ((BeachEncounterEntry[])get(director, "operationPlan")).Length);
        director.TickEncounter(start + 100f, 1f);
        check(director.PendingCount > 0, "Clearing enemies without destroying receiver queues replacements " + first);
        check(mission.OperationFacilityDestroyed(first), "First destruction accepted " + first);
        check(first == 0 ? !hasBeam() && !director.OperationReinforcementsStopped : hasBeam() && director.OperationReinforcementsStopped && director.PendingCount == 0, "First destruction affects only matching threat " + first);
        check(mission.OperationFacilityDestroyed(1 - first), "Second destruction accepted " + first);
        check(!hasBeam() && director.OperationReinforcementsStopped && director.PendingCount == 0, "Both threats stop in either order " + first);
        for (int second = 1; second <= 60; second++) director.TickEncounter(start + second * 10f, 1f);
        check(director.PendingCount == 0 && !hasBeam(), "Threats stay stopped after ten simulated minutes " + first);
        director.ClearEncounter();
        director.BeginEncounter(0, 0);
        mission.ApplyOperationEncounterState();
        check(director.OperationReinforcementsStopped && director.PendingCount == 0, "Reapply destroyed receiver clears fresh queue " + first);
        director.BindMission(null);
        director.ClearEncounter();
    }
    check(!Application.isPlaying, "Validation never entered PlayMode");
}
finally
{
    foreach (var ai in addedActors) activeActors.Remove(ai);
    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
}
return new { checks, passed = checks - failures.Count, failures };
