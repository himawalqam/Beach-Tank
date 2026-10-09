using UnityEngine;
using UnityEngine.AI;

/// <summary>Character-specific effects owned by the player. Temporary world effects never enter saves.</summary>
public sealed class BeachCharacterSkillRuntime : MonoBehaviour
{
    private PlayerCombat combat;
    private Health health;
    private readonly HitscanWeapon query = new HitscanWeapon();
    private GameObject decoy, turret, frost, grenade;
    private float decoyUntil, turretUntil, frostUntil, nextTurret, nextFrost;
    private Vector3 frostPoint;
    private Vector3 grenadeOrigin, grenadePoint;
    private float grenadeStarted;
    public void Configure(PlayerCombat weapon, Health hp) { combat = weapon; health = hp; }
    public bool TryActivate(BeachCharacterSkill skill)
    {
        if (combat == null || health == null || health.IsDead) return false;
        switch (skill)
        {
            case BeachCharacterSkill.Pulse:
                AreaDamage(transform.position, 6f, 45f, false, true); health.Protect(.4f);
                BeachAbilityRing.Create(transform.position, new Color(.1f,.8f,1f), 6f); break;
            case BeachCharacterSkill.Decoy:
                ClearDecoy();
                decoy = Visual("海市诱饵", PrimitiveType.Capsule, GroundPoint(3f), new Vector3(.6f,1f,.6f));
                var capsule = decoy.GetComponent<CapsuleCollider>(); capsule.enabled = true; capsule.height = 2f; capsule.radius = .4f;
                var decoyHealth = decoy.AddComponent<Health>(); decoyHealth.SetEncounterMaxHealth(10000f); decoyHealth.Protect(5f);
                decoyUntil = Time.time + 4f;
                for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
                {
                    var enemy = EnemyAI.ActiveEnemies[i];
                    if (enemy != null && (enemy.transform.position - decoy.transform.position).sqrMagnitude <= 144f) enemy.TryDecoy(decoy.transform, decoyUntil);
                }
                break;
            case BeachCharacterSkill.Overclock: combat.Overclock(6f); break;
            case BeachCharacterSkill.Grenade:
                ClearObject(ref grenade); grenadeOrigin = transform.position + Vector3.up; grenadePoint = GroundPoint(12f); grenadeStarted = Time.time;
                grenade = Visual("爆破榴弹", PrimitiveType.Sphere, grenadeOrigin, Vector3.one * .2f); break;
            case BeachCharacterSkill.Medic:
                health.Heal(25f); health.ReduceDamage(.7f, 4f);
                BeachAbilityRing.Create(transform.position, new Color(.3f,1f,.5f), 2f); break;
            case BeachCharacterSkill.Mark:
                Health target = AimedEnemy(40f); if (target == null) return false;
                combat.Mark(target, 8f); BeachAbilityRing.Create(target.transform.position, new Color(1f,.35f,.25f), 1.3f); break;
            case BeachCharacterSkill.Frost:
                ClearObject(ref frost); frostPoint = GroundPoint(10f);
                frost = Visual("寒潮领域", PrimitiveType.Cylinder, frostPoint, new Vector3(12f,.05f,12f));
                frostUntil = Time.time + 6f; nextFrost = Time.time; break;
            case BeachCharacterSkill.Turret:
                ClearObject(ref turret); turret = Visual("哨戒炮", PrimitiveType.Cube, GroundPoint(3f), new Vector3(.7f,.8f,.7f));
                var barrel = Visual("炮管", PrimitiveType.Cube, turret.transform.position + Vector3.up * .6f, new Vector3(.2f,.2f,1f));
                barrel.transform.SetParent(turret.transform, true); turretUntil = Time.time + 8f; nextTurret = Time.time; break;
            case BeachCharacterSkill.Shield:
                health.GiveShield(60f, 6f); BeachAbilityRing.Create(transform.position, new Color(.6f,.8f,1f), 2f); break;
        }
        return true;
    }
    public void Tick(float now)
    {
        if (health == null || health.IsDead) { ClearWorld(); return; }
        if (grenade != null)
        {
            float flight = Mathf.Clamp01((now - grenadeStarted) / .45f);
            Vector3 next = Vector3.Lerp(grenadeOrigin, grenadePoint, flight) + Vector3.up * Mathf.Sin(flight * Mathf.PI) * 2f;
            Vector3 step = next - grenade.transform.position; RaycastHit hit = default(RaycastHit);
            bool impact = step.sqrMagnitude > .0001f && query.TryGetHit(new Ray(grenade.transform.position, step.normalized), step.magnitude, Physics.DefaultRaycastLayers, transform, out hit);
            if (impact) next = hit.point;
            grenade.transform.position = next;
            if (impact || flight >= 1f)
            {
                ClearObject(ref grenade); AreaDamage(next, 4f, 90f, true, true); BeachChapterMission.BlastObjectives(next, 4f, 90f);
                BeachInteractiveProp.DetonateNear(next, 4f); BeachVfx.Play(BeachVfx.Cue.PowderBlast, next + Vector3.up * .5f);
                BeachAbilityRing.Create(next, new Color(1f,.6f,.15f), 4f);
            }
        }
        if (decoy != null && now >= decoyUntil)
        { Vector3 point = decoy.transform.position; ClearDecoy(); AreaDamage(point, 4f, 40f, false, false); BeachVfx.Play(BeachVfx.Cue.PowderBlast, point); }
        if (frost != null)
        {
            if (now >= frostUntil) ClearObject(ref frost);
            else if (now >= nextFrost)
            {
                nextFrost = now + 1f;
                for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
                {
                    if (i >= EnemyAI.ActiveEnemies.Count) continue;
                    var enemy = EnemyAI.ActiveEnemies[i];
                    if (enemy == null || enemy.State == EnemyAI.AIState.Dead || (enemy.transform.position - frostPoint).sqrMagnitude > 36f || !Visible(frostPoint + Vector3.up, enemy)) continue;
                    var status = enemy.GetComponent<BeachEnemyStatus>(); if (status == null) status = enemy.gameObject.AddComponent<BeachEnemyStatus>();
                    status.Freeze(1.1f, enemy.GetComponent<BeachBossController>() != null); Damage(enemy, 10f, false);
                }
            }
        }
        if (turret != null)
        {
            if (now >= turretUntil) ClearObject(ref turret);
            else if (now >= nextTurret)
            {
                nextTurret = now + .25f; EnemyAI nearest = null; float distance = 144f;
                Vector3 origin = turret.transform.position + Vector3.up;
                for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
                {
                    var enemy = EnemyAI.ActiveEnemies[i]; if (enemy == null || enemy.State == EnemyAI.AIState.Dead) continue;
                    float square = (enemy.transform.position - origin).sqrMagnitude;
                    if (square >= distance || !Visible(origin, enemy)) continue;
                    nearest = enemy; distance = square;
                }
                if (nearest != null)
                {
                    turret.transform.rotation = Quaternion.LookRotation((nearest.transform.position - turret.transform.position).normalized);
                    BeachCombatBeam.Pulse(origin, nearest.transform.position + Vector3.up, new Color(.3f,.9f,1f)); Damage(nearest, 6f, false);
                }
            }
        }
    }
    public void ClearWorld() { ClearDecoy(); ClearObject(ref turret); ClearObject(ref frost); ClearObject(ref grenade); }
    private void ClearDecoy()
    {
        if (decoy == null) return;
        for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--) if (EnemyAI.ActiveEnemies[i] != null) EnemyAI.ActiveEnemies[i].ClearDecoy(decoy.transform);
        ClearObject(ref decoy);
    }
    private static void ClearObject(ref GameObject value)
    {
        if (value == null) return;
        value.SetActive(false); if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); value = null;
    }
    private Vector3 GroundPoint(float range)
    {
        Vector3 origin = transform.position + Vector3.up;
        Vector3 direction = (combat.WeaponAimTarget - origin).normalized;
        if (direction.sqrMagnitude < .01f) direction = transform.forward;
        RaycastHit hit; Vector3 point = query.TryGetHit(new Ray(origin, direction), range, Physics.DefaultRaycastLayers, transform, out hit) ? hit.point : origin + direction * range;
        // Do not snap a projectile through a wall onto a surface behind it.
        NavMeshHit ground;
        if (NavMesh.SamplePosition(point, out ground, 2f, NavMesh.AllAreas) && (ground.position - transform.position).sqrMagnitude <= (range + 1f) * (range + 1f))
        {
            Vector3 delta = ground.position + Vector3.up * .2f - origin; RaycastHit blocker;
            if (!query.TryGetHit(new Ray(origin, delta.normalized), Mathf.Max(0f,delta.magnitude - .3f), Physics.DefaultRaycastLayers, transform, out blocker,
                c => c.GetComponentInParent<EnemyAI>() != null)) point = ground.position;
        }
        return point;
    }
    public Health AimedEnemy(float range)
    {
        Vector3 origin = transform.position + Vector3.up; RaycastHit hit;
        if (!query.TryGetHit(new Ray(origin, (combat.WeaponAimTarget - origin).normalized), range, Physics.DefaultRaycastLayers, transform, out hit)) return null;
        var enemy = hit.collider.GetComponentInParent<EnemyAI>(); return enemy != null && enemy.State != EnemyAI.AIState.Dead ? enemy.GetComponent<Health>() : null;
    }
    private bool Visible(Vector3 origin, EnemyAI enemy)
    {
        var collider = enemy.GetComponent<Collider>(); Vector3 target = collider != null ? collider.bounds.center : enemy.transform.position + Vector3.up;
        Vector3 delta = target - origin; RaycastHit hit;
        return !query.TryGetHit(new Ray(origin, delta.normalized), delta.magnitude + .1f, Physics.DefaultRaycastLayers, transform, out hit)
            || hit.collider.transform.IsChildOf(enemy.transform);
    }
    private void AreaDamage(Vector3 point, float radius, float amount, bool falloff, bool breakArmor)
    {
        for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
        {
            if (i >= EnemyAI.ActiveEnemies.Count) continue;
            var enemy = EnemyAI.ActiveEnemies[i]; if (enemy == null || enemy.State == EnemyAI.AIState.Dead) continue;
            float distance = Vector3.Distance(enemy.transform.position, point);
            if (distance > radius || !Visible(point + Vector3.up * .5f, enemy)) continue;
            Damage(enemy, falloff ? amount * Mathf.Lerp(1f,.45f,distance / radius) : amount, breakArmor);
        }
    }
    private void Damage(EnemyAI enemy, float amount, bool breakArmor)
    {
        var boss = enemy.GetComponent<BeachBossController>();
        if (boss != null) { if (breakArmor) boss.BreakArmor(); amount *= boss.DirectDamageFactor; }
        var archetype = enemy.GetComponent<BeachEnemyArchetype>(); if (archetype != null) amount *= archetype.DirectDamageFactor(transform.position);
        enemy.GetComponent<Health>().TakeDamage(amount);
    }
    private GameObject Visual(string title, PrimitiveType shape, Vector3 point, Vector3 scale)
    {
        var go = GameObject.CreatePrimitive(shape); go.name = title; go.transform.position = point + Vector3.up * Mathf.Max(.05f, scale.y * .5f); go.transform.localScale = scale;
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, gameObject.scene);
        go.GetComponent<Collider>().enabled = false;
        var material = Resources.Load<Material>("BeachAdventure/AbilityGlow"); if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }
    private void OnDisable() { ClearWorld(); if (combat != null) combat.ClearCharacterSkills(); }
}
