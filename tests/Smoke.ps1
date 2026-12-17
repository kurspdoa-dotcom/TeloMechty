param([string]$Instance = '.', [switch]$Desktop)
$ErrorActionPreference = 'Stop'
$flags = @($Instance)
if ($Desktop) {
    dotnet build "$PSScriptRoot/../FitnessClub.sln" --nologo
    if ($LASTEXITCODE) { throw 'Build failed' }
    $flags += '--desktop'
}
dotnet run --project "$PSScriptRoot/Smoke.csproj" -- @flags
if ($LASTEXITCODE) { throw 'Smoke test failed' }
