using System;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
// Disposable real-Animator fixtures; invoked explicitly, without Play Mode or saving scenes.
public static class BeachWeaponAimValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    public static string Validate(bool enforce)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
        var scene = EditorSceneManager.NewPreviewScene();
        var report = new StringBuilder();
        int checks = 0;
        var camera = new GameObject("Temporary aim camera", typeof(Camera)).GetComponent<Camera>();
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
        try
        {
            // Check actual geometry too: reaching an arbitrarily placed marker must not count as gripping the gun.
            for (int index = 0; index < BeachWeaponCatalog.Count; index++)
            {
                var gun = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BeachStylizedGunSetup.ModelPath(index)));
                try
                {
                    float nearest = float.MaxValue;
                    var grip = gun.transform.Find("LeftHandGrip");
                    foreach (var mf in gun.GetComponentsInChildren<MeshFilter>())
                    {
                        foreach (var v in mf.sharedMesh.vertices)
                        {
                            nearest = Mathf.Min(nearest, Vector3.Distance(grip.position, mf.transform.TransformPoint(v)));
                        }
                    }

                    if (nearest > 0.06f || gun.GetComponentsInChildren<Collider>().Length != 0)
                    {
                        throw new InvalidOperationException(index + " Foregrip contact/collider: " + nearest);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(gun);
                }
            }

            var sources = BeachUserCharactersSetup.Sources.Select(s => new { slug = s.slug, path = BeachUserCharactersSetup.Output + "User_" + s.slug + "_Player.prefab" });
            foreach (var source in sources)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(source.path);
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                try
                {
                    var a = actor.GetComponent<Animator>();
                    var rig = actor.GetComponent<PlayerWeaponPose>();
                    var combat = actor.GetComponent<PlayerCombat>();
                    var movement = actor.GetComponent<PlayerController>();
                    var animation = actor.GetComponent<PlayerAnimation>();
                    actor.GetComponent<Health>().ResetHealth();
                    Call(combat, "Awake");
                    Call(movement, "Awake");
                    Call(animation, "Awake");
                    // This fixture samples individual clips; graph transitions have their own integration validation.
                    a.SetBool("GraphEnabled", false);
                    Set(combat, "aimCamera", camera);
                    Set(combat, "hitMask", (LayerMask)0);
                    a.Rebind();
                    a.Update(0);
                    for (int weapon = 0; weapon < BeachWeaponCatalog.IronGuard; weapon++)
                    {
                        foreach (var state in new[] {
                            PlayerMovementAnimation.Idle,
                            PlayerMovementAnimation.Walk,
                            PlayerMovementAnimation.Run,
                            PlayerMovementAnimation.Crouch,
                            PlayerMovementAnimation.Jump,
                            PlayerMovementAnimation.Fall
                        })
                        {
                            foreach (string upper in new[] { "Idle_Shoot_Ar", "Shoot_SingleShot_AR", "Shoot_BurstShot_AR", "Shoot_Autoshot_AR" })
                            {
                                foreach (float pitch in new[] { -50f, 0f, 60f })
                                {
                                    combat.ConfigureAdventure(weapon, 1);
                                    Set(movement, "isAiming", false);
                                    var kind = typeof(PlayerController).GetNestedType("MovementState", BindingFlags.NonPublic);
                                    Set(
                                        movement,
                                        "movementState",
                                        Enum.Parse(
                                            kind,
                                            state == PlayerMovementAnimation.Jump ? "Jumping" : state == PlayerMovementAnimation.Fall ? "Falling" : "Grounded"
                                        )
                                    );
                                    camera.transform.position = new Vector3(0, 1.4f, -3);
                                    camera.transform.rotation = Quaternion.Euler(pitch, 0, 0);
                                    animation.StopLayer(1);
                                    for (int frame = 0; frame < 30; frame++)
                                    {
                                        animation.StepLayerWeights(0.02f);
                                        rig.StepPose(0.02f);
                                        a.Play(animation.MovementStateName(state), 0, 0.3f);
                                        a.Play(upper, 1, 0.4f);
                                        a.Update(0.02f);
                                    }

                                    float angle = Vector3.Angle(rig.LeftHandGrip.parent.forward, camera.transform.forward);
                                    float grip = Vector3.Distance(a.GetBoneTransform(HumanBodyBones.LeftHand).position, rig.LeftHandGrip.position);
                                    var contact = actor.GetComponentsInChildren<Transform>().Single(t => t.name == "RightHandContact");
                                    float rightGrip = Vector3.Distance(a.GetBoneTransform(HumanBodyBones.RightHand).position, contact.position);
                                    report.AppendLine(source.slug + "/weapon" + weapon + "/" + state + "/" + upper + "/" + pitch + ": angle=" + angle.ToString("F2") + "; grip=" + grip.ToString("F5") + "; right=" + rightGrip.ToString("F5"));
                                    if (enforce && (angle > 15f || grip > 0.03f || rightGrip > 0.04f)) throw new InvalidOperationException(report.ToString());
                                    checks++;
                                }
                            }
                        }
                    }

                    Set(combat, "<IsReloading>k__BackingField", true);
                    rig.StepPose(1f);
                    if (rig.GripWeight != 0f) throw new InvalidOperationException("Reload hand release");
                    Set(combat, "<IsReloading>k__BackingField", false);
                    rig.StepPose(1f);
                    if (rig.GripWeight != 1f) throw new InvalidOperationException("Reload returns to grip");
                    combat.ConfigureAdventure(0, 1);
                    var visuals = actor.GetComponent<BeachWeaponVisuals>();
                    var oldRenderer = rig.LeftHandGrip.parent.GetComponent<Renderer>();
                    if (visuals == null || visuals.Selected != 0 || oldRenderer != null && oldRenderer.enabled || actor.GetComponentsInChildren<Renderer>().Length == 0)
                    {
                        throw new InvalidOperationException("Replacement rifle unavailable or old rifle still visible");
                    }

                    checks += 3;
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(actor);
                }
            }

            var bank = new BeachProgress(500, crystals: 10);
            if (!bank.BuyWeapon(3) || bank.SelectedWeapon != 3 || bank.Coins != 500 || bank.Crystals != 10 - BeachWeaponCatalog.Cost(3) || bank.BuyWeapon(3))
            {
                throw new InvalidOperationException("Fourth gun purchase");
            }

            var restored = new BeachProgress(bank.Coins, bank.Mastery(0), bank.WeaponMask, bank.SelectedWeapon);
            if (!restored.OwnsWeapon(3) || restored.SelectedWeapon != 3) throw new InvalidOperationException("Gun mask persistence");
            BeachProgress decoded;
            bool future;
            if (!BeachSaveRepository.Decode(BeachSaveRepository.Encode(bank), out decoded, out future) || decoded.SelectedWeapon != 3 || !decoded.OwnsWeapon(3) || decoded.Coins != 500 || decoded.Crystals != bank.Crystals)
            {
                throw new InvalidOperationException("Fourth gun save roundtrip");
            }

            var legacy = new BeachProgress(100, 0, 7, 2);
            if (!legacy.OwnsWeapon(2) || legacy.OwnsWeapon(3) || legacy.SelectedWeapon != 2)
            {
                throw new InvalidOperationException("Legacy inventory unchanged");
            }

            return checks + " standard-character look/fire/grip checks across five shared weapons; Iron Guard uses its native animation validation; no Play Mode\n" + report;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private static void Set(object owner, string field, object value)
    {
        owner.GetType().GetField(field, Hidden).SetValue(owner, value);
    }

    private static void Call(object owner, string method)
    {
        owner.GetType().GetMethod(method, Hidden).Invoke(owner, null);
    }
}
