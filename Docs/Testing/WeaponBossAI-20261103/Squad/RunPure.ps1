$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '../../../..')).Path
$core = 'C:/Program Files/Unity/Hub/Editor/2022.3.62f3c1/Editor/Data/Managed/UnityEngine/UnityEngine.CoreModule.dll'
[System.Reflection.Assembly]::LoadFrom($core) | Out-Null
$kinds = Get-Content (Join-Path $project 'Assets/Scripts/Enemy/BeachThreatPlan.cs') -Raw
$kinds = $kinds.Substring($kinds.IndexOf('public enum'), $kinds.IndexOf('public static class') - $kinds.IndexOf('public enum'))
$rules = Get-Content (Join-Path $project 'Assets/Scripts/Enemy/EnemySquadRules.cs') -Raw
$tests = Get-Content (Join-Path $project 'Assets/Scripts/Editor/BeachSquadTacticsValidation.cs') -Raw
$start = $tests.IndexOf('    public static string RunRuntime()')
$end = $tests.IndexOf('    public static string Run()')
$tests = $tests.Remove($start, $end - $start)
$tests = $tests.Replace('typeof(EnemyAI).Assembly', 'typeof(EnemySquadRules).Assembly')
# Quaternion.Euler calls Unity native code; the one vector-sector assertion stays in the Unity validator.
$tests = [regex]::Replace($tests, '(?m)^        Vector3 p = .*\r?\n', '')
$tests = [regex]::Replace($tests, '(?m)^        Check\(p.z .*\r?\n', '')
$tests = $tests.Replace('using System;', '').Replace('using System.Collections.Generic;', '').Replace('using UnityEngine;', '')
$source = "using System;`nusing System.Collections.Generic;`n" + $rules + "`n" + $kinds + "`n" + $tests
Add-Type -TypeDefinition $source -ReferencedAssemblies @($core, (Join-Path $PSHOME 'ref/netstandard.dll'), (Join-Path $PSHOME 'ref/System.Collections.dll'), (Join-Path $PSHOME 'ref/System.Runtime.dll'))
[BeachSquadTacticsValidation]::Run()
