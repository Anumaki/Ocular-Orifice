$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$version = [regex]::Match((Get-Content "$root/source/Core.cs" -Raw), 'Version="([0-9.]+)"').Groups[1].Value
if (!$version) { throw 'Missing application version' }
$setup = Join-Path $root "dist/release/Ocular-Orifice-$version-Setup.exe"
$target = Join-Path $env:RUNNER_TEMP 'OcularInstallerSmoke'
New-Item $target -ItemType Directory -Force | Out-Null
# Prevent network/onboarding work when the silent installer launches the GUI.
$settings = '{"AutoUpdate":false,"AutoAppUpdate":false,"AutoPreview":false,"ExtensionGuideShown":true,"DownloadFolder":"","Language":"en"}'
[IO.File]::WriteAllText((Join-Path $target 'settings.json'), $settings)
New-Item (Join-Path $target 'Downloads') -ItemType Directory -Force | Out-Null
Set-Content (Join-Path $target 'Downloads/preserve.txt') 'existing download'
$installerArguments = @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/TASKS=',('/DIR="'+$target+'"'))
$process = Start-Process -FilePath $setup -ArgumentList $installerArguments -PassThru
if (!$process.WaitForExit(120000)) { $process.Kill(); throw 'Installer did not exit within two minutes' }
if ($process.ExitCode -ne 0) { throw "Installer exit code: $($process.ExitCode)" }
try {
    foreach ($name in @('OcularOrifice.exe','OcularOrificeHost.exe','update-source.txt')) {
        if (!(Test-Path (Join-Path $target $name))) { throw "Installer omitted $name" }
    }
    if ((Get-FileHash "$target/OcularOrifice.exe").Hash -ne (Get-FileHash "$root/OcularOrifice.exe").Hash) { throw 'Installed EXE differs from tested build' }
    if ((Get-Content "$target/settings.json" -Raw) -ne $settings) { throw 'Existing settings were overwritten' }
    if ((Get-Content "$target/Downloads/preserve.txt").Trim() -ne 'existing download') { throw 'Existing downloads were changed' }
    if ((Get-Content "$target/update-source.txt").Trim() -ne 'https://raw.githubusercontent.com/Anumaki/Ocular-Orifice/main/latest.json') { throw 'Incorrect update source' }
    Write-Host 'PASS installer contents, settings preservation, downloads preservation and update source'
} finally {
    Get-Process OcularOrifice -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
}
