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
        BossRain
    }

    public const int PoolLimit = 73;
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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPool()
    {
        pool.Clear();
        for (int i = 0; i < prefabs.Length; i++)
        {
            prefabs[i] = null;
            loaded[i] = false;
        }
    }

    private static int Capacity(Cue cue) => cue >= Cue.BossClaw ? cue == Cue.BossGust || cue == Cue.BossRain ? 4 : cue == Cue.BossCharge || cue == Cue.BossGuard ? 1 : 2 : cue == Cue.Impact || cue == Cue.WaterImpact ? 12 : cue == Cue.Muzzle || cue == Cue.ArtilleryBurst ? 6 : cue == Cue.Blast || cue == Cue.PowderBlast ? 4 : cue == Cue.GroundSlam ? 2 : 3;

    public static void Prewarm()
    {
        if (Application.isPlaying)
        {
            WarmPool();
        }
    }

    private static void WarmPool()
    {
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
        if (!loaded[index])
        {
            loaded[index] = true;
            prefabs[index] = Resources.Load<GameObject>((index < 5 ? "BeachAnime/" : index < 10 ? "BeachCombat/" : "BeachBoss/") + cue);
        }

        if (prefabs[index] == null) return null;
        var root = Instantiate(prefabs[index]);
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

        pool.Add(effect);
        return effect;
    }

    public static void Play(Cue cue, Vector3 point, Vector3 normal = default)
    {
        if (!Application.isPlaying) return;
        PlayAt(cue, point, normal, Time.time);
    }

    private static bool PlayAt(Cue cue, Vector3 point, Vector3 normal, float now) => Activate(cue, point, normal, now, 1f, null, false);

    public static void PlayBoss(Cue cue, Vector3 point, Vector3 forward, float scale = 1f, Transform owner = null)
    {
        if (Application.isPlaying)
        {
            Activate(cue, point, forward, Time.time, scale, owner, true);
        }
    }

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
    {
        BeachVfx effect = null;
        BeachVfx oldest = null;
        int kindCount = 0;
        for (int i = pool.Count - 1; i >= 0; i--)
        {
            if (pool[i] == null)
            {
                pool.RemoveAt(i);
                continue;
            }

            var item = pool[i];
            if (item.kind != cue) continue;
            kindCount++;
            if (item.availableAt <= now)
            {
                effect = item;
            }

            if (oldest == null || item.availableAt < oldest.availableAt)
            {
                oldest = item;
            }
        }

        if (effect == null && kindCount < Capacity(cue) && pool.Count < PoolLimit)
        {
            effect = Create(cue);
        }
        // Preserve the newest surface feedback under saturation without allocating another object.
        if (effect == null && (cue == Cue.Impact || cue == Cue.Muzzle || cue == Cue.ArtilleryBurst || cue == Cue.WaterImpact))
        {
            effect = oldest;
        }

        if (effect == null) return false;
        effect.owner = owner;
        effect.transform.localScale = effect.authoredScale * Mathf.Max(0.1f, scale);
        effect.transform.SetPositionAndRotation(
            point,
            directional ? Quaternion.LookRotation(normal.sqrMagnitude > 0.01f ? normal : Vector3.forward) : effect.meshes.Length > 0 ? Quaternion.identity : Quaternion.LookRotation(normal.sqrMagnitude > 0.01f ? normal : Vector3.up)
        );
        effect.gameObject.SetActive(true);
        effect.availableAt = now + effect.lifetime;
        foreach (var mesh in effect.meshes)
        {
            mesh.Play();
        }

        foreach (var ps in effect.systems)
        {
            ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.Play(false);
        }

        return true;
    }

    private void Update()
    {
        if (Time.time >= availableAt)
        {
            gameObject.SetActive(false);
        }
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

    private void OnDestroy() => pool.Remove(this);
}
