if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Edit Mode only");
var report = new System.Text.StringBuilder();
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
System.Func<object, string, object> get = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
System.Action<object, string, object> set = (owner, name, value) => owner.GetType().GetField(name, flags).SetValue(owner, value);
System.Action<object, string> call = (owner, name) => owner.GetType().GetMethod(name, flags).Invoke(owner, null);
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
var random = UnityEngine.Random.state;
var cursorLock = Cursor.lockState;
bool cursorVisible = Cursor.visible;
try
{
    var cameraRoot = new GameObject("Isolated recoil lifecycle probe");
    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraRoot, scene);
    var camera = cameraRoot.AddComponent<Camera>();
    var follow = cameraRoot.AddComponent<CameraFollow>();
    follow.ApplyRecoil(2f, 0f, 0.06f);
    report.AppendLine("Camera before enabled=false: angular=" + ((BeachRecoilSpring)get(follow, "recoil")).Offset + "; kick=" + ((BeachRecoilSpring)get(follow, "kick")).Offset);
    follow.enabled = false;
    report.AppendLine("Camera after enabled=false: angular=" + ((BeachRecoilSpring)get(follow, "recoil")).Offset + "; kick=" + ((BeachRecoilSpring)get(follow, "kick")).Offset);
    call(follow, "OnDisable");
    report.AppendLine("Camera after explicit OnDisable: angular=" + ((BeachRecoilSpring)get(follow, "recoil")).Offset + "; kick=" + ((BeachRecoilSpring)get(follow, "kick")).Offset);
    var actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/Adventure/Polyart_Player.prefab"), scene);
    var animator = actor.GetComponent<Animator>();
    var animation = actor.GetComponent<PlayerAnimation>();
    var combat = actor.GetComponent<PlayerCombat>();
    var movement = actor.GetComponent<PlayerController>();
    var health = actor.GetComponent<Health>();
    health.ResetHealth();
    call(combat, "Awake");
    call(movement, "Awake");
    call(animation, "Awake");
    set(combat, "aimCamera", camera);
    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    animator.Rebind();
    animator.Update(0f);
    animation.ResetForRun();
    animation.PlayMovement(PlayerMovementAnimation.Idle, true);
    for (int i = 0; i < 30; i++) { animation.StepLayerWeights(0.02f); animator.Update(0.02f); }
    var muzzle = (Transform)get(combat, "firePoint");
    var spine = (Transform)get(combat, "spineBone");
    var right = (Transform)get(combat, "rightArmBone");
    var left = (Transform)get(combat, "leftArmBone");
    call(combat, "HandleNativeWeaponAim");
    report.AppendLine("Native equipped=" + combat.HasEquippedWeapon + "; muzzle active=" + muzzle.gameObject.activeInHierarchy + "; reloading=" + combat.IsReloading + "; dead=" + health.IsDead + "; dt=" + Time.deltaTime + "; native=" + animation.UsesNativeWeaponAnimations);
    Vector3 before = muzzle.position;
    Quaternion beforeRotation = muzzle.rotation;
    var spring = new BeachRecoilSpring();
    spring.Kick(BeachRecoil.ForWeapon(5).Weapon, BeachRecoil.WeaponLimit);
    set(combat, "nativeWeaponRecoil", spring);
    report.AppendLine("Native before Animator.Update: offset=" + ((BeachRecoilSpring)get(combat, "nativeWeaponRecoil")).Offset + "; muzzle=" + muzzle.position);
    animator.Update(0f);
    report.AppendLine("Native after Animator.Update: offset=" + ((BeachRecoilSpring)get(combat, "nativeWeaponRecoil")).Offset + "; muzzle=" + muzzle.position);
    call(combat, "HandleNativeWeaponAim");
    report.AppendLine("Native after aim: offset=" + ((BeachRecoilSpring)get(combat, "nativeWeaponRecoil")).Offset + "; muzzle=" + muzzle.position + "; moved=" + Vector3.Distance(before, muzzle.position).ToString("F8") + "; degrees=" + Quaternion.Angle(beforeRotation, muzzle.rotation).ToString("F5"));
    report.AppendLine("Parents: right=" + right.parent.name + "; left=" + left.parent.name + "; spine=" + spine.parent.name);
}
finally
{
    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
    UnityEngine.Random.state = random;
    Cursor.lockState = cursorLock;
    Cursor.visible = cursorVisible;
}
return report.ToString();
