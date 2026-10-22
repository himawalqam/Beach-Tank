using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class BeachControlPose
{
    public string id;
    public float x;
    public float y;
    public float scale = 1f;

    // False when absent from an older save: previously visible controls stay visible.
    public bool hidden;

    public BeachControlPose Copy() => new BeachControlPose {
        id = id,
        x = x,
        y = y,
        scale = scale,
        hidden = hidden
    };
}

[Serializable]
public sealed class BeachProfile
{
    public int unlockedChapter = 1;
    public string selectedCharacter = BeachCharacterCatalog.DefaultId;

    // Read only from old envelopes, never consulted for ownership or written to v3.
    [NonSerialized]
    internal List<string> LegacyCharacterIds;

    public bool NeedsOwnershipMigration => LegacyCharacterIds != null;

    internal void CompleteOwnershipMigration() => LegacyCharacterIds = null;

    public List<BeachControlPose> controls = new List<BeachControlPose>();
    public float mouseSensitivity = 1f;
    public float touchSensitivity = 1f;
    public float aimSensitivity = 0.75f;
    public bool invertLookY;
    public bool dualFire;

    // Missing in older saves: one fire button remains the default.
    public bool tutorialCompleted;
    public bool campaignIntroSeen;
    public float musicVolume = 0.55f;
    public float effectsVolume = 0.8f;
    public int targetFrameRate = 60;
    [NonSerialized]
    public List<BeachChapterCheckpoint> checkpoints = new List<BeachChapterCheckpoint>();

    public BeachChapterCheckpoint FindCheckpoint(int chapter) => checkpoints.Find(c => c.chapter == chapter);

    public void PutCheckpoint(BeachChapterCheckpoint checkpoint)
    {
        if (checkpoint == null || !checkpoint.Valid) return;
        checkpoints.RemoveAll(c => c.chapter == checkpoint.chapter);
        checkpoints.Add(checkpoint);
    }

    public void ClearCheckpoint(int chapter) => checkpoints.RemoveAll(c => c.chapter == chapter);

    public void CompleteChapter(int chapter) => unlockedChapter = Mathf.Max(unlockedChapter, Mathf.Clamp(chapter + 1, 1, BeachChapterCatalog.ChapterCount));

    public BeachControlPose FindControl(string id) => controls.Find(p => p.id == id);
}

/// <summary>
/// Versioned permanent profile and input settings; chapter checkpoints are not persisted.
/// </summary>
public sealed class BeachProfileRepository
{
    public const string Key = "BeachTank.Profile.v1";
    public const string BackupKey = Key + ".backup";

    [Serializable]
    private sealed class Envelope
    {
        public int version;
        public string data;
        public string checksum;
    }

    [Serializable]
    private sealed class LegacyOwnership
    {
        public List<string> unlockedCharacters;
    }

    private readonly IBeachStorage storage;
    private bool writable;
    private string lastGood;

    public string Status { get; private set; } = "";

    public BeachProfileRepository(IBeachStorage storage)
    {
        this.storage = storage;
    }

    public BeachProfile Load()
    {
        writable = false;
        string raw;
        if (!storage.TryRead(Key, out raw))
        {
            Status = "存档读取失败 · 未覆盖原数据";
            return new BeachProfile();
        }

        if (string.IsNullOrEmpty(raw))
        {
            writable = true;
            return new BeachProfile();
        }

        BeachProfile profile;
        bool future;
        if (Decode(raw, out profile, out future))
        {
            writable = true;
            lastGood = raw;
            return profile;
        }

        if (future)
        {
            Status = "存档来自新版本 · 当前仅可临时体验";
            return new BeachProfile();
        }

        if (storage.TryRead(BackupKey, out raw) && Decode(raw, out profile, out future))
        {
            writable = true;
            lastGood = raw;
            Status = "已恢复上次有效存档";
            return profile;
        }

        Status = "存档异常 · 保留原数据，当前仅可临时体验";
        return new BeachProfile();
    }

    public bool Save(BeachProfile profile)
    {
        if (!writable || profile == null) return false;
        if (profile.NeedsOwnershipMigration)
        {
            Status = "角色所有权尚未迁移 · 原存档已保留";
            return false;
        }

        string next = Encode(profile);
        BeachProfile verified;
        bool future;
        if (!Decode(next, out verified, out future))
        {
            Status = "布局数据无效 · 本次未保存";
            return false;
        }

        if (!string.IsNullOrEmpty(lastGood) && !storage.TryWrite(BackupKey, lastGood))
        {
            Status = "备份失败 · 本次未保存";
            return false;
        }

        if (!storage.TryWrite(Key, next))
        {
            Status = "存档写入失败 · 本次未保存";
            return false;
        }

        lastGood = next;
        Status = "";
        return true;
    }

    public static string Encode(BeachProfile profile)
    {
        string data = JsonUtility.ToJson(profile);
        return JsonUtility.ToJson(new Envelope { version = 6, data = data, checksum = Hash(data) });
    }

    public static bool Decode(string raw, out BeachProfile profile, out bool future)
    {
        profile = null;
        future = false;
        try
        {
            var env = JsonUtility.FromJson<Envelope>(raw);
            if (env == null) return false;
            if (env.version > 6)
            {
                future = true;
                return false;
            }

            if (env.version < 1 || string.IsNullOrEmpty(env.data) || env.checksum != Hash(env.data)) return false;
            var p = JsonUtility.FromJson<BeachProfile>(env.data);
            if (p == null || p.unlockedChapter < 1 || p.unlockedChapter > BeachChapterCatalog.ChapterCount || p.controls == null || p.controls.Count > 16 || string.IsNullOrEmpty(p.selectedCharacter) || p.selectedCharacter.Length > 64)
            {
                return false;
            }

            var ids = new HashSet<string>();
            foreach (var pose in p.controls)
            {
                if (pose == null || string.IsNullOrEmpty(pose.id) || !ids.Add(pose.id) || !Finite(pose.x) || !Finite(pose.y) || !Finite(pose.scale) || pose.x < 0 || pose.x > 1 || pose.y < 0 || pose.y > 1 || pose.scale < 0.65f || pose.scale > 1.6f)
                {
                    return false;
                }
            }

            if (env.version < 3)
            {
                var old = JsonUtility.FromJson<LegacyOwnership>(env.data);
                if (old == null || old.unlockedCharacters == null || old.unlockedCharacters.Count > 64 || !old.unlockedCharacters.Contains("default") || !old.unlockedCharacters.Contains(p.selectedCharacter))
                {
                    return false;
                }

                foreach (string id in old.unlockedCharacters)
                {
                    if (string.IsNullOrEmpty(id) || id.Length > 64) return false;
                }

                p.LegacyCharacterIds = old.unlockedCharacters;
            }

            if (!Finite(p.mouseSensitivity) || !Finite(p.touchSensitivity) || !Finite(p.aimSensitivity) || p.mouseSensitivity < 0.25f || p.mouseSensitivity > 3f || p.touchSensitivity < 0.25f || p.touchSensitivity > 3f || p.aimSensitivity < 0.25f || p.aimSensitivity > 1.5f)
            {
                return false;
            }

            if (p.checkpoints == null)
            {
                p.checkpoints = new List<BeachChapterCheckpoint>();
            }

            if (!Finite(p.musicVolume) || !Finite(p.effectsVolume) || p.musicVolume < 0f || p.musicVolume > 1f || p.effectsVolume < 0f || p.effectsVolume > 1f)
            {
                return false;
            }

            if (env.version < 6)
            {
                p.targetFrameRate = 60;
            }

            if (!BeachPerformance.ValidFrameRate(p.targetFrameRate)) return false;
            if (p.checkpoints.Count > BeachChapterCatalog.ChapterCount) return false;
            var chapters = new HashSet<int>();
            foreach (var checkpoint in p.checkpoints)
            {
                if (checkpoint == null || !checkpoint.Valid || !chapters.Add(checkpoint.chapter)) return false;
            }

            profile = p;
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool Finite(float n) => !float.IsNaN(n) && !float.IsInfinity(n);

    private static string Hash(string value)
    {
        uint h = 2166136261;
        foreach (char c in value)
        {
            h ^= c;
            h = unchecked(h * 16777619);
        }

        return h.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}

public static class BeachProfileStore
{
    private static BeachProfileRepository repository;

    public static string Status => repository != null ? repository.Status : "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => repository = null;

    public static BeachProfile Load()
    {
        repository = new BeachProfileRepository(new BeachPlatformStorage());
        return repository.Load();
    }

    public static bool Save(BeachProfile profile) => repository != null && repository.Save(profile);
}
