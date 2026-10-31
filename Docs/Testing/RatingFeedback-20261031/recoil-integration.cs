// execute_code method body. Run only after the coordinating agent finishes project compilation.
// Disposable PreviewScene: samples real Animator/IK and native weapon helpers; never saves assets.
if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Edit Mode only");
var report = new System.Collections.Generic.List<string>();
int failed = 0;
System.Action<bool, string> check = (ok, label) =>
{
    report.Add((ok ? "PASS " : "FAIL ") + label);
    if (!ok) failed++;
};
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
System.Action<object, string, object> set = (owner, name, value) => owner.GetType().GetField(name, flags).SetValue(owner, value);
System.Func<object, string, object> get = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
System.Action<object, string> call = (owner, name) => owner.GetType().GetMethod(name, flags).Invoke(owner, null);
var originalScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
bool originalDirty = originalScene.isDirty;
var random = UnityEngine.Random.state;
var cursorLock = Cursor.lockState;
bool cursorVisible = Cursor.visible;
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
try
{
    var viewObject = new GameObject("Isolated recoil camera");
    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(viewObject, scene);
    var view = viewObject.AddComponent<Camera>();
    var follow = viewObject.AddComponent<CameraFollow>();
    var target = new GameObject("Isolated camera target");
    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(target, scene);
    follow.BindPlayer(target.transform, null);
    follow.ResetForRun();
    float basePitch = (float)get(follow, "pitch");
    float baseYaw = (float)get(follow, "yaw");
    var baseRotation = viewObject.transform.rotation;
    follow.ApplyRecoil(1.05f, 0f, 0.035f);
    call(follow, "FollowTarget");
    check(Mathf.DeltaAngle(baseRotation.eulerAngles.x, viewObject.transform.eulerAngles.x) < -0.001f, "camera shot lifts the rendered view (negative pitch)");
    check((float)get(follow, "pitch") == basePitch && (float)get(follow, "yaw") == baseYaw, "camera feedback does not overwrite stored player look input");
    follow.ResetForRun();
    check(Quaternion.Angle(viewObject.transform.rotation, baseRotation) < 0.001f && ((BeachRecoilSpring)get(follow, "recoil")).Offset == Vector3.zero && ((BeachRecoilSpring)get(follow, "kick")).Offset == Vector3.zero, "camera new run clears angular and backward recoil");

    var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
    foreach (var entry in catalog.characters)
    {
        if (!entry.Available || entry.id != BeachCharacterCatalog.DefaultId && entry.id != "polyart") continue;
        var actor = (GameObject)PrefabUtility.InstantiatePrefab(entry.playerPrefab, scene);
        try
        {
            var animator = actor.GetComponent<Animator>();
            var animation = actor.GetComponent<PlayerAnimation>();
            var combat = actor.GetComponent<PlayerCombat>();
            var movement = actor.GetComponent<PlayerController>();
            var pose = actor.GetComponent<PlayerWeaponPose>();
            actor.GetComponent<Health>().ResetHealth();
            call(combat, "Awake");
            call(movement, "Awake");
            call(animation, "Awake");
            set(combat, "aimCamera", view);
            set(combat, "cameraFollow", follow);
            set(combat, "hitMask", (LayerMask)0);
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            animator.Update(0f);
            animation.ResetForRun();
            animation.PlayMovement(PlayerMovementAnimation.Idle, true);
            for (int i = 0; i < 30; i++)
            {
                animation.StepLayerWeights(0.02f);
                if (pose != null) pose.StepPose(0.02f);
                animator.Update(0.02f);
            }
            var muzzle = (Transform)get(combat, "firePoint");
            if (pose != null && pose.HasGrip)
            {
                foreach (float pitch in new[] { -25f, 0f, 35f })
                {
                    view.transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
                    for (int weapon = 0; weapon < 5; weapon++)
                    {
                        combat.ConfigureAdventure(weapon, 0);
                        muzzle = (Transform)get(combat, "firePoint");
                        for (int i = 0; i < 2; i++)
                        {
                            pose.ResetRecoil();
                            animator.Update(0f);
                        }
                        Quaternion before = muzzle.rotation;
                        pose.ApplyRecoil(BeachRecoil.ForWeapon(weapon).Weapon);
                        animator.Update(0f);
                        float gunAngle = Quaternion.Angle(before, muzzle.rotation);
                        float gripError = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position, pose.LeftHandGrip.TransformPoint((Vector3)get(pose, "leftHandGripOffset")));
                        check(gunAngle > 0.2f, entry.id + "/weapon" + weapon + "/pitch" + pitch + " gun visibly kicks before IK (" + gunAngle.ToString("F2") + " deg)");
                        check(gripError < 0.04f, entry.id + "/weapon" + weapon + "/pitch" + pitch + " support hand remains on grip (" + gripError.ToString("F4") + " m)");
                        combat.CancelActions();
                        check(((BeachRecoilSpring)get(pose, "recoil")).Offset == Vector3.zero, "cancellation clears humanoid weapon " + weapon);
                    }
                }
            }
            else if (animation.UsesNativeWeaponAnimations)
            {
                view.transform.rotation = Quaternion.identity;
                animator.Update(0f);
                call(combat, "HandleNativeWeaponAim");
                var right = (Transform)get(combat, "rightArmBone");
                var left = (Transform)get(combat, "leftArmBone");
                float separation = Vector3.Distance(right.position, left.position);
                Vector3 muzzleBefore = muzzle.position;
                float leftContact = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position, muzzle.position);
                float rightContact = Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.RightHand).position, muzzle.position);
                var spring = new BeachRecoilSpring();
                spring.Kick(BeachRecoil.ForWeapon(5).Weapon, BeachRecoil.WeaponLimit);
                var normalFrame = spring;
                normalFrame.Step(1f / 60f, 18f);
                check(normalFrame.Offset.x > 3.8f && normalFrame.Offset.z > 0.05f, "native Iron Guard retains visible angular/backward kick at a normal 60 Hz frame");
                set(combat, "nativeWeaponRecoil", spring);
                animator.Update(0f);
                call(combat, "HandleNativeWeaponAim");
                // Idle Editor frames can report maximumDeltaTime (333 ms), long after most of a
                // shot has returned. Measure response per retained angle instead of assuming 60 Hz.
                float retainedPitch = ((BeachRecoilSpring)get(combat, "nativeWeaponRecoil")).Offset.x;
                float equivalentKick = retainedPitch > 0f ? Vector3.Distance(muzzleBefore, muzzle.position) * 4.3f / retainedPitch : 0f;
                check(equivalentKick > 0.005f, "native Iron Guard muzzle participates in recoil (full-kick equivalent " + equivalentKick.ToString("F4") + " m; Editor delta " + Time.deltaTime.ToString("F4") + " s)");
                check(Mathf.Abs(separation - Vector3.Distance(right.position, left.position)) < 0.002f, "native left/right helpers use the same rigid recoil transform");
                check(Mathf.Abs(leftContact - Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.LeftHand).position, muzzle.position)) < 0.002f && Mathf.Abs(rightContact - Vector3.Distance(animator.GetBoneTransform(HumanBodyBones.RightHand).position, muzzle.position)) < 0.002f, "native chest/hands and weapon helpers retain their contact relation through recoil");
                combat.CancelActions();
                check(((BeachRecoilSpring)get(combat, "nativeWeaponRecoil")).Offset == Vector3.zero, "cancellation clears native recoil");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(actor);
        }
    }
    follow.ApplyRecoil(2f, 0f, 0.06f);
    follow.enabled = false;
    // CameraFollow is not ExecuteAlways. As with Awake above, explicitly sample the runtime
    // callback: Edit Mode does not dispatch it when this temporary component is disabled.
    call(follow, "OnDisable");
    check(((BeachRecoilSpring)get(follow, "recoil")).Offset == Vector3.zero && ((BeachRecoilSpring)get(follow, "kick")).Offset == Vector3.zero, "camera disabling clears both springs");
}
finally
{
    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
    UnityEngine.Random.state = random;
    Cursor.lockState = cursorLock;
    Cursor.visible = cursorVisible;
}
check(UnityEngine.SceneManagement.SceneManager.GetActiveScene() == originalScene && originalScene.isDirty == originalDirty && !EditorApplication.isPlaying, "active scene, dirty state, and Edit Mode preserved");
return failed + " failed / " + report.Count + " recoil integration checks\n" + string.Join("\n", report);
