[CmdletBinding()]
param(
    [string] $PythonExe,
    [string] $TesseractSourcePath,
    [string[]] $Languages = @('eng', 'ben', 'spa', 'fra', 'jpn', 'ara', 'chi_sim', 'chi_tra', 'deu', 'ita', 'por', 'rus', 'hin', 'kor', 'tha', 'vie')
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$runtime = 'D:\TriangulumSpeech'
$venv = Join-Path $runtime 'venv'
$pythonRuntime = Join-Path $runtime 'python-runtime'
$tesseractHome = Join-Path $runtime 'Tesseract-OCR'
$dataDir = Join-Path $tesseractHome 'tessdata'
New-Item -ItemType Directory -Force -Path $runtime | Out-Null

if (-not $PythonExe) {
    $pythonCommand = Get-Command python.exe -ErrorAction SilentlyContinue
    if (-not $pythonCommand) { throw 'Install Python 3.11+ to D: or pass -PythonExe with the full python.exe path.' }
    $PythonExe = $pythonCommand.Source
}
$python = Join-Path $venv 'Scripts\python.exe'
if (-not (Test-Path -LiteralPath $python)) {
    & $PythonExe -m venv $venv
    if ($LASTEXITCODE -ne 0) { throw 'Creating the Python virtual environment failed.' }
}
& $python -m pip install --upgrade pip
if ($LASTEXITCODE -ne 0) { throw 'Upgrading pip failed.' }
& $python -m pip install --requirement (Join-Path $root 'requirements.txt')
if ($LASTEXITCODE -ne 0) { throw 'Installing the offline extraction dependencies failed.' }
& $python -m pip uninstall -y pymupdf4llm pymupdf-layout networkx numpy onnxruntime pyyaml psutil flatbuffers protobuf
if ($LASTEXITCODE -ne 0) { throw 'Removing unused optional PDF/ML dependencies failed.' }

if (-not (Test-Path (Join-Path $tesseractHome 'tesseract.exe'))) {
    if (-not $TesseractSourcePath) {
        $found = Get-Command tesseract.exe -ErrorAction SilentlyContinue
        if ($found) { $TesseractSourcePath = Split-Path $found.Source }
        elseif (Test-Path 'C:\Program Files\Tesseract-OCR\tesseract.exe') { $TesseractSourcePath = 'C:\Program Files\Tesseract-OCR' }
    }
    if (-not $TesseractSourcePath -or -not (Test-Path (Join-Path $TesseractSourcePath 'tesseract.exe'))) {
        throw "Install the free UB Mannheim Tesseract OCR engine into '$tesseractHome' or pass -TesseractSourcePath pointing to its folder. Official download: https://github.com/UB-Mannheim/tesseract/wiki"
    }
    New-Item -ItemType Directory -Force -Path $tesseractHome | Out-Null
    Copy-Item (Join-Path $TesseractSourcePath '*') $tesseractHome -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $dataDir | Out-Null
$env:TESSDATA_PREFIX = $dataDir
foreach ($language in $Languages) {
    if ($language -notmatch '^[a-z0-9_]+$') { throw "Invalid Tesseract language code '$language'." }
    $model = Join-Path $dataDir "$language.traineddata"
    if (-not (Test-Path $model)) {
        $uri = "https://github.com/tesseract-ocr/tessdata_fast/raw/main/$language.traineddata"
        $oldProgressPreference = $ProgressPreference
        $ProgressPreference = 'SilentlyContinue'
        Write-Host "Downloading local OCR data: $language"
        try { Invoke-WebRequest -Uri $uri -OutFile $model -ErrorAction Stop }
        finally { $ProgressPreference = $oldProgressPreference }
    }
    if ((Get-Item $model).Length -lt 100KB) { throw "Downloaded Tesseract model looks incomplete: $model" }
}

$pythonHome = (& $python -c 'import sys; print(sys.base_prefix)').Trim()
if ($LASTEXITCODE -ne 0 -or -not (Test-Path (Join-Path $pythonHome 'python.exe'))) {
    throw "Could not locate the base Python installation used by $python."
}
Remove-Item -LiteralPath $pythonRuntime -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $pythonRuntime | Out-Null
Get-ChildItem $pythonHome -File | Where-Object { $_.Name -match '^(pythonw?\.exe|python.*\.dll|vcruntime.*\.dll)$' } |
    Copy-Item -Destination $pythonRuntime -Force
foreach ($directory in @('DLLs', 'Lib')) {
    if (-not (Test-Path (Join-Path $pythonHome $directory))) { throw "Python runtime directory is missing: $directory" }
    Copy-Item -LiteralPath (Join-Path $pythonHome $directory) -Destination (Join-Path $pythonRuntime $directory) -Recurse -Force
}
$pythonSitePackages = Join-Path $pythonRuntime 'Lib\site-packages'
New-Item -ItemType Directory -Force -Path $pythonSitePackages | Out-Null
Copy-Item -Path (Join-Path $venv 'Lib\site-packages\*') -Destination $pythonSitePackages -Recurse -Force
$pythonDll = Get-ChildItem $pythonRuntime -Filter 'python*.dll' | Where-Object Name -Match '^python3\d+\.dll$' | Select-Object -First 1
if (-not $pythonDll) { throw 'The Python runtime DLL was not found.' }
$pthFile = Join-Path $pythonRuntime ($pythonDll.BaseName + '._pth')
[System.IO.File]::WriteAllLines($pthFile, @('Lib', 'DLLs', 'Lib\site-packages', 'import site'))
& (Join-Path $pythonRuntime 'python.exe') -c 'import pymupdf, docx, pytesseract, PIL; print(1)'
if ($LASTEXITCODE -ne 0) { throw 'The relocatable Python runtime failed import verification.' }

$env:TRIANGULUM_PYTHON_EXE = $python
$env:TRIANGULUM_TESSERACT_EXE = Join-Path $tesseractHome 'tesseract.exe'
$env:TESSDATA_PREFIX = $dataDir
& $python -c 'import pymupdf, docx, pytesseract, PIL; print(1)'
if ($LASTEXITCODE -ne 0) { throw 'Python dependency verification failed.' }
Write-Host 'Python extraction modules: OK'
& $env:TRIANGULUM_TESSERACT_EXE --tessdata-dir $dataDir --list-langs
if ($LASTEXITCODE -ne 0) { throw 'Tesseract or traineddata verification failed.' }
Write-Host "Offline backend is ready. Development Python: $python"
Write-Host "Relocatable app Python: $(Join-Path $pythonRuntime 'python.exe')"
Write-Host "Tesseract: $env:TRIANGULUM_TESSERACT_EXE"
Write-Host 'Local extraction and SAPI speech work offline. Optional Edge neural voices are installed separately from the app.'
