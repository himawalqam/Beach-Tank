using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CombatPresentationProbe
{
public static string Run()
{
var report = new List<string>();
int passed = 0;
int failed = 0;
Action<bool, string> check = (ok, title) =>
{
    if (ok) passed++; else failed++;
    report.Add((ok ? "PASS " : "FAIL ") + title);
};
const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
var owner = new GameObject("Combat presentation probe owner");
var roots = new List<GameObject>();
try
{
    BeachAttackWarning warning = null;
    Vector3 point = new Vector3(9000f, 0f, 9000f);
    BeachAttackWarning.Show(ref warning, owner.transform, point, 3.5f, false);
    var boundary = (LineRenderer)typeof(BeachAttackWarning).GetField("boundary", Hidden).GetValue(warning);
    check(boundary.useWorldSpace, "Danger edge uses stable world width");
    check(Vector3.Distance(boundary.GetPosition(0), boundary.GetPosition(boundary.positionCount - 1)) < 0.001f, "Tracking warns of the complete circular footprint");
    owner.transform.SetPositionAndRotation(Vector3.one * 100f, Quaternion.Euler(0f, 71f, 0f));
    owner.transform.localScale = Vector3.one * 2f;
    typeof(BeachAttackWarning).GetMethod("LateUpdate", Hidden).Invoke(warning, null);
    var center = point + Vector3.up * 0.12f;
    check(Vector3.Distance(warning.transform.position, center) < 0.001f && Mathf.Abs(warning.transform.lossyScale.x - 3.5f) < 0.001f, "Owner motion and scale preserve the locked world footprint");
    if (boundary.useWorldSpace)
    {
        check(Mathf.Abs(new Vector2(boundary.GetPosition(0).x - center.x, boundary.GetPosition(0).z - center.z).magnitude - 3.5f) < 0.001f, "Visible perimeter equals the 3.5 metre hit radius");
    }

    BeachAttackWarning.Show(ref warning, owner.transform, point, 2.2f, true);
    check(boundary.enabled && boundary.startColor.r > boundary.startColor.g, "Locked artillery and boss landing footprints stay visibly dangerous");
    var second = warning;
    warning.Hide();
    BeachAttackWarning.Show(ref warning, owner.transform, point, 2.5f, false);
    check(second == warning && warning.gameObject.activeSelf, "A cancelled warning reuses its owner object");

    var skill = BeachSkillVisual.Create("Probe skill", null, point, new Color(0.2f, 0.8f, 1f, 0.65f), 2f);
    roots.Add(skill.gameObject);
    skill.Ring("Spinning vertical field", 1.2f, 1f, new Color(0.3f, 0.9f, 1f, 0.8f), true, true);
    var shape = skill.Shape("Tilted shard", PrimitiveType.Cube, Vector3.up, Vector3.one * 0.1f, true);
    shape.transform.localRotation = Quaternion.Euler(27f, 0f, 18f);
    float born = (float)typeof(BeachSkillVisual).GetField("born", Hidden).GetValue(skill);
    skill.Advance(born + 0.4f);
    var ring = skill.GetComponentsInChildren<LineRenderer>().Single();
    check(ring.widthCurve.keys.Length > 4, "Rotating skill coils have visible gaps and tapered arc tips");
    check(Mathf.Abs(Vector3.Dot(shape.transform.up, Vector3.up)) < 0.99f, "Visual spin preserves the authored shard tilt");
    var normalAlphas = skill.GetComponentsInChildren<Renderer>().Select(r => r.sharedMaterial.GetColor("_Tint").a).ToArray();
    skill.Advance(born + 1.99f);
    var fadeAlphas = skill.GetComponentsInChildren<Renderer>().Select(r => r.sharedMaterial.GetColor("_Tint").a).ToArray();
    check(fadeAlphas.Zip(normalAlphas, (a, b) => a < b * 0.2f).All(v => v), "Every skill layer fades before expiry");
    check(!skill.Advance(born + 2f) && !skill.gameObject.activeSelf, "Skill visual does not outlive its gameplay duration");

    var beamShow = typeof(BeachCombatBeam).GetMethod("ShowAt", Hidden);
    beamShow.Invoke(null, new object[] { point + Vector3.up, point + Vector3.up + Vector3.forward * 5f, Color.cyan, true, 10f });
    var beams = (IList)typeof(BeachCombatBeam).GetField("pool", Hidden).GetValue(null);
    var beam = (BeachCombatBeam)beams[beams.Count - 1];
    roots.Add(beam.gameObject);
    var beamLines = beam.GetComponentsInChildren<LineRenderer>();
    check(beamLines.Length == 2, "Electric arc has a bounded bright core and soft mantle");
    var primary = (LineRenderer)typeof(BeachCombatBeam).GetField("line", Hidden).GetValue(beam);
    check(Vector3.Distance(primary.GetPosition(0), point + Vector3.up) < 0.001f && Vector3.Distance(primary.GetPosition(primary.positionCount - 1), point + Vector3.up + Vector3.forward * 5f) < 0.001f, "Arc branches never move the gameplay endpoints");

    var activate = typeof(BeachVfx).GetMethod("Activate", Hidden);
    foreach (var cue in new[] { BeachVfx.Cue.BossClaw, BeachVfx.Cue.BossGust, BeachVfx.Cue.BossRoar, BeachVfx.Cue.BossRain })
    {
        check((bool)activate.Invoke(null, new object[] { cue, point, Vector3.forward, 10f, 1f, owner.transform, true }), cue + " activates through the actual pooled feedback entry");
        var pool = (IList)typeof(BeachVfx).GetField("pool", Hidden).GetValue(null);
        var fx = pool.Cast<BeachVfx>().Last(v => (BeachVfx.Cue)typeof(BeachVfx).GetField("kind", Hidden).GetValue(v) == cue);
        roots.Add(fx.gameObject);
        var accents = fx.GetComponentsInChildren<LineRenderer>();
        check(accents.Length > 0 && accents.Length <= 3 && accents.Sum(v => v.positionCount) <= 120, cue + " has a sparse cue-specific silhouette");
        check(fx.GetComponentsInChildren<ParticleSystem>().All(p => p.main.maxParticles <= 64 && !p.lights.enabled && !p.collision.enabled), cue + " preserves bounded particles without lights or collisions");
        if (cue == BeachVfx.Cue.BossGust)
        {
            check(accents.SelectMany(v => Enumerable.Range(0, v.positionCount).Select(i => v.GetPosition(i))).All(v => Mathf.Abs(v.x) <= 3.5f), "Gust accents remain confined to one side of the five metre safe lane");
        }
    }

    check((bool)activate.Invoke(null, new object[] { BeachVfx.Cue.ArtilleryBurst, point, Vector3.up, 10f, 1f, owner.transform, false }), "Actual artillery impact activates");
    var artilleryPool = (IList)typeof(BeachVfx).GetField("pool", Hidden).GetValue(null);
    var artillery = artilleryPool.Cast<BeachVfx>().Last(v => (BeachVfx.Cue)typeof(BeachVfx).GetField("kind", Hidden).GetValue(v) == BeachVfx.Cue.ArtilleryBurst);
    roots.Add(artillery.gameObject);
    typeof(BeachVfx).GetMethod("DrawAccents", Hidden).Invoke(artillery, new object[] { 10.36f });
    var artilleryLines = artillery.GetComponentsInChildren<LineRenderer>();
    check(artilleryLines.Length == 2 && artilleryLines.SelectMany(v => Enumerable.Range(0, v.positionCount).Select(i => new Vector2(v.GetPosition(i).x, v.GetPosition(i).z).magnitude + v.widthMultiplier * 0.5f)).All(v => v <= 1.6f), "Artillery ground accent stays inside the legacy 1.6 metre barrage footprint");

    BeachVfx.StopBoss(owner.transform);
    check(roots.Where(v => v != null && v.GetComponent<BeachVfx>() != null).All(v => !v.activeSelf), "Boss cancellation clears all pooled accent layers");
}
finally
{
    Object.DestroyImmediate(owner);
    foreach (var root in roots)
    {
        if (root != null) Object.DestroyImmediate(root);
    }
}
return "passed=" + passed + " failed=" + failed + "\n" + string.Join("\n", report);
}
}
