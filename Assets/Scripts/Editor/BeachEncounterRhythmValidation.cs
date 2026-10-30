using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class BeachEncounterRhythmValidation
{
    [MenuItem("Tools/Beach Game/Validate Adventure Encounter Rhythm")]
    private static void Menu() => Debug.Log(Run());

    public static string Run()
    {
        Type policy = typeof(BeachRunModel).Assembly.GetType("BeachEncounterRhythm");
        if (policy == null) throw new InvalidOperationException("Travel objectives need bounded reinforcements so clearing a route creates breathing room.");
        MethodInfo repeat = policy.GetMethod("AllowsRepeat");
        MethodInfo interval = policy.GetMethod("Interval");
        int checks = 0;
        Action<bool, string> check = (ok, name) =>
        {
            if (!ok) throw new InvalidOperationException(name);
            checks++;
        };
        var carry = BeachStageCatalog.Get(1, 2);
        check((bool)repeat.Invoke(null, new object[] { carry, 0, false }), "Cargo still has an initial reinforcement response");
        check(!(bool)repeat.Invoke(null, new object[] { carry, 2, false }), "A cleared cargo route cannot refill indefinitely");
        check((float)interval.Invoke(null, new object[] { carry }) >= 18f, "Cargo has enough time between arrivals to move and deliver");
        check((bool)repeat.Invoke(null, new object[] { carry, 50, true }), "Tactical prototype keeps its authored pressure");
        var defense = BeachStageCatalog.Get(2, 2);
        check((bool)repeat.Invoke(null, new object[] { defense, 50, false }), "Defense cannot become an empty timer after two reinforcements");
        var operation = BeachStageCatalog.Get(5, 1);
        check((bool)repeat.Invoke(null, new object[] { operation, 50, false }), "Scripted operations retain their enemy mechanics");
        var elimination = BeachStageCatalog.Get(4, 3);
        check((bool)repeat.Invoke(null, new object[] { elimination, 50, false }), "Boss and elimination handling remain outside travel caps");
        for (int chapter = 1; chapter <= 25; chapter++)
        {
            for (int wave = 1; wave <= 3; wave++)
            {
                var stage = BeachStageCatalog.Get(chapter, wave);
                check((float)interval.Invoke(null, new object[] { stage }) >= 4f, "Authored stage has a valid reinforcement interval");
            }
        }

        return "Adventure encounter rhythm: " + checks + " checks passed";
    }
}
