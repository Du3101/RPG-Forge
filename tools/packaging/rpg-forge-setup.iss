; Inno Setup 6 definition for RPG Forge (codinome provisório) — Windows x64 MVP
#ifndef MyAppVersion
  #define MyAppVersion "0.3.0-mvp"
#endif
#ifndef StagingDir
  #define StagingDir "..\..\dist\staging"
#endif
#ifndef OutputDir
  #define OutputDir "..\..\dist"
#endif

[Setup]
AppId={{8F64D43A-7E1B-4C9B-9E32-2B08F9C5D301}
AppName=RPG Forge
AppVersion={#MyAppVersion}
AppPublisher=RPG Forge
DefaultDirName={localappdata}\Programs\RPG Forge
DefaultGroupName=RPG Forge
OutputDir={#OutputDir}
OutputBaseFilename=RPG-Forge-{#MyAppVersion}-win-x64-setup
Compression=lzma2/normal
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\RpgForge.exe
DisableProgramGroupPage=yes

[Languages]
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#StagingDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\RPG Forge"; Filename: "{app}\RpgForge.exe"
Name: "{autodesktop}\RPG Forge"; Filename: "{app}\RpgForge.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\RpgForge.exe"; Description: "{cm:LaunchProgram,RPG Forge}"; Flags: nowait postinstall skipifsilent
