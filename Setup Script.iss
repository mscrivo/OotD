#define MyAppName "Outlook on the Desktop"
#define MyAppVersion GetStringFileInfo('OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.Launcher.exe', 'ProductVersion')
#define MyAppFileVersion GetVersionNumbersString('OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.Launcher.exe')
#define MyAppVerName "Outlook on the Desktop {#MyAppVersion}"
#define MyAppPublisher "Michael Scrivo"
#define MyAppURL "https://outlookonthedesktop.com"
#define MyAppExeName "OotD.Launcher.exe"
#define MyAppCopyright "©2006-2026 Michael Scrivo"

; .NET Desktop Runtime to install. Update the version and both hashes together.
#define DotNetVersion "11.0.1"
#define DotNetSha256X64 "65e4fc8730d6746eaab5a30bf7d10696c54c1cd89578a4394d0beac791a0d367"
#define DotNetSha256X86 "0b4e74a5e487d73031c0d3b6eaffeaed58630d99cfb3468ec5e26f083c827969"
#define DotNetBaseUrl "https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/" + DotNetVersion + "/"

[Setup]
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultGroupName={#MyAppName}
DefaultDirName={pf}\{#MyAppName}
VersionInfoCompany={#MyAppPublisher}
VersionInfoCopyright={#MyAppCopyright}
AppCopyright={#MyAppCopyright}
OutputBaseFilename=ootd-{#MyAppVersion}
SolidCompression=true
VersionInfoVersion={#MyAppFileVersion}
VersionInfoDescription={#MyAppName}
AppID={{6D9785D9-FF53-4C06-9C2A-E4173D41A2FD}
ShowLanguageDialog=yes
OutputDir=ServerStaging
MinVersion=0,6.1.7600
AllowUNCPath=false
UninstallLogMode=append
UninstallDisplayIcon={app}\OotD.Launcher.exe
PrivilegesRequired=none
DisableDirPage=auto
DisableReadyMemo=True
DisableProgramGroupPage=yes
UsePreviousGroup=False
WizardStyle=modern dynamic

[Languages]
Name: eng; MessagesFile: compiler:Default.isl

[Run]
Filename: "{app}\{#MyAppExeName}"; Parameters: "-s"; WorkingDir: "{app}"; Flags: postinstall waituntilterminated runasoriginaluser runhidden; Description: "Run on Startup"
Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; Flags: postinstall skipifsilent nowait runasoriginaluser; Description: "{cm:LaunchProgram,{#MyAppName}}"

[Files]
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\AxInterop.Microsoft.Office.Interop.OutlookViewCtl.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\MACTrackBarLib.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\MarkdownSharp.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\Microsoft.Win32.TaskScheduler.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\System.Reflection.MetadataLoadContext.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\NetSparkle.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\NLog.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\NLog.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OLXLib.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.Launcher.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.Launcher.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.Launcher.runtimeconfig.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.Launcher.deps.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.x64.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.x64.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.x64.runtimeconfig.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.x64.deps.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.x86.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.x86.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.x86.runtimeconfig.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotD.x86.deps.json"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\OotDScheduledTaskDefinition.xml"; DestDir: "{app}"; Flags: ignoreversion
Source: "OotD.Launcher\bin\Release\net11.0-windows7.0\*.resources.dll"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: {group}\{#MyAppName}; Filename: {app}\{#MyAppExeName}; WorkingDir: {app}
Name: {group}\{cm:ProgramOnTheWeb,{#MyAppName}}; Filename: {#MyAppURL}
Name: {group}\{cm:UninstallProgram,{#MyAppName}}; Filename: {uninstallexe}

[Registry]
Root: "HKCU"; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "OutlookOnDesktop"; ValueType: string; Flags: deletevalue;
Root: "HKCU"; Subkey: "Software\SMR Computer Services\Outlook On The Desktop"; Flags: createvalueifdoesntexist uninsdeletekey
Root: "HKCU"; Subkey: "Software\SMR Computer Services\Outlook On The Desktop\"; ValueType: string; ValueName: "FirstRun"; ValueData: "True"
Root: "HKCU"; Subkey: "Software\SMR Computer Services\Outlook On The Desktop\AutoUpdate"; Flags: createvalueifdoesntexist uninsdeletekey

[Dirs]
Name: "{app}\logs"; Permissions: everyone-modify

[UninstallRun]
Filename: "taskkill"; Parameters: "/f /im OotD.x86.exe"; Flags: runhidden
Filename: "taskkill"; Parameters: "/f /im OotD.x64.exe"; Flags: runhidden
Filename: "schtasks"; Parameters: "/DELETE /F /TN ""Outlook on the Desktop"""; Flags: runhidden

[Code]
var
  DownloadPage: TDownloadWizardPage;

procedure InitializeWizard;
begin
  DownloadPage := CreateDownloadPage(SetupMessage(msgWizardPreparing), SetupMessage(msgPreparingDesc), nil);
  DownloadPage.ShowBaseNameInsteadOfUrl := True;
end;

// True if this .NET Desktop Runtime version, or a newer one with the same major version, is installed.
// The registry only supplies the install location (which differs on Arm64). Its version lists can
// name runtimes that have since been removed, so look at the folders instead.
function IsDotNetInstalled(Arch: String): Boolean;
var
  Dir: String;
  FindRec: TFindRec;
  Required, Found: Int64;
begin
  Result := False;
  if not RegQueryStringValue(HKLM32, 'SOFTWARE\dotnet\Setup\InstalledVersions\' + Arch, 'InstallLocation', Dir) then
    Exit;

  StrToVersion('{#DotNetVersion}', Required);
  Dir := AddBackslash(Dir) + 'shared\Microsoft.WindowsDesktop.App\';
  if FindFirst(Dir + '*', FindRec) then
  try
    repeat
      // StrToVersion rejects previews such as 11.0.0-rc.1
      if StrToVersion(FindRec.Name, Found) and (ComparePackedVersion(Found, Required) >= 0)
        and (Found shr 48 = Required shr 48)
        and FileExists(Dir + FindRec.Name + '\Microsoft.WindowsDesktop.App.deps.json') then
        Result := True;
    until Result or not FindNext(FindRec);
  finally
    FindClose(FindRec);
  end;
end;

function DotNetFileName(Arch: String): String;
begin
  Result := 'windowsdesktop-runtime-{#DotNetVersion}-win-' + Arch + '.exe';
end;

// Returns an error message, or an empty string on success.
function DownloadDotNet(NeedX64, NeedX86: Boolean): String;
var
  Retry: Boolean;
begin
  DownloadPage.Clear;
  if NeedX64 then
    DownloadPage.Add('{#DotNetBaseUrl}' + DotNetFileName('x64'), DotNetFileName('x64'), '{#DotNetSha256X64}');
  if NeedX86 then
    DownloadPage.Add('{#DotNetBaseUrl}' + DotNetFileName('x86'), DotNetFileName('x86'), '{#DotNetSha256X86}');

  DownloadPage.Show;
  try
    repeat
      Retry := False;
      Result := '';
      try
        DownloadPage.Download;
      except
        Result := 'The .NET Desktop Runtime could not be downloaded.' + #13#10#13#10 + GetExceptionMessage;
        if not DownloadPage.AbortedByUser then
          Retry := SuppressibleMsgBox(Result, mbError, MB_RETRYCANCEL, IDCANCEL) = IDRETRY;
      end;
    until not Retry;
  finally
    DownloadPage.Hide;
  end;
end;

// Returns an error message, or an empty string on success.
function InstallDotNet(Arch: String): String;
var
  ResultCode: Integer;
begin
  Result := '';
  if not Exec(ExpandConstant('{tmp}\') + DotNetFileName(Arch), '/install /quiet /norestart', '', SW_SHOW, ewWaitUntilTerminated, ResultCode) then
    Result := SysErrorMessage(ResultCode)
  // Some non-zero codes still mean success, such as 3010 (restart needed to finish).
  else if (ResultCode <> 0) and not IsDotNetInstalled(Arch) then
    Result := Format('Exit code %d', [ResultCode]);

  if Result <> '' then
    Result := 'The .NET Desktop Runtime (' + Arch + ') could not be installed.' + #13#10#13#10 + Result;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  NeedX64, NeedX86: Boolean;
begin
  Result := '';
  NeedX64 := not IsDotNetInstalled('x64');
  NeedX86 := not IsDotNetInstalled('x86');

  if NeedX64 or NeedX86 then
    Result := DownloadDotNet(NeedX64, NeedX86);
  if (Result = '') and NeedX64 then
    Result := InstallDotNet('x64');
  if (Result = '') and NeedX86 then
    Result := InstallDotNet('x86');
end;

procedure TaskKill(FileName: String);
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('taskkill.exe'), '/f /im ' + '"' + FileName + '"', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
end;

function HasOldx64Version(): Boolean;
begin
  Result := FileExists('C:\Program Files\Outlook on the Desktop\unins000.exe');
end;

function UnInstallOldVersion(): Integer;
var
  sUnInstallString: String;
  iResultCode: Integer;
begin
  // Return Values:
  // 2 - error executing the UnInstallString
  // 3 - successfully executed the UnInstallString

  // default return value
  Result := 0;

  Exec('taskkill', '/f /im OutlookDesktop.exe', '', SW_HIDE,  ewWaitUntilTerminated, iResultCode);

  if Exec('C:\Program Files\Outlook on the Desktop\unins000.exe', '/SILENT /NORESTART /SUPPRESSMSGBOXES','', SW_HIDE, ewWaitUntilTerminated, iResultCode) then
    Result := 3
  else
    Result := 2;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep=ssInstall) then
  begin
    if (HasOldx64Version()) then
    begin
      UnInstallOldVersion();
    end;
  end;
end;

[UninstallDelete]
Name: {app}\*; Type: filesandordirs
Name: {app}; Type: dirifempty

[InstallDelete]
Name: C:\{app}\*; Type: filesandordirs
Name: C:\{app}; Type: dirifempty
