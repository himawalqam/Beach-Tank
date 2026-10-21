using UnityEngine;

[RequireComponent(typeof(Health), typeof(CharacterController))]
[DefaultExecutionOrder(100)]
public sealed class PlayerWaterRefuge : MonoBehaviour
{
    [SerializeField]
    private WaterRefugeZone waterZone;
    [SerializeField]
    private ArenaBoundary arena;
    [SerializeField]
    private RegenerationFeedback feedback;
    [SerializeField, Range(0.001f, 0.03f)]
    private float healFractionPerSecond = 0.005f;
    [SerializeField, Min(0f)]
    private float entryDelay = 2f;
    [SerializeField, Min(0f)]
    private float damageDelay = 4f;
    private Health health;
    private CharacterController controller;
    private float recoveryReadyAt;
    private float lastDamageAt = float.NegativeInfinity;

    public bool RecoveryUnlocked { get; private set; }
    public float RecoverySpent { get; private set; }

    public float RecoveryRemaining => Mathf.Max(0f, health.MaxHealth * 0.4f - RecoverySpent);

    public void RestoreRecovery(bool unlocked, float spent)
    {
        RecoveryUnlocked = unlocked;
        RecoverySpent = Mathf.Max(0f, spent);
    }

    public bool IsHidden { get; private set; }

    // IsHidden is retained for existing HUD bindings; water only conceals from land enemies.
    public bool IsInWater => IsHidden;

    public bool IsHealing { get; private set; }

    public WaterRefugeZone WaterZone => waterZone;

    public ArenaBoundary Arena => arena;

    public void BindEnvironment(WaterRefugeZone zone, ArenaBoundary bounds)
    {
        waterZone = zone;
        arena = bounds;
        var capsule = GetComponent<CharacterController>();
        if (zone != null && zone.SurfaceProbe != null)
        {
            Physics.IgnoreCollision(capsule, zone.SurfaceProbe, true);
        }
    }

    public void ResetForRun()
    {
        RecoveryUnlocked = false;
        RecoverySpent = 0f;
        recoveryReadyAt = 0f;
        lastDamageAt = float.NegativeInfinity;
        IsHidden = IsHealing = false;
        if (feedback != null)
        {
            feedback.SetHealing(false, transform.position);
        }
    }

    public bool UnlockRecoveryForRun()
    {
        if (RecoveryUnlocked || (health != null && health.IsDead)) return false;
        RecoveryUnlocked = true;
        // Still respect water entry and recent enemy damage delays.
        recoveryReadyAt = Mathf.Max(Time.time + entryDelay, lastDamageAt + damageDelay);
        return true;
    }

    private void Awake()
    {
        health = GetComponent<Health>();
        controller = GetComponent<CharacterController>();
        if (feedback == null)
        {
            feedback = GetComponent<RegenerationFeedback>();
        }
        // The mesh is only a height probe, never a walking surface for the player.
        if (waterZone != null && waterZone.SurfaceProbe != null)
        {
            Physics.IgnoreCollision(controller, waterZone.SurfaceProbe, true);
        }
    }

    private void OnEnable()
    {
        if (health == null)
        {
            health = GetComponent<Health>();
        }

        health.OnTakeDamageEvent += OnDamaged;
    }

    private void OnDamaged(float amount)
    {
        lastDamageAt = Time.time;
        recoveryReadyAt = Mathf.Max(recoveryReadyAt, lastDamageAt + damageDelay);
    }

    private void Update()
    {
        Vector3 feet = new Vector3(transform.position.x, controller.bounds.min.y, transform.position.z);
        TickRecovery(feet, Time.time, Time.deltaTime);
        if (feedback != null)
        {
            Vector3 effectPosition = feet;
            Vector3 surface;
            // Keep the subtle ring visible above opaque water, not buried on the seabed.
            if (IsHealing && waterZone.TryGetSurfacePoint(feet, out surface))
            {
                effectPosition.y = Mathf.Max(feet.y, surface.y + 0.03f);
            }

            feedback.SetHealing(IsHealing, effectPosition);
        }
    }

    // Explicit time inputs also permit deterministic Edit Mode validation.
    public void TickRecovery(Vector3 feet, float now, float deltaTime)
    {
        bool inside = !health.IsDead && waterZone != null && waterZone.ContainsFeet(feet, IsHidden);
        if (inside && !IsHidden)
        {
            recoveryReadyAt = Mathf.Max(now + entryDelay, lastDamageAt + damageDelay);
        }

        IsHidden = inside;
        IsHealing = false;
        if (RecoveryUnlocked && inside && now >= recoveryReadyAt && deltaTime > 0f && RecoveryRemaining > 0f)
        {
            float gained = health.Heal(Mathf.Min(RecoveryRemaining, health.MaxHealth * healFractionPerSecond * deltaTime));
            RecoverySpent += gained;
            IsHealing = gained > 0f;
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnTakeDamageEvent -= OnDamaged;
        }

        IsHidden = IsHealing = false;
        if (feedback != null)
        {
            feedback.SetHealing(false, transform.position);
        }
    }
}
