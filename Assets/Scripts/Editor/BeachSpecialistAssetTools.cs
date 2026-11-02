using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Authors specialist bodies without changing gameplay ownership or opening/saving scenes.</summary>
public static class BeachSpecialistAssetTools
{
    private const string Output = "Assets/Gameplay/TacticalEnemies/Specialists";
    private const string Source = "Assets/ThirdParty/QuaterniusSpecialists/";
    private static readonly string[] States = { "Idle", "Walk", "Attack", "Hit", "Death" };

    private sealed class Definition
    {
        public BeachEnemyKind Kind;
        public string Template;
        public string Model;
        public float Size;
        public string[] Clips;
        public bool Hover;
    }

    private static readonly Definition[] Definitions =
    {
        new Definition
        {
            Kind = BeachEnemyKind.ConduitWarden,
            Template = "Healer",
            Model = "Mechanical/EyeDrone.fbx",
            Size = 1.7f,
            Clips = new[] { "Rig|Idle", "Rig|Idle", "Rig|Attack", "Rig|Hit", "" },
            Hover = true
        },
        new Definition
        {
            Kind = BeachEnemyKind.SiegeBomber,
            Template = "Artillery",
            Model = "Mechanical/QuadShell.fbx",
            Size = 3f,
            Clips = new[] { "Rig|Idle", "Rig|Walk", "Rig|Attack", "Rig|Hit", "Rig|TurnOff" }
        },
        new Definition
        {
            Kind = BeachEnemyKind.BurrowHunter,
            Template = "Leaper",
            Model = "Spider/Spider.fbx",
            Size = 2.2f,
            Clips = new[]
            {
                "HumanArmature|Spider_Idle", "HumanArmature|Spider_Walk", "HumanArmature|Spider_Attack",
                "", "HumanArmature|Spider_Death"
            }
        }
    };

    public static string CreateAssets()
    {
        RequireEditMode();
        foreach (Definition definition in Definitions)
        {
            RequireAsset<GameObject>(Source + definition.Model);
            RequireAsset<GameObject>("Assets/Gameplay/TacticalEnemies/" + definition.Template + ".prefab");
            foreach (string clip in definition.Clips.Where(name => name.Length > 0).Distinct())
            {
                FindClip(definition, clip);
            }
        }

        EnsureFolder(Output);
        var report = new StringBuilder();
        foreach (Definition definition in Definitions)
        {
            CreatePrefab(definition, report);
        }

        return report.ToString();
    }

    public static string BindOpenScene()
    {
        RequireEditMode();
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) throw new InvalidOperationException("No loaded active scene.");
        if (scene.name != BeachSceneFlow.KingdomScene) throw new InvalidOperationException("Specialist models belong only to KingdomBattle.");
        EnemyDirector[] directors = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<EnemyDirector>(true)).ToArray();
        if (directors.Length != 1) throw new InvalidOperationException("Expected one EnemyDirector in active scene: " + scene.path);
        GameObject[] prefabs = Definitions.Select(definition => RequireAsset<GameObject>(PrefabPath(definition))).ToArray();
        var serialized = new SerializedObject(directors[0]);
        SerializedProperty entries = Property(serialized, "tacticalEnemyPrefabs");
        if (entries.arraySize < 8) throw new InvalidOperationException("Active scene does not contain the eight original tactical entries.");
        Object[] originals = Enumerable.Range(0, 8).Select(index => entries.GetArrayElementAtIndex(index).objectReferenceValue).ToArray();
        int required = Definitions.Max(definition => (int)definition.Kind) + 1;
        Undo.RecordObject(directors[0], "Bind specialist enemy prefabs");
        if (entries.arraySize < required) entries.arraySize = required;
        for (int i = 0; i < Definitions.Length; i++)
        {
            entries.GetArrayElementAtIndex((int)Definitions[i].Kind).objectReferenceValue = prefabs[i];
        }

        for (int i = 0; i < originals.Length; i++)
        {
            if (entries.GetArrayElementAtIndex(i).objectReferenceValue != originals[i])
            {
                throw new InvalidOperationException("Original tactical entry changed at " + i);
            }
        }

        serialized.ApplyModifiedProperties();
        PrefabUtility.RecordPrefabInstancePropertyModifications(directors[0]);
        EditorSceneManager.MarkSceneDirty(scene);
        return "Bound specialist entries 8/9/10 on " + scene.path + "; retained original entries 0-7. Scene is dirty and unsaved.";
    }

    private static void CreatePrefab(Definition definition, StringBuilder report)
    {
        string name = definition.Kind.ToString();
        GameObject root = PrefabUtility.LoadPrefabContents("Assets/Gameplay/TacticalEnemies/" + definition.Template + ".prefab");
        try
        {
            if (PrefabUtility.IsPartOfPrefabInstance(root))
            {
                PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            }

            root.name = name;
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            root.transform.localScale = Vector3.one;
            EnemyAI ai = RequireComponent<EnemyAI>(root);
            RequireComponent<Health>(root);
            RequireComponent<ShotFeedback>(root);
            var aiData = new SerializedObject(ai);
            Transform firePoint = Property(aiData, "firePoint").objectReferenceValue as Transform;
            if (firePoint == null) throw new InvalidOperationException(name + " template is missing FirePoint.");
            firePoint.SetParent(root.transform, false);
            StripOldVisuals(root, firePoint);

            GameObject model = Object.Instantiate(RequireAsset<GameObject>(Source + definition.Model), root.transform);
            model.name = "SpecialistModel";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            SetLayer(model, root.layer);
            FindClip(definition, definition.Clips[0]).SampleAnimation(model, 0f);
            Bounds initial = LocalBounds(root.transform, model);
            float dimension = Mathf.Max(initial.size.x, Mathf.Max(initial.size.y, initial.size.z));
            if (dimension < 0.001f) throw new InvalidOperationException("Model bounds are empty: " + definition.Model);
            model.transform.localScale *= definition.Size / dimension;
            Bounds scaled = LocalBounds(root.transform, model);
            model.transform.localPosition -= new Vector3(scaled.center.x, scaled.min.y, scaled.center.z);
            Bounds body = LocalBounds(root.transform, model);
            AssignMaterials(definition, model);

            Animator animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = CreateController(definition, model);
            var controller = (AnimatorController)animator.runtimeAnimatorController;
            ((AnimationClip)controller.layers[0].stateMachine.defaultState.motion).SampleAnimation(model, 0f);
            foreach (Animator other in root.GetComponentsInChildren<Animator>(true))
            {
                if (other == animator) continue;
                other.runtimeAnimatorController = null;
                other.enabled = false;
            }

            aiData.Update();
            Property(aiData, "animatedRig").objectReferenceValue = animator;
            Property(aiData, "firePoint").objectReferenceValue = firePoint;
            string[] fields = { "idleAnimation", "moveAnimation", "attackAnimation", "hitAnimation", "deathAnimation" };
            for (int i = 0; i < fields.Length; i++)
            {
                Property(aiData, fields[i]).stringValue = States[i];
            }

            Property(aiData, "backwardMoveAnimation").stringValue = "Walk";
            aiData.ApplyModifiedPropertiesWithoutUndo();
            firePoint.localPosition = new Vector3(0f, body.center.y, body.max.z + 0.1f);
            firePoint.localRotation = Quaternion.identity;
            ConfigureBody(root, body, definition);
            ConfigureSpecialist(root, definition);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath(definition), out bool success);
            if (!success || saved == null) throw new InvalidOperationException("Could not save " + name);
            report.AppendLine(name + ": " + PrefabPath(definition) + ", body " + body.size.ToString("F3")
                + ", " + (definition.Hover ? "land hover" : "grounded") + ", unlock " + BeachThreatPlan.Unlock(definition.Kind));
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void StripOldVisuals(GameObject root, Transform firePoint)
    {
        var branches = new HashSet<GameObject>();
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            AddVisualBranch(root.transform, renderer.transform, branches);
            if (renderer is SkinnedMeshRenderer skin && skin.rootBone != null)
            {
                AddVisualBranch(root.transform, skin.rootBone, branches);
            }
        }

        foreach (GameObject branch in branches)
        {
            if (firePoint.IsChildOf(branch.transform)) throw new InvalidOperationException("FirePoint is still under an obsolete visual.");
            Object.DestroyImmediate(branch);
        }
    }

    private static void AddVisualBranch(Transform root, Transform visual, HashSet<GameObject> branches)
    {
        if (visual == root) throw new InvalidOperationException("Template has a root renderer; explicit migration required.");
        while (visual.parent != root && visual.parent != null)
        {
            visual = visual.parent;
        }

        if (visual.parent == root) branches.Add(visual.gameObject);
    }

    private static Bounds LocalBounds(Transform root, GameObject model)
    {
        var bounds = new Bounds();
        bool found = false;
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is SkinnedMeshRenderer skin)
            {
                var mesh = new Mesh();
                try
                {
                    skin.BakeMesh(mesh, false);
                    // BakeMesh already includes lossy scale; applying TransformPoint would scale it twice.
                    foreach (Vector3 vertex in mesh.vertices)
                    {
                        Vector3 point = root.InverseTransformPoint(skin.transform.position + skin.transform.rotation * vertex);
                        if (!found)
                        {
                            bounds = new Bounds(point, Vector3.zero);
                            found = true;
                        }
                        else
                        {
                            bounds.Encapsulate(point);
                        }
                    }
                }
                finally
                {
                    Object.DestroyImmediate(mesh);
                }
                continue;
            }
            Bounds local = renderer.localBounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 offset = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
                Vector3 point = root.InverseTransformPoint(renderer.transform.TransformPoint(local.center + Vector3.Scale(local.extents, offset)));
                if (!found)
                {
                    bounds = new Bounds(point, Vector3.zero);
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(point);
                }
            }
        }

        if (!found) throw new InvalidOperationException("No renderers in specialist model.");
        return bounds;
    }

    private static void ConfigureBody(GameObject root, Bounds body, Definition definition)
    {
        CapsuleCollider capsule = RequireComponent<CapsuleCollider>(root);
        // Horizontal capsules cover low, wide creatures without an oversized vertical damage volume.
        bool horizontal = body.size.y < Mathf.Max(body.size.x, body.size.z) * 0.65f;
        capsule.direction = horizontal ? (body.size.x > body.size.z ? 0 : 2) : 1;
        float length = capsule.direction == 0 ? body.size.x : capsule.direction == 2 ? body.size.z : body.size.y;
        float crossSection = capsule.direction == 0 ? Mathf.Min(body.size.y, body.size.z)
            : capsule.direction == 2 ? Mathf.Min(body.size.x, body.size.y) : Mathf.Min(body.size.x, body.size.z);
        capsule.radius = Mathf.Max(0.12f, crossSection * 0.5f);
        capsule.height = Mathf.Max(capsule.radius * 2f, length);
        capsule.center = body.center;
        NavMeshAgent agent = RequireComponent<NavMeshAgent>(root);
        agent.radius = Mathf.Clamp(Mathf.Min(body.size.x, body.size.z) * 0.35f, 0.25f, 0.7f);
        agent.height = Mathf.Max(0.5f, body.size.y);
        agent.baseOffset = definition.Hover ? 0.8f : 0f;
    }

    private static void ConfigureSpecialist(GameObject root, Definition definition)
    {
        EnemyHabitat habitat = RequireComponent<EnemyHabitat>(root);
        var habitatData = new SerializedObject(habitat);
        Property(habitatData, "region").enumValueIndex = (int)EnemyHabitat.Region.Land;
        Property(habitatData, "groundedMovement").boolValue = !definition.Hover;
        Property(habitatData, "unlockChapter").intValue = BeachThreatPlan.Unlock(definition.Kind);
        Property(habitatData, "populationLimit").intValue = 1;
        if (definition.Hover) Property(habitatData, "flightHeightRange").vector2Value = new Vector2(0.7f, 1.1f);
        habitatData.ApplyModifiedPropertiesWithoutUndo();
        var archetypeData = new SerializedObject(RequireComponent<BeachEnemyArchetype>(root));
        Property(archetypeData, "kind").enumValueIndex = (int)definition.Kind;
        archetypeData.ApplyModifiedPropertiesWithoutUndo();
        BeachEliteController elite = root.GetComponent<BeachEliteController>();
        if (elite == null) elite = root.AddComponent<BeachEliteController>();
        var eliteData = new SerializedObject(elite);
        Property(eliteData, "dedicatedVisuals").boolValue = true;
        if (definition.Kind == BeachEnemyKind.ConduitWarden)
        {
            Material core = CreateMaterial(Shader.Find("Universal Render Pipeline/Lit"), "ConduitWarden_Core", new Color(0.025f, 0.22f, 0.75f), false);
            Property(eliteData, "conduitMaterial").objectReferenceValue = core;
        }
        eliteData.ApplyModifiedPropertiesWithoutUndo();
        if (root.GetComponent<BeachElitePresentation>() == null) root.AddComponent<BeachElitePresentation>();
    }

    private static AnimatorController CreateController(Definition definition, GameObject model)
    {
        string path = Output + "/" + definition.Kind + ".controller";
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        for (int i = 0; i < States.Length; i++)
        {
            FindClip(definition, definition.Clips[0]).SampleAnimation(model, 0f);
            AnimationClip authored = definition.Clips[i].Length > 0 ? Object.Instantiate(FindClip(definition, definition.Clips[i]))
                : CreateRigReaction(model, States[i] == "Death");
            authored.name = definition.Kind + "_" + States[i];
            authored.legacy = false;
            AnimationUtility.SetAnimationEvents(authored, Array.Empty<AnimationEvent>());
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(authored);
            settings.loopTime = i < 2;
            settings.loopBlend = i < 2;
            AnimationUtility.SetAnimationClipSettings(authored, settings);
            if (!definition.Hover) GroundMotion(model, authored);
            AnimationClip clip = WriteAsset(authored, Output + "/" + authored.name + ".anim");
            AnimatorState state = machine.states.Select(child => child.state).FirstOrDefault(candidate => candidate.name == States[i]);
            if (state == null) state = machine.AddState(States[i], new Vector3(240f, 60f + i * 65f));
            state.motion = clip;
            state.writeDefaultValues = true;
            state.speed = 1f;
            if (i == 0) machine.defaultState = state;
            EditorUtility.SetDirty(state);
        }

        EditorUtility.SetDirty(machine);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssetIfDirty(controller);
        return controller;
    }

    private static void GroundMotion(GameObject model, AnimationClip clip)
    {
        var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(renderer => renderer.rootBone != null);
        Transform motionRoot = skin.rootBone;
        while (motionRoot.parent != model.transform && motionRoot.parent != null)
        {
            motionRoot = motionRoot.parent;
        }
        string path = AnimationUtility.CalculateTransformPath(motionRoot, model.transform);
        var vertical = new AnimationCurve();
        int frames = Mathf.Max(1, Mathf.CeilToInt(clip.length * 30f));
        float worldScale = model.transform.lossyScale.y;
        for (int frame = 0; frame <= frames; frame++)
        {
            float time = clip.length * frame / frames;
            clip.SampleAnimation(model, time);
            Bounds body = LocalBounds(model.transform.parent, model);
            vertical.AddKey(time, motionRoot.localPosition.y - body.min.y / worldScale);
        }
        for (int key = 0; key < vertical.length; key++)
        {
            AnimationUtility.SetKeyLeftTangentMode(vertical, key, AnimationUtility.TangentMode.Linear);
            AnimationUtility.SetKeyRightTangentMode(vertical, key, AnimationUtility.TangentMode.Linear);
        }
        // Only the common skeleton's vertical translation changes; all authored joint poses remain intact.
        clip.SetCurve(path, typeof(Transform), "m_LocalPosition.y", vertical);
    }

    private static AnimationClip CreateRigReaction(GameObject model, bool death)
    {
        SkinnedMeshRenderer skin = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(renderer => renderer.rootBone != null);
        if (skin == null) throw new InvalidOperationException("Cannot author reaction without a skinned rig: " + model.name);
        Transform rig = skin.rootBone;
        string path = AnimationUtility.CalculateTransformPath(rig, model.transform);
        Vector3 angles = rig.localEulerAngles;
        var clip = new AnimationClip { frameRate = 30f };
        float duration = death ? 0.8f : 0.24f;
        AnimationCurve pitch = death ? AnimationCurve.EaseInOut(0f, angles.x, duration, angles.x + 75f)
            : new AnimationCurve(new Keyframe(0f, angles.x), new Keyframe(0.09f, angles.x - 12f), new Keyframe(duration, angles.x));
        clip.SetCurve(path, typeof(Transform), "localEulerAnglesRaw.x", pitch);
        clip.SetCurve(path, typeof(Transform), "localEulerAnglesRaw.y", AnimationCurve.Constant(0f, duration, angles.y));
        clip.SetCurve(path, typeof(Transform), "localEulerAnglesRaw.z", AnimationCurve.Constant(0f, duration, angles.z));
        return clip;
    }

    private static AnimationClip FindClip(Definition definition, string name)
    {
        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(Source + definition.Model).OfType<AnimationClip>()
            .FirstOrDefault(candidate => candidate.name == name);
        if (clip == null) throw new InvalidOperationException("Missing actual source motion " + name + " in " + definition.Model);
        return clip;
    }

    private static void AssignMaterials(Definition definition, GameObject model)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) throw new InvalidOperationException("URP Lit shader is unavailable.");
        bool spider = definition.Kind == BeachEnemyKind.BurrowHunter;
        Material body = CreateMaterial(shader, definition.Kind + "_Body", spider ? new Color(0.16f, 0.19f, 0.24f) : Color.white, !spider);
        Material marking = spider ? CreateMaterial(shader, definition.Kind + "_Marking", new Color(0.65f, 0.06f, 0.035f), false) : body;
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] slots = renderer.sharedMaterials;
            for (int i = 0; i < slots.Length; i++)
            {
                string original = slots[i] != null ? slots[i].name : "";
                slots[i] = spider && (original.Contains(".001") || i == 1) ? marking : body;
            }

            renderer.sharedMaterials = slots;
        }
    }

    private static Material CreateMaterial(Shader shader, string name, Color color, bool textured)
    {
        var material = new Material(shader) { name = name };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", textured ? 0.32f : 0.25f);
        material.SetFloat("_Metallic", textured ? 0.25f : 0.05f);
        if (textured)
        {
            material.SetTexture("_BaseMap", RequireAsset<Texture2D>(Source + "Mechanical/Enemies_BaseColor.png"));
            material.SetTexture("_EmissionMap", RequireAsset<Texture2D>(Source + "Mechanical/Enemies_Emissive.png"));
            material.SetColor("_EmissionColor", Color.white * 1.1f);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }

        return WriteAsset(material, Output + "/" + name + ".mat");
    }

    private static T WriteAsset<T>(T authored, string path) where T : Object
    {
        T existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(authored, path);
            existing = authored;
        }
        else
        {
            EditorUtility.CopySerialized(authored, existing);
            Object.DestroyImmediate(authored);
            EditorUtility.SetDirty(existing);
        }

        AssetDatabase.SaveAssetIfDirty(existing);
        return existing;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int separator = path.LastIndexOf('/');
        string parent = path.Substring(0, separator);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(separator + 1));
    }

    private static void SetLayer(GameObject root, int layer)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = layer;
        }
    }

    private static T RequireAsset<T>(string path) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new InvalidOperationException("Missing " + typeof(T).Name + " at " + path);
        return asset;
    }

    private static T RequireComponent<T>(GameObject root) where T : Component
    {
        T component = root.GetComponent<T>();
        if (component == null) throw new InvalidOperationException(root.name + " is missing template component " + typeof(T).Name);
        return component;
    }

    private static SerializedProperty Property(SerializedObject serialized, string field)
    {
        return serialized.FindProperty(field) ?? throw new InvalidOperationException(serialized.targetObject.name + " has no serialized field " + field);
    }

    private static string PrefabPath(Definition definition) => Output + "/" + definition.Kind + ".prefab";

    private static void RequireEditMode()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Specialist authoring requires Edit Mode.");
    }
}
