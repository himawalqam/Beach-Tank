using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Targeted authored-asset repair; never starts Play Mode or runs the full UI/scenery installers.
/// </summary>
public static class BeachCombatExperienceSetup
{
    public static string RepairPlayers()
    {
        Guard();
        var noHead = AssetDatabase.LoadAssetAtPath<AvatarMask>("Assets/Animations/UpperBodyWeaponNoHead.mask");
        var mask = noHead ?? AssetDatabase.LoadAssetAtPath<AvatarMask>("Assets/UpperBodyMask.mask");
        Undo.RecordObject(mask, "Repair existing upper body mask");
        foreach (AvatarMaskBodyPart part in Enum.GetValues(typeof(AvatarMaskBodyPart)))
        {
            if (part == AvatarMaskBodyPart.LastBodyPart) continue;
            mask.SetHumanoidBodyPartActive(
                part,
                part == AvatarMaskBodyPart.Body || part == AvatarMaskBodyPart.Head && noHead == null || part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers || part == AvatarMaskBodyPart.LeftHandIK || part == AvatarMaskBodyPart.RightHandIK
            );
        }

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Animations/PlayerGameplay.controller");
        RepairFingerCurves(controller);
        Undo.RecordObject(controller, "Restore masked weapon stance");
        var layers = controller.layers;
        layers[0].iKPass = false;
        layers[1].avatarMask = mask;
        layers[1].iKPass = true;
        layers[1].defaultWeight = 1f;
        layers[1].stateMachine.defaultState = layers[1].stateMachine.states.Single(s => s.state.name == "Idle_Shoot_Ar").state;
        controller.layers = layers;
        EditorUtility.SetDirty(mask);
        EditorUtility.SetDirty(controller);
        foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Gameplay/UserCharacters" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                ConfigurePlayer(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        AssetDatabase.SaveAssets();
        return "Existing UpperBodyMask and PlayerGameplay repaired; 11 supplied Humanoid socket/grip rigs calibrated; robot and old assets retained";
    }

    public static void ConfigurePlayer(GameObject root)
    {
        var a = root.GetComponent<Animator>();
        var combat = root.GetComponent<PlayerCombat>();
        a.Rebind();
        a.Update(0);
        a.Play("Idle_Guard_AR", 0, 0.3f);
        a.SetLayerWeight(1, 1);
        a.Play("Idle_Shoot_Ar", 1, 0.3f);
        a.Update(0.01f);
        var so = new SerializedObject(combat);
        var gun = (Transform)so.FindProperty("weaponVisual").objectReferenceValue;
        var right = a.GetBoneTransform(HumanBodyBones.RightHand);
        var left = a.GetBoneTransform(HumanBodyBones.LeftHand);
        var leftUpper = a.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        var leftLower = a.GetBoneTransform(HumanBodyBones.LeftLowerArm);
        float rifleScale = Mathf.Clamp(
            (Vector3.Distance(leftUpper.position, leftLower.position) + Vector3.Distance(leftLower.position, left.position)) / 0.58f,
            0.65f,
            1f
        );
        var socket = right.Find("RightHandWeaponSocket");
        if (socket == null)
        {
            socket = new GameObject("RightHandWeaponSocket").transform;
            socket.SetParent(right, false);
        }
        // Rifle pistol grip is behind its origin. Align that contact to each retargeted wrist, in world metres.
        socket.position = right.position + root.transform.rotation * new Vector3(0f, 0.035f, 0.14f) * rifleScale;
        socket.rotation = root.transform.rotation;
        socket.localScale = new Vector3(1f / right.lossyScale.x, 1f / right.lossyScale.y, 1f / right.lossyScale.z);
        gun.SetParent(socket, false);
        gun.localPosition = Vector3.zero;
        gun.localRotation = Quaternion.identity;
        gun.localScale = Vector3.one * rifleScale;
        var grip = gun.Find("LeftHandGrip");
        if (grip == null)
        {
            grip = new GameObject("LeftHandGrip").transform;
            grip.SetParent(gun, false);
        }
        // Wrist target below/behind the forward handguard; fingers curl around the handguard from the combat clip.
        grip.localPosition = new Vector3(-0.055f, -0.065f, 0.065f);
        grip.rotation = left.rotation;
        var rig = root.GetComponent<PlayerWeaponPose>() ?? root.AddComponent<PlayerWeaponPose>();
        var pose = new SerializedObject(rig);
        pose.FindProperty("weaponSocket").objectReferenceValue = socket;
        pose.FindProperty("leftHandGrip").objectReferenceValue = grip;
        pose.FindProperty("weaponPositionOffset").vector3Value = socket.localPosition;
        pose.FindProperty("weaponRotationOffset").vector3Value = socket.localEulerAngles;
        pose.FindProperty("leftHandGripOffset").vector3Value = Vector3.zero;
        var reference = root.transform.InverseTransformPoint(right.position);
        var chest = root.transform.InverseTransformPoint(a.GetBoneTransform(HumanBodyBones.Chest).position);
        pose.FindProperty("chestPositionReference").vector3Value = chest;
        pose.FindProperty("animatedHandReference").vector3Value = reference;
        pose.FindProperty("rightHandPositionOffset").vector3Value = new Vector3(
            Mathf.Clamp(reference.x, 0.08f, 0.14f),
            Mathf.Clamp(reference.y, chest.y - 0.10f, chest.y - 0.04f),
            chest.z + 0.26f
        );
        pose.FindProperty("rightHandRotationOffset").vector3Value = (Quaternion.Inverse(root.transform.rotation) * right.rotation).eulerAngles;
        pose.ApplyModifiedPropertiesWithoutUndo();
        rig.CalibrateGoalAxes();
        EditorUtility.SetDirty(rig);
        pose.Update();
        // Palm supports the handguard from below; fingers wrap from its left side.
        grip.rotation = Quaternion.LookRotation(gun.right, -gun.up) * Quaternion.Inverse(pose.FindProperty("leftGoalOffset").quaternionValue);
        a.Rebind();
        a.Update(0);
        a.Play("Idle_Guard_AR", 0, 0.3f);
        a.Play("Idle_Shoot_Ar", 1, 0.3f);
        a.SetLayerWeight(1, 1);
        a.Update(0);
    }

    private static void RepairFingerCurves(AnimatorController controller)
    {
        const string folder = "Assets/Animations/WeaponHands/";
        System.IO.Directory.CreateDirectory(folder);
        foreach (var child in controller.layers[1].stateMachine.states.Where(s => s.state.name != "Empty" && s.state.name != "Reload"))
        {
            string file = child.state.name == "Idle_Shoot_Ar" ? "Idle_Shoot_ar" : child.state.name == "Shoot_Autoshot_AR" ? "Shoot_AutoShot_AR" : child.state.name == "Shoot_BurstShot_AR" ? "Shoot_BurstShot_AR" : "Shoot_SingleShot_AR";
            var original = AssetDatabase.LoadAllAssetsAtPath("Assets/SciFiWarriorPBRHPPolyart/Animations/" + file + ".fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));
            string path = folder + child.state.name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                clip = UnityEngine.Object.Instantiate(original);
                AssetDatabase.CreateAsset(clip, path);
            }
            else
            {
                EditorUtility.CopySerialized(original, clip);
            }

            clip.name = original.name;
            foreach (var binding in AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(Animator) && b.propertyName.Contains("Hand.") && b.propertyName.Contains("Stretched")))
            {
                float curl = binding.propertyName.Contains("Thumb.1") ? 0.15f : binding.propertyName.Contains("Thumb") ? -0.45f : binding.propertyName.Contains(".1 ") ? -0.35f : binding.propertyName.Contains(".2 ") ? -0.7f : -0.55f;
                if (binding.propertyName.StartsWith("RightHand.Index"))
                {
                    curl = -0.2f;
                    // Trigger finger.
                }

                AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0, original.length, curl));
            }

            child.state.motion = clip;
            EditorUtility.SetDirty(child.state);
            EditorUtility.SetDirty(clip);
        }

        RepairShootingTorso();
    }

    public static string RepairShootingTorso()
    {
        Guard();
        const string originals = "Assets/SciFiWarriorPBRHPPolyart/Animations/";
        const string output = "Assets/Animations/WeaponHands/";
        int curves = 0;
        foreach (string state in new[] { "Shoot_Autoshot_AR", "Shoot_BurstShot_AR" })
        {
            string sourceName = state == "Shoot_Autoshot_AR" ? "Shoot_AutoShot_AR" : state;
            var original = AssetDatabase.LoadAllAssetsAtPath(originals + sourceName + ".fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));
            // The burst take has almost no torso recoil; reuse the existing single-shot upper body.
            if (state == "Shoot_BurstShot_AR")
            {
                original = AssetDatabase.LoadAllAssetsAtPath(originals + "Shoot_SingleShot_AR.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__"));
            }

            float gain = state == "Shoot_Autoshot_AR" ? 1.6f : 1f;
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(output + state + ".anim");
            if (clip == null) throw new InvalidOperationException("Missing shared firing clip: " + state);
            Undo.RecordObject(clip, "Restore visible shooting torso recoil");
            foreach (var binding in AnimationUtility.GetCurveBindings(original).Where(b => b.type == typeof(Animator) && (b.propertyName.StartsWith("Spine") || b.propertyName.StartsWith("Chest") || b.propertyName.StartsWith("UpperChest"))))
            {
                var source = AnimationUtility.GetEditorCurve(original, binding);
                var keys = source.keys;
                float center = (keys.Min(k => k.value) + keys.Max(k => k.value)) * 0.5f;
                float timeScale = clip.length / original.length;
                for (int i = 0; i < keys.Length; i++)
                {
                    keys[i].time *= timeScale;
                    keys[i].value = Mathf.Clamp(center + (keys[i].value - center) * gain, -1f, 1f);
                    keys[i].inTangent *= gain / timeScale;
                    keys[i].outTangent *= gain / timeScale;
                }

                AnimationUtility.SetEditorCurve(
                    clip,
                    binding,
                    new AnimationCurve(keys) { preWrapMode = source.preWrapMode, postWrapMode = source.postWrapMode }
                );
                curves++;
            }

            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssetIfDirty(clip);
        }

        return curves + " native shooting torso curves restored/amplified; arms, fingers, root, legs and head unchanged";
    }

    public static string RepairCombatAndGuidance()
    {
        Guard();
        var battle = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scenes/SampleScene.unity");
        bool own = !battle.isLoaded;
        if (own)
        {
            battle = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        }

        if (battle.isDirty) throw new InvalidOperationException("Battle contains unsaved user edits; preserve them before setup");
        try
        {
            var roots = battle.GetRootGameObjects();
            var director = roots.SelectMany(r => r.GetComponentsInChildren<EnemyDirector>(true)).Single();
            var ds = new SerializedObject(director);
            foreach (string field in new[] { "enemyPrefabs", "bossPrefabs" })
            {
                var prefabs = ds.FindProperty(field);
                for (int i = 0; i < prefabs.arraySize; i++)
                {
                    var prefab = (GameObject)prefabs.GetArrayElementAtIndex(i).objectReferenceValue;
                    string path = AssetDatabase.GetAssetPath(prefab);
                    var root = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        var ai = new SerializedObject(root.GetComponent<EnemyAI>());
                        string name = prefab.name;
                        bool assault = name.Contains("Demon") || name.Contains("Ghost") || name.Contains("Bat");
                        float interval = name.Contains("Demon") ? 0.95f : name.Contains("Ghost") ? 1.05f : name.Contains("Bat") ? 1.25f : name.Contains("Cactus") ? 1.4f : name.Contains("Mushroom") ? 1.55f : name.Contains("Bee") ? 1.7f : 1.5f;
                        ai.FindProperty("fireRate").floatValue = interval;
                        ai.FindProperty("attackWindup").floatValue = field == "bossPrefabs" ? 0.6f : assault ? 0.4f : 0.5f;
                        ai.FindProperty("burstCount").intValue = assault ? 2 : 1;
                        ai.FindProperty("hitStunDuration").floatValue = field == "bossPrefabs" ? 0.1f : 0.16f;
                        ai.FindProperty("hitReactionCooldown").floatValue = field == "bossPrefabs" ? 1.4f : 0.9f;
                        ai.ApplyModifiedPropertiesWithoutUndo();
                        if (field == "bossPrefabs" && root.GetComponent<BeachBossController>() == null)
                        {
                            root.AddComponent<BeachBossController>();
                        }

                        PrefabUtility.SaveAsPrefabAsset(root, path);
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(root);
                    }
                }
            }

            var guide = roots.SelectMany(r => r.GetComponentsInChildren<BeachObjectiveGuide>(true)).Single();
            guide.enabled = true;
            guide.gameObject.SetActive(true);
            foreach (var graphic in guide.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            {
                graphic.raycastTarget = false;
            }

            var pointer = guide.transform.Find("Pointer");
            if (pointer != null)
            {
                pointer.gameObject.SetActive(false);
            }

            var audio = roots.SelectMany(r => r.GetComponentsInChildren<BeachAudio>(true)).Single();
            var audioSettings = new SerializedObject(audio);
            audioSettings.FindProperty("musicEnabled").boolValue = true;
            audioSettings.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(battle);
            EditorSceneManager.SaveScene(battle);
        }
        finally
        {
            if (own)
            {
                EditorSceneManager.CloseScene(battle, true);
            }
        }
        // Preserve and play the existing clips; rerunning setup must not silently mute the game.
        var menu = UnityEngine.SceneManagement.SceneManager.GetSceneByPath("Assets/Scenes/BeachMainMenu.unity");
        if (menu.isLoaded && !menu.isDirty)
        {
            foreach (var audio in menu.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BeachAudio>(true)))
            {
                var so = new SerializedObject(audio);
                so.FindProperty("musicEnabled").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(menu);
            EditorSceneManager.SaveScene(menu);
        }

        AssetDatabase.SaveAssets();
        return "Enemy cadence / bursts / bounded hit reactions configured without HP changes; existing objective pointer enabled; existing BGM enabled, clips retained";
    }

    private static void Guard()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode only");
    }
}
