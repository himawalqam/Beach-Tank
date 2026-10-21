using System;
using UnityEditor;
using UnityEngine;

public static class BeachSemanticVfxSetup
{
    private const string Folder = "Assets/Resources/BeachCombat";

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            AssetDatabase.CreateFolder("Assets/Resources", "BeachCombat");
        }

        foreach (var cue in new[] {
            BeachVfx.Cue.PowderBlast,
            BeachVfx.Cue.GroundSlam,
            BeachVfx.Cue.ArtilleryBurst,
            BeachVfx.Cue.FishBlast
        })
        {
            var root = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/BeachAnime/Blast.prefab"));
            root.name = cue.ToString();
            try
            {
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>())
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    bool dust = ps.name.Contains("Dust");
                    bool fire = ps.name.Contains("Fire");
                    bool ring = ps.name.Contains("ring");
                    int count = dust ? 8 : fire ? 5 : ring ? 1 : ps.name.Contains("Core") ? 1 : 10;
                    var main = ps.main;
                    main.maxParticles = count;
                    main.duration = dust ? 1.1f : 0.5f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(dust ? 0.7f : 0.15f, dust ? 1.1f : 0.55f);
                    main.startSpeed = cue == BeachVfx.Cue.ArtilleryBurst ? new ParticleSystem.MinMaxCurve(4f, 8f) : new ParticleSystem.MinMaxCurve(0.5f, 3.5f);
                    main.startSize = new ParticleSystem.MinMaxCurve(dust ? 0.6f : ring ? 2.5f : 0.12f, dust ? 1.2f : ring ? 3f : fire ? 1.2f : 0.45f);
                    main.startColor = cue == BeachVfx.Cue.GroundSlam ? new Color(0.7f, 0.6f, 0.4f, 0.7f) : cue == BeachVfx.Cue.FishBlast ? new Color(1f, 0.25f, 0.13f) : cue == BeachVfx.Cue.ArtilleryBurst ? new Color(1f, 0.85f, 0.55f) : new Color(1f, 0.55f, 0.12f);
                    var emission = ps.emission;
                    emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
                    if (cue == BeachVfx.Cue.GroundSlam && fire)
                    {
                        ps.gameObject.SetActive(false);
                    }

                    var shape = ps.shape;
                    if (cue == BeachVfx.Cue.ArtilleryBurst)
                    {
                        shape.shapeType = ParticleSystemShapeType.Cone;
                        shape.angle = 15f;
                        shape.radius = 0.15f;
                    }

                    if (cue == BeachVfx.Cue.GroundSlam && dust)
                    {
                        shape.shapeType = ParticleSystemShapeType.Circle;
                        shape.radius = 2.5f;
                    }
                }

                PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + cue + ".prefab");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        BeachSkyVfxSetup.Install();
        AssetDatabase.SaveAssets();
        return Validate();
    }

    public static string Validate()
    {
        int effects = 0;
        int particles = 0;
        foreach (var cue in new[] {
            BeachVfx.Cue.PowderBlast,
            BeachVfx.Cue.GroundSlam,
            BeachVfx.Cue.ArtilleryBurst,
            BeachVfx.Cue.FishBlast
        })
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + cue + ".prefab");
            if (asset == null) throw new InvalidOperationException("Missing effect " + cue);
            effects++;
            var mesh = asset.GetComponent<MeshFxPlayer>();
            if (mesh != null && (mesh.loop || mesh.duration > 0.5f)) throw new InvalidOperationException("Unbounded mesh effect " + cue);
            foreach (var ps in asset.GetComponentsInChildren<ParticleSystem>())
            {
                if (ps.main.loop || ps.main.maxParticles > 10 || ps.main.startLifetime.constantMax > 1.11f || ps.collision.enabled || ps.lights.enabled)
                {
                    throw new InvalidOperationException("Effect exceeds particle budget " + ps.name);
                }

                var material = ps.GetComponent<ParticleSystemRenderer>().sharedMaterial;
                if (material == null || material.shader == null || !(material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap") != null || material.HasProperty("_MainTex") && material.GetTexture("_MainTex") != null))
                {
                    throw new InvalidOperationException("Missing particle material");
                }

                particles += ps.main.maxParticles;
            }
        }

        return effects + " separate combat effects; " + particles + " maximum particles across one of each. Pool caps: bursts " + BeachVfx.PoolLimit + ", links 12, shockwaves 8; shared materials, no particle lights/collisions.";
    }
}
