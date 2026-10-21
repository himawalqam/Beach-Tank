using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Selective derivatives; the user's imported originals stay intact.
/// </summary>
public static class BeachSkyVfxSetup
{
    private const string Source = "Assets/Free3DVFXSamplerVol2/Prefabs/";
    private const string Folder = "Assets/Resources/BeachCombat/";

    public static string Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit Mode required");
        var warning = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Source + "MagicCircle.prefab"));
        var strike = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Source + "LaserBeam.prefab"));
        try
        {
            warning.name = "SkyWarning";
            var fx = warning.GetComponent<MeshFxPlayer>();
            fx.layers = fx.layers.Where(l => l.renderer.name != "Column").ToArray();
            UnityEngine.Object.DestroyImmediate(warning.transform.Find("Column").gameObject);
            UnityEngine.Object.DestroyImmediate(warning.transform.Find("Motes").gameObject);
            fx.loop = true;
            fx.playOnEnable = false;
            fx.replayDelay = 0f;
            foreach (var layer in fx.layers)
            {
                layer.start = 0f;
                layer.duration = 2f;
                layer.scale = AnimationCurve.Constant(0, 1, 1);
                layer.alpha = AnimationCurve.Constant(0, 1, layer.renderer.name == "Outer" ? 1f : layer.renderer.name == "Inner" ? 0.2f : 0.8f);
                layer.progress = AnimationCurve.Constant(0, 1, 0);
                var path = Folder + "SkyWarning_" + layer.renderer.name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(layer.renderer.sharedMaterial);
                    AssetDatabase.CreateAsset(material, path);
                }

                material.SetColor("_Color", new Color(1f, 0.22f, 0.025f, 1f));
                material.SetFloat("_Boost", 1.3f);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                layer.renderer.sharedMaterial = material;
                EditorUtility.SetDirty(material);
            }

            foreach (var renderer in warning.GetComponentsInChildren<Renderer>())
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            fx.Evaluate(0f);
            PrefabUtility.SaveAsPrefabAsset(warning, Folder + "SkyWarning.prefab");
            strike.name = "ArtilleryBurst";
            var beam = strike.GetComponent<MeshFxPlayer>();
            beam.loop = false;
            beam.playOnEnable = false;
            beam.replayDelay = 0f;
            beam.duration = 0.45f;
            foreach (var layer in beam.layers)
            {
                bool shaft = layer.renderer.name != "Hit";
                layer.renderer.transform.localPosition = shaft ? Vector3.up * 6f : Vector3.up * 0.15f;
                layer.baseRotation = shaft ? Quaternion.Euler(0f, 0f, 180f) : Quaternion.identity;
                layer.scaleAxes = shaft ? new Vector3(2f, 1.5f, 2f) : Vector3.one * 2.4f;
                layer.start = 0f;
                layer.duration = 0.45f;
                layer.scale = AnimationCurve.Constant(0, 1, 1);
                layer.alpha = new AnimationCurve(new Keyframe(0, 1), new Keyframe(0.45f, 1), new Keyframe(1, 0));
                layer.progress = new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.6f, 0), new Keyframe(1, 0.95f));
                layer.scrollSpeed = new Vector4(0, -6f, 0.2f, 0.1f);
                var path = Folder + "SkyStrike_" + layer.renderer.name + ".mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(layer.renderer.sharedMaterial);
                    AssetDatabase.CreateAsset(material, path);
                }

                material.SetColor("_Color", new Color(1f, 0.12f, 0.025f, 1f));
                material.SetColor("_EdgeColor", new Color(1f, 0.5f, 0.04f, 1f));
                material.SetFloat("_Boost", layer.renderer.name == "Beam" ? 1.5f : 2.5f);
                material.SetFloat("_DstBlend", layer.renderer.name == "Beam" ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.One);
                layer.renderer.sharedMaterial = material;
                EditorUtility.SetDirty(material);
            }

            var sparks = strike.GetComponentInChildren<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            sparks.transform.localPosition = Vector3.up * 0.15f;
            var main = sparks.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.45f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);
            main.maxParticles = 10;
            var emission = sparks.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, 10) });
            var shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 55f;
            shape.radius = 0.15f;
            sparks.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            foreach (var renderer in strike.GetComponentsInChildren<Renderer>())
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }

            beam.Evaluate(0f);
            PrefabUtility.SaveAsPrefabAsset(strike, Folder + "ArtilleryBurst.prefab");
            AssetDatabase.SaveAssets();
            return "Installed ground glyph telegraph and 6m downward beam (.45s / 10 sparks). Originals preserved.";
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(warning);
            UnityEngine.Object.DestroyImmediate(strike);
        }
    }
}
