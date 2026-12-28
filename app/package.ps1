# Builds ControlDeck.exe and then ControlDeckSetup.exe, the single file to take to another PC.
$ErrorActionPreference = 'Stop'
$app = $PSScriptRoot; $root = Split-Path $app; $fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
cmd /c "`"$app\build.cmd`" < nul"; if ($LASTEXITCODE) { throw 'build failed' }
$tmp = Join-Path ([IO.Path]::GetTempPath()) ('deck-' + [Guid]::NewGuid()); $p = "$tmp\payload"
try {
  New-Item -ItemType Directory "$p\runtime" -Force | Out-Null
  # Named one by one, so personal files (data, buttons.json) can never slip in.
  foreach ($f in 'ControlDeck.exe', 'server.js', 'claude-usage.js') { Copy-Item "$root\$f" $p }
  New-Item -ItemType Directory "$p\public" | Out-Null
  foreach ($f in 'index.html', 'icon.png', 'youtube.svg', 'vazirmatn.ttf', 'games.js') { Copy-Item "$root\public\$f" "$p\public" }
  Copy-Item "$env:ProgramFiles\nodejs\node.exe" "$p\runtime"
  foreach ($f in 'node-license.txt', 'vazirmatn-license.txt') { Copy-Item "$app\$f" "$p\runtime" }
  Copy-Item "$root\LICENSE" "$p\runtime\license.txt"
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  [IO.Compression.ZipFile]::CreateFromDirectory($p, "$tmp\payload.zip", 'Optimal', $false)
  & "$fw\csc.exe" /nologo /utf8output /codepage:65001 /target:winexe /platform:x64 /optimize "/win32icon:$app\icon.ico" "/out:$root\ControlDeckSetup.exe" "/resource:$app\Setup.xaml,Setup.xaml" "/resource:$root\public\icon.png,icon.png" "/resource:$tmp\payload.zip,payload.zip" "/lib:$fw\WPF" /r:PresentationFramework.dll /r:PresentationCore.dll /r:WindowsBase.dll /r:System.Xaml.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll "$app\Setup.cs"
  if ($LASTEXITCODE) { throw 'setup build failed' }
  '{0}  {1:N0} MB' -f "$root\ControlDeckSetup.exe", ((Get-Item "$root\ControlDeckSetup.exe").Length / 1MB)
} finally { if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force } }
