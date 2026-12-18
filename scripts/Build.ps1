[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')][string] $Configuration = 'Release',
    [string] $PublishPath,
    [string] $NuGetPackagesPath = (Join-Path $env:USERPROFILE '.nuget\packages'),
    [switch] $SkipRestore
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $root 'src\TriangulumSpeech.App\TriangulumSpeech.App.csproj'
$solution = Join-Path $root 'TriangulumSpeech.sln'
if (-not $PublishPath) { $PublishPath = Join-Path $root '.build\publish' }
$PublishPath = [System.IO.Path]::GetFullPath($PublishPath)
New-Item -ItemType Directory -Force -Path (Split-Path $PublishPath) | Out-Null

if (-not $SkipRestore) {
    $NuGetPackagesPath = [System.IO.Path]::GetFullPath($NuGetPackagesPath)
    New-Item -ItemType Directory -Force -Path $NuGetPackagesPath | Out-Null
    dotnet restore $solution --packages $NuGetPackagesPath
    if ($LASTEXITCODE -ne 0) { throw 'NuGet restore failed.' }
}

$publishArgs = @(
    'publish', $project, '-c', $Configuration, '-r', 'win-x64',
    '--self-contained', 'true', '-p:PublishSingleFile=false',
    '-p:PublishReadyToRun=true', '-o', $PublishPath
)
if ($SkipRestore) { $publishArgs += '--no-restore' }
dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { throw 'Application publish failed.' }

$shellExtScript = Join-Path $root 'src\TriangulumShellExt\Build-ShellExt.ps1'
$shellExtDest = Join-Path $PublishPath 'TriangulumShellExt.dll'
if (Test-Path -LiteralPath $shellExtScript) {
    & $shellExtScript -OutputPath $shellExtDest
}

Write-Host "Published Triangulum Speech to $PublishPath"
