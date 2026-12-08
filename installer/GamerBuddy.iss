; The setup program. Build it with build-installer.ps1, which sets AppVersion and Source.
#ifndef AppVersion
  #define AppVersion "0.1.0"
#endif
#define PawnUrl "https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe"
#define PawnHash "1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032"
#define WebViewUrl "https://go.microsoft.com/fwlink/p/?LinkId=2124703"

[Setup]
AppId={{7C1B5A0E-6F3D-4E57-9C1A-2B8D4F6A9E31}
AppName=Gamer Buddy
AppVersion={#AppVersion}
AppPublisher=Gamer Buddy
AppMutex=GamerBuddy
; Always under Program Files: the app runs as administrator, so no ordinary program may be able to swap its files.
DefaultDirName={autopf}\Gamer Buddy
DisableDirPage=yes
DisableProgramGroupPage=yes
DefaultGroupName=Gamer Buddy
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=..\final
OutputBaseFilename=GamerBuddy-Setup-{#AppVersion}
SetupIconFile=..\src\GamerBuddy.App\app.ico
UninstallDisplayIcon={app}\GamerBuddy.exe
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern

[Messages]
WizardSelectComponents=What should be installed?
SelectComponentsDesc=Gamer Buddy, and the driver it uses to read the processor temperature.
SelectComponentsLabel2=FPS and processor temperature need administrator rights, so Gamer Buddy runs with them. Windows asks you now, during setup, and not each time you open it.

[Types]
Name: "custom"; Description: "Choose"; Flags: iscustom

[Components]
Name: "app"; Description: "Gamer Buddy"; Types: custom; Flags: fixed
Name: "pawnio"; Description: "PawnIO driver, for processor temperature (downloaded from its maker)"; Types: custom

[Tasks]
Name: "startup"; Description: "Start Gamer Buddy when Windows starts"
Name: "desktopicon"; Description: "Create a desktop shortcut"

[Files]
Source: "{#Source}\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
Source: "NOTICES.txt"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{group}\Gamer Buddy"; Filename: "{app}\GamerBuddy.exe"
Name: "{autodesktop}\Gamer Buddy"; Filename: "{app}\GamerBuddy.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\GamerBuddy.exe"; Parameters: "--setup-tasks --startup"; Flags: runhidden waituntilterminated; Tasks: startup
Filename: "{app}\GamerBuddy.exe"; Parameters: "--setup-tasks"; Flags: runhidden waituntilterminated; Tasks: not startup
Filename: "{app}\GamerBuddy.exe"; Description: "Open Gamer Buddy"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{app}\GamerBuddy.exe"; Parameters: "--remove-tasks"; Flags: runhidden waituntilterminated; RunOnceId: "tasks"

[Code]
var
  Restart: Boolean;

function PawnInstalled: Boolean;
begin
  Result := RegKeyExists(HKLM64, 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO');
end;

function WebViewInstalled: Boolean;
var
  V: String;
  Key: String;
begin
  Key := 'SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';
  Result := (RegQueryStringValue(HKLM32, Key, 'pv', V) or RegQueryStringValue(HKCU, Key, 'pv', V)) and (V <> '') and (V <> '0.0.0.0');
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpSelectComponents) and PawnInstalled then
  begin
    WizardForm.ComponentsList.Checked[1] := False;
    WizardForm.ComponentsList.ItemEnabled[1] := False;
    WizardForm.ComponentsList.ItemCaption[1] := 'PawnIO driver (already installed)';
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
begin
  Result := True;
  if (CurPageID = wpSelectComponents) and not PawnInstalled and not WizardIsComponentSelected('pawnio') then
    if SuppressibleTaskDialogMsgBox('Install without PawnIO?',
      'Without PawnIO, Gamer Buddy cannot show your processor temperature. Everything else works. You can add it later from Settings.',
      mbConfirmation, MB_YESNO, ['Keep PawnIO', 'Continue without it'], 0, IDNO) = IDYES then
      WizardSelectComponents('pawnio');
end;

{ Downloads one installer and runs it. Setup carries on if this fails. }
function Fetch(Url, Name, Hash, Params, Label_: String): Boolean;
var
  Code: Integer;
begin
  Result := False;
  WizardForm.StatusLabel.Caption := 'Getting ' + Label_ + '...';
  try
    DownloadTemporaryFile(Url, Name, Hash, nil);
    if Exec(ExpandConstant('{tmp}\') + Name, Params, '', SW_HIDE, ewWaitUntilTerminated, Code) then
    begin
      Result := (Code = 0) or (Code = 3010);
      if Code = 3010 then Restart := True;
    end;
    if not Result then Log(Label_ + ' ended with code ' + IntToStr(Code));
  except
    Log(Label_ + ': ' + GetExceptionMessage);
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssInstall then Exit;
  if not WebViewInstalled then
    if not Fetch('{#WebViewUrl}', 'MicrosoftEdgeWebview2Setup.exe', '', '/silent /install', 'Microsoft WebView2') then
      SuppressibleMsgBox('Microsoft WebView2 could not be installed. Gamer Buddy needs it to show its screens: check your connection and run this setup again.', mbError, MB_OK, IDOK);
  if WizardIsComponentSelected('pawnio') and not PawnInstalled then
    if not Fetch('{#PawnUrl}', 'PawnIO_setup.exe', '{#PawnHash}', '-install -silent', 'PawnIO') then
      SuppressibleMsgBox('PawnIO could not be installed, so processor temperature is off. Everything else works. You can add it later from Settings.', mbInformation, MB_OK, IDOK);
end;

function NeedRestart: Boolean;
begin
  Result := Restart;
end;
