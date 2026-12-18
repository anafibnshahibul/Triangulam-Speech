$ErrorActionPreference = 'Stop'
$package = 'D:\NuGet\Microsoft.Windows.SDK.BuildTools.10.0.28000.3231.nupkg'
$archive = 'D:\NuGet\Microsoft.Windows.SDK.BuildTools.10.0.28000.3231.zip'
$destination = 'D:\WindowsSDK-BuildTools'
New-Item -ItemType Directory -Force -Path 'D:\NuGet' | Out-Null
if (-not (Test-Path $package)) {
    Invoke-WebRequest -Uri 'https://www.nuget.org/api/v2/package/Microsoft.Windows.SDK.BuildTools/10.0.28000.3231' -OutFile $package
}
Copy-Item -LiteralPath $package -Destination $archive -Force
if (-not (Test-Path (Join-Path $destination 'bin'))) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($archive, $destination, $true)
}
$makeAppx = Get-ChildItem (Join-Path $destination 'bin') -Filter MakeAppx.exe -Recurse |
    Where-Object FullName -Match '\\x64\\MakeAppx\.exe$' | Select-Object -First 1
$signTool = Get-ChildItem (Join-Path $destination 'bin') -Filter SignTool.exe -Recurse |
    Where-Object FullName -Match '\\x64\\SignTool\.exe$' | Select-Object -First 1
if (-not $makeAppx -or -not $signTool) { throw 'The downloaded SDK package did not contain MakeAppx.exe and SignTool.exe.' }
Write-Host "MakeAppx: $($makeAppx.FullName)"
Write-Host "SignTool: $($signTool.FullName)"
