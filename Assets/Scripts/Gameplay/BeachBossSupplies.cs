using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Two reachable ammo boxes prevent the first boss's armor from creating a supply deadlock.
/// </summary>
public sealed partial class BeachChapterMission
{
    private int bossAmmoSpawned;
    private float nextBossAmmoAttempt;

    public int BossAmmoSpawned => bossAmmoSpawned;

    private bool FixedBossSupplies => chapter != null && chapter.Id == 4 && stageWave == 3;

    public static int BossAmmoAmount(int index, int weapon, float health, int available)
    {
        var definition = BeachWeaponCatalog.Get(weapon);
        float damage = definition.Damage * (weapon == 2 ? definition.PelletCount * 0.65f : 1f);
        // Allow one reaction second in each stun and include reload time in expected damage output.
        float cycle = definition.FireInterval + definition.Reload / definition.Magazine;
        float windowDamage = damage * 0.6f * (BeachBossController.ArmorStunDuration - 1f) / cycle * (index == 0 ? 1f : 2f);
        float protectedHealth = Mathf.Max(health * 0.25f, health * 0.5f - windowDamage * (1f - BeachBossController.ClosedArmorFactor));
        // 60% accuracy and a 10% reserve margin; armor always returns at full strength.
        int budget = Mathf.CeilToInt(protectedHealth / (damage * 0.6f * BeachBossController.ClosedArmorFactor) * 1.1f);
        int originalAmount = Mathf.Clamp(
            Mathf.CeilToInt(Mathf.Max(0, budget - available) / (float)definition.Magazine) * definition.Magazine,
            definition.Magazine,
            WeaponAmmo.ReserveLimit
        );
        // Smaller safety boxes leave a reason to earn supply from the guards.
        return Mathf.RoundToInt(originalAmount * (2f / 3f));
    }

    private void TickBossSupplies()
    {
        if (!FixedBossSupplies || bossAmmoSpawned >= 2 || combat == null || enemies == null || Time.time < nextBossAmmoAttempt)
        {
            return;
        }

        var boss = enemies.ActiveBoss;
        if (boss == null || boss.Health == null || boss.Health.IsDead)
        {
            return;
        }
        bool first = bossAmmoSpawned == 0;
        bool healthReady = boss.Health.CurrentHealth / boss.Health.MaxHealth <= (first ? 0.7f : 0.5f) + 0.00001f;
        bool lowAmmo = first && combat.TotalAmmo <= combat.MaxAmmo * 2;
        if (!healthReady && !lowAmmo) return;

        nextBossAmmoAttempt = Time.time + 1f;
        Vector3 position;
        if (!TryBossAmmoPosition(out position)) return;
        var prefab = ammoBoxPrefab != null ? ammoBoxPrefab : Resources.Load<GameObject>("BeachOverhaul/ammo-case");
        if (prefab == null) return;
        int available = combat.TotalAmmo;
        foreach (var item in props)
        {
            if (item != null && item.gameObject.activeSelf && item.PropKind == BeachInteractiveProp.Kind.AmmoCrate)
            {
                available += item.AmmoAmount;
            }
        }

        int amount = BossAmmoAmount(bossAmmoSpawned, combat.EquippedWeapon, boss.Health.MaxHealth, available);
        var box = Instantiate(prefab, position, Quaternion.identity, missionRoot.transform);
        box.name = "Boss ammo box " + (bossAmmoSpawned + 1) + " · " + amount;
        var renderers = box.GetComponentsInChildren<Renderer>();
        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            box.transform.position += Vector3.up * (position.y - bounds.min.y);
        }

        var collider = box.GetComponent<BoxCollider>();
        if (collider == null)
        {
            collider = box.AddComponent<BoxCollider>();
            BeachCollisionGeometry.FitBox(box, collider);
        }

        var pickup = box.GetComponent<BeachInteractiveProp>();
        if (pickup == null)
        {
            pickup = box.AddComponent<BeachInteractiveProp>();
        }

        pickup.Initialize(BeachInteractiveProp.Kind.AmmoCrate, player, combat, playerHealth, enemies);
        pickup.SetAmmoAmount(amount);
        props.Add(pickup);
        bossAmmoSpawned++;
        BeachVfx.Play(BeachVfx.Cue.Collect, position + Vector3.up * 0.5f);
    }

    private bool TryBossAmmoPosition(out Vector3 position)
    {
        position = player.position;
        NavMeshHit origin;
        NavMeshHit ground;
        if (!NavMesh.SamplePosition(player.position, out origin, 8f, NavMesh.AllAreas)) return false;
        var path = new NavMeshPath();
        for (int i = 0; i < 16; i++)
        {
            float angle = (i * 137.5f + bossAmmoSpawned * 91f) * Mathf.Deg2Rad;
            Vector3 desired = origin.position + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (4f + i % 3);
            if (refuge != null && refuge.Arena != null)
            {
                desired = refuge.Arena.Clamp(desired, 2f);
            }

            if (!NavMesh.SamplePosition(desired, out ground, 1.5f, NavMesh.AllAreas) || refuge != null && refuge.WaterZone != null && !refuge.WaterZone.IsDryGround(ground.position, 1f))
            {
                continue;
            }

            bool crowded = false;
            foreach (var item in props)
            {
                if (item != null && item.gameObject.activeSelf && (item.transform.position - ground.position).sqrMagnitude < 9f)
                {
                    crowded = true;
                    break;
                }
            }

            if (crowded || !NavMesh.CalculatePath(origin.position, ground.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            {
                continue;
            }

            position = ground.position;
            return true;
        }

        return false;
    }
}
