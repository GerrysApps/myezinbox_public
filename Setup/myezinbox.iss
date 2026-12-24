#define MyAppName "myezinbox"
#define MyAppVersion "20261217"
#define MyAppPublisher "Avox Technologies LLC"
#define MyAppURL "https://gerrysapps.com"
#define MyAppExeName "myezinbox.exe"

; myezinbox-installer.exe /LOG="install.log"

[Setup]
; (To generate a new GUID, click Tools | Generate GUID inside the IDE.)
AppId={{5B7D5341-B542-40AD-85CE-4671AD4B1FBD}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\myezinbox
DisableProgramGroupPage=yes
; fix? UninstallPreviousVersions=yes

PrivilegesRequired=lowest
OutputBaseFilename=myezinbox-installer
Compression=lzma
SolidCompression=yes
WizardStyle=modern

;[Code]
;procedure InitializeWizard;
;begin
;  MsgBox(ExpandConstant('{localappdata}'), mbInformation, MB_OK);
;end;

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]                         
; DELETE the *.pdb file, it is for reverse engineering!
; NOTE: Don't use "Flags: ignoreversion" on any shared system files

Source: "..\bin\x64\Release\net10.0-windows10.0.17763.0\*"; DestDir: "{localappdata}\Programs\myezinbox"; Flags: recursesubdirs ignoreversion
Source: "..\wwwroot\*"; DestDir: "{commonappdata}\myezinbox\wwwroot"; Flags: recursesubdirs ignoreversion

[Icons]
; start menu:
Name: "{autoprograms}\{#MyAppName}"; Filename: "{localappdata}\Programs\{#MyAppName}\{#MyAppExeName}"

; desktop:
Name: "{autodesktop}\{#MyAppName}"; Filename: "{localappdata}\Programs\{#MyAppName}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{localappdata}\Programs\{#MyAppName}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent
