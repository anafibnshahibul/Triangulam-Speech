#Requires -RunAsAdministrator
[CmdletBinding()]
param(
    [string] $CertificatePath = (Join-Path $PSScriptRoot '..\TriangulumSpeech-1.1.0.1-Dev.cer')
)
$ErrorActionPreference = 'Stop'
$resolved = (Resolve-Path -LiteralPath $CertificatePath -ErrorAction Stop).Path
$certificate = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new($resolved)
if ($certificate.Subject -ne 'CN=Anaf Ibn Shahibul' -or $certificate.Issuer -ne $certificate.Subject) {
    throw "This helper only trusts the expected self-signed Triangulum Speech development certificate. Found Subject='$($certificate.Subject)' Issuer='$($certificate.Issuer)'."
}
Import-Certificate -FilePath $resolved -CertStoreLocation 'Cert:\LocalMachine\Root' | Out-Null
Import-Certificate -FilePath $resolved -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null
Write-Host "Trusted the Triangulum Speech development signing certificate in LocalMachine\Root and LocalMachine\TrustedPeople: $($certificate.Thumbprint)"
Write-Warning 'Development-only trust: this grants this self-signed publisher trust on this PC. Do not do this for a certificate you did not build and verify yourself.'
