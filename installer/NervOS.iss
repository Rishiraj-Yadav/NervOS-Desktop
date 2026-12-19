#ifndef Payload
  #error Build through installer/Build.ps1 with a fresh self-contained publish directory
#endif

[Setup]
AppId={{3626237D-638F-45BB-9FB4-2183F3D4C3BB}
AppName=NervOS
AppVersion=0.1.0-rc.2
AppPublisher=NervOS
AppVerName=NervOS 0.1.0-rc.2 (unsigned internal test)
VersionInfoVersion=0.1.0.2
VersionInfoProductVersion=0.1.0.2
VersionInfoProductTextVersion=0.1.0-rc.2
PrivilegesRequired=lowest
MinVersion=10.0.22000
ArchitecturesAllowed=x64os
ArchitecturesInstallIn64BitMode=x64os
DefaultDirName={localappdata}\Programs\NervOS
DisableDirPage=yes
DisableProgramGroupPage=yes
OutputBaseFilename=NervOS-Setup
UninstallDisplayIcon={app}\NervOS.exe
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=no
RestartApplications=no
SetupMutex=NervOS.Setup.3626237D
UsePreviousTasks=no

[Tasks]
Name: "desktopicon"; Description: "Create a desktop shortcut"; Flags: unchecked
Name: "startup"; Description: "Start NervOS when I sign in"; Flags: unchecked

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{userprograms}\NervOS"; Filename: "{app}\NervOS.exe"
Name: "{userdesktop}\NervOS"; Filename: "{app}\NervOS.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\NervOS.exe"; Description: "Open NervOS"; Flags: postinstall nowait skipifsilent

[Code]
const
  QuitMessage = 'Quit NervOS from Settings or its tray menu, then try again. Closing the window may leave tasks running.';
  LegacyLink = '{userstartup}\NervOS.lnk';
  CurrentLink = '{userstartup}\NervOS Desktop.lnk';

function Attributes(Name: String): LongWord;
  external 'GetFileAttributesW@kernel32.dll stdcall';
function OpenExclusive(Name: String; Access, Sharing: LongWord; Security: NativeInt;
  Disposition, Flags: LongWord; Template: NativeInt): NativeInt;
  external 'CreateFileW@kernel32.dll stdcall';
function ReleaseFile(Handle: NativeInt): Boolean;
  external 'CloseHandle@kernel32.dll stdcall';

function FilesAvailable: Boolean;
var
  Name: String;
  Handle: NativeInt;
begin
  Name := ExpandConstant('{app}\NervOS.exe');
  Result := not FileExists(Name);
  if Result then exit;
  { A mapped executable, including the M1 shell, cannot be opened for exclusive writing. }
  Handle := OpenExclusive(Name, $40000000, 0, 0, 3, 0, 0);
  Result := Handle <> -1;
  if Result then ReleaseFile(Handle);
end;

function OwnShortcut(const Link: String): Boolean;
var
  Shell, Shortcut: Variant;
begin
  Result := False;
  if not FileExists(ExpandConstant(Link)) then exit;
  try
    Shell := CreateOleObject('WScript.Shell');
    Shortcut := Shell.CreateShortcut(ExpandConstant(Link));
    Result := (CompareText(Shortcut.TargetPath, ExpandConstant('{app}\NervOS.exe')) = 0)
      and (Shortcut.Arguments = '');
  except
    Result := False;
  end;
end;

var
  TasksInitialized: Boolean;

procedure CurPageChanged(CurPageID: Integer);
var
  I: Integer;
  Arg: String;
begin
  { The task controls exist only after the page has been initialized.
    Keep user changes on Back and respect explicit setup task arguments. }
  if (CurPageID <> wpSelectTasks) or TasksInitialized then exit;
  TasksInitialized := True;
  for I := 1 to ParamCount do begin
    Arg := Uppercase(ParamStr(I));
    if (Pos('/TASKS=', Arg) = 1) or (Pos('/MERGETASKS=', Arg) = 1) then exit;
  end;
  if OwnShortcut(CurrentLink) or OwnShortcut(LegacyLink) then WizardSelectTasks('startup');
  if OwnShortcut('{userdesktop}\NervOS.lnk') then WizardSelectTasks('desktopicon');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  Result := '';
  if not FilesAvailable then Result := QuitMessage
  else if WizardIsTaskSelected('startup') and FileExists(ExpandConstant(CurrentLink))
    and not OwnShortcut(CurrentLink) then
    Result := 'A different sign-in shortcut has the same name. Clear the startup option and try again.';
end;

procedure RemoveOwnedLink(const Link: String);
begin
  if OwnShortcut(Link) then DeleteFile(ExpandConstant(Link));
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep <> ssPostInstall then exit;
  if WizardIsTaskSelected('startup') then begin
    if not OwnShortcut(CurrentLink) then
      CreateShellLink(ExpandConstant(CurrentLink), 'NervOS', ExpandConstant('{app}\NervOS.exe'),
        '', ExpandConstant('{app}'), '', 0, SW_SHOWNORMAL);
  end else RemoveOwnedLink(CurrentLink);
  RemoveOwnedLink(LegacyLink);
  if not WizardIsTaskSelected('desktopicon') then RemoveOwnedLink('{userdesktop}\NervOS.lnk');
end;

function InitializeUninstall: Boolean;
begin
  Result := FilesAvailable;
  if not Result then SuppressibleMsgBox(QuitMessage, mbError, MB_OK, IDOK);
end;

function PlainDirectory(const Folder: String): Boolean;
begin
  Result := DirExists(Folder) and ((Attributes(Folder) and $400) = 0);
end;

function IsGenerated(const Name, Suffix: String): Boolean;
var
  I: Integer;
begin
  Result := False;
  if (Length(Name) <> 32 + Length(Suffix)) or (Copy(Name, 33, Length(Suffix)) <> Suffix) then exit;
  for I := 1 to 32 do
    if Pos(Name[I], '0123456789abcdefABCDEF') = 0 then exit;
  Result := True;
end;

var
  RemovalFailed: Boolean;

procedure RemoveFile(const Folder, Name: String);
var
  Path: String;
begin
  Path := Folder + '\' + Name;
  if not FileExists(Path) then exit;
  if ((Attributes(Path) and $400) <> 0) or not DeleteFile(Path) then RemovalFailed := True;
end;

procedure RemoveDatabase(const Folder, Name: String);
begin
  if not DirExists(Folder) then exit;
  if not PlainDirectory(Folder) then begin
    RemovalFailed := True;
    exit;
  end;
  RemoveFile(Folder, Name);
  RemoveFile(Folder, Name + '-wal');
  RemoveFile(Folder, Name + '-shm');
  RemoveFile(Folder, Name + '-journal');
  RemoveDir(Folder);
end;

procedure RemoveGenerated(const Folder, Suffix: String);
var
  Entry: TFindRec;
begin
  if not DirExists(Folder) then exit;
  if not PlainDirectory(Folder) then begin
    RemovalFailed := True;
    exit;
  end;
  if FindFirst(Folder + '\*' + Suffix, Entry) then begin
    try
      repeat
        if IsGenerated(Entry.Name, Suffix) then begin
          if Suffix = '.db' then RemoveDatabase(Folder, Entry.Name)
          else RemoveFile(Folder, Entry.Name);
        end;
      until not FindNext(Entry);
    finally
      FindClose(Entry);
    end;
  end;
  RemoveDir(Folder);
end;

procedure RemoveLocalData;
var
  Root: String;
begin
  Root := ExpandConstant('{localappdata}\NervOS');
  RemovalFailed := not PlainDirectory(Root);
  if not RemovalFailed then begin
    RemoveDatabase(Root + '\Data', 'nervos.db');
    RemoveDatabase(Root + '\Backups', 'pre-upgrade.db');
    RemoveGenerated(Root + '\Backups', '.db');
    RemoveGenerated(Root + '\Credentials', '.bin');
    if PlainDirectory(Root + '\Logs') then RemoveDir(Root + '\Logs');
    RemoveDir(Root);
  end;
  if RemovalFailed then
    MsgBox('Some local data could not be removed. Check folder permissions and linked folders.', mbError, MB_OK);
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then begin
    RemoveOwnedLink(CurrentLink);
    RemoveOwnedLink(LegacyLink);
  end;
  if (CurUninstallStep <> usPostUninstall) or UninstallSilent then exit;
  if not DirExists(ExpandConstant('{localappdata}\NervOS')) then exit;
  if MsgBox('Also permanently remove NervOS data for this Windows account?' + #13#10 +
    'This deletes profiles, settings, history, results, remembered keys and the migration backup.' + #13#10 +
    'Exports are preserved. Choose No to keep your data for reinstall.',
    mbConfirmation, MB_YESNO or MB_DEFBUTTON2) = IDYES then RemoveLocalData;
end;
