using System;

public enum BeachOperationKind
{
    None,
    BeamLesson,
    Capacitor,
    Commander,
    Medicine,
    Intercept,
    RescueSignal,
    TowerChoice,
    RemainingTower,
    InstallationCore,
    FinalChoice,
    DragonAnchors,
    DragonEscape,
    TacticalMedicine,
    Courier
}

public enum BeachEncounterRole
{
    None,
    Saboteur,
    Commander
}

public sealed class BeachEncounterEntry
{
    public readonly BeachEnemyKind Kind;
    public readonly BeachEncounterRole Role;
    public readonly int Lane;

    public BeachEncounterEntry(BeachEnemyKind kind, BeachEncounterRole role = BeachEncounterRole.None, int lane = -1)
    {
        Kind = kind;
        Role = role;
        Lane = lane;
    }
}

/// <summary>
/// Task-specific squads share the existing director and six-enemy limit.
/// </summary>
public static class BeachOperationPlan
{
    public static BeachStageDefinition Stage(BeachOperationKind kind, string title, int region) => new BeachStageDefinition(BeachMissionType.Secure, title, operation: kind, region: region);

    public static BeachEncounterEntry[] Encounter(BeachOperationKind kind, bool tacticalPrototype = false, int campaign = 0)
    {
        var shooter = new BeachEncounterEntry(BeachEnemyKind.Shooter);
        var shield = new BeachEncounterEntry(BeachEnemyKind.Shield);
        var charge = new BeachEncounterEntry(BeachEnemyKind.Charge);
        switch (kind)
        {
            case BeachOperationKind.Courier:
                return new[] {
                    shield,
                    new BeachEncounterEntry(BeachEnemyKind.Scout, BeachEncounterRole.Commander, 1),
                    shooter,
                    charge
                };
            case BeachOperationKind.BeamLesson:
                return Array.Empty<BeachEncounterEntry>();
            case BeachOperationKind.Capacitor:
                return new[] { shooter, charge, shooter };
            case BeachOperationKind.Commander:
                return new[] {
                    shooter,
                    new BeachEncounterEntry(BeachEnemyKind.Shooter, BeachEncounterRole.Commander, 1),
                    charge
                };
            case BeachOperationKind.Medicine:
                return new[] { shooter, shield, shooter };
            case BeachOperationKind.TacticalMedicine:
                return tacticalPrototype ? new[] {
                    shooter,
                    shield,
                    charge,
                    new BeachEncounterEntry(BeachEnemyKind.Artillery)
                } : new[] { shooter, shield, charge, shooter };
            case BeachOperationKind.Intercept:
                return new[] {
                    (campaign & 8) != 0 ? shooter : new BeachEncounterEntry(BeachEnemyKind.Healer),
                    new BeachEncounterEntry(BeachEnemyKind.Shooter, BeachEncounterRole.Saboteur, 0),
                    shooter,
                    new BeachEncounterEntry(BeachEnemyKind.Shooter, BeachEncounterRole.Saboteur, 1),
                    new BeachEncounterEntry(BeachEnemyKind.Shooter, BeachEncounterRole.Saboteur, 2),
                    new BeachEncounterEntry(BeachEnemyKind.Shooter, BeachEncounterRole.Saboteur, 0)
                };
            case BeachOperationKind.RescueSignal:
                return new[] {
                    shield,
                    new BeachEncounterEntry(BeachEnemyKind.Shooter, BeachEncounterRole.Saboteur, 2),
                    shooter,
                    new BeachEncounterEntry(BeachEnemyKind.Shooter, BeachEncounterRole.Saboteur, 0),
                    new BeachEncounterEntry(BeachEnemyKind.Shooter, BeachEncounterRole.Saboteur, 1)
                };
            case BeachOperationKind.TowerChoice:
                return new[] { shield, shooter, charge, shooter };
            case BeachOperationKind.RemainingTower:
                return new[] {
                    (campaign & 2) != 0 ? shooter : shield,
                    new BeachEncounterEntry(BeachEnemyKind.Shooter, BeachEncounterRole.Commander, 1),
                    (campaign & 2) != 0 ? new BeachEncounterEntry(BeachEnemyKind.Scout) : charge
                };
            case BeachOperationKind.InstallationCore:
                return (campaign & 2) != 0 ? new[] {
                    shooter,
                    new BeachEncounterEntry(BeachEnemyKind.Scout)
                } : new[] { shield, shooter };
            case BeachOperationKind.FinalChoice:
                return new[] { shield, shooter, charge, shooter, shield };
            case BeachOperationKind.DragonAnchors:
            case BeachOperationKind.DragonEscape:
                return new[] { shooter, shield };
            default:
                return Array.Empty<BeachEncounterEntry>();
        }
    }

    public static bool HasBeam(BeachOperationKind kind) => kind == BeachOperationKind.BeamLesson || kind == BeachOperationKind.Capacitor || kind == BeachOperationKind.TowerChoice || kind == BeachOperationKind.RemainingTower || kind == BeachOperationKind.InstallationCore || kind == BeachOperationKind.FinalChoice || kind == BeachOperationKind.DragonAnchors || kind == BeachOperationKind.DragonEscape;
}
