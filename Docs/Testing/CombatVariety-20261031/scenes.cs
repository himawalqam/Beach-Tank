if(EditorApplication.isPlaying)throw new Exception("EditMode required");
var hidden=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
var original=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var report=new System.Collections.Generic.List<string>();int checks=0;
Action<bool,string> check=(ok,message)=>{checks++;if(!ok)throw new Exception(message);};
foreach(string path in new[]{BeachEditorAssets.BattleScene,BeachEditorAssets.KingdomScene})
{
 var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);bool opened=!scene.isLoaded;
 if(opened)scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path,UnityEditor.SceneManagement.OpenSceneMode.Additive);
 UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
 GameObject host=null;
 try
 {
  var source=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<BeachChapterMission>(true)).First();
  var origin=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<PlayerController>(true)).First();
  host=new GameObject("Isolated combat campaign validation");
  var avatar=new GameObject("Combat fixture avatar");avatar.transform.SetParent(host.transform,false);avatar.transform.position=origin.transform.position;
  var water=avatar.AddComponent<PlayerWaterRefuge>();
  var hp=avatar.GetComponent<Health>();hp.SetEncounterMaxHealth(100f);
  water.BindEnvironment(scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<WaterRefugeZone>(true)).FirstOrDefault(),scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ArenaBoundary>(true)).FirstOrDefault());
  var mission=host.AddComponent<BeachChapterMission>();EditorUtility.CopySerialized(source,mission);mission.Configure(null,avatar.transform,hp,water);
  int first=path==BeachEditorAssets.BattleScene?6:13,last=path==BeachEditorAssets.BattleScene?12:24;
  for(int c=first;c<=last;c++)for(int w=1;w<=3;w++)
  {
   var stage=BeachStageCatalog.Get(c,w);
   if(stage.CombatObjective==BeachCombatObjectiveKind.None&&stage.Mission!=BeachMissionType.Escort)continue;
   avatar.transform.position=origin.transform.position;hp.ResetHealth();
   try
   {
    mission.Begin(c,w);mission.SetOperationActive(true);
    check(string.IsNullOrEmpty(mission.FailureReason),c+"/"+w+" deployment: "+mission.FailureReason);
    if(stage.CombatObjective!=BeachCombatObjectiveKind.None)
    {
     var scenario=mission.CombatScenario;check(scenario!=null && scenario.Targets.Count>=2,c+"/"+w+" real targets");
     Vector3 entry=mission.ObjectivePosition;
     avatar.transform.position=entry+Vector3.up*20f;mission.Tick(120f);
     check(scenario.Elapsed==0f&&!mission.ObjectiveComplete&&!mission.EnemySpawningAllowed,c+"/"+w+" travel cannot spend battle clock or spawn threats");
     avatar.transform.position=entry+Vector3.up*.2f;mission.Tick(4f);
     check(mission.CombatObjectiveArmed&&mission.EnemySpawningAllowed,c+"/"+w+" battle starts only on arrival");
     mission.SetOperationActive(false);float clock=scenario.Elapsed;mission.Tick(10f);
     check(scenario.Elapsed==clock,c+"/"+w+" pause freezes scenario");mission.SetOperationActive(true);
     if(stage.CombatObjective==BeachCombatObjectiveKind.ConvoyIntercept)
     {
      var route=scenario.ConvoyRoute;check(route.Count>=2,c+"/"+w+" actual complete convoy path");
      Vector3 old=scenario.ObjectivePosition;mission.Tick(1f);check((old-scenario.ObjectivePosition).sqrMagnitude>.001f,c+"/"+w+" truck actually moves");
     }
     foreach(var target in scenario.Targets)
     {
      UnityEngine.AI.NavMeshHit hit;
      check(UnityEngine.AI.NavMesh.SamplePosition(target.transform.position,out hit,8f,UnityEngine.AI.NavMesh.AllAreas),c+"/"+w+" targets project to real NavMesh");
     }
     report.Add(path+" "+c+"/"+w+" "+stage.CombatObjective+" targets="+scenario.Targets.Count+" ready");
    }
    else
    {
     check(mission.Escort!=null&&!mission.Escort.Failed,c+"/"+w+" authored same-scene escort route and real hull");
     report.Add(path+" "+c+"/"+w+" Escort ready");
    }
   }
   catch(Exception e){report.Add("FAIL "+c+"/"+w+" "+e.GetBaseException());}
   finally{mission.End();}
  }
 }
 finally{if(host!=null)UnityEngine.Object.DestroyImmediate(host);if(opened)UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true);UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);}
}
report.Add(checks+" checks; failures="+report.Count(s=>s.StartsWith("FAIL")));
System.IO.File.WriteAllLines("Docs/Testing/CombatVariety-20261031/scenes.txt",report);
return string.Join("\n",report.ToArray());
