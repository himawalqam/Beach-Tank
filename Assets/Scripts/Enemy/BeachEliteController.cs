using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Specialist actions compose on EnemyAI's target, navigation, interruption and death ownership.
/// No autonomous Update may attack after EnemyAI suspends the encounter.
/// </summary>
[DisallowMultipleComponent]
public sealed partial class BeachEliteController : MonoBehaviour
{
    [SerializeField]
    private bool dedicatedVisuals;
    [SerializeField]
    private Material conduitMaterial;
    private EnemyAI ai;
    private Health health;
    private Health encounterPlayerHealth;
    private NavMeshAgent agent;
    private EnemyDirector director;
    private PlayerWaterRefuge refuge;
    private BeachEnemyKind kind;
    private bool configured;
    private readonly BeachEliteCycle cycle = new BeachEliteCycle();
    private readonly HitscanWeapon sight = new HitscanWeapon();
    private BeachAttackWarning warning;
    private BeachAttackWarning originWarning;
    private Transform decorations;
    private BeachEnemyKind decorationKind;
    private Health lockedTarget;
    private Vector3 lockedPoint;
    private Renderer[] burrowRenderers;
    private bool[] burrowVisibility;
    private Collider[] burrowColliders;
    private bool[] burrowCollision;
    private bool hidden;
    private Material equipmentMaterial;

    public BeachEnemyKind Kind => kind;
    public int Phase => cycle.Phase;
    public bool OwnsMovement => configured;
    public bool WarningActive => warning != null && warning.gameObject.activeSelf;
    public Health NodeHealth => nodeHealth;
    public int SupportCount => supportCount;
    public bool UsesDedicatedVisuals => dedicatedVisuals;

    private void Awake()
    {
        ai = GetComponent<EnemyAI>();
        health = GetComponent<Health>();
        agent = GetComponent<NavMeshAgent>();
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.OnDeath -= Died;
            health.OnDeath += Died;
        }

        cycle.Reset(1.8f);
        if (configured && IsLiving(health) && IsLiving(nodeHealth)) SetNodeVisible(true);
    }

    public void Configure(BeachEnemyKind value, EnemyDirector owner, PlayerWaterRefuge playerRefuge)
    {
        Cancel();
        kind = value;
        director = owner;
        refuge = playerRefuge;
        encounterPlayerHealth = owner != null ? owner.CombatPlayerHealth : playerRefuge != null ? playerRefuge.GetComponent<Health>() : TargetHealth;
        configured = BeachThreatPlan.IsSpecialist(kind);
        enabled = configured;
        if (decorations != null) decorations.gameObject.SetActive(configured);
        if (!configured) return;
        if (decorations != null && decorationKind != kind)
        {
            decorations.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(decorations.gameObject);
            else DestroyImmediate(decorations.gameObject);
            decorations = null;
            nodeHealth = null;
            nodeCollider = null;
            nodeRenderer = null;
        }

        if (decorations == null) BuildSilhouette();
        health.SetEncounterMaxHealth(kind == BeachEnemyKind.ConduitWarden ? 95f : kind == BeachEnemyKind.SiegeBomber ? 110f : 100f);
        if (nodeHealth != null)
        {
            nodeHealth.ResetHealth();
            SetNodeVisible(true);
        }

        ai.BindElite(this);
        cycle.Reset(1.8f);
    }

    public void Cancel()
    {
        ClearSupport();
        HideWarnings();
        RestoreBurrowBody();
        lockedTarget = null;
        cycle.Reset(2.4f);
        if (ai != null) ai.EndSpecialAttack();
    }

    private void Died()
    {
        Cancel();
        SetNodeVisible(false);
    }

    private void OnDisable()
    {
        if (health != null) health.OnDeath -= Died;
        Cancel();
        SetNodeVisible(false);
    }

    public bool Tick(float delta, bool targetConcealed)
    {
        if (!configured) return false;
        if (!enabled)
        {
            Cancel();
            ai.BossActionStop();
            return true;
        }
        if (!ai.isActiveAndEnabled || ai.OperationInterrupted || health.IsDead || health.CurrentHealth <= 0f || encounterPlayerHealth != null && !IsLiving(encounterPlayerHealth) || delta <= 0f || Time.timeScale <= 0f)
        {
            Cancel();
            return true;
        }

        // A facility stays a legal siege target while the player takes water refuge.
        bool facility = kind == BeachEnemyKind.SiegeBomber && director != null && IsLiving(director.ProtectedFacility);
        if (targetConcealed && !facility)
        {
            Cancel();
            ai.BossActionStop();
            return true;
        }

        if (kind == BeachEnemyKind.ConduitWarden) TickWarden(delta);
        else if (kind == BeachEnemyKind.SiegeBomber) TickSiege(delta);
        else TickBurrow(delta);
        return true;
    }

    private static bool IsLiving(Health value) => value != null && value.gameObject.activeInHierarchy && !value.IsDead && value.CurrentHealth > 0f;

    private Health TargetHealth
    {
        get
        {
            var target = ai.CombatTarget;
            return target != null ? target.GetComponent<Health>() : null;
        }
    }

    private bool ClearLine(Health target)
    {
        if (!IsLiving(target)) return false;
        Vector3 from = transform.position + Vector3.up * 0.8f;
        Vector3 to = target.transform.position + Vector3.up * 0.8f;
        RaycastHit hit;
        return !sight.TryGetHit(new Ray(from, to - from), Vector3.Distance(from, to), Physics.DefaultRaycastLayers, transform, out hit)
            || hit.collider.transform.IsChildOf(target.transform);
    }

    private Vector3 GroundPoint(Vector3 point)
    {
        NavMeshHit ground;
        return NavMesh.SamplePosition(point, out ground, 6f, agent.areaMask) ? ground.position : point;
    }

    private void HideWarnings()
    {
        // Immediate deactivation also clears warnings while scaled time is paused.
        if (warning != null) warning.gameObject.SetActive(false);
        if (originWarning != null) originWarning.gameObject.SetActive(false);
    }

    private void BuildSilhouette()
    {
        var root = new GameObject("Specialist silhouette");
        decorationKind = kind;
        decorations = root.transform;
        decorations.SetParent(transform, false);
        Vector3 scale = transform.lossyScale;
        decorations.localScale = new Vector3(1f / Mathf.Max(0.001f, Mathf.Abs(scale.x)), 1f / Mathf.Max(0.001f, Mathf.Abs(scale.y)), 1f / Mathf.Max(0.001f, Mathf.Abs(scale.z)));
        if (dedicatedVisuals)
        {
            if (kind == BeachEnemyKind.ConduitWarden) BuildNode();
            return;
        }

        if (kind == BeachEnemyKind.ConduitWarden)
        {
            Part("Fork mast left", PrimitiveType.Cube, new Vector3(-0.7f, 0.65f, 0f), new Vector3(0.18f, 1.8f, 0.22f));
            Part("Fork mast right", PrimitiveType.Cube, new Vector3(0.7f, 0.65f, 0f), new Vector3(0.18f, 1.8f, 0.22f));
            Part("Cross conductor", PrimitiveType.Cube, new Vector3(0f, 1.25f, 0f), new Vector3(1.6f, 0.16f, 0.22f));
            BuildNode();
        }
        else if (kind == BeachEnemyKind.SiegeBomber)
        {
            for (int i = 0; i < 3; i++)
            {
                var barrel = Part("Raised siege barrel " + i, PrimitiveType.Cylinder, new Vector3((i - 1) * 0.42f, 0.8f, -0.35f), new Vector3(0.28f, 0.9f, 0.28f));
                barrel.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            }

            Part("Wide mortar rack", PrimitiveType.Cube, new Vector3(0f, 0.2f, -0.35f), new Vector3(1.8f, 0.35f, 0.6f));
        }
        else
        {
            var drill = Part("Forward digging wedge", PrimitiveType.Cube, new Vector3(0f, 0f, 0.8f), new Vector3(1.4f, 0.45f, 0.8f));
            drill.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            for (int i = 0; i < 3; i++)
            {
                var fin = Part("Dorsal digging fin " + i, PrimitiveType.Cube, new Vector3(0f, 1.15f, 0.25f - i * 0.5f), new Vector3(0.16f, 0.9f, 0.55f));
                fin.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
            }
        }
    }

    private GameObject Part(string title, PrimitiveType shape, Vector3 position, Vector3 scale, bool hittable = false)
    {
        var part = GameObject.CreatePrimitive(shape);
        part.name = title;
        part.transform.SetParent(decorations, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.layer = gameObject.layer;
        var collider = part.GetComponent<Collider>();
        collider.enabled = hittable;
        var renderer = part.GetComponent<Renderer>();
        if (equipmentMaterial == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader != null)
            {
                equipmentMaterial = new Material(shader) { name = "Specialist equipment" };
                equipmentMaterial.SetColor("_BaseColor", new Color32(57, 78, 87, 255));
                equipmentMaterial.SetColor("_Color", new Color32(57, 78, 87, 255));
                equipmentMaterial.SetFloat("_Metallic", 0.3f);
                equipmentMaterial.SetFloat("_Smoothness", 0.25f);
            }
        }
        if (equipmentMaterial != null) renderer.sharedMaterial = equipmentMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return part;
    }
    private void OnDestroy()
    {
        if (equipmentMaterial == null) return;
        if (Application.isPlaying) Destroy(equipmentMaterial);
        else DestroyImmediate(equipmentMaterial);
    }
}
