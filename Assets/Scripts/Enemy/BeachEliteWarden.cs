using UnityEngine;

public sealed partial class BeachEliteController
{
    private const int MaximumLinks = 2;
    private readonly Health[] support = new Health[MaximumLinks];
    private readonly LineRenderer[] links = new LineRenderer[MaximumLinks];
    private int supportCount;
    private Health nodeHealth;
    private Collider nodeCollider;
    private Renderer nodeRenderer;

    private void BuildNode()
    {
        // This sphere has its own Health before it can ever receive a shot or death callback.
        var node = Part("Damageable external conduit", PrimitiveType.Sphere, new Vector3(0f, 1.75f, 0f), Vector3.one * 0.75f, true);
        nodeCollider = node.GetComponent<Collider>();
        nodeRenderer = node.GetComponent<Renderer>();
        var glow = conduitMaterial != null ? conduitMaterial : Resources.Load<Material>("BeachAdventure/AbilityGlow");
        if (glow != null) nodeRenderer.sharedMaterial = glow;
        nodeHealth = node.AddComponent<Health>();
        nodeHealth.SetEncounterMaxHealth(38f);
        nodeHealth.SetMissionDamageGate(() => configured && isActiveAndEnabled && ai.CombatActionsActive && Time.timeScale > 0f && IsLiving(health));
        nodeHealth.OnDeath += NodeBroken;
    }

    private void NodeBroken()
    {
        ClearSupport();
        SetNodeVisible(false);
        // The body remains damageable throughout the exposed recovery.
        ai.InterruptAttack(1.4f);
        cycle.Reset(5f);
        BeachVfx.Play(BeachVfx.Cue.Impact, nodeHealth.transform.position);
    }

    private void SetNodeVisible(bool value)
    {
        if (nodeCollider != null) nodeCollider.enabled = value;
        if (nodeRenderer != null) nodeRenderer.enabled = value;
    }

    private void TickWarden(float delta)
    {
        bool recovered = cycle.Advance(delta);
        if (cycle.Phase == BeachEliteCycle.Recovery)
        {
            ClearSupport();
            ai.ArchetypeRecover();
            return;
        }

        if (recovered && nodeHealth != null && nodeHealth.IsDead)
        {
            nodeHealth.ResetHealth();
            SetNodeVisible(true);
        }

        ClearSupport();
        if (IsLiving(nodeHealth))
        {
            foreach (var ally in EnemyAI.ActiveEnemies)
            {
                if (supportCount >= MaximumLinks) break;
                if (ally == null || ally == ai || !ally.isActiveAndEnabled || ally.gameObject.scene != gameObject.scene || ally.IsBossCombat || ally.OperationInterrupted || !ai.SharesSquad(ally)) continue;
                var hp = ally.GetComponent<Health>();
                if (!IsLiving(hp) || (ally.transform.position - transform.position).sqrMagnitude > 81f || !ClearLine(hp)) continue;
                support[supportCount] = hp;
                // Enemy-only, bounded, short lease. Interrupt/death clears it immediately.
                hp.ReduceDamage(0.65f, 0.3f);
                DrawLink(supportCount, hp);
                supportCount++;
            }
        }

        var target = TargetHealth;
        if (IsLiving(target) && ai.HasTargetMemory)
        {
            Vector3 deltaTarget = target.transform.position - transform.position;
            deltaTarget.y = 0f;
            if (deltaTarget.sqrMagnitude > 225f) ai.ArchetypeMove(ai.LastKnownTarget);
            else if (deltaTarget.sqrMagnitude < 64f) ai.ArchetypeMove(transform.position - deltaTarget.normalized * 4f);
            else ai.ArchetypeStop();
        }
        else ai.ArchetypeMove(ai.SearchDestination);
    }

    private void DrawLink(int index, Health target)
    {
        if (links[index] == null)
        {
            var root = new GameObject("Conduit ally link " + index);
            root.transform.SetParent(transform, false);
            var line = root.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthMultiplier = 0.12f;
            line.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
            line.startColor = line.endColor = new Color(0.35f, 0.9f, 1f);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            links[index] = line;
        }

        links[index].enabled = true;
        links[index].SetPosition(0, nodeHealth.transform.position);
        links[index].SetPosition(1, target.transform.position + Vector3.up);
    }

    private void ClearSupport()
    {
        for (int i = 0; i < MaximumLinks; i++)
        {
            if (support[i] != null) support[i].ReduceDamage(1f, 0f);
            support[i] = null;
            if (links[i] != null) links[i].enabled = false;
        }

        supportCount = 0;
    }
}
