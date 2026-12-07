#define MyAppName "Church Offering Manager"
#ifndef MyAppVersion
  #define MyAppVersion "1.2.1"
#endif
#define MyAppPublisher "Church Offering Manager"
#define MyAppExeName "ChurchOfferingManager.Desktop.exe"
#ifndef PublishDir
  #define PublishDir "..\artifacts\publish"
#endif
#ifndef WebViewInstaller
  #define WebViewInstaller "..\Prerequisites\MicrosoftEdgeWebView2Setup.exe"
#endif
#define DoubleAmp(Value) StringChange(Value, "&", "&&")

[Setup]
AppId={{C10D3774-2DD2-454C-84CD-5CC1F148BA50}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
PrivilegesRequired=admin
DisableProgramGroupPage=yes
OutputDir=..\artifacts\installer
OutputBaseFilename=ChurchOfferingManagerSetup
SetupIconFile=..\ChurchOfferingManager.Desktop\ChurchOfferingManager.ico
SolidCompression=yes
WizardStyle=modern dynamic

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Dirs]
; Uploaded logos are data, not program files. Preserve them during upgrades and uninstall.
Name: "{app}\wwwroot\uploads"; Permissions: users-modify; Flags: uninsneveruninstall

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Excludes: "*.db,*.db-shm,*.db-wal,wwwroot\uploads\*,ChurchOfferingManager.Desktop.exe.WebView2\*,Prerequisites\*"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#WebViewInstaller}"; Flags: dontcopy

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#DoubleAmp(MyAppName)}}"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
const
  WebViewKey = 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';

function MachineWebView2Installed: Boolean;
var
  Version: String;
begin
  Result := (RegQueryStringValue(HKLM32, WebViewKey, 'pv', Version) and
	(Version <> '') and (Version <> '0.0.0.0')) or
	(RegQueryStringValue(HKLM64, WebViewKey, 'pv', Version) and
	(Version <> '') and (Version <> '0.0.0.0'));
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ExitCode: Integer;
  InstallerPath: String;
begin
  Result := '';
  if MachineWebView2Installed then
	Exit;

  WizardForm.StatusLabel.Caption := 'Installing Microsoft Edge WebView2 Runtime...';
  ExtractTemporaryFile(ExtractFileName('{#WebViewInstaller}'));
  InstallerPath := ExpandConstant('{tmp}\') + ExtractFileName('{#WebViewInstaller}');
  if not Exec(InstallerPath, '/silent /install', '', SW_HIDE, ewWaitUntilTerminated, ExitCode) then
	Result := 'Could not start the Microsoft Edge WebView2 Runtime installer. Setup cannot continue.'
  else if not MachineWebView2Installed then
	Result := 'Microsoft Edge WebView2 Runtime was not detected after installation (exit code ' + IntToStr(ExitCode) + '). Install the runtime and run Setup again.';
end;
