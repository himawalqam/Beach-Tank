var original=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var scene=UnityEditor.SceneManagement.EditorSceneManager.OpenScene(BeachEditorAssets.KingdomScene,UnityEditor.SceneManagement.OpenSceneMode.Additive);
try {
UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
var layout=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<BeachTownLayout>(true)).First();
var points=layout.Stage(1).objectivePoints;
var file="Docs/Testing/CombatVariety-20261031/scenario-validation.cs";
var typeName="BeachCombatScenarioValidation";
var flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
var compiler=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("MCPForUnity.Editor.Tools.ExecuteCode")).First(t=>t!=null);
var paths=(string[])compiler.GetMethod("GetAssemblyPaths",flags).Invoke(null,null);
object[] arguments={System.IO.File.ReadAllText(file),paths,null};
var assembly=(System.Reflection.Assembly)compiler.GetMethod("CodeDomCompile",flags).Invoke(null,arguments);
if(assembly==null)return string.Join("\n",((System.Collections.Generic.List<string>)arguments[2]).ToArray());
try{return assembly.GetType(typeName).GetMethod("Run").Invoke(null,new object[]{points});}catch(Exception e){return e.GetBaseException().ToString();}

} finally {UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene,true);UnityEngine.SceneManagement.SceneManager.SetActiveScene(original);}
