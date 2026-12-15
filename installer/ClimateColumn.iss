; Inno Setup script for the ClimateColumn installer: the two programs compiled to machine code,
; with the HITRAN line lists downloaded during setup. Build it with build-installer.ps1, which
; publishes the programs first and passes the paths and version in; compiling this file on its
; own fails, because the published exes are not in the repository.
;
; What goes where:
;   {app}\climatecolumn.exe          the CLI, Native AOT - no .NET needed
;   {app}\climatecolumn-charts.exe   the charts app, self-contained ReadyToRun (WinForms cannot
;                                    be Native AOT) - no .NET needed either
;   {app}\fetch-hitran.ps1           scripts/fetch-hitran.ps1, run by setup and by the
;                                    "Download HITRAN data" shortcut
;   {app}\data\                      the six HITRAN line lists, downloaded, never bundled
;
; The line lists are fetched rather than shipped because they are third-party data with their
; own terms and citation requirement; the installer redistributes none of it. The programs find
; them in data\ beside the exe - see HitranLineList.Locate.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef PublishDir
  #error PublishDir is not defined - build with installer\build-installer.ps1
#endif
#ifndef RepoRoot
  #define RepoRoot ".."
#endif

[Setup]
; The AppId identifies the product to Windows across versions, so upgrades replace rather than
; duplicate. Never change it.
AppId={{6F0B2E8A-3C1D-4B7E-9A55-2D8C4E61B0F3}
AppName=ClimateColumn
AppVersion={#AppVersion}
AppVerName=ClimateColumn {#AppVersion}
AppPublisher=Mark Anders
AppPublisherURL=https://github.com/MarkAndersUK/ClimateColumn
AppSupportURL=https://github.com/MarkAndersUK/ClimateColumn/issues
DefaultDirName={autopf}\ClimateColumn
DefaultGroupName=ClimateColumn
DisableProgramGroupPage=yes
; Installs for the current user by default, with no administrator prompt; the setup's first page
; offers all users instead. The download writes into {app}, which is the user's own either way.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
LicenseFile={#RepoRoot}\LICENSE
OutputDir={#RepoRoot}\artifacts\installer
OutputBaseFilename=ClimateColumn-{#AppVersion}-setup
UninstallDisplayIcon={app}\climatecolumn-charts.exe
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
ChangesEnvironment=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "hitran"; Description: "Download the HITRAN line data now (about 5 MB from hitran.org; the charts and --spectral need it)"
Name: "addtopath"; Description: "Add climatecolumn to PATH, so it runs from any terminal"; Flags: unchecked
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#PublishDir}\cli\climatecolumn.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#PublishDir}\charts\climatecolumn-charts.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#RepoRoot}\scripts\fetch-hitran.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#RepoRoot}\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion

[Dirs]
Name: "{app}\data"

[Icons]
Name: "{group}\ClimateColumn Charts"; Filename: "{app}\climatecolumn-charts.exe"
Name: "{group}\ClimateColumn command line"; Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; \
  Parameters: "-NoExit -NoProfile -Command ""Set-Location -LiteralPath '{app}'; .\climatecolumn.exe --help"""; \
  WorkingDir: "{app}"; Comment: "A terminal in the install folder, showing climatecolumn --help"
Name: "{group}\Download HITRAN data"; Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; \
  Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\fetch-hitran.ps1"" -Molecule all -OutputDirectory ""{app}\data""; pause"; \
  WorkingDir: "{app}"; Comment: "Fetch or refresh the HITRAN line lists the charts need"
Name: "{group}\{cm:UninstallProgram,ClimateColumn}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\ClimateColumn Charts"; Filename: "{app}\climatecolumn-charts.exe"; Tasks: desktopicon

[Run]
; Not fatal if it fails - no network, or hitran.org's daily limit. Setup finishes either way and
; the "Download HITRAN data" shortcut tries again later.
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; \
  Parameters: "-NoProfile -ExecutionPolicy Bypass -File ""{app}\fetch-hitran.ps1"" -Molecule all -OutputDirectory ""{app}\data"""; \
  StatusMsg: "Downloading the HITRAN line data from hitran.org..."; Flags: runhidden waituntilterminated; Tasks: hitran
Filename: "{app}\climatecolumn-charts.exe"; Description: "Open ClimateColumn Charts"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; The downloaded line lists are not files setup installed, so they are removed explicitly.
Type: filesandordirs; Name: "{app}\data"

[Code]
// PATH for the CLI, in the current user's environment for a per-user install and the system's
// for an all-users one. Added only when the task is ticked, removed on uninstall either way.

function EnvironmentRoot: Integer;
begin
  if IsAdminInstallMode then Result := HKEY_LOCAL_MACHINE else Result := HKEY_CURRENT_USER;
end;

function EnvironmentKey: String;
begin
  if IsAdminInstallMode then
    Result := 'SYSTEM\CurrentControlSet\Control\Session Manager\Environment'
  else
    Result := 'Environment';
end;

function PathContains(const Path, Dir: String): Boolean;
begin
  Result := Pos(';' + Uppercase(Dir) + ';', ';' + Uppercase(Path) + ';') > 0;
end;

procedure AddToPath(const Dir: String);
var
  Path: String;
begin
  if not RegQueryStringValue(EnvironmentRoot, EnvironmentKey, 'Path', Path) then Path := '';
  if PathContains(Path, Dir) then Exit;
  if (Path <> '') and (Copy(Path, Length(Path), 1) <> ';') then Path := Path + ';';
  RegWriteExpandStringValue(EnvironmentRoot, EnvironmentKey, 'Path', Path + Dir);
end;

procedure RemoveFromPath(const Dir: String);
var
  Path: String;
  P: Integer;
begin
  if not RegQueryStringValue(EnvironmentRoot, EnvironmentKey, 'Path', Path) then Exit;
  Path := ';' + Path + ';';
  P := Pos(';' + Uppercase(Dir) + ';', Uppercase(Path));
  if P = 0 then Exit;
  Delete(Path, P, Length(Dir) + 1);
  Path := Copy(Path, 2, Length(Path) - 2);
  RegWriteExpandStringValue(EnvironmentRoot, EnvironmentKey, 'Path', Path);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if (CurStep = ssPostInstall) and WizardIsTaskSelected('addtopath') then
    AddToPath(ExpandConstant('{app}'));
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RemoveFromPath(ExpandConstant('{app}'));
end;
