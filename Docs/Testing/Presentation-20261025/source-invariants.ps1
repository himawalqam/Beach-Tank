param([string]$Output = 'Docs/Testing/Presentation-20261025/gameplay-source-invariants.json')

$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../..')).Path
Push-Location -LiteralPath $projectRoot
try {
    $authorityFiles = @(
        'Assets/Scripts/Player/PlayerCombat.cs',
        'Assets/Scripts/Weapon/HitscanWeapon.cs',
        'Assets/Scripts/Weapon/WeaponAmmo.cs',
        'Assets/Scripts/Weapon/BeachWeaponBallistics.cs',
        'Assets/Scripts/Gameplay/BeachWeaponCatalog.cs',
        'Assets/Scripts/Gameplay/BeachLoadoutCatalog.cs',
        'Assets/Scripts/Gameplay/BeachEconomy.cs',
        'Assets/Scripts/Gameplay/BeachProgressStore.cs',
        'Assets/Scripts/Gameplay/BeachProfileStore.cs',
        'Assets/Scripts/Gameplay/BeachSaveRepository.cs',
        'Assets/Scripts/Gameplay/BeachBuildCombat.cs',
        'Assets/Scripts/Gameplay/BeachCharacterSkillRuntime.cs',
        'Assets/Scripts/Gameplay/BeachChapterCatalog.cs',
        'Assets/Scripts/Gameplay/BeachChapterMission.cs',
        'Assets/Scripts/Gameplay/BeachChapterOperation.cs',
        'Assets/Scripts/Enemy/EnemyAI.cs',
        'Assets/Scripts/Enemy/BeachEnemyBolt.cs',
        'Assets/Scripts/Enemy/BeachEnemyArchetype.cs',
        'Assets/Scripts/Enemy/BeachBossController.cs',
        'Assets/Scripts/Enemy/BeachBossDragon.cs',
        'Assets/Scripts/Enemy/BeachBossVariants.cs',
        'Assets/Scripts/Enemy/BeachBossOpenings.cs',
        'Assets/Scripts/Enemy/BeachBossArmor.cs'
    )
    $results = foreach ($path in $authorityFiles) {
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
            # A moved authority is explicit evidence to investigate, never a silent pass.
            [pscustomobject]@{ path = $path; exists = $false; unchangedFromHead = $false; sha256 = $null }
            continue
        }
        $null = & git diff --quiet HEAD -- $path
        $diffCode = $LASTEXITCODE
        [pscustomobject]@{ path = $path; exists = $true; unchangedFromHead = ($diffCode -eq 0); sha256 = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash }
    }
    $data = [ordered]@{
        observedUtc = [DateTime]::UtcNow.ToString('o')
        head = (& git rev-parse HEAD)
        note = 'Static authority-file comparison only; does not replace Unity gameplay tests. ShotFeedback and BeachVfx intentionally excluded because their presentation is changing.'
        allUnchanged = @($results | Where-Object { -not $_.unchangedFromHead }).Count -eq 0
        files = @($results)
    }
    $data | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $Output -Encoding utf8
    $data | ConvertTo-Json -Depth 4
} finally {
    Pop-Location
}
