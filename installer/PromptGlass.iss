#define MyAppName "PromptGlass"
#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif

[Setup]
AppId={{9A8E8A36-2E6A-4F2D-8B9D-4E6C0C9F4A21}
AppName={#MyAppName}
AppVersion={#AppVersion}
AppPublisher=PromptGlass
AppPublisherURL=https://github.com/lundonrobinson/promptglass
AppSupportURL=https://github.com/lundonrobinson/promptglass/issues
AppUpdatesURL=https://github.com/lundonrobinson/promptglass/releases
DefaultDirName={localappdata}\Programs\PromptGlass
DefaultGroupName=PromptGlass
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64
ArchitecturesInstallIn64BitMode=x64
MinVersion=10.0.22621
OutputDir=..\dist
OutputBaseFilename=PromptGlass-Setup
SetupIconFile=..\src\app.ico
UninstallDisplayIcon={app}\PromptGlass.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
AppMutex=PromptGlass
Uninstallable=yes
UsePreviousAppDir=yes
VersionInfoVersion={#AppVersion}.0
VersionInfoProductVersion={#AppVersion}
LicenseFile=..\LICENSE

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; GroupDescription: "Additional shortcuts:"; Flags: unchecked

[Files]
Source: "..\dist\PromptGlass.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\PromptGlass"; Filename: "{app}\PromptGlass.exe"; WorkingDir: "{app}"
Name: "{autodesktop}\PromptGlass"; Filename: "{app}\PromptGlass.exe"; WorkingDir: "{app}"; Tasks: desktopicon

[UninstallDelete]
Type: files; Name: "{localappdata}\PromptGlass\improve.md"
Type: dirifempty; Name: "{localappdata}\PromptGlass"

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    RegDeleteValue(HKEY_CURRENT_USER,
      'Software\Microsoft\Windows\CurrentVersion\Run', 'PromptGlass');
  end;
end;
