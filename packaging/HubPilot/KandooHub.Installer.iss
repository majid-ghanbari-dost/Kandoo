; Kandoo - Windows Installer (C-87 / C-95)
; ======================================
; Self-contained setup.exe for the Kandoo Hub Windows host and the Kandoo Windows app.
; No .NET runtime is required on the target machine.
;
; Install layout (two SEPARATE self-contained runtimes, never mixed in one folder):
;   {app}\hub\         Kandoo.Hub.exe + its own runtime
;   {app}\app\         Kandoo.App.exe (MAUI) + its own runtime (single entry point; no separate launcher)
;
; All Source paths are relative to THIS script's folder (packaging\HubPilot).
; CI stages the inputs under packaging\HubPilot\publish:
;   publish\hub = self-contained Hub host publish output
;   publish\app = Windows app publish output
; Compile:  iscc packaging\HubPilot\KandooHub.Installer.iss
; Result:   packaging\HubPilot\Output\Kandoo-Setup-x64.exe
;
; Upgrade, uninstall and data (C-PLAT backlog item 2)
; --------------------------------------------------
; - Data lives OUTSIDE {app}, in a folder chosen on the wizard's data page and stored in
;   HKLM\SOFTWARE\Kandoo\DataDirectory. Same AppId + same DefaultDirName means a newer setup.exe
;   upgrades the existing installation in place instead of installing a second copy.
; - Hidden files and folders left by an older runtime are cleared before the new files are
;   copied. Without this an upgrade keeps DLLs the new build no longer ships, and the app then
;   loads a mismatched runtime.
; - Uninstall removes the shortcuts, the program folder and this registry key, and STOPS there.
;   The data folder is the owner's invoices: it is never in [UninstallDelete].

#define MyAppName "Kandoo"
#define MyAppPublisher "Kandoo"
#define MyAppURL "https://kandoo.ir"
#define MyAppExeName "Kandoo.App.exe"
#define MyAppVersion "1.1.0"
#define InstallerName "Kandoo-Setup-x64"
; M-015 §3: the owner's brand mark is the single source of truth in assets\brand\kandoo.ico,
; resolved relative to this script's folder (packaging\HubPilot). If the file is missing or not a
; valid .ico, iscc fails the build — that is the enforcement; Invoke-InstallerSmoke.ps1 then proves
; the installed shortcuts actually point at the icon.
#define BrandIcon "..\..\assets\brand\kandoo.ico"

[Setup]
; Fixed AppId keeps upgrades replacing the same installation.
; The doubled opening brace is Inno Setup's escape for a literal brace.
AppId={{4F1C2A3E-8B6D-4E1F-9C2D-7A3B5E1D9F40}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
AllowNoIcons=yes
Uninstallable=yes
Compression=lzma
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64
OutputDir=Output
OutputBaseFilename={#InstallerName}
; The setup.exe's own icon in Explorer and in the Start Menu's "Uninstall" entry (M-015 §3).
; Without this the installer shows Inno Setup's default icon, not the owner's brand.
SetupIconFile={#BrandIcon}
; DEF-07: the icon on the Control Panel / Settings → Apps entry ("اینستال" to the owner). Inno
; writes both Add/Remove Programs values — DisplayIcon and UninstallDisplayIcon — from this one
; directive, pointing at {app}\app\kandoo.ico (the copy Kandoo.App.csproj publishes next to the
; exe, the same file #114 wired to setup.exe and the shortcuts). Before this line the ARP entry
; had no icon at all, which is what the owner saw.
; Path choice: an installed {app}\... file rather than the icon embedded in setup.exe, because
; setup.exe lives in the install cache and the entry must keep its icon after the download is
; gone; and not assets\brand\kandoo.ico, which exists only in the repo, never on the owner's PC.
UninstallDisplayIcon={app}\app\kandoo.ico
; Upgrade discipline. UsePreviousAppDir keeps an installation the owner moved to another drive;
; UsePreviousTasks keeps their desktop-icon choice. Without the latter an upgrade silently
; re-applies the [Tasks] default (unchecked) and can add or remove a shortcut they did not ask for.
UsePreviousAppDir=yes
UsePreviousTasks=yes

[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
; The two runtime folders are replaced wholesale on every install, including an upgrade over an
; existing one. `ignoreversion` alone would leave any file the new build dropped (an old
; System.*.dll, a stale Kandoo.Capture.dll) sitting next to the new ones, and the self-contained
; host would load it. These are program files, so they are not marked uninsneveruninstall.
Source: "publish\hub\*"; DestDir: "{app}\hub"; Flags: ignoreversion recursesubdirs createallsubdirs; BeforeInstall: ClearStaleRuntimeFolder('{app}\hub')
; Windows app publish output (MAUI), in its own folder. This is the entry point.
Source: "publish\app\*"; DestDir: "{app}\app"; Flags: ignoreversion recursesubdirs createallsubdirs; BeforeInstall: ClearStaleRuntimeFolder('{app}\app')
; Helper script and readme shipped with the installer.
Source: "Start-KandooHub.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "README.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
; The app lives in {app}\app (NOT in {app}). Shortcuts must point there.
; M-015 §3: both shortcuts carry the owner's brand mark. IconFilename is spelled out instead of
; relying on the exe's embedded icon: the path is then identical on an upgrade, and the smoke test
; can prove the file the shortcuts point at really is on disk.
; The icon comes from the app's own publish output on purpose (Kandoo.App.csproj copies
; assets\brand\kandoo.ico next to the exe) and is NOT copied here separately: WindowChrome.cs reads
; that same {app}\app\kandoo.ico for the window/title-bar icon, so the smoke test's presence check
; covers both, and a second copy would hide a publish that stopped shipping it.
Name: "{group}\{#MyAppName}"; Filename: "{app}\app\{#MyAppExeName}"; WorkingDir: "{app}\app"; IconFilename: "{app}\app\kandoo.ico"
Name: "{group}\{cm:UninstallProgram,{#MyAppName}}"; Filename: "{uninstallexe}"; IconFilename: "{app}\app\kandoo.ico"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\app\{#MyAppExeName}"; WorkingDir: "{app}\app"; IconFilename: "{app}\app\kandoo.ico"; Tasks: desktopicon

[Run]
; Provision the data folder before the app starts. On a fresh install the launcher creates the
; folders and writes FIRST-RUN.txt; on an upgrade it verifies the existing folder and keeps it.
; Running Kandoo.App.exe directly would skip this on a first install.
; A .ps1 is not an executable, so it goes through PowerShell -ExecutionPolicy Bypass (the file is
; inside the installation we just wrote); `shellexec` cannot be combined with `waituntilterminated`.
Filename: "{sys}\WindowsPowerShell\v1.0\powershell.exe"; \
    Parameters: "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File ""{app}\Start-KandooHub.ps1"" -ProvisionOnly"; \
    WorkingDir: "{app}"; StatusMsg: "Preparing the Kandoo data folder..."; \
    Flags: runhidden waituntilterminated
Filename: "{app}\app\{#MyAppExeName}"; WorkingDir: "{app}\app"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent unchecked

[UninstallDelete]
; ONLY the program folder. The data folder is chosen by the owner (the wizard's data page, stored
; in HKLM\SOFTWARE\Kandoo\DataDirectory) and is usually outside {app}; it is never listed here, so
; uninstalling removes shortcuts and program files and leaves the invoices. The uninstall finish
; page names the folder that was kept so this is visible rather than surprising.
Type: filesandordirs; Name: "{app}"

[Registry]
; The data folder the owner chose on the wizard's data page. HKLM because the installer is
; elevated and the folder is shared by whoever runs Kandoo on this PC. Start-KandooHub.ps1 reads
; this key, so the installer, the launcher and the Hub all use one answer.
Root: HKLM; Subkey: "SOFTWARE\Kandoo"; ValueType: string; ValueName: "DataDirectory"; \
    ValueData: "{code:GetDataDirectory}"; Flags: uninsdeletekey
Root: HKLM; Subkey: "SOFTWARE\Kandoo"; ValueType: string; ValueName: "InstallDirectory"; \
    ValueData: "{app}"; Flags: uninsdeletekey

[Code]
var
  DataPage: TInputDirWizardPage;
  ResolvedDataDirectory: String;

{ Turns a path into a comparable form: no trailing separator, shortened names expanded. }
function NormalizePath(Path: String): String;
begin
  Result := RemoveBackslashUnlessRoot(Path);
  Result := ExpandFileName(Result);
end;

{ True when Candidate is Parent itself or inside it. Inno has no path-containment helper, so this
  compares with a separator appended: without the separator, "C:\Kandoo App" would count as being
  inside "C:\Kandoo" and a legitimate folder would be refused. }
function IsSameOrInsidePath(Candidate, Parent: String): Boolean;
var
  A, B: String;
begin
  A := NormalizePath(Candidate);
  B := NormalizePath(Parent);
  if CompareText(A, B) = 0 then
  begin
    Result := True;
    Exit;
  end;
  Result := Pos(AddBackslash(B), AddBackslash(A)) = 1;
end;

procedure InitializeWizard;
begin
  { A wizard page is a convenience; it must never be able to fail an installation. /VERYSILENT
    does not build wizard pages, and this code still runs, so every call is guarded. This is also
    what made a silent install die within milliseconds of starting. }
  try
  { A constant is only expandable at ssPostInstall unless it is actually referenced in the
    Code section; this line is what makes the app-dir constant usable on the wizard's data page.
    Without it the containment check would compare against an empty string and never refuse. }
  Log('Install folder: ' + ExpandConstant('{app}'));
  { Placement and title follow the Setup.dc.html board: the data folder is its own step, after
    the program folder, before the summary. }
  DataPage := CreateInputDirPage(wpSelectDir,
    'Kandoo data folder',
    'Where should Kandoo keep your invoices?',
    'Kandoo keeps its database, backups, logs and captured invoices in this folder. ' +
    'It is kept when you uninstall or reinstall, so your invoices are not lost.',
    False, '');
  DataPage.Add('Data folder:');
  { An upgrade must NEVER move the data folder: prefilling the default instead of the stored value
    would point the new version at an empty folder and the owner would open Kandoo to zero
    invoices. So the registry value written by the previous install wins over the default. }
  if not RegQueryStringValue(HKLM, 'SOFTWARE\Kandoo', 'DataDirectory', ResolvedDataDirectory) then
    ResolvedDataDirectory := '';
  if ResolvedDataDirectory <> '' then
    DataPage.Values[0] := ResolvedDataDirectory
  else
  begin
    { Per-user by default: two Windows accounts on one PC must not share a database. The owner can
      point this at another drive, which is the usual reason a shop outgrows the default. }
    DataPage.Values[0] := ExpandConstant('{localappdata}\Kandoo');
  end;
  except
    Log('Data page unavailable in this install mode; the default data folder will be used.');
    DataPage := nil;
  end;
end;

{ True when this run has no user interface, where no page value exists. }
function IsSilentInstall: Boolean;
begin
  Result := WizardSilent;
end;

{ The data folder to record. Falls back to the per-user default, which is also what
  Start-KandooHub.ps1 falls back to, so a silent install and the launcher always agree. }
function EffectiveDataDirectory: String;
begin
  if (DataPage <> nil) and (not IsSilentInstall) and (Trim(DataPage.Values[0]) <> '') then
    Result := DataPage.Values[0]
  else if ResolvedDataDirectory <> '' then
    Result := ResolvedDataDirectory
  else
    Result := ExpandConstant('{localappdata}\Kandoo');
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (DataPage = nil) or IsSilentInstall then
    Exit;
  if CurPageID = DataPage.ID then
  begin
    if Trim(DataPage.Values[0]) = '' then
    begin
      MsgBox('Please choose a folder for the Kandoo data.', mbError, MB_OK);
      Result := False;
      Exit;
    end;
    if IsSameOrInsidePath(DataPage.Values[0], ExpandConstant('{app}')) then
    begin
      MsgBox('The data folder cannot be inside the program folder (' + ExpandConstant('{app}') + ').' + #13#10#13#10 +
             'Uninstalling removes the program folder, which would delete your invoices with it.' + #13#10 +
             'Please choose a folder somewhere else.', mbError, MB_OK);
      Result := False;
    end;
  end;
end;

function GetDataDirectory(Param: String): String;
begin
  { Read the page at the moment the registry entry is written, not from a cached value: the owner
    can go back and change it after InitializeWizard has run. }
  Result := EffectiveDataDirectory;
end;

{ Runs before each runtime folder is populated. On an upgrade over an existing installation this
  removes what the previous version left there, so the new build never runs beside an old DLL it
  no longer ships. It only ever deletes inside the hub or app folder under the install directory:
  the caller passes the target folder, and anything outside that directory is refused.
  Note for maintainers: an Inno brace comment ends at the first closing brace, so a comment may
  never contain a path constant; that is why these read as words rather than constants. }
procedure ClearStaleRuntimeFolder(Target: String);
var
  AppDir: String;
begin
  AppDir := AddBackslash(NormalizePath(ExpandConstant('{app}')));
  if Pos(AppDir, AddBackslash(NormalizePath(Target))) <> 1 then
  begin
    Log('Refusing to clear a folder outside the install directory: ' + Target);
    Exit;
  end;
  if DirExists(Target) then
  begin
    Log('Clearing stale runtime folder for upgrade: ' + Target);
    { If this fails, a locked file must not turn an upgrade into a failed installation: the
      installer then simply overwrites in place, which is the old behaviour. }
    try
      DelTree(Target, True, True, True);
    except
      Log('Could not clear ' + Target + '; continuing with an in-place copy.');
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    Log('Kandoo data folder: ' + GetDataDirectory(''));
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  DataDir: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    { Say plainly that the data survived. The alternative is an owner who believes uninstall
      deleted their invoices, or one who believes it deleted them and it did not. }
    DataDir := '';
    RegQueryStringValue(HKLM, 'SOFTWARE\Kandoo', 'DataDirectory', DataDir);
    if DataDir = '' then
      DataDir := ExpandConstant('{localappdata}\Kandoo');
    Log('Kandoo uninstalled; data folder kept: ' + DataDir);
  end;
end;
