[CmdletBinding()]
param([string] $AppPath)
$ErrorActionPreference = 'Stop'
if (-not $AppPath) {
    $alias = Join-Path $env:LOCALAPPDATA 'Microsoft\WindowsApps\TriangulumSpeech.exe'
    if (Test-Path -LiteralPath $alias) {
        $AppPath = $alias
    }
    else {
        $package = Get-AppxPackage -Name 'TriangulumSpeech' | Sort-Object Version -Descending | Select-Object -First 1
        if (-not $package) { throw 'Triangulum Speech MSIX is not installed for the current Windows user.' }
        $AppPath = Join-Path $package.InstallLocation 'TriangulumSpeech.exe'
    }
}
if (-not (Test-Path -LiteralPath $AppPath)) { throw "Packaged application executable was not found at '$AppPath'." }
& (Join-Path $PSScriptRoot 'Register-ContextMenu.ps1') -AppPath $AppPath
