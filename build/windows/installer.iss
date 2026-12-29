; Installeur Windows, compilé par package.sh avec Inno Setup.
; Il installe pour l'utilisateur seul, sans droits d'administrateur. La désinstallation garde la collection.

[Setup]
AppId={{5D0E6E8B-6B0B-4B57-9C0B-2F3C7C1D9A64}
AppName=RetroDeepInventory
AppVersion={#AppVersion}
AppPublisher=Micg
AppPublisherURL=https://github.com/grmic/RetroDeepInventory
DefaultDirName={autopf}\RetroDeepInventory
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
LicenseFile=..\..\LICENSE
SetupIconFile=..\icon\RetroDeepInventory.ico
UninstallDisplayIcon={app}\RetroDeepInventory.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
OutputDir=..\..\artifacts
OutputBaseFilename={#AppName}-installeur

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"

[Files]
; Sans ignoreversion, Windows garde les fichiers déjà installés de numéro égal ou supérieur.
Source: "..\..\artifacts\staging\win-x64\RetroDeepInventory\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Icons]
Name: "{autoprograms}\RetroDeepInventory"; Filename: "{app}\RetroDeepInventory.exe"
Name: "{autodesktop}\RetroDeepInventory"; Filename: "{app}\RetroDeepInventory.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\RetroDeepInventory.exe"; Description: "{cm:LaunchProgram,RetroDeepInventory}"; Flags: nowait postinstall skipifsilent
