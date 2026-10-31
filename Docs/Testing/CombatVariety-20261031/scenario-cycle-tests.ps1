$ErrorActionPreference = 'Stop'
$scenarioRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
Add-Type -Path (Join-Path $scenarioRoot 'Assets\Scripts\Gameplay\BeachBatteryCycle.cs')
$scenarioChecks = 0
function Assert-Scenario([bool]$condition, [string]$message) {
    $script:scenarioChecks++
    if (-not $condition) { throw $message }
}

$cycle = [BeachBatteryCycle]::new(4)
Assert-Scenario ($cycle.Phase -eq 'Arrival') 'Starts with arrival grace.'
Assert-Scenario (-not $cycle.Interrupt()) 'Arrival cannot be interrupted.'
$cycle.Tick(3.99)
Assert-Scenario ($cycle.ShotsFired -eq 0) 'No shot during arrival.'
$cycle.Tick(0.02)
Assert-Scenario ($cycle.Phase -eq 'Windup') 'Windup follows arrival.'
Assert-Scenario (-not $cycle.CoreExposed) 'Armor stays closed during windup.'
$cycle.Tick(4.98)
Assert-Scenario ($cycle.ShotsFired -eq 0) 'A complete readable windup precedes damage.'
Assert-Scenario ($cycle.Interrupt()) 'Shooting a weakpoint interrupts windup.'
Assert-Scenario ($cycle.CoreExposed) 'An interruption exposes the core.'
Assert-Scenario ($cycle.Interruptions -eq 1) 'Count an interruption exactly once.'
Assert-Scenario (-not $cycle.Interrupt()) 'No repeated interruption while cooling.'
$cycle.Tick(5.99)
Assert-Scenario ($cycle.CoreExposed) 'The entire six-second opening is available.'
Assert-Scenario ($cycle.ShotsFired -eq 0) 'Interrupted volley never fires.'
$cycle.Tick(0.02)
Assert-Scenario ($cycle.Phase -eq 'Reload') 'Core closes after the opening.'
$cycle.Tick(1)
Assert-Scenario ($cycle.Phase -eq 'Windup') 'The next telegraph starts after reload.'
$cycle.Tick(5)
Assert-Scenario ($cycle.ShotsFired -eq 1) 'An ignored telegraph fires one shot.'
Assert-Scenario ($cycle.CoreExposed) 'Firing also exposes the cooling core.'
$cycle.Destroy()
$cycle.Tick(100)
Assert-Scenario ($cycle.Phase -eq 'Destroyed') 'Destroyed batteries stop cycling.'
Assert-Scenario ($cycle.ShotsFired -eq 1) 'Destroyed batteries cannot fire.'
Assert-Scenario (-not $cycle.Interrupt()) 'Destroyed batteries cannot be interrupted.'

$first = [BeachBatteryCycle]::new(4)
$second = [BeachBatteryCycle]::new(10)
$first.Tick(9)
$second.Tick(9)
Assert-Scenario ($first.ShotsFired -eq 1 -and $second.ShotsFired -eq 0) 'Battery A fires first.'
$first.Tick(6)
$second.Tick(6)
Assert-Scenario ($first.ShotsFired -eq 1 -and $second.ShotsFired -eq 1) 'Battery B follows six seconds later.'
$first.Tick(6)
$second.Tick(6)
Assert-Scenario ($first.ShotsFired -eq 2 -and $second.ShotsFired -eq 1) 'The batteries alternate.'

$whole = [BeachBatteryCycle]::new(4)
$split = [BeachBatteryCycle]::new(4)
$whole.Tick(42)
for ($i = 0; $i -lt 420; $i++) { $split.Tick(0.1) }
Assert-Scenario ($whole.Phase -eq $split.Phase) 'Frame partition keeps the same phase.'
Assert-Scenario ($whole.ShotsFired -eq $split.ShotsFired) 'Frame partition keeps the same volley count.'
Assert-Scenario ([Math]::Abs($whole.Remaining - $split.Remaining) -lt 0.001) 'Frame partition keeps the same clock.'
$before = $whole.Remaining
$whole.Tick(0)
$whole.Tick(-5)
$whole.Tick([float]::NaN)
$whole.Tick([float]::PositiveInfinity)
Assert-Scenario ($whole.Remaining -eq $before) 'Invalid delta does not advance time.'
Write-Output ("Battery cycle: {0} checks passed." -f $scenarioChecks)
