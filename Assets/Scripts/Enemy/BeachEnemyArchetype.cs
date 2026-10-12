using UnityEngine;
using UnityEngine.AI;

/// <summary>Readable attack rules composed on the existing habitat-aware navigation and death lifecycle.</summary>
[DisallowMultipleComponent]
public sealed class BeachEnemyArchetype : MonoBehaviour
{
    [SerializeField] private BeachEnemyKind kind;
    public BeachEnemyKind Kind => kind;
    public int ThreatCost => BeachThreatPlan.Cost(kind);
    public string Title => kind==BeachEnemyKind.Scout ? "侦察信号鱼" : kind==BeachEnemyKind.Leaper ? "跃袭突击兵" : kind==BeachEnemyKind.Charge ? "冲锋蟹" : kind==BeachEnemyKind.Healer ? "治疗幽灵" : kind==BeachEnemyKind.Shield ? "装甲守卫" : kind==BeachEnemyKind.Artillery ? "炮兵蜂" : kind==BeachEnemyKind.Explosive ? "火药蝠" : "鱼人射手";
    private EnemyAI ai;
    private Health health;
    private NavMeshAgent agent;
    private LineRenderer warning, shield;
    private BeachAttackWarning skyWarning;
    private Vector3 locked, chargeDirection;
    private float releaseAt, readyAt, chargingUntil, nextHeal;
    private bool winding, chargeHit, detonated;
    private Health healTarget;
    private Vector3 chargePrevious;
    private float chargeBaseSpeed;
    private float shieldBrokenUntil;
    public bool OwnsMovement => winding || Time.time < chargingUntil;
    public void BreakShield(float seconds) { if (kind == BeachEnemyKind.Shield) shieldBrokenUntil = Time.time+Mathf.Max(0f,seconds); }
    private readonly Vector3[] points=new Vector3[33];
    private readonly HitscanWeapon sight=new HitscanWeapon();
    private void Awake() { ai=GetComponent<EnemyAI>();health=GetComponent<Health>();agent=GetComponent<NavMeshAgent>(); }
    private void OnEnable() { winding=chargeHit=detonated=false; readyAt=Time.time+1.6f; nextHeal=0f;chargingUntil=shieldBrokenUntil=0f; if(health!=null)health.OnDeath+=Died; }
    private void OnDisable() { if(health!=null)health.OnDeath-=Died; Cancel(); }
    public void Cancel() { winding=false;chargingUntil=0f;RestoreChargeSpeed();if(warning!=null)warning.enabled=false;if(skyWarning!=null)skyWarning.Hide(); }
    private void RestoreChargeSpeed()
    {
        if (agent == null || chargeBaseSpeed <= 0f) return;
        var status = GetComponent<BeachEnemyStatus>(); if (status != null) status.SetBaseMovementSpeed(chargeBaseSpeed); else agent.speed = chargeBaseSpeed; chargeBaseSpeed = 0f;
    }
    public static float ShieldFactor(Vector3 forward, Vector3 toAttacker) { forward.y=toAttacker.y=0; return toAttacker.sqrMagnitude>.01f && Vector3.Dot(forward.normalized,toAttacker.normalized)>.5f ? .2f : 1f; }
    public float DirectDamageFactor(Vector3 attacker) => kind==BeachEnemyKind.Shield && Time.time>=shieldBrokenUntil ? ShieldFactor(transform.forward,attacker-transform.position) : 1f;
    private LineRenderer MakeLine(string name, Color color)
    {
        var go=new GameObject(name); go.transform.SetParent(transform,false);var line=go.AddComponent<LineRenderer>();line.useWorldSpace=true;
        line.sharedMaterial=Resources.Load<Material>("BeachAdventure/AbilityGlow");line.widthMultiplier=.15f;line.startColor=line.endColor=color;
        line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;line.receiveShadows=false;return line;
    }
    private void Circle(Vector3 center,float radius,Color color)
    {
        if(warning==null)warning=MakeLine("Locked attack warning",color);warning.enabled=true;warning.startColor=warning.endColor=color;warning.positionCount=points.Length;
        for(int i=0;i<points.Length;i++){float angle=i*Mathf.PI*2/(points.Length-1);points[i]=center+new Vector3(Mathf.Sin(angle)*radius,.12f,Mathf.Cos(angle)*radius);}warning.SetPositions(points);
    }
    public bool Tick(float now,float delta, bool targetConcealed)
    {
        if (kind==BeachEnemyKind.Shooter || kind==BeachEnemyKind.Shield || kind==BeachEnemyKind.Scout)
        {
            if(kind==BeachEnemyKind.Shield) DrawShield(); return false;
        }
        var target=ai.CombatTarget;var targetHP=target!=null?target.GetComponent<Health>():null;
        if(target==null || targetHP==null || targetHP.IsDead || health.IsDead || targetConcealed || delta<=0f) { Cancel();ai.ArchetypeStop();return true; }
        if (!winding && now >= chargingUntil && !ai.TargetVisible && kind != BeachEnemyKind.Healer)
        { ai.ArchetypeMove(ai.SearchDestination); return true; }
        Vector3 offset=target.position-transform.position;offset.y=0;float distance=offset.magnitude;
        if(kind==BeachEnemyKind.Healer) { Heal(now); if(!ai.TargetVisible)ai.ArchetypeMove(ai.SearchDestination);else if(distance<9f)ai.ArchetypeMove(transform.position-offset.normalized*6f);else if(distance>16f)ai.ArchetypeMove(ai.LastKnownTarget);else ai.ArchetypeStop(); return true; }
        if(kind==BeachEnemyKind.Charge || kind==BeachEnemyKind.Leaper)
        {
            if(now<chargingUntil)
            {
                ai.ArchetypeFace(chargeDirection);
                if(!chargeHit && SegmentDistance(target.position,chargePrevious,transform.position)<1.5f && Mathf.Abs(target.position.y-transform.position.y)<2f) { targetHP.TakeDamage(16f);chargeHit=true; }
                chargePrevious=transform.position;
                return true;
            }
            if(chargeBaseSpeed>0f) { RestoreChargeSpeed();ai.ArchetypeStop(); }
            if(winding)
            {
                ai.ArchetypeFace(chargeDirection);ai.ArchetypeStop();if(now<releaseAt)return true;
                winding=false;if(warning!=null)warning.enabled=false;chargingUntil=now+.6f;readyAt=chargingUntil+2f;chargeHit=false;chargePrevious=transform.position;
                Vector3 end=transform.position+chargeDirection*8.4f;NavMeshHit edge;
                if(agent!=null && agent.isOnNavMesh && !NavMesh.Raycast(agent.nextPosition,end,out edge,agent.areaMask))
                {
                    var status = GetComponent<BeachEnemyStatus>(); chargeBaseSpeed=status!=null?status.BaseMovementSpeed:agent.speed;
                    if(status!=null)status.SetBaseMovementSpeed(14f);else agent.speed=14f;ai.ArchetypeMove(end);
                }
                else { chargingUntil=0f;ai.ArchetypeStop(); }
                return true;
            }
            if(now>=readyAt && distance<=12f && distance>1f && ai.TrySpecialAttack(now,1.8f))
            {
                chargeDirection=offset.normalized;ai.ArchetypeFace(chargeDirection);winding=true;releaseAt=now+(kind == BeachEnemyKind.Leaper ? 1f : .85f);
                if(warning==null)warning=MakeLine("Charge locked direction",new Color(1f,.45f,.08f));warning.enabled=true;warning.positionCount=2;
                warning.SetPosition(0,transform.position+Vector3.up*.15f);warning.SetPosition(1,transform.position+chargeDirection*8.4f+Vector3.up*.15f);ai.ArchetypeStop();
            }
            else if(now>=readyAt)ai.ArchetypeMove(kind == BeachEnemyKind.Leaper && distance > 12f ? target.position+Vector3.Cross(Vector3.up,offset.normalized)*7f : target.position); else ai.ArchetypeStop();
            return true;
        }
        if(kind==BeachEnemyKind.Artillery)
        {
            if(winding)
            {
                ai.ArchetypeStop();if(now<releaseAt)return true;
                winding=false;if(warning!=null)warning.enabled=false;
                if(skyWarning!=null)skyWarning.Hide();
                BeachVfx.Play(BeachVfx.Cue.ArtilleryBurst,locked);if(BeachBossController.PulseHits(target.position,locked,2.5f))targetHP.TakeDamage(18f);readyAt=now+4.5f;return true;
            }
            if(now>=readyAt && distance<35f && ai.TrySpecialAttack(now,1.5f))
            {
                locked=target.position;NavMeshHit ground;if(NavMesh.SamplePosition(locked,out ground,3f,NavMesh.AllAreas))locked=ground.position;
                winding=true;releaseAt=now+1.25f;BeachAttackWarning.Show(ref skyWarning,transform,locked,2.5f);ai.ArchetypeStop();
            }
            else if(distance<14f)ai.ArchetypeMove(transform.position-offset.normalized*6f);else if(distance>26f)ai.ArchetypeMove(target.position);else ai.ArchetypeStop();
            return true;
        }
        if(kind==BeachEnemyKind.Explosive)
        {
            if(winding) { ai.ArchetypeStop();if(now>=releaseAt)health.TakeDamage(health.MaxHealth+1f);return true; }
            if(distance<2.8f && ai.TrySpecialAttack(now,1f)) { winding=true;releaseAt=now+.9f;Circle(transform.position,4f,new Color(1,.6f,.1f));ai.ArchetypeStop(); }
            else ai.ArchetypeMove(target.position);
            return true;
        }
        return false;
    }
    private void Heal(float now)
    {
        if(now<nextHeal)return;nextHeal=now+.12f;float score=0;healTarget=null;
        foreach(var enemy in EnemyAI.ActiveEnemies)
        {
            if(enemy==null || enemy==ai || enemy.State==EnemyAI.AIState.Dead || (enemy.transform.position-transform.position).sqrMagnitude>144f)continue;
            var hp=enemy.GetComponent<Health>();float missing=hp.MaxHealth-hp.CurrentHealth;if(missing<=score)continue;
            RaycastHit obstruction;Vector3 from=transform.position+Vector3.up, aim=enemy.transform.position+Vector3.up;
            if(sight.TryGetHit(new Ray(from,aim-from),Vector3.Distance(from,aim),Physics.DefaultRaycastLayers,transform,out obstruction) && !obstruction.collider.transform.IsChildOf(enemy.transform))continue;
            score=missing;healTarget=hp;
        }
        if(healTarget!=null){healTarget.Heal(.6f);BeachCombatBeam.Pulse(transform.position+Vector3.up,healTarget.transform.position+Vector3.up,new Color(.25f,1f,.4f));}
    }
    private void DrawShield()
    {
        if(shield==null)shield=MakeLine("Front shield arc",new Color(.3f,.85f,1f));shield.positionCount=17;
        shield.enabled=Time.time>=shieldBrokenUntil;
        for(int i=0;i<17;i++){float a=Mathf.Lerp(-60,60,i/16f)*Mathf.Deg2Rad;shield.SetPosition(i,transform.position+Vector3.up*.8f+(transform.forward*Mathf.Cos(a)+transform.right*Mathf.Sin(a))*1.1f);}
    }
    private void Died()
    {
        Cancel();if(shield!=null)shield.enabled=false;
        if(kind!=BeachEnemyKind.Explosive || detonated)return;detonated=true;
        var target=ai.CombatTarget;var hp=target!=null?target.GetComponent<Health>():null;
        if(hp!=null && (target.position-transform.position).sqrMagnitude<16f)hp.TakeDamage(20f);
        BeachBuildCombat.Explode(transform.position,4f,35f,true,BeachVfx.Cue.FishBlast);
    }
    public static float SegmentDistance(Vector3 point,Vector3 from,Vector3 to)
    { point.y=from.y=to.y=0f;Vector3 step=to-from;float t=step.sqrMagnitude<.001f?0f:Mathf.Clamp01(Vector3.Dot(point-from,step)/step.sqrMagnitude);return Vector3.Distance(point,from+step*t); }
}
