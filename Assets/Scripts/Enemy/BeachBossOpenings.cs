using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Committed attacks expose the rear while navigation and hit reactions cannot turn the boss.
/// </summary>
public sealed partial class BeachBossController
{
    public const float HornRushRecovery = 1.5f;

    public bool RearOpening => UsesHealthArmor && !ArmorStunned && DragonActionActive && dragonPhase >= 2 && (dragonSkill == BeachDragonSkill.HornRush || dragonSkill == BeachDragonSkill.Claw || dragonSkill == BeachDragonSkill.LeapSlam);

    private NavMeshAgent facingAgent;
    private Quaternion committedFacing;
    private bool facingLocked;
    private bool savedAgentRotation;
    private LineRenderer rearGlow;

    private void LockBossFacing(Vector3 forward)
    {
        if (!facingLocked)
        {
            facingAgent = GetComponent<NavMeshAgent>();
            if (facingAgent != null)
            {
                savedAgentRotation = facingAgent.updateRotation;
                facingAgent.updateRotation = false;
            }
        }

        forward.y = 0f;
        committedFacing = forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward) : transform.rotation;
        facingLocked = true;
        RefreshBossFacing();
    }

    private void RefreshBossFacing()
    {
        if (facingLocked)
        {
            transform.rotation = committedFacing;
        }
    }

    private void RestoreBossFacing()
    {
        if (facingLocked && facingAgent != null)
        {
            facingAgent.updateRotation = savedAgentRotation;
        }

        facingLocked = false;
        facingAgent = null;
    }

    public bool IsRearAttack(Vector3 attacker)
    {
        Vector3 offset = attacker - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude > 0.01f && Vector3.Dot(transform.forward, offset.normalized) <= -0.5f;
    }

    private void BeginDragonRecovery()
    {
        dragonPhase = 4;
        dragonClock = 0f;
        Telegraphing = false;
        dragonRushAgent = null;
        dragonRushStatus = null;
        if (combat != null)
        {
            combat.BossActionStop();
        }

        DragonPose("Get Hit");
    }

    private void LateUpdate()
    {
        RefreshBossFacing();
        DrawRearOpening();
    }

    private void DrawRearOpening()
    {
        bool visible = RearOpening && active && Health != null && !Health.IsDead;
        if (!visible)
        {
            if (rearGlow != null)
            {
                rearGlow.enabled = false;
            }

            return;
        }

        if (rearGlow == null)
        {
            var glow = new GameObject("Exposed dorsal scales");
            glow.transform.SetParent(transform, false);
            rearGlow = glow.AddComponent<LineRenderer>();
            rearGlow.useWorldSpace = false;
            rearGlow.positionCount = 9;
            rearGlow.sharedMaterial = Resources.Load<Material>("BeachAdventure/AbilityGlow");
            rearGlow.widthMultiplier = 0.1f;
            rearGlow.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rearGlow.receiveShadows = false;
            rearGlow.startColor = rearGlow.endColor = new Color(1f, 0.78f, 0.28f);
            for (int i = 0; i < 9; i++)
            {
                float angle = Mathf.Lerp(-75f, 75f, i / 8f) * Mathf.Deg2Rad;
                rearGlow.SetPosition(i, new Vector3(Mathf.Sin(angle) * 1.25f, 1.8f, -1.2f - Mathf.Cos(angle) * 0.7f));
            }
        }

        rearGlow.enabled = true;
    }
}
