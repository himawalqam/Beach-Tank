using System;
using UnityEngine;

public interface IBeachStorage
{
    bool TryRead(string key, out string value);
    bool TryWrite(string key, string value);
}

/// <summary>Small, versioned permanent snapshot; session health/ammo/advertising grants never enter it.</summary>
public sealed class BeachSaveRepository
{
    public const string Key = "BeachTank.Progress.v2";
    public const string BackupKey = Key + ".backup";
    [Serializable] private sealed class Snapshot
    {
        public int version, coins, weaponLevel, weaponMask, selectedWeapon, characterMask;
        public string checksum;
    }
    private readonly IBeachStorage storage;
    private string lastValid;
    private bool writable;
    public string Status { get; private set; } = "";

    public BeachSaveRepository(IBeachStorage storage) { this.storage = storage; }

    public BeachProgress Load(Func<BeachProgress> legacy)
    {
        writable = false;
        string raw, backup;
        if (!storage.TryRead(Key, out raw) || !storage.TryRead(BackupKey, out backup))
        { Status = "存档暂不可读取 · 本次进度不会覆盖旧存档"; return new BeachProgress(); }
        BeachProgress result;
        bool future;
        if (Decode(raw, out result, out future))
        { writable = true; lastValid = raw; Status = ""; return result; }
        if (future || IsFuture(backup))
        { Status = "存档来自更新版本 · 旧存档已保留"; return new BeachProgress(); }
        if (Decode(backup, out result, out future))
        { writable = true; lastValid = backup; Status = "已恢复备份存档"; return result; }
        if (!string.IsNullOrEmpty(raw) || !string.IsNullOrEmpty(backup))
        { Status = "存档校验失败 · 旧存档已保留"; return new BeachProgress(); }
        try { result = legacy != null ? legacy() : new BeachProgress(); }
        catch (Exception) { Status = "旧存档暂不可读取"; return new BeachProgress(); }
        writable = true;
        // Keep the old v1 keys. Migration only adds v2 after a complete read.
        Save(result);
        return result;
    }

    public bool Save(BeachProgress progress)
    {
        if (!writable || progress == null) return false;
        string next = Encode(progress);
        // Retain a recoverable complete snapshot before overwriting the primary key.
        if (!storage.TryWrite(BackupKey, lastValid ?? next) || !storage.TryWrite(Key, next))
        { Status = "存档暂未保存 · 请勿关闭游戏"; return false; }
        lastValid = next;
        Status = "";
        return true;
    }

    public static string Encode(BeachProgress progress)
    {
        var snapshot = new Snapshot { version = 5, coins = progress.Coins, weaponLevel = progress.WeaponLevel,
            weaponMask = progress.WeaponMask, selectedWeapon = progress.SelectedWeapon, characterMask = progress.CharacterMask };
        snapshot.checksum = ShopChecksum(snapshot);
        return JsonUtility.ToJson(snapshot);
    }
    private static string ShopChecksum(Snapshot s)
    {
        unchecked { return (Checksum(s.coins, s.weaponLevel) + ":" + s.weaponMask + ":" + s.selectedWeapon + ":" + s.characterMask); }
    }
    private static string Checksum(int coins, int level)
    {
        // Detect truncated/accidentally edited data, not an anti-cheat/security mechanism.
        unchecked { return ((uint)coins * 16777619u ^ (uint)level * 2166136261u ^ 0xBEAC0002u).ToString("X8"); }
    }
    private static bool IsFuture(string raw)
    { BeachProgress ignored; bool future; Decode(raw, out ignored, out future); return future; }
    public static bool Decode(string raw, out BeachProgress progress, out bool future)
    {
        progress = null; future = false;
        if (string.IsNullOrEmpty(raw) || raw.Length > 4096) return false;
        try
        {
            var s = JsonUtility.FromJson<Snapshot>(raw);
            if (s == null) return false;
            future = s.version > 5;
            if ((s.version != 2 && s.version != 3 && s.version != 4 && s.version != 5) || s.coins < 0 || s.weaponLevel < 0 || s.weaponLevel > BeachProgress.MaxWeaponLevel) return false;
            if (s.version == 2)
            {
                if (s.checksum != Checksum(s.coins, s.weaponLevel)) return false;
                progress = new BeachProgress(s.coins, s.weaponLevel);
            }
            else
            {
                int weaponCount = s.version < 5 ? 3 : BeachWeaponCatalog.Count;
                if (s.weaponMask < 1 || s.weaponMask > (1 << weaponCount) - 1 || (s.weaponMask & 1) == 0 || s.selectedWeapon < 0 || s.selectedWeapon >= weaponCount
                    || (s.weaponMask & (1 << s.selectedWeapon)) == 0 || s.characterMask < 1 || s.characterMask > (s.version == 3 ? 15 : s.version == 4 ? 63 : (1 << BeachProgress.CharacterCount) - 1) || (s.characterMask & 1) == 0
                    || s.checksum != ShopChecksum(s)) return false;
                progress = new BeachProgress(s.coins, s.weaponLevel, s.weaponMask, s.selectedWeapon, s.characterMask);
            }
            return true;
        }
        catch (ArgumentException) { return false; }
    }
}
