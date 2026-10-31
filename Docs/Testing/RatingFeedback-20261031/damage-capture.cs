if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var fixtureType = typeof(BeachValidationUI).GetNestedType("Fixture", System.Reflection.BindingFlags.NonPublic);
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var battle = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BeachEditorAssets.BattleScene);
bool opened = !battle.isLoaded;
if (opened) battle = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.BattleScene, UnityEditor.SceneManagement.OpenSceneMode.Additive);
var report = new System.Collections.Generic.List<string>();
try
{
    using (var fixture = (IDisposable)Activator.CreateInstance(fixtureType, new object[] { false }))
    {
        var root = (GameObject)fixtureType.GetField("Root").GetValue(fixture);
        var camera = (Camera)fixtureType.GetField("Camera").GetValue(fixture);
        var canvas = (Canvas)fixtureType.GetField("Canvas").GetValue(fixture);
        var safe = root.transform.Find("SafeArea");
        var view = root.GetComponent<BeachRunUI>();
        typeof(BeachRunUI).GetField("controller", flags).SetValue(view, null);
        var ownerRoot = new GameObject("Isolated damage capture owner");
        ownerRoot.SetActive(false);
        var owner = ownerRoot.AddComponent<BeachRunController>();
        owner.enabled = false;
        owner.Run.Begin(1);
        view.Show(owner.Run, new BeachProgress(), new BeachBuild[3]);
        var hud = (GameObject)typeof(BeachRunUI).GetField("gameplayHud", flags).GetValue(view);
        hud.SetActive(true);
        ((TMPro.TextMeshProUGUI)typeof(BeachRunUI).GetField("waveLabel", flags).GetValue(view)).text = "1/3";
        ((TMPro.TextMeshProUGUI)typeof(BeachRunUI).GetField("encounterLabel", flags).GetValue(view)).text = "清除本阶段敌人\n<size=72%>消灭剩余目标</size>";
        fixtureType.GetMethod("Resize").Invoke(fixture, new object[] { 1600, 900, new Rect(24, 12, 1552, 876) });
        fixtureType.GetMethod("Layout").Invoke(fixture, null);
        var presenter = BeachDamageNumbers.Attach(hud.transform, owner);
        typeof(BeachDamageNumbers).GetField("worldCamera", flags).SetValue(presenter, camera);
        typeof(BeachDamageNumbers).GetMethod("OnEnable", flags).Invoke(presenter, null);
        var director = battle.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<EnemyDirector>(true)).First();
        var prefabs = (GameObject[])typeof(EnemyDirector).GetField("enemyPrefabs", flags).GetValue(director);
        var holder = new GameObject("Damage capture temporary enemy");
        holder.SetActive(false);
        var enemy = UnityEngine.Object.Instantiate(prefabs.First(p => p != null), holder.transform);
        foreach (var behaviour in enemy.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
        foreach (var agent in enemy.GetComponentsInChildren<UnityEngine.AI.NavMeshAgent>(true)) agent.enabled = false;
        holder.SetActive(true);
        var animator = enemy.GetComponentInChildren<Animator>();
        if (animator != null && animator.runtimeAnimatorController != null) { animator.Rebind(); animator.Update(0f); }
        var health = enemy.GetComponent<Health>();
        if (health == null || enemy.GetComponent<EnemyAI>() == null) throw new InvalidOperationException("Enemy prefab must use the real EnemyAI / Health path");
        var body = enemy.GetComponent<Collider>();
        var labels = presenter.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true);
        TMPro.TextMeshProUGUI shown = null;
        foreach (float depth in new[] { 12f, 9f, 6f, 4f })
        {
            Vector3 target = camera.ViewportToWorldPoint(new Vector3(0.62f, 0.48f, depth));
            enemy.transform.position = target;
            enemy.transform.rotation = Quaternion.LookRotation(-Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up), Vector3.up);
            Physics.SyncTransforms();
            Vector3 anchor = body != null ? body.bounds.center + Vector3.up * (body.bounds.extents.y + 0.15f) : enemy.transform.position + Vector3.up * 1.6f;
            enemy.transform.position += target - anchor;
            Physics.SyncTransforms();
            health.SetEncounterMaxHealth(100f);
            health.GiveShield(12f, 100f);
            health.TakeDamage(45f);
            shown = labels.FirstOrDefault(label => label.gameObject.activeSelf);
            if (shown != null) break;
        }
        if (shown == null || shown.text != "-33" || health.CurrentHealth != 67f) throw new InvalidOperationException("Capture requires the actual 45 attack minus 12 shield = 33 HP loss");
        var tick = typeof(BeachDamageNumbers).GetMethod("Tick", flags);
        var texture = (RenderTexture)fixtureType.GetProperty("Texture").GetValue(fixture, null);
        float previousAge = 0f;
        foreach (float age in new[] { 0.1f, 0.4f, 0.7f })
        {
            tick.Invoke(presenter, new object[] { age - previousAge });
            previousAge = age;
            shown.ForceMeshUpdate();
            Canvas.ForceUpdateCanvases();
            var previous = RenderTexture.active;
            var bitmap = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            string path = "Docs/Testing/RatingFeedback-20261031/damage-" + age.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "s-1600x900.png";
            try
            {
                camera.Render();
                RenderTexture.active = texture;
                bitmap.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                bitmap.Apply();
                System.IO.File.WriteAllBytes(path, bitmap.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(bitmap);
            }
            report.Add(path + " text=" + shown.text + " alpha=" + shown.color.a.ToString("0.000") + " position=" + shown.rectTransform.anchoredPosition);
        }
        typeof(BeachDamageNumbers).GetMethod("OnDisable", flags).Invoke(presenter, null);
        report.Add("Real cloned battle HUD, authored enemy prefab, Health.TakeDamage(45) with12 shield ->33 actual HP; no Play Mode or save paths.");
    }
}
finally
{
    if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battle, true);
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
}
System.IO.File.WriteAllLines("Docs/Testing/RatingFeedback-20261031/damage-capture.txt", report);
return string.Join("\n", report.ToArray());
