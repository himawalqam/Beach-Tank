var original=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.KingdomScene,UnityEditor.SceneManagement.OpenSceneMode.Additive);
UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
var host=new GameObject("Objective visual fixture");
try
{
 var layout=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<BeachTownLayout>(true)).First();
 var source=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).First();
 var material=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<BeachChapterMission>(true)).First();
 var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
 var font=(TMPro.TMP_FontAsset)typeof(BeachChapterMission).GetField("objectiveFont",flags).GetValue(material);
 var marker=(Material)typeof(BeachChapterMission).GetField("objectiveMarkerMaterial",flags).GetValue(material);
 var player=new GameObject("Visual fixture Health");player.transform.SetParent(host.transform,false);var hp=player.AddComponent<Health>();hp.SetEncounterMaxHealth(100);
 var camera=new GameObject("Objective preview camera").AddComponent<Camera>();camera.transform.SetParent(host.transform,false);camera.CopyFrom(source);
 camera.fieldOfView=55f;camera.aspect=16f/9f;
 var texture=new RenderTexture(1600,900,24);camera.targetTexture=texture;
 try
 {
  foreach(var kind in new[]{BeachCombatObjectiveKind.DualRelayDefense,BeachCombatObjectiveKind.ConvoyIntercept,BeachCombatObjectiveKind.BatterySiege})
  using(var scenario=new BeachCombatScenario(kind,host.transform,hp,null,i=>layout.Stage(1).objectivePoints[i%layout.Stage(1).objectivePoints.Length],(name,p,q)=>{var prefab=Resources.Load<GameObject>("BeachOverhaul/"+name)??Resources.Load<GameObject>("BeachCampaign/Models/"+name);return prefab!=null?UnityEngine.Object.Instantiate(prefab,p,q):null;},marker,font))
  {
   if(scenario.HasFailed)throw new Exception(scenario.FailureReason);
   scenario.Tick(5f);
   var bounds=new Bounds(scenario.Targets[0].transform.position,Vector3.one);
   foreach(var target in scenario.Targets)bounds.Encapsulate(target.transform.position);
   Vector3 center=bounds.center;float range=Mathf.Max(22f,bounds.size.magnitude*.95f);
   camera.transform.position=center+new Vector3(.45f,.8f,-1f).normalized*range;
   camera.transform.LookAt(center+Vector3.up);
   foreach(var target in scenario.Targets)foreach(var label in target.GetComponentsInChildren<TMPro.TextMeshPro>(true))label.transform.rotation=camera.transform.rotation;
   var old=RenderTexture.active;var bitmap=new Texture2D(1600,900,TextureFormat.RGB24,false);
   try{camera.Render();RenderTexture.active=texture;bitmap.ReadPixels(new Rect(0,0,1600,900),0,0);bitmap.Apply();System.IO.File.WriteAllBytes("Docs/Testing/CombatVariety-20261031/objective-"+kind+".png",bitmap.EncodeToPNG());}
   finally{RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(bitmap);}
  }
 }
 finally{camera.targetTexture=null;texture.Release();UnityEngine.Object.DestroyImmediate(texture);}
}
finally{UnityEngine.Object.DestroyImmediate(host);UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true);UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);}
return "Three real-model objective previews captured without Play Mode or scene saves.";
