using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Character-specific effects owned by the player. Temporary world effects never enter saves.
/// </summary>
public sealed class BeachCharacterSkillRuntime : MonoBehaviour
{
    public const float MarkRange = 40f;
    private PlayerCombat combat;
    private Health health;
    private BeachCharacterAbilities.Definition definition;
    private readonly HitscanWeapon query = new HitscanWeapon();
    private readonly BeachSkillGround ground = new BeachSkillGround();

    public string FailureMessage { get; private set; }

    private GameObject decoy;
    private GameObject turret;
    private GameObject frost;
    private GameObject grenade;
    private float decoyUntil;
    private float turretUntil;
    private float frostUntil;
    private float nextTurret;
    private float nextFrost;
    private float nextDecoyScan;
    private Vector3 frostPoint;
    private Vector3 grenadeOrigin;
    private Vector3 grenadePoint;
    private float grenadeStarted;
    private readonly System.Collections.Generic.List<BeachSkillVisual> effects = new System.Collections.Generic.List<BeachSkillVisual>();

    public void Configure(PlayerCombat weapon, Health hp, BeachCharacterAbilities.Definition ability = null)
    {
        combat = weapon;
        health = hp;
        definition = ability;
    }

    public bool TryActivate(BeachCharacterSkill skill, Health selectedTarget = null)
    {
        if (combat == null || health == null || health.IsDead) return false;
        FailureMessage = "请瞄准可见敌人后释放技能";
        Vector3 placement = default(Vector3);
        if (skill == BeachCharacterSkill.Decoy || skill == BeachCharacterSkill.Frost || skill == BeachCharacterSkill.Turret)
        {
            if (!ground.TryPlace(transform, combat.WeaponAimTarget, skill == BeachCharacterSkill.Frost ? 10f : 3f, out placement))
            {
                FailureMessage = "前方没有可达地面 · 调整位置后重试";
                return false;
            }
        }

        switch (skill)
        {
            case BeachCharacterSkill.Pulse:
                AreaDamage(transform.position, 4.5f, 35f, false, false);
                health.Protect(0.4f);
                BeachAbilityRing.Create(transform.position, new Color(0.1f, 0.8f, 1f), 4.5f);
                var pulse = Effect("Skill_Pulse", null, transform.position, new Color(0.1f, 0.8f, 1f, 0.7f), 0.7f);
                pulse.Expanding = true;
                pulse.Ring("Wave front", 4.5f, 0.12f, new Color(0.1f, 0.8f, 1f, 0.8f));
                pulse.Ring("Inner wave", 2.5f, 0.2f, new Color(0.4f, 0.95f, 1f, 0.6f));
                pulse.Advance(Time.time);
                break;
            case BeachCharacterSkill.Decoy:
                ClearDecoy();
                var projection = BeachSkillVisual.Create("海市诱饵", null, placement, new Color(0.1f, 0.85f, 1f, 0.4f), 6f);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(projection.gameObject, gameObject.scene);
                projection.Projection(transform);
                projection.Ring("Projection base", 0.8f, 0.08f, new Color(0.1f, 0.9f, 1f, 0.8f));
                decoy = projection.gameObject;
                var capsule = decoy.AddComponent<CapsuleCollider>();
                capsule.height = 2f;
                capsule.radius = 0.4f;
                capsule.center = Vector3.up;
                var decoyHealth = decoy.AddComponent<Health>();
                decoyHealth.SetEncounterMaxHealth(10000f);
                decoyHealth.Protect(5f);
                decoyUntil = Time.time + 6f;
                nextDecoyScan = Time.time + 0.5f;
                for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
                {
                    var enemy = EnemyAI.ActiveEnemies[i];
                    if (enemy != null && (enemy.transform.position - decoy.transform.position).sqrMagnitude <= 144f)
                    {
                        enemy.TryDecoy(decoy.transform, decoyUntil);
                    }
                }

                break;
            case BeachCharacterSkill.Overclock:
                combat.Overclock(8f, definition != null && definition.Skill == skill && definition.UnlimitedAmmo);
                EnsureBuffVisuals();
                break;
            case BeachCharacterSkill.Grenade:
                ClearObject(ref grenade);
                grenadeOrigin = transform.position + Vector3.up;
                grenadePoint = GroundPoint(12f);
                grenadeStarted = Time.time;
                var shell = BeachSkillVisual.Create("爆破榴弹", null, grenadeOrigin, new Color(1f, 0.45f, 0.08f, 0.9f), 1f);
                shell.Shape("Grenade core", PrimitiveType.Sphere, Vector3.zero, Vector3.one * 0.3f);
                var trail = shell.gameObject.AddComponent<TrailRenderer>();
                trail.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
                trail.time = 0.3f;
                trail.startWidth = 0.18f;
                trail.endWidth = 0.02f;
                trail.startColor = new Color(1f, 0.6f, 0.1f);
                trail.endColor = new Color(1f, 0.15f, 0.05f, 0);
                grenade = shell.gameObject;
                break;
            case BeachCharacterSkill.Medic:
                health.Heal(40f);
                health.ReduceDamage(0.65f, 5f);
                BeachChapterMission.SupportNearby(transform.position, 6f, 45f, 0f, 0f);
                BeachAbilityRing.Create(transform.position, new Color(0.3f, 1f, 0.5f), 2f);
                EnsureBuffVisuals();
                break;
            case BeachCharacterSkill.Mark:
                Health target = selectedTarget != null ? selectedTarget : AimedEnemy(MarkRange);
                if (!CanMarkTarget(target)) return false;
                combat.Mark(target, 8f);
                BeachAbilityRing.Create(target.transform.position, new Color(1f, 0.35f, 0.25f), 1.3f);
                var markedAI = target.GetComponent<EnemyAI>();
                if (markedAI != null)
                {
                    markedAI.InterruptAttack(1.25f);
                }

                var markedBoss = target.GetComponent<BeachBossController>();
                if (markedBoss != null)
                {
                    markedBoss.InterruptSkill(1.25f);
                    BeachChapterMission.InterruptBossAttack(markedBoss);
                }

                var mark = Effect("Skill_Mark", target.transform, target.transform.position, new Color(1f, 0.22f, 0.08f, 0.8f), 8f);
                mark.Follow(target);
                mark.Ring("Target bracket", 0.85f, 1.2f, new Color(1f, 0.2f, 0.1f, 0.9f), true);
                mark.Ring("Target ground", 1.1f, 0.1f, new Color(1f, 0.3f, 0.1f, 0.8f));
                var pointer = mark.Shape("Priority diamond", PrimitiveType.Cube, new Vector3(0, 2.5f, 0), Vector3.one * 0.3f);
                pointer.transform.localRotation = Quaternion.Euler(0, 0, 45);
                break;
            case BeachCharacterSkill.Frost:
                ClearObject(ref frost);
                frostPoint = placement;
                var field = BeachSkillVisual.Create("寒潮领域", null, frostPoint, new Color(0.4f, 0.85f, 1f, 0.6f), 8f);
                field.GroundField(ground, transform, 6f);
                frost = field.gameObject;
                frostUntil = Time.time + 8f;
                nextFrost = Time.time;
                break;
            case BeachCharacterSkill.Turret:
                ClearObject(ref turret);
                var sentry = BeachSkillVisual.Create("哨戒炮", null, placement, new Color(0.2f, 0.8f, 1f, 0.8f), 12f);
                sentry.Shape("Armored receiver", PrimitiveType.Cube, Vector3.up * 0.85f, new Vector3(0.7f, 0.4f, 0.55f));
                sentry.Shape(
                    "Twin barrel left",
                    PrimitiveType.Cylinder,
                    new Vector3(-0.2f, 0.9f, 0.55f),
                    new Vector3(0.12f, 0.45f, 0.12f)
                ).transform.localRotation = Quaternion.Euler(90, 0, 0);
                sentry.Shape(
                    "Twin barrel right",
                    PrimitiveType.Cylinder,
                    new Vector3(0.2f, 0.9f, 0.55f),
                    new Vector3(0.12f, 0.45f, 0.12f)
                ).transform.localRotation = Quaternion.Euler(90, 0, 0);
                for (int i = 0; i < 3; i++)
                {
                    float angle = i * Mathf.PI * 2 / 3;
                    var leg = sentry.Shape(
                        "Tripod leg",
                        PrimitiveType.Cube,
                        new Vector3(Mathf.Cos(angle) * 0.3f, 0.3f, Mathf.Sin(angle) * 0.3f),
                        new Vector3(0.12f, 0.7f, 0.12f)
                    );
                    leg.transform.localRotation = Quaternion.Euler(20, i * 120, 20);
                }

                sentry.Ring("Deployment perimeter", 1.3f, 0.1f, new Color(0.3f, 0.9f, 1f, 0.7f));
                turret = sentry.gameObject;
                turretUntil = Time.time + 12f;
                nextTurret = Time.time;
                break;
            case BeachCharacterSkill.Shield:
                health.GiveShield(90f, 8f);
                BeachChapterMission.SupportNearby(transform.position, 6f, 0f, 60f, 6f);
                BeachAbilityRing.Create(transform.position, new Color(0.6f, 0.8f, 1f), 2f);
                EnsureBuffVisuals();
                break;
        }

        return true;
    }

    public void Tick(float now)
    {
        if (health == null || health.IsDead)
        {
            ClearWorld();
            return;
        }

        EnsureBuffVisuals();
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            if (effects[i] != null && effects[i].Advance(now)) continue;
            if (effects[i] != null)
            {
                var go = effects[i].gameObject;
                ClearObject(ref go);
            }

            effects.RemoveAt(i);
        }

        if (decoy != null)
        {
            decoy.GetComponent<BeachSkillVisual>().Advance(now);
        }

        if (decoy != null && now < decoyUntil && now >= nextDecoyScan)
        {
            nextDecoyScan = now + 0.5f;
            foreach (var enemy in EnemyAI.ActiveEnemies)
            {
                if (enemy != null && enemy.gameObject.scene == gameObject.scene && (enemy.transform.position - decoy.transform.position).sqrMagnitude <= 196f && Visible(decoy.transform.position + Vector3.up, enemy))
                {
                    enemy.TryDecoy(decoy.transform, decoyUntil);
                }
            }
        }

        if (frost != null)
        {
            frost.GetComponent<BeachSkillVisual>().Advance(now);
        }

        if (turret != null)
        {
            turret.GetComponent<BeachSkillVisual>().Advance(now);
        }

        if (grenade != null)
        {
            float flight = Mathf.Clamp01((now - grenadeStarted) / 0.45f);
            Vector3 next = Vector3.Lerp(grenadeOrigin, grenadePoint, flight) + Vector3.up * Mathf.Sin(flight * Mathf.PI) * 2f;
            Vector3 step = next - grenade.transform.position;
            RaycastHit hit = default(RaycastHit);
            bool impact = step.sqrMagnitude > 0.0001f && query.TryGetHit(
                new Ray(grenade.transform.position, step.normalized),
                step.magnitude,
                Physics.DefaultRaycastLayers,
                transform,
                out hit
            );
            if (impact)
            {
                next = hit.point;
            }

            grenade.transform.position = next;
            if (impact || flight >= 1f)
            {
                ClearObject(ref grenade);
                AreaDamage(next, 4f, 90f, true, true);
                BeachChapterMission.BlastObjectives(next, 4f, 90f);
                BeachInteractiveProp.DetonateNear(next, 4f);
                BeachVfx.Play(BeachVfx.Cue.PowderBlast, next + Vector3.up * 0.5f);
                BeachAbilityRing.Create(next, new Color(1f, 0.6f, 0.15f), 4f);
            }
        }

        if (decoy != null && now >= decoyUntil)
        {
            Vector3 point = decoy.transform.position;
            ClearDecoy();
            AreaDamage(point, 4f, 40f, false, false);
            BeachVfx.Play(BeachVfx.Cue.PowderBlast, point);
        }

        if (frost != null)
        {
            if (now >= frostUntil)
            {
                ClearObject(ref frost);
            }
            else if (now >= nextFrost)
            {
                nextFrost += 1f;
                for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
                {
                    if (i >= EnemyAI.ActiveEnemies.Count) continue;
                    var enemy = EnemyAI.ActiveEnemies[i];
                    if (enemy == null || enemy.State == EnemyAI.AIState.Dead || !ground.Contains(transform, frostPoint, enemy.transform.position, 6f))
                    {
                        continue;
                    }

                    var status = enemy.GetComponent<BeachEnemyStatus>();
                    if (status == null)
                    {
                        status = enemy.gameObject.AddComponent<BeachEnemyStatus>();
                    }

                    status.Freeze(1.1f, enemy.GetComponent<BeachBossController>() != null);
                    var type = enemy.GetComponent<BeachEnemyArchetype>();
                    if (type != null && (type.Kind == BeachEnemyKind.Charge || type.Kind == BeachEnemyKind.Leaper))
                    {
                        enemy.InterruptAttack(0.3f);
                    }

                    Damage(enemy, 12f, false);
                }
            }
        }

        if (turret != null)
        {
            if (now >= turretUntil)
            {
                ClearObject(ref turret);
            }
            else if (now >= nextTurret)
            {
                nextTurret = now + 0.25f;
                EnemyAI nearest = null;
                float priority = float.NegativeInfinity;
                Vector3 origin = turret.transform.position + Vector3.up;
                for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
                {
                    var enemy = EnemyAI.ActiveEnemies[i];
                    if (enemy == null || enemy.State == EnemyAI.AIState.Dead) continue;
                    float square = (enemy.transform.position - origin).sqrMagnitude;
                    if (square > 225f || !Visible(origin, enemy)) continue;
                    var type = enemy.GetComponent<BeachEnemyArchetype>();
                    float score = (type == null ? 0f : type.Kind == BeachEnemyKind.Healer || type.Kind == BeachEnemyKind.Artillery ? 70f : type.Kind == BeachEnemyKind.Scout || type.Kind == BeachEnemyKind.Leaper ? 50f : 15f) - Mathf.Sqrt(square);
                    if (enemy.TargetVisible && enemy.CombatTarget != null && enemy.CombatTarget != transform)
                    {
                        score += 30f;
                    }

                    if (score <= priority) continue;
                    nearest = enemy;
                    priority = score;
                }

                if (nearest != null)
                {
                    Vector3 bearing = nearest.transform.position - turret.transform.position;
                    bearing.y = 0;
                    if (bearing.sqrMagnitude > 0.01f)
                    {
                        turret.transform.rotation = Quaternion.LookRotation(bearing);
                    }

                    BeachCombatBeam.Pulse(origin, nearest.transform.position + Vector3.up, new Color(0.3f, 0.9f, 1f));
                    Damage(nearest, 8f, false);
                }
            }
        }
    }

    public void ClearWorld()
    {
        ClearDecoy();
        ClearObject(ref turret);
        ClearObject(ref frost);
        ClearObject(ref grenade);
        foreach (var effect in effects)
        {
            if (effect != null)
            {
                var go = effect.gameObject;
                ClearObject(ref go);
            }
        }

        effects.Clear();
    }

    private BeachSkillVisual Effect(string title, Transform parent, Vector3 point, Color color, float seconds)
    {
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            if (effects[i] != null && effects[i].name == title)
            {
                var old = effects[i].gameObject;
                ClearObject(ref old);
                effects.RemoveAt(i);
            }
        }

        var fx = BeachSkillVisual.Create(title, parent, point, color, seconds);
        if (parent == null)
        {
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx.gameObject, gameObject.scene);
        }

        effects.Add(fx);
        return fx;
    }

    private bool HasEffect(string title) => effects.Exists(e => e != null && e.gameObject.activeSelf && e.name == title);

    public void EnsureBuffVisuals()
    {
        if (combat == null || health == null || health.IsDead) return;
        if (combat.OverclockRemaining > 0f && !HasEffect("Skill_Overclock"))
        {
            var fx = Effect("Skill_Overclock", transform, transform.position, new Color(1f, 0.55f, 0.1f, 0.6f), combat.OverclockRemaining);
            fx.Ring("Power coil low", 0.65f, 0.7f, new Color(1f, 0.55f, 0.1f, 0.8f), false, true);
            fx.Ring("Power coil high", 0.7f, 1.4f, new Color(1f, 0.8f, 0.15f, 0.8f), false, true);
            for (int i = 0; i < 6; i++)
            {
                fx.Mote(
                    "Charge spark",
                    PrimitiveType.Cube,
                    new Vector3(Mathf.Cos(i) * 0.55f, 0.3f, Mathf.Sin(i) * 0.55f),
                    new Vector3(0.07f, 0.3f, 0.07f)
                );
            }
        }

        if (health.ReductionRemaining > 0f && !HasEffect("Skill_Medic"))
        {
            var fx = Effect("Skill_Medic", transform, transform.position, new Color(0.15f, 1f, 0.4f, 0.65f), health.ReductionRemaining);
            fx.Ring("Recovery circle", 1.2f, 0.1f, new Color(0.2f, 1f, 0.4f, 0.8f));
            for (int i = 0; i < 3; i++)
            {
                var p = new Vector3(Mathf.Cos(i * 2.1f) * 0.8f, 0.2f, Mathf.Sin(i * 2.1f) * 0.8f);
                fx.Mote("Recovery cross vertical", PrimitiveType.Cube, p, new Vector3(0.1f, 0.4f, 0.1f));
                fx.Mote("Recovery cross horizontal", PrimitiveType.Cube, p, new Vector3(0.35f, 0.1f, 0.1f));
            }
        }

        if (health.Shield > 0f && !HasEffect("Skill_Shield"))
        {
            var fx = Effect("Skill_Shield", transform, transform.position, new Color(0.25f, 0.65f, 1f, 0.2f), health.ShieldRemaining);
            fx.Follow(health, true);
            fx.Shape("Electromagnetic shell", PrimitiveType.Sphere, Vector3.up, new Vector3(2.2f, 2.6f, 2.2f));
            fx.Ring("Shield belt", 1.1f, 1f, new Color(0.4f, 0.85f, 1f, 0.85f));
            fx.Ring("Shield arch", 1.2f, 1f, new Color(0.4f, 0.85f, 1f, 0.75f), true, true);
        }
    }

    private void ClearDecoy()
    {
        if (decoy == null) return;
        for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
        {
            if (EnemyAI.ActiveEnemies[i] != null)
            {
                EnemyAI.ActiveEnemies[i].ClearDecoy(decoy.transform);
            }
        }

        ClearObject(ref decoy);
    }

    private static void ClearObject(ref GameObject value)
    {
        if (value == null) return;
        value.SetActive(false);
        if (Application.isPlaying)
        {
            Destroy(value);
        }
        else
        {
            DestroyImmediate(value);
        }

        value = null;
    }

    private Vector3 GroundPoint(float range)
    {
        Vector3 origin = transform.position + Vector3.up;
        Vector3 direction = (combat.WeaponAimTarget - origin).normalized;
        if (direction.sqrMagnitude < 0.01f)
        {
            direction = transform.forward;
        }

        RaycastHit hit;
        Vector3 point = query.TryGetHit(new Ray(origin, direction), range, Physics.DefaultRaycastLayers, transform, out hit) ? hit.point : origin + direction * range;
        // Do not snap a projectile through a wall onto a surface behind it.
        NavMeshHit ground;
        if (NavMesh.SamplePosition(point, out ground, 2f, NavMesh.AllAreas) && (ground.position - transform.position).sqrMagnitude <= (range + 1f) * (range + 1f))
        {
            Vector3 delta = ground.position + Vector3.up * 0.2f - origin;
            RaycastHit blocker;
            if (!query.TryGetHit(
                new Ray(origin, delta.normalized),
                Mathf.Max(0f, delta.magnitude - 0.3f),
                Physics.DefaultRaycastLayers,
                transform,
                out blocker,
                c => c.GetComponentInParent<EnemyAI>() != null
            ))
            {
                point = ground.position;
            }
        }

        return point;
    }

    public Health AimedEnemy(float range)
    {
        Vector3 origin = transform.position + Vector3.up;
        RaycastHit hit;
        if (!query.TryGetHit(
            new Ray(origin, (combat.WeaponAimTarget - origin).normalized),
            range,
            Physics.DefaultRaycastLayers,
            transform,
            out hit
        ))
        {
            return null;
        }

        var enemy = hit.collider.GetComponentInParent<EnemyAI>();
        return enemy != null && enemy.State != EnemyAI.AIState.Dead ? enemy.GetComponent<Health>() : null;
    }

    public static Vector3 MarkPoint(Health target)
    {
        var body = target.GetComponent<Collider>();
        return body != null ? body.bounds.center : target.transform.position + Vector3.up;
    }

    public bool CanMarkTarget(Health target)
    {
        if (target == null || target.IsDead || !target.gameObject.activeInHierarchy || target.gameObject.scene != gameObject.scene)
        {
            return false;
        }

        var enemy = target.GetComponent<EnemyAI>();
        return enemy != null && enemy.State != EnemyAI.AIState.Dead && (MarkPoint(target) - (transform.position + Vector3.up)).sqrMagnitude <= MarkRange * MarkRange && Visible(transform.position + Vector3.up, enemy);
    }

    private bool Visible(Vector3 origin, EnemyAI enemy)
    {
        var collider = enemy.GetComponent<Collider>();
        Vector3 target = collider != null ? collider.bounds.center : enemy.transform.position + Vector3.up;
        Vector3 delta = target - origin;
        RaycastHit hit;
        return !query.TryGetHit(
            new Ray(origin, delta.normalized),
            delta.magnitude + 0.1f,
            Physics.DefaultRaycastLayers,
            transform,
            out hit
        ) || hit.collider.transform.IsChildOf(enemy.transform);
    }

    private void AreaDamage(Vector3 point, float radius, float amount, bool falloff, bool breakArmor)
    {
        for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
        {
            if (i >= EnemyAI.ActiveEnemies.Count) continue;
            var enemy = EnemyAI.ActiveEnemies[i];
            if (enemy == null || enemy.State == EnemyAI.AIState.Dead) continue;
            float distance = Vector3.Distance(enemy.transform.position, point);
            if (distance > radius || !Visible(point + Vector3.up * 0.5f, enemy)) continue;
            Damage(enemy, falloff ? amount * Mathf.Lerp(1f, 0.45f, distance / radius) : amount, breakArmor);
        }
    }

    private void Damage(EnemyAI enemy, float amount, bool breakArmor)
    {
        var boss = enemy.GetComponent<BeachBossController>();
        if (boss != null)
        {
            if (breakArmor)
            {
                boss.BreakArmor();
            }

            amount *= boss.DirectDamageFactor;
        }

        var archetype = enemy.GetComponent<BeachEnemyArchetype>();
        if (archetype != null)
        {
            if (breakArmor)
            {
                archetype.BreakShield(6f);
            }

            amount *= archetype.DirectDamageFactor(transform.position);
        }

        enemy.GetComponent<Health>().TakeDamage(amount);
    }

    private void OnDisable()
    {
        ClearWorld();
        if (combat != null)
        {
            combat.ClearCharacterSkills();
        }
    }
}
