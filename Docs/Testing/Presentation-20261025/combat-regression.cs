using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class PresentationCombatRegression
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    public static string Run()
    {
        var report = new List<string>();
        foreach (var test in new[] { typeof(HitscanValidation), typeof(BeachWeaponGameplayValidation), typeof(BeachShopValidation), typeof(BeachEconomyValidation) })
        {
            try
            {
                string result = BeachValidationStorageScope.Run(() => (string)test.GetMethod("Run").Invoke(null, null));
                report.Add("PASS " + test.Name + ": " + result);
            }
            catch (Exception e)
            {
                while (e.InnerException != null) e = e.InnerException;
                report.Add("FAIL " + test.Name + ": " + e.Message);
            }
        }
        int checks = 0;
        var previousRandom = UnityEngine.Random.state;
        var existing = UnityEngine.Object.FindObjectsOfType<BeachVfx>(true);
        var owner = new GameObject("Isolated pool regression owner");
        try
        {
            Action<bool, string> check = (ok, title) => { checks++; if (!ok) throw new Exception(title); };
            typeof(BeachVfx).GetMethod("WarmPool", Hidden).Invoke(null, null);
            var pool = (IList)typeof(BeachVfx).GetField("pool", Hidden).GetValue(null);
            check(pool.Count == BeachVfx.PoolLimit && pool.Count == 73, "73 pooled instances after prewarm");
            var activate = typeof(BeachVfx).GetMethod("Activate", Hidden);
            foreach (BeachVfx.Cue cue in Enum.GetValues(typeof(BeachVfx.Cue)))
            {
                check((bool)activate.Invoke(null, new object[] { cue, Vector3.zero, Vector3.forward, 100f, 1f, owner.transform, cue >= BeachVfx.Cue.BossClaw }), "Every production cue activates: " + cue);
            }
            for (int i = 0; i < 100; i++) activate.Invoke(null, new object[] { BeachVfx.Cue.BossRain, Vector3.zero, Vector3.forward, 100f, 1f, owner.transform, true });
            check(pool.Count == BeachVfx.PoolLimit, "No allocations beyond shared cap under saturated rain");
            check(pool.Cast<BeachVfx>().Count(p => p.gameObject.activeSelf && p.name.Contains("BossRain")) <= 4, "Rain capacity remains four");
            BeachVfx.StopBoss(owner.transform);
            check(pool.Cast<BeachVfx>().All(p => !p.gameObject.activeSelf), "Owner cancellation clears all cues");
            var shader = Shader.Find("Beach/Skill Hologram");
            check(shader != null && shader.isSupported, "Skill shader is supported in Editor");
            check(!ShaderUtil.GetShaderMessages(shader).Any(m => m.severity.ToString() == "Error"), "Skill shader has no compiler errors");
            report.Add("PASS Effect lifecycle and shader: " + checks + " checks");
        }
        catch (Exception e) { report.Add("FAIL Effect lifecycle: " + e); }
        finally
        {
            BeachVfx.StopBoss(owner.transform);
            foreach (var fx in UnityEngine.Object.FindObjectsOfType<BeachVfx>(true)) if (!existing.Contains(fx)) UnityEngine.Object.DestroyImmediate(fx.gameObject);
            UnityEngine.Object.DestroyImmediate(owner);
            UnityEngine.Random.state = previousRandom;
        }
        File.WriteAllLines("Docs/Testing/Presentation-20261025/combat-regression.txt", report);
        return string.Join("\n", report);
    }
}
