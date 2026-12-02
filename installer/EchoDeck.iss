; Tempo installer (Inno Setup 6). The CI workflow passes AppVersion, SourceDir and IconFile on the command line;
; the defaults below also let you compile it by hand after `dotnet publish -c Release -o ..\publish`.

#ifndef AppVersion
  #define AppVersion "1.0.0"
#endif
#ifndef SourceDir
  #define SourceDir "..\publish"
#endif
#ifndef IconFile
  #define IconFile "..\EchoDeck\Assets\app.ico"
#endif

#define AppName "Tempo"
#define AppExe  "Tempo.exe"

[Setup]
AppId={{3C7A9E52-8B41-4D6F-A1E8-5F2D90B7C614}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher=Deefxult
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
OutputBaseFilename=Tempo-Setup-{#AppVersion}
SetupIconFile={#IconFile}
UninstallDisplayIcon={app}\{#AppExe}
; Smallest possible installer
Compression=lzma2/ultra64
SolidCompression=yes
LZMAUseSeparateProcess=yes
WizardStyle=modern
; Tempo's own pictures (installer\make-wizard-images.py draws them from the logo), one per Windows scaling; Setup picks the one that fits.
WizardImageFile=wizard-large-164x314.bmp,wizard-large-192x386.bmp,wizard-large-246x459.bmp,wizard-large-273x556.bmp,wizard-large-328x604.bmp
WizardSmallImageFile=wizard-small-55x55.bmp,wizard-small-64x68.bmp,wizard-small-83x80.bmp,wizard-small-92x97.bmp,wizard-small-110x106.bmp
DisableWelcomePage=no
UninstallDisplayName={#AppName}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; Tells Explorer to refresh file associations after install/uninstall.
ChangesAssociations=yes
; Per-user install by default (no admin prompt); the wizard offers "all users" if wanted.
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Messages]
WelcomeLabel1=Welcome to [name]
WelcomeLabel2=This installs [name/ver] on your computer.%n%nTempo plays video and music, and has an encrypted Anonymous Mode.%n%nIf Tempo is open, Setup closes it first.
FinishedHeadingLabel=Tempo is ready
FinishedLabel=[name] is installed. To remove it later, use Uninstall in the Start menu or in Windows Settings > Apps; the uninstaller asks whether to delete Tempo's data too.

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"; Flags: unchecked
Name: "fileassoc"; Description: "Register {#AppName} for video and audio files (MP4, MKV, AVI, MP3, FLAC ...)"; GroupDescription: "File associations:"

[Files]
; Everything from dotnet publish, including the libvlc\win-x64 folder LibVLC needs at runtime.
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; An upgrade from the EchoDeck build: remove what the old name left behind (settings, the vault and its key are never touched).
Type: files; Name: "{app}\EchoDeck.exe"
Type: files; Name: "{autoprograms}\EchoDeck\EchoDeck.lnk"
Type: dirifempty; Name: "{autoprograms}\EchoDeck"
Type: files; Name: "{autodesktop}\EchoDeck.lnk"

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; HKA = HKCU for a per-user install, HKLM for an all-users install.

; --- ProgIDs: what Explorer runs when a registered file is opened ("%1" = file path, read from the command line)

Root: HKA; Subkey: "Software\Classes\Tempo.Video"; ValueType: string; ValueName: ""; ValueData: "{#AppName} video file"; Flags: uninsdeletekey; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Tempo.Video\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#AppExe},0"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Tempo.Video\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" ""%1"""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Tempo.Audio"; ValueType: string; ValueName: ""; ValueData: "{#AppName} audio file"; Flags: uninsdeletekey; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Tempo.Audio\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#AppExe},0"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Tempo.Audio\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" ""%1"""; Tasks: fileassoc

; --- Application registration: shows up in "Open with" for every supported extension, and in Settings > Default apps
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}"; ValueType: string; ValueName: "FriendlyAppName"; ValueData: "{#AppName}"; Flags: uninsdeletekey; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#AppExe}"" ""%1"""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".mp4"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".mkv"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".avi"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".mov"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".wmv"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".webm"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".m4v"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".mp3"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".flac"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".wav"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".m4a"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".aac"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".ogg"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".opus"; ValueData: ""; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\Applications\{#AppExe}\SupportedTypes"; ValueType: string; ValueName: ".wma"; ValueData: ""; Tasks: fileassoc

Root: HKA; Subkey: "Software\Clients\Media\Tempo"; Flags: uninsdeletekey; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities"; ValueType: string; ValueName: "ApplicationName"; ValueData: "{#AppName}"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities"; ValueType: string; ValueName: "ApplicationDescription"; ValueData: "Modern video and music player with an encrypted Anonymous Mode"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mp4"; ValueData: "Tempo.Video"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mkv"; ValueData: "Tempo.Video"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".avi"; ValueData: "Tempo.Video"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mov"; ValueData: "Tempo.Video"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".wmv"; ValueData: "Tempo.Video"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".webm"; ValueData: "Tempo.Video"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".m4v"; ValueData: "Tempo.Video"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".mp3"; ValueData: "Tempo.Audio"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".flac"; ValueData: "Tempo.Audio"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".wav"; ValueData: "Tempo.Audio"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".m4a"; ValueData: "Tempo.Audio"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".aac"; ValueData: "Tempo.Audio"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".ogg"; ValueData: "Tempo.Audio"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".opus"; ValueData: "Tempo.Audio"; Tasks: fileassoc
Root: HKA; Subkey: "Software\Clients\Media\Tempo\Capabilities\FileAssociations"; ValueType: string; ValueName: ".wma"; ValueData: "Tempo.Audio"; Tasks: fileassoc
Root: HKA; Subkey: "Software\RegisteredApplications"; ValueType: string; ValueName: "Tempo"; ValueData: "Software\Clients\Media\Tempo\Capabilities"; Flags: uninsdeletevalue; Tasks: fileassoc

; --- Offer Tempo for each extension (OpenWithProgids) without overriding whatever the user currently uses
Root: HKA; Subkey: "Software\Classes\.mp4\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Video"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.mkv\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Video"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.avi\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Video"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.mov\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Video"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.wmv\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Video"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.webm\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Video"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.m4v\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Video"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.mp3\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Audio"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.flac\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Audio"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.wav\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Audio"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.m4a\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Audio"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.aac\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Audio"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.ogg\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Audio"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.opus\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Audio"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc
Root: HKA; Subkey: "Software\Classes\.wma\OpenWithProgids"; ValueType: string; ValueName: "Tempo.Audio"; ValueData: ""; Flags: uninsdeletevalue uninsdeletekeyifempty; Tasks: fileassoc

[Run]
Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent
; Windows 10/11 never lets an installer silently take over defaults; open the page where the user can confirm it.
Filename: "ms-settings:defaultapps"; Description: "Open Windows Default apps to make {#AppName} the default player"; Flags: shellexec postinstall skipifsilent unchecked; Tasks: fileassoc

[Code]
// The installer drops %LOCALAPPDATA%\Tempo\fresh-install.flag on a brand-new install only (not on an upgrade).
// settings.json outlives an uninstall, so without the flag a reinstall would skip the first-run splash + onboarding.
// Uninstalling removes the program only, unless the user ticks more in the uninstaller's own page (further down): the Anonymous Mode
// files, the encryption key and passcode, and Tempo's settings and everything else. Nothing is ticked by default, because the key
// is the only way to open encrypted files.
var
  FreshInstall: Boolean;

function WasInstalledBefore: Boolean;
var
  Key: String;
begin
  Key := 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{3C7A9E52-8B41-4D6F-A1E8-5F2D90B7C614}_is1';
  Result := RegKeyExists(HKCU, Key) or RegKeyExists(HKLM, Key);
end;

function InitializeSetup: Boolean;
begin
  FreshInstall := not WasInstalledBefore;
  Result := True;
end;

procedure RemoveOldRegistration;
begin
  // file-type registration left by the old "EchoDeck" name (current user; harmless if absent)
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\EchoDeck.Video');
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\EchoDeck.Audio');
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\Applications\EchoDeck.exe');
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Clients\Media\EchoDeck');
  RegDeleteValue(HKCU, 'Software\RegisteredApplications', 'EchoDeck');
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Dir: String;
begin
  if CurStep = ssPostInstall then
  begin
    RemoveOldRegistration;
    if FreshInstall then
    begin
      Dir := ExpandConstant('{localappdata}\Tempo');
      ForceDirectories(Dir);
      SaveStringToFile(Dir + '\fresh-install.flag', '1', False);
    end;
  end;
end;

// ------------------------------------------------------------------ closing Tempo (Setup and Uninstall)

const
  AppProcess = '{#AppExe}';

function IsTempoRunning: Boolean;
var
  ResultCode: Integer;
begin
  // tasklist lists the process when it exists; find answers 0 when the name is in that list
  Result := Exec(ExpandConstant('{cmd}'),
    '/C tasklist /FI "IMAGENAME eq ' + AppProcess + '" /NH | find /I "' + AppProcess + '" > nul',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0);
end;

function WaitUntilClosed(Milliseconds: Integer): Boolean;
var
  Waited: Integer;
begin
  Waited := 0;
  while IsTempoRunning and (Waited < Milliseconds) do
  begin
    Sleep(300);
    Waited := Waited + 300;
  end;
  Result := not IsTempoRunning;
end;

// Asks Tempo to close the normal way first (it saves its settings), and only forces it after a few seconds.
function CloseTempo: Boolean;
var
  ResultCode: Integer;
begin
  Result := True;
  if not IsTempoRunning then Exit;

  Exec(ExpandConstant('{cmd}'), '/C taskkill /IM ' + AppProcess + ' > nul 2>&1', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  if WaitUntilClosed(6000) then Exit;

  Exec(ExpandConstant('{cmd}'), '/C taskkill /F /T /IM ' + AppProcess + ' > nul 2>&1', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Result := WaitUntilClosed(3000);
end;

// Setup: an open Tempo would hold its files, so it is closed before anything is copied.
function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not CloseTempo then
    Result := 'Tempo is open and could not be closed. Close it yourself, then run Setup again.';
end;

// ------------------------------------------------------------------ Uninstall: what else to delete

var
  DeleteVault: Boolean;      // the Anonymous Mode files: %USERPROFILE%\.EchoDeckVault
  DeleteKey: Boolean;        // vault.key and pin.dat (the encryption key and the passcode record)
  DeleteSettings: Boolean;   // everything else Tempo saved in %LOCALAPPDATA%\Tempo
  VaultBox, KeyBox, SettingsBox: TNewCheckBox;

function AddText(Form: TSetupForm; const Text: String; Left, Top, Width: Integer; Bold: Boolean): TNewStaticText;
begin
  Result := TNewStaticText.Create(Form);
  Result.Parent := Form;
  Result.Left := Left;
  Result.Top := Top;
  Result.Width := Width;
  Result.Height := ScaleY(15);
  Result.AutoSize := False;
  Result.WordWrap := True;
  if Bold then Result.Font.Style := [fsBold];
  Result.Caption := Text;
  Result.AdjustHeight;   // the height the wrapped text needs
end;

function AddBox(Form: TSetupForm; const Text: String; Left, Top, Width: Integer; Checked: Boolean): TNewCheckBox;
begin
  Result := TNewCheckBox.Create(Form);
  Result.Parent := Form;
  Result.Left := Left;
  Result.Top := Top;
  Result.Width := Width;
  Result.Height := ScaleY(17);
  Result.Caption := Text;
  Result.Checked := Checked;
end;

procedure SelectAllClick(Sender: TObject);
begin
  VaultBox.Checked := True;
  KeyBox.Checked := True;
  SettingsBox.Checked := True;
end;

// The page with the three check boxes. False when the user cancels (the uninstall is then abandoned).
function AskWhatToDelete: Boolean;
var
  Form: TSetupForm;
  Note: TNewStaticText;
  AllButton, OkButton, CancelButton: TNewButton;
  Y, W: Integer;
begin
  // Inno Setup 6.6 and later: the size is given here (not scaled by hand) and cannot change afterwards, so the form is made tall enough
  // for the longest wording and the buttons sit at its bottom edge. True, True: it keeps this size whatever WizardSizePercent is.
  Form := CreateCustomForm(480, 390, True, True);
  try
    Form.Caption := 'Uninstall Tempo';
    Form.Position := poDesktopCenter;
    W := Form.ClientWidth - ScaleX(40);
    Y := ScaleY(16);

    Note := AddText(Form, 'Tempo is removed from this PC. Tick anything else you want deleted too. What stays is found again by a later install.'
      + #13#10 + 'If Tempo is open, it is closed first.', ScaleX(20), Y, W, False);
    Y := Note.Top + Note.Height + ScaleY(16);

    VaultBox := AddBox(Form, 'Anonymous Mode files (the encrypted vault)', ScaleX(20), Y, W, DeleteVault);
    Note := AddText(Form, 'Every file and thumbnail in the hidden .EchoDeckVault folder of your user folder.',
      ScaleX(40), VaultBox.Top + VaultBox.Height + ScaleY(2), W - ScaleX(20), False);
    Y := Note.Top + Note.Height + ScaleY(14);

    KeyBox := AddBox(Form, 'Encryption key and passcode', ScaleX(20), Y, W, DeleteKey);
    Note := AddText(Form, 'Without the key, encrypted files can never be opened again by anyone. Delete it together with the vault files, or keep it.',
      ScaleX(40), KeyBox.Top + KeyBox.Height + ScaleY(2), W - ScaleX(20), False);
    Y := Note.Top + Note.Height + ScaleY(14);

    SettingsBox := AddBox(Form, 'Settings and everything else', ScaleX(20), Y, W, DeleteSettings);
    Note := AddText(Form, 'Settings, playlists, history, saved mods, lyrics, covers, caches and the log. The next install starts clean, with the welcome tour.',
      ScaleX(40), SettingsBox.Top + SettingsBox.Height + ScaleY(2), W - ScaleX(20), False);
    Y := Form.ClientHeight - ScaleY(25) - ScaleY(16);   // the buttons' row

    AllButton := TNewButton.Create(Form);
    AllButton.Parent := Form;
    AllButton.Caption := 'Select all';
    AllButton.Width := ScaleX(88);
    AllButton.Height := ScaleY(25);
    AllButton.Left := ScaleX(20);
    AllButton.Top := Y;
    AllButton.OnClick := @SelectAllClick;

    CancelButton := TNewButton.Create(Form);
    CancelButton.Parent := Form;
    CancelButton.Caption := 'Cancel';
    CancelButton.Width := ScaleX(88);
    CancelButton.Height := ScaleY(25);
    CancelButton.Left := Form.ClientWidth - ScaleX(20) - CancelButton.Width;
    CancelButton.Top := Y;
    CancelButton.ModalResult := mrCancel;
    CancelButton.Cancel := True;

    OkButton := TNewButton.Create(Form);
    OkButton.Parent := Form;
    OkButton.Caption := 'Uninstall';
    OkButton.Width := ScaleX(88);
    OkButton.Height := ScaleY(25);
    OkButton.Left := CancelButton.Left - ScaleX(8) - OkButton.Width;
    OkButton.Top := Y;
    OkButton.ModalResult := mrOk;
    OkButton.Default := True;

    Result := Form.ShowModal = mrOk;
    if Result then
    begin
      DeleteVault := VaultBox.Checked;
      DeleteKey := KeyBox.Checked;
      DeleteSettings := SettingsBox.Checked;
    end;
  finally
    Form.Free();
  end;
end;

function ConfirmText: String;
begin
  Result := 'These will be deleted for good and cannot be brought back:' + #13#10 + #13#10;
  if DeleteVault then Result := Result + '  - the Anonymous Mode files (encrypted vault)' + #13#10;
  if DeleteKey then Result := Result + '  - the encryption key and passcode' + #13#10;
  if DeleteSettings then Result := Result + '  - Tempo''s settings and everything else it saved' + #13#10;
  if DeleteKey and not DeleteVault then
    Result := Result + #13#10 + 'The encrypted files stay, but without the key nobody can ever open them again.' + #13#10;
  Result := Result + #13#10 + 'Continue?';
end;

function InitializeUninstall: Boolean;
var
  Again: Boolean;
begin
  Result := True;

  // a silent uninstall (/SILENT, /VERYSILENT) asks nothing and deletes no data
  if not UninstallSilent then
  begin
    repeat
      Again := False;
      if not AskWhatToDelete then
      begin
        Result := False;
        Exit;
      end;
      if DeleteVault or DeleteKey or DeleteSettings then
        Again := MsgBox(ConfirmText, mbConfirmation, MB_YESNO or MB_DEFBUTTON2) <> IDYES;
    until not Again;
  end;

  if not CloseTempo then
  begin
    MsgBox('Tempo is still open and could not be closed. Close it yourself, then run the uninstaller again.', mbError, MB_OK);
    Result := False;
  end;
end;

// Deletes everything in Dir except the two named files (a name of '' keeps nothing).
procedure DeleteAllExcept(const Dir, Keep1, Keep2: String);
var
  FindRec: TFindRec;
  Path: String;
begin
  if not DirExists(Dir) then Exit;
  if FindFirst(Dir + '\*', FindRec) then
  begin
    try
      repeat
        if (FindRec.Name <> '.') and (FindRec.Name <> '..')
           and (CompareText(FindRec.Name, Keep1) <> 0) and (CompareText(FindRec.Name, Keep2) <> 0) then
        begin
          Path := Dir + '\' + FindRec.Name;
          if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then
            DelTree(Path, True, True, True)
          else
            DeleteFile(Path);
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

// One folder Tempo has used for its data (the current one, and the older EchoDeck and Deefxult ones that are copied from).
procedure CleanDataFolder(const Dir: String);
var
  KeepKey, KeepPin: String;
begin
  if not DirExists(Dir) then Exit;

  if DeleteKey then
  begin
    DeleteFile(Dir + '\vault.key');
    DeleteFile(Dir + '\pin.dat');
  end;

  if DeleteSettings then
  begin
    KeepKey := 'vault.key';
    KeepPin := 'pin.dat';
    if DeleteKey then
    begin
      KeepKey := '';
      KeepPin := '';
    end;
    DeleteAllExcept(Dir, KeepKey, KeepPin);
  end;

  RemoveDir(Dir);   // only works when nothing is left in it
end;

procedure DeleteTempoData;
var
  LocalApp: String;
  FindRec: TFindRec;
begin
  LocalApp := ExpandConstant('{localappdata}');

  if DeleteVault then
  begin
    DelTree(ExpandConstant('{userprofile}') + '\.EchoDeckVault', True, True, True);
    DelTree(ExpandConstant('{userprofile}') + '\.SecureVideoVault', True, True, True);
  end;

  if DeleteKey or DeleteSettings then
  begin
    CleanDataFolder(LocalApp + '\Tempo');
    // the earlier builds' folders: left alone, a later launch would copy their key and settings back in
    CleanDataFolder(LocalApp + '\EchoDeck');
    if FindFirst(LocalApp + '\*Deefxult*', FindRec) then
    begin
      try
        repeat
          if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then
            CleanDataFolder(LocalApp + '\' + FindRec.Name);
        until not FindNext(FindRec);
      finally
        FindClose(FindRec);
      end;
    end;
  end;
end;

// What Tempo registered itself (its own "make default" button), as opposed to what Setup registered: both point at a program that is gone.
procedure RemoveTempoRegistration;
begin
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\Tempo.Video');
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\Tempo.Audio');
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\Applications\Tempo.exe');
  RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Tempo');
  RegDeleteValue(HKCU, 'Software\RegisteredApplications', 'Tempo');
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
  begin
    RemoveTempoRegistration;
    DeleteTempoData;
  end;
end;
