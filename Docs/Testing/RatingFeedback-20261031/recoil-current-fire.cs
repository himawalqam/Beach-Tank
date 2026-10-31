// execute_code body. Real accepted/blocked ammunition routine across all current playable
// character/compatible-weapon combinations; no physics hits, VFX, saves, or Play Mode.
if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Edit Mode only");
var report = new System.Collections.Generic.List<string>();
int failed = 0;
System.Action<bool, string> check = (ok, label) => { report.Add((ok ? "PASS " : "FAIL ") + label); if (!ok) failed++; };
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
System.Action<object, string, object> set = (owner, name, value) => owner.GetType().GetField(name, flags).SetValue(owner, value);
System.Func<object, string, object> get = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
System.Action<object, string> call = (owner, name) => owner.GetType().GetMethod(name, flags).Invoke(owner, null);
var original = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
bool dirty = original.isDirty;
var random = UnityEngine.Random.state;
var cursorLock = Cursor.lockState;
bool cursorVisible = Cursor.visible;
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
int combinations = 0;
int characters = 0;
var coveredWeapons = new System.Collections.Generic.HashSet<int>();
try
{
    var cameraRoot = new GameObject("Current playable fire probe");
    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraRoot, scene);
    var camera = cameraRoot.AddComponent<Camera>();
    var follow = cameraRoot.AddComponent<CameraFollow>();
    var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
    foreach (var entry in catalog.characters)
    {
        if (!entry.Available) continue;
        characters++;
        var actor = (GameObject)PrefabUtility.InstantiatePrefab(entry.playerPrefab, scene);
        try
        {
            var animator = actor.GetComponent<Animator>();
            var animation = actor.GetComponent<PlayerAnimation>();
            var combat = actor.GetComponent<PlayerCombat>();
            var movement = actor.GetComponent<PlayerController>();
            var input = actor.GetComponent<PlayerInputRouter>();
            var health = actor.GetComponent<Health>();
            var pose = actor.GetComponent<PlayerWeaponPose>();
            health.ResetHealth();
            call(combat, "Awake"); call(movement, "Awake"); call(animation, "Awake");
            set(movement, "movementState", System.Enum.Parse(typeof(PlayerController).GetNestedType("MovementState", System.Reflection.BindingFlags.NonPublic), "Grounded"));
            combat.BindInput(input);
            set(combat, "aimCamera", camera);
            set(combat, "cameraFollow", follow);
            set(combat, "shotFeedback", null);
            set(combat, "soundscape", null);
            set(combat, "hitMask", (LayerMask)0);
            set(input, "<FireHeld>k__BackingField", true);
            camera.transform.SetPositionAndRotation(actor.transform.position + new Vector3(0f, 1.5f, -5f), Quaternion.identity);
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind(); animator.Update(0f);
            var rootPosition = actor.transform.position;
            var rootRotation = actor.transform.rotation;
            foreach (int weapon in new[] { 0, 1, 2, 3, 4, 5 })
            {
                if (!BeachWeaponCatalog.CanUse(entry.id, weapon)) continue;
                combinations++; coveredWeapons.Add(weapon);
                combat.SetCharacterTraits(1f, 0.8f);
                combat.ConfigureAdventure(weapon, 0);
                combat.ApplyRunStats(new BeachRunModel(), 0);
                combat.ResetAmmoForRun();
                foreach (bool aiming in new[] { false, true })
                {
                    string label = entry.id + "/weapon" + weapon + "/aim" + aiming;
                    set(movement, "isAiming", aiming);
                    animation.ResetForRun();
                    animation.PlayMovement(PlayerMovementAnimation.Idle, true);
                    animation.StepLayerWeights(1f);
                    if (pose != null) pose.StepPose(1f);
                    animator.Update(0f);
                    var mode = combat.CurrentFireMode;
                    animation.PlayShot(mode);
                    if (pose != null) pose.ReleaseShotPose();
                    check(animation.IsWeaponFiring && animator.GetLayerWeight(1) > 0.99f, label + " shot intent/upper-body ownership published immediately");
                    if (pose != null) check(Mathf.Abs(pose.RightHandIKWeight - 0.1f) < 0.001f, label + " right-hand animation ownership released immediately");
                    int rounds = combat.CurrentAmmo;
                    int shots = combat.ShotsFired;
                    var routine = (System.Collections.IEnumerator)typeof(PlayerCombat).GetMethod("FireHitscanRoutine", flags).Invoke(combat, new object[] { mode == FireMode.Single ? 1 : 3, 0.2f });
                    bool waiting = routine.MoveNext();
                    check(combat.CurrentAmmo == rounds - 1 && combat.ShotsFired == shots + 1, label + " one round fires and spends before first yield");
                    check(mode == FireMode.Single ? !waiting && !combat.IsShooting : waiting && combat.IsShooting, label + " only subsequent rounds wait");
                    var profile = BeachRecoil.ForWeapon(weapon);
                    float modifier = aiming ? 0.36f : 0.8f;
                    check(Mathf.Abs(((BeachRecoilSpring)get(follow, "recoil")).Offset.x - profile.Camera.x * modifier) < 0.00001f, label + " camera receives existing aim/character scaling");
                    var gun = pose != null ? (BeachRecoilSpring)get(pose, "recoil") : (BeachRecoilSpring)get(combat, "nativeWeaponRecoil");
                    check(Mathf.Abs(gun.Offset.x - profile.Weapon.x * modifier) < 0.00001f, label + " held gun receives same accepted-shot scaling");
                    float cooldown = (float)get(combat, "nextFireTime");
                    combat.CancelActions();
                    check((float)get(combat, "nextFireTime") == cooldown, label + " cancellation adds no firing delay");
                    (routine as System.IDisposable).Dispose();
                }
                foreach (string block in new[] { "reload", "dead", "empty", "released" })
                {
                    string label = entry.id + "/weapon" + weapon + "/" + block;
                    combat.CancelActions(); health.ResetHealth();
                    combat.RestoreAmmo(block == "empty" ? 0 : combat.MaxAmmo, 50);
                    set(combat, "currentFireMode", FireMode.Auto);
                    set(combat, "<IsReloading>k__BackingField", block == "reload");
                    set(input, "<FireHeld>k__BackingField", block != "released");
                    if (block == "dead") set(health, "currentHealth", 0f);
                    int shots = combat.ShotsFired;
                    int rounds = combat.CurrentAmmo;
                    var routine = (System.Collections.IEnumerator)typeof(PlayerCombat).GetMethod("FireHitscanRoutine", flags).Invoke(combat, new object[] { 3, 0.2f });
                    routine.MoveNext();
                    var blockedGun = pose != null ? (BeachRecoilSpring)get(pose, "recoil") : (BeachRecoilSpring)get(combat, "nativeWeaponRecoil");
                    check(combat.ShotsFired == shots && combat.CurrentAmmo == rounds && ((BeachRecoilSpring)get(follow, "recoil")).Offset == Vector3.zero && blockedGun.Offset == Vector3.zero, label + " blocked shot spends no round and emits no recoil");
                    (routine as System.IDisposable).Dispose();
                }
                combat.CancelActions(); health.ResetHealth();
                set(input, "<FireHeld>k__BackingField", true);
                combat.ResetFireMode();
            }
            check(actor.transform.position == rootPosition && Quaternion.Angle(actor.transform.rotation, rootRotation) < 0.001f, entry.id + " fire feedback preserves player root");
        }
        finally { UnityEngine.Object.DestroyImmediate(actor); }
    }
    check(coveredWeapons.Count == 6, "all six current weapons covered by compatible playable characters");
}
finally
{
    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
    UnityEngine.Random.state = random;
    Cursor.lockState = cursorLock; Cursor.visible = cursorVisible;
}
check(UnityEngine.SceneManagement.SceneManager.GetActiveScene() == original && original.isDirty == dirty && !EditorApplication.isPlaying, "scene/dirty state preserved without Play Mode");
return failed + " failed / " + report.Count + " checks; " + characters + " current playable characters, " + combinations + " compatible weapon combinations\n" + string.Join("\n", report);
