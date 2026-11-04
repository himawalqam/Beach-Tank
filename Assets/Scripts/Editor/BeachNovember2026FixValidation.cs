using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 2026-11-04 三项修复的 EditMode 自检：金币禁用、蓄力 HUD、新枪前移补偿。
/// 不进入 PlayMode，结果写入 Docs/Testing/2026-11-04/validation.txt。
/// </summary>
public static class BeachNovember2026FixValidation
{
    private const string Report = "Docs/Testing/2026-11-04/validation.txt";
    private static readonly List<string> lines = new List<string>();
    private static int failures;

    [MenuItem("Beach/Validate/2026-11-04 Fixes")]
    public static string Run()
    {
        lines.Clear();
        failures = 0;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            throw new InvalidOperationException("Edit Mode required");
        }

        ValidateEconomy();
        ValidateChargeHud();
        ValidateCharacterOffsets();

        lines.Insert(0, failures == 0 ? "PASS 2026-11-04 fixes" : "FAIL " + failures + " checks");
        Directory.CreateDirectory("Docs/Testing/2026-11-04");
        File.WriteAllText(Report, string.Join("\n", lines) + "\n");
        Debug.Log(lines[0] + " -> " + Report);
        return string.Join("\n", lines);
    }

    private static void Check(bool value, string name)
    {
        lines.Add((value ? "PASS " : "FAIL ") + name);
        if (!value) failures++;
    }

    private static void ValidateEconomy()
    {
        int[] slots = { 1, 2, 3 };
        int[] prices = { 2, 4, 3 };
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = slots[i];
            Check(BeachWeaponCatalog.CoinCost(slot) == 0, "slot " + slot + " coin price is zero");
            Check(BeachWeaponCatalog.Cost(slot) == prices[i], "slot " + slot + " crystal price stays " + prices[i]);
            Check(BeachWeaponCatalog.IsCrystalOnly(slot), "slot " + slot + " flagged crystal-only");

            var wallet = new BeachProgress(coins: 99999, crystals: 99);
            Check(!wallet.BuyWeapon(slot, true), "slot " + slot + " coin purchase rejected");
            Check(wallet.Coins == 99999 && !wallet.OwnsWeapon(slot), "slot " + slot + " no coins spent and still locked");
            Check(wallet.BuyWeapon(slot, false), "slot " + slot + " crystal purchase accepted");
            Check(wallet.Crystals == 99 - prices[i], "slot " + slot + " exactly " + prices[i] + " crystals charged");
        }

        Check(!BeachWeaponCatalog.IsCrystalOnly(0) && !BeachWeaponCatalog.IsCrystalOnly(4)
            && !BeachWeaponCatalog.IsCrystalOnly(5), "preserved weapons keep existing rules");
        Check(BeachWeaponCatalog.Cost(4) == 3, "electric weapon still costs 3 crystals");
    }

    private static void ValidateChargeHud()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        Check(typeof(CombatHUD).GetField("chargeFill", flags) != null, "CombatHUD owns a dedicated chargeFill");
        Check(typeof(CombatHUD).GetMethod("EnsureChargeRing", flags) != null, "screen-centre charge ring builder exists");
        Check(typeof(CombatHUD).GetMethod("UpdateChargeVisuals", flags) != null, "charge and reload visuals are separated");
        foreach (string path in new[] { "Assets/Scenes/SampleScene.unity", "Assets/Scenes/KingdomBattle.unity" })
        {
            string text = File.ReadAllText(path);
            Check(text.Contains("m_Name: CombatHUD") && text.Contains("reloadFill:"),
                Path.GetFileName(path) + " keeps CombatHUD and reload ring binding");
        }
    }

    private static void ValidateCharacterOffsets()
    {
        const string folder = "Assets/Gameplay/UserCharacters";
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var pose = prefab != null ? prefab.GetComponent<PlayerWeaponPose>() : null;
            if (pose == null) continue;
            var data = new SerializedObject(pose);
            float pulse = data.FindProperty("pulseForwardOffset").floatValue;
            float sticky = data.FindProperty("stickyForwardOffset").floatValue;
            bool excluded = path.IndexOf("elle", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("tactical", StringComparison.OrdinalIgnoreCase) >= 0;
            Check(excluded ? pulse == 0f && sticky == 0f : pulse > 0f && sticky > 0f,
                Path.GetFileName(path) + " pulse=" + pulse.ToString("F3") + " sticky=" + sticky.ToString("F3"));
            count++;
        }
        Check(count >= 10, "compatible character coverage = " + count);
    }
}
