#define MyAppName "Digitakt II Companion"
#define MyAppVersion "1.0.0"
#define MyAppPublisher "Digitakt II Companion"
#define MyAppExeName "DigitaktIICompanion.exe"

[Setup]
AppId={{B16B3B14-3A79-49BC-93DD-9B6A8BCF7001}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\Digitakt II Companion
DefaultGroupName={#MyAppName}
OutputDir=installer-output
OutputBaseFilename=DigitaktIICompanion-Setup-win-x64
ArchitecturesInstallIn64BitMode=x64
PrivilegesRequired=admin
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional icons:"; Flags: unchecked

[Files]
Source: "publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "Launch {#MyAppName}"; Flags: nowait postinstall skipifsilent
