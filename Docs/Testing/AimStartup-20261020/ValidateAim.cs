// Run through Unity CLI eval_file; this file is outside Assets and adds no Editor assembly.
if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Edit Mode only");
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var random = UnityEngine.Random.state;
UnityEngine.Random.InitState(20261020);
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
    UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
    UnityEditor.SceneManagement.NewSceneMode.Additive
);
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
var log = new System.Collections.Generic.List<string>();
System.Action<bool, string> check = (ok, label) =>
{
    if (!ok) throw new System.InvalidOperationException(label);
    log.Add("PASS " + label);
};
try
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
    var origin = new UnityEngine.Vector3(10000f, 10000f, 10000f);
    var owner = new UnityEngine.GameObject("AimOwner");
    owner.transform.position = origin;
    var combat = owner.AddComponent<PlayerCombat>();
    typeof(PlayerCombat).GetMethod("Awake", flags).Invoke(combat, null);
    var muzzle = new UnityEngine.GameObject("Muzzle").transform;
    muzzle.SetParent(owner.transform, false);
    muzzle.localPosition = new UnityEngine.Vector3(0f, 1.3f, 0.7f);
    var camera = new UnityEngine.GameObject("AimCamera").AddComponent<UnityEngine.Camera>();
    typeof(PlayerCombat).GetField("firePoint", flags).SetValue(combat, muzzle);
    typeof(PlayerCombat).GetField("aimCamera", flags).SetValue(combat, camera);
    typeof(PlayerCombat).GetField("hitMask", flags).SetValue(combat, (UnityEngine.LayerMask)(1 << 29));
    System.Func<string, UnityEngine.BoxCollider> box = name =>
    {
        var go = new UnityEngine.GameObject(name);
        go.layer = 29;
        var collider = go.AddComponent<UnityEngine.BoxCollider>();
        collider.size = UnityEngine.Vector3.one * 0.3f;
        return collider;
    };
    var foreground = box("CameraSideForeground");
    var target = box("ForwardTarget");
    target.size = UnityEngine.Vector3.one * 3f;
    var hp = target.gameObject.AddComponent<Health>();
    typeof(Health).GetMethod("Awake", flags).Invoke(hp, null);
    var foregroundHp = foreground.gameObject.AddComponent<Health>();
    typeof(Health).GetMethod("Awake", flags).Invoke(foregroundHp, null);
    var fire = typeof(PlayerCombat).GetMethod("FireHitscan", flags);
    var query = new HitscanWeapon();
    foreach (float distance in new[] { 2.4f, 6f, 8f })
    {
        foreach (float yaw in new[] { 0f, 90f, 180f })
        {
            foreach (float pitch in new[] { -50f, -30f, 0f, 45f, 60f })
            {
                var heading = UnityEngine.Quaternion.Euler(0f, yaw, 0f);
                owner.transform.rotation = heading;
                camera.transform.SetPositionAndRotation(
                    origin + heading * new UnityEngine.Vector3(0.8f, 2.5f, -distance),
                    UnityEngine.Quaternion.Euler(pitch, yaw, 0f)
                );
                var ray = camera.ViewportPointToRay(new UnityEngine.Vector3(0.5f, 0.5f, 0f));
                float depth = UnityEngine.Vector3.Dot(muzzle.position - ray.origin, ray.direction);
                foreground.transform.position = ray.GetPoint(depth * 0.35f);
                target.transform.position = ray.GetPoint(depth + 10f);
                foreground.enabled = true;
                target.enabled = true;
                UnityEngine.Physics.SyncTransforms();
                string label = "distance=" + distance + " yaw=" + yaw + " pitch=" + pitch;
                UnityEngine.RaycastHit hit;
                check(
                    query.TryGetHit(ray, 1000f, 1 << 29, owner.transform, out hit) && hit.collider == foreground,
                    "Old camera ray selects foreground: " + label
                );
                var aim = combat.WeaponAimTarget;
                check(
                    UnityEngine.Vector3.Distance(aim, target.ClosestPoint(aim)) < 0.01f,
                    "Correct target in front of muzzle: " + label
                );
                check(UnityEngine.Vector3.Dot(aim - muzzle.position, ray.direction) > 0f, "Aim remains forward: " + label);
                check(
                    UnityEngine.Vector3.Angle(aim - muzzle.position, ray.direction) <= 45.1f,
                    "Convergence stays inside the weapon aiming cone: " + label
                );
                foreground.enabled = false;
                UnityEngine.Physics.SyncTransforms();
                check(
                    UnityEngine.Vector3.Distance(aim, combat.WeaponAimTarget) < 0.01f,
                    "Camera-side collider cannot change aim: " + label
                );
                foreground.enabled = true;
                UnityEngine.Physics.SyncTransforms();
                for (int weapon = 0; weapon < BeachWeaponCatalog.Count; weapon++)
                {
                    combat.ConfigureAdventure(weapon, 1);
                    hp.ResetHealth();
                    foregroundHp.ResetHealth();
                    fire.Invoke(combat, new object[] { true });
                    check(
                        hp.CurrentHealth < hp.MaxHealth && foregroundHp.CurrentHealth == foregroundHp.MaxHealth,
                        "Actual shot hits forward target only: weapon=" + weapon + " " + label
                    );
                }

                target.enabled = false;
                UnityEngine.Physics.SyncTransforms();
                aim = combat.WeaponAimTarget;
                check(
                    UnityEngine.Vector3.Dot(aim - muzzle.position, ray.direction) > 900f,
                    "Miss uses forward range endpoint: " + label
                );
                check(
                    UnityEngine.Vector3.Cross(aim - ray.origin, ray.direction).magnitude < 0.01f,
                    "Fallback stays on camera centre ray: " + label
                );
            }
        }
    }

    owner.transform.rotation = UnityEngine.Quaternion.identity;
    camera.transform.SetPositionAndRotation(origin + new UnityEngine.Vector3(0.8f, 1.3f, -6f), UnityEngine.Quaternion.identity);
    var centreRay = camera.ViewportPointToRay(new UnityEngine.Vector3(0.5f, 0.5f, 0f));
    target.enabled = true;
    target.transform.position = origin + new UnityEngine.Vector3(0.8f, 1.3f, 10f);
    foreground.enabled = true;
    foreground.transform.position = centreRay.GetPoint(UnityEngine.Vector3.Dot(muzzle.position - centreRay.origin, centreRay.direction) + 0.3f);
    UnityEngine.Physics.SyncTransforms();
    UnityEngine.RaycastHit nearHit;
    check(
        query.TryGetHit(centreRay, 1000f, 1 << 29, owner.transform, out nearHit) && nearHit.collider == foreground,
        "Original camera ray selects a near side collider"
    );
    check(
        UnityEngine.Vector3.Dot(nearHit.point - muzzle.position, centreRay.direction) > 0f && UnityEngine.Vector3.Angle(nearHit.point - muzzle.position, centreRay.direction) > 70f,
        "Old backwards-only guard accepts an almost sideways shot"
    );
    hp.ResetHealth();
    foregroundHp.ResetHealth();
    combat.ConfigureAdventure(0, 1);
    var safeAim = combat.WeaponAimTarget;
    check(
        UnityEngine.Vector3.Distance(safeAim, target.ClosestPoint(safeAim)) < 0.01f,
        "Near side collider cannot steal the forward target"
    );
    check(
        UnityEngine.Vector3.Angle(safeAim - muzzle.position, centreRay.direction) < 10f,
        "Near parallax does not turn the weapon sideways"
    );
    fire.Invoke(combat, new object[] { true });
    check(
        hp.CurrentHealth < hp.MaxHealth && foregroundHp.CurrentHealth == foregroundHp.MaxHealth,
        "Actual shot hits ahead instead of the near side collider"
    );
    foreground.enabled = false;
    var wall = box("RealWallInFront");
    wall.transform.position = origin + new UnityEngine.Vector3(0.8f, 1.3f, 3f);
    wall.size = UnityEngine.Vector3.one * 2f;
    UnityEngine.Physics.SyncTransforms();
    var wallAim = combat.WeaponAimTarget;
    check(UnityEngine.Vector3.Distance(wallAim, wall.ClosestPoint(wallAim)) < 0.01f, "A real forward wall remains the aim target");
    hp.ResetHealth();
    combat.ConfigureAdventure(0, 1);
    fire.Invoke(combat, new object[] { true });
    check(hp.CurrentHealth == hp.MaxHealth, "Forward wall prevents target damage");
    wall.enabled = false;
    var self = box("OwnCollider");
    self.transform.position = origin + new UnityEngine.Vector3(0.8f, 1.3f, 3f);
    self.transform.SetParent(owner.transform, true);
    UnityEngine.Physics.SyncTransforms();
    var targetAim = combat.WeaponAimTarget;
    check(UnityEngine.Vector3.Distance(targetAim, target.ClosestPoint(targetAim)) < 0.01f, "Own collider is ignored");
    self.enabled = false;
    wall.enabled = true;
    wall.isTrigger = true;
    UnityEngine.Physics.SyncTransforms();
    check(UnityEngine.Vector3.Distance(combat.WeaponAimTarget, targetAim) < 0.01f, "Triggers cannot steal the aim target");
    wall.isTrigger = false;
    wall.gameObject.layer = 28;
    UnityEngine.Physics.SyncTransforms();
    check(UnityEngine.Vector3.Distance(combat.WeaponAimTarget, targetAim) < 0.01f, "Aim respects the configured layer mask");
    wall.gameObject.layer = 29;
    wall.size = UnityEngine.Vector3.one * 0.25f;
    wall.transform.position = muzzle.position + (targetAim - muzzle.position).normalized * 0.35f;
    UnityEngine.Physics.SyncTransforms();
    check(
        UnityEngine.Vector3.Distance(combat.WeaponAimTarget, targetAim) < 0.01f,
        "Muzzle-only obstruction does not move the camera aim"
    );
    hp.ResetHealth();
    fire.Invoke(combat, new object[] { true });
    check(hp.CurrentHealth == hp.MaxHealth, "Muzzle-only obstruction blocks the real shot");
    wall.transform.position = UnityEngine.Vector3.Lerp(owner.transform.position + UnityEngine.Vector3.up, muzzle.position, 0.5f);
    wall.size = UnityEngine.Vector3.one * 0.2f;
    UnityEngine.Physics.SyncTransforms();
    hp.ResetHealth();
    fire.Invoke(combat, new object[] { true });
    check(hp.CurrentHealth == hp.MaxHealth, "A muzzle pushed through a wall cannot fire from the far side");
    wall.enabled = false;
    target.enabled = false;
    typeof(PlayerCombat).GetField("firePoint", flags).SetValue(combat, null);
    UnityEngine.Physics.SyncTransforms();
    check(
        UnityEngine.Vector3.Dot(combat.WeaponAimTarget - owner.transform.position, centreRay.direction) > 900f,
        "Unbound muzzle has a stable forward fallback"
    );
    check(
        UnityEditor.SceneManagement.EditorSceneManager.playModeStartScene == null,
        "Play Mode scene override cleared after domain reload"
    );
}
finally
{
    UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);
    UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
    UnityEngine.Physics.SyncTransforms();
    UnityEngine.Random.state = random;
}

log.Add(HitscanValidation.Run());
System.IO.File.WriteAllLines("Docs/Testing/AimStartup-20261020/Aim.txt", log);
return (log.Count - 1) + " aim/weapon/obstruction checks; " + log[log.Count - 1];
