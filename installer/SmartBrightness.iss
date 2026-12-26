#define Product "SmartBrightness"
#define MainExe "SmartBrightness.exe"
#define Version GetVersionNumbersString(PayloadDir + "\\" + MainExe)
[Setup]
AppId={{B67943E1-35E5-4188-BC20-24F71AE8F912}
AppName={#Product}
AppVersion={#ReleaseVersion}
VersionInfoVersion={#Version}
AppPublisher=Emre Can
AppPublisherURL=https://github.com/emrecan15/smart-brightness
AppMutex=Local\SmartBrightness.Running.8F6F0AC4
SetupMutex=Local\SmartBrightness.Setup.8F6F0AC4
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
DefaultDirName={localappdata}\Programs\{#Product}
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableWelcomePage=no
WizardStyle=modern
SetupIconFile=..\SmartBrightness\SmartBrightness.ico
UninstallDisplayIcon={app}\{#MainExe}
OutputBaseFilename=SmartBrightness-Setup-{#ReleaseVersion}-x64
Compression=lzma2/normal
SolidCompression=yes
CloseApplications=no
RestartApplications=no
ChangesAssociations=no

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PayloadDir}\{#MainExe}"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PayloadDir}\LICENSE.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\{#Product}"; Filename: "{app}\{#MainExe}"
Name: "{userdesktop}\{#Product}"; Filename: "{app}\{#MainExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MainExe}"; Description: "{cm:LaunchProgram,{#Product}}"; Flags: nowait postinstall skipifsilent

[Code]
procedure CurUninstallStepChanged(Step: TUninstallStep);
var
  Value, Expected: string;
begin
  if Step <> usUninstall then Exit;
  Expected := '"' + ExpandConstant('{app}\{#MainExe}') + '" --startup';
  // A portable copy may own the Run entry. Only remove our own command.
  if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', '{#Product}', Value)
     and (CompareText(Value, Expected) = 0) then
    RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', '{#Product}');
end;
