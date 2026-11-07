using System;
using UnityEditor;
using UnityEngine;

public static class BeachCombatFeedbackValidation
{
    [MenuItem("Beach/Validation/Combat Hit Feedback")]
    public static void Run()
    {
        RunRules();
        RunHealth();
        var shader = Resources.Load<Shader>("BeachCombat/CorpseDissolve");
        Check(shader != null && shader.isSupported && !ShaderUtil.ShaderHasError(shader), "The URP corpse shader is available");
        Debug.Log("Combat hit feedback validation passed.");
    }

    public static void RunRules()
    {
        var combo = new BeachHitCombo();
        var other = new BeachHitCombo();
        for (int i = 1; i <= 12; i++)
        {
            bool upgraded = combo.Record(i, i * 0.1f, 0.7f, new Vector3Int(3, 6, 10));
            Check(upgraded == (i == 3 || i == 6 || i == 10), "Upgrade fires once per threshold");
        }
        Check(combo.Level == 4 && combo.Count == 10, "Combo saturates at the final tier");
        Check(!combo.Record(12, 1.25f, 0.7f, new Vector3Int(3, 6, 10)), "A second pellet cannot upgrade the combo");
        Check(!other.Record(12, 1.25f, 0.7f, new Vector3Int(3, 6, 10)) && other.Count == 1, "Another enemy tracks independently");
        combo.Record(13, 2f, 0.7f, new Vector3Int(3, 6, 10));
        Check(combo.Count == 1 && combo.Level == 1, "Window expiration resets the streak");
        combo.Clear();
        Check(combo.Count == 0 && combo.Level == 0, "Recycled enemies have no streak");
        Check(BeachCombatImpact.Explosion(Vector3.zero, Vector3.one, Vector3.right * 3f, 1)
            .HorizontalDirection(Vector3.back) == Vector3.right, "Explosion sends its victim away from the blast");
        var reflected = new BeachCombatImpact(Vector3.zero, Vector3.up, new Vector3(-3f, 2f, 0f), BeachImpactKind.Bullet, 0f, 1f, 2);
        Check(reflected.HorizontalDirection(Vector3.forward) == Vector3.left, "Horizontal push follows the incoming shot, including ricochets");
        other.Expire(2.01f, 0.7f);
        Check(other.Level == 0, "A quiet enemy expires before the next shot");
    }

    private static void RunHealth()
    {
        var target = new GameObject("Combat Feedback Validation");
        target.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            var hp = target.AddComponent<Health>();
            hp.ResetHealth();
            int deaths = 0;
            bool sawCritical = false;
            Vector3 fatalDirection = Vector3.zero;
            var impact = new BeachCombatImpact(Vector3.up, Vector3.left, Vector3.right, BeachImpactKind.Heavy, 0.45f, 1f, 3, true);
            hp.OnDeath += () => { deaths++; fatalDirection = hp.ActiveImpact.Direction; };
            Action<Health, float> read = (damaged, loss) =>
            {
                if (damaged == hp && loss > 0f) sawCritical = damaged.ActiveImpact.Critical;
            };
            Health.DamageApplied += read;
            try
            {
                hp.SetStageSafe(true);
                Check(hp.TakeDamage(20f, impact) == 0f && !sawCritical, "Protected hits do not confirm damage");
                hp.SetStageSafe(false);
                Check(hp.TakeDamage(20f, impact) == 20f && sawCritical, "Actual damage reports its critical context");
                Check(hp.TakeDamage(1000f, impact) == 80f && deaths == 1 && fatalDirection == Vector3.right, "Death gets the real impact direction exactly once");
                Check(hp.TakeDamage(20f, impact) == 0f && deaths == 1 && !hp.ActiveImpact.Present, "Corpse damage cannot replay feedback");
                hp.ResetHealth();
                hp.TakeDamage(1f);
                Check(!sawCritical && !hp.IsDead, "Reset and plain damage cannot inherit the previous impact");
            }
            finally { Health.DamageApplied -= read; }
        }
        finally { UnityEngine.Object.DestroyImmediate(target); }
    }

    private static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }
}
