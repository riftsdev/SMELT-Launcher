#define AppName "SMELT Launcher"
#define AppVersion "0.2.0"
#define AppExe "SMELT-Launcher.exe"
[Setup]
AppId={{C55B231C-36A2-4E60-9355-5D2903770AA8}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName=SMELT Launcher Alpha 0.2
AppPublisher=SMELT
AppPublisherURL=https://smelt.kg-digital-studio.workers.dev/
AppSupportURL=https://smelt.kg-digital-studio.workers.dev/
AppUpdatesURL=https://smelt.kg-digital-studio.workers.dev/#launcher-download
DefaultDirName={localappdata}\Programs\SMELT Launcher
DefaultGroupName=SMELT
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
MinVersion=10.0
OutputDir=release
OutputBaseFilename=SMELT-Setup
SetupIconFile=SMELT.ico
UninstallDisplayIcon={app}\{#AppExe}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
[Tasks]
Name: "desktopicon"; Description: "Criar um atalho na área de trabalho"; GroupDescription: "Atalhos adicionais:"; Flags: unchecked
[Files]
Source: "dist\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion
[Icons]
Name: "{group}\SMELT Launcher"; Filename: "{app}\{#AppExe}"
Name: "{group}\Desinstalar SMELT Launcher"; Filename: "{uninstallexe}"
Name: "{userdesktop}\SMELT Launcher"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon
[Run]
Filename: "{app}\{#AppExe}"; Description: "Abrir SMELT Launcher"; Flags: nowait postinstall skipifsilent
