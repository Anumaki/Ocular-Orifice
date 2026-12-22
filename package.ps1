$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
& "$root\build.ps1"
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
& "$root\test.ps1"
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }

$dist = Join-Path $root 'dist'
$name = 'Ocular-Orifice-1.5.4-portable-win64'
$stage = Join-Path $dist $name
$zip = Join-Path $dist ($name + '.zip')
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
if (Test-Path $zip) { Remove-Item $zip -Force }
New-Item -ItemType Directory -Force -Path $stage | Out-Null

$files = @(
  'OcularOrifice.exe',
  'OcularOrificeHost.exe',
  'README-END-USER.txt',
  'LICENSE.txt',
  'update-source.txt',
  'GITHUB-RELEASES-SETUP.txt',
  'Install-Browser-Integration.cmd',
  'Install-Browser-Integration.ps1',
  'Uninstall-Browser-Integration.cmd',
  'Uninstall-Browser-Integration.ps1'
)
foreach ($file in $files) { Copy-Item (Join-Path $root $file) $stage -Force }
if (Test-Path (Join-Path $stage 'README-END-USER.txt')) { Move-Item (Join-Path $stage 'README-END-USER.txt') (Join-Path $stage 'README.txt') -Force }
Copy-Item (Join-Path $root 'browser-extension') (Join-Path $stage 'browser-extension') -Recurse -Force
Copy-Item (Join-Path $root 'help') (Join-Path $stage 'help') -Recurse -Force
New-Item -ItemType Directory -Force -Path (Join-Path $stage 'Downloads') | Out-Null
Set-Content -LiteralPath (Join-Path $stage 'Downloads\.keep') -Value '' -Encoding Ascii
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal
Write-Host ''
Write-Host "Portable ZIP: $zip" -ForegroundColor Green
