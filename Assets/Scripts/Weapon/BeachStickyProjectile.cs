using UnityEngine;

/// <summary>Owner-scoped pooled sticky round. Swept movement and the fuse share the gameplay clock.</summary>
public sealed class BeachStickyProjectile : MonoBehaviour
{
    private readonly HitscanWeapon trace = new HitscanWeapon();
    private PlayerCombat owner;
    private Vector3 velocity;
    private Vector3 attachedLocal;
    private Transform attachment;
    private Health attachedHealth;
    private BeachStickyLifeStamp attachmentLife;
    private int attachmentVersion;
    private float flightTime;
    private float fuse;
    private bool attached;
    private bool resolved;
    private bool resolutionClaimed;

    public bool Active => !resolved && gameObject.activeSelf;
    public bool Attached => attached;
    public float Damage { get; private set; }
    public float Radius { get; private set; }
    public int Mastery { get; private set; }
    public bool AirborneAtLaunch { get; private set; }
    public bool ModuleAtLaunch { get; private set; }
    public Vector3 LaunchOrigin { get; private set; }
    public PlayerCombat Owner => owner;

    public void Launch(PlayerCombat source, Vector3 position, Vector3 direction, float damage, int mastery, bool airborne, bool module = false)
    {
        owner = source;
        LaunchOrigin = position;
        transform.position = position;
        transform.rotation = Quaternion.LookRotation(direction.sqrMagnitude > 0.0001f ? direction : Vector3.forward);
        velocity = direction.normalized * BeachExoticWeaponRules.StickySpeed;
        Damage = damage;
        Mastery = mastery;
        Radius = BeachExoticWeaponRules.StickyRadius(mastery);
        AirborneAtLaunch = airborne;
        ModuleAtLaunch = module;
        attachment = null;
        attachedHealth = null;
        attachmentLife = null;
        attached = false;
        resolved = false;
        resolutionClaimed = false;
        flightTime = 0f;
        fuse = BeachExoticWeaponRules.StickyFuse;
        gameObject.SetActive(true);
    }

    private void Update()
    {
        if (owner == null || !owner.ExoticOwnerAlive || owner.gameObject.scene != gameObject.scene)
        {
            Cancel();
            return;
        }

        if (owner.ExoticWorldEnabled) Tick(Time.deltaTime);
    }

    public void Tick(float delta)
    {
        if (!Active || delta <= 0f) return;
        if (owner == null || !owner.ExoticOwnerAlive || owner.gameObject.scene != gameObject.scene)
        {
            Cancel();
            return;
        }

        if (!owner.ExoticWorldEnabled) return;

        if (attached)
        {
            bool sameLife = attachment != null && attachment.gameObject.activeInHierarchy
                && (attachedHealth == null || !attachedHealth.IsDead)
                && (attachmentLife == null || attachmentLife.Version == attachmentVersion);
            if (sameLife)
            {
                transform.position = attachment.TransformPoint(attachedLocal);
            }
            else
            {
                // Keep the last world position instead of following a recycled or destroyed actor.
                attachment = null;
            }

            fuse -= delta;
            if (fuse <= 0f) Detonate();
            return;
        }

        flightTime += delta;
        Vector3 displacement = velocity * delta + Physics.gravity * (0.5f * delta * delta);
        velocity += Physics.gravity * delta;
        RaycastHit hit;
        if (displacement.sqrMagnitude > 0.000001f && trace.TryGetHit(
            new Ray(transform.position, displacement.normalized), displacement.magnitude + 0.06f,
            Physics.DefaultRaycastLayers, owner.transform, out hit))
        {
            Attach(hit);
        }
        else
        {
            transform.position += displacement;
        }

        if (flightTime >= BeachExoticWeaponRules.StickyFlightLifetime) Detonate();
    }

    private void Attach(RaycastHit hit)
    {
        if (attached || resolved) return;
        transform.position = hit.point + hit.normal * 0.035f;
        attachment = hit.collider.transform;
        attachedLocal = attachment.InverseTransformPoint(transform.position);
        attachedHealth = hit.collider.GetComponentInParent<Health>();
        var actor = hit.collider.GetComponentInParent<EnemyAI>();
        if (actor != null)
        {
            attachmentLife = actor.GetComponent<BeachStickyLifeStamp>();
            if (attachmentLife == null) attachmentLife = actor.gameObject.AddComponent<BeachStickyLifeStamp>();
            attachmentVersion = attachmentLife.Version;
        }

        attached = true;
        fuse = BeachExoticWeaponRules.StickyFuse;
        if (Application.isPlaying)
        {
            BeachAbilityRing.Create(transform.position, new Color(1f, 0.6f, 0.18f), 0.35f);
        }
    }

    public void Detonate()
    {
        if (!Active || owner != null && !owner.ExoticWorldEnabled) return;
        resolved = true;
        try
        {
            if (owner != null && owner.isActiveAndEnabled) owner.ResolveStickyExplosion(this);
        }
        finally
        {
            gameObject.SetActive(false);
            attachment = null;
            attachmentLife = null;
        }
    }

    public bool TryClaimResolution()
    {
        if (!resolved || !gameObject.activeSelf || resolutionClaimed) return false;
        resolutionClaimed = true;
        return true;
    }

    public bool IsRecycledAttachment(Health target)
    {
        return target != null && target == attachedHealth && attachmentLife != null && attachmentLife.Version != attachmentVersion;
    }

    public void Cancel()
    {
        resolved = true;
        attachment = null;
        attachedHealth = null;
        attachmentLife = null;
        gameObject.SetActive(false);
    }
}

public sealed class BeachStickyLifeStamp : MonoBehaviour
{
    public int Version { get; private set; }
    private Health health;

    private void OnEnable()
    {
        Version++;
        health = GetComponent<Health>();
        if (health != null) health.OnDeath += OnDeath;
    }

    private void OnDisable()
    {
        if (health != null) health.OnDeath -= OnDeath;
    }

    private void OnDeath() => Version++;
}
