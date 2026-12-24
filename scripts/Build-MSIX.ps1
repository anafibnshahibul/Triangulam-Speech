[CmdletBinding()]
param(
    [string] $Publisher = 'CN=Anaf Ibn Shahibul',
    [ValidatePattern('^\d+\.\d+\.\d+\.\d+$')]
    [string] $PackageVersion = '1.1.0.1',
    [string] $PublishPath,
    [string] $PackagePath,
    [switch] $CreateDevelopmentCertificate,
    [switch] $ForceNewCertificate,
    [switch] $Force,
    [switch] $SkipBuild
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$buildRoot = Join-Path $root '.build'
$stage = Join-Path $buildRoot 'msix-stage'
if (-not $PublishPath) { $PublishPath = Join-Path $buildRoot 'publish' }
if (-not $PackagePath) {
    $PackagePath = Join-Path $root "TriangulumSpeech-$PackageVersion.msix"
}
$PublishPath = [System.IO.Path]::GetFullPath($PublishPath)
$PackagePath = [System.IO.Path]::GetFullPath($PackagePath)
New-Item -ItemType Directory -Force -Path $stage, (Split-Path $PackagePath) | Out-Null

if (-not $SkipBuild) {
    & (Join-Path $PSScriptRoot 'Build.ps1') -Configuration Release -PublishPath $PublishPath
}

if (-not (Test-Path (Join-Path $PublishPath 'TriangulumSpeech.exe'))) {
    throw "Publish output missing. Run scripts\Build.ps1 first; expected $PublishPath\TriangulumSpeech.exe"
}
$shellExtSource = Join-Path $PublishPath 'TriangulumShellExt.dll'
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
Copy-Item -Path (Join-Path $PublishPath '*') -Destination $stage -Recurse -Force
Remove-Item -Path (Join-Path $stage '*.pdb') -Force -ErrorAction SilentlyContinue
Copy-Item -LiteralPath (Join-Path $root 'backend\extract_text.py') -Destination (Join-Path $stage 'backend\extract_text.py') -Force
Copy-Item -LiteralPath (Join-Path $root 'backend\edge_tts_backend.py') -Destination (Join-Path $stage 'backend\edge_tts_backend.py') -Force
Copy-Item -LiteralPath (Join-Path $root 'THIRD-PARTY-NOTICES.md') -Destination (Join-Path $stage 'THIRD-PARTY-NOTICES.md') -Force
Copy-Item -LiteralPath (Join-Path $root 'Packaging\Package.appxmanifest') -Destination (Join-Path $stage 'AppxManifest.xml') -Force

[xml] $manifest = Get-Content -LiteralPath (Join-Path $stage 'AppxManifest.xml')
$manifest.Package.Identity.Publisher = $Publisher
$manifest.Package.Identity.Version = $PackageVersion
$manifest.Package.Properties.PublisherDisplayName = 'Anaf Ibn Shahibul'
$manifest.Package.Applications.Application.Executable = 'TriangulumSpeech.exe'
$manifest.Save((Join-Path $stage 'AppxManifest.xml'))

Add-Type -AssemblyName System.Drawing
function New-TriangulumLogo([string] $Path, [int] $Size) {
    $bitmap = [System.Drawing.Bitmap]::new($Size, $Size)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.Clear([System.Drawing.Color]::FromArgb(16, 24, 39))
    $panel = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(31, 41, 63))
    $paper = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(239, 242, 255))
    $fold = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(190, 196, 226))
    $accent = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(157, 148, 255), [Math]::Max(1, $Size * .055))
    $line = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(94, 103, 163))
    $graphics.FillEllipse($panel, [System.Drawing.RectangleF]::new($Size * .06, $Size * .06, $Size * .88, $Size * .88))
    $doc = [System.Drawing.RectangleF]::new($Size * .20, $Size * .17, $Size * .43, $Size * .68)
    $graphics.FillRectangle($paper, $doc)
    $graphics.DrawRectangle($accent, $doc.X, $doc.Y, $doc.Width, $doc.Height)
    $foldPoints = [System.Drawing.PointF[]]@(
        [System.Drawing.PointF]::new($Size * .49, $Size * .17),
        [System.Drawing.PointF]::new($Size * .63, $Size * .31),
        [System.Drawing.PointF]::new($Size * .49, $Size * .31)
    )
    $graphics.FillPolygon($fold, $foldPoints)
    foreach ($row in @(0.43, 0.53, 0.63)) {
        $graphics.FillRectangle($line, $Size * .29, $Size * $row, $Size * .23, [Math]::Max(1, $Size * .035))
    }
    $graphics.DrawArc($accent, $Size * .54, $Size * .32, $Size * .34, $Size * .38, -60, 120)
    $graphics.DrawArc($accent, $Size * .60, $Size * .39, $Size * .25, $Size * .24, -60, 120)
    $graphics.DrawLine($accent, $Size * .66, $Size * .49, $Size * .66, $Size * .59)
    $bitmap.Save($Path, [System.Drawing.Imaging.ImageFormat]::Png)
    $line.Dispose(); $accent.Dispose(); $fold.Dispose(); $paper.Dispose(); $panel.Dispose(); $graphics.Dispose(); $bitmap.Dispose()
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
$package = $PackagePath
if ((Test-Path -LiteralPath $package) -and -not $Force) {
    throw "Package already exists: $package. Use -Force to replace it."
}
$packArgs = @('pack', '/d', $stage, '/p', $package)
if ($Force) { $packArgs += '/o' }
& $makeAppxPath @packArgs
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
            -FriendlyName "Triangulum Speech $PackageVersion MSIX Development" `
            -CertStoreLocation 'Cert:\CurrentUser\My' `
            -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3')
        Write-Host "Created new development certificate: $($cert.Thumbprint)"
    }
    else {
        Write-Host "Reusing existing development certificate: $($cert.Thumbprint)"
    }

    $cer = Join-Path (Split-Path $package) "TriangulumSpeech-$PackageVersion-Dev.cer"
    Export-Certificate -Cert $cert -FilePath $cer -Force | Out-Null
    $signToolPath = Find-SdkTool 'SignTool.exe'
    & $signToolPath sign /fd SHA256 /sha1 $cert.Thumbprint $package
    if ($LASTEXITCODE -ne 0) { throw 'Signing the MSIX with the development certificate failed.' }

    Write-Host "Signed development MSIX: $package"
    Write-Host "Public development certificate: $cer"
}
else {
    Write-Host "Unsigned MSIX created at $package. Sign with your organization's trusted code-signing certificate before distribution."
}
