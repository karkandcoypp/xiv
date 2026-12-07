param([switch]$Offline, [switch]$SkipUi, [string]$DalamudHome = $(if ($env:DALAMUD_HOME) { $env:DALAMUD_HOME } else { "$env:APPDATA\XIVLauncher\addon\Hooks\15.0.4.2" }))
$ErrorActionPreference = 'Stop'
$dotnet = Join-Path $PSScriptRoot '..\.dotnet\dotnet.exe'
if (-not (Test-Path -LiteralPath $dotnet)) { $dotnet = 'dotnet' }
if (-not (Test-Path -LiteralPath (Join-Path $DalamudHome 'Dalamud.dll'))) { throw 'Set -DalamudHome to a compatible API 15 distribution.' }
$env:DALAMUD_HOME = $DalamudHome
$projects = @('src\RelicPlanner.Plugin', 'tests\RelicPlanner.Tests')
if (-not $SkipUi) { $projects += 'tests\RelicPlanner.UiChecks' }
foreach ($project in $projects) {
    $buildArgs = @('build', (Join-Path $PSScriptRoot $project), '-c', 'Release', '-m:1', '-nr:false', '--warnaserror')
    $buildArgs += '-p:RestoreLockedMode=true'
    if ($Offline) { $buildArgs += '-p:NuGetAudit=false' }
    & $dotnet @buildArgs
    if ($LASTEXITCODE -ne 0) { throw "Build failed: $project" }
}
& $dotnet (Join-Path $PSScriptRoot 'tests\RelicPlanner.Tests\bin\Release\net10.0-windows\RelicPlanner.Tests.dll') | Tee-Object -FilePath (Join-Path $PSScriptRoot 'docs\test-results.txt')
if ($LASTEXITCODE -ne 0) { throw 'Core/Data checks failed' }
if (-not $SkipUi) {
    & $dotnet (Join-Path $PSScriptRoot 'tests\RelicPlanner.UiChecks\bin\Release\net10.0-windows\RelicPlanner.UiChecks.dll') | Tee-Object -FilePath (Join-Path $PSScriptRoot 'docs\ui-test-results.txt')
    if ($LASTEXITCODE -ne 0) { throw 'Native ImGui smoke checks failed' }
}
$output = Join-Path $PSScriptRoot 'src\RelicPlanner.Plugin\bin\Release'
$version = (Get-Content -LiteralPath (Join-Path $output 'RelicPlanner.json') -Raw | ConvertFrom-Json).AssemblyVersion -replace '\.0$'
$package = Join-Path $PSScriptRoot "artifacts\RelicPlanner-$version"
New-Item -ItemType Directory -Force $package | Out-Null
foreach ($name in @('RelicPlanner.dll','RelicPlanner.Core.dll','RelicPlanner.Data.dll','RelicPlanner.json','RelicPlanner.deps.json')) {
    Copy-Item -LiteralPath (Join-Path $output $name) -Destination $package -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.md'),(Join-Path $PSScriptRoot 'LICENSE'),(Join-Path $PSScriptRoot 'CHANGELOG.md'),(Join-Path $PSScriptRoot 'TODO.md') -Destination $package -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'docs') -Destination $package -Recurse -Force
$zip = "$package.zip"
Compress-Archive -Path (Join-Path $package '*') -DestinationPath $zip -Force
Get-FileHash -LiteralPath $zip -Algorithm SHA256 | Format-List | Out-String | Set-Content (Join-Path $PSScriptRoot 'artifacts\SHA256.txt')
Write-Output "Built, checked and packaged: $zip"


