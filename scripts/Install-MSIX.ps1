[CmdletBinding()]
param(
    [string] $PackagePath = (Join-Path $PSScriptRoot '..\TriangulumSpeech-1.1.0.0.msix'),
    [string] $DevelopmentCertificate = (Join-Path $PSScriptRoot '..\TriangulumSpeech-1.1.0.0-Dev.cer'),
    [string] $InstallDrive
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $PackagePath)) { throw "MSIX not found: $PackagePath" }
if (Test-Path -LiteralPath $DevelopmentCertificate) {
    Import-Certificate -FilePath $DevelopmentCertificate -CertStoreLocation 'Cert:\CurrentUser\Root' | Out-Null
}
else { throw "Development certificate not found: $DevelopmentCertificate. Import the trusted signing certificate first." }
$certificate = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new((Resolve-Path -LiteralPath $DevelopmentCertificate).Path)
$machineTrust = Get-ChildItem 'Cert:\LocalMachine\Root' | Where-Object Thumbprint -EQ $certificate.Thumbprint
$machinePublisherTrust = Get-ChildItem 'Cert:\LocalMachine\TrustedPeople' | Where-Object Thumbprint -EQ $certificate.Thumbprint
if (-not $machineTrust -and -not $machinePublisherTrust) {
    throw "Windows package deployment requires the development certificate in LocalMachine Root or TrustedPeople. Open an Administrator PowerShell and run: .\scripts\Trust-DevCertificate.ps1 -CertificatePath '$DevelopmentCertificate' ; then retry. For production, use your organization's trusted signer instead."
}
try {
    $existing = Get-AppxPackage -Name 'TriangulumSpeech' -ErrorAction SilentlyContinue
    if ($existing) {
        Write-Host "Removing previously installed $($existing.PackageFullName) before installing updated MSIX..."
        $existing | Remove-AppxPackage
    }
    $volumes = @(Get-AppxVolume | Where-Object { -not $_.IsOffline })
    if ($InstallDrive) {
        $driveRoot = [System.IO.Path]::GetPathRoot((Resolve-Path -LiteralPath $InstallDrive).Path)
        $volume = $volumes | Where-Object { [System.IO.Path]::GetPathRoot($_.PackageStorePath) -eq $driveRoot } | Select-Object -First 1
        if (-not $volume) { throw "Windows has no registered MSIX package volume on $driveRoot. Register it in Windows Settings > System > Storage > Advanced storage settings > Where new content is saved, or use Add-AppxVolume first." }
        Add-AppxPackage -Path $PackagePath -Volume $volume
    }
    else {
        if ($volumes.Count -gt 1) {
            Write-Host 'Select the drive for this MSIX. Windows will manage files under its protected WindowsApps folder.'
            for ($index = 0; $index -lt $volumes.Count; $index++) {
                Write-Host ("[{0}] {1}" -f ($index + 1), $volumes[$index].PackageStorePath)
            }
            $choice = Read-Host "Choose a volume (1-$($volumes.Count))"
            $selectedIndex = 0
            if (-not [int]::TryParse($choice, [ref]$selectedIndex) -or $selectedIndex -lt 1 -or $selectedIndex -gt $volumes.Count) {
                throw 'Invalid package-volume selection. Run again and enter one of the displayed numbers.'
            }
            Add-AppxPackage -Path $PackagePath -Volume $volumes[$selectedIndex - 1]
        }
        else {
            Add-AppxPackage -Path $PackagePath
        }
    }
}
catch {
    throw "MSIX installation failed. Confirm the publisher identity matches and that Windows allows sideloading. Details: $($_.Exception.Message)"
}
Write-Host 'Triangulum Speech 1.1.0.0 by Anaf Ibn Shahibul installed for the current Windows user.'
Write-Host 'Then run scripts\Register-Packaged-ContextMenu.ps1 to add the Explorer verb.'
Write-Host 'MSIX content is installed in WindowsApps on the selected volume; Windows does not support choosing an arbitrary folder.'
