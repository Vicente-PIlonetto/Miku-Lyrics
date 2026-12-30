[Setup]
AppId={{6E0B7C52-3E0F-4B0B-9E5C-6B1B5A7C9D21}
AppName=Miku Lyrics
AppVersion=1.2
AppPublisher=Vicente Pilonetto
AppCopyright=© 2026 Vicente Pilonetto
UsePreviousGroup=no
DefaultDirName={autopf}\Miku Lyrics
DefaultGroupName=Miku Lyrics
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..
OutputBaseFilename=MikuLyrics-Instalador
#if FileExists(SourcePath + "icone.ico")
SetupIconFile=icone.ico
#else
SetupIconFile=miku.ico
#endif
UninstallDisplayIcon={app}\MikuLyrics.exe
UninstallDisplayName=Miku Lyrics
Compression=lzma2/fast
SolidCompression=no
WizardStyle=modern
CloseApplications=no

[Languages]
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "desktop"; Description: "Criar atalho na área de trabalho"
Name: "inicio"; Description: "Iniciar com o Windows"; Flags: unchecked

[Files]
Source: "..\MikuLyrics.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\MikuLyrics.exe.config"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Microsoft.Web.WebView2.Core.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Microsoft.Web.WebView2.WinForms.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\WebView2Loader.dll"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\www\*"; DestDir: "{app}\www"; Flags: ignoreversion nocompression

; what version 1.0 left behind, when the app was called Live Lyrics
[InstallDelete]
Type: files; Name: "{app}\LiveLyrics.exe"
Type: files; Name: "{app}\LiveLyrics.exe.config"
Type: files; Name: "{autoprograms}\Live Lyrics\Live Lyrics.lnk"
Type: dirifempty; Name: "{autoprograms}\Live Lyrics"
Type: files; Name: "{autodesktop}\Live Lyrics.lnk"

[Icons]
Name: "{group}\Miku Lyrics"; Filename: "{app}\MikuLyrics.exe"
Name: "{autodesktop}\Miku Lyrics"; Filename: "{app}\MikuLyrics.exe"; Tasks: desktop

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Miku Lyrics"; ValueData: """{app}\MikuLyrics.exe"" --inicio"; Tasks: inicio
; the app can turn this on later from its menu, so the uninstaller always removes it
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "Miku Lyrics"; Flags: uninsdeletevalue dontcreatekey

[Run]
Filename: "{app}\MikuLyrics.exe"; Description: "Abrir o Miku Lyrics agora"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: filesandordirs; Name: "{localappdata}\Miku Lyrics"
Type: filesandordirs; Name: "{localappdata}\Live Lyrics"
Type: dirifempty; Name: "{app}"

[Code]
{ asks the open copy to close and waits until Windows lets go of its files }
procedure CloseExe(Exe: String);
var R, I: Integer; F: TFileStream; Free: Boolean;
begin
  if not FileExists(Exe) then Exit;
  Exec(Exe, '--fechar', '', SW_HIDE, ewWaitUntilTerminated, R);
  for I := 1 to 60 do begin
    Free := False;
    try
      F := TFileStream.Create(Exe, fmOpenReadWrite or fmShareExclusive);
      F.Free;
      Free := True;
    except
    end;
    if Free then Break;
    Sleep(250);
  end;
  Sleep(500);
end;

procedure CloseApp;
begin
  CloseExe(ExpandConstant('{app}\MikuLyrics.exe'));
  CloseExe(ExpandConstant('{app}\LiveLyrics.exe'));
end;

{ version 1.0 was set to start with Windows: keep that choice under the new name }
procedure CurStepChanged(S: TSetupStep);
var K: String;
begin
  K := 'Software\Microsoft\Windows\CurrentVersion\Run';
  if (S = ssPostInstall) and RegValueExists(HKCU, K, 'Live Lyrics') then begin
    RegWriteStringValue(HKCU, K, 'Miku Lyrics', '"' + ExpandConstant('{app}\MikuLyrics.exe') + '" --inicio');
    RegDeleteValue(HKCU, K, 'Live Lyrics');
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  CloseApp;
  Result := '';
end;

procedure CurUninstallStepChanged(S: TUninstallStep);
begin
  if S = usUninstall then CloseApp;
end;
