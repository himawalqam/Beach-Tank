if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Edit Mode required");
var hidden=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var original=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var scene=UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,UnityEditor.SceneManagement.NewSceneMode.Additive);
var actors=new System.Collections.Generic.List<EnemyAI>();
var report=new System.Collections.Generic.List<string>();
try
{
 UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
 var models=new[]{BeachEnemyKind.Healer,BeachEnemyKind.Artillery,BeachEnemyKind.Leaper};
 var kinds=new[]{BeachEnemyKind.ConduitWarden,BeachEnemyKind.SiegeBomber,BeachEnemyKind.BurrowHunter};
 for(int i=0;i<3;i++)
 {
  var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Gameplay/TacticalEnemies/"+models[i]+".prefab");
  var actor=UnityEngine.Object.Instantiate(prefab);actor.transform.position=new Vector3((i-1)*5.5f,0f,0f);
  actor.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled=false;
  var ai=actor.GetComponent<EnemyAI>();actors.Add(ai);
  typeof(EnemyAI).GetMethod("Awake",hidden).Invoke(ai,null);typeof(EnemyAI).GetMethod("OnEnable",hidden).Invoke(ai,null);
  var archetype=actor.GetComponent<BeachEnemyArchetype>();typeof(BeachEnemyArchetype).GetMethod("Awake",hidden).Invoke(archetype,null);archetype.ConfigureRuntimeKind(kinds[i]);
  var elite=actor.AddComponent<BeachEliteController>();typeof(BeachEliteController).GetMethod("Awake",hidden).Invoke(elite,null);typeof(BeachEliteController).GetMethod("OnEnable",hidden).Invoke(elite,null);elite.Configure(kinds[i],null,null);
  var animator=actor.GetComponent<Animator>();animator.Rebind();animator.Update(0f);
  foreach(var child in actor.GetComponentsInChildren<Transform>(true))child.gameObject.layer=31;
  report.Add(kinds[i]+" bodyRenderers="+actor.GetComponentsInChildren<Renderer>().Count(r=>r.enabled)+" bounds="+actor.GetComponentInChildren<SkinnedMeshRenderer>().bounds);
 }
 var lightHost=new GameObject("Temporary specialist render key");var key=lightHost.AddComponent<Light>();key.type=LightType.Directional;key.intensity=1.6f;key.cullingMask=1<<31;key.transform.rotation=Quaternion.Euler(38f,-35f,0f);
 var fillHost=new GameObject("Temporary specialist render fill");var fill=fillHost.AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=.7f;fill.cullingMask=1<<31;fill.transform.rotation=Quaternion.Euler(20f,130f,0f);
 var cameraHost=new GameObject("Temporary specialist capture");var camera=cameraHost.AddComponent<Camera>();camera.enabled=false;camera.cullingMask=1<<31;camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.105f,.14f,.18f,1f);camera.nearClipPlane=.1f;camera.farClipPlane=100f;
 var all=actors.SelectMany(a=>a.GetComponentsInChildren<Renderer>()).Where(r=>r.enabled).ToArray();var bounds=all[0].bounds;foreach(var r in all)bounds.Encapsulate(r.bounds);
 Vector3 center=bounds.center;
 var directions=new[]{new Vector3(0f,3f,14f),new Vector3(0f,3f,-14f),new Vector3(9f,6f,14f),new Vector3(-9f,3f,14f)};
 var names=new[]{"front","rear","high-oblique","low-oblique"};
 for(int shot=0;shot<directions.Length;shot++)
 {
  camera.transform.position=center+directions[shot].normalized*25f;camera.transform.LookAt(center);camera.aspect=16f/9f;
  float horizontal=0f,vertical=0f;
  for(int corner=0;corner<8;corner++)
  {
   var world=center+Vector3.Scale(bounds.extents,new Vector3((corner&1)==0?-1:1,(corner&2)==0?-1:1,(corner&4)==0?-1:1));
   var local=camera.transform.InverseTransformPoint(world);horizontal=Mathf.Max(horizontal,Mathf.Abs(local.x));vertical=Mathf.Max(vertical,Mathf.Abs(local.y));
  }
  camera.orthographicSize=Mathf.Max(vertical,horizontal/camera.aspect)*1.12f;
  var rt=RenderTexture.GetTemporary(1920,1080,24,RenderTextureFormat.ARGB32);var previous=RenderTexture.active;var texture=new Texture2D(1920,1080,TextureFormat.RGBA32,false);
  try
  {
   camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,1920,1080),0,0);texture.Apply();
   string path="Docs/Testing/CombatVariety-20261031/enemy-silhouette-"+names[shot]+".png";System.IO.File.WriteAllBytes(path,texture.EncodeToPNG());report.Add(path+" ortho="+camera.orthographicSize);
  }
  finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(texture);}
 }
 System.IO.File.WriteAllLines("Docs/Testing/CombatVariety-20261031/enemy-visual-results.txt",report.ToArray());
 return string.Join("\n",report.ToArray());
}
finally
{
 foreach(var actor in actors)if(actor!=null)typeof(EnemyAI).GetMethod("OnDisable",hidden).Invoke(actor,null);
 UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true);
}
