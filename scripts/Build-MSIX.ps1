[CmdletBinding()]
param(
    [string] $Publisher = 'CN=Anaf Ibn Shahibul',
    [switch] $CreateDevelopmentCertificate,
    [switch] $ForceNewCertificate,
    [switch] $SkipBuild
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$stage = 'D:\TriangulumSpeech\msix-stage'
$publish = 'D:\TriangulumSpeech\publish'
$outDir = 'D:\TriangulumSpeech\msix'
New-Item -ItemType Directory -Force -Path $stage, $outDir | Out-Null

if (-not $SkipBuild) {
    & (Join-Path $PSScriptRoot 'Build.ps1') -Configuration Release
}

if (-not (Test-Path (Join-Path $publish 'TriangulumSpeech.exe'))) {
    throw "Publish output missing. Run scripts\Build.ps1 first; expected $publish\TriangulumSpeech.exe"
}
$shellExtSource = Join-Path $publish 'TriangulumShellExt.dll'
if (-not (Test-Path -LiteralPath $shellExtSource)) {
    $fallbackShellExt = Join-Path $root 'src\TriangulumShellExt\bin\x64\TriangulumShellExt.dll'
    if (Test-Path -LiteralPath $fallbackShellExt) {
        Copy-Item -LiteralPath $fallbackShellExt -Destination $shellExtSource -Force
    }
    else {
        throw "Shell extension missing: $shellExtSource. Run src\TriangulumShellExt\Build-ShellExt.ps1 first."
    }
}

Remove-Item -LiteralPath $stage -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $stage, (Join-Path $stage 'Assets'), (Join-Path $stage 'backend') | Out-Null
Copy-Item -Path (Join-Path $publish '*') -Destination $stage -Recurse -Force
Remove-Item -Path (Join-Path $stage '*.pdb') -Force -ErrorAction SilentlyContinue
Copy-Item -LiteralPath (Join-Path $root 'backend\extract_text.py') -Destination (Join-Path $stage 'backend\extract_text.py') -Force
Copy-Item -LiteralPath (Join-Path $root 'Packaging\Package.appxmanifest') -Destination (Join-Path $stage 'AppxManifest.xml') -Force

[xml] $manifest = Get-Content -LiteralPath (Join-Path $stage 'AppxManifest.xml')
$manifest.Package.Identity.Publisher = $Publisher
$manifest.Package.Identity.Version = '1.0.0.0'
$manifest.Package.Properties.PublisherDisplayName = 'Anaf Ibn Shahibul'
$manifest.Package.Applications.Application.Executable = 'TriangulumSpeech.exe'
$manifest.Save((Join-Path $stage 'AppxManifest.xml'))

Add-Type -AssemblyName System.Drawing
function New-TriangulumLogo([string] $Path, [int] $Size) {
    $bitmap = [System.Drawing.Bitmap]::new($Size, $Size)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.Clear([System.Drawing.Color]::FromArgb(17, 24, 39))
    $rect = [System.Drawing.RectangleF]::new($Size * .12, $Size * .12, $Size * .76, $Size * .76)
    $brush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(41, 36, 72))
    $graphics.FillEllipse($brush, $rect)
    $font = [System.Drawing.Font]::new('Segoe UI Symbol', $Size * .44, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $star = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(181, 169, 255))
    $sf = [System.Drawing.StringFormat]::new()
    $sf.Alignment = [System.Drawing.StringAlignment]::Center
    $sf.LineAlignment = [System.Drawing.StringAlignment]::Center
    $graphics.DrawString('✦', $font, $star, [System.Drawing.RectangleF]::new(0, 0, $Size, $Size), $sf)
    $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    $sf.Dispose(); $star.Dispose(); $font.Dispose(); $brush.Dispose(); $graphics.Dispose(); $bitmap.Dispose()
}
New-TriangulumLogo (Join-Path $stage 'Assets\StoreLogo.png') 50
New-TriangulumLogo (Join-Path $stage 'Assets\Square150x150Logo.png') 150
New-TriangulumLogo (Join-Path $stage 'Assets\Square44x44Logo.png') 44

function Find-SdkTool([string] $ToolName) {
    $cmd = Get-Command $ToolName -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    foreach ($searchRoot in @('D:\WindowsSDK-BuildTools\bin', 'C:\Program Files (x86)\Windows Kits\10\bin')) {
        $candidate = Get-ChildItem $searchRoot -Filter $ToolName -Recurse -ErrorAction SilentlyContinue |
            Where-Object FullName -Match ("\\x64\\" + [regex]::Escape($ToolName) + '$') |
            Sort-Object FullName -Descending | Select-Object -First 1
        if ($candidate) { return $candidate.FullName }
    }
    throw "$ToolName was not found. Run Setup-MSIXTools.ps1 or install the Windows SDK."
}

$makeAppxPath = Find-SdkTool 'MakeAppx.exe'
$package = Join-Path $outDir 'TriangulumSpeech.msix'
& $makeAppxPath pack /d $stage /p $package /o
if ($LASTEXITCODE -ne 0) { throw 'MakeAppx packaging failed.' }

if ($CreateDevelopmentCertificate) {
    $now = Get-Date
    $cert = $null
    if (-not $ForceNewCertificate) {
        $cert = Get-ChildItem 'Cert:\CurrentUser\My' |
            Where-Object { $_.Subject -eq $Publisher -and $_.HasPrivateKey -and $_.NotAfter -gt $now.AddDays(1) } |
            Sort-Object NotAfter -Descending | Select-Object -First 1
    }
    if (-not $cert) {
        $cert = New-SelfSignedCertificate -Type Custom -Subject $Publisher -KeyUsage DigitalSignature `
            -FriendlyName 'Triangulum Speech 1.0.0 MSIX Development' `
            -CertStoreLocation 'Cert:\CurrentUser\My' `
            -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3')
        Write-Host "Created new development certificate: $($cert.Thumbprint)"
    }
    else {
        Write-Host "Reusing existing development certificate: $($cert.Thumbprint)"
    }

    $cer = Join-Path $outDir 'TriangulumSpeech-Dev.cer'
    Export-Certificate -Cert $cert -FilePath $cer | Out-Null
    $signToolPath = Find-SdkTool 'SignTool.exe'
    & $signToolPath sign /fd SHA256 /sha1 $cert.Thumbprint $package
    if ($LASTEXITCODE -ne 0) { throw 'Signing the MSIX with the development certificate failed.' }

    Copy-Item -LiteralPath $package -Destination (Join-Path $root 'TriangulumSpeech-1.0.0.msix') -Force
    Copy-Item -LiteralPath $cer -Destination (Join-Path $root 'TriangulumSpeech-1.0.0-Dev.cer') -Force
    Write-Host "Signed development MSIX: $package"
    Write-Host "Public development certificate: $cer"
}
else {
    Write-Host "Unsigned MSIX created at $package. Sign with your organization's trusted code-signing certificate before distribution."
}
