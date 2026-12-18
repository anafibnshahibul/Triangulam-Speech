$ErrorActionPreference = 'Stop'
Get-AppxPackage -Name 'TriangulumSpeech' | Remove-AppxPackage
Write-Host 'Triangulum Speech MSIX removed for the current Windows user.'
