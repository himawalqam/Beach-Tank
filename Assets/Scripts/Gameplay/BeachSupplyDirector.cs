using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

/// <summary>
/// One reused beacon, scaled-time scheduling and proximity pickup; no projectile/physics pool.
/// </summary>
[DisallowMultipleComponent]
public sealed class BeachSupplyDirector : MonoBehaviour
{
    [SerializeField]
    private BeachRunController owner;
    [SerializeField]
    private PlayerController player;
    [SerializeField]
    private PlayerCombat combat;
    [SerializeField]
    private WaterRefugeZone waterZone;
    [SerializeField]
    private ArenaBoundary arena;
    [SerializeField]
    private Material beamMaterial;
    [SerializeField, Min(1f)]
    private float firstDelay = 45f;
    [SerializeField]
    private Vector2 repeatDelay = new Vector2(60f, 90f);
    private Transform beacon;
    private LineRenderer core;
    private LineRenderer halo;
    private LineRenderer ring;
    private readonly Vector3[] ringPoints = new Vector3[33];
    private NavMeshPath path;
    private Vector3 ground;
    private float nextAt;
    private float cooldownUntil;
    private bool active;
    private bool available;
    private bool opened;

    public bool HasBeacon => available && !opened;

    public Vector3 Position => ground;

    public bool CanCollect
    {
        get
        {
            if (!HasBeacon || player == null) return false;
            Vector3 delta = player.transform.position - ground;
            return new Vector2(delta.x, delta.z).sqrMagnitude <= 2.5f * 2.5f && Mathf.Abs(delta.y) < 3f;
        }
    }

    public void BindPlayer(PlayerController avatar, PlayerCombat weapon)
    {
        player = avatar;
        combat = weapon;
    }

    public void BeginRun()
    {
        StopRun();
        active = true;
        cooldownUntil = Time.time;
        nextAt = Time.time + firstDelay;
    }

    public void StopRun()
    {
        active = available = opened = false;
        if (beacon != null)
        {
            beacon.gameObject.SetActive(false);
        }
    }

    public void Consume()
    {
        available = opened = false;
        if (beacon != null)
        {
            beacon.gameObject.SetActive(false);
        }

        nextAt = Time.time + Random.Range(repeatDelay.x, repeatDelay.y);
        cooldownUntil = nextAt;
    }

    private void Update()
    {
        if (!active || owner == null || owner.Run.Phase != BeachRunPhase.Combat || player == null) return;
        if (!available)
        {
            // Bring the optional rewarded supply sooner when ammunition runs dry.
            if (combat.TotalAmmo == 0 && Time.time >= cooldownUntil)
            {
                nextAt = Mathf.Min(nextAt, Time.time + 2f);
            }

            if (Time.time < nextAt) return;
            nextAt = Time.time + 3f;
            // Failed projection retries, never a per-frame navigation query.
            if (TryChoosePosition(player.transform.position, out ground))
            {
                ShowBeam();
            }

            return;
        }

        float pulse = 0.9f + Mathf.Sin(Time.time * 2.5f) * 0.1f;
        core.widthMultiplier = 0.16f * pulse;
        halo.widthMultiplier = 0.65f * pulse;
        // Entering the visible ring opens only the confirmation page. Ads require a separate click.
        Vector3 contact = player.transform.position - ground;
        if (!opened && contact.x * contact.x + contact.z * contact.z <= 1.2f * 1.2f && Mathf.Abs(contact.y) < 2.5f)
        {
            TryCollect();
        }
    }

    public bool TryCollect()
    {
        if (!CanCollect || owner == null || !owner.OpenSupply()) return false;
        opened = true;
        beacon.gameObject.SetActive(false);
        return true;
    }

    public bool TryChoosePosition(Vector3 origin, out Vector3 position)
    {
        // Native navigation objects belong on the main thread, not a serialization initializer.
        if (path == null)
        {
            path = new NavMeshPath();
        }

        position = origin;
        NavMeshHit from;
        NavMeshHit to;
        if (!NavMesh.SamplePosition(origin, out from, 40f, NavMesh.AllAreas)) return false;
        for (int i = 0; i < 24; i++)
        {
            Vector2 offset = Random.insideUnitCircle.normalized * Random.Range(6f, 13f);
            Vector3 desired = origin + new Vector3(offset.x, 0, offset.y);
            if (arena != null)
            {
                desired = arena.Clamp(desired, 2f);
            }

            if (!NavMesh.SamplePosition(desired, out to, 4f, NavMesh.AllAreas)) continue;
            if (arena != null && !arena.Contains(to.position, 2f)) continue;
            // Dry shore is visible from the sea too. Never put a beacon on the seabed.
            if (waterZone != null && !waterZone.IsDryGround(to.position)) continue;
            Vector3 delta = to.position - origin;
            delta.y = 0;
            if (delta.sqrMagnitude < 9f || delta.sqrMagnitude > 25f * 25f) continue;
            if (!NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            position = to.position;
            return true;
        }

        return false;
    }

    private LineRenderer Line(string name, int count, float width, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(beacon, false);
        var line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = beamMaterial;
        line.positionCount = count;
        line.useWorldSpace = false;
        line.widthMultiplier = width;
        line.startColor = line.endColor = color;
        line.numCapVertices = 3;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    private void ShowBeam()
    {
        if (beamMaterial == null) return;
        if (beacon == null)
        {
            beacon = new GameObject("BeachSupplyBeacon").transform;
            beacon.SetParent(transform, false);
            var depot = Resources.Load<GameObject>("BeachOverhaul/supply-depot");
            if (depot != null)
            {
                Instantiate(depot, beacon, false);
            }

            core = Line("GoldCore", 2, 0.16f, new Color(1f, 0.85f, 0.35f, 1f));
            halo = Line("SeaGlow", 2, 0.65f, new Color(0.2f, 0.85f, 1f, 0.24f));
            ring = Line("PickupRing", 33, 0.09f, new Color(1f, 0.9f, 0.55f));
            core.SetPosition(0, Vector3.up * 0.18f);
            core.SetPosition(1, Vector3.up * 5.5f);
            halo.SetPosition(0, Vector3.up * 0.18f);
            halo.SetPosition(1, Vector3.up * 5.5f);
            for (int i = 0; i < ringPoints.Length; i++)
            {
                float a = i * Mathf.PI * 2f / (ringPoints.Length - 1);
                ringPoints[i] = new Vector3(Mathf.Cos(a), 0.12f, Mathf.Sin(a)) * 0.9f;
            }

            ring.SetPositions(ringPoints);
        }

        beacon.position = ground;
        beacon.gameObject.SetActive(true);
        available = true;
        opened = false;
    }

    private void OnDisable() => StopRun();
}
