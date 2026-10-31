$ErrorActionPreference = 'Stop'
# Compile only Health.cs in this PowerShell process; never refresh Unity or write Assets.
# Numeric/time/GameObject stubs let the actual repository damage method execute outside Unity.
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$healthSource = Get-Content -LiteralPath (Join-Path $projectRoot 'Assets/Scripts/Health.cs') -Raw -Encoding UTF8
$testSource = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'damage-health.cs') -Raw -Encoding UTF8
$stubs = @'
namespace UnityEngine
{
    public class MonoBehaviour { }
    public class SerializeField : System.Attribute { }
    public class HeaderAttribute : System.Attribute { public HeaderAttribute(string value) { } }
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethodAttribute : System.Attribute
    {
        public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType value) { }
    }
    public static class Time { public static float time = 0f; }
    public static class Mathf
    {
        public static float Max(float a, float b) { return System.Math.Max(a, b); }
        public static float Min(float a, float b) { return System.Math.Min(a, b); }
        public static float Clamp(float v, float a, float b) { return Max(a, Min(b, v)); }
    }
    public class GameObject
    {
        public bool activeSelf = true;
        public GameObject(string name) { }
        public T AddComponent<T>() where T : new() { return new T(); }
        public void SetActive(bool value) { activeSelf = value; }
    }
    public static class Object { public static void DestroyImmediate(object value) { } }
}
'@
$harness = 'public static class DamageHealthIsolated { public static string Run() {' + $testSource + '} }'
Add-Type -TypeDefinition ($healthSource + $stubs + $harness)
[DamageHealthIsolated]::Run()
