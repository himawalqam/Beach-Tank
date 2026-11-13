public enum BeachStageContract
{
    Standard,
    Intercept,
    BreakArmor
}

public static class BeachStageContracts
{
    public static bool Available(int chapter, int wave)
    {
        if (chapter < 2 || chapter > BeachChapterCatalog.ChapterCount || wave < 2 || wave > BeachRunModel.WaveCount) return false;
        var stage = BeachStageCatalog.Get(chapter, wave);
        return stage.Operation == BeachOperationKind.None && stage.Task == BeachTaskKind.None
            && stage.CombatObjective == BeachCombatObjectiveKind.None
            && (wave < BeachRunModel.WaveCount || BeachChapterCatalog.Get(chapter).BossTier == 0)
            && (stage.Mission == BeachMissionType.Eliminate || stage.Mission == BeachMissionType.Secure
                || stage.Mission == BeachMissionType.Defend || stage.Mission == BeachMissionType.Survive
                || stage.Mission == BeachMissionType.Demolish || stage.Mission == BeachMissionType.Recover
                || stage.Mission == BeachMissionType.Deliver);
    }

    public static string Title(BeachStageContract contract)
    {
        switch (contract)
        {
            case BeachStageContract.Intercept: return "截击冲锋队";
            case BeachStageContract.BreakArmor: return "突破装甲队";
            default: return "原定行动";
        }
    }

    public static string Description(BeachStageContract contract)
    {
        switch (contract)
        {
            case BeachStageContract.Intercept: return "追加 2 名冲锋蟹\n击败两名后备弹 +36";
            case BeachStageContract.BreakArmor: return "追加装甲守卫与射手\n击败两名后恢复 25% 生命";
            default: return "按原定目标出击";
        }
    }

    public static BeachEnemyKind[] AddSquad(BeachEnemyKind[] plan, BeachStageContract contract)
    {
        if (contract == BeachStageContract.Standard) return plan;
        var result = new BeachEnemyKind[plan.Length + 2];
        result[0] = contract == BeachStageContract.Intercept ? BeachEnemyKind.Charge : BeachEnemyKind.Shield;
        result[1] = contract == BeachStageContract.Intercept ? BeachEnemyKind.Charge : BeachEnemyKind.Shooter;
        System.Array.Copy(plan, 0, result, 2, plan.Length);
        return result;
    }
}
