/// <summary>
/// The single-stage tactical sample reuses chapter six's difficulty, not its campaign progress.
/// </summary>
public static class BeachTacticalPlan
{
    public static readonly BeachStageDefinition Stage = new BeachStageDefinition(
        BeachMissionType.Deliver,
        "港口夺药",
        1,
        pressure: 12f,
        operation: BeachOperationKind.TacticalMedicine,
        region: 1
    );

    public static bool IsElite(BeachEnemyKind kind) => kind == BeachEnemyKind.Shield || kind == BeachEnemyKind.Artillery;

    public static BeachEnemyKind[] Reinforcements(int cycle, bool commandDisabled)
    {
        if (!commandDisabled && cycle % 3 == 0)
        {
            return new[] {
                BeachEnemyKind.Shooter,
                cycle % 2 == 0 ? BeachEnemyKind.Artillery : BeachEnemyKind.Shield
            };
        }

        return new[] { BeachEnemyKind.Shooter, BeachEnemyKind.Charge };
    }
}
