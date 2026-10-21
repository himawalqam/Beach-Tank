using System;

/// <summary>
/// Local gun damage and chapter-wide preparation have separate consequences.
/// </summary>
public sealed class BeachOperationState
{
    public readonly BeachOperationKind Kind;

    public int CampaignMask { get; private set; }
    public int NodeMask { get; private set; }
    public int Interceptions { get; private set; }
    public float StationIntegrity { get; private set; } = 100f;
    public float WindowRemaining { get; private set; }
    public float BossFraction { get; private set; } = 1f;
    public bool Carrying { get; private set; }
    public bool MedicineDelivered { get; private set; }

    public bool TacticalCommandDisabled => Kind == BeachOperationKind.TacticalMedicine && ((NodeMask & 1) != 0 || (CampaignMask & 8) != 0);

    public bool TacticalCraneDeployed => Kind == BeachOperationKind.TacticalMedicine && ((NodeMask & 2) != 0 || (CampaignMask & 16) != 0);

    public bool Dodged { get; private set; }
    public bool CommanderDown { get; private set; }
    public bool BossDown { get; private set; }

    public bool SignalSent => false;

    private int lastBeamEvent;

    public bool IsDragon => Kind == BeachOperationKind.FinalChoice || Kind == BeachOperationKind.DragonAnchors || Kind == BeachOperationKind.DragonEscape;

    public bool ArtilleryStopped => (CampaignMask & 1) != 0;

    public bool ReinforcementsStopped => (CampaignMask & 2) != 0;

    public bool ShieldSupplyStopped => (CampaignMask & 4) != 0;

    public bool IsMainGridOperation => Kind == BeachOperationKind.TowerChoice || Kind == BeachOperationKind.RemainingTower || Kind == BeachOperationKind.InstallationCore;

    public bool MainGridChoiceMade => (CampaignMask & 3) != 0;

    public bool LocalArtilleryStopped => IsMainGridOperation && (NodeMask & (Kind == BeachOperationKind.InstallationCore ? 2 : 1)) != 0;

    public bool LocalGridReinforcementsStopped => (Kind == BeachOperationKind.TowerChoice || Kind == BeachOperationKind.RemainingTower) && (NodeMask & 2) != 0;

    public bool AnchorsOpen => ShieldSupplyStopped && ReinforcementsStopped;

    public bool Failed => StationIntegrity <= 0f;

    public int RequiredInterceptions => Kind == BeachOperationKind.Intercept ? 2 : 1;

    public bool Complete
    {
        get
        {
            switch (Kind)
            {
                case BeachOperationKind.BeamLesson:
                case BeachOperationKind.Capacitor:
                case BeachOperationKind.Medicine:
                    return NodeMask != 0;
                case BeachOperationKind.InstallationCore:
                    return (NodeMask & 1) != 0;
                case BeachOperationKind.TacticalMedicine:
                    return MedicineDelivered;
                case BeachOperationKind.Courier:
                    return CommanderDown && MedicineDelivered;
                case BeachOperationKind.Commander:
                case BeachOperationKind.RemainingTower:
                    return CommanderDown;
                case BeachOperationKind.Intercept:
                case BeachOperationKind.RescueSignal:
                    return Interceptions >= RequiredInterceptions;
                case BeachOperationKind.TowerChoice:
                    return MainGridChoiceMade;
                case BeachOperationKind.FinalChoice:
                    return BossDown || BossFraction <= 0.7f;
                case BeachOperationKind.DragonAnchors:
                    return BossDown || BossFraction <= 0.35f;
                case BeachOperationKind.DragonEscape:
                    return BossDown;
                default:
                    return false;
            }
        }
    }

    public BeachOperationState(BeachOperationKind kind, int campaign = 0)
    {
        Kind = kind;
        CampaignMask = campaign & 31;
        if (IsDragon)
        {
            NodeMask = (ShieldSupplyStopped ? 1 : 0) | (ReinforcementsStopped ? 2 : 0);
        }

        if (Kind == BeachOperationKind.TacticalMedicine)
        {
            NodeMask = ((CampaignMask & 8) != 0 ? 1 : 0) | ((CampaignMask & 16) != 0 ? 2 : 0);
        }
    }

    public void Tick(float delta)
    {
        if (delta > 0f && !float.IsNaN(delta) && !float.IsInfinity(delta))
        {
            WindowRemaining = Math.Max(0f, WindowRemaining - delta);
        }
    }

    public void RecordDodge() => Dodged = true;

    public bool AcceptBeam(int node, int attack)
    {
        if (attack <= lastBeamEvent || attack <= 0 || node < 0 || node > 1 || (NodeMask & 1 << node) != 0 || Complete && !IsDragon)
        {
            return false;
        }

        if (!BeachOperationPlan.HasBeam(Kind)) return false;
        lastBeamEvent = attack;
        WindowRemaining = 2f;
        return true;
    }

    public bool DestroyFacility(int node)
    {
        if (node < 0 || node > 1 || Complete && !IsDragon || (NodeMask & 1 << node) != 0) return false;
        if (Kind == BeachOperationKind.TacticalMedicine && node != 0) return false;
        NodeMask |= 1 << node;
        if (Kind == BeachOperationKind.TacticalMedicine)
        {
            CampaignMask |= 8;
        }
        else if (IsDragon)
        {
            CampaignMask |= node == 0 ? 4 : 2;
        }

        return true;
    }

    public bool DisableMainGrid(int node)
    {
        if (Kind != BeachOperationKind.TowerChoice || node < 0 || node > 1 || MainGridChoiceMade) return false;
        CampaignMask |= 1 << node;
        return true;
    }

    public void RestoreStationIntegrity(float integrity)
    {
        if (Kind != BeachOperationKind.Intercept && Kind != BeachOperationKind.RescueSignal) return;
        if (!float.IsNaN(integrity) && !float.IsInfinity(integrity))
        {
            StationIntegrity = Math.Max(0f, Math.Min(100f, integrity));
        }
    }

    public void ResolveSaboteur(bool intercepted)
    {
        if (Complete || Failed) return;
        if (intercepted)
        {
            Interceptions = Math.Min(RequiredInterceptions, Interceptions + 1);
        }
        else
        {
            StationIntegrity = Math.Max(0f, StationIntegrity - 34f);
        }
    }

    public bool RepairStation()
    {
        if (Failed || StationIntegrity >= 100f || Complete) return false;
        StationIntegrity = Math.Min(100f, StationIntegrity + 34f);
        return true;
    }

    public bool ToggleCargo()
    {
        if (Kind != BeachOperationKind.Medicine && Kind != BeachOperationKind.TacticalMedicine || Complete) return false;
        Carrying = !Carrying;
        return true;
    }

    public bool DeliverMedicine()
    {
        if (!Carrying || Complete || Kind != BeachOperationKind.Medicine && Kind != BeachOperationKind.TacticalMedicine) return false;
        Carrying = false;
        if (Kind == BeachOperationKind.TacticalMedicine)
        {
            MedicineDelivered = true;
        }
        else
        {
            NodeMask = 1;
        }

        return true;
    }

    public bool DeployTacticalCrane()
    {
        if (Kind != BeachOperationKind.TacticalMedicine || Complete || TacticalCraneDeployed) return false;
        NodeMask |= 2;
        CampaignMask |= 16;
        return true;
    }

    public void RecordCommanderDeath() => CommanderDown = true;

    public bool CollectCourierIntel()
    {
        if (Kind != BeachOperationKind.Courier || !CommanderDown || MedicineDelivered) return false;
        MedicineDelivered = true;
        return true;
    }

    public void RecordBossHealth(float fraction)
    {
        if (!float.IsNaN(fraction) && !float.IsInfinity(fraction))
        {
            BossFraction = Math.Max(0f, Math.Min(1f, fraction));
        }
    }

    public void RecordBossDeath()
    {
        BossDown = true;
        BossFraction = 0f;
    }

    public bool SendSignal() => false;

    public void Capture(BeachChapterCheckpoint checkpoint, int stageId)
    {
        checkpoint.operationVersion = 2;
        checkpoint.operationStageId = stageId;
        checkpoint.operationCampaign = CampaignMask;
        checkpoint.operationNodes = NodeMask;
        checkpoint.operationInterceptions = Interceptions;
        checkpoint.operationIntegrity = StationIntegrity;
        checkpoint.operationFlags = (Carrying ? 1 : 0) | (CommanderDown ? 4 : 0) | (BossDown ? 8 : 0) | (MedicineDelivered ? 16 : 0);
    }

    public bool Restore(BeachChapterCheckpoint checkpoint, int stageId)
    {
        if (checkpoint == null || checkpoint.operationVersion != 2 || checkpoint.operationStageId != stageId) return false;
        CampaignMask = checkpoint.operationCampaign & 31;
        NodeMask = checkpoint.operationNodes & 3;
        Interceptions = Math.Max(0, Math.Min(RequiredInterceptions, checkpoint.operationInterceptions));
        StationIntegrity = checkpoint.operationIntegrity > 0 ? Math.Min(100f, checkpoint.operationIntegrity) : 100f;
        Carrying = (checkpoint.operationFlags & 1) != 0;
        CommanderDown = (checkpoint.operationFlags & 4) != 0;
        BossDown = (checkpoint.operationFlags & 8) != 0;
        MedicineDelivered = (Kind == BeachOperationKind.TacticalMedicine || Kind == BeachOperationKind.Courier) && (checkpoint.operationFlags & 16) != 0;
        WindowRemaining = 0f;
        lastBeamEvent = 0;
        return true;
    }
}
