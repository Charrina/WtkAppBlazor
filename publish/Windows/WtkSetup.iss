; Wird von publish.ps1 aufgerufen. Folgende Werte werden per ISCC /D übergeben:
;   MyAppVersion, PublishDir, OutputDir, OutputBaseName

#define MyAppName "WtkApp"
#define MyAppExeName "WtkApp.exe"

#ifndef MyAppVersion
  #define MyAppVersion "0.0.0"
#endif
#ifndef PublishDir
  #error "PublishDir muss per /DPublishDir=... übergeben werden."
#endif
#ifndef OutputDir
  #define OutputDir "output"
#endif
#ifndef OutputBaseName
  #define OutputBaseName "WtkSetup_" + MyAppVersion
#endif

[Setup]
AppId={{8E0B5C6A-3F4D-4B7E-9C21-5A7D2E9F1B34}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher=WtkApp
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
OutputDir={#OutputDir}
OutputBaseFilename={#OutputBaseName}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
UninstallDisplayIcon={app}\{#MyAppExeName}

[Languages]
Name: "german"; MessagesFile: "compiler:Languages\German.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent
