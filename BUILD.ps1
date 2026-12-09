$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
Push-Location $PSScriptRoot
try {
    & $compiler /nologo /target:winexe /win32icon:App.ico /out:Odyssey-Music.exe /r:lib\VGAudio.dll /r:lib\NAudio.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll Hutland.cs MusicWindow.cs GameMusicData.cs FallMusic.cs BatchMusic.cs PatchPackage.cs LoopEditor.cs MusicExtras.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
} finally { Pop-Location }
