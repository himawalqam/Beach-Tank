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
        ValidateStickyGunGeometry();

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

    /// <summary>
    /// 2026-11-04 追加：潮汐黏爆炮（slot 2）枪托过长导致穿模。
    /// 根因是枪托相对右手握持点后移 0.386m（折跃脉冲枪仅 0.22m），枪身几何需前移 0.166m，
    /// 使枪托后移量收敛到与 slot 1 一致，左手握把同步向枪口方向推 0.08m。
    /// </summary>
    private static void ValidateStickyGunGeometry()
    {
        const string slot2Path = "Assets/Gameplay/Weapons/CoastalDemo/CoralShotgun.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(slot2Path);
        Check(prefab != null, "slot 2 sticky gun prefab exists");

        if (prefab == null) return;

        var model = prefab.transform.Find("Model");
        var grip = prefab.transform.Find("LeftHandGrip");
        var muzzle = prefab.transform.Find("Muzzle");
        var contact = prefab.transform.Find("RightHandContact");
        Check(model != null && grip != null && muzzle != null && contact != null, "slot 2 pose markers present");

        if (model == null || grip == null || muzzle == null || contact == null) return;

        var mesh = model.GetComponentInChildren<MeshFilter>().sharedMesh;
        float tail = model.localPosition.z + mesh.bounds.min.z * model.localScale.z;
        float tailReach = contact.localPosition.z - tail; // 枪托相对右手握持点的后移量

        // 平移枪身后，枪托后移量应从 0.386 收敛到 ≈0.22（与 slot 1 一致）
        Check(Mathf.Abs(tailReach - 0.22f) < 0.03f,
            "slot 2 tail reach " + tailReach.ToString("F3") + " m (expect ~0.22)");
        // 左手握把已向枪口方向推 0.08m（z 从 0.08 -> 0.16）
        Check(Mathf.Abs(grip.localPosition.z - 0.16f) < 0.01f,
            "slot 2 left grip z " + grip.localPosition.z.ToString("F3") + " (expect ~0.16)");
        // 枪口标记保持不动，射程视觉起点不受平移影响
        Check(Mathf.Abs(muzzle.localPosition.z - 0.209f) < 0.02f,
            "slot 2 muzzle z " + muzzle.localPosition.z.ToString("F3") + " (expect ~0.209)");
        // 右手握持点保持 -0.14 不变（右手仍是锚点）
        Check(Mathf.Abs(contact.localPosition.z + 0.14f) < 0.01f,
            "slot 2 right hand contact z " + contact.localPosition.z.ToString("F3") + " (expect -0.14)");
    }
}
