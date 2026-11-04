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
            // IK 前移已移除：pulse/sticky 必须全部归零，穿模补偿改由枪模型几何承担。
            // 保留字段仅为兼容已有 prefab 序列化，不再被 OnAnimatorIK 读取。
            float pulse = data.FindProperty("pulseForwardOffset").floatValue;
            float sticky = data.FindProperty("stickyForwardOffset").floatValue;
            Check(pulse == 0f && sticky == 0f,
                Path.GetFileName(path) + " IK forward offsets zeroed (pulse=" + pulse.ToString("F3") + " sticky=" + sticky.ToString("F3") + ")");
            count++;
        }
        Check(count >= 10, "compatible character coverage = " + count);
    }

    /// <summary>
    /// 2026-11-04 修复：潮汐黏爆炮(slot2)/折跃脉冲枪(slot1) 穿模。
    /// 第一轮按角色在 IK 右手目标上叠加前移，但前移沿 transform.forward 施加、
    /// 位于以 chest 为中心的瞄准旋转之前，导致转动摄像头时枪随视角漂移并在大角度重新插回躯干。
    /// 本轮移除 IK 前移（位移权威唯一），穿模补偿全部改由枪模型几何承担：
    /// slot2 Model.z 0.076（前移0.216m）、slot1 Model.z -0.08（前移0.06m），
    /// LeftHandGrip 同步前移保持左手握在枪身中段。Muzzle/RightHandContact 不动。
    /// </summary>
    private static void ValidateStickyGunGeometry()
    {
        // slot 2 潮汐黏爆炮
        const string slot2Path = "Assets/Gameplay/Weapons/CoastalDemo/CoralShotgun.prefab";
        var prefab2 = AssetDatabase.LoadAssetAtPath<GameObject>(slot2Path);
        Check(prefab2 != null, "slot 2 sticky gun prefab exists");
        if (prefab2 != null)
        {
            var model = prefab2.transform.Find("Model");
            var grip = prefab2.transform.Find("LeftHandGrip");
            var muzzle = prefab2.transform.Find("Muzzle");
            var contact = prefab2.transform.Find("RightHandContact");
            Check(model != null && grip != null && muzzle != null && contact != null, "slot 2 pose markers present");
            if (model != null && grip != null && muzzle != null && contact != null)
            {
                Check(Mathf.Abs(model.localPosition.z - 0.076f) < 0.005f,
                    "slot 2 Model z " + model.localPosition.z.ToString("F3") + " (expect ~0.076)");
                Check(Mathf.Abs(grip.localPosition.z - 0.16f) < 0.01f,
                    "slot 2 left grip z " + grip.localPosition.z.ToString("F3") + " (expect ~0.16)");
                Check(Mathf.Abs(muzzle.localPosition.z - 0.209f) < 0.02f,
                    "slot 2 muzzle z " + muzzle.localPosition.z.ToString("F3") + " (expect ~0.209, unchanged)");
                Check(Mathf.Abs(contact.localPosition.z + 0.14f) < 0.01f,
                    "slot 2 right hand contact z " + contact.localPosition.z.ToString("F3") + " (expect -0.14, unchanged)");
            }
        }

        // slot 1 折跃脉冲枪
        string slot1Path = BeachEditorAssets.WeaponModelPath(1);
        var prefab1 = AssetDatabase.LoadAssetAtPath<GameObject>(slot1Path);
        Check(prefab1 != null, "slot 1 pulse gun prefab exists");
        if (prefab1 != null)
        {
            var model = prefab1.transform.Find("Model");
            var grip = prefab1.transform.Find("LeftHandGrip");
            var muzzle = prefab1.transform.Find("Muzzle");
            var contact = prefab1.transform.Find("RightHandContact");
            Check(model != null && grip != null && muzzle != null && contact != null, "slot 1 pose markers present");
            if (model != null && grip != null && muzzle != null && contact != null)
            {
                Check(Mathf.Abs(model.localPosition.z + 0.08f) < 0.005f,
                    "slot 1 Model z " + model.localPosition.z.ToString("F3") + " (expect ~-0.08)");
                Check(Mathf.Abs(grip.localPosition.z - 0.10f) < 0.01f,
                    "slot 1 left grip z " + grip.localPosition.z.ToString("F3") + " (expect ~0.10)");
                Check(Mathf.Abs(muzzle.localPosition.z - 0.31f) < 0.02f,
                    "slot 1 muzzle z " + muzzle.localPosition.z.ToString("F3") + " (expect ~0.31, unchanged)");
                Check(Mathf.Abs(contact.localPosition.z + 0.14f) < 0.01f,
                    "slot 1 right hand contact z " + contact.localPosition.z.ToString("F3") + " (expect -0.14, unchanged)");
            }
        }

        // 位移权威唯一：IK 前移已移除，穿模补偿只由枪模型几何承担。
        // pulse/sticky 字段保留仅为兼容 prefab 序列化，必须全部归零（见 ValidateCharacterOffsets）。
    }
}
