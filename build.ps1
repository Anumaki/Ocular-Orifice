$ErrorActionPreference = 'Stop'

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) {
    throw 'Potreban je Windows sa .NET Framework 4.x kompajlerom.'
}

$source = @(
    "$PSScriptRoot\source\Core.cs",
    "$PSScriptRoot\source\Localization.cs",
    "$PSScriptRoot\source\Models.cs",
    "$PSScriptRoot\source\UiStyle.cs",
    "$PSScriptRoot\source\SettingsForm.cs",
    "$PSScriptRoot\source\UpdateService.cs",
    "$PSScriptRoot\source\AboutForm.cs",
    "$PSScriptRoot\source\FirstRunForm.cs",
    "$PSScriptRoot\source\MainForm.cs",
    "$PSScriptRoot\source\Program.cs",
    "$PSScriptRoot\source\FolderPicker.cs"
)

$guiFinal  = Join-Path $PSScriptRoot 'OcularOrifice.exe'
$hostFinal = Join-Path $PSScriptRoot 'OcularOrificeHost.exe'
$guiTemp   = Join-Path $PSScriptRoot 'OcularOrifice.build.exe'
$hostTemp  = Join-Path $PSScriptRoot 'OcularOrificeHost.build.exe'

# Build to temporary filenames first. This lets the currently running app stay
# open while compilation happens; it is only closed for the final file swap.
Remove-Item -LiteralPath $guiTemp, $hostTemp -Force -ErrorAction SilentlyContinue

Write-Host 'Building Ocular Orifice GUI...' -ForegroundColor Cyan
& $compiler /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ `
    /win32icon:"$PSScriptRoot\assets\ocular.ico" `
    "/resource:$PSScriptRoot\assets\ocular.ico,AppIcon" "/resource:$PSScriptRoot\assets\ocular.png,BrandLogo" `
    "/resource:$PSScriptRoot\assets\brajko_about.jpg,BrajkoPhoto" `
    /out:"$guiTemp" `
    /reference:System.Web.Extensions.dll `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    /reference:System.Net.Http.dll `
    /reference:System.IO.Compression.dll `
    /reference:System.IO.Compression.FileSystem.dll `
    $source
if ($LASTEXITCODE -ne 0) {
    Remove-Item -LiteralPath $guiTemp -Force -ErrorAction SilentlyContinue
    throw 'GUI build nije uspeo.'
}

Write-Host 'Building browser native host...' -ForegroundColor Cyan
& $compiler /nologo /codepage:65001 /target:exe /platform:x64 /optimize+ `
    /out:"$hostTemp" `
    /reference:System.Web.Extensions.dll `
    "$PSScriptRoot\source\NativeHost.cs"
if ($LASTEXITCODE -ne 0) {
    Remove-Item -LiteralPath $guiTemp, $hostTemp -Force -ErrorAction SilentlyContinue
    throw 'Native Messaging host build nije uspeo.'
}

# The old EXEs may be locked if Ocular Orifice is currently open or if the
# browser has a native-host process alive. Close only at the replacement stage.
$running = @()
$running += Get-Process -Name 'OcularOrifice' -ErrorAction SilentlyContinue
$running += Get-Process -Name 'OcularOrificeHost' -ErrorAction SilentlyContinue

if ($running.Count -gt 0) {
    Write-Host 'Ocular Orifice je trenutno pokrenut. Zatvaram staru verziju radi nadogradnje...' -ForegroundColor Yellow
    $running | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 700
}

# Retry the replacement briefly in case Windows/OneDrive releases the handle a
# moment after the process exits.
function Replace-BuiltFile {
    param(
        [Parameter(Mandatory=$true)][string]$TempPath,
        [Parameter(Mandatory=$true)][string]$FinalPath
    )

    $lastError = $null
    for ($i = 0; $i -lt 10; $i++) {
        try {
            if (Test-Path -LiteralPath $FinalPath) {
                $item = Get-Item -LiteralPath $FinalPath -Force
                if ($item.IsReadOnly) { $item.IsReadOnly = $false }
                Remove-Item -LiteralPath $FinalPath -Force
            }
            Move-Item -LiteralPath $TempPath -Destination $FinalPath -Force
            return
        }
        catch {
            $lastError = $_
            Start-Sleep -Milliseconds 300
        }
    }

    throw "Ne mogu da zamenim '$FinalPath'. Zatvori Ocular Orifice/Explorer preview/antivirus koji drži fajl pa pokušaj ponovo. Poslednja greška: $lastError"
}

Replace-BuiltFile -TempPath $guiTemp  -FinalPath $guiFinal
Replace-BuiltFile -TempPath $hostTemp -FinalPath $hostFinal

Write-Host 'Gotovo: OcularOrifice.exe + OcularOrificeHost.exe' -ForegroundColor Green
