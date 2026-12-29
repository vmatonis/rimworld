[CmdletBinding()]
param(
    [switch]$Deploy,
    [string]$Game,
    [string]$Managed,
    [string]$Mods,
    [switch]$Benchmark
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $options = @()
    if ($Deploy) { $options += '--deploy' }
    if ($Game) { $options += @('--game', $Game) }
    if ($Managed) { $options += @('--managed', $Managed) }
    if ($Mods) { $options += @('--mods', $Mods) }
    if ($Benchmark) { $options += '--benchmark' }
    & dotnet run --project Scripts/Release.csproj -c Release -p:UseSharedCompilation=false -- @options
    if ($LASTEXITCODE -ne 0) { throw "RimPalette build failed with exit code $LASTEXITCODE" }
} finally {
    Pop-Location
}
