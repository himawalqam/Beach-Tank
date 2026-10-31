var file="__FILE__";
var typeName="__TYPE__";
var flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
var compiler=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("MCPForUnity.Editor.Tools.ExecuteCode")).First(t=>t!=null);
var paths=(string[])compiler.GetMethod("GetAssemblyPaths",flags).Invoke(null,null);
object[] arguments={System.IO.File.ReadAllText(file),paths,null};
var assembly=(System.Reflection.Assembly)compiler.GetMethod("CodeDomCompile",flags).Invoke(null,arguments);
if(assembly==null)return string.Join("\n",((System.Collections.Generic.List<string>)arguments[2]).ToArray());
try{return assembly.GetType(typeName).GetMethod("Run").Invoke(null,__ARGS__);}catch(Exception e){return e.GetBaseException().ToString();}
