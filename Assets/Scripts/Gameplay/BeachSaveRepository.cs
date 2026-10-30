using System;
using UnityEngine;

public interface IBeachStorage
{
    bool TryRead(string key, out string value);

    bool TryWrite(string key, string value);
}

/// <summary>
/// Versioned wallet. Keep the existing key so backups and older installs remain recoverable.
/// </summary>
public sealed class BeachSaveRepository
{
    public const string Key = "BeachTank.Progress.v2";
    public const string BackupKey = Key + ".backup";
    public const int Version = 11;

    [Serializable]
    private sealed class Snapshot
    {
        public int version;
        public int coins;
        public int weaponLevel;
        public int weaponMask;
        public int selectedWeapon;
        public int characterMask;
        public int crystals;
        public int campRewardDay;
        public int campRewardCount;
        public int milestoneMask;
        public bool milestoneMigrationPending;
        public int[] weaponMastery;
        public int equipmentMask;
        public int moduleMask;
        public int shoe;
        public int tool;
        public int trainingMask;
        public int clearedChapters;
        public int missionFlags;
        public int contractClaims;
        public int taskChapters;
        public int[] chapterStars;
        public int[] chapterGold;
        public bool chapterRewardMigrationPending;
        public string checksum;
    }

    private readonly IBeachStorage storage;
    private string lastValid;
    private bool writable;

    public string Status { get; private set; } = "";

    public BeachSaveRepository(IBeachStorage storage)
    {
        this.storage = storage;
    }

    public BeachProgress Load(Func<BeachProgress> legacy)
    {
        writable = false;
        string raw;
        string backup;
        if (!storage.TryRead(Key, out raw) || !storage.TryRead(BackupKey, out backup))
        {
            Status = "存档暂不可读取 · 本次进度不会覆盖旧存档";
            return new BeachProgress();
        }

        BeachProgress result;
        bool future;
        if (IsFuture(raw) || IsFuture(backup))
        {
            Status = "存档来自更新版本 · 旧存档已保留";
            return new BeachProgress();
        }

        if (Decode(raw, out result, out future)) return Accept(raw, result, "");
        if (Decode(backup, out result, out future)) return Accept(backup, result, "已恢复备份存档");
        if (!string.IsNullOrEmpty(raw) || !string.IsNullOrEmpty(backup))
        {
            Status = "存档校验失败 · 旧存档已保留";
            return new BeachProgress();
        }

        try
        {
            result = legacy != null ? legacy() : new BeachProgress();
        }
        catch (Exception)
        {
            Status = "旧存档暂不可读取";
            return new BeachProgress();
        }

        writable = true;
        Save(result);
        return result;
    }

    private BeachProgress Accept(string raw, BeachProgress result, string status)
    {
        writable = true;
        lastValid = raw;
        Status = status;
        if (JsonUtility.FromJson<Snapshot>(raw).version < Version)
        {
            Save(result);
        }

        return result;
    }

    public bool Save(BeachProgress progress)
    {
        if (!writable || progress == null) return false;
        string next = Encode(progress);
        if (!storage.TryWrite(BackupKey, lastValid ?? next) || !storage.TryWrite(Key, next))
        {
            Status = "存档暂未保存 · 请勿关闭游戏";
            return false;
        }

        lastValid = next;
        Status = "";
        return true;
    }

    public static string Encode(BeachProgress progress)
    {
        var s = new Snapshot {
            version = Version,
            coins = progress.Coins,
            weaponMask = progress.WeaponMask,
            selectedWeapon = progress.SelectedWeapon,
            characterMask = progress.CharacterMask,
            crystals = progress.Crystals,
            weaponMastery = progress.CopyMastery(),
            campRewardDay = progress.CampRewardDay,
            campRewardCount = progress.CampRewardCount,
            milestoneMask = progress.MilestoneMask,
            milestoneMigrationPending = progress.NeedsMilestoneMigration,
            equipmentMask = progress.Loadout.OwnedMask,
            moduleMask = progress.Loadout.ModuleMask,
            shoe = progress.Loadout.Shoe,
            tool = progress.Loadout.Tool,
            trainingMask = progress.Loadout.TrainingMask,
            clearedChapters = progress.Loadout.ChapterMask,
            missionFlags = progress.Loadout.MissionFlags,
            contractClaims = progress.Loadout.ClaimedMask,
            taskChapters = progress.Loadout.TaskChapterMask,
            chapterStars = progress.CopyChapterStars(),
            chapterGold = progress.CopyChapterGold(),
            chapterRewardMigrationPending = progress.NeedsChapterRewardMigration
        };
        s.checksum = CurrentChecksum(s);
        return JsonUtility.ToJson(s);
    }

    private static string CurrentChecksum(Snapshot s)
    {
        string values = s.version + ":" + s.coins + ":" + s.crystals + ":" + s.weaponMask + ":" + s.selectedWeapon + ":" + s.characterMask + ":" + s.campRewardDay + ":" + s.campRewardCount + ":" + s.weaponLevel;
        if (s.weaponMastery != null)
        {
            foreach (int value in s.weaponMastery)
            {
                values += ":" + value;
            }
        }

        if (s.version >= 7)
        {
            values += ":" + s.milestoneMask + ":" + (s.milestoneMigrationPending ? 1 : 0);
        }

        if (s.version >= 8)
        {
            values += ":" + s.equipmentMask + ":" + s.moduleMask + ":" + s.shoe + ":" + s.tool + ":" + s.trainingMask + ":" + s.clearedChapters + ":" + s.missionFlags + ":" + s.contractClaims + ":" + s.taskChapters;
        }

        if (s.version >= 11)
        {
            values += ":" + (s.chapterRewardMigrationPending ? 1 : 0);
            if (s.chapterStars != null)
            {
                foreach (int value in s.chapterStars)
                {
                    values += ":" + value;
                }
            }

            if (s.chapterGold != null)
            {
                foreach (int value in s.chapterGold)
                {
                    values += ":" + value;
                }
            }
        }

        uint h = 2166136261;
        foreach (char c in values)
        {
            h ^= c;
            h = unchecked(h * 16777619);
        }

        return h.ToString("X8");
    }

    private static string LegacyChecksum(int coins, int level)
    {
        unchecked
        {
            return ((uint)coins * 16777619u ^ (uint)level * 2166136261u ^ 0xBEAC0002u).ToString("X8");
        }
    }

    private static bool IsFuture(string raw)
    {
        BeachProgress ignored;
        bool future;
        Decode(raw, out ignored, out future);
        return future;
    }

    public static bool Decode(string raw, out BeachProgress progress, out bool future)
    {
        progress = null;
        future = false;
        if (string.IsNullOrEmpty(raw) || raw.Length > 4096) return false;
        try
        {
            var s = JsonUtility.FromJson<Snapshot>(raw);
            if (s == null) return false;
            future = s.version > Version;
            if (s.version < 2 || future || s.coins < 0 || s.weaponLevel < 0 || s.weaponLevel > 5) return false;
            if (s.version == 2)
            {
                if (s.checksum != LegacyChecksum(s.coins, s.weaponLevel)) return false;
                progress = new BeachProgress(s.coins, s.weaponLevel) { NeedsChapterRewardMigration = true };
                return true;
            }

            int weaponCount = s.version < 5 ? 3 : s.version < 8 ? 4 : s.version < 9 ? 5 : BeachWeaponCatalog.Count;
            int characterCount = s.version == 3 ? 4 : s.version == 4 ? 6 : BeachProgress.CharacterCount;
            if (s.weaponMask < 1 || s.weaponMask >= 1 << weaponCount || (s.weaponMask & 1) == 0 || s.selectedWeapon < 0 || s.selectedWeapon >= weaponCount || (s.weaponMask & 1 << s.selectedWeapon) == 0 || s.characterMask < 1 || s.characterMask >= 1 << characterCount || (s.characterMask & 1) == 0)
            {
                return false;
            }

            if (s.version < 6)
            {
                if (s.checksum != LegacyChecksum(s.coins, s.weaponLevel) + ":" + s.weaponMask + ":" + s.selectedWeapon + ":" + s.characterMask)
                {
                    return false;
                }

                progress = new BeachProgress(s.coins, s.weaponLevel, s.weaponMask, s.selectedWeapon, s.characterMask) {
                    NeedsMilestoneMigration = true,
                    NeedsChapterRewardMigration = true
                };
                return true;
            }

            if (s.weaponLevel != 0 || s.crystals < 0 || s.campRewardDay < 0 || s.campRewardCount < 0 || s.campRewardCount > BeachRewardService.CampDailyLimit || s.weaponMastery == null || s.weaponMastery.Length != weaponCount || s.milestoneMask < 0 || s.milestoneMask > 31 || s.checksum != CurrentChecksum(s))
            {
                return false;
            }

            for (int i = 0; i < s.weaponMastery.Length; i++)
            {
                if (s.weaponMastery[i] < 0 || s.weaponMastery[i] > BeachProgress.MaxMastery || (s.weaponMask & 1 << i) == 0 && s.weaponMastery[i] != 0)
                {
                    return false;
                }
            }

            BeachLoadoutState loadout = null;
            if (s.version >= 8)
            {
                if (s.equipmentMask < 0 || s.equipmentMask > BeachLoadoutCatalog.ValidMask || s.moduleMask < 0 || (s.moduleMask & ~(s.equipmentMask & 15)) != 0 || s.shoe < -1 || s.shoe > 6 || s.shoe >= 0 && (s.shoe < 4 || (s.equipmentMask & (1 << s.shoe)) == 0) || s.tool < -1 || s.tool > 9 || s.tool >= 0 && (s.tool < 7 || (s.equipmentMask & (1 << s.tool)) == 0) || s.trainingMask < 0 || s.trainingMask > 3 || s.clearedChapters < 0 || s.clearedChapters > 0x1ffffff || s.missionFlags < 0 || s.missionFlags > 7 || s.contractClaims < 0 || s.contractClaims > 31 || s.taskChapters < 0 || (s.taskChapters & ~s.clearedChapters) != 0)
                {
                    return false;
                }

                loadout = new BeachLoadoutState(
                    s.equipmentMask,
                    s.moduleMask,
                    s.shoe,
                    s.tool,
                    s.trainingMask,
                    s.clearedChapters,
                    s.missionFlags,
                    s.contractClaims,
                    s.taskChapters
                );
            }

            if (s.version >= 11)
            {
                int count = BeachChapterCatalog.ChapterCount;
                if (s.chapterStars == null || s.chapterGold == null || s.chapterStars.Length != count || s.chapterGold.Length != count) return false;
                for (int i = 0; i < count; i++)
                {
                    int stars = s.chapterStars[i];
                    if (stars < 0 || stars > 3 || s.chapterGold[i] != BeachChapterRating.Gold(i + 1, stars)) return false;
                }
            }

            progress = new BeachProgress(
                s.coins,
                0,
                s.weaponMask,
                s.selectedWeapon,
                s.characterMask,
                s.crystals,
                s.weaponMastery,
                s.campRewardDay,
                s.campRewardCount,
                s.milestoneMask,
                loadout,
                s.chapterStars,
                s.chapterGold
            ) {
                NeedsMilestoneMigration = s.version < 7 || s.milestoneMigrationPending,
                NeedsChapterRewardMigration = s.version < 11 || s.chapterRewardMigrationPending
            };
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
