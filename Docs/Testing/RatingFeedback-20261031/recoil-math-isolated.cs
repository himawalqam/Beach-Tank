// execute_code method body. Compiles only the checked-in math source into memory.
// Useful while another agent owns project refresh/compile. No AssetDatabase operations.
var source = System.IO.File.ReadAllText("Assets/Scripts/Camera/BeachRecoil.cs");
var test = System.IO.File.ReadAllText("Docs/Testing/RatingFeedback-20261031/recoil-math.cs")
    .Replace("typeof(CameraFollow).Assembly", "typeof(BeachRecoilSpring).Assembly");
var parameters = new System.CodeDom.Compiler.CompilerParameters();
parameters.GenerateInMemory = true;
parameters.GenerateExecutable = false;
parameters.CompilerOptions = "/langversion:latest";
parameters.ReferencedAssemblies.Add(typeof(Vector3).Assembly.Location);
parameters.ReferencedAssemblies.Add(typeof(UnityEngine.Camera).Assembly.Location);
parameters.ReferencedAssemblies.Add(typeof(System.Linq.Enumerable).Assembly.Location);
parameters.ReferencedAssemblies.Add(typeof(System.Uri).Assembly.Location);
foreach (var loaded in System.AppDomain.CurrentDomain.GetAssemblies())
{
    if (loaded.GetName().Name == "netstandard") parameters.ReferencedAssemblies.Add(loaded.Location);
}
var code = source + "\npublic static class IsolatedRecoilTest { public static object Run() { " + test + " } }";
using (var provider = new Microsoft.CSharp.CSharpCodeProvider())
{
    var result = provider.CompileAssemblyFromSource(parameters, code);
    if (result.Errors.HasErrors)
    {
        var errors = new System.Collections.Generic.List<string>();
        foreach (System.CodeDom.Compiler.CompilerError error in result.Errors) errors.Add(error.ToString());
        return string.Join("\n", errors);
    }
    return result.CompiledAssembly.GetType("IsolatedRecoilTest").GetMethod("Run").Invoke(null, null);
}
