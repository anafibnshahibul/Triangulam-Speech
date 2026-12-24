[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string] $BasePythonExe,
    [Parameter(Mandatory = $true)][string] $TargetPath
)

$ErrorActionPreference = 'Stop'
$requirements = Join-Path $PSScriptRoot 'requirements-edge.txt'
if (-not (Test-Path -LiteralPath $requirements)) {
    throw "Edge TTS requirements file is missing: $requirements"
}
if (-not (Test-Path -LiteralPath $BasePythonExe)) {
    throw "Python executable was not found: $BasePythonExe"
}

$TargetPath = [System.IO.Path]::GetFullPath($TargetPath)
$targetPython = Join-Path $TargetPath 'Scripts\python.exe'
if (-not (Test-Path -LiteralPath $targetPython)) {
    New-Item -ItemType Directory -Force -Path (Split-Path $TargetPath) | Out-Null
    Write-Output 'Creating a private online-speech environment for this Windows user...'
    & $BasePythonExe -m venv $TargetPath
    if ($LASTEXITCODE -ne 0) {
        throw 'Could not create the online-speech Python environment. Verify that Python includes the venv module.'
    }
}

Write-Output 'Installing the pinned Edge TTS dependency. Internet access is required...'
& $targetPython -m pip install --disable-pip-version-check --requirement $requirements
if ($LASTEXITCODE -ne 0) {
    throw 'Edge TTS could not be installed. Check internet access and try again.'
}

& $targetPython -c 'import edge_tts; print("Edge TTS import check passed.")'
if ($LASTEXITCODE -ne 0) {
    throw 'Edge TTS was installed but failed its import check.'
}

Write-Output "Online speech environment ready: $TargetPath"
