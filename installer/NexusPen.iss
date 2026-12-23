; NexusPen installer (Inno Setup 6). Installeert voor de huidige gebruiker, zonder beheerdersrechten.
#ifndef AppVersion
  #define AppVersion "1.3.22"
#endif
; Met /DTestVersie: de installer van NexusPen Test, die los naast de gewone NexusPen staat
#ifdef TestVersie
  #define Naam "NexusPen Test"
  #define Bestand "NexusPen-Test"
  #define Kenmerk "{{B51D7C0E-2F6A-4C39-8E57-91D4A6F0372B}"
#else
  #define Naam "NexusPen"
  #define Bestand "NexusPen"
  #define Kenmerk "{{8C3E1F2A-6B4D-4E8A-9F1C-3A7B5D2E9C41}"
#endif

[Setup]
AppId={#Kenmerk}
AppName={#Naam}
AppVersion={#AppVersion}
AppVerName={#Naam} {#AppVersion}
AppPublisher=Nexus of Language
DefaultDirName={localappdata}\Programs\{#Naam}
DefaultGroupName={#Naam}
DisableProgramGroupPage=yes
DisableDirPage=yes
PrivilegesRequired=lowest
OutputDir=..\out
OutputBaseFilename={#Bestand}-Setup
SetupIconFile=..\assets\{#Bestand}.ico
UninstallDisplayIcon={app}\{#Bestand}.exe
UninstallDisplayName={#Naam}
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
CloseApplications=force
RestartApplications=no
SetupMutex={#Bestand}Setup

[Languages]
Name: "nl"; MessagesFile: "compiler:Languages\Dutch.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"
Name: "fr"; MessagesFile: "compiler:Languages\French.isl"
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "desktop"; Description: "Snelkoppeling op het bureaublad"; Flags: unchecked
#ifndef TestVersie
Name: "autostart"; Description: "Starten met Windows"
#endif

[Files]
Source: "..\out\{#Bestand}.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\assets\LICENSE-Lucide.txt"; DestDir: "{app}\licenties"; Flags: ignoreversion
Source: "..\assets\fonts\OFL-*.txt"; DestDir: "{app}\licenties"; Flags: ignoreversion

[Icons]
Name: "{userprograms}\{#Naam}"; Filename: "{app}\{#Bestand}.exe"
Name: "{userdesktop}\{#Naam}"; Filename: "{app}\{#Bestand}.exe"; Tasks: desktop

[Registry]
#ifndef TestVersie
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "{#Naam}"; ValueData: """{app}\{#Bestand}.exe"" --opstarten"; Tasks: autostart; Flags: uninsdeletevalue; Check: not IsUpdateRun
#endif
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: none; ValueName: "{#Naam}"; Flags: uninsdeletevalue dontcreatekey

[Run]
Filename: "{app}\{#Bestand}.exe"; Description: "{#Naam} openen"; Flags: nowait postinstall skipifsilent
; bijwerken vanuit NexusPen (met /BIJWERKEN): dan NexusPen daarna vanzelf weer starten
Filename: "{app}\{#Bestand}.exe"; Flags: nowait; Check: IsUpdateRun

[UninstallRun]
Filename: "{cmd}"; Parameters: "/C taskkill /IM {#Bestand}.exe /F"; Flags: runhidden; RunOnceId: "Stop{#Bestand}"

[CustomMessages]
nl.AskDeleteData=Wil je ook je tekeningen, instellingen en het foutlog van {#Naam} verwijderen?%n%nKies Nee als je {#Naam} later weer wilt gebruiken, dan staat alles er nog.
en.AskDeleteData=Do you also want to delete your {#Naam} drawings, settings and error log?%n%nChoose No if you want to use {#Naam} again later: everything will still be there.
fr.AskDeleteData=Voulez-vous aussi supprimer vos dessins, paramètres et le journal des erreurs de {#Naam} ?%n%nChoisissez Non si vous voulez réutiliser {#Naam} plus tard : tout sera encore là.
es.AskDeleteData=¿Quieres borrar también tus dibujos, ajustes y el registro de errores de {#Naam}?%n%nElige No si quieres volver a usar {#Naam} más adelante: todo seguirá ahí.

[Code]
var
  Installed: Boolean;

// Is deze installer gestart door "bijwerken met een klik" in NexusPen?
function IsUpdateRun: Boolean;
var
  i: Integer;
begin
  Result := False;
  for i := 1 to ParamCount do
    if CompareText(ParamStr(i), '/BIJWERKEN') = 0 then Result := True;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then Installed := True;
end;

// Mislukt het bijwerken (virusscanner, volle schijf): NexusPen toch weer starten, de oude versie staat er nog
procedure DeinitializeSetup;
var
  rc: Integer;
  exe: String;
begin
  if IsUpdateRun and (not Installed) then
  begin
    exe := ExpandConstant('{localappdata}\Programs\{#Naam}\{#Bestand}.exe');
    if FileExists(exe) then Exec(exe, '', '', SW_SHOWNORMAL, ewNoWait, rc);
  end;
end;

// Na het verwijderen: vragen of de tekeningen en instellingen in %APPDATA%\NexusPen ook weg mogen.
// Bij stil verwijderen (bijvoorbeeld bij bijwerken) nooit iets weggooien.
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  dataDir: String;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    dataDir := ExpandConstant('{userappdata}\{#Naam}');
    if DirExists(dataDir) and (not UninstallSilent) then
      if MsgBox(CustomMessage('AskDeleteData'), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then
        DelTree(dataDir, True, True, True);
  end;
end;
