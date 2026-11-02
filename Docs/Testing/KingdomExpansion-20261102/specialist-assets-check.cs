var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var director = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EnemyDirector>(true)).Single();
var method = typeof(EnemyDirector).GetMethod("TacticalPrefab", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
var failures = new System.Collections.Generic.List<string>();
foreach (BeachEnemyKind kind in new[] { BeachEnemyKind.ConduitWarden, BeachEnemyKind.SiegeBomber, BeachEnemyKind.BurrowHunter })
{
    var prefab = method.Invoke(director, new object[] { kind }) as GameObject;
    if (prefab == null || prefab.GetComponent<BeachEnemyArchetype>().Kind != kind)
    {
        failures.Add(kind + " must resolve its own authored specialist prefab, not an old archetype fallback");
    }
}
return failures.Count == 0 ? "PASS three dedicated specialist prefab mappings" : "FAIL: " + string.Join("; ", failures);
