using System;

/// <summary>Chapter-local mechanism truth. No currency, input or animation ownership.</summary>
public sealed class BeachOperationState
{
    public readonly BeachOperationKind Kind;
    public int CampaignMask { get; private set; }
    public int NodeMask { get; private set; }
    public int Interceptions { get; private set; }
    public float StationIntegrity { get; private set; } = 100f;
    public float WindowRemaining { get; private set; }
    public bool Carrying { get; private set; }
    public bool Dodged { get; private set; }
    public bool CommanderDown { get; private set; }
    public bool BossDown { get; private set; }
    public bool SignalSent { get; private set; }
    private int lastBeamEvent;
    public bool ArtilleryStopped => (CampaignMask & 1) != 0;
    public bool ReinforcementsStopped => (CampaignMask & 2) != 0;
    public bool ShieldSupplyStopped => (CampaignMask & 4) != 0;
    public bool AnchorsOpen => (CampaignMask & 24) == 24;
    public bool Failed => StationIntegrity <= 0f;
    public int RequiredInterceptions => Kind == BeachOperationKind.Intercept ? 2 : 1;
    public bool Complete
    {
        get
        {
            switch (Kind)
            {
                case BeachOperationKind.BeamLesson: return Dodged && SignalSent;
                case BeachOperationKind.Capacitor: return NodeMask != 0;
                case BeachOperationKind.Commander: return CommanderDown;
                case BeachOperationKind.Medicine: return NodeMask != 0;
                case BeachOperationKind.Intercept: return Interceptions >= 2;
                case BeachOperationKind.RescueSignal: return Interceptions >= 1 && SignalSent;
                case BeachOperationKind.TowerChoice:
                case BeachOperationKind.FinalChoice: return NodeMask != 0;
                case BeachOperationKind.RemainingTower: return (CampaignMask & 3) == 3;
                case BeachOperationKind.InstallationCore: return NodeMask != 0;
                case BeachOperationKind.DragonAnchors: return AnchorsOpen;
                case BeachOperationKind.DragonEscape: return AnchorsOpen && BossDown && SignalSent;
                default: return false;
            }
        }
    }
    public BeachOperationState(BeachOperationKind kind, int campaign = 0) { Kind = kind; CampaignMask = campaign & 31; }
    public void Tick(float delta) { if (delta > 0f && !float.IsNaN(delta) && !float.IsInfinity(delta)) WindowRemaining = Math.Max(0f, WindowRemaining - delta); }
    public void RecordDodge() { if (Kind == BeachOperationKind.BeamLesson) Dodged = true; }
    public bool AcceptBeam(int node, int attack)
    {
        if (attack <= lastBeamEvent || attack <= 0 || Complete) return false;
        bool allowed = Kind == BeachOperationKind.Capacitor || Kind == BeachOperationKind.Commander ? node == 0
            : Kind == BeachOperationKind.DragonAnchors ? node == ((CampaignMask & 8) == 0 ? 0 : 1)
            : Kind == BeachOperationKind.DragonEscape && AnchorsOpen && !BossDown && node == 0;
        if (!allowed) return false;
        lastBeamEvent = attack;
        if (Kind == BeachOperationKind.Capacitor) NodeMask |= 1;
        if (Kind == BeachOperationKind.DragonAnchors) CampaignMask |= node == 0 ? 8 : 16;
        WindowRemaining = Kind == BeachOperationKind.DragonEscape ? ShieldSupplyStopped ? 11f : 7f : 8f;
        return true;
    }
    public bool DestroyFacility(int node)
    {
        if (node < 0 || node > 1 || Complete || (NodeMask & (1 << node)) != 0) return false;
        if (Kind == BeachOperationKind.InstallationCore && !CommanderDown) return false;
        NodeMask |= 1 << node;
        if (Kind == BeachOperationKind.TowerChoice || Kind == BeachOperationKind.RemainingTower) CampaignMask |= node == 0 ? 1 : 2;
        else if (Kind == BeachOperationKind.FinalChoice) CampaignMask |= node == 0 ? 4 : 2;
        return true;
    }
    public void ResolveSaboteur(bool intercepted) { if (Complete || Failed) return; if (intercepted) Interceptions = Math.Min(RequiredInterceptions, Interceptions + 1); else StationIntegrity = Math.Max(0f, StationIntegrity - 34f); }
    public bool RepairStation() { if (Failed || StationIntegrity >= 100f || Complete) return false; StationIntegrity = Math.Min(100f, StationIntegrity + 34f); return true; }
    public bool ToggleCargo() { if (Kind != BeachOperationKind.Medicine || Complete) return false; Carrying = !Carrying; return true; }
    public bool DeliverMedicine() { if (!Carrying || Complete || Kind != BeachOperationKind.Medicine) return false; Carrying = false; NodeMask = 1; return true; }
    public void RecordCommanderDeath() => CommanderDown = true;
    public void RecordBossDeath() => BossDown = true;
    public bool SendSignal()
    {
        if (SignalSent || Kind == BeachOperationKind.BeamLesson && !Dodged || Kind == BeachOperationKind.RescueSignal && Interceptions < 1
            || Kind == BeachOperationKind.DragonEscape && (!BossDown || !AnchorsOpen)) return false;
        if (Kind != BeachOperationKind.BeamLesson && Kind != BeachOperationKind.RescueSignal && Kind != BeachOperationKind.DragonEscape) return false;
        SignalSent = true; return true;
    }
    public void Capture(BeachChapterCheckpoint checkpoint, int stageId)
    {
        checkpoint.operationVersion = 1; checkpoint.operationStageId = stageId; checkpoint.operationCampaign = CampaignMask;
        checkpoint.operationNodes = NodeMask; checkpoint.operationInterceptions = Interceptions; checkpoint.operationIntegrity = StationIntegrity;
        checkpoint.operationFlags = (Carrying ? 1 : 0) | (Dodged ? 2 : 0) | (CommanderDown ? 4 : 0) | (BossDown ? 8 : 0) | (SignalSent ? 16 : 0);
    }
    public bool Restore(BeachChapterCheckpoint checkpoint, int stageId)
    {
        if (checkpoint == null || checkpoint.operationVersion != 1 || checkpoint.operationStageId != stageId) return false;
        CampaignMask = checkpoint.operationCampaign & 31; NodeMask = checkpoint.operationNodes & 3;
        Interceptions = Math.Max(0, Math.Min(RequiredInterceptions, checkpoint.operationInterceptions));
        // Failed short nodes retry with a repaired station; completed interceptions remain saved.
        StationIntegrity = checkpoint.operationIntegrity > 0 ? Math.Min(100f, checkpoint.operationIntegrity) : 100f;
        Carrying = (checkpoint.operationFlags & 1) != 0; Dodged = (checkpoint.operationFlags & 2) != 0;
        CommanderDown = (checkpoint.operationFlags & 4) != 0; BossDown = (checkpoint.operationFlags & 8) != 0; SignalSent = (checkpoint.operationFlags & 16) != 0;
        WindowRemaining = 0f; lastBeamEvent = 0; return true;
    }
}
