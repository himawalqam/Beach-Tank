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
    private readonly System.Collections.Generic.List<BeachSkillVisual> effects = new System.Collections.Generic.List<BeachSkillVisual>();
    public void Configure(PlayerCombat weapon, Health hp) { combat = weapon; health = hp; }
    public bool TryActivate(BeachCharacterSkill skill)
    {
        if (combat == null || health == null || health.IsDead) return false;
        switch (skill)
        {
            case BeachCharacterSkill.Pulse:
                AreaDamage(transform.position, 6f, 45f, false, true); health.Protect(.4f);
                BeachAbilityRing.Create(transform.position, new Color(.1f,.8f,1f), 6f);
                var pulse = Effect("Skill_Pulse",null,transform.position,new Color(.1f,.8f,1f,.7f),.7f);
                pulse.Expanding = true;
                pulse.Ring("Wave front",6f,.12f,new Color(.1f,.8f,1f,.8f)); pulse.Ring("Inner wave",3.5f,.2f,new Color(.4f,.95f,1f,.6f)); pulse.Advance(Time.time); break;
            case BeachCharacterSkill.Decoy:
                ClearDecoy();
                var projection = BeachSkillVisual.Create("海市诱饵",null,GroundPlacement(3f),new Color(.1f,.85f,1f,.4f),4f);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(projection.gameObject,gameObject.scene);
                projection.Projection(transform); projection.Ring("Projection base",.8f,.08f,new Color(.1f,.9f,1f,.8f));
                decoy = projection.gameObject;
                var capsule = decoy.AddComponent<CapsuleCollider>(); capsule.height = 2f; capsule.radius = .4f; capsule.center = Vector3.up;
                var decoyHealth = decoy.AddComponent<Health>(); decoyHealth.SetEncounterMaxHealth(10000f); decoyHealth.Protect(5f);
                decoyUntil = Time.time + 4f;
                for (int i = EnemyAI.ActiveEnemies.Count - 1; i >= 0; i--)
                {
                    var enemy = EnemyAI.ActiveEnemies[i];
                    if (enemy != null && (enemy.transform.position - decoy.transform.position).sqrMagnitude <= 144f) enemy.TryDecoy(decoy.transform, decoyUntil);
                }
                break;
            case BeachCharacterSkill.Overclock: combat.Overclock(6f); EnsureBuffVisuals(); break;
            case BeachCharacterSkill.Grenade:
                ClearObject(ref grenade); grenadeOrigin = transform.position + Vector3.up; grenadePoint = GroundPoint(12f); grenadeStarted = Time.time;
                var shell = BeachSkillVisual.Create("爆破榴弹",null,grenadeOrigin,new Color(1f,.45f,.08f,.9f),1f);
                shell.Shape("Grenade core",PrimitiveType.Sphere,Vector3.zero,Vector3.one*.3f);
                var trail = shell.gameObject.AddComponent<TrailRenderer>(); trail.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
                trail.time = .3f; trail.startWidth = .18f; trail.endWidth = .02f; trail.startColor = new Color(1f,.6f,.1f); trail.endColor = new Color(1f,.15f,.05f,0);
                grenade = shell.gameObject; break;
            case BeachCharacterSkill.Medic:
                health.Heal(25f); health.ReduceDamage(.7f, 4f);
                BeachAbilityRing.Create(transform.position, new Color(.3f,1f,.5f), 2f); EnsureBuffVisuals(); break;
            case BeachCharacterSkill.Mark:
                Health target = AimedEnemy(40f); if (target == null) return false;
                combat.Mark(target, 8f); BeachAbilityRing.Create(target.transform.position, new Color(1f,.35f,.25f), 1.3f);
                var mark = Effect("Skill_Mark",target.transform,target.transform.position,new Color(1f,.22f,.08f,.8f),8f); mark.Follow(target);
                mark.Ring("Target bracket",.85f,1.2f,new Color(1f,.2f,.1f,.9f),true);
                mark.Ring("Target ground",1.1f,.1f,new Color(1f,.3f,.1f,.8f));
                var pointer = mark.Shape("Priority diamond",PrimitiveType.Cube,new Vector3(0,2.5f,0),Vector3.one*.3f); pointer.transform.localRotation = Quaternion.Euler(0,0,45);
                break;
            case BeachCharacterSkill.Frost:
                ClearObject(ref frost); frostPoint = GroundPlacement(10f);
                var field = BeachSkillVisual.Create("寒潮领域",null,frostPoint,new Color(.4f,.85f,1f,.6f),6f);
                field.Ring("Cold boundary",6f,.12f,new Color(.3f,.8f,1f,.85f)); field.Ring("Cold inner flow",3.8f,.15f,new Color(.6f,.95f,1f,.65f),false,true);
                for (int i = 0; i < 12; i++)
                {
                    float angle = i*Mathf.PI/6; var p = new Vector3(Mathf.Cos(angle)*5.7f,.45f,Mathf.Sin(angle)*5.7f);
                    var crystal = field.Shape("Ice crystal",PrimitiveType.Cube,p,new Vector3(.18f,.9f,.18f)); crystal.transform.localRotation = Quaternion.Euler(0,i*30,20);
                    field.Mote("Cold mist",PrimitiveType.Sphere,p*.6f,Vector3.one*.12f);
                }
                frost = field.gameObject;
                frostUntil = Time.time + 6f; nextFrost = Time.time; break;
            case BeachCharacterSkill.Turret:
                ClearObject(ref turret);
                var sentry = BeachSkillVisual.Create("哨戒炮",null,GroundPlacement(3f),new Color(.2f,.8f,1f,.8f),8f);
                sentry.Shape("Armored receiver",PrimitiveType.Cube,Vector3.up*.85f,new Vector3(.7f,.4f,.55f));
                sentry.Shape("Twin barrel left",PrimitiveType.Cylinder,new Vector3(-.2f,.9f,.55f),new Vector3(.12f,.45f,.12f)).transform.localRotation = Quaternion.Euler(90,0,0);
                sentry.Shape("Twin barrel right",PrimitiveType.Cylinder,new Vector3(.2f,.9f,.55f),new Vector3(.12f,.45f,.12f)).transform.localRotation = Quaternion.Euler(90,0,0);
                for (int i = 0; i < 3; i++)
                {
                    float angle = i*Mathf.PI*2/3;
                    var leg = sentry.Shape("Tripod leg",PrimitiveType.Cube,new Vector3(Mathf.Cos(angle)*.3f,.3f,Mathf.Sin(angle)*.3f),new Vector3(.12f,.7f,.12f));
                    leg.transform.localRotation = Quaternion.Euler(20,i*120,20);
                }
                sentry.Ring("Deployment perimeter",1.3f,.1f,new Color(.3f,.9f,1f,.7f)); turret = sentry.gameObject;
                turretUntil = Time.time + 8f; nextTurret = Time.time; break;
            case BeachCharacterSkill.Shield:
                health.GiveShield(60f, 6f); BeachAbilityRing.Create(transform.position, new Color(.6f,.8f,1f), 2f); EnsureBuffVisuals(); break;
        }
        return true;
    }
    public void Tick(float now)
    {
        if (health == null || health.IsDead) { ClearWorld(); return; }
        EnsureBuffVisuals();
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            if (effects[i] != null && effects[i].Advance(now)) continue;
            if (effects[i] != null) { var go = effects[i].gameObject; ClearObject(ref go); } effects.RemoveAt(i);
        }
        if (decoy != null) decoy.GetComponent<BeachSkillVisual>().Advance(now);
        if (frost != null) frost.GetComponent<BeachSkillVisual>().Advance(now);
        if (turret != null) turret.GetComponent<BeachSkillVisual>().Advance(now);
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
                nextFrost += 1f;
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
                    Vector3 bearing = nearest.transform.position - turret.transform.position; bearing.y = 0;
                    if (bearing.sqrMagnitude > .01f) turret.transform.rotation = Quaternion.LookRotation(bearing);
                    BeachCombatBeam.Pulse(origin, nearest.transform.position + Vector3.up, new Color(.3f,.9f,1f)); Damage(nearest, 6f, false);
                }
            }
        }
    }
    public void ClearWorld()
    {
        ClearDecoy(); ClearObject(ref turret); ClearObject(ref frost); ClearObject(ref grenade);
        foreach (var effect in effects) if (effect != null) { var go = effect.gameObject; ClearObject(ref go); } effects.Clear();
    }
    private BeachSkillVisual Effect(string title, Transform parent, Vector3 point, Color color, float seconds)
    {
        for (int i = effects.Count - 1; i >= 0; i--) if (effects[i] != null && effects[i].name == title)
        { var old = effects[i].gameObject; ClearObject(ref old); effects.RemoveAt(i); }
        var fx = BeachSkillVisual.Create(title,parent,point,color,seconds);
        if (parent == null) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(fx.gameObject,gameObject.scene);
        effects.Add(fx); return fx;
    }
    private bool HasEffect(string title) => effects.Exists(e => e != null && e.gameObject.activeSelf && e.name == title);
    public void EnsureBuffVisuals()
    {
        if (combat == null || health == null || health.IsDead) return;
        if (combat.OverclockRemaining > 0f && !HasEffect("Skill_Overclock"))
        {
            var fx = Effect("Skill_Overclock",transform,transform.position,new Color(1f,.55f,.1f,.6f),combat.OverclockRemaining);
            fx.Ring("Power coil low",.65f,.7f,new Color(1f,.55f,.1f,.8f),false,true);
            fx.Ring("Power coil high",.7f,1.4f,new Color(1f,.8f,.15f,.8f),false,true);
            for (int i = 0; i < 6; i++) fx.Mote("Charge spark",PrimitiveType.Cube,new Vector3(Mathf.Cos(i)*.55f,.3f,Mathf.Sin(i)*.55f),new Vector3(.07f,.3f,.07f));
        }
        if (health.ReductionRemaining > 0f && !HasEffect("Skill_Medic"))
        {
            var fx = Effect("Skill_Medic",transform,transform.position,new Color(.15f,1f,.4f,.65f),health.ReductionRemaining);
            fx.Ring("Recovery circle",1.2f,.1f,new Color(.2f,1f,.4f,.8f));
            for (int i = 0; i < 3; i++)
            {
                var p = new Vector3(Mathf.Cos(i*2.1f)*.8f,.2f,Mathf.Sin(i*2.1f)*.8f);
                fx.Mote("Recovery cross vertical",PrimitiveType.Cube,p,new Vector3(.1f,.4f,.1f));
                fx.Mote("Recovery cross horizontal",PrimitiveType.Cube,p,new Vector3(.35f,.1f,.1f));
            }
        }
        if (health.Shield > 0f && !HasEffect("Skill_Shield"))
        {
            var fx = Effect("Skill_Shield",transform,transform.position,new Color(.25f,.65f,1f,.2f),health.ShieldRemaining); fx.Follow(health,true);
            fx.Shape("Electromagnetic shell",PrimitiveType.Sphere,Vector3.up,new Vector3(2.2f,2.6f,2.2f));
            fx.Ring("Shield belt",1.1f,1f,new Color(.4f,.85f,1f,.85f)); fx.Ring("Shield arch",1.2f,1f,new Color(.4f,.85f,1f,.75f),true,true);
        }
    }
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
    private Vector3 GroundPlacement(float range)
    {
        Vector3 point = GroundPoint(range); RaycastHit floor;
        if (query.TryGetHit(new Ray(point + Vector3.up*3f,Vector3.down),6f,Physics.DefaultRaycastLayers,transform,out floor,
            c => c.GetComponentInParent<EnemyAI>() != null || c.GetComponentInParent<PlayerController>() != null)) point = floor.point;
        else
        {
            NavMeshHit ground;
            if (NavMesh.SamplePosition(point,out ground,2f,NavMesh.AllAreas)) point = ground.position;
            else point.y = transform.position.y;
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
    private void OnDisable() { ClearWorld(); if (combat != null) combat.ClearCharacterSkills(); }
}
