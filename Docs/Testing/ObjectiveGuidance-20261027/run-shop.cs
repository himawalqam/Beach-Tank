// Execute as a method body through Unity MCP. Reuses the existing isolated UI fixture.
var source = System.IO.File.ReadAllText("Docs/Testing/Presentation-20261025/presentation-validation.cs");
source = source.Replace("Docs/Testing/Presentation-20261025", "Docs/Testing/ObjectiveGuidance-20261027");
source = source.Replace("PresentationValidation20261025", "CoastalValidation20261027");
var parameters = new System.CodeDom.Compiler.CompilerParameters();
parameters.GenerateInMemory = true;
parameters.CompilerOptions = "/nostdlib";
foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
{
    if (assembly.IsDynamic || string.IsNullOrEmpty(assembly.Location)) continue;
    var name = assembly.GetName().Name;
    if (!name.StartsWith("UnityEngine") && !name.StartsWith("UnityEditor") && !name.StartsWith("Assembly-CSharp")
        && name != "Unity.TextMeshPro" && name != "System" && name != "System.Core" && name != "mscorlib" && name != "netstandard") continue;
    parameters.ReferencedAssemblies.Add(assembly.Location);
}

using (var compiler = new Microsoft.CSharp.CSharpCodeProvider())
{
    var result = compiler.CompileAssemblyFromSource(parameters, source);
    if (result.Errors.HasErrors)
    {
        var errors = new System.Collections.Generic.List<string>();
        foreach (System.CodeDom.Compiler.CompilerError error in result.Errors)
        {
            if (!error.IsWarning) errors.Add(error.ToString());
        }

        return string.Join("\n", errors.ToArray());
    }

    return result.CompiledAssembly.GetType("CoastalValidation20261027").GetMethod("Shop").Invoke(null, null);
}
