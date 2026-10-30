using System;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Controller settlement failures must not commit completion ahead of the victory wallet transaction.
/// </summary>
public static class BeachVictorySettlementValidation
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

    public static string Run()
    {
        MethodInfo settle = typeof(BeachRunController).GetMethod("SettleChapterVictory", Hidden);
        Require(settle != null, "Controller victory settlement needs a retryable transaction before chapter records are written.");
        int checks = 0;
        using (new BeachValidationStorageScope())
        {
            var memory = new BeachEconomyValidation.Memory();
            memory.Data[BeachSaveRepository.Key] = BeachSaveRepository.Encode(new BeachProgress());
            memory.Data[BeachProfileRepository.Key] = BeachProfileRepository.Encode(new BeachProfile());
            BeachPlatformStorage.EditorValidationStorage = memory;
            var wallet = BeachProgressStore.Load();
            var profile = BeachProfileStore.Load();
            var rewards = new BeachRewardService(wallet, BeachProgressStore.Save);
            var host = new GameObject("Isolated victory settlement controller");
            host.SetActive(false);
            var controller = host.AddComponent<BeachRunController>();
            try
            {
                Set(controller, "progress", wallet);
                Set(controller, "profile", profile);
                Set(controller, "rewards", rewards);
                Complete(controller.Run, 1);
                memory.FailWrite = true;
                Check(!(bool)settle.Invoke(controller, null), ref checks, "Victory reports a failed wallet save");
                Check(
                    wallet.Coins == 0 && wallet.Crystals == 0 && wallet.Loadout.ChapterMask == 0,
                    ref checks,
                    "A failed victory save cannot consume its support record"
                );
                Check(profile.unlockedChapter == 1, ref checks, "A failed victory save cannot unlock the next chapter");
                Check(!rewards.ChapterSupportGranted, ref checks, "A failed victory does not display a support reward");

                memory.FailWrite = false;
                Check((bool)settle.Invoke(controller, null), ref checks, "A preserved victory can retry after storage recovers");
                int support = BeachRuntimeCapabilities.DeveloperVersion ? 0 : 1;
                Check(wallet.Coins == 40 && wallet.Crystals == support, ref checks, "Recovery pays coins and eligible first-clear support once");
                Check(wallet.Loadout.ChapterMask == 1 && profile.unlockedChapter == 2, ref checks, "Chapter records follow the successful victory transaction");
                Check((bool)settle.Invoke(controller, null), ref checks, "Repeating a successful settlement remains safe");
                Check(wallet.Coins == 40 && wallet.Crystals == support, ref checks, "Repeated controller settlement cannot pay another reward");

                var restoredWallet = new BeachSaveRepository(memory).Load(null);
                var restoredProfile = new BeachProfileRepository(memory).Load();
                Check(
                    restoredWallet.Coins == 40 && restoredWallet.Crystals == support && restoredWallet.Loadout.ChapterMask == 1,
                    ref checks,
                    "Recovered victory rewards and completion persist together"
                );
                Check(restoredProfile.unlockedChapter == 2, ref checks, "Recovered chapter unlock persists");

                rewards.BeginRun();
                profile.unlockedChapter = 5;
                Complete(controller.Run, 5);
                Check((bool)settle.Invoke(controller, null), ref checks, "A milestone chapter settles through the same controller path");
                Check(wallet.Crystals == support * 2 + 1, ref checks, "The original milestone and eligible new support both survive settlement");
                Check((wallet.MilestoneMask & 1) != 0 && profile.unlockedChapter == 6, ref checks, "A successful milestone records completion and unlocks its next chapter");
                Check((bool)settle.Invoke(controller, null), ref checks, "A milestone settlement can be retried safely");
                Check(wallet.Crystals == support * 2 + 1 && wallet.Coins == 80, ref checks, "Repeating milestone settlement duplicates neither reward");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        return "Controller victory settlement: " + checks + " checks passed (isolated in-memory saves).";
    }

    private static void Complete(BeachRunModel run, int chapter)
    {
        run.Begin(chapter);
        for (int wave = 0; wave < 3; wave++)
        {
            run.ClearWave();
            if (wave < 2)
            {
                run.CompleteBuild();
            }
        }
    }

    private static void Set(object target, string field, object value)
    {
        typeof(BeachRunController).GetField(field, Hidden).SetValue(target, value);
    }

    private static void Check(bool passed, ref int checks, string message)
    {
        Require(passed, message);
        checks++;
    }

    private static void Require(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }
}
