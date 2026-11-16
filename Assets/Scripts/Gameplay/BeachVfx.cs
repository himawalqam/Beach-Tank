using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Separate authored effects with a shared hard budget; visuals never decide gameplay damage.
/// </summary>
public sealed class BeachVfx : MonoBehaviour
{
    public enum Cue
    {
        Impact,
        Blast,
        Water,
        Collect,
        Muzzle,
        PowderBlast,
        GroundSlam,
        ArtilleryBurst,
        FishBlast,
        WaterImpact,
        BossClaw,
        BossSlam,
        BossRoar,
        BossGust,
        BossCharge,
        BossGuard,
        BossBreath,
        BossRain,
        CombatHit,
        CombatShock,
        CorpseLanding
    }

    public const int PoolLimit = 102;
    private static readonly List<BeachVfx> pool = new List<BeachVfx>(PoolLimit);
    private static readonly GameObject[] prefabs = new GameObject[System.Enum.GetValues(typeof(Cue)).Length];
    private static readonly bool[] loaded = new bool[prefabs.Length];
    private ParticleSystem[] systems;
    private MeshFxPlayer[] meshes;
    private Vector3 authoredScale;
    private Transform owner;
    private Cue kind;
    private float availableAt;
    private float lifetime;
    private float startedAt;
    private LineRenderer[] accents;
    private Vector3[][] accentPoints;
    private BeachImpactBurst combatBurst;
    private int impactPriority;
    private static Material impactMaterial;
    private static uint impactSeed;
    private static BeachCombatVfxSettings combatSettings;
    public static int CombatQuality => Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, 2);
    public static int CorpseBudget => combatSettings != null ? combatSettings.CorpseLimit(CombatQuality) : 4 + CombatQuality * 3;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPool()
    {
        pool.Clear();
        combatSettings = null;
        if (impactMaterial != null)
        {
            if (Application.isPlaying) Destroy(impactMaterial);
            else DestroyImmediate(impactMaterial);
        }
        impactMaterial = null;
        impactSeed = 0;
        for (int i = 0; i < prefabs.Length; i++)
        {
            prefabs[i] = null;
            loaded[i] = false;
        }
    }

    private static int Capacity(Cue cue) => cue == Cue.CombatHit ? 8 + CombatQuality * 5 : cue == Cue.CombatShock ? 2 + CombatQuality * 2
        : cue == Cue.CorpseLanding ? 1 + CombatQuality * 2
        : cue >= Cue.BossClaw ? cue == Cue.BossGust || cue == Cue.BossRain ? 4 : cue == Cue.BossCharge || cue == Cue.BossGuard ? 1 : 2 : cue == Cue.Impact || cue == Cue.WaterImpact ? 12 : cue == Cue.Muzzle || cue == Cue.ArtilleryBurst ? 6 : cue == Cue.Blast || cue == Cue.PowderBlast ? 4 : cue == Cue.GroundSlam ? 2 : 3;

    public static void Prewarm()
    {
        if (Application.isPlaying)
        {
            WarmPool();
        }
    }

    private static void WarmPool()
    {
        if (!loaded[(int)Cue.CombatHit]) combatSettings = Resources.Load<BeachCombatVfxSettings>("BeachCombat/FeedbackSettings");
        for (int i = pool.Count - 1; i >= 0; i--)
        {
            if (pool[i] == null)
            {
                pool.RemoveAt(i);
            }
        }

        for (int i = 0; i < prefabs.Length; i++)
        {
            int count = 0;
            foreach (var item in pool)
            {
                if (item != null && (int)item.kind == i)
                {
                    count++;
                }
            }

            for (; count < Capacity((Cue)i) && pool.Count < PoolLimit; count++)
            {
                if (Create((Cue)i) == null) break;
            }
        }
    }

    private static BeachVfx Create(Cue cue)
    {
        int index = (int)cue;
        bool combat = cue >= Cue.CombatHit;
        Material material = cue == Cue.Muzzle ? GetImpactMaterial() : null;
        if (!loaded[index])
        {
            loaded[index] = true;
            if (material == null)
            {
                prefabs[index] = combat
                    ? combatSettings != null ? combatSettings.Prefab(cue) : null
                    : Resources.Load<GameObject>((index < 5 ? "BeachAnime/" : index < 10 ? "BeachCombat/" : "BeachBoss/") + cue);
            }
        }

        if (combat && prefabs[index] == null) material = GetImpactMaterial();
        GameObject prefab = material == null ? prefabs[index] : null;
        if (prefab == null && combat && material == null) prefab = Resources.Load<GameObject>("BeachAnime/Impact");
        if (prefab == null && material == null) return null;
        var root = prefab != null ? Instantiate(prefab) : new GameObject(cue.ToString());
        root.SetActive(false);
        var effect = root.AddComponent<BeachVfx>();
        effect.kind = cue;
        effect.systems = effect.GetComponentsInChildren<ParticleSystem>(true);
        effect.meshes = effect.GetComponentsInChildren<MeshFxPlayer>(true);
        effect.authoredScale = root.transform.localScale;
        effect.lifetime = 0.1f;
        foreach (var mesh in effect.meshes)
        {
            effect.lifetime = Mathf.Max(effect.lifetime, mesh.duration + 0.05f);
        }

        foreach (var ps in effect.systems)
        {
            effect.lifetime = Mathf.Max(
                effect.lifetime,
                (index >= 10 ? ps.main.duration : 0f) + ps.main.startDelay.constantMax + ps.main.startLifetime.constantMax + 0.05f
            );
        }

        if (material != null)
        {
            effect.combatBurst = new BeachImpactBurst(root, material);
        }
        else if (combat)
        {
            if (prefabs[index] == null) effect.lifetime = cue == Cue.CombatHit ? 0.16f : 0.23f;
        }
        else if (cue >= Cue.BossClaw || cue == Cue.ArtilleryBurst)
        {
            effect.CreateAccents();
        }

        pool.Add(effect);
        return effect;
    }

    private static Material GetImpactMaterial()
    {
        if (impactMaterial != null) return impactMaterial;
        var shader = Resources.Load<Shader>("BeachCombat/ImpactLayers");
        if (shader == null || !shader.isSupported) return null;
        impactMaterial = new Material(shader) { name = "Shared combat impact layers", hideFlags = HideFlags.HideAndDontSave };
        return impactMaterial;
    }

    private void CreateAccents()
    {
        int count = kind == Cue.BossClaw || kind == Cue.BossRoar || kind == Cue.BossGust || kind == Cue.BossGuard ? 3 : 2;
        int points = kind == Cue.BossSlam || kind == Cue.BossRain || kind == Cue.ArtilleryBurst ? 49 : kind == Cue.BossRoar ? 33 : 24;
        accents = new LineRenderer[count];
        accentPoints = new Vector3[count][];
        var material = Resources.Load<Material>("BeachAdventure/AbilityGlow");
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject(kind + " accent " + (i + 1));
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = false;
            line.positionCount = points;
            line.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.12f, 0.85f), new Keyframe(0.5f, 1f), new Keyframe(0.88f, 0.7f), new Keyframe(1f, 0f)
            );
            line.numCapVertices = 1;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            accents[i] = line;
            accentPoints[i] = new Vector3[points];
        }
    }

    public static void Play(Cue cue, Vector3 point, Vector3 normal = default)
    {
        if (!Application.isPlaying) return;
        PlayAt(cue, point, normal, Time.time);
        if (cue == Cue.PowderBlast || cue == Cue.Blast || cue == Cue.ArtilleryBurst || cue == Cue.GroundSlam)
        {
            float scale = cue == Cue.GroundSlam ? 1.65f : cue == Cue.PowderBlast ? 1.1f : 0.88f;
            PlayGroundShock(point, scale, new Color(1f, 0.38f, 0.1f));
        }
    }

    private static bool PlayAt(Cue cue, Vector3 point, Vector3 normal, float now) => Activate(cue, point, normal, now, 1f, null, false);

    public static void PlayMuzzle(Vector3 point, Vector3 direction, Color color)
    {
        if (!Application.isPlaying) return;
        float peak = Mathf.Max(1f, color.maxColorComponent);
        var tint = new Color(color.r / peak, color.g / peak, color.b / peak);
        ActivateCue(Cue.Muzzle, point, direction, Time.time, 1f, null, true, tint, BeachImpactLook.Muzzle);
    }

    public static bool PlayCombat(Cue cue, Vector3 point, Vector3 normal, float scale, Color tint, BeachImpactLook look = BeachImpactLook.Body)
    {
        if (!Application.isPlaying) return false;
        int quality = CombatQuality;
        float detailScale = look == BeachImpactLook.Blast ? 1f : 0.78f + quality * 0.11f;
        return ActivateCue(cue, point, normal, Time.time, scale * detailScale, null, true, tint, look);
    }

    public static void PlayBoss(Cue cue, Vector3 point, Vector3 forward, float scale = 1f, Transform owner = null)
    {
        if (Application.isPlaying)
        {
            Activate(cue, point, forward, Time.time, scale, owner, true);
            if (cue == Cue.BossSlam || cue == Cue.BossRain)
            {
                bool slam = cue == Cue.BossSlam;
                PlayGroundShock(point, scale * (slam ? 1.7f : 1.25f),
                    slam ? new Color(1f, 0.42f, 0.14f) : new Color(0.66f, 0.38f, 1f), owner);
            }
        }
    }

    private static void PlayGroundShock(Vector3 point, float scale, Color tint, Transform owner = null)
        => ActivateCue(Cue.CombatShock, point, Vector3.up, Time.time, scale, owner, true, tint, BeachImpactLook.GroundShock);

    public static void StopBoss(Transform owner)
    {
        if (owner == null) return;
        foreach (var effect in pool)
        {
            if (effect != null && effect.owner == owner)
            {
                effect.availableAt = 0f;
                effect.gameObject.SetActive(false);
                effect.owner = null;
            }
        }
    }

    private static bool Activate(Cue cue, Vector3 point, Vector3 normal, float now, float scale, Transform owner, bool directional)
        => ActivateCue(cue, point, normal, now, scale, owner, directional, default, BeachImpactLook.Body);

    private static bool ActivateCue(Cue cue, Vector3 point, Vector3 normal, float now, float scale, Transform owner, bool directional, Color tint, BeachImpactLook look)
    {
        BeachVfx effect = null;
        BeachVfx oldest = null;
        BeachVfx oldestSpark = null;
        int kindCount = 0;
        int activeCombat = 0;
        bool combat = cue >= Cue.CombatHit;
        int quality = combat || cue == Cue.Muzzle ? CombatQuality : 0;
        int priority = look == BeachImpactLook.Blast || look == BeachImpactLook.GroundShock ? 3 : look == BeachImpactLook.Critical || look == BeachImpactLook.Elimination ? 2
            : look == BeachImpactLook.Surface ? 0 : 1;
        for (int i = pool.Count - 1; i >= 0; i--)
        {
            if (pool[i] == null)
            {
                pool.RemoveAt(i);
                continue;
            }

            var item = pool[i];
            if (combat && item.kind >= Cue.CombatHit && item.availableAt > now)
            {
                activeCombat++;
                if (item.kind == Cue.CombatHit && (oldestSpark == null || item.availableAt < oldestSpark.availableAt)) oldestSpark = item;
            }
            if (item.kind != cue) continue;
            kindCount++;
            if (item.availableAt <= now)
            {
                effect = item;
            }

            if (oldest == null || (combat && item.impactPriority < oldest.impactPriority)
                || ((!combat || item.impactPriority == oldest.impactPriority) && item.availableAt < oldest.availableAt))
            {
                oldest = item;
            }
        }

        if (combat && activeCombat >= (combatSettings != null ? combatSettings.EffectLimit(quality) : 8 + quality * 8))
        {
            if (cue == Cue.CombatShock && oldestSpark != null && (effect != null || kindCount < Capacity(cue)))
            {
                // A combo or critical can use the space of an ordinary spark.
                oldestSpark.availableAt = now;
                oldestSpark.gameObject.SetActive(false);
            }
            else
            {
                if (oldest == null || oldest.availableAt <= now || oldest.impactPriority > priority) return false;
                effect = oldest;
            }
        }

        if (effect == null && kindCount < Capacity(cue) && pool.Count < PoolLimit)
        {
            effect = Create(cue);
        }
        // Preserve the newest surface feedback under saturation without allocating another object.
        if (effect == null && (cue == Cue.Impact || cue == Cue.Muzzle || cue == Cue.ArtilleryBurst || cue == Cue.WaterImpact || cue == Cue.CombatHit))
        {
            if (!combat || oldest != null && oldest.impactPriority <= priority) effect = oldest;
        }
        if (effect == null && cue == Cue.CombatShock && priority > 1 && oldest != null && oldest.impactPriority <= priority)
            effect = oldest;

        if (effect == null) return false;
        effect.owner = owner;
        effect.impactPriority = priority;
        if (effect.combatBurst != null)
        {
            if (cue == Cue.Muzzle)
            {
                look = BeachImpactLook.Muzzle;
                if (tint.maxColorComponent <= 0f) tint = new Color(1f, 0.53f, 0.17f);
                directional = true;
            }

            effect.lifetime = BeachImpactBurst.Duration(look);
            effect.combatBurst.Restart(look, tint, quality, unchecked(++impactSeed * 2654435761u));
        }
        effect.transform.localScale = effect.authoredScale * Mathf.Max(0.1f, scale);
        effect.transform.SetPositionAndRotation(
            point,
            directional ? Quaternion.LookRotation(normal.sqrMagnitude > 0.01f ? normal : Vector3.forward) : effect.meshes.Length > 0 ? Quaternion.identity : Quaternion.LookRotation(normal.sqrMagnitude > 0.01f ? normal : Vector3.up)
        );
        effect.gameObject.SetActive(true);
        effect.startedAt = now;
        effect.availableAt = now + effect.lifetime;
        foreach (var mesh in effect.meshes)
        {
            mesh.Play();
        }

        foreach (var ps in effect.systems)
        {
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (combat)
            {
                var main = ps.main;
                main.startColor = tint;
                main.maxParticles = 8 + quality * 8;
                main.simulationSpeed = 1.25f;
            }
            ps.Play(false);
        }

        effect.DrawAccents(now);
        if (effect.combatBurst != null) effect.DrawCombatEffect(now, Camera.main);
        return true;
    }

    private void DrawCombatEffect(float now, Camera camera) => combatBurst?.Draw(Mathf.Max(0f, now - startedAt), camera);

    private void DrawAccents(float now)
    {
        if (accents == null) return;
        float duration = kind == Cue.BossGuard ? 1.85f : kind == Cue.BossRoar ? 0.85f : kind == Cue.ArtilleryBurst ? 0.38f : 0.62f;
        float age = Mathf.Max(0f, now - startedAt);
        for (int stroke = 0; stroke < accents.Length; stroke++)
        {
            float phase = Mathf.Clamp01((age - stroke * 0.045f) / duration);
            var line = accents[stroke];
            line.enabled = age >= stroke * 0.045f && phase < 1f;
            if (!line.enabled) continue;
            float spread = 1f - Mathf.Pow(1f - phase, 3f);
            Color tint = kind == Cue.BossGuard ? new Color(0.35f, 0.85f, 1f) : kind == Cue.BossGust ? new Color(0.7f, 1f, 0.95f) : kind == Cue.BossRoar ? new Color(0.85f, 0.65f, 1f) : new Color(1f, 0.72f, 0.3f);
            tint.a = Mathf.Min(1f, (1f - phase) * 2f) * (kind == Cue.BossGust ? 0.58f : 0.82f);
            line.startColor = line.endColor = tint;
            line.widthMultiplier = Mathf.Lerp(kind == Cue.BossClaw ? 0.16f : 0.095f, 0.025f, phase);
            var points = accentPoints[stroke];
            for (int i = 0; i < points.Length; i++)
            {
                float t = i / (float)(points.Length - 1);
                float angle = t * Mathf.PI * 2f;
                if (kind == Cue.BossClaw)
                {
                    angle = Mathf.Lerp(-1.02f, 1.02f, t) + phase * 0.08f;
                    float radius = 2.1f + stroke * 0.22f;
                    points[i] = new Vector3(Mathf.Sin(angle) * radius, 0.5f + stroke * 0.2f + Mathf.Sin(t * Mathf.PI) * 0.65f, Mathf.Cos(angle) * radius);
                }
                else if (kind == Cue.BossGust)
                {
                    // Each gust is placed in one danger strip; keep its inner edge away from the safe gap.
                    points[i] = new Vector3(Mathf.Lerp(-3.2f, 3.2f, t), 0.3f + stroke * 0.48f + Mathf.Sin(t * Mathf.PI) * 0.32f, phase * 0.9f - 0.45f + Mathf.Cos(t * Mathf.PI * 2f + age * 6f) * 0.18f);
                }
                else if (kind == Cue.BossCharge)
                {
                    points[i] = new Vector3((stroke == 0 ? -1f : 1f) * (1.15f + Mathf.Sin(t * Mathf.PI) * 0.2f), 0.3f + Mathf.Sin(t * Mathf.PI) * 0.35f, -t * (2f + spread * 2f));
                }
                else if (kind == Cue.BossBreath)
                {
                    points[i] = new Vector3(Mathf.Sin(t * Mathf.PI * 2f + stroke * Mathf.PI + age * 8f) * (0.2f + t * 0.75f), Mathf.Cos(t * Mathf.PI * 2f + stroke * Mathf.PI) * 0.22f, 0.4f + t * (2f + spread * 3f));
                }
                else if (kind == Cue.BossGuard)
                {
                    float segment = t * 6f;
                    float corner = Mathf.Floor(segment);
                    float a = corner * Mathf.PI / 3f + age * 0.16f;
                    float b = a + Mathf.PI / 3f;
                    Vector3 first = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 second = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                    points[i] = Vector3.Lerp(first, second, segment - corner) * 2.25f + Vector3.up * (0.3f + stroke * 0.7f);
                }
                else
                {
                    float reach = kind == Cue.BossRoar ? 7.6f : kind == Cue.ArtilleryBurst ? 1.45f : kind == Cue.BossRain ? 2.05f : 3.8f;
                    float radius = Mathf.Lerp(0.35f, reach - stroke * 0.25f, spread);
                    points[i] = new Vector3(Mathf.Cos(angle) * radius, 0.08f + stroke * (kind == Cue.BossRoar ? 0.24f : 0.025f), Mathf.Sin(angle) * radius);
                }
            }

            line.SetPositions(points);
        }
    }

    private void Update()
    {
        if (Time.time >= availableAt)
        {
            gameObject.SetActive(false);
            return;
        }

        DrawAccents(Time.time);
    }

    private void LateUpdate()
    {
        if (combatBurst != null) DrawCombatEffect(Time.time, Camera.main);
    }

    private void OnDisable()
    {
        if (systems != null)
        {
            foreach (var ps in systems)
            {
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }

    private void OnDestroy()
    {
        combatBurst?.Dispose();
        pool.Remove(this);
    }
}
