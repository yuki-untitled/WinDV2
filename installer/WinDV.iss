; WinDV installer (Inno Setup 6). Built by build\package.ps1, which passes:
;   /DAppVersion=2.1.0      shown to the user (may carry a -suffix on CI builds)
;   /DFileVersion=2.1.0     numeric, for the setup exe's version resource
;   /DArch=x64|x86
;   /DAppDir=<folder>       the WinUI app's output, without .pdb files
;   /DOutputDir=<folder>
;
; Installs per user by default (no admin prompt) into
; %LocalAppData%\Programs\WinDV3; the first page offers an all-users install.
; Spec: docs/spec/release-3.0.md
; The settings in HKCU\Software\Petr Mourek are shared with the MFC app and the
; original WinDV, so this script must never remove them on uninstall.

#ifndef AppVersion
  #error Pass /DAppVersion=...
#endif
#ifndef FileVersion
  #define FileVersion AppVersion
#endif
#ifndef Arch
  #error Pass /DArch=x64 or /DArch=x86
#endif
#ifndef AppDir
  #error Pass /DAppDir=... (the WinUI app's output folder)
#endif
#ifndef OutputDir
  #define OutputDir "..\dist"
#endif

[Setup]
; One AppId for both architectures: installing one replaces the other. It differs
; from WinDV 2's, so this installs next to it and never replaces it.
AppId={{F0FDC523-F2D0-46E1-934E-431747E776CF}
; "WinDV 3", so the Start menu and Settings > Apps tell it apart from an
; installed WinDV 2 or original WinDV.
AppName=WinDV 3
AppVersion={#AppVersion}
AppPublisher=yuki-untitled
AppPublisherURL=https://github.com/yuki-untitled/WinDV3
AppSupportURL=https://github.com/yuki-untitled/WinDV3/issues
AppUpdatesURL=https://github.com/yuki-untitled/WinDV3/releases
AppCopyright=Copyright (c) 2026 yuki-untitled and Makoto. Original WinDV (c) 2002-2003 Petr Mourek.
VersionInfoVersion={#FileVersion}
DefaultDirName={autopf}\WinDV3
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
MinVersion=10.0.19041
#if Arch == "x64"
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
#endif
CloseApplications=yes
WizardStyle=modern
SetupIconFile=..\ui\Assets\WinDV.ico
UninstallDisplayIcon={app}\WinDV.exe
UninstallDisplayName=WinDV 3
OutputDir={#OutputDir}
OutputBaseFilename=WinDV-{#AppVersion}-{#Arch}-Setup
Compression=lzma2/max
SolidCompression=yes

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#AppDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\WinDV 3"; Filename: "{app}\WinDV.exe"
Name: "{autodesktop}\WinDV 3"; Filename: "{app}\WinDV.exe"; Tasks: desktopicon

[Run]
; No skipifsilent: the self-update flow in ui/Services/UpdateInstaller.cs runs this
; installer silently and relies on it to relaunch WinDV once done.
Filename: "{app}\WinDV.exe"; Description: "{cm:LaunchProgram,WinDV 3}"; Flags: nowait postinstall
