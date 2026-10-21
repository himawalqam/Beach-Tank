using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bounded visible hostile projectiles. Swept collisions respect cover and the locked windup aim.
/// </summary>
public sealed class BeachEnemyBolt : MonoBehaviour
{
    private static readonly List<BeachEnemyBolt> pool = new List<BeachEnemyBolt>(32);
    private Transform owner;
    private Transform target;
    private WaterRefugeZone water;
    private bool crossedWater;
    private Vector3 velocity;
    private float remaining;
    private float damage;
    private LayerMask mask;
    private readonly HitscanWeapon weapon = new HitscanWeapon();
    private TrailRenderer trail;
    private GameObject fireVisual;
    private ParticleSystem[] fireParticles;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPool()
    {
        pool.Clear();
    }

    public static bool Launch(
        Transform owner,
        Transform target,
        Vector3 start,
        Vector3 lockedAim,
        float damage,
        LayerMask mask,
        float maxRange = 60f,
        WaterRefugeZone zone = null,
        float size = 0.23f,
        float speed = 18f,
        bool bossFire = false
    )
    {
        BeachEnemyBolt bolt = null;
        for (int i = pool.Count - 1; i >= 0; i--)
        {
            if (pool[i] == null)
            {
                pool.RemoveAt(i);
                continue;
            }

            if (!pool[i].gameObject.activeSelf)
            {
                bolt = pool[i];
            }
        }

        if (bolt == null && pool.Count < 32)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Hostile energy bolt";
            if (Application.isPlaying)
            {
                Destroy(go.GetComponent<Collider>());
            }
            else
            {
                DestroyImmediate(go.GetComponent<Collider>());
            }

            go.transform.localScale = Vector3.one * 0.23f;
            go.GetComponent<Renderer>().sharedMaterial = Resources.Load<Material>("BeachAnime/Warning");
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bolt = go.AddComponent<BeachEnemyBolt>();
            bolt.trail = go.AddComponent<TrailRenderer>();
            bolt.trail.time = 0.14f;
            bolt.trail.startWidth = 0.16f;
            bolt.trail.endWidth = 0;
            bolt.trail.sharedMaterial = go.GetComponent<Renderer>().sharedMaterial;
            bolt.trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pool.Add(bolt);
        }

        if (bolt == null) return false;
        bolt.owner = owner;
        bolt.target = target;
        bolt.damage = damage;
        bolt.mask = mask;
        speed = Mathf.Max(1f, speed);
        bolt.remaining = Mathf.Min(3.2f, Mathf.Max(0.1f, maxRange) / speed);
        var refuge = target != null ? target.GetComponent<PlayerWaterRefuge>() : null;
        bolt.water = zone != null ? zone : refuge != null ? refuge.WaterZone : null;
        bolt.crossedWater = false;
        bolt.transform.localScale = Vector3.one * size;
        bolt.trail.startWidth = size * 0.7f;
        if (bossFire && bolt.fireVisual == null)
        {
            var prefab = Resources.Load<GameObject>("BeachBoss/Fireball");
            if (prefab != null)
            {
                bolt.fireVisual = Instantiate(prefab, bolt.transform, false);
                bolt.fireParticles = bolt.fireVisual.GetComponentsInChildren<ParticleSystem>(true);
            }
        }

        if (bolt.fireVisual != null)
        {
            bolt.fireVisual.SetActive(bossFire);
        }

        bolt.GetComponent<Renderer>().enabled = !bossFire || bolt.fireVisual == null;
        bolt.trail.startColor = bossFire ? new Color(1f, 0.65f, 0.2f) : Color.white;
        bolt.trail.endColor = bossFire ? new Color(1f, 0.24f, 0.06f, 0f) : new Color(1f, 1f, 1f, 0f);
        bolt.velocity = (lockedAim - start).normalized * speed;
        bolt.transform.SetPositionAndRotation(
            start,
            bolt.velocity.sqrMagnitude > 0.001f ? Quaternion.LookRotation(bolt.velocity) : Quaternion.identity
        );
        bolt.gameObject.SetActive(true);
        bolt.trail.Clear();
        if (bossFire && bolt.fireParticles != null)
        {
            foreach (var ps in bolt.fireParticles)
            {
                ps.Clear(false);
                ps.Play(false);
            }
        }

        return true;
    }

    private void Update() => Tick(Time.deltaTime);

    public void Tick(float deltaTime)
    {
        if (deltaTime <= 0 || !gameObject.activeSelf) return;
        if (owner == null || target == null || !owner.gameObject.activeInHierarchy)
        {
            gameObject.SetActive(false);
            return;
        }

        float step = Mathf.Min(deltaTime, remaining);
        Vector3 move = velocity * step;
        RaycastHit hit;
        var ray = new Ray(transform.position, move.normalized);
        bool blocked = weapon.TryGetHit(ray, move.magnitude + 0.1f, mask, owner, out hit, c => c.GetComponentInParent<EnemyAI>() != null);
        RaycastHit waterHit;
        if (!crossedWater && water != null && water.TryRaycastSurface(ray, blocked ? Mathf.Min(move.magnitude, hit.distance) : move.magnitude, out waterHit))
        {
            crossedWater = true;
            BeachVfx.Play(BeachVfx.Cue.WaterImpact, waterHit.point + waterHit.normal * 0.04f, waterHit.normal);
        }

        if (blocked)
        {
            HitscanWeapon.ApplyDamage(hit, damage, target);
            if (fireVisual != null && fireVisual.activeSelf)
            {
                BeachVfx.PlayBoss(BeachVfx.Cue.BossRain, hit.point, Vector3.forward, 0.35f, owner);
            }
            else
            {
                BeachVfx.Play(BeachVfx.Cue.Impact, hit.point + hit.normal * 0.04f, hit.normal);
            }

            gameObject.SetActive(false);
            return;
        }

        transform.position += move;
        remaining -= step;
        if (remaining <= 0)
        {
            gameObject.SetActive(false);
        }
    }

    private void OnDisable()
    {
        if (fireParticles != null)
        {
            foreach (var ps in fireParticles)
            {
                ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }
}
