[CmdletBinding()]
param(
    [string] $PackagePath = (Join-Path $PSScriptRoot 'TriangulumSpeech-1.1.0.2.msix'),
    [string] $DevelopmentCertificate = (Join-Path $PSScriptRoot 'TriangulumSpeech-1.1.0.2-Dev.cer')
)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $PackagePath)) { throw "MSIX not found: $PackagePath" }
if (-not (Test-Path -LiteralPath $DevelopmentCertificate)) { throw "Certificate not found: $DevelopmentCertificate" }
foreach ($store in @('Cert:\CurrentUser\Root', 'Cert:\CurrentUser\TrustedPeople')) {
    Import-Certificate -FilePath $DevelopmentCertificate -CertStoreLocation $store | Out-Null
}
Add-AppxPackage -Path (Resolve-Path -LiteralPath $PackagePath).Path -ForceApplicationShutdown
Write-Host 'Triangulum Speech 1.1.0.2 installed for the current Windows user.'
