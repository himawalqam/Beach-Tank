using UnityEngine;

/// <summary>Boss-only durability, half-health escalation and dodgeable ground attacks.</summary>
public sealed class BeachBossController : MonoBehaviour
{
    public Health Health { get; private set; }
    public int Tier { get; private set; }
    public bool Telegraphing { get; private set; }
    public bool Enraged { get; private set; }
    public string Title => Tier == 1 ? "巨蟹守卫" : Tier == 2 ? "潮汐海怪" : "烈焰幼龙";
    public string Mechanic => (Enraged ? "狂怒 · " : "") + (Tier == 1 ? "近身震地 · 退出红圈再反击" : Tier == 2 ? "半血召唤护卫 · 清理小怪再集火" : "预警冲击 · 离开红圈或跳跃躲避");
    public bool GuardsCalled { get; private set; }
    private EnemyDirector director;
    private BeachAudio soundscape;
    private Transform player;
    private Health playerHealth;
    private PlayerWaterRefuge refuge;
    private Vector3 lockedCenter;
    private float nextPulse, releaseAt;
    private LineRenderer ring;
    private Material ringMaterial;
    private bool active = true;
    private EnemyAI combat;
    private readonly HitscanWeapon vision = new HitscanWeapon();
    private float Radius => Tier == 1 ? 3.5f : 4.5f;
    public static int MaxHealthFor(int tier, int chapter) => Mathf.RoundToInt((tier == 1 ? 520 : tier == 2 ? 760 : 1040) * (1f + Mathf.Clamp(chapter - 1, 0, 24) * .0125f));
    public void Configure(int tier, Transform target, PlayerWaterRefuge playerRefuge, EnemyDirector owner = null, int chapter = 1)
    {
        Tier = Mathf.Clamp(tier, 1, 3); player = target; refuge = playerRefuge;
        soundscape = BeachAudio.FindInScene(this);
        director = owner; GuardsCalled = false; active = true; CancelPulse();
        playerHealth = target != null ? target.GetComponent<Health>() : null;
        Health = GetComponent<Health>(); Health.SetEncounterMaxHealth(MaxHealthFor(Tier, chapter));
        Enraged = false; combat = GetComponent<EnemyAI>(); if (combat != null) combat.ConfigureBossCombat(Tier, false);
        // Reuse the authored enemy rig without altering its prefab or agent/collider scale.
        nextPulse = Time.time + 7f;
        if (Tier == 2) return;
        if (ring != null) return;
        var go = new GameObject("BossPulseWarning"); go.transform.SetParent(transform, false);
        ring = go.AddComponent<LineRenderer>(); ring.loop = true; ring.positionCount = 48;
        ring.useWorldSpace = true; ring.widthMultiplier = 0.18f; ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        ringMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        ringMaterial.SetColor("_BaseColor", new Color(1f, 0.25f, 0.15f)); ring.sharedMaterial = ringMaterial; ring.enabled = false;
    }
    private void Update() => TickEncounter(Time.time, Time.deltaTime);
    public void TickEncounter(float now, float deltaTime)
    {
        if (Health != null && Health.IsDead) { CancelPulse(); return; }
        if (!active || Health == null || player == null || playerHealth == null || playerHealth.IsDead || deltaTime <= 0) return;
        if (!Enraged && Health.CurrentHealth <= Health.MaxHealth * .5f)
        { Enraged = true; if (combat != null) combat.ConfigureBossCombat(Tier, true); }
        if (ShouldCallGuards(Tier, GuardsCalled, Health.CurrentHealth / Health.MaxHealth) && director != null
            && director.TryAddBossGuards(3)) GuardsCalled = true;
        if (Tier == 2) return;
        // Land Bosses retain the existing water concealment rule; no unavoidable attacks into the sea.
        if (refuge != null && refuge.IsInWater) { CancelPulse(); return; }
        if (!Telegraphing && now >= nextPulse)
        {
            if ((player.position - transform.position).sqrMagnitude > 25f * 25f) { nextPulse = now + 1f; return; }
            if (Tier == 1 && (player.position - transform.position).sqrMagnitude > 8f * 8f) { nextPulse = now + 1f; return; }
            lockedCenter = (Tier == 1 ? transform.position : player.position) + Vector3.up * 0.12f;
            Telegraphing = true; releaseAt = now + (Tier == 1 ? 1.35f : 1.6f);
            for (int i = 0; i < ring.positionCount; i++)
            { float a = i * Mathf.PI * 2 / ring.positionCount; ring.SetPosition(i, lockedCenter + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * Radius); }
            ring.enabled = true;
        }
        if (!Telegraphing) return;
        ring.widthMultiplier = 0.12f + Mathf.PingPong(now * 0.5f, 0.16f);
        if (now < releaseAt) return;
        if (soundscape != null) soundscape.Play(BeachAudioCue.Nova, lockedCenter);
        Vector3 from = transform.position + Vector3.up;
        Vector3 delta = player.position + Vector3.up - from;
        RaycastHit hit;
        if (PulseHits(player.position, lockedCenter, Radius) && vision.TryGetHit(new Ray(from, delta.normalized), delta.magnitude + 0.1f,
            Physics.DefaultRaycastLayers, transform, out hit) && hit.collider.transform.IsChildOf(player)) playerHealth.TakeDamage((Tier == 1 ? 16f : 18f) * (Enraged ? 1.2f : 1f));
        BeachVfx.Play(BeachVfx.Cue.Blast, lockedCenter, Vector3.up);
        CancelPulse(); nextPulse = now + (Enraged ? 4.8f : 6.5f);
    }
    public static bool PulseHits(Vector3 feet, Vector3 center, float radius)
    { Vector3 delta = feet - center; return Mathf.Abs(delta.y) < 1f && new Vector2(delta.x, delta.z).sqrMagnitude <= radius * radius; }
    public static bool ShouldCallGuards(int tier, bool called, float healthFraction) => tier == 2 && !called && healthFraction > 0f && healthFraction <= 0.5f;
    public void SetEncounterActive(bool value) { active = value; if (!value) CancelPulse(); }
    private void CancelPulse() { Telegraphing = false; if (ring != null) ring.enabled = false; }
    private void OnDisable() => CancelPulse();
    private void OnDestroy() { if (ringMaterial != null) { if (Application.isPlaying) Destroy(ringMaterial); else DestroyImmediate(ringMaterial); } }
}

