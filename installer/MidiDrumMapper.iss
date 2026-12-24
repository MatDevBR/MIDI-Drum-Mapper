; MIDI Drum Mapper installer, Inno Setup 7. Built by build\release.ps1, which passes the version and the folders:
;   ISCC.exe /DAppVersion=0.2.0 /DPublishDir=<artifacts\publish> /DOutputDir=<artifacts> installer\MidiDrumMapper.iss
; The user's drum kits, profiles and settings live in Documents and %LocalAppData%, never in {app}: updating or
; uninstalling never touches them.

#ifndef AppVersion
  #error Build with build\release.ps1: AppVersion is not defined
#endif
#ifdef Test ; build\update-test.ps1: another installed copy, beside the real one
  #define AppName "MIDI Drum Mapper Update Test"
  #define AppGuid "{0F7C5D1E-93B4-4C52-8E0B-7A61D2C4F9A8}"
#else
  #define AppName "MIDI Drum Mapper"
  #define AppGuid "{6B2E4F0A-8C1D-4E7B-9A3F-2D5C7E9B1A40}"
#endif
#define AppExe "MidiDrumMapper.exe"
#define Root AddBackslash(SourcePath) + ".."

[Setup]
; Never change AppId: an update finds the installed copy by it, and so does the app (Updater.cs).
AppId={{#AppGuid}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher=MIDI Drum Mapper contributors
AppPublisherURL=https://github.com/MatDevBR/MIDI-Drum-Mapper
AppSupportURL=https://github.com/MatDevBR/MIDI-Drum-Mapper/issues
AppUpdatesURL=https://github.com/MatDevBR/MIDI-Drum-Mapper/releases
VersionInfoVersion={#AppVersion}
; Per user by default (no admin prompt); the dialog offers "for all users", which asks for admin.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
DefaultDirName={autopf}\{#AppName}
DisableDirPage=no
DisableProgramGroupPage=yes
; .NET 8 needs Windows 10 1607 or later, x64 (Windows 11 on ARM runs it emulated).
MinVersion=10.0.14393
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
; An update closes a running copy first, so the exe can be replaced.
CloseApplications=yes
RestartApplications=no
WizardStyle=modern dark
SetupIconFile={#Root}\src\MidiDrumMapper\app.ico
; 100% and 200% sizes; Setup picks the one closest to the screen's scale.
WizardSmallImageFile={#Root}\installer\wizard-small.png,{#Root}\installer\wizard-small-2x.png
WizardImageFile={#Root}\installer\wizard.png,{#Root}\installer\wizard-2x.png
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName={#AppName}
OutputDir={#OutputDir}
OutputBaseFilename=MIDI-Drum-Mapper-{#AppVersion}-setup-win-x64
#ifdef Test
Compression=lzma2/fast
#else
Compression=lzma2/max
#endif
SolidCompression=yes

; Asked every time, with the language of the last install (else of Windows) already selected.
ShowLanguageDialog=yes

; The app opens in the language picked here: it reads language.txt next to the exe (AppSettings.Language).
[Languages]
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "ptbr"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[CustomMessages]
en.StartMenuIcon=Create a Start menu shortcut
ptbr.StartMenuIcon=Criar atalho no Menu Iniciar

[Tasks]
Name: "startmenuicon"; Description: "{cm:StartMenuIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked

[Files]
Source: "{#Root}\LICENSE"; DestDir: "{app}"; DestName: "LICENSE.txt"; Flags: ignoreversion
Source: "{#Root}\installer\language-en.txt"; DestDir: "{app}"; DestName: "language.txt"; Languages: en; Flags: ignoreversion
Source: "{#Root}\installer\language-pt-BR.txt"; DestDir: "{app}"; DestName: "language.txt"; Languages: ptbr; Flags: ignoreversion
Source: "{#Root}\installer\THIRD-PARTY-NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion
; Last: if another file fails, an update leaves the old program in place.
Source: "{#PublishDir}\{#AppExe}"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: startmenuicon
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

; The app's own update runs this installer with /SILENT /UPDATE=<signal>: the app closes only after the signal, so a
; refused permission leaves it open, and it opens again at the end, also when the update failed or was cancelled.
[Code]
var
  Reopen: String;

function InUse(const FileName: String): Boolean;
begin
  Result := False;
  if FileExists(FileName) then
    try
      TFileStream.Create(FileName, fmOpenReadWrite or fmShareExclusive).Free;
    except
      Result := True;
    end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Signal: String;
  I: Integer;
begin
  Signal := ExpandConstant('{param:UPDATE}');
  if Signal = '' then
    Exit;
  Reopen := ExpandConstant('{app}\{#AppExe}');
  CreateMutex(Signal);
  for I := 1 to 150 do begin
    if not InUse(Reopen) then
      Break;
    Sleep(200);
  end;
end;

procedure DeinitializeSetup;
var
  Code: Integer;
begin
  if Reopen <> '' then
    ExecAsOriginalUser(Reopen, '', ExtractFileDir(Reopen), SW_SHOWNORMAL, ewNoWait, Code);
end;
