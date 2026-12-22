$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$testDir = Join-Path $PSScriptRoot 'test-work'
New-Item -ItemType Directory -Force -Path $testDir | Out-Null
$source = @(
  "$PSScriptRoot\source\Core.cs",
  "$PSScriptRoot\source\Localization.cs",
  "$PSScriptRoot\source\UiStyle.cs",
  "$PSScriptRoot\source\Models.cs",
  "$PSScriptRoot\source\SettingsForm.cs",
  "$PSScriptRoot\source\UpdateService.cs",
  "$PSScriptRoot\source\AboutForm.cs",
  "$PSScriptRoot\source\FirstRunForm.cs",
  "$PSScriptRoot\source\MainForm.cs",
  "$PSScriptRoot\source\Program.cs",
  "$PSScriptRoot\source\FolderPicker.cs",
  "$PSScriptRoot\source\Tests.cs"
)
& $compiler /nologo /codepage:65001 /target:exe /platform:x64 /main:Tests "/resource:$PSScriptRoot\assets\ocular.ico,AppIcon" "/resource:$PSScriptRoot\assets\ocular.png,BrandLogo" /out:"$testDir\Tests.exe" /reference:System.Web.Extensions.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Net.Http.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll $source
if ($LASTEXITCODE -ne 0) { throw 'Test build failed' }
& "$testDir\Tests.exe" @args
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
