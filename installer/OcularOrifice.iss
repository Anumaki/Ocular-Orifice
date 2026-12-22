#define MyAppName "Ocular Orifice"
#define MyAppVersion "1.5.4"
#define MyAppPublisher "Milan Petkovic"
#define MyAppExeName "OcularOrifice.exe"

[Setup]
AppId={{D8B698C6-CA1E-4A31-A9D1-7E634453CB59}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\Ocular Orifice
DefaultGroupName=Ocular Orifice
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\dist\release
OutputBaseFilename=Ocular-Orifice-1.5.4-Setup
SetupIconFile=..\assets\ocular.ico
UninstallDisplayIcon={app}\OcularOrifice.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=yes
ChangesAssociations=yes
VersionInfoVersion=1.5.4.0
VersionInfoProductName=Ocular Orifice
VersionInfoProductVersion=1.5.4.0
VersionInfoCompany=Milan Petkovic
VersionInfoDescription=Ocular Orifice YouTube downloader

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Shortcuts:"; Flags: unchecked
Name: "browserintegration"; Description: "Register Chrome / Edge / Brave browser bridge"; GroupDescription: "Browser integration:"; Flags: checkedonce

[Files]
Source: "..\OcularOrifice.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\OcularOrificeHost.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\README-END-USER.txt"; DestDir: "{app}"; DestName: "README.txt"; Flags: ignoreversion
Source: "..\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\update-source.txt"; DestDir: "{app}"; Flags: ignoreversion onlyifdoesntexist
Source: "..\Install-Browser-Integration.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Uninstall-Browser-Integration.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\browser-extension\*"; DestDir: "{app}\browser-extension"; Flags: ignoreversion recursesubdirs createallsubdirs

Source: "..\help\*"; DestDir: "{app}\help"; Flags: ignoreversion recursesubdirs createallsubdirs

[Dirs]
Name: "{app}\Downloads"

[Icons]
Name: "{group}\Ocular Orifice"; Filename: "{app}\OcularOrifice.exe"; WorkingDir: "{app}"
Name: "{group}\Uninstall Ocular Orifice"; Filename: "{uninstallexe}"
Name: "{autodesktop}\Ocular Orifice"; Filename: "{app}\OcularOrifice.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\Install-Browser-Integration.ps1"""; WorkingDir: "{app}"; Flags: runhidden waituntilterminated; Tasks: browserintegration
Filename: "{app}\OcularOrifice.exe"; Parameters: "--first-run"; Description: "Launch Ocular Orifice"; Flags: nowait postinstall skipifsilent
Filename: "{app}\OcularOrifice.exe"; Description: "Launch Ocular Orifice"; Flags: nowait skipifnotsilent

[UninstallRun]
Filename: "powershell.exe"; Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\Uninstall-Browser-Integration.ps1"""; WorkingDir: "{app}"; Flags: runhidden waituntilterminated; RunOnceId: "RemoveBrowserIntegration"

[UninstallDelete]
Type: filesandordirs; Name: "{app}\bin"
Type: filesandordirs; Name: "{app}\provider"
Type: filesandordirs; Name: "{app}\.setup-*"
Type: filesandordirs; Name: "{app}\.provider-*"

[InstallDelete]
Type: files; Name: "{app}\help\browser-extension\0001.png"
Type: files; Name: "{app}\help\browser-extension\0005.png"
Type: files; Name: "{app}\help\browser-extension\GUIDE-es.txt"
Type: files; Name: "{app}\help\browser-extension\GUIDE-fr.txt"
