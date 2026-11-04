$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '../../../..')).Path
$core = 'C:/Program Files/Unity/Hub/Editor/2022.3.62f3c1/Editor/Data/Managed/UnityEngine/UnityEngine.CoreModule.dll'
[System.Reflection.Assembly]::LoadFrom($core) | Out-Null
$rules = Get-Content (Join-Path $project 'Assets/Scripts/Weapon/BeachExoticWeaponRules.cs') -Raw
$validator = Get-Content (Join-Path $project 'Assets/Scripts/Editor/BeachExoticWeaponValidation.cs') -Raw
$start = $validator.IndexOf('    public static string RunRules()')
$end = $validator.IndexOf('    public static string RunRuntime()')
$method = $validator.Substring($start, $end - $start)
# Catalog compatibility is checked in Unity; do not substitute a mock economy/catalog.
$method = [regex]::Replace($method, '(?m)^        report.Check\(BeachWeaponCatalog.Count.*\r?\n', '')
$reportStart = $validator.IndexOf('    private sealed class Report')
$reportEnd = $validator.IndexOf('    private sealed class Fixture')
$report = $validator.Substring($reportStart, $reportEnd - $reportStart)
$source = "using System;`nusing System.Collections.Generic;`n" + $rules + "`npublic static class PureExoticWeaponValidation {`n" + $method + $report + 'private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.06f; }'
Add-Type -TypeDefinition $source -ReferencedAssemblies @($core, (Join-Path $PSHOME 'ref/netstandard.dll'), (Join-Path $PSHOME 'ref/System.Collections.dll'), (Join-Path $PSHOME 'ref/System.Runtime.dll'))
[PureExoticWeaponValidation]::RunRules()
