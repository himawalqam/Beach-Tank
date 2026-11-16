using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class BeachSkyVfxValidation
{
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        int checks = 0;
        Action<bool, string> check = (ok, label) =>
        {
            if (!ok) throw new InvalidOperationException(label);
            checks++;
        };
        var existing = UnityEngine.Object.FindObjectsOfType<BeachVfx>(true);
        check(existing.Length == 0, "No active runtime pool in Edit Mode");
        var owner = new GameObject("Sky warning validation owner");
        try
        {
            BeachAttackWarning warning = null;
            Vector3 point = new Vector3(3, 0, 7);
            BeachAttackWarning.Show(ref warning, owner.transform, point, 2.5f);
            var original = warning;
            owner.transform.SetPositionAndRotation(Vector3.one * 20, Quaternion.Euler(0, 65, 0));
            owner.transform.localScale = Vector3.one * 2;
            typeof(BeachAttackWarning).GetMethod("LateUpdate", Hidden).Invoke(warning, null);
            check(
                Vector3.Distance(warning.transform.position, point + Vector3.up * 0.12f) < 0.001f,
                "Locked ground position survives owner movement"
            );
            check(Vector3.Distance(warning.transform.lossyScale, new Vector3(2.5f, 1, 2.5f)) < 0.001f, "World radius survives owner scale");
            var mesh = warning.GetComponent<MeshFxPlayer>();
            check(
                mesh.layers.Length == 3 && warning.GetComponentsInChildren<ParticleSystem>(true).Length == 0,
                "Warning has no column or particle overdraw"
            );
            foreach (float time in new[] { 0f, 0.2f, 1f, 1.9f, 3.9f })
            {
                mesh.Evaluate(time);
                var outer = mesh.layers.Single(l => l.renderer.name == "Outer");
                var block = new MaterialPropertyBlock();
                outer.renderer.GetPropertyBlock(block);
                check(
                    outer.renderer.enabled && block.GetFloat("_Alpha") >= 0.99f && outer.renderer.transform.localScale == Vector3.one,
                    "Outer boundary remains full size and visible throughout warning"
                );
            }

            warning.Hide();
            var fade = typeof(BeachAttackWarning).GetField("fade", Hidden);
            check(warning.gameObject.activeSelf && (float)fade.GetValue(warning) > 0f, "Cancel starts the warning fade");
            fade.SetValue(warning, 0f);
            typeof(BeachAttackWarning).GetMethod("Update", Hidden).Invoke(warning, null);
            check(!warning.gameObject.activeSelf, "Completed fade hides the warning");
            BeachAttackWarning.Show(ref warning, owner.transform, point, 1.5f);
            check(
                warning == original && warning.gameObject.activeSelf && Mathf.Abs(warning.transform.lossyScale.x - 1.5f) < 0.001f,
                "Owner warning reused with new radius"
            );
            foreach (var renderer in warning.GetComponentsInChildren<Renderer>())
            {
                check(
                    renderer.sharedMaterial.shader.isSupported && !ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader),
                    "Warning shader supported"
                );
            }

            var play = typeof(BeachVfx).GetMethod("PlayAt", Hidden);
            for (int i = 0; i < 12; i++)
            {
                check(
                    (bool)play.Invoke(null, new object[] { BeachVfx.Cue.ArtilleryBurst, new Vector3(i, 0, 0), Vector3.up, 10f }),
                    "Strike pool supports saturation"
                );
            }

            var effects = UnityEngine.Object.FindObjectsOfType<BeachVfx>(true);
            check(effects.Length == 6, "Six strike objects reused under saturation");
            check(effects.Any(e => e.transform.position.x == 11f), "Latest strike remains visible under saturation");
            foreach (var effect in effects)
            {
                var beam = effect.GetComponent<MeshFxPlayer>();
                check(!beam.loop && beam.replayDelay == 0 && beam.duration <= 0.5f, "Strike finite lifetime");
                beam.Evaluate(0.1f);
                var layer = beam.layers.Single(l => l.renderer.name == "Beam");
                Vector3 end = layer.renderer.transform.TransformPoint(Vector3.up * 4f);
                check(
                    Mathf.Abs(end.y) < 0.001f && Mathf.Abs(layer.renderer.transform.position.y - 6f) < 0.001f && Mathf.Abs(end.x - effect.transform.position.x) < 0.001f,
                    "Beam extends downward from six metres to locked ground"
                );
                foreach (var ps in effect.GetComponentsInChildren<ParticleSystem>())
                {
                    check(
                        !ps.main.loop && ps.main.maxParticles <= 10 && !ps.lights.enabled && !ps.collision.enabled,
                        "Strike particle budget"
                    );
                }

                foreach (var renderer in effect.GetComponentsInChildren<Renderer>())
                {
                    check(
                        renderer.sharedMaterial.shader.isSupported && !ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader),
                        "Strike shader supported"
                    );
                }

                typeof(BeachVfx).GetField("availableAt", Hidden).SetValue(effect, -1f);
                typeof(BeachVfx).GetMethod("Update", Hidden).Invoke(effect, null);
                check(!effect.gameObject.activeSelf, "Expired strike returns to pool");
            }

            check(
                (bool)play.Invoke(null, new object[] { BeachVfx.Cue.ArtilleryBurst, Vector3.zero, Vector3.up, 11f }),
                "Expired strike replays"
            );
            check(UnityEngine.Object.FindObjectsOfType<BeachVfx>(true).Length == 6, "Replay allocates no extra strike");
            return checks + " sky VFX checks passed in Edit Mode; gameplay damage and schedule unchanged.";
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(owner);
            foreach (var effect in UnityEngine.Object.FindObjectsOfType<BeachVfx>(true))
            {
                UnityEngine.Object.DestroyImmediate(effect.gameObject);
            }

            typeof(BeachVfx).GetMethod("ResetPool", Hidden).Invoke(null, null);
        }
    }
}
