// MCP execute_code method body. Exposure envelope, not an autonomous playthrough or a measured win rate.
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
{
    throw new System.InvalidOperationException("Edit Mode required");
}

var preview = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
var objects = new System.Collections.Generic.List<GameObject>();
var sb = new System.Text.StringBuilder("chapter\twave\tseconds\trelayHP\tfps\tinterceptPercent\tincomingDamage\tappliedDamage\tfirstDestructionSecond\tremainingHP\n");
try
{
    foreach (int chapter in new[] { 2, 7, 9, 17 })
    {
        int wave = chapter == 2 || chapter == 17 ? 2 : 3;
        var stage = BeachStageCatalog.Get(chapter, wave);
        var ais = new EnemyAI[4];
        for (int i = 0; i < ais.Length; i++)
        {
            var go = new GameObject("Inactive pressure probe");
            go.SetActive(false);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, preview);
            objects.Add(go);
            var ai = go.AddComponent<EnemyAI>();
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/Shooter.prefab");
            UnityEditor.EditorUtility.CopySerialized(prefab.GetComponent<EnemyAI>(), ai);
            var archetype = go.AddComponent<BeachEnemyArchetype>();
            var serialized = new UnityEditor.SerializedObject(archetype);
            serialized.FindProperty("kind").enumValueIndex = (int)BeachEnemyKind.Shooter;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            ai.ConfigureStagePressure(chapter, wave);
            ais[i] = ai;
        }

        foreach (int fps in new[] { 30, 60 })
        {
            foreach (int version in chapter == 2 ? new[] { 1 } : new[] { 0, 1 })
            {
                foreach (int intercept in new[] { 0, 25, 50 })
                {
                    float duration = version == 0 ? (chapter == 7 ? 40f : 60f) : stage.Seconds;
                    float maximum = version == 0 ? (chapter == 7 ? 350f : chapter == 9 ? 285f : 325f) : stage.DefenseHealth > 0f ? stage.DefenseHealth : 240f + chapter * 5f;
                    var health = objects[objects.Count - 1].GetComponent<Health>();
                    health.SetEncounterMaxHealth(maximum);
                    var squad = new EnemySquadCoordinator(chapter);
                    var schedules = new EnemyShotSchedule[4];
                    for (int i = 0; i < ais.Length; i++)
                    {
                        squad.Register(ais[i]);
                        schedules[i] = new EnemyShotSchedule();
                        schedules[i].Reset(0f);
                    }

                    float incoming = 0f;
                    float applied = 0f;
                    float destroyed = -1f;
                    int hits = 0;
                    for (int frame = 0; frame < Mathf.CeilToInt(duration * fps); frame++)
                    {
                        float now = frame / (float)fps;
                        int targets = 2 + BeachMissionPacing.Band(now, duration);
                        for (int i = 0; i < ais.Length; i++)
                        {
                            if (i >= targets)
                            {
                                schedules[i].CancelPending();
                                continue;
                            }

                            Vector3 aim;
                            if (schedules[i].TryRelease(now, out aim))
                            {
                                float damage = new UnityEditor.SerializedObject(ais[i]).FindProperty("shotDamage").floatValue;
                                incoming += damage;
                                hits++;
                                bool blocked = intercept == 25 ? hits % 4 == 0 : intercept == 50 && hits % 2 == 0;
                                if (!blocked)
                                {
                                    health.TakeDamage(damage);
                                    applied += damage;
                                    if (health.IsDead && destroyed < 0f)
                                    {
                                        destroyed = now;
                                    }
                                }
                            }

                            if (now >= schedules[i].NextAttackTime && squad.TryFire(ais[i], now))
                            {
                                schedules[i].TryBegin(
                                    now,
                                    ais[i].EffectiveFireInterval,
                                    ais[i].EffectiveWindup,
                                    Vector3.zero,
                                    ais[i].EffectiveBurstCount,
                                    0.22f
                                );
                            }
                        }
                    }

                    sb.AppendLine(chapter + "\t" + wave + "\t" + duration + "\t" + maximum + "\t" + fps + "\t" + intercept + "\t" + incoming + "\t" + applied + "\t" + destroyed.ToString("F2") + "\t" + health.CurrentHealth);
                }
            }
        }
    }

    return sb.ToString();
}
finally
{
    foreach (var go in objects)
    {
        if (go != null)
        {
            UnityEngine.Object.DestroyImmediate(go);
        }
    }

    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);
}
