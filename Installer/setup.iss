#define MyAppName "DTToolKit"
#ifndef MyAppVersion
#define MyAppVersion "1.9.1"
#endif
#define MyAppPublisher "Dynamic Tweaks"
#define MyAppURL "https://dynamictweaks.netlify.app/"
#define MyAppExeName "DTToolKit.exe"
#define AppChannel "Stable"

[Setup]
; AppId is the stable GUID used by Inno Setup for upgrade detection.
; NEVER change this GUID between versions — only change AppVersion.
AppId={{FE4CD776-C158-49D7-8B5F-F73D3D342E8C}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}
VersionInfoVersion={#MyAppVersion}
VersionInfoCompany={#MyAppPublisher}
VersionInfoDescription={#MyAppName} Setup
VersionInfoProductName={#MyAppName}
DefaultDirName={autopf}\DTToolKit\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableDirPage=no
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
UninstallDisplayName={#MyAppName}
UninstallDisplayIcon={app}\{#MyAppExeName}
SetupIconFile=..\DTToolKit\assets\logo\DTToolKit.ico
WizardImageFile=DTToolKit\Assets\WizardImage.bmp
WizardSmallImageFile=DTToolKit\Assets\WizardSmallImage.bmp
LicenseFile=..\LICENSE
OutputDir=Output
OutputBaseFilename=DTToolKit-Setup-{#MyAppVersion}-{#AppChannel}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
; Restrict Restart Manager to DTToolKit itself. This prevents Setup from
; trying to close unrelated applications that merely loaded a published DLL.
CloseApplications=yes
CloseApplicationsFilter={#MyAppExeName}
RestartApplications=no
; UsePreviousAppDir enables in-place upgrade: reuses the existing install path.
UsePreviousAppDir=yes
; UsePreviousGroup and UsePreviousTasks preserve user choices from prior install.
UsePreviousGroup=yes
UsePreviousTasks=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Dirs]
; User data directory: preserved across updates, upgrades, repairs, and even uninstalls.
; The uninsneveruninstall flag ensures user profiles are NEVER deleted.
Name: "{commonappdata}\DTToolKit\Profiles"; Permissions: users-modify; Flags: uninsneveruninstall

[Files]
; Exclude PDBs — they can embed the build machine's absolute source paths.
Source: "..\artifacts\publish\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs; Excludes: "*.pdb"
Source: "..\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "DTToolKit\*"; DestDir: "{commonappdata}\DTToolKit"; Flags: ignoreversion recursesubdirs createallsubdirs

[Registry]
; Remove installer-owned values without deleting saved tweak snapshots that may
; still be needed for a later verified revert after reinstall.
Root: HKLM; Subkey: "Software\DTToolKit"; ValueType: string; ValueName: "Channel"; ValueData: "{#AppChannel}"; Flags: uninsdeletevalue
Root: HKLM; Subkey: "Software\DTToolKit"; ValueType: string; ValueName: "Version"; ValueData: "{#MyAppVersion}"; Flags: uninsdeletevalue
Root: HKLM; Subkey: "Software\DTToolKit"; ValueType: string; ValueName: "lang"; ValueData: "en_us"; Flags: createvalueifdoesntexist

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\{#MyAppExeName}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"; IconFilename: "{app}\{#MyAppExeName}"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#MyAppName}}"; WorkingDir: "{app}"; Flags: nowait postinstall skipifsilent runascurrentuser

[InstallDelete]
; Retired files from earlier FE4 DTToolKit builds. These are exact
; installer-owned paths only; Profiles, snapshots, and unknown legacy folders
; are never removed.
Type: files; Name: "{app}\assets\PowerPlans\Khorvie.pow"
Type: files; Name: "{app}\assets\PowerPlans\Core.pow"
Type: files; Name: "{app}\assets\Wallpapers\Khorvie.png"
; Remove the retired SynergyOS wallpaper set on in-place upgrades.
; The bundled DTOS images have different filenames and remain untouched.
Type: files; Name: "{app}\assets\Wallpapers\Blue Gray Variant.png"
Type: files; Name: "{app}\assets\Wallpapers\DTOS Fall Wallpaper.png"
Type: files; Name: "{app}\assets\Wallpapers\DTOS wallpaper 4.4 red fire variant.png"
Type: files; Name: "{app}\assets\Wallpapers\DTOS Wallpaper v3.5 mixed text only.png"
Type: files; Name: "{app}\assets\Wallpapers\DTOS Wallpaper v3.6 mixed text only.png"
Type: files; Name: "{app}\assets\Wallpapers\DTOS Wallpaper v3.7 mixed text only.png"
Type: files; Name: "{app}\assets\Wallpapers\DTOS Wallpaper v3.8 silver main.png"
Type: files; Name: "{app}\assets\Wallpapers\DTOS Wallpaper v3.9 pink.png"
Type: files; Name: "{app}\assets\Wallpapers\DTOS Wallpaper v4.0 Gold Purple mixed.png"
Type: files; Name: "{app}\assets\Wallpapers\DTOS wallpaper v4.1 purple blue mix varient.png"
Type: files; Name: "{app}\assets\Wallpapers\DTOS wallpaper v4.2 blue variant.png"
Type: files; Name: "{app}\assets\Wallpapers\DTOS wallpaper v4.3 green variant.png"
Type: files; Name: "{app}\assets\Wallpapers\Purple Blue Variant.png"
Type: files; Name: "{app}\BcdSharp.dll"
Type: files; Name: "{commonappdata}\DTToolKit\PostInstall.cmd"
Type: files; Name: "{commonappdata}\DTToolKit\PostInstall\PrepareDirectories.cmd"
Type: files; Name: "{commonappdata}\DTToolKit\PostInstall\ValidatePayload.cmd"
Type: files; Name: "{commonappdata}\DTToolKit\PostInstall\WriteInstallState.cmd"
Type: dirifempty; Name: "{commonappdata}\DTToolKit\PostInstall"
Type: files; Name: "{commonappdata}\DTToolKit\Scripts\StaticIP\AutomaticallySetStaticIP.cmd"
Type: files; Name: "{commonappdata}\DTToolKit\Scripts\StaticIP\RevertStaticIP.cmd"
Type: dirifempty; Name: "{commonappdata}\DTToolKit\Scripts\StaticIP"
Type: files; Name: "{commonappdata}\DTToolKit\Scripts\Copilot\DisableMicrosoftCopilot.cmd"
Type: files; Name: "{commonappdata}\DTToolKit\Scripts\Copilot\EnableMicrosoftCopilot.cmd"
Type: dirifempty; Name: "{commonappdata}\DTToolKit\Scripts\Copilot"
Type: files; Name: "{commonappdata}\DTToolKit\Scripts\SuperFetch\DisableSuperFetch.cmd"
Type: files; Name: "{commonappdata}\DTToolKit\Scripts\SuperFetch\EnableSuperFetch.cmd"
Type: dirifempty; Name: "{commonappdata}\DTToolKit\Scripts\SuperFetch"
Type: files; Name: "{commonappdata}\DTToolKit\Scripts\Troubleshooting\Fix Errors 2502 and 2503.cmd"
Type: files; Name: "{commonappdata}\DTToolKit\Scripts\Troubleshooting\TroubleshootingNetwork\DTToolKitDefaults.cmd"
Type: files; Name: "{commonappdata}\DTToolKit\ConfigurationServices\FileSharing\disable.cmd"
Type: files; Name: "{commonappdata}\DTToolKit\ConfigurationServices\FileSharing\enable.cmd"
Type: dirifempty; Name: "{commonappdata}\DTToolKit\ConfigurationServices\FileSharing"

[UninstallDelete]
Type: files; Name: "{app}\assets\Tools\HWiNFO64.INI"
Type: dirifempty; Name: "{app}\assets\Tools"
Type: dirifempty; Name: "{app}\assets"
Type: files; Name: "{commonappdata}\DTToolKit\PostInstall.log"
Type: files; Name: "{commonappdata}\DTToolKit\InstallState.ini"
Type: files; Name: "{commonappdata}\DTToolKit\InstallState.ini.tmp"

[Code]
var
  InstalledVersion: String;
  InstallerVersion: String;
  UpgradeMode: Integer;  // 0=Fresh, 1=Upgrade, 2=Repair, 3=Downgrade

const
  MODE_FRESH = 0;
  MODE_UPGRADE = 1;
  MODE_REPAIR = 2;
  MODE_DOWNGRADE = 3;

function LegacyDTToolKitInstalled(): Boolean;
var
  DisplayName: String;
  Publisher: String;
  DisplayVersion: String;
begin
  Result :=
    RegQueryStringValue(
      HKLM64,
      'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{98A41650-0BAA-476E-A372-01B5FB0A76FA}_is1',
      'DisplayName',
      DisplayName) and
    RegQueryStringValue(
      HKLM64,
      'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{98A41650-0BAA-476E-A372-01B5FB0A76FA}_is1',
      'Publisher',
      Publisher) and
    RegQueryStringValue(
      HKLM64,
      'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{98A41650-0BAA-476E-A372-01B5FB0A76FA}_is1',
      'DisplayVersion',
      DisplayVersion) and
    (CompareText(Trim(DisplayName), 'DTToolKit') = 0) and
    (CompareText(Trim(Publisher), 'Dynamic Tweaks') = 0) and
    (CompareText(Trim(DisplayVersion), '1.5.0') = 0);
end;

function GetInstalledVersion(): String;
var
  Version: String;
begin
  Result := '';
  if RegQueryStringValue(HKLM64, 'Software\DTToolKit', 'Version', Version) then
    Result := Trim(Version)
  else if RegQueryStringValue(
      HKLM64,
      'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{FE4CD776-C158-49D7-8B5F-F73D3D342E8C}_is1',
      'DisplayVersion',
      Version) then
    Result := Trim(Version);
end;

function ParseVersionPart(const S: String; PartIndex: Integer): Integer;
var
  Parts: TArrayOfString;
  I, Start, PartCount: Integer;
begin
  Result := 0;
  if S = '' then exit;

  SetArrayLength(Parts, 4);
  for I := 0 to 3 do Parts[I] := '0';

  Start := 1;
  PartCount := 0;
  for I := 1 to Length(S) do
  begin
    if (S[I] = '.') or (I = Length(S)) then
    begin
      if I = Length(S) then
        Parts[PartCount] := Copy(S, Start, I - Start + 1)
      else
        Parts[PartCount] := Copy(S, Start, I - Start);
      PartCount := PartCount + 1;
      Start := I + 1;
      if PartCount >= 4 then break;
    end;
  end;

  if (PartIndex >= 0) and (PartIndex < 4) then
    Result := StrToIntDef(Parts[PartIndex], 0);
end;

function CompareVersions(const V1, V2: String): Integer;
var
  I, P1, P2: Integer;
begin
  Result := 0;
  for I := 0 to 3 do
  begin
    P1 := ParseVersionPart(V1, I);
    P2 := ParseVersionPart(V2, I);
    if P1 > P2 then
    begin
      Result := 1;
      exit;
    end
    else if P1 < P2 then
    begin
      Result := -1;
      exit;
    end;
  end;
end;

function IsVersionSyncDowngrade(): Boolean;
begin
  // Pre-reset builds used 1.1 through 1.9. The synced series restarts at 1.0,
  // so Setup must be allowed to install 1.0 over those versions, including
  // silent in-app updates.
  Result :=
    (ParseVersionPart(InstalledVersion, 0) = 1) and
    (ParseVersionPart(InstalledVersion, 1) >= 1) and
    (ParseVersionPart(InstalledVersion, 1) <= 9) and
    (ParseVersionPart(InstallerVersion, 0) = 1) and
    (ParseVersionPart(InstallerVersion, 1) = 0);
end;

function DetermineUpgradeMode(): Integer;
var
  Comparison: Integer;
begin
  InstalledVersion := GetInstalledVersion();
  InstallerVersion := '{#MyAppVersion}';

  if InstalledVersion = '' then
  begin
    Result := MODE_FRESH;
    exit;
  end;

  Comparison := CompareVersions(InstallerVersion, InstalledVersion);
  if Comparison > 0 then
    Result := MODE_UPGRADE
  else if Comparison = 0 then
    Result := MODE_REPAIR
  else
    Result := MODE_DOWNGRADE;
end;

function InitializeSetup(): Boolean;
var
  Response: Integer;
begin
  Result := True;
  if not IsWin64 then
  begin
    SuppressibleMsgBox('{#MyAppName} requires a 64-bit version of Windows.', mbError, MB_OK, IDOK);
    Result := False;
    exit;
  end;

  UpgradeMode := DetermineUpgradeMode();

  // The DTOS playbook runs Setup with /VERYSILENT /SUPPRESSMSGBOXES. A plain
  // MsgBox ignores those switches and leaves the playbook waiting behind its window,
  // so every message here must be a SuppressibleMsgBox.
  case UpgradeMode of
    MODE_UPGRADE:
      begin
        SuppressibleMsgBox(
          'Updating {#MyAppName}' + #13#10 + #13#10 +
          'Installed version: ' + InstalledVersion + #13#10 +
          'New version: ' + InstallerVersion + #13#10 + #13#10 +
          'Your settings and profiles will be preserved.',
          mbInformation, MB_OK, IDOK);
      end;

    MODE_REPAIR:
      begin
        Response := SuppressibleMsgBox(
          '{#MyAppName} ' + InstallerVersion + ' is already installed.' + #13#10 + #13#10 +
          'Would you like to repair the installation?' + #13#10 +
          '(This will reinstall application files without removing your settings or profiles.)',
          mbConfirmation, MB_YESNO, IDYES);
        if Response <> IDYES then
        begin
          Result := False;
          exit;
        end;
      end;

    MODE_DOWNGRADE:
      begin
        if IsVersionSyncDowngrade() then
        begin
          Response := SuppressibleMsgBox(
            'Setup will install {#MyAppName} ' + InstallerVersion + ' over ' + InstalledVersion + '.' + #13#10 + #13#10 +
            'This moves the app onto the synced 1.0 version series.' + #13#10 +
            'Your settings and profiles will be preserved.' + #13#10 + #13#10 +
            'Continue?',
            mbConfirmation, MB_YESNO, IDYES);
        end
        else
        begin
          Response := SuppressibleMsgBox(
            'A newer version is already installed!' + #13#10 + #13#10 +
            'Installed version: ' + InstalledVersion + #13#10 +
            'This installer version: ' + InstallerVersion + #13#10 + #13#10 +
            'Downgrading is not recommended and may cause issues.' + #13#10 +
            'Are you sure you want to continue?',
            mbError, MB_YESNO, IDNO);
        end;
        if Response <> IDYES then
        begin
          Result := False;
          exit;
        end;
      end;
  end;

  if LegacyDTToolKitInstalled() then
  begin
    SuppressibleMsgBox(
      'An older Dynamic Tweaks DTToolKit 1.5.0 registration was found.' + #13#10 + #13#10 +
      'This Setup will install DTToolKit side by side in its isolated DTToolKit folder. It will not delete, overwrite, or run the older product or its support files.' + #13#10 + #13#10 +
      'Original legacy profiles remain untouched. On first launch, DTToolKit will copy valid profile JSON into its isolated DTToolKit profile folder without applying it. Review the older product separately before uninstalling it, especially on a customized Windows or Playbook installation.',
      mbInformation,
      MB_OK,
      IDOK);
  end;
end;

function WaitForDTToolKitToExit(Attempts: Integer): Boolean;
var
  Attempt: Integer;
begin
  for Attempt := 1 to Attempts do
  begin
    if (not CheckForMutexes('Global\DTToolKit-FE4CD776-C158-49D7-8B5F-F73D3D342E8C')) and
       (not CheckForMutexes('DTToolKit-FE4CD776-C158-49D7-8B5F-F73D3D342E8C')) then
    begin
      Result := True;
      exit;
    end;

    Sleep(100);
  end;

  Result := (not CheckForMutexes('Global\DTToolKit-FE4CD776-C158-49D7-8B5F-F73D3D342E8C')) and
            (not CheckForMutexes('DTToolKit-FE4CD776-C158-49D7-8B5F-F73D3D342E8C'));
end;

function ForceCloseInstalledDTToolKit(AppPath: String): Boolean;
var
  ResultCode: Integer;
  ScriptPath: String;
  CompletePath: String;
  ScriptBody: String;
  Attempt: Integer;
begin
  ScriptPath := ExpandConstant('{tmp}\DTToolKit-CloseExact.ps1');
  CompletePath := ExpandConstant('{tmp}\DTToolKit-CloseExact.done');
  DeleteFile(CompletePath);

  ScriptBody :=
    'param([Parameter(Mandatory=$true)][string]$TargetPath,[Parameter(Mandatory=$true)][string]$CompletePath)' + #13#10 +
    '$ErrorActionPreference = ''SilentlyContinue''' + #13#10 +
    '$target = [IO.Path]::GetFullPath($TargetPath)' + #13#10 +
    '$processes = @(Get-Process -Name ''DTToolKit'' -ErrorAction SilentlyContinue)' + #13#10 +
    'foreach ($process in $processes) {' + #13#10 +
    '  try {' + #13#10 +
    '    if ([IO.Path]::GetFullPath($process.Path) -ieq $target) {' + #13#10 +
    '      Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue' + #13#10 +
    '      Wait-Process -Id $process.Id -Timeout 5 -ErrorAction SilentlyContinue' + #13#10 +
    '    }' + #13#10 +
    '  } catch {}' + #13#10 +
    '}' + #13#10 +
    '[IO.File]::WriteAllText($CompletePath, ''done'')' + #13#10;

  if not SaveStringToFile(ScriptPath, ScriptBody, False) then
  begin
    Log('Unable to create the path-qualified DTToolKit shutdown helper.');
    Result := False;
    exit;
  end;

  Log('Forcing only the installed DTToolKit process to close.');
  if not Exec(ExpandConstant('{sys}\WindowsPowerShell\v1.0\powershell.exe'),
    '-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File ' + AddQuotes(ScriptPath) +
    ' -TargetPath ' + AddQuotes(AppPath) + ' -CompletePath ' + AddQuotes(CompletePath),
    ExpandConstant('{tmp}'), SW_HIDE, ewNoWait, ResultCode) then
  begin
    Log('Unable to start the path-qualified DTToolKit shutdown helper.');
    Result := False;
    exit;
  end;

  for Attempt := 1 to 100 do
  begin
    if FileExists(CompletePath) then
      break;
    Sleep(100);
  end;

  Result := FileExists(CompletePath) and WaitForDTToolKitToExit(50);
  DeleteFile(CompletePath);
  DeleteFile(ScriptPath);
end;

function GetInstalledAppPath(): String;
var
  Location: String;
begin
  // The user may change {app} on upgrade: resolve the running install from
  // the uninstall registration, falling back to the new folder.
  if RegQueryStringValue(
      HKLM64,
      'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{FE4CD776-C158-49D7-8B5F-F73D3D342E8C}_is1',
      'InstallLocation',
      Location) and (Location <> '') then
  begin
    Result := AddBackslash(Location) + '{#MyAppExeName}';
    exit;
  end;

  Result := ExpandConstant('{app}\{#MyAppExeName}');
end;

function CloseRunningDTToolKit(): Boolean;
var
  ResultCode: Integer;
  AppPath: String;
begin
  if (not CheckForMutexes('Global\DTToolKit-FE4CD776-C158-49D7-8B5F-F73D3D342E8C')) and
     (not CheckForMutexes('DTToolKit-FE4CD776-C158-49D7-8B5F-F73D3D342E8C')) then
  begin
    Result := True;
    exit;
  end;

  AppPath := GetInstalledAppPath();
  if FileExists(AppPath) then
  begin
    Log('Requesting a graceful DTToolKit shutdown.');
    Exec(AppPath, '--shutdown-for-update', ExpandConstant('{app}'), SW_HIDE,
      ewNoWait, ResultCode);

    if WaitForDTToolKitToExit(100) then
    begin
      Result := True;
      exit;
    end;
  end;

  // Older builds may not understand --shutdown-for-update. The fallback is
  // path-qualified and never terminates similarly named apps or child tweaks.
  Result := ForceCloseInstalledDTToolKit(AppPath);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if CloseRunningDTToolKit() then
    Result := ''
  else
    Result := 'DTToolKit is still running. Close it in Task Manager, then click Retry.';
end;

procedure RequireInstalledFile(Path: String; var MissingFiles: String);
var
  InstalledSize: Int64;
begin
  if (not FileExists(Path)) or
     (not FileSize64(Path, InstalledSize)) or
     (InstalledSize <= 0) then
  begin
    if MissingFiles <> '' then
      MissingFiles := MissingFiles + #13#10;
    MissingFiles := MissingFiles + Path;
  end;
end;

procedure RunPostInstallPreparation();
var
  AppRoot: String;
  DTToolKitRoot: String;
  MissingFiles: String;
  StateText: String;
  LogText: String;
begin
  AppRoot := ExpandConstant('{app}');
  DTToolKitRoot := ExpandConstant('{commonappdata}\DTToolKit');
  MissingFiles := '';

  RequireInstalledFile(AppRoot + '\{#MyAppExeName}', MissingFiles);
  RequireInstalledFile(AppRoot + '\LICENSE.txt', MissingFiles);
  RequireInstalledFile(AppRoot + '\assets\Fonts\OFL-Archivo.txt', MissingFiles);
  RequireInstalledFile(AppRoot + '\inpoutx64.dll', MissingFiles);
  RequireInstalledFile(AppRoot + '\inpoutx64.sys', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Assets\DTToolKit.ico', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Assets\Blank.ico', MissingFiles);

  RequireInstalledFile(DTToolKitRoot + '\ConfigurationServices\ContextMenuTerminals\ContextMenuTerminals_0.reg', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\ConfigurationServices\ContextMenuTerminals\ContextMenuTerminals_1.reg', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\ConfigurationServices\ContextMenuTerminals\ContextMenuTerminals_2.reg', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\ConfigurationServices\Mitigations\Mitigations_0.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\ConfigurationServices\Mitigations\Mitigations_1.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\ConfigurationServices\Mitigations\Mitigations_2.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\ConfigurationServices\SafeMode\SafeMode_0.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\ConfigurationServices\SafeMode\SafeMode_1.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\ConfigurationServices\SafeMode\SafeMode_2.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\ConfigurationServices\SafeMode\SafeMode_3.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\ConfigurationServices\ShortcutIcon\ShortcutIcon_1.reg', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\ConfigurationServices\ShortcutIcon\ShortcutIcon_2.reg', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\ConfigurationServices\ShortcutIcon\ShortcutIcon_3.reg', MissingFiles);

  RequireInstalledFile(DTToolKitRoot + '\Scripts\toggleDefender.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Scripts\vbsCurrentConfig.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Scripts\viewBootValues.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Scripts\VBS\Disable VBS (default).bat', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Scripts\VBS\Enable VBS.bat', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Scripts\NVidia\DisableNVIDIADisplayContainerLS.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Scripts\NVidia\EnableNVIDIADisplayContainerLS.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Scripts\NVidia\NVIDIADisplayContainerState.ps1', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Scripts\SecurityHealthTray\AddTray.reg', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Scripts\SecurityHealthTray\RemoveTray.reg', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Scripts\Troubleshooting\Repair Windows Installer.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Scripts\Troubleshooting\Repair Windows Components.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Scripts\Troubleshooting\Telemetry Components.cmd', MissingFiles);
  RequireInstalledFile(DTToolKitRoot + '\Scripts\Troubleshooting\TroubleshootingNetwork\WindowsDefaults.cmd', MissingFiles);

  if MissingFiles <> '' then
  begin
    Log('Installed support payload validation failed:' + #13#10 + MissingFiles);
    RaiseException(
      'DTToolKit support-file validation failed. The following installed files are missing:' + #13#10 + #13#10 + MissingFiles);
  end;

  StateText :=
    '[DTToolKit]' + #13#10 +
    'Product=DTToolKit' + #13#10 +
    'SupportRoot=DTToolKit' + #13#10 +
    'SchemaVersion=1' + #13#10 +
    'Version={#MyAppVersion}' + #13#10 +
    'ApplicationPath=' + AppRoot + #13#10 +
    'DataPath=' + DTToolKitRoot + #13#10 +
    'Completed=1' + #13#10;
  if not SaveStringToFile(DTToolKitRoot + '\InstallState.ini', StateText, False) then
    RaiseException('DTToolKit Setup could not write its installation state.');

  LogText :=
    'DTToolKit {#MyAppVersion} support payload validated by Setup.' + #13#10 +
    'No tweak, power plan, service, registry, Bluetooth, or Xbox action was executed.' + #13#10;
  if not SaveStringToFile(DTToolKitRoot + '\PostInstall.log', LogText, False) then
    RaiseException('DTToolKit Setup could not write its post-install validation log.');

  Log('Installed DTToolKit support payload validation completed without executing tweak scripts.');
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
    RunPostInstallPreparation();
end;

procedure CurPageChanged(CurPageID: Integer);
var
  PageTitle: String;
  PageDescription: String;
begin
  if CurPageID = wpWelcome then
  begin
    case UpgradeMode of
      MODE_UPGRADE:
        begin
          PageTitle := 'Update {#MyAppName}';
          PageDescription := 'Setup will update {#MyAppName} from ' + InstalledVersion + ' to ' + InstallerVersion + '.';
        end;
      MODE_REPAIR:
        begin
          PageTitle := 'Repair {#MyAppName}';
          PageDescription := 'Setup will repair {#MyAppName} ' + InstallerVersion + '.';
        end;
      MODE_DOWNGRADE:
        begin
          if IsVersionSyncDowngrade() then
          begin
            PageTitle := 'Update {#MyAppName}';
            PageDescription := 'Setup will install {#MyAppName} ' + InstallerVersion + ' over ' + InstalledVersion + ' to sync version numbering.';
          end
          else
          begin
            PageTitle := 'Downgrade {#MyAppName}';
            PageDescription := 'Setup will downgrade {#MyAppName} from ' + InstalledVersion + ' to ' + InstallerVersion + '.';
          end;
        end;
    else
      begin
        PageTitle := 'Install {#MyAppName}';
        PageDescription := 'Setup will install {#MyAppName} ' + InstallerVersion + ' on your computer.';
      end;
    end;
    WizardForm.WelcomeLabel1.Caption := PageTitle;
    WizardForm.WelcomeLabel2.Caption := PageDescription + #13#10 + #13#10 +
      'Click Next to continue, or Cancel to exit Setup.';
  end;

  if CurPageID = wpFinished then
  begin
    case UpgradeMode of
      MODE_UPGRADE:
        WizardForm.FinishedLabel.Caption :=
          '{#MyAppName} has been successfully updated to version ' + InstallerVersion + '.' + #13#10 + #13#10 +
          'Your settings and profiles have been preserved.';
      MODE_REPAIR:
        WizardForm.FinishedLabel.Caption :=
          '{#MyAppName} ' + InstallerVersion + ' has been successfully repaired.' + #13#10 + #13#10 +
          'Your settings and profiles have been preserved.';
      MODE_DOWNGRADE:
        if IsVersionSyncDowngrade() then
          WizardForm.FinishedLabel.Caption :=
            '{#MyAppName} has been updated to version ' + InstallerVersion + '.' + #13#10 + #13#10 +
            'Your settings and profiles have been preserved.'
        else
          WizardForm.FinishedLabel.Caption :=
            '{#MyAppName} has been downgraded to version ' + InstallerVersion + '.' + #13#10 + #13#10 +
            'Your settings and profiles have been preserved.';
    else
      WizardForm.FinishedLabel.Caption :=
        '{#MyAppName} ' + InstallerVersion + ' has been successfully installed.' + #13#10 + #13#10 +
        'Click Finish to exit Setup.';
    end;
  end;
end;

function IsSafeBootSet(): Boolean;
var
  ResultCode: Integer;
  OutputFile: String;
  Output: AnsiString;
begin
  Result := False;
  OutputFile := ExpandConstant('{tmp}\DTToolKit-SafeBootCheck.txt');
  DeleteFile(OutputFile);
  // Fail open: if bcdedit cannot run, do not block the uninstall.
  if Exec(ExpandConstant('{sys}\cmd.exe'),
      '/c bcdedit.exe /enum {current} > "' + OutputFile + '" 2>&1',
      ExpandConstant('{tmp}'), SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    if LoadStringFromFile(OutputFile, Output) then
      Result := Pos('safeboot', LowerCase(Output)) > 0;
  end;
  DeleteFile(OutputFile);
end;

function InitializeUninstall(): Boolean;
var
  Response: Integer;
begin
  // A safeboot flag survives uninstall while its revert script does not.
  if IsSafeBootSet() then
  begin
    MsgBox(
      'This computer is set to boot into Safe Mode.' + #13#10 + #13#10 +
      'Uninstalling now would remove the DTToolKit entry that reverts it.' + #13#10 + #13#10 +
      'Open DTToolKit, apply the Normal Startup entry first, then uninstall.',
      mbError, MB_OK);
    Result := False;
    exit;
  end;

  Result := CloseRunningDTToolKit();
  while not Result do
  begin
    Response := MsgBox(
      'DTToolKit is still running and its files cannot be removed safely.' + #13#10 + #13#10 +
      'Use Exit DTToolKit from the system-tray menu or close it in Task Manager, then click Retry.',
      mbError, MB_RETRYCANCEL);
    if Response <> IDRETRY then
      exit;
    Result := CloseRunningDTToolKit();
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  ShellIcon29: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    // "Open DTToolKit" Explorer verbs owned by the Settings toggle.
    RegDeleteKeyIncludingSubkeys(HKLM, 'SOFTWARE\Classes\DesktopBackground\shell\DTToolKit');
    RegDeleteKeyIncludingSubkeys(HKLM, 'SOFTWARE\Classes\Directory\shell\DTToolKit');
    RegDeleteKeyIncludingSubkeys(HKLM, 'SOFTWARE\Classes\Directory\Background\shell\DTToolKit');
    // Leftover v1 key (HKCU, folder-background only).
    RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\Directory\Background\shell\DTToolKit');
    // Shortcut-arrow override: remove only when it points at our own icons.
    if RegQueryStringValue(
        HKLM,
        'SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons',
        '29',
        ShellIcon29) then
    begin
      if (CompareText(ShellIcon29, ExpandConstant('{commonappdata}\DTToolKit\Assets\DTToolKit.ico,0')) = 0) or
         (CompareText(ShellIcon29, ExpandConstant('{commonappdata}\DTToolKit\Assets\Blank.ico,0')) = 0) then
      begin
        RegDeleteValue(HKLM, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons', '29');
      end;
    end;
  end;
end;
