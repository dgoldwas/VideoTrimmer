#ifndef AppVersion
  #error AppVersion must be supplied by build-installer.ps1
#endif
#ifndef PayloadRoot
  #error PayloadRoot must be supplied by build-installer.ps1
#endif
#ifndef FfmpegRoot
  #error FfmpegRoot must be supplied by build-installer.ps1
#endif
; The FFmpeg build shared by installed Warm Butter apps. Keep in step with SharedFfmpegBuild in src\FfmpegRunner.cs.
#define FfmpegBuild "9.0.2-btbn-2026-10-27"
#define SharedFfmpegKey "Software\WarmButter\SharedFiles\FFmpeg\" + FfmpegBuild
[Setup]
AppId={{6E2B5D8A-3F41-4C7B-9A0E-7D1F2C9B4E63}
AppName=VideoTrimmer
AppVersion={#AppVersion}
VersionInfoVersion={#AppVersion}
AppPublisher=VideoTrimmer
AppUpdatesURL=https://github.com/dgoldwas/VideoTrimmer/releases
DefaultDirName={autopf}\WarmButter\VideoTrimmer
UsePreviousAppDir=no
DefaultGroupName=WarmButter
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\artifacts
OutputBaseFilename=VideoTrimmer-{#AppVersion}-Setup
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
SetupIconFile=..\assets\VideoTrimmer.ico
UninstallDisplayIcon={app}\VideoTrimmer.exe
CloseApplications=yes
ChangesAssociations=yes

[InstallDelete]
; Releases before the WarmButter folder installed to Program Files\VideoTrimmer. Remove that copy when upgrading.
Type: filesandordirs; Name: "{autopf}\VideoTrimmer"
; Releases up to 2026.12.02.02 put the Start menu shortcut at the top level. It now lives in the WarmButter folder.
Type: files; Name: "{autoprograms}\VideoTrimmer.lnk"
; Releases up to 2026.12.02.01 were self-contained: the whole .NET runtime (about 240 DLLs and createdump.exe) sat
; beside VideoTrimmer.exe, with FFmpeg in tools\. VideoTrimmer now runs on the shared .NET 8 Desktop Runtime and
; the shared FFmpeg, so clear those out. The app's own DLLs are installed again below. Nothing else lives in this
; folder: settings are kept in %LOCALAPPDATA%\VideoTrimmer.
Type: files; Name: "{app}\*.dll"
Type: files; Name: "{app}\createdump.exe"
Type: filesandordirs; Name: "{app}\tools"
; Replace the docs whole, so pages a release drops don't linger.
Type: filesandordirs; Name: "{app}\docs"

[Files]
; Framework-dependent: runs on the Microsoft .NET 8 Desktop Runtime in C:\Program Files\dotnet, which [Code] below
; installs first when it is missing. The payload has no FFmpeg of its own.
Source: "{#PayloadRoot}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs
; Shared with other Warm Butter apps. Windows counts the apps using each file (SharedDLLs); the last uninstall removes it.
Source: "{#FfmpegRoot}\*"; DestDir: "{autopf}\WarmButter\_Common\FFmpeg\{#FfmpegBuild}"; Flags: sharedfile uninsnosharedfileprompt; Check: CountSharedFfmpeg

[UninstallDelete]
Type: dirifempty; Name: "{autopf}\WarmButter\_Common\FFmpeg\{#FfmpegBuild}"
Type: dirifempty; Name: "{autopf}\WarmButter\_Common\FFmpeg"
Type: dirifempty; Name: "{autopf}\WarmButter\_Common"
; The Start menu folder is shared with the other Warm Butter apps, so it goes only once the last shortcut is gone.
Type: dirifempty; Name: "{autoprograms}\WarmButter"

[Icons]
Name: "{autoprograms}\WarmButter\VideoTrimmer"; Filename: "{app}\VideoTrimmer.exe"
Name: "{autodesktop}\VideoTrimmer"; Filename: "{app}\VideoTrimmer.exe"; Tasks: desktopicon

[Tasks]
Name: desktopicon; Description: "Create a desktop shortcut"; Flags: unchecked

[Registry]
; Marks that VideoTrimmer is already counted among the apps using this FFmpeg build (see CountSharedFfmpeg).
Root: HKLM64; Subkey: "{#SharedFfmpegKey}"; ValueType: dword; ValueName: "VideoTrimmer"; ValueData: 1; Flags: uninsdeletevalue uninsdeletekeyifempty
; Offer VideoTrimmer in Explorer's "Open with" menu for video files, without taking over any default app.
Root: HKA; Subkey: "Software\Classes\Applications\VideoTrimmer.exe"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "VideoTrimmer"; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Applications\VideoTrimmer.exe\DefaultIcon"; ValueType: string; ValueData: "{app}\VideoTrimmer.exe,0"
Root: HKA; Subkey: "Software\Classes\Applications\VideoTrimmer.exe\shell\open\command"; ValueType: string; ValueData: """{app}\VideoTrimmer.exe"" ""%1"""
Root: HKA; Subkey: "Software\Classes\Applications\VideoTrimmer.exe\SupportedTypes"; ValueType: string; ValueName: ".mp4"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\VideoTrimmer.exe\SupportedTypes"; ValueType: string; ValueName: ".mkv"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\VideoTrimmer.exe\SupportedTypes"; ValueType: string; ValueName: ".mov"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\VideoTrimmer.exe\SupportedTypes"; ValueType: string; ValueName: ".avi"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\VideoTrimmer.exe\SupportedTypes"; ValueType: string; ValueName: ".webm"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\VideoTrimmer.exe\SupportedTypes"; ValueType: string; ValueName: ".ts"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\VideoTrimmer.exe\SupportedTypes"; ValueType: string; ValueName: ".m2ts"; ValueData: ""
Root: HKA; Subkey: "Software\Classes\Applications\VideoTrimmer.exe\SupportedTypes"; ValueType: string; ValueName: ".wmv"; ValueData: ""

[Run]
Filename: "{app}\VideoTrimmer.exe"; Description: "Launch VideoTrimmer"; Flags: nowait postinstall skipifsilent

[Code]
// Windows counts the apps using each shared file, but Inno Setup adds one on every install, so reinstalls and
// updates would inflate the count and the last uninstall would leave FFmpeg behind. Install (and count) the shared
// files only the first time VideoTrimmer installs this build, or if they have gone missing. Later installs append to the
// same uninstall log, which keeps that first count, so uninstalling still subtracts exactly one.
function CountSharedFfmpeg: Boolean;
begin
  Result := not RegValueExists(HKLM64, '{#SharedFfmpegKey}', 'VideoTrimmer')
    or not FileExists(ExpandConstant('{autopf}\WarmButter\_Common\FFmpeg\{#FfmpegBuild}\ffmpeg.exe'));
end;

// The Microsoft .NET 8 Desktop Runtime, shared by every installed Warm Butter .NET app.
// This section is the same in each of their installers.
const
  DotNetRuntimeUrl = 'https://aka.ms/dotnet/8.0/windowsdesktop-runtime-win-x64.exe';
  DotNetRuntimeFile = 'windowsdesktop-runtime-8-win-x64.exe';
  DotNetRuntimeHelp = 'https://dotnet.microsoft.com/download/dotnet/8.0';

var
  DotNetProgressPage: TOutputProgressWizardPage;

function IsDotNetDesktopRuntime8Installed: Boolean;
var
  FindRec: TFindRec;
begin
  Result := False;
  if FindFirst(ExpandConstant('{commonpf64}\dotnet\shared\Microsoft.WindowsDesktop.App\8.*'), FindRec) then
  begin
    try
      repeat
        if FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0 then
        begin
          Result := True;
          Break;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

function OnDownloadProgress(const Url, FileName: String; const Progress, ProgressMax: Int64): Boolean;
begin
  if (DotNetProgressPage <> nil) and (ProgressMax > 0) then
    DotNetProgressPage.SetProgress(Integer(Progress div 1024), Integer(ProgressMax div 1024));
  Result := True;
end;

procedure InitializeWizard;
begin
  DotNetProgressPage := CreateOutputProgressPage('Installing the Microsoft .NET 8 Desktop Runtime',
    'VideoTrimmer needs it to run. It is shared with other apps and installed once.');
end;

function DotNetRuntimeMissingMessage(const Reason: String): String;
begin
  Result := 'VideoTrimmer needs the Microsoft .NET 8 Desktop Runtime, which could not be installed (' + Reason + '). ' +
    'Download it from ' + DotNetRuntimeHelp + ' (".NET Desktop Runtime", Windows x64), install it, then run this Setup again.';
end;

function InstallDotNetDesktopRuntime8(var NeedsRestart: Boolean): String;
var
  Installer: String;
  ResultCode: Integer;
begin
  Result := '';
  try
    DownloadTemporaryFile(DotNetRuntimeUrl, DotNetRuntimeFile, '', @OnDownloadProgress);
  except
    Result := DotNetRuntimeMissingMessage('the download failed: ' + GetExceptionMessage);
  end;
  if Result <> '' then Exit;
  Installer := ExpandConstant('{tmp}\' + DotNetRuntimeFile);
  DotNetProgressPage.SetText('Installing the .NET 8 Desktop Runtime...', '');
  DotNetProgressPage.SetProgress(0, 0);
  if not Exec(Installer, '/install /quiet /norestart', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Result := DotNetRuntimeMissingMessage('its installer could not be started: ' + SysErrorMessage(ResultCode))
  // 1638: a newer 8.x is already installed. 3010: installed, but Windows needs a restart to finish.
  else if ResultCode = 3010 then
    NeedsRestart := True
  else if (ResultCode <> 0) and (ResultCode <> 1638) then
    Result := DotNetRuntimeMissingMessage('its installer exited with code ' + IntToStr(ResultCode));
  if (Result = '') and not IsDotNetDesktopRuntime8Installed then
    Result := DotNetRuntimeMissingMessage('it is still missing after its installer finished');
end;

// Runs before any file is installed. A non-empty result stops Setup with that message, so VideoTrimmer is never
// installed without a runtime to start it. Works in /SILENT and /VERYSILENT too (the self-updater uses /SILENT).
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if IsDotNetDesktopRuntime8Installed then Exit;
  DotNetProgressPage.SetText('Downloading the .NET 8 Desktop Runtime from Microsoft...', '');
  DotNetProgressPage.SetProgress(0, 0);
  DotNetProgressPage.Show;
  try
    Result := InstallDotNetDesktopRuntime8(NeedsRestart);
  finally
    DotNetProgressPage.Hide;
  end;
end;
