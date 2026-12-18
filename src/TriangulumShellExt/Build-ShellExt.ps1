[CmdletBinding()]
param(
    [string] $OutputPath = (Join-Path $PSScriptRoot 'bin\x64\TriangulumShellExt.dll')
)
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot 'TriangulumShellExt.cpp'
$def = Join-Path $PSScriptRoot 'TriangulumShellExt.def'
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $OutputPath) | Out-Null

$gpp = Get-Command g++.exe -ErrorAction SilentlyContinue
if (-not $gpp) {
    $wingetGpp = Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages" -Filter 'g++.exe' -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($wingetGpp) { $gpp = $wingetGpp.FullName }
} else {
    $gpp = $gpp.Source
}

if ($gpp) {
    $binDir = Split-Path -Parent $gpp
    $oldPath = $env:Path
    $env:Path = "$binDir;$env:Path"
    try {
        & $gpp -shared -std=c++17 -O2 -Wall -Wextra -DUNICODE -D_UNICODE `
            $src $def -o $OutputPath `
            -static -static-libgcc -static-libstdc++ `
            '-Wl,--kill-at' -lole32 -lshell32 -lshlwapi -luser32 -luuid
        if ($LASTEXITCODE -ne 0) { throw 'g++ compilation of TriangulumShellExt.dll failed.' }
    } finally {
        $env:Path = $oldPath
    }
} else {
    $cl = Get-Command cl.exe -ErrorAction SilentlyContinue
    if (-not $cl) {
        throw 'Neither g++.exe nor cl.exe was found to build TriangulumShellExt.dll.'
    }
    & cl.exe /nologo /O2 /EHsc /DUNICODE /D_UNICODE /LD $src /Fe:$OutputPath /link /DEF:$def ole32.lib shell32.lib shlwapi.lib user32.lib uuid.lib
    if ($LASTEXITCODE -ne 0) { throw 'cl.exe compilation of TriangulumShellExt.dll failed.' }
}

Write-Host "Built shell extension: $OutputPath"
