using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// CC0 enemy visuals and a bounded water contact effect; gameplay components stay on their original roots.
/// </summary>
public static class BeachEnemyWaterSetup
{
    private const string Art = "Assets/ThirdParty/CoastalEnemyDetail/";
    private const string Output = "Assets/Gameplay/TacticalEnemies/CoastalDetail/";
    private const string Water = "Assets/Resources/BeachCombat/";

    [MenuItem("Tools/Beach Game/Install Detailed Enemies And Water Impact")]
    private static void Menu() => Debug.Log(Install());

    [MenuItem("Tools/Beach Game/Repair Detailed Enemy Locomotion")]
    private static void RepairMenu() => Debug.Log(RepairLocomotion());

    public static string RepairLocomotion()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        Controller();
        foreach (string kind in new[] { "Shooter", "Shield" })
        {
            string path = "Assets/Gameplay/TacticalEnemies/" + kind + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                ConfigureGroundMovement(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        AssetDatabase.SaveAssets();
        return "Detailed enemies use four-way directional locomotion and ground movement; existing visuals and combat settings retained.";
    }

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        System.IO.Directory.CreateDirectory(Output);
        System.IO.Directory.CreateDirectory(Water);
        AssetDatabase.Refresh();
        Rig(Art + "BekMinch/bek minch.fbx");
        Rig(Art + "ShockBot/Shock Bot.fbx");
        Controller();
        foreach (string kind in new[] { "Shooter", "Shield" })
        {
            string path = "Assets/Gameplay/TacticalEnemies/" + kind + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                ConfigureVisual(root, kind == "Shooter" ? 0 : 3);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        WaterImpact();
        AssetDatabase.SaveAssets();
        return "Shooter / Shield CC0 humanoid visuals replaced; WaterImpact authored (22 particles, 12 pooled bursts).";
    }

    private static void Rig(string path)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        string[] human = {
            "Hips",
            "LeftUpperLeg",
            "LeftLowerLeg",
            "LeftFoot",
            "RightUpperLeg",
            "RightLowerLeg",
            "RightFoot",
            "Spine",
            "Chest",
            "Neck",
            "Head",
            "LeftShoulder",
            "LeftUpperArm",
            "LeftLowerArm",
            "LeftHand",
            "RightShoulder",
            "RightUpperArm",
            "RightLowerArm",
            "RightHand"
        };
        string[] bones = {
            "Hips",
            "Left leg",
            "Left knee",
            "Left ankle",
            "Right leg",
            "Right knee",
            "Right ankle",
            "Spine",
            "Chest",
            "Neck",
            "Head",
            "Left shoulder",
            "Left arm",
            "Left elbow",
            "Left wrist",
            "Right shoulder",
            "Right arm",
            "Right elbow",
            "Right wrist"
        };
        var mapping = new HumanBone[human.Length];
        for (int i = 0; i < human.Length; i++)
        {
            mapping[i] = new HumanBone {
                humanName = human[i],
                boneName = bones[i],
                limit = new HumanLimit {
                    useDefaultValues = true
                }
            };
        }

        var description = new HumanDescription {
            human = mapping,
            skeleton = model.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray(),
            upperArmTwist = 0.5f,
            lowerArmTwist = 0.5f,
            upperLegTwist = 0.5f,
            lowerLegTwist = 0.5f,
            armStretch = 0.05f,
            legStretch = 0.05f
        };
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.humanDescription = description;
        importer.optimizeGameObjects = false;
        importer.importAnimation = false;
        importer.SaveAndReimport();
        var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
        {
            throw new InvalidOperationException("Invalid humanoid avatar: " + path);
        }
    }

    private static Texture2D Map(string path, bool normal = false, bool linear = false)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(Art + path);
        if (importer == null) throw new InvalidOperationException("Missing model map: " + path);
        importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = !normal && !linear;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.Compressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(Art + path);
    }

    private static Material Surface(string name, string color, string normal, string metallic = null, string emission = null)
    {
        string path = Output + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.SetTexture("_BaseMap", Map(color));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_BumpMap", Map(normal, true));
        mat.EnableKeyword("_NORMALMAP");
        mat.SetFloat("_Smoothness", 0.24f);
        if (metallic != null)
        {
            mat.SetTexture("_MetallicGlossMap", Map(metallic, false, true));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Metallic", 0.7f);
        }

        if (emission != null)
        {
            mat.SetTexture("_EmissionMap", Map(emission));
            mat.SetColor("_EmissionColor", new Color(0.45f, 0.8f, 1f));
            mat.EnableKeyword("_EMISSION");
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void Controller()
    {
        string path = Output + "CoastalHumanoid.controller";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        }

        string[] states = { "Idle", "Move", "Attack", "Hit", "Die" };
        string[] clips = { "Idle_guard_ar", "WalkFront_Shoot_ar", "Shoot_SingleShot_AR", "Shoot_SingleShot_AR", "Die" };
        for (int i = 0; i < states.Length; i++)
        {
            string clipPath = "Assets/SciFiWarriorPBRHPPolyart/Animations/" + clips[i] + ".fbx";
            var clip = AssetDatabase.LoadAllAssetsAtPath(clipPath).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
            if (clip == null || !clip.isHumanMotion) throw new InvalidOperationException("Missing human motion: " + clipPath);
            var state = controller.layers[0].stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == states[i]);
            if (state == null)
            {
                state = controller.layers[0].stateMachine.AddState(states[i]);
            }

            state.motion = i == 3 ? Flinch() : clip;
            state.speed = 1f;
            state.iKOnFeet = i < 2;
            if (i == 1)
            {
                DirectionalMove(controller, state);
            }

            if (i == 0)
            {
                controller.layers[0].stateMachine.defaultState = state;
            }
        }

        EditorUtility.SetDirty(controller);
    }

    private static void DirectionalMove(AnimatorController controller, AnimatorState state)
    {
        foreach (string parameter in new[] { "MoveX", "MoveZ" })
        {
            if (!controller.parameters.Any(p => p.name == parameter))
            {
                controller.AddParameter(parameter, AnimatorControllerParameterType.Float);
            }
        }

        var tree = AssetDatabase.LoadAllAssetsAtPath(Output + "CoastalHumanoid.controller").OfType<BlendTree>().FirstOrDefault(t => t.name == "CoastalDirectionalMove");
        if (tree == null)
        {
            tree = new BlendTree {
                name = "CoastalDirectionalMove"
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
        }

        tree.blendType = BlendTreeType.SimpleDirectional2D;
        tree.blendParameter = "MoveX";
        tree.blendParameterY = "MoveZ";
        tree.useAutomaticThresholds = false;
        string[] names = {
            "Idle_guard_ar",
            "WalkFront_Shoot_ar",
            "WalkBack_Shoot_ar",
            "WalkLeft_Shoot_ar",
            "WalkRight_Shoot_ar"
        };
        Vector2[] positions = { Vector2.zero, Vector2.up, Vector2.down, Vector2.left, Vector2.right };
        var children = new ChildMotion[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/SciFiWarriorPBRHPPolyart/Animations/" + names[i] + ".fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            if (!clip.isHumanMotion || !clip.isLooping)
            {
                throw new InvalidOperationException("Directional motion must be looping humanoid: " + names[i]);
            }

            children[i] = new ChildMotion {
                motion = clip,
                position = positions[i],
                timeScale = 1
            };
        }

        tree.children = children;
        state.motion = tree;
        EditorUtility.SetDirty(tree);
        EditorUtility.SetDirty(state);
    }

    private static void ConfigureGroundMovement(GameObject root)
    {
        var habitat = new SerializedObject(root.GetComponent<EnemyHabitat>());
        habitat.FindProperty("groundedMovement").boolValue = true;
        habitat.ApplyModifiedPropertiesWithoutUndo();
        var ai = new SerializedObject(root.GetComponent<EnemyAI>());
        ai.FindProperty("hoverBobAmplitude").floatValue = 0;
        ai.ApplyModifiedPropertiesWithoutUndo();
        root.GetComponent<UnityEngine.AI.NavMeshAgent>().baseOffset = 0;
    }

    private static AnimationClip Flinch()
    {
        string path = Output + "CoastalFlinch.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip != null) return clip;
        var idle = AssetDatabase.LoadAllAssetsAtPath("Assets/SciFiWarriorPBRHPPolyart/Animations/Idle_guard_ar.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
        clip = new AnimationClip {
            name = "CoastalFlinch",
            frameRate = 30
        };
        foreach (var binding in AnimationUtility.GetCurveBindings(idle))
        {
            float value = AnimationUtility.GetEditorCurve(idle, binding).Evaluate(0);
            float bend = binding.propertyName == "Spine Front-Back" ? -0.12f : binding.propertyName == "Chest Front-Back" ? -0.18f : binding.propertyName == "Head Nod Down-Up" ? -0.12f : 0;
            var curve = new AnimationCurve(new Keyframe(0, value), new Keyframe(0.07f, value + bend), new Keyframe(0.3f, value));
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    public static void ConfigureVisual(GameObject root, int kind)
    {
        if (kind != 0 && kind != 3) return;
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Output + "CoastalHumanoid.controller");
        if (controller == null) return;
        if (PrefabUtility.IsPartOfPrefabInstance(root))
        {
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }

        var ai = new SerializedObject(root.GetComponent<EnemyAI>());
        var muzzle = (Transform)ai.FindProperty("firePoint").objectReferenceValue;
        if (muzzle != null)
        {
            muzzle.SetParent(root.transform, true);
        }

        foreach (Transform child in root.transform.Cast<Transform>().ToArray())
        {
            if (child != muzzle)
            {
                UnityEngine.Object.DestroyImmediate(child.gameObject);
            }
        }

        bool fish = kind == 0;
        string path = Art + (fish ? "BekMinch/bek minch.fbx" : "ShockBot/Shock Bot.fbx");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
        try
        {
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var renderer = model.GetComponentInChildren<SkinnedMeshRenderer>();
            float height = root.GetComponent<CapsuleCollider>().height;
            float scale = height / renderer.bounds.size.y;
            float bottom = renderer.bounds.min.y;
            if (fish)
            {
                var skin = Surface("Fishman", "BekMinch/bek_c.png", "BekMinch/bek_n.png");
                skin.SetFloat("_WorkflowMode", 0);
                skin.SetTexture("_SpecGlossMap", Map("BekMinch/bek_spec.png", false, true));
                skin.EnableKeyword("_SPECULAR_SETUP");
                skin.EnableKeyword("_METALLICSPECGLOSSMAP");
                EditorUtility.SetDirty(skin);
                renderer.sharedMaterials = new[] { skin };
            }
            else
            {
                var gun = Surface(
                    "RobotGun",
                    "ShockBot/Textures/cool gun albedo weathered.png",
                    "ShockBot/Textures/cool gun weathered normal.png",
                    null,
                    "ShockBot/Textures/cool gun emit.png"
                );
                var body = Surface(
                    "RobotArmor",
                    "ShockBot/Textures/shockbot albedo.png",
                    "ShockBot/Textures/shockbot normals.png",
                    "ShockBot/Textures/shockbot metallic.png",
                    "ShockBot/Textures/shockbot emit.png"
                );
                renderer.sharedMaterials = new[] { body, body, body };
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
                {
                    r.sharedMaterial = gun;
                }

                var back = model.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "gun back");
                if (back != null)
                {
                    UnityEngine.Object.DestroyImmediate(back.gameObject);
                }
            }

            foreach (Transform child in model.transform.Cast<Transform>().ToArray())
            {
                child.SetParent(root.transform, false);
                child.localScale *= scale;
                child.localPosition += Vector3.up * (-bottom * scale);
            }

            var animator = root.GetComponent<Animator>();
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().First();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            AttachWeapon(root, animator, muzzle, fish);
            ConfigureGroundMovement(root);
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(model);
        }
    }

    private static void AttachWeapon(GameObject root, Animator animator, Transform muzzle, bool fish)
    {
        var bones = root.GetComponentsInChildren<Transform>();
        var positions = bones.Select(t => t.localPosition).ToArray();
        var rotations = bones.Select(t => t.localRotation).ToArray();
        var scales = bones.Select(t => t.localScale).ToArray();
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.Rebind();
        animator.Play("Idle", 0, 0);
        animator.Update(0);
        var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        Transform gun;
        if (fish)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/Weapons/AssaultRifle2_1.prefab");
            var rifle = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(rifle, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            gun = rifle.transform;
            gun.name = "Fishman rifle";
            gun.SetParent(hand, false);
            gun.rotation = root.transform.rotation;
        }
        else
        {
            gun = root.GetComponentsInChildren<Transform>().First(t => t.name == "gun hand");
            gun.SetParent(hand, false);
            gun.rotation = root.transform.rotation * Quaternion.FromToRotation(Vector3.right, Vector3.forward);
        }

        float desiredScale = fish ? 0.85f : 0.85f / gun.GetComponent<MeshFilter>().sharedMesh.bounds.size.x;
        Vector3 parentScale = hand.lossyScale;
        gun.localScale = new Vector3(desiredScale / parentScale.x, desiredScale / parentScale.y, desiredScale / parentScale.z);
        gun.position = hand.position + root.transform.forward * (fish ? 0.03f : 0.2f);
        if (muzzle != null)
        {
            muzzle.SetParent(gun, false);
            muzzle.localPosition = fish ? new Vector3(0, 0.08f, 0.42f) : new Vector3(gun.GetComponent<MeshFilter>().sharedMesh.bounds.max.x, 0, 0);
            muzzle.localRotation = fish ? Quaternion.identity : Quaternion.FromToRotation(Vector3.forward, Vector3.right);
        }
        // Save the source rest pose; the weapon offset was fitted to the actual retargeted guard pose.
        for (int i = 0; i < bones.Length; i++)
        {
            if (bones[i] == gun || bones[i] == muzzle) continue;
            bones[i].localPosition = positions[i];
            bones[i].localRotation = rotations[i];
            bones[i].localScale = scales[i];
        }

        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
    }

    private static ParticleSystem Layer(
        GameObject root,
        string name,
        string map,
        int count,
        float life,
        float size,
        float speed,
        float angle,
        Color color
    )
    {
        string path = Water + "WaterImpact_" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/KenneyParticles/" + map + ".png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1);
            mat.SetFloat("_Blend", 0);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = 3000;
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.SetFloat("_Cull", (float)CullMode.Off);
        EditorUtility.SetDirty(mat);
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = life;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.65f, size);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startColor = color;
        main.maxParticles = count;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.radius = 0.035f;
        shape.angle = angle;
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0, 1) });
        fade.color = gradient;
        var growth = ps.sizeOverLifetime;
        growth.enabled = true;
        growth.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, 1.4f));
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.maxParticleSize = 0.5f;
        return ps;
    }

    private static void WaterImpact()
    {
        var root = new GameObject("WaterImpact");
        try
        {
            var drops = Layer(root, "Droplets", "circle_05", 16, 0.65f, 0.095f, 2.8f, 25, new Color(0.68f, 0.92f, 1, 0.92f));
            var main = drops.main;
            main.gravityModifier = 0.75f;
            var foam = Layer(root, "Foam", "smoke_02", 5, 0.55f, 0.32f, 0.85f, 75, new Color(0.93f, 0.99f, 1, 0.9f));
            var ripple = Layer(root, "Ripple", "circle_03", 1, 0.85f, 0.9f, 0, 0, new Color(0.7f, 0.94f, 1, 0.7f));
            var shape = ripple.shape;
            shape.enabled = false;
            var growth = ripple.sizeOverLifetime;
            growth.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.25f, 1, 1.8f));
            ripple.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
            PrefabUtility.SaveAsPrefabAsset(root, Water + "WaterImpact.prefab");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
