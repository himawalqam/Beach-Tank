using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

public static class BeachStylizedGunSetup
{
    public const string Output="Assets/Gameplay/Weapons/CoastalDemo/";
    private const string Source="Assets/Low Poly Stylized Gun Demo/Low Poly Stylized Gun/URP/Prefab/";
    public static readonly string[] Slugs={"Assult Rifel 1 ","Assult Rifel 3 ","Assult Rifel 2 ","Sniper Rifel ","Assult Rifel 4 "};
    private static readonly string[] Names={"CoastalRifle","SurfSMG","CoralShotgun","CoastalPrecision","TidalElectric"};
    private static readonly float[] Lengths={.86f,.62f,.86f,1.1f,.76f};
    public static string ModelPath(int index) => Output+Names[index]+".prefab";
    public static string Install()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Edit Mode required");
        Directory.CreateDirectory(Output);Directory.CreateDirectory("Assets/UI/Beach/Shop");AssetDatabase.Refresh();
        var models=Enumerable.Range(0,5).Select(CreateModel).ToArray();
        var paths=AssetDatabase.FindAssets("t:Prefab",new[]{BeachUserCharactersSetup.Output}).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p=>AssetDatabase.LoadAssetAtPath<GameObject>(p).GetComponent<PlayerCombat>()!=null).Concat(new[]{"Assets/Gameplay/Adventure/Polyart_Player.prefab"}).Distinct().ToArray();
        foreach(string path in paths)
        {
            var actor=PrefabUtility.LoadPrefabContents(path);
            try {Bind(actor,models);PrefabUtility.SaveAsPrefabAsset(actor,path);}
            finally {PrefabUtility.UnloadPrefabContents(actor);}
        }
        RenderPictures(models);
        return "Five imported stylized gun derivatives installed on "+paths.Length+" player prefabs; original assets preserved; five transparent catalog renders saved.";
    }
    private static GameObject CreateModel(int index)
    {
        var root=new GameObject(Names[index]);var visual=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Source+Slugs[index]+".prefab"));
        try
        {
            visual.transform.SetParent(root.transform,false);visual.name="Model";
            var points=visual.GetComponentsInChildren<MeshFilter>().SelectMany(m=>m.sharedMesh.vertices.Select(v=>m.transform.TransformPoint(v))).ToArray();
            if(points.Length==0)throw new InvalidOperationException("Mesh required: "+Slugs[index]);
            float zMin=points.Min(p=>p.z),zMax=points.Max(p=>p.z),scale=Lengths[index]/(zMax-zMin);
            Vector3 contact=new Vector3(0,-.08f,0),offset=new Vector3(0,-.035f,-.14f)-contact*scale;
            visual.transform.localScale*=scale;visual.transform.localPosition=offset;
            var end=points.Where(p=>p.z>zMax-(zMax-zMin)*.006f).ToArray();Vector3 tip=end.Aggregate(Vector3.zero,(sum,p)=>sum+p)/end.Length;
            var muzzle=new GameObject("Muzzle").transform;muzzle.SetParent(root.transform,false);muzzle.localPosition=tip*scale+offset+Vector3.forward*.005f;
            var desired=new Vector3(0,-.02f,.27f);var front=points.OrderBy(p=>(p-desired).sqrMagnitude).First();
            var grip=new GameObject("LeftHandGrip").transform;grip.SetParent(root.transform,false);grip.localPosition=front*scale+offset;
            var right=new GameObject("RightHandContact").transform;right.SetParent(root.transform,false);right.localPosition=new Vector3(0,-.035f,-.14f);
            foreach(var c in root.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
            return PrefabUtility.SaveAsPrefabAsset(root,Output+Names[index]+".prefab");
        }
        finally {Object.DestroyImmediate(root);}
    }
    private static void Set(Object target,string field,Object value) {var so=new SerializedObject(target);so.FindProperty(field).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
    public static void Bind(GameObject actor,GameObject[] models)
    {
        var component=actor.GetComponent<BeachWeaponVisuals>();Transform weapon,muzzle,grip;Renderer renderer;
        if(component!=null)
        {
            var old=new SerializedObject(component);weapon=(Transform)old.FindProperty("weaponRoot").objectReferenceValue;
            muzzle=(Transform)old.FindProperty("firePoint").objectReferenceValue;grip=(Transform)old.FindProperty("leftHandGrip").objectReferenceValue;
            renderer=(Renderer)old.FindProperty("originalRenderer").objectReferenceValue;
            var preview=(GameObject)old.FindProperty("authoredPreview").objectReferenceValue;if(preview!=null)Object.DestroyImmediate(preview);
        }
        else
        {
            var anim=actor.GetComponent<Animator>();var hand=anim.GetBoneTransform(HumanBodyBones.RightHand);
            weapon=new GameObject("CoastalWeaponSocket").transform;weapon.SetPositionAndRotation(hand.position,actor.transform.rotation);weapon.SetParent(hand,true);
            muzzle=(Transform)new SerializedObject(actor.GetComponent<PlayerCombat>()).FindProperty("firePoint").objectReferenceValue;
            muzzle.SetParent(weapon,true);grip=new GameObject("CoastalLeftGrip").transform;grip.SetParent(weapon,false);
            renderer=actor.GetComponentsInChildren<Renderer>().FirstOrDefault(r=>r.name=="AssaultRifle");component=actor.AddComponent<BeachWeaponVisuals>();
            Set(component,"weaponRoot",weapon);Set(component,"firePoint",muzzle);Set(component,"leftHandGrip",grip);Set(component,"originalRenderer",renderer);
        }
        if(weapon.name=="CoastalWeaponSocket") {weapon.rotation=muzzle.rotation;muzzle.localRotation=Quaternion.identity;}
        var so=new SerializedObject(component);var list=so.FindProperty("models");list.arraySize=models.Length;
        so.FindProperty("normalizeModelScale").boolValue=true;
        for(int i=0;i<models.Length;i++)list.GetArrayElementAtIndex(i).objectReferenceValue=models[i];so.ApplyModifiedPropertiesWithoutUndo();
        var child=(GameObject)PrefabUtility.InstantiatePrefab(models[0],weapon);child.name="AuthoredWeaponPreview";
        BeachWeaponVisuals.FitModel(child.transform,weapon);
        Set(component,"authoredPreview",child);if(renderer!=null)renderer.enabled=false;
        muzzle.position=child.transform.Find("Muzzle").position;grip.position=child.transform.Find("LeftHandGrip").position;
    }
    private static void RenderPictures(GameObject[] models)
    {
        var original=SceneManager.GetActiveScene();var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
        try
        {
            var cam=new GameObject("Gun catalog camera").AddComponent<Camera>();cam.orthographic=true;cam.cullingMask=1<<30;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.clear;
            var light=new GameObject("Softbox").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.3f;light.transform.rotation=Quaternion.Euler(35,35,0);light.cullingMask=1<<30;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=Color.gray;
            var rt=new RenderTexture(1024,512,24,RenderTextureFormat.ARGB32);cam.targetTexture=rt;
            try
            {
                for(int i=0;i<models.Length;i++)
                {
                    var go=Object.Instantiate(models[i]);foreach(var t in go.GetComponentsInChildren<Transform>())t.gameObject.layer=30;
                    var renderers=go.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
                    cam.transform.position=bounds.center+new Vector3(-1,.14f,-.16f)*bounds.size.magnitude*2;cam.transform.LookAt(bounds.center);
                    cam.orthographicSize=Mathf.Max(bounds.size.y*.7f,bounds.size.z*.31f);cam.Render();
                    var previous=RenderTexture.active;RenderTexture.active=rt;var image=new Texture2D(1024,512,TextureFormat.RGBA32,false);
                    try {image.ReadPixels(new Rect(0,0,1024,512),0,0);image.Apply();File.WriteAllBytes("Assets/UI/Beach/Shop/Weapon"+i+".png",image.EncodeToPNG());}
                    finally {Object.DestroyImmediate(image);RenderTexture.active=previous;Object.DestroyImmediate(go);}
                }
            }
            finally {cam.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);}
        }
        finally {SceneManager.SetActiveScene(original);EditorSceneManager.CloseScene(scene,true);}
        AssetDatabase.Refresh();
    }
}
