[CmdletBinding()]
param(
    [Parameter(Mandatory = $false)]
    [string] $AppPath = 'D:\TriangulumSpeech\publish\TriangulumSpeech.exe'
)

$ErrorActionPreference = 'Stop'
$resolved = (Resolve-Path -LiteralPath $AppPath -ErrorAction Stop).Path
$extensions = @('.txt', '.md', '.log', '.csv', '.pdf', '.docx', '.jpg', '.jpeg', '.png', '.bmp', '.webp', '.tif', '.tiff')
$verbName = 'TriangulumSpeech.ConvertToSpeech'
$menuText = 'Convert to Speech (Offline)'
$commandLine = '"{0}" "%1"' -f $resolved

foreach ($extension in $extensions) {
    $verbPath = "Registry::HKEY_CURRENT_USER\Software\Classes\SystemFileAssociations\$extension\shell\$verbName"
    New-Item -Path $verbPath -Force | Out-Null
    Set-Item -Path $verbPath -Value $menuText
    Set-ItemProperty -Path $verbPath -Name 'Icon' -Value "$resolved,0"
    Set-ItemProperty -Path $verbPath -Name 'Position' -Value 'Top'
    Set-ItemProperty -Path $verbPath -Name 'MultiSelectModel' -Value 'Single'
    $commandPath = Join-Path $verbPath 'command'
    New-Item -Path $commandPath -Force | Out-Null
    Set-Item -Path $commandPath -Value $commandLine
}

Write-Host "Registered '$menuText' (Position=Top) for $($extensions -join ', ') in the current user's context menu."
Write-Host 'Restart File Explorer or sign out and back in if the menu does not refresh immediately.'
