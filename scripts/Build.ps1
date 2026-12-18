[CmdletBinding()]
param([ValidateSet('Debug', 'Release')][string] $Configuration = 'Release')
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $root 'src\TriangulumSpeech.App\TriangulumSpeech.App.csproj'
$packages = 'D:\NuGet\Packages'
$solution = Join-Path $root 'TriangulumSpeech.sln'
$publish = 'D:\TriangulumSpeech\publish'
New-Item -ItemType Directory -Force -Path $packages, (Split-Path $publish) | Out-Null
$env:NUGET_PACKAGES = $packages

dotnet restore $solution --packages $packages
if ($LASTEXITCODE -ne 0) { throw 'NuGet restore failed.' }
dotnet publish $project -c $Configuration -r win-x64 --self-contained true -p:PublishSingleFile=false -p:PublishReadyToRun=true -o $publish
if ($LASTEXITCODE -ne 0) { throw 'Application publish failed.' }

$shellExtScript = Join-Path $root 'src\TriangulumShellExt\Build-ShellExt.ps1'
$shellExtDest = Join-Path $publish 'TriangulumShellExt.dll'
if (Test-Path -LiteralPath $shellExtScript) {
    & $shellExtScript -OutputPath $shellExtDest
}

Write-Host "Published Triangulum Speech to $publish"
