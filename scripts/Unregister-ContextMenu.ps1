$ErrorActionPreference = 'Stop'
$extensions = @('.txt', '.md', '.log', '.csv', '.pdf', '.docx', '.jpg', '.jpeg', '.png', '.bmp', '.webp', '.tif', '.tiff')
$verbName = 'TriangulumSpeech.ConvertToSpeech'
foreach ($extension in $extensions) {
    $verbPath = "Registry::HKEY_CURRENT_USER\Software\Classes\SystemFileAssociations\$extension\shell\$verbName"
    Remove-Item -LiteralPath $verbPath -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Host 'Removed the Triangulum Speech context-menu entry for the current user.'
