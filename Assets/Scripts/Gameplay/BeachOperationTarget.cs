using UnityEngine;

/// <summary>
/// Gun damage and optional overload use the same visible body; overload never gates progression.
/// </summary>
public sealed class BeachOperationTarget : MonoBehaviour, IDamageable
{
    private BeachChapterMission mission;
    private float durability;
    private float maximum;
    private float flash;
    private bool destroyed;
    private Collider body;
    private LineRenderer healthBar;
    private LineRenderer receiverOutline;
    private Renderer[] bodyRenderers;
    private MaterialPropertyBlock properties;

    public int Node { get; private set; }

    public bool BeamOnly => false;

    public float CurrentHealth => destroyed ? 0f : durability;

    public Bounds BodyBounds => body != null ? body.bounds : new Bounds(transform.position + Vector3.up, Vector3.one);

    public void Initialize(BeachChapterMission owner, int node, bool beamOnly, float health)
    {
        mission = owner;
        Node = node;
        maximum = durability = health;
        destroyed = false;
        properties = new MaterialPropertyBlock();
        body = GetComponent<Collider>();
        bodyRenderers = GetComponentsInChildren<Renderer>();
        var root = new GameObject("目标血条");
        root.transform.SetParent(transform, false);
        healthBar = root.AddComponent<LineRenderer>();
        healthBar.useWorldSpace = false;
        healthBar.positionCount = 2;
        healthBar.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
        healthBar.widthMultiplier = 0.18f;
        healthBar.startColor = healthBar.endColor = new Color(1f, 0.65f, 0.2f);
        healthBar.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var ringRoot = new GameObject("过载接受范围");
        ringRoot.transform.SetParent(transform, false);
        receiverOutline = ringRoot.AddComponent<LineRenderer>();
        receiverOutline.useWorldSpace = false;
        receiverOutline.positionCount = 5;
        receiverOutline.sharedMaterial = healthBar.sharedMaterial;
        receiverOutline.widthMultiplier = 0.06f;
        receiverOutline.startColor = receiverOutline.endColor = Color.cyan;
        var bounds = BodyBounds;
        Vector3 min = transform.InverseTransformPoint(bounds.min);
        Vector3 max = transform.InverseTransformPoint(bounds.max);
        receiverOutline.SetPositions(new[] { new Vector3(min.x, 0.12f, min.z), new Vector3(max.x, 0.12f, min.z), new Vector3(max.x, 0.12f, max.z), new Vector3(min.x, 0.12f, max.z), new Vector3(min.x, 0.12f, min.z) });
        RefreshBar();
    }

    public bool OverlapsBeam(Vector3 ground, float radius)
    {
        Bounds bounds = BodyBounds;
        float x = Mathf.Clamp(ground.x, bounds.min.x, bounds.max.x);
        float z = Mathf.Clamp(ground.z, bounds.min.z, bounds.max.z);
        return (ground.x - x) * (ground.x - x) + (ground.z - z) * (ground.z - z) <= radius * radius && Mathf.Abs(ground.y - bounds.min.y) <= 0.8f;
    }

    public void TakeDamage(float amount)
    {
        if (destroyed || mission == null || !mission.CanDamageOperationTarget(Node) || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount))
        {
            return;
        }

        durability = Mathf.Max(0f, durability - amount);
        flash = 0.12f;
        RefreshBar();
        BeachVfx.Play(BeachVfx.Cue.Impact, BodyBounds.center, Vector3.up);
        if (durability > 0f) return;
        if (!mission.OperationFacilityDestroyed(Node))
        {
            durability = 1f;
            RefreshBar();
            return;
        }

        destroyed = true;
        BeachVfx.Play(BeachVfx.Cue.Blast, BodyBounds.center, Vector3.up);
        gameObject.SetActive(false);
    }

    public bool ReceiveBeam(int attack)
    {
        if (destroyed || mission == null || !mission.OperationBeamHit(Node, attack)) return false;
        TakeDamage(60f);
        return true;
    }

    private void RefreshBar()
    {
        if (healthBar == null) return;
        float y = transform.InverseTransformPoint(BodyBounds.max).y + 0.25f;
        healthBar.SetPosition(0, new Vector3(-1f, y, 0));
        healthBar.SetPosition(1, new Vector3(-1f + 2f * durability / maximum, y, 0));
    }

    private void Update()
    {
        if (flash <= 0f) return;
        flash -= Time.deltaTime;
        foreach (var renderer in bodyRenderers)
        {
            if (renderer != null && !(renderer is LineRenderer))
            {
                if (flash <= 0f)
                {
                    renderer.SetPropertyBlock(null);
                }
                else
                {
                    renderer.GetPropertyBlock(properties);
                    properties.SetColor("_EmissionColor", Color.white * 2f);
                    renderer.SetPropertyBlock(properties);
                }
            }
        }
    }
}
