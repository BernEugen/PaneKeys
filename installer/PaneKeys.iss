; The PaneKeys installer. build-release.ps1 compiles it and passes AppVersion and Source.
; Defining TestDir builds a copy that installs there without administrator rights, for trying it out.

#ifndef AppVersion
  #error Build with build-release.ps1
#endif

[Setup]
#ifdef TestDir
AppId=PaneKeysInstallerTest
AppName=PaneKeys Installer Test
DefaultDirName={#TestDir}
PrivilegesRequired=lowest
OutputBaseFilename=PaneKeys-Setup-Test
#else
; Never change this id. Windows and later versions find the installed copy by it.
AppId={{6B0C2C5E-1D0B-4B7C-9E57-3A5B4C1F8D20}
AppName=PaneKeys
DefaultDirName={autopf}\PaneKeys
PrivilegesRequired=admin
OutputBaseFilename=PaneKeys-Setup-{#AppVersion}
#endif
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
AppPublisher=BernEugen
AppPublisherURL=https://github.com/BernEugen/PaneKeys
AppSupportURL=https://github.com/BernEugen/PaneKeys/issues
AppCopyright=© 2026 BernEugen
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; Starting as administrator at sign-in only works from Program Files, so the folder is not a question.
DisableDirPage=yes
DisableProgramGroupPage=yes
SetupIconFile=..\src\PaneKeys\Assets\App.ico
UninstallDisplayIcon={app}\PaneKeys.exe
WizardStyle=modern dynamic
Compression=lzma2/max
SolidCompression=yes

[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked

[InstallDelete]
; Program files that an older version left behind.
Type: files; Name: "{app}\*.dll"
Type: filesandordirs; Name: "{app}\licenses"

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs

[Icons]
Name: "{autoprograms}\{#SetupSetting('AppName')}"; Filename: "{app}\PaneKeys.exe"
Name: "{autodesktop}\{#SetupSetting('AppName')}"; Filename: "{app}\PaneKeys.exe"; Tasks: desktopicon

[Run]
; An update of a copy that starts as administrator goes on that way. Otherwise it starts as the signed-in user.
Filename: "{sys}\schtasks.exe"; Parameters: "/Run /TN PaneKeys"; Description: "Start PaneKeys"; Flags: postinstall nowait skipifsilent runhidden runascurrentuser; Check: HasSignInTask
Filename: "{app}\PaneKeys.exe"; Description: "Start PaneKeys"; Flags: postinstall nowait skipifsilent; Check: not HasSignInTask

[Code]
const
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  ApprovedKey = 'Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run';

function HasSignInTask: Boolean;
var
  Code: Integer;
begin
  Result := Exec(ExpandConstant('{sys}\schtasks.exe'), '/Query /TN PaneKeys', '', SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
end;

{ Asks the installed copy to save and quit. Does not touch a portable copy, which has another path. }
procedure QuitApp;
var
  Code: Integer;
begin
  if FileExists(ExpandConstant('{app}\PaneKeys.exe')) then
    Exec(ExpandConstant('{app}\PaneKeys.exe'), '--quit', '', SW_HIDE, ewWaitUntilTerminated, Code);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  QuitApp;
  Result := '';
end;

{ The sign-in entry is per user, and the uninstaller may run as another user than the one who made it. }
procedure RemoveRunEntries;
var
  Users: TArrayOfString;
  Command: String;
  I: Integer;
begin
  if not RegGetSubkeyNames(HKEY_USERS, '', Users) then
    exit;
  for I := 0 to GetArrayLength(Users) - 1 do
    if RegQueryStringValue(HKEY_USERS, Users[I] + '\' + RunKey, 'PaneKeys', Command)
      and (Pos(Lowercase(ExpandConstant('{app}\PaneKeys.exe')), Lowercase(Command)) > 0) then
    begin
      RegDeleteValue(HKEY_USERS, Users[I] + '\' + RunKey, 'PaneKeys');
      RegDeleteValue(HKEY_USERS, Users[I] + '\' + ApprovedKey, 'PaneKeys');
    end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Code: Integer;
begin
  if CurUninstallStep = usUninstall then
  begin
    QuitApp;
    Exec(ExpandConstant('{app}\PaneKeys.exe'), '--set-startup off', '', SW_HIDE, ewWaitUntilTerminated, Code);
    RemoveRunEntries;
  end;
end;
