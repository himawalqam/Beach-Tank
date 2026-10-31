// execute_code body. Reproduces the old assertion with zero recoil and with IK disabled.
if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.Exception("Edit Mode only");
var report = new System.Text.StringBuilder();
var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
System.Func<object, string, object> get = (owner, name) => owner.GetType().GetField(name, flags).GetValue(owner);
System.Action<object, string> call = (owner, name) => owner.GetType().GetMethod(name, flags).Invoke(owner, null);
var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
var catalog = AssetDatabase.LoadAssetAtPath<BeachCharacterCatalog>("Assets/Gameplay/BeachCharacters.asset");
try
{
    var retired = catalog.Find("default");
    report.AppendLine("Current catalog default/Arisa Find result=" + (retired == null ? "null (retired)" : retired.Available.ToString()));
    foreach (string path in new[] { "Assets/Gameplay/UserCharacters/User_arisa_Player.prefab", AssetDatabase.GetAssetPath(catalog.Find("casual").playerPrefab) })
    {
        foreach (int variant in new[] { 0, 1, 2 })
        {
            bool rigEnabled = variant != 1;
            bool runReset = variant == 2;
            var actor = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
            try
            {
                var animator = actor.GetComponent<Animator>();
                var animation = actor.GetComponent<PlayerAnimation>();
                var rig = actor.GetComponent<PlayerWeaponPose>();
                var movement = actor.GetComponent<PlayerController>();
                var combat = actor.GetComponent<PlayerCombat>();
                actor.GetComponent<Health>().ResetHealth();
                call(combat, "Awake"); call(movement, "Awake"); call(animation, "Awake");
                typeof(PlayerController).GetField("movementState", flags).SetValue(movement, System.Enum.Parse(typeof(PlayerController).GetNestedType("MovementState", System.Reflection.BindingFlags.NonPublic), "Grounded"));
                rig.enabled = rigEnabled;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind(); animator.Update(0f);
                if (runReset) animation.ResetForRun();
                animator.Play(animation.MovementStateName(PlayerMovementAnimation.Idle), 0, 0.3f);
                animator.SetLayerWeight(1, 0f); animator.Update(0f);
                rig.StepPose(1f);
                animation.PlayShot(FireMode.Single);
                rig.ReleaseShotPose();
                animator.Update(0f);
                var info = animator.GetCurrentAnimatorStateInfo(0);
                bool armsOnly = animation.Profile != null && animation.Profile.armsOnlyFire;
                bool oldAssertion = armsOnly ? info.IsName(animation.MovementStateName(PlayerMovementAnimation.Idle)) : info.IsName(PlayerAnimation.StandingFireState) && !animator.IsInTransition(0) && Mathf.Abs(info.normalizedTime - 0.1f) < 0.001f;
                report.AppendLine(path + "; IK enabled=" + rigEnabled + "; proper ResetForRun=" + runReset + "; GraphEnabled=" + animator.GetBool("GraphEnabled") + "; profile=" + AssetDatabase.GetAssetPath(animation.Profile) + "; armsOnly=" + armsOnly + "; Standing=" + animation.IsStandingFire + "; baseHash=" + info.shortNameHash + "; isStandingState=" + info.IsName(PlayerAnimation.StandingFireState) + "; normalizedTime=" + info.normalizedTime.ToString("F6") + "; transitioning=" + animator.IsInTransition(0) + "; ShotOffset=" + animator.GetFloat("ShotOffset") + "; new recoil=" + ((BeachRecoilSpring)get(rig, "recoil")).Offset + "; ShotsFired=" + combat.ShotsFired + "; oldAssertion=" + oldAssertion);
            }
            finally { UnityEngine.Object.DestroyImmediate(actor); }
        }
    }
}
finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
return report.ToString();
