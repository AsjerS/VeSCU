#ifndef AppArch
  #error "Please provide an app architecture."
#endif
#ifndef AppVersion
  #error "Please provide an app version."
#endif

#if AppArch == "win-x64"
  #define DotNetRegArch "x64"
#elif AppArch == "win-arm64"
  #define DotNetRegArch "arm64"
#else
  #error "Unsupported AppArch; expected win-x64 or win-arm64."
#endif

[Setup]
AppName=VeSCU
AppVersion={#AppVersion}
DefaultDirName={autopf}\VeSCU
DefaultGroupName=VeSCU
SetupIconFile=..\src\VeSCU\app.ico

ArchitecturesInstallIn64BitMode=x64compatible arm64
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog commandline

OutputDir=out
OutputBaseFilename=VeSCU-{#AppArch}-installer
Compression=lzma2/max
SolidCompression=yes

[Files]
Source: "..\src\VeSCU\bin\Release\net11.0-windows\{#AppArch}\publish\VeSCU.exe"; DestDir: "{app}"; Flags: ignoreversion

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueName: "VeSCU"; Flags: dontcreatekey uninsdeletevalue

[Icons]
Name: "{autoprograms}\VeSCU"; Filename: "{app}\VeSCU.exe"

[Run]
Filename: "{app}\VeSCU.exe"; Description: "Launch VeSCU now"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\VeSCU"
Type: filesandordirs; Name: "{userappdata}\VeSCU"

[Code]
var
  DownloadPage: TDownloadWizardPage;
  RuntimeArgs: String;
  ShowCmd: Integer;

function HasDotNet11InKey(RootKey: Integer; SubKey: String): Boolean;
var
  Versions: TArrayOfString;
  I: Integer;
begin
  Result := False;
  if RegGetValueNames(RootKey, SubKey, Versions) then
  begin
    for I := 0 to GetArrayLength(Versions) - 1 do
    begin
      if Pos('11.', Versions[I]) = 1 then
      begin
        Result := True;
        Exit;
      end;
    end;
  end;
end;

function IsDotNet11DesktopInstalled(): Boolean;
var
  SubKey: String;
begin
  SubKey := 'SOFTWARE\dotnet\Setup\InstalledVersions\{#DotNetRegArch}\sharedfx\Microsoft.WindowsDesktop.App';
  Result := HasDotNet11InKey(HKLM32, SubKey) or HasDotNet11InKey(HKLM64, SubKey);
end;

procedure InitializeWizard();
begin
  DownloadPage := CreateDownloadPage(
    SetupMessage(msgWizardPreparing),
    SetupMessage(msgPreparingDesc),
    nil
  );
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  RuntimeInstaller: String;
  ErrorCode: Integer;
begin
  Result := '';

  if IsDotNet11DesktopInstalled() then
    Exit;

  DownloadPage.Clear;
  DownloadPage.Add(
    'https://aka.ms/dotnet/11.0/windowsdesktop-runtime-{#AppArch}.exe',
    'windowsdesktop-runtime-11.exe',
    ''
  );

  DownloadPage.Show;
  try
    try
      DownloadPage.Download;
    except
      if DownloadPage.AbortedByUser then
        Result := 'Installation aborted.'
      else
        Result := 'Failed to download .NET 11 Desktop Runtime: ' + GetExceptionMessage;
      Exit;
    end;
  finally
    DownloadPage.Hide;
  end;

  RuntimeInstaller := ExpandConstant('{tmp}\windowsdesktop-runtime-11.exe');

  if WizardSilent() then
  begin
    RuntimeArgs := '/install /quiet /norestart';
    ShowCmd := SW_HIDE;
  end
  else
  begin
    RuntimeArgs := '/install /passive /norestart';
    ShowCmd := SW_SHOW;
  end;

  if not ShellExec('', RuntimeInstaller, RuntimeArgs, '',
    ShowCmd, ewWaitUntilTerminated, ErrorCode) then
  begin
    Result := 'Failed to launch .NET 11 Desktop Runtime installer (Error ' + IntToStr(ErrorCode) + ').';
    Exit;
  end;

  if (ErrorCode <> 0) and (ErrorCode <> 3010) then
  begin
    Result := '.NET 11 Desktop Runtime installation did not complete (Exit code ' + IntToStr(ErrorCode) + ').';
  end;
end;
