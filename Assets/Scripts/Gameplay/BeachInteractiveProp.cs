using UnityEngine;

/// <summary>
/// Optional tactical props: supplies are free, barrels and cannons can hurt enemies.
/// </summary>
public sealed class BeachInteractiveProp : MonoBehaviour, IDamageable
{
    public enum Kind
    {
        AmmoCrate,
        MedicineChest,
        PowderBarrel,
        Cannon
    }

    private Kind kind;
    private PlayerCombat combat;
    private Health playerHealth;
    private Transform player;
    private EnemyDirector enemies;
    private float durability = 35f;
    private float readyAt;
    private int cannonShots = 3;
    private int ammoAmount = 24;

    public int AmmoAmount => ammoAmount;

    public void SetAmmoAmount(int amount) => ammoAmount = Mathf.Clamp(amount, 1, WeaponAmmo.ReserveLimit);

    private bool used;

    public bool ChainEnabled { get; set; }

    public Kind PropKind => kind;

    private static readonly System.Collections.Generic.List<BeachInteractiveProp> activeProps = new System.Collections.Generic.List<BeachInteractiveProp>();

    private void OnEnable()
    {
        if (!activeProps.Contains(this))
        {
            activeProps.Add(this);
        }
    }

    private void OnDisable() => activeProps.Remove(this);

    private readonly HitscanWeapon hitscan = new HitscanWeapon();

    public static void DetonateNear(Vector3 point, float radius)
    {
        for (int i = activeProps.Count - 1; i >= 0; i--)
        {
            if (i >= activeProps.Count) continue;
            var prop = activeProps[i];
            if (prop != null && !prop.used && prop.kind == Kind.PowderBarrel && (prop.transform.position - point).sqrMagnitude <= radius * radius)
            {
                prop.TakeDamage(100f);
            }
        }
    }

    public float CurrentHealth => used ? 0f : durability;

    public string ActionTitle => kind == Kind.AmmoCrate ? "拾取弹药" : kind == Kind.MedicineChest ? "打开急救箱" : kind == Kind.PowderBarrel ? "引爆火药桶" : "发射岸防炮";

    public string Hint => kind == Kind.AmmoCrate ? "备弹 +" + ammoAmount + " · 免费" : kind == Kind.MedicineChest ? "恢复 20 生命 · 免费" : kind == Kind.PowderBarrel ? "爆炸范围 6 米 · 也可射击引爆" : "近处敌人受击 · 剩余 " + cannonShots + " 发";

    public void Initialize(Kind type, Transform avatar, PlayerCombat weapon, Health health, EnemyDirector director)
    {
        kind = type;
        player = avatar;
        combat = weapon;
        playerHealth = health;
        enemies = director;
    }

    public bool CanUse
    {
        get
        {
            if (used || player == null || playerHealth == null || playerHealth.IsDead || Time.time < readyAt) return false;
            Vector3 delta = transform.position - player.position;
            delta.y = 0f;
            if (delta.sqrMagnitude > 2.8f * 2.8f || Mathf.Abs(transform.position.y - player.position.y) > 3f) return false;
            if (kind == Kind.AmmoCrate) return combat != null && combat.ReserveAmmo < WeaponAmmo.ReserveLimit;
            if (kind == Kind.MedicineChest) return playerHealth.CurrentHealth < playerHealth.MaxHealth;
            if (kind == Kind.Cannon)
            {
                RaycastHit hit;
                Transform target;
                return cannonShots > 0 && enemies != null && TryCannonHit(out hit, out target);
            }

            return true;
        }
    }

    public bool TryUse()
    {
        if (!CanUse) return false;
        if (kind == Kind.Cannon) return FireCannon();
        if (kind == Kind.AmmoCrate)
        {
            combat.AddReserveAmmo(ammoAmount);
        }
        else if (kind == Kind.MedicineChest)
        {
            playerHealth.Heal(20f);
        }
        else
        {
            used = true;
            Detonate();
        }

        if (kind != Kind.PowderBarrel)
        {
            BeachVfx.Play(BeachVfx.Cue.Collect, transform.position + Vector3.up * 0.5f);
        }

        used = true;
        gameObject.SetActive(false);
        return true;
    }

    public void TakeDamage(float amount)
    {
        if (used || kind != Kind.PowderBarrel || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
        durability -= amount;
        if (durability > 0f) return;
        used = true;
        Detonate();
        gameObject.SetActive(false);
    }

    private void Detonate()
    {
        BeachChapterMission.BlastObjectives(transform.position, 6f, 75f);
        BeachPropBurst.Show(transform.position, transform.position, true, transform.parent);
        if (ChainEnabled)
        {
            // Mark used before propagation so two nearby barrels cannot recurse forever.
            for (int i = activeProps.Count - 1; i >= 0; i--)
            {
                if (i >= activeProps.Count) continue;
                var prop = activeProps[i];
                if (prop != this && !prop.used && prop.kind == Kind.PowderBarrel && (prop.transform.position - transform.position).sqrMagnitude < 49f)
                {
                    prop.TakeDamage(100f);
                }
            }
        }
        // Explosion damage affects living enemies; barrel propagation was handled above.
        for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
        {
            if (i >= EnemyAI.ActiveEnemies.Count) continue;
            var enemy = EnemyAI.ActiveEnemies[i];
            if (enemy == null || enemy.State == EnemyAI.AIState.Dead || Vector3.Distance(enemy.transform.position, transform.position) > 6f)
            {
                continue;
            }

            var boss = enemy.GetComponent<BeachBossController>();
            if (boss != null)
            {
                boss.BreakArmor();
            }

            Vector3 origin = transform.position + Vector3.up * 0.9f;
            Vector3 aim = enemy.transform.position + Vector3.up * 0.8f;
            RaycastHit hit;
            if (hitscan.TryGetHit(new Ray(origin, aim - origin), 8f, Physics.DefaultRaycastLayers, transform, out hit))
            {
                HitscanWeapon.ApplyDamage(hit, 75f, enemy.transform);
            }
        }
    }

    private bool FireCannon()
    {
        RaycastHit hit;
        Transform target;
        if (!TryCannonHit(out hit, out target) || !HitscanWeapon.ApplyDamage(hit, 95f, target)) return false;
        Vector3 direction = hit.point - (transform.position + Vector3.up * 1.1f);
        Vector3 flat = direction;
        flat.y = 0f;
        if (flat.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(flat);
        }

        BeachPropBurst.Show(transform.position + Vector3.up * 1.1f, hit.point, false, transform.parent);
        cannonShots--;
        readyAt = Time.time + 8f;
        if (cannonShots == 0)
        {
            used = true;
        }

        return true;
    }

    private bool TryCannonHit(out RaycastHit nearest, out Transform target)
    {
        nearest = default;
        target = null;
        float distance = 35f * 35f;
        Vector3 origin = transform.position + Vector3.up * 1.1f;
        foreach (var enemy in EnemyAI.ActiveEnemies)
        {
            if (enemy == null || enemy.State == EnemyAI.AIState.Dead) continue;
            Vector3 aim = enemy.transform.position + Vector3.up;
            float squared = (aim - origin).sqrMagnitude;
            if (squared > distance) continue;
            RaycastHit hit;
            if (!hitscan.TryGetHit(new Ray(origin, aim - origin), 36f, Physics.DefaultRaycastLayers, transform, out hit) || !hit.collider.transform.IsChildOf(enemy.transform))
            {
                continue;
            }

            distance = squared;
            nearest = hit;
            target = enemy.transform;
        }

        return target != null;
    }
}
