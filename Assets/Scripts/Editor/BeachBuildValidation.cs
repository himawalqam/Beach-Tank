using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BeachBuildValidation
{
    [MenuItem("Tools/Beach Game/Validate Run Builds")]
    private static void Menu() => Debug.Log(Run());

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        int checks = 0;
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok) throw new InvalidOperationException(label);
            checks++;
        };
        var build = new BeachBuildState();
        var cards = new BeachBuild[3];
        var random = new System.Random(7);
        for (int count = 0; count < 7; count++)
        {
            build.Choices(cards, random);
            check(cards[0] != cards[1] && cards[0] != cards[2] && cards[1] != cards[2] && !build.Has(cards[0]), "Unique unowned offer");
            check(build.Pick(cards[0]) && !build.Pick(cards[0]), "No duplicate build grants");
        }

        check(!build.Pick(cards[1]), "Seven choice cap");
        build.Reset();
        build.Choices(cards, random);
        var old = (BeachBuild[])cards.Clone();
        build.Choices(cards, random, old);
        check(
            Array.IndexOf(old, cards[0]) < 0 && Array.IndexOf(old, cards[1]) < 0 && Array.IndexOf(old, cards[2]) < 0,
            "Reroll changes all three when possible"
        );
        BeachBuildState.OpeningChoices(cards, random);
        Array.Copy(cards, old, cards.Length);
        BeachBuildState.OpeningChoices(cards, random, old);
        check(cards[0] != old[0] && cards[1] != old[1] && cards[2] != old[2], "Opening reroll changes each style's card");
        build.Pick(BeachBuild.TideRounds);
        build.Choices(cards, random);
        check(build.IsSynergy(cards[0]), "A draft offers a usable continuation for a tide build");
        check(!build.Pick(BeachBuild.Recovery) && !build.Has(BeachBuild.Recovery), "Recovery never consumes a passive slot");
        BeachBuildState.OpeningChoices(cards, random, weapon: 2);
        check(cards[1] == BeachBuild.PowderRounds || cards[1] == BeachBuild.HuntingInstinct, "Sticky weapon starts with a working firepower card");
        build.Choices(cards, random, weapon: 2);
        check(Array.IndexOf(cards, BeachBuild.PiercingRounds) < 0 && Array.IndexOf(cards, BeachBuild.SustainedFire) < 0,
            "Sticky weapon skips incompatible passives");
        var run = new BeachRunModel();
        run.Begin(2);
        check(run.OpenStartingBuild() && run.OpeningBuild && run.CompleteBuild() && run.Wave == 1 && run.CompletedWaves == 0,
            "Opening selection starts the first wave without registering a clear");
        run.Begin();
        run.AddKillReward(2);
        run.OpenBuild();
        var checkpoint = run.CaptureCheckpoint();
        checkpoint.buildChoices = new[] { 0, 1, 2 };
        checkpoint.buildMask = 1 << 4;
        checkpoint.pendingLevelBuilds = 2;
        check(checkpoint.Valid, "Mid-wave checkpoint valid");
        var restored = new BeachRunModel();
        check(
            restored.Restore(JsonUtility.FromJson<BeachChapterCheckpoint>(JsonUtility.ToJson(checkpoint))) && restored.CompletedWaves == 0,
            "Checkpoint round trip retains encounter"
        );
        check(restored.CompleteBuild() && restored.Wave == 1 && restored.EarnedCoins == 0, "XP choice doesn't advance wave or pay coins");
        restored.ClearWave();
        check(restored.CompleteBuild() && restored.Wave == 2, "Objective choice advances wave");
        var ammo = new WeaponAmmo();
        ammo.Reset(8, 20);
        for (int i = 0; i < 7; i++)
        {
            ammo.SpendRound();
        }

        int total = ammo.Total;
        check(ammo.Reload(3) == 3 && ammo.Loaded == 4 && ammo.Total == total, "Dash reload transfers finite reserve");
        var xp = new BeachAdventureModel();
        var stages = new BeachRunModel();
        stages.Begin();
        int picks = 0;
        for (int wave = 0; wave < 3; wave++)
        {
            for (int kill = 0; kill < 4; kill++)
            {
                xp.Defeat(false);
            }

            xp.AddExperience(80);
            check(stages.Phase == BeachRunPhase.Combat, "XP cannot open a second card offer");
            stages.ClearWave();
            check(stages.ClearWave() == 0, "Stage completion cannot pay or offer twice");
            if (stages.Phase == BeachRunPhase.Upgrade)
            {
                picks++;
                stages.CompleteBuild();
            }
        }

        check(picks == 2 && stages.Phase == BeachRunPhase.Victory, "One offer after each non-final stage; final stage settles directly");
        var original = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var avatar = new GameObject("Build test player");
            var hp = avatar.AddComponent<Health>();
            hp.ResetHealth();
            var effects = avatar.AddComponent<BeachBuildCombat>();
            build.Reset();
            build.Pick(BeachBuild.TideRounds);
            build.Pick(BeachBuild.ElectricEel);
            effects.Bind(build, null, hp);
            var first = Enemy("Wet target", Vector3.zero);
            var nearby = Enemy("Near chain target", new Vector3(3, 0, 0));
            var far = Enemy("Outside chain radius", new Vector3(10, 0, 0));
            effects.Hit(first, 10, true);
            effects.Hit(first, 10, true);
            check(nearby.CurrentHealth == 100, "No chain before wet");
            effects.Hit(first, 10, true);
            check(
                first.GetComponent<BeachEnemyStatus>().Wet && nearby.CurrentHealth == 93 && far.CurrentHealth == 100,
                "Wet+eel damages only nearby secondary target"
            );
            effects.Hit(first, 10, true);
            check(nearby.CurrentHealth == 93, "Chain cooldown prevents pellet multiplication");
            build.Reset();
            build.Pick(BeachBuild.HuntingInstinct);
            effects.ResetRun();
            effects.Hit(first, 10, true);
            check(effects.Damage(10, first, 10) > 10 && effects.Damage(10, nearby, 10) == 10, "Focus changes target priority");
            effects.Miss();
            check(effects.Damage(10, first, 10) == 10, "Miss breaks focus streak");
            build.Reset();
            build.Pick(BeachBuild.ShoreHunter);
            check(effects.Damage(10, first, 5) == 13 && effects.Damage(10, first, 10) == 10, "Close range build rewards approaching");
            build.Reset();
            build.Pick(BeachBuild.Breakwater);
            effects.Dash();
            effects.Hit(first, 10, true, false);
            check(hp.Shield == 0f, "A blocked hit does not spend Breakwater");
            effects.Hit(first, 10, true);
            check(hp.Shield == 20f, "The first damaging hit after dashing grants a shield");
            hp.GiveShield(0f, 0f);
            effects.Hit(first, 10, true);
            check(hp.Shield == 0f, "Further hits do not repeatedly grant the dash shield");
            build.Reset();
            build.Pick(BeachBuild.PowderRounds);
            build.Pick(BeachBuild.SteamBurst);
            first.GetComponent<BeachEnemyStatus>().Drench(2f);
            first.TakeDamage(1000f);
            float beforeBlast = nearby.CurrentHealth;
            effects.Hit(first, 10, true);
            check(nearby.CurrentHealth == beforeBlast - 28f, "A wet powder kill deals one combined explosion");
            return checks + " build checks passed: persistence, choice pacing, finite reload, wet chain, focus and range.";
        }
        finally
        {
            var registry = (System.Collections.Generic.List<EnemyAI>)EnemyAI.ActiveEnemies;
            registry.RemoveAll(e => e == null || e.gameObject.scene == scene);
            SceneManager.SetActiveScene(original);
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static Health Enemy(string name, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        var hp = go.AddComponent<Health>();
        var ai = go.AddComponent<EnemyAI>();
        ((System.Collections.Generic.List<EnemyAI>)EnemyAI.ActiveEnemies).Add(ai);
        hp.ResetHealth();
        return hp;
    }
}
