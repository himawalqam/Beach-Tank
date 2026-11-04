using UnityEngine;

/// <summary>
/// Boss-only durability, half-health escalation and dodgeable ground attacks.
/// </summary>
public sealed partial class BeachBossController : MonoBehaviour
{
    [Header("技能节奏")]
    [SerializeField, Min(1f)]
    private float firstSkillDelay = 7f;
    [SerializeField, Min(1f)]
    private float skillCooldown = 6.5f;
    [SerializeField, Min(1f)]
    private float enragedSkillCooldown = 4.8f;
    [SerializeField, Min(0.65f)]
    private float pulseWarning = 1.35f;
    [SerializeField, Min(1f)]
    private float pulseRadius = 3.5f;
    [SerializeField, Min(0f)]
    private float pulseDamage = 16f;
    [Header("幼龙空袭：固定区域内连续落下")]
    [SerializeField, Range(6, 12)]
    private int airStrikes = 8;
    [SerializeField, Range(0.1f, 0.3f)]
    private float airInterval = 0.18f;
    [SerializeField, Min(0.65f)]
    private float airWarning = 1.05f;
    [SerializeField, Min(1f)]
    private float airSpread = 6f;
    [SerializeField, Min(0.5f)]
    private float airHitRadius = 1.5f;
    [SerializeField, Min(0f)]
    private float airDamage = 12f;
    private readonly BeachBarrageSchedule airBarrage = new BeachBarrageSchedule();
    private readonly BeachAttackWarning[] airRings = new BeachAttackWarning[BeachBarrageSchedule.Capacity];

    public Health Health { get; private set; }
    public int Tier { get; private set; }
    public bool Telegraphing { get; private set; }
    public bool Enraged { get; private set; }

    public string Title => usesDragonRig ? DragonTitle : EncounterChapter == 10 ? "巨蟹船长" : EncounterChapter == 15 ? "风墙海怪" : EncounterChapter == 20 ? "深渊巨兽" : EncounterChapter == 24 ? "救援幼龙" : EncounterChapter == 25 ? "岛心巨龙" : Tier == 1 ? "巨蟹守卫" : Tier == 2 ? "潮汐海怪" : "烈焰幼龙";

    public string Mechanic => UsesHealthArmor ? (DragonActionActive ? SkillHint(dragonSkill) + " · " : "") + ArmorHint : usesDragonRig ? DragonHint : missionAirControl ? missionHint : VariantHint ?? (Enraged ? "狂怒 · " : "") + (Tier == 1 ? ArmorClosed ? "甲壳闭合 · 火药桶 / 榴弹破甲" : "甲壳破裂 · 集火窗口 6 秒" : Tier == 2 ? "治疗护卫 · 优先清除绿线来源" : "天降光束 · 离开法阵区域再反击");

    private bool missionAirControl;
    private string missionHint;

    public void SetMissionAirControl(bool value, string hint)
    {
        missionAirControl = value;
        missionHint = hint;
        if (value)
        {
            CancelPulse();
        }
    }

    public bool GuardsCalled { get; private set; }

    private float armorBrokenUntil;

    public bool ArmorClosed => Tier == 1 && (UsesHealthArmor ? !ArmorStunned : Time.time >= armorBrokenUntil);

    public float DirectDamageFactor => UsesHealthArmor ? ArmorStunned ? 1f : ClosedArmorFactor : DragonGuarding ? 0.55f : ArmorClosed ? 0.3f : usesDragonRig && dragonKind == BeachDragonKind.SoulEater && tacticalLinked ? 0.75f : EncounterChapter == 20 && HasHealingChain ? 0.75f : 1f;

    public float DamageFactorFrom(Vector3 attacker) => DirectDamageFactor * (RearOpening && IsRearAttack(attacker) ? 1.5f : 1f);

    public void BreakArmor()
    {
        if (Tier == 1 && !UsesHealthArmor)
        {
            armorBrokenUntil = Time.time + 6f;
            BeachVfx.Play(BeachVfx.Cue.GroundSlam, transform.position);
        }
    }

    private EnemyDirector director;
    private BeachAudio soundscape;
    private Transform player;
    private Health playerHealth;
    private PlayerWaterRefuge refuge;
    private Vector3 lockedCenter;
    private float nextPulse;
    private float releaseAt;
    private LineRenderer ring;
    private Material ringMaterial;
    private LineRenderer armorArc;
    private bool active = true;
    private EnemyAI combat;
    private readonly HitscanWeapon vision = new HitscanWeapon();

    private float Radius => pulseRadius;

    public static int MaxHealthFor(int tier, int chapter) => Mathf.RoundToInt((chapter == 25 ? 3000 : tier == 1 ? 1200 : tier == 2 ? 1800 : 2500) * (1f + Mathf.Clamp(chapter - 1, 0, 24) * 0.025f));

    public void Configure(int tier, Transform target, PlayerWaterRefuge playerRefuge, EnemyDirector owner = null, int chapter = 1)
    {
        EndArmorStun(false);
        Tier = Mathf.Clamp(tier, 1, 3);
        player = target;
        refuge = playerRefuge;
        EncounterChapter = chapter;
        ResetVariant();
        missionAirControl = false;
        missionHint = null;
        armorBrokenUntil = 0f;
        soundscape = BeachAudio.FindInScene(this);
        director = owner;
        GuardsCalled = false;
        active = true;
        CancelPulse();
        playerHealth = target != null ? target.GetComponent<Health>() : null;
        if (Health != null)
        {
            Health.OnHealthChanged -= OnArmorHealthChanged;
        }

        ArmorBreaks = 0;
        armorPreviousHealth = 1f;
        Health = GetComponent<Health>();
        Health.SetEncounterMaxHealth(MaxHealthFor(Tier, chapter));
        BindHealthArmor();
        Enraged = false;
        combat = GetComponent<EnemyAI>();
        if (combat != null)
        {
            combat.ConfigureBossCombat(Tier, false);
        }
        // Reuse the authored enemy rig without altering its prefab or agent/collider scale.
        nextPulse = Time.time + firstSkillDelay;
        ResetDragon();
        ResetTactics();
        if (usesDragonRig) return;
        if (Tier == 2) return;
        if (ring != null) return;
        var go = new GameObject("BossPulseWarning");
        go.transform.SetParent(transform, false);
        ring = go.AddComponent<LineRenderer>();
        ring.loop = true;
        ring.positionCount = 48;
        ring.useWorldSpace = true;
        ring.widthMultiplier = 0.18f;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        ringMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        ringMaterial.SetColor("_BaseColor", new Color(1f, 0.25f, 0.15f));
        ring.sharedMaterial = ringMaterial;
        ring.enabled = false;
    }

    private void Update() => TickEncounter(Time.time, Time.deltaTime);

    public void TickEncounter(float now, float deltaTime)
    {
        if (Tier == 1)
        {
            DrawArmor();
        }

        if (Health != null && Health.IsDead)
        {
            EndArmorStun(false);
            CancelPulse();
            return;
        }

        if (!active || Health == null || player == null || playerHealth == null || playerHealth.IsDead)
        {
            CancelPulse();
            return;
        }

        if (deltaTime <= 0f)
        {
            CancelPulse();
            nextPulse = Mathf.Max(nextPulse, now + 1f);
            return;
        }
        if (TickArmorStun(deltaTime)) return;
        if (!Enraged && Health.CurrentHealth <= Health.MaxHealth * 0.5f)
        {
            Enraged = true;
            if (combat != null)
            {
                combat.ConfigureBossCombat(Tier, true);
            }
        }

        if ((!usesDragonRig || dragonKind == BeachDragonKind.SoulEater) && ShouldCallGuards(Tier, GuardsCalled, Health.CurrentHealth / Health.MaxHealth) && director != null && director.TryAddBossGuards(3))
        {
            GuardsCalled = true;
        }

        if (!GuardsCalled && (!usesDragonRig || dragonKind == BeachDragonKind.SoulEater) && (EncounterChapter == 10 || EncounterChapter == 20) && Health.CurrentHealth < Health.MaxHealth * 0.7f && director != null && director.TryAddBossGuards(3))
        {
            GuardsCalled = true;
        }

        if (usesDragonRig)
        {
            if (dragonKind == BeachDragonKind.Usurper && !GuardsCalled && Health.CurrentHealth <= Health.MaxHealth * 0.66f
                && director != null && director.TryAddBossGuards(2))
            {
                GuardsCalled = true;
            }

            TickDragon(now, deltaTime);
            return;
        }

        if (TickVariant(now, deltaTime)) return;
        if (Tier == 2) return;
        // Land Bosses retain the existing water concealment rule; no unavoidable attacks into the sea.
        if (missionAirControl) return;
        if (refuge != null && refuge.IsInWater)
        {
            CancelPulse();
            return;
        }

        if (Tier == 3)
        {
            TickAirBarrage(now, deltaTime);
            return;
        }

        if (!Telegraphing && now >= nextPulse)
        {
            if ((player.position - transform.position).sqrMagnitude > 25f * 25f)
            {
                nextPulse = now + 1f;
                return;
            }

            if (Tier == 1 && (player.position - transform.position).sqrMagnitude > 8f * 8f)
            {
                nextPulse = now + 1f;
                return;
            }

            if (combat != null && !combat.TrySpecialAttack(now, 2f)) return;
            if (combat != null)
            {
                combat.BossActionStop();
            }

            LockBossFacing(player.position - transform.position);
            lockedCenter = (Tier == 1 ? transform.position : player.position) + Vector3.up * 0.12f;
            Telegraphing = true;
            releaseAt = now + pulseWarning;
            for (int i = 0; i < ring.positionCount; i++)
            {
                float a = i * Mathf.PI * 2 / ring.positionCount;
                ring.SetPosition(i, lockedCenter + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Radius);
            }

            ring.enabled = true;
        }

        if (!Telegraphing) return;
        ring.widthMultiplier = 0.12f + Mathf.PingPong(now * 0.5f, 0.16f);
        if (now < releaseAt) return;
        BossFeedback(BeachDragonSkill.LeapSlam, lockedCenter, transform.forward);
        Vector3 from = transform.position + Vector3.up;
        Vector3 delta = player.position + Vector3.up - from;
        RaycastHit hit;
        if (PulseHits(player.position, lockedCenter, Radius) && vision.TryGetHit(
            new Ray(from, delta.normalized),
            delta.magnitude + 0.1f,
            Physics.DefaultRaycastLayers,
            transform,
            out hit
        ) && hit.collider.transform.IsChildOf(player))
        {
            playerHealth.TakeDamage(pulseDamage * (Enraged ? 1.2f : 1f));
        }

        BeachAbilityRing.Create(lockedCenter, new Color(1f, 0.45f, 0.15f), Radius);
        Telegraphing = false;
        if (ring != null)
        {
            ring.enabled = false;
        }

        nextPulse = now + (Enraged ? enragedSkillCooldown : skillCooldown);
        RestoreBossFacing();
    }

    private void TickAirBarrage(float now, float deltaTime)
    {
        if (!airBarrage.Active)
        {
            if (now < nextPulse || (player.position - transform.position).sqrMagnitude > 25f * 25f || !CanObserveAttackTarget()) return;
            if (combat != null && !combat.TrySpecialAttack(now, 4f)) return;
            if (combat != null)
            {
                combat.BossActionStop();
            }

            LockBossFacing(player.position - transform.position);
            lockedCenter = player.position;
            // Read the player once for the whole skill.
            UnityEngine.AI.NavMeshHit ground;
            if (UnityEngine.AI.NavMesh.SamplePosition(lockedCenter, out ground, 6f, UnityEngine.AI.NavMesh.AllAreas))
            {
                lockedCenter = ground.position;
            }

            airBarrage.Begin(lockedCenter, airStrikes, airInterval, airWarning, airSpread, transform.eulerAngles.y * Mathf.Deg2Rad);
            Telegraphing = true;
        }

        airBarrage.Advance(deltaTime);
        int index;
        Vector3 point;
        while (airBarrage.TryIssue(out index, out point))
        {
            BeachAttackWarning.Show(ref airRings[index], transform, point, airHitRadius);
        }

        while (airBarrage.TryRelease(out index, out point))
        {
            if (airRings[index] != null)
            {
                airRings[index].Hide();
            }

            if (PulseHits(player.position, point, airHitRadius))
            {
                playerHealth.TakeDamage(airDamage);
            }

            if (EncounterChapter == 24 && director != null && director.ProtectedFacility != null)
            {
                var facility = director.ProtectedFacility;
                var body = facility.GetComponent<Collider>();
                Vector3 nearest = body != null ? body.ClosestPoint(point + Vector3.up * 0.5f) : facility.transform.position;
                if (Vector3.ProjectOnPlane(nearest - point, Vector3.up).sqrMagnitude < airHitRadius * airHitRadius && Mathf.Abs(nearest.y - point.y) < 3f)
                {
                    facility.TakeDamage(airDamage);
                }
            }

            BossFeedback(BeachDragonSkill.AirRain, point, transform.forward);
        }

        if (!airBarrage.Active)
        {
            Telegraphing = false;
            RestoreBossFacing();
            nextPulse = now + (Enraged ? enragedSkillCooldown : skillCooldown);
        }
    }

    public static bool PulseHits(Vector3 feet, Vector3 center, float radius)
    {
        Vector3 delta = feet - center;
        return Mathf.Abs(delta.y) < 1f && new Vector2(delta.x, delta.z).sqrMagnitude <= radius * radius;
    }

    public static bool ShouldCallGuards(int tier, bool called, float healthFraction) => tier == 2 && !called && healthFraction > 0f && healthFraction <= 0.5f;

    public void SetEncounterActive(bool value)
    {
        active = value;
        if (!value)
        {
            CancelPulse();
        }
    }

    public void InterruptSkill(float seconds)
    {
        CancelPulse();
        nextPulse = Mathf.Max(nextPulse, Time.time + seconds);
    }

    private void CancelPulse()
    {
        StopTacticalMovement();
        BeachVfx.StopBoss(transform);
        if (soundscape != null)
        {
            soundscape.StopBossCues();
        }

        Telegraphing = false;
        airBarrage.Cancel();
        if (ring != null)
        {
            ring.enabled = false;
        }

        CancelDragon();
        CancelVariant();
        if (combat != null)
        {
            combat.EndSpecialAttack();
        }
        if (!ArmorStunned)
        {
            RestoreBossFacing();
        }
        foreach (var warning in airRings)
        {
            if (warning != null)
            {
                warning.Hide();
            }
        }
    }

    private void DrawArmor()
    {
        if (armorArc == null)
        {
            var shell = new GameObject("Closed shell highlight");
            shell.transform.SetParent(transform, false);
            armorArc = shell.AddComponent<LineRenderer>();
            armorArc.useWorldSpace = true;
            armorArc.positionCount = 21;
            armorArc.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
            armorArc.startColor = armorArc.endColor = new Color(0.3f, 0.85f, 1f);
            armorArc.widthMultiplier = 0.14f;
            armorArc.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            armorArc.receiveShadows = false;
        }

        armorArc.enabled = ArmorClosed && Health != null && !Health.IsDead;
        if (!armorArc.enabled) return;
        for (int i = 0; i < 21; i++)
        {
            float angle = Mathf.Lerp(-100f, 100f, i / 20f) * Mathf.Deg2Rad;
            armorArc.SetPosition(
                i,
                transform.position + Vector3.up * 1.1f + (transform.forward * Mathf.Cos(angle) + transform.right * Mathf.Sin(angle)) * 2f
            );
        }
    }

    private void OnDisable()
    {
        ResetTactics();
        if (Health != null)
        {
            Health.OnHealthChanged -= OnArmorHealthChanged;
        }

        EndArmorStun(false);
        CancelPulse();
        if (armorArc != null)
        {
            armorArc.enabled = false;
        }

        if (rearGlow != null)
        {
            rearGlow.enabled = false;
        }
    }

    private void OnDestroy()
    {
        if (ringMaterial != null)
        {
            if (Application.isPlaying)
            {
                Destroy(ringMaterial);
            }
            else
            {
                DestroyImmediate(ringMaterial);
            }
        }
    }
}
