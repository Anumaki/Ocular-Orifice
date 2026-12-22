$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $root 'OcularOrifice.exe'
$hostExe = Join-Path $root 'OcularOrificeHost.exe'
$manifestDir = Join-Path $root 'browser-host'
$manifest = Join-Path $manifestDir 'com.ocularorifice.host.json'
$extensionId = 'gebjnlbidnfblgfehefaodflidhboalh'

if (!(Test-Path -LiteralPath $exe)) { throw "Nedostaje OcularOrifice.exe u $root" }
if (!(Test-Path -LiteralPath $hostExe)) { throw "Nedostaje OcularOrificeHost.exe. Aplikacioni host nije pronađen. Ponovo instaliraj ili rebuild-uj Ocular Orifice." }
New-Item -ItemType Directory -Force -Path $manifestDir | Out-Null

$nativeHostManifest = [ordered]@{
    name = 'com.ocularorifice.host'
    description = 'Ocular Orifice browser bridge'
    path = $hostExe
    type = 'stdio'
    allowed_origins = @("chrome-extension://$extensionId/")
}
$json = $nativeHostManifest | ConvertTo-Json -Depth 4
[System.IO.File]::WriteAllText($manifest, $json, (New-Object System.Text.UTF8Encoding($false)))

$chromeKey = 'HKCU:\Software\Google\Chrome\NativeMessagingHosts\com.ocularorifice.host'
$edgeKey = 'HKCU:\Software\Microsoft\Edge\NativeMessagingHosts\com.ocularorifice.host'
# Brave on Windows uses the Chrome native-messaging registration as well.
foreach ($key in @($chromeKey, $edgeKey)) {
    New-Item -Path $key -Force | Out-Null
    Set-Item -Path $key -Value $manifest
}

# Dodatni fallback: ocularorifice:// URL protocol (bez admin prava)
$protocol = 'HKCU:\Software\Classes\ocularorifice'
New-Item -Path $protocol -Force | Out-Null
Set-Item -Path $protocol -Value 'URL:Ocular Orifice Protocol'
New-ItemProperty -Path $protocol -Name 'URL Protocol' -Value '' -PropertyType String -Force | Out-Null
$commandKey = Join-Path $protocol 'shell\open\command'
New-Item -Path $commandKey -Force | Out-Null
Set-Item -Path $commandKey -Value ('"' + $exe + '" "%1"')

Write-Host ''
Write-Host 'Browser bridge je registrovan.' -ForegroundColor Green
Write-Host "Extension ID: $extensionId"
Write-Host 'Chrome: chrome://extensions  -> Developer mode -> Load unpacked -> browser-extension'
Write-Host 'Edge:   edge://extensions    -> Developer mode -> Load unpacked -> browser-extension'

Write-Host 'Brave:  brave://extensions/  -> Developer mode -> Load unpacked -> browser-extension'
