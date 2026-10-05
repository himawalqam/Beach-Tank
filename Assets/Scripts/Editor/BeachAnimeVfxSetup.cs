using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Layered particle art from Kenney's CC0 masks, bounded for mobile rendering.</summary>
public static class BeachAnimeVfxSetup
{
    private const string Root="Assets/Resources/BeachAnime/";
    public static string Install()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Edit Mode only");
        System.IO.Directory.CreateDirectory(Root);
        var warning=new Material(Shader.Find("Universal Render Pipeline/Unlit"));warning.SetColor("_BaseColor",new Color(1,.35f,.055f));BeachOverhaulSetup.Persist(warning,Root+"Warning.mat");
        foreach(BeachVfx.Cue cue in Enum.GetValues(typeof(BeachVfx.Cue)))
        {
            if((int)cue>=5)continue; // Combat-specific effects are authored by BeachSemanticVfxSetup.
            var go=new GameObject(cue.ToString());
            if(cue==BeachVfx.Cue.Muzzle)
            {
                Layer(go,"White flash","muzzle_01",1,.075f,.55f,0,new Color(1,.89f,.55f),true);
                var spark=Layer(go,"Hot streaks","spark_05",6,.16f,.09f,6,new Color(1,.61f,.2f),true);Streak(spark,3f);
            }
            else if(cue==BeachVfx.Cue.Impact)
            {
                Layer(go,"Contact flare","flare_01",1,.14f,.6f,0,new Color(1,.83f,.53f),true);
                var spark=Layer(go,"Ricochet","spark_05",9,.36f,.07f,5,new Color(1,.68f,.34f),true);Streak(spark,4f);
                Layer(go,"Surface dust","smoke_04",4,.5f,.34f,1,new Color(.72f,.62f,.48f,.5f),false);
                ConfigureImpact(go);
            }
            else if(cue==BeachVfx.Cue.Blast)
            {
                Layer(go,"Core flash","flare_01",1,.13f,4,0,new Color(1,.95f,.75f),true);
                Layer(go,"Fire petals","fire_01",7,.43f,1.8f,3,new Color(1,.59f,.17f),true);
                Layer(go,"Dust bloom","smoke_04",12,2.4f,1.2f,2,new Color(.42f,.34f,.29f,.85f),false);
                var spark=Layer(go,"Flying embers","spark_05",16,.9f,.14f,8,new Color(1,.53f,.09f),true);Streak(spark,5f);
                Layer(go,"Shock ring","circle_03",1,.38f,4f,0,new Color(1,.77f,.4f,.45f),true);
            }
            else if(cue==BeachVfx.Cue.Water)
            {
                Layer(go,"Water droplets","circle_05",18,.65f,.12f,3,new Color(.62f,.90f,1,.8f),false);
                Layer(go,"Foam","smoke_02",5,.9f,.5f,1,new Color(.9f,.98f,1,.7f),false);
                Layer(go,"Ripple","circle_03",1,.8f,1.4f,0,new Color(.65f,.92f,1,.55f),true);
            }
            else
            {
                Layer(go,"Pickup shimmer","star_04",8,.8f,.16f,1,new Color(.3f,1,.74f),true);
                Layer(go,"Pickup ring","circle_03",1,.6f,1.1f,0,new Color(.4f,1,.84f,.6f),true);
                Layer(go,"Pickup core","light_01",1,.28f,.65f,0,new Color(.65f,1,.85f),true);
            }
            PrefabUtility.SaveAsPrefabAsset(go,Root+cue+".prefab");UnityEngine.Object.DestroyImmediate(go);
        }
        AssetDatabase.SaveAssets();return "Five differentiated, layered CC0 effects; 36 pooled bursts maximum; no dynamic lights or physics particles.";
    }
    private static ParticleSystem Layer(GameObject parent,string name,string texture,int count,float life,float size,float speed,Color color,bool additive)
    {
        var map=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/KenneyParticles/"+texture+".png");if(map==null)throw new InvalidOperationException("Missing CC0 particle: "+texture);
        string path=Root+texture+(additive?" Add":" Alpha")+".mat";
        var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat==null)
        {
            mat=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));mat.SetTexture("_BaseMap",map);mat.SetColor("_BaseColor",Color.white);
            mat.SetFloat("_Surface",1);mat.SetFloat("_Blend",additive?2:0);mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(float)(additive?BlendMode.One:BlendMode.OneMinusSrcAlpha));mat.SetFloat("_ZWrite",0);mat.SetOverrideTag("RenderType","Transparent");mat.renderQueue=3000;mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");AssetDatabase.CreateAsset(mat,path);
        }
        var go=new GameObject(name);go.transform.SetParent(parent.transform,false);var ps=go.AddComponent<ParticleSystem>();ps.Stop();
        var main=ps.main;main.loop=false;main.playOnAwake=false;main.duration=life;main.startLifetime=new ParticleSystem.MinMaxCurve(life*.7f,life);main.startSize=new ParticleSystem.MinMaxCurve(size*.75f,size);main.startSpeed=new ParticleSystem.MinMaxCurve(speed*.4f,speed);main.startColor=color;main.maxParticles=count;main.simulationSpace=ParticleSystemSimulationSpace.World;main.startRotation=new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
        var emission=ps.emission;emission.rateOverTime=0;emission.SetBursts(new[]{new ParticleSystem.Burst(0,(short)count)});
        var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=speed>0?.15f:0;
        var alpha=ps.colorOverLifetime;alpha.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.06f),new GradientAlphaKey(.65f,.35f),new GradientAlphaKey(0,1)});alpha.color=gradient;
        var growth=ps.sizeOverLifetime;growth.enabled=true;growth.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.65f,1,1.8f));
        var renderer=go.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.maxParticleSize=.22f;
        if(name=="Shock ring"||name=="Ripple"||name=="Pickup ring")renderer.alignment=ParticleSystemRenderSpace.Local;
        return ps;
    }
    private static void Streak(ParticleSystem ps,float stretch)
    {var r=ps.GetComponent<ParticleSystemRenderer>();r.renderMode=ParticleSystemRenderMode.Stretch;r.lengthScale=stretch;r.velocityScale=.06f;var gravity=ps.main;gravity.gravityModifier=.4f;}
    public static void ConfigureImpact(GameObject root)
    {
        var flare=root.transform.Find("Contact flare").GetComponent<ParticleSystem>();
        var main=flare.main;main.duration=.24f;main.startLifetime=new ParticleSystem.MinMaxCurve(.18f,.24f);
        main.startSize=new ParticleSystem.MinMaxCurve(.5f,.65f);main.startColor=Color.white;
        const string materialPath=Root+"ImpactContact.mat";
        var contact=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if(contact==null){contact=new Material(flare.GetComponent<ParticleSystemRenderer>().sharedMaterial);contact.name="ImpactContact";AssetDatabase.CreateAsset(contact,materialPath);}
        // Particle vertex colors are Color32: put HDR brightness in this impact-only material.
        // The old flare texture has a very small bright core and is barely visible on sunlit sand.
        contact.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/KenneyParticles/light_01.png"));
        contact.SetColor("_BaseColor",new Color(3f,2.3f,1.1f,1f));EditorUtility.SetDirty(contact);
        flare.GetComponent<ParticleSystemRenderer>().sharedMaterial=contact;
        var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.85f,.35f),new GradientAlphaKey(0,1)});
        var color=flare.colorOverLifetime;color.color=gradient;
        foreach(string name in new[]{"Ricochet","Surface dust"})
        {
            var ps=root.transform.Find(name).GetComponent<ParticleSystem>();var shape=ps.shape;
            shape.shapeType=ParticleSystemShapeType.Cone;shape.angle=name=="Ricochet"?45f:65f;shape.radius=.015f;
            if(name=="Ricochet"){var m=ps.main;m.startColor=new Color(2.7f,1.6f,.5f,1f);m.startSize=new ParticleSystem.MinMaxCurve(.075f,.11f);}
        }
    }
}
