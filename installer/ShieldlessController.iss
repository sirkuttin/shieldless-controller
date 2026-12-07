; Inno Setup script for Shieldless Controller. Built by installer\build.ps1, which passes:
;   AppVersion  - version from ShieldController.App.csproj
;   PublishDir  - self-contained publish output of ShieldController.App
;   RedistDir   - folder holding the ViGEmBus and HidHide installers

#ifndef AppVersion
  #error AppVersion must be defined (run installer\build.ps1)
#endif

#define AppName "Shieldless Controller"
#define AppExe "ShieldController.exe"
#define ViGEmBusSetup "ViGEmBus_1.22.0_x64_x86_arm64.exe"
#define HidHideSetup "HidHide_1.5.230_x64.exe"

[Setup]
AppId={{6C1F4E2A-8B3D-4F7A-9E5C-2D8B1A7F3C64}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=sirkuttin
AppPublisherURL=https://github.com/sirkuttin/shieldless-controller
AppSupportURL=https://github.com/sirkuttin/shieldless-controller/issues
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.19041
OutputBaseFilename=ShieldlessControllerSetup-{#AppVersion}
SetupIconFile=..\assets\app.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
; The tray app holds this mutex while running (see Program.cs).
AppMutex=Local\ShieldController.App
CloseApplications=yes

[Tasks]
Name: "startup"; Description: "Start {#AppName} when I sign in to Windows"

[Files]
Source: "{#PublishDir}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
Source: "{#RedistDir}\{#ViGEmBusSetup}"; Flags: dontcopy
Source: "{#RedistDir}\{#HidHideSetup}"; Flags: dontcopy

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"

[Registry]
; Same value the app's own "Start with Windows" menu item writes (StartupRegistration.cs).
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "ShieldController"; \
  ValueData: """{app}\{#AppExe}"""; Tasks: startup; Flags: uninsdeletevalue

[Run]
; runasoriginaluser: the app must not run elevated.
Filename: "{app}\{#AppExe}"; Description: "Start {#AppName} now"; Flags: nowait postinstall skipifsilent runasoriginaluser

[Code]
var
  RestartNeeded: Boolean;

function ServiceExists(Name: String): Boolean;
begin
  Result := RegKeyExists(HKLM, 'SYSTEM\CurrentControlSet\Services\' + Name);
end;

{ Installs a bundled driver silently. Exit code 3010 means it worked but Windows must restart. }
procedure InstallDriver(Setup, DisplayName: String);
var
  ResultCode: Integer;
begin
  WizardForm.StatusLabel.Caption := 'Installing ' + DisplayName + '...';
  ExtractTemporaryFile(Setup);
  if not Exec(ExpandConstant('{tmp}\' + Setup), '/exenoui /qn /norestart', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    MsgBox(DisplayName + ' could not be started: ' + SysErrorMessage(ResultCode), mbError, MB_OK)
  else if ResultCode = 3010 then
    RestartNeeded := True
  else if ResultCode <> 0 then
    MsgBox(DisplayName + ' setup failed (code ' + IntToStr(ResultCode) + '). ' +
      'Install it manually from its GitHub releases page.', mbError, MB_OK);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    if not ServiceExists('ViGEmBus') then
      InstallDriver('{#ViGEmBusSetup}', 'ViGEmBus (virtual Xbox controller driver)');
    if not ServiceExists('HidHide') then
      InstallDriver('{#HidHideSetup}', 'HidHide (hides the raw controller from games)');
  end;
end;

function NeedRestart(): Boolean;
begin
  Result := RestartNeeded;
end;

{ Ask the running app to quit cleanly before uninstalling, so it unhides the controllers in HidHide.
  A forced kill would leave them hidden from every game. }
function InitializeUninstall(): Boolean;
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{app}\{#AppExe}'), '--exit', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := True;
end;
