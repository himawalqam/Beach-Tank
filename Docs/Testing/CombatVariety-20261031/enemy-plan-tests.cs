using System;
using System.Collections.Generic;

// Only the mission selector dependency is isolated; the production planner executes unchanged.
public enum BeachMissionType { Defend, Sprint, Escort, Other }
public sealed class EnemyTestStage
{
    public BeachMissionType Mission;
}
public static class BeachStageCatalog
{
    public static BeachMissionType Mission;
    public static EnemyTestStage Get(int chapter, int wave) => new EnemyTestStage { Mission = Mission };
}
public static class EnemyPlanTests
{
    private static int checks;

    private static void Require(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception(message);
    }

    public static int Main()
    {
        try
        {
            var names = new[] { "ConduitWarden", "SiegeBomber", "BurrowHunter" };
            var unlocks = new[] { 11, 15, 19 };
            var specialists = new BeachEnemyKind[3];
            for (int i = 0; i < names.Length; i++)
            {
                Require(Enum.TryParse(names[i], out specialists[i]), "Missing late specialist: " + names[i]);
                Require((int)specialists[i] == 8 + i, "Legacy serialized enum values must remain stable");
                Require(BeachThreatPlan.Unlock(specialists[i]) == unlocks[i], "Wrong learning chapter: " + names[i]);
                var intro = BeachThreatPlan.Create(unlocks[i], 1);
                Require(intro.Length > 1 && intro[0] == specialists[i], "Introduction must open with " + names[i]);
            }

            foreach (BeachMissionType mission in Enum.GetValues(typeof(BeachMissionType)))
            {
                BeachStageCatalog.Mission = mission;
                for (int chapter = 11; chapter <= 25; chapter++)
                {
                    for (int wave = 1; wave <= 3; wave++)
                    {
                        var plan = BeachThreatPlan.Create(chapter, wave);
                        var repeat = BeachThreatPlan.Create(chapter, wave);
                        Require(plan.Length > 0 && plan.Length <= 6, "Late squad exceeds six live slots");
                        int cost = 0;
                        int ordinary = 0;
                        var seen = new HashSet<BeachEnemyKind>();
                        for (int i = 0; i < plan.Length; i++)
                        {
                            Require(plan[i] == repeat[i], "Planner must be deterministic");
                            Require(BeachThreatPlan.Unlock(plan[i]) <= chapter, "Enemy arrives before learning chapter");
                            cost += BeachThreatPlan.Cost(plan[i]);
                            if ((int)plan[i] >= 8) Require(seen.Add(plan[i]), "Duplicate specialist in one squad");
                            else ordinary++;
                        }

                        Require(cost <= 12, "Late squad exceeds threat budget");
                        Require(ordinary >= 1, "Specialists must appear with ordinary enemies");
                    }
                }
            }

            var cycleType = typeof(BeachThreatPlan).Assembly.GetType("BeachEliteCycle");
            Require(cycleType != null, "Missing cancellable specialist clock");
            dynamic cycle = Activator.CreateInstance(cycleType);
            cycle.Reset(0f);
            Require(cycle.Ready, "Reset cycle must be ready");
            cycle.Begin(1, 1.4f);
            Require(!cycle.Advance(0f) && !cycle.Advance(-1f) && !cycle.Advance(float.NaN), "Pause/invalid delta cannot release an attack");
            Require(!cycle.Advance(1f), "Windup released too early");
            Require(cycle.Advance(0.5f), "Windup did not complete");
            Require(!cycle.Advance(1f), "Attack completion emitted twice");
            cycle.Reset(2f);
            Require(!cycle.Ready && !cycle.Advance(1f), "Cancellation must require recovery");
            Require(cycle.Advance(1f) && cycle.Ready, "Recovery must return to ready");
            Console.WriteLine("PASS enemy plan and cycle behavior: " + checks + " checks");
            return 0;
        }
        catch (Exception exception)
        {
            Console.WriteLine("FAIL after " + checks + " checks: " + exception.Message);
            return 1;
        }
    }
}
