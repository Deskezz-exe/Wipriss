; Wipriss installer (Inno Setup 6.7). Built by tools\build-installer.ps1, which passes AppVersion and SourceDir.
; For one user, without admin rights: %LOCALAPPDATA%\Programs\Wipriss.
;   /UPDATE=1   started by Wipriss itself: closes it, replaces the files, starts it again.

#ifndef AppVersion
  #error Run tools\build-installer.ps1
#endif
#define AppExe "Wipriss.exe"
#define MenuDll "WiprissExplorerMenu.dll"

[Setup]
AppId={{7B1F6A52-3C0E-4E0B-9D53-0E6C5A1B7F42}
AppName=Wipriss
AppVersion={#AppVersion}
AppVerName=Wipriss {#AppVersion}
AppPublisher=Deskezz-exe
AppPublisherURL=https://github.com/Deskezz-exe/Wipriss
AppSupportURL=https://github.com/Deskezz-exe/Wipriss/issues
VersionInfoVersion={#AppVersion}
VersionInfoProductName=Wipriss
VersionInfoDescription=Wipriss
OutputDir={#OutputDir}
OutputBaseFilename=Wipriss-Setup-{#AppVersion}
SetupIconFile=..\src\Wipriss.App\Assets\wipriss.ico
UninstallDisplayIcon={app}\{#AppExe}
UninstallDisplayName=Wipriss
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\Wipriss
DisableDirPage=yes
DisableProgramGroupPage=yes
DisableReadyPage=yes
DisableWelcomePage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
WizardStyle=modern dark hidebevels
WizardBackColor=#111113
WizardImageFile=side.png
WizardImageBackColor=#0E0E10
WizardSmallImageFile=wipriss.png
WizardSmallImageBackColor=#111113
Compression=lzma2/ultra64
SolidCompression=yes
LZMANumBlockThreads=1
; Never Windows' Restart Manager: it would close Explorer because of the menu DLL. Wipriss is asked to exit below.
CloseApplications=no
RestartApplications=no
ShowLanguageDialog=no
TimeStampsInUTC=yes

[Languages]
Name: "ru"; MessagesFile: "compiler:Languages\Russian.isl"
Name: "en"; MessagesFile: "compiler:Default.isl"

[Messages]
ru.WizardSelectTasks=Установка Wipriss
ru.SelectTasksDesc=Островок с нужными функциями вверху экрана. Права администратора не нужны.
ru.SelectTasksLabel2=Программа займёт около 250 МБ в вашей папке пользователя. Удалить её можно в «Параметрах» Windows, как любую другую.
ru.FinishedHeadingLabel=Готово
ru.FinishedLabel=Wipriss установлен. Островок появится вверху экрана, наведите на него мышь.
ru.FinishedLabelNoIcons=Wipriss установлен. Островок появится вверху экрана, наведите на него мышь.
ru.ClickFinish=Настройки открываются значком Wipriss возле часов.
en.FinishedHeadingLabel=Done
en.FinishedLabel=Wipriss is installed. The island appears at the top of the screen: point at it.
en.FinishedLabelNoIcons=Wipriss is installed. The island appears at the top of the screen: point at it.
en.ClickFinish=Settings open from the Wipriss icon near the clock.
en.WizardSelectTasks=Install Wipriss
en.SelectTasksDesc=An island with the tools you need at the top of the screen. No admin rights needed.
en.SelectTasksLabel2=Wipriss takes about 250 MB in your user folder. Remove it in Windows Settings like any other program.

[CustomMessages]
ru.Autostart=Запускать Wipriss вместе с Windows
en.Autostart=Start Wipriss with Windows
ru.DesktopIcon=Ярлык на рабочем столе
en.DesktopIcon=Desktop shortcut
ru.Options=Что включить:
en.Options=Options:
ru.Launch=Запустить Wipriss
en.Launch=Start Wipriss
ru.CloseWindows=Wipriss ещё открыт. Закройте его и окна таблиц, очистителя и конвертера, затем нажмите «Повторить».
en.CloseWindows=Wipriss is still open. Close it together with its table, cleaner and converter windows, then press Retry.
ru.StillRunning=Wipriss ещё открыт, файлы заняты. Ничего не изменено.
en.StillRunning=Wipriss is still open and its files are in use. Nothing was changed.
ru.DeleteData=Удалить из папки %1%n%nзаметки, историю буфера, задачи, настройки и модели голоса?%n%nСохранённые скриншоты и записи останутся на месте.
en.DeleteData=Delete notes, clipboard history, tasks, settings and voice models from%n%n%1 ?%n%nSaved screenshots and recordings stay.

[Tasks]
Name: "autostart"; Description: "{cm:Autostart}"; GroupDescription: "{cm:Options}"; Check: IsFirstInstall
Name: "desktopicon"; Description: "{cm:DesktopIcon}"; GroupDescription: "{cm:Options}"; Flags: unchecked; Check: IsFirstInstall

[InstallDelete]
; Left by an earlier update, when Explorer still had the old menu DLL loaded.
Type: files; Name: "{app}\WiprissExplorerMenu.old-*.dll"

[Files]
; Explorer may have this DLL loaded: it is replaced only when it changed, and the loaded one is moved aside first.
Source: "{#SourceDir}\{#MenuDll}"; DestDir: "{app}"; Flags: ignoreversion; Check: MenuDllChanged; BeforeInstall: MoveMenuDllAside
Source: "{#SourceDir}\*"; DestDir: "{app}"; Excludes: "{#MenuDll},*.pdb"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\Wipriss"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\Wipriss"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Registry]
; Only at the first install: later the switch in Wipriss' settings decides.
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Wipriss"; ValueData: """{app}\{#AppExe}"" --autostart"; Tasks: autostart

[Run]
Filename: "{app}\{#AppExe}"; Parameters: "--updated"; Flags: nowait; Check: IsUpdate
Filename: "{app}\{#AppExe}"; Description: "{cm:Launch}"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
Type: files; Name: "{app}\explorer-menu*.txt"
Type: files; Name: "{app}\WiprissExplorerMenu.old-*.dll"
Type: dirifempty; Name: "{app}"

[Code]
const
  InstanceMutex = 'Local\Wipriss.Instance';

var
  StoppedForUpdate, Installed: Boolean;
  MenuDllState: Integer; { 0 = not looked yet, 1 = same, 2 = changed }

function IsUpdate: Boolean;
begin
  Result := ExpandConstant('{param:UPDATE|0}') = '1';
end;

function IsFirstInstall: Boolean;
begin
  Result := not RegKeyExists(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Uninstall\{7B1F6A52-3C0E-4E0B-9D53-0E6C5A1B7F42}_is1');
end;

{ A running program's file can't be opened for writing. }
function IsInUse(const Name: String): Boolean;
var
  Stream: TFileStream;
begin
  Result := False;
  if not FileExists(Name) then Exit;
  try
    Stream := TFileStream.Create(Name, fmOpenReadWrite);
    Stream.Free;
  except
    Result := True;
  end;
end;

function AnyInUse: Boolean;
var
  Dir: String;
begin
  Dir := ExpandConstant('{app}\');
  Result := CheckForMutexes(InstanceMutex) or IsInUse(Dir + 'Wipriss.exe') or IsInUse(Dir + 'Wipriss.Reader.exe')
    or IsInUse(Dir + 'Wipriss.Cleaner.exe') or IsInUse(Dir + 'Wipriss.Converter.exe') or IsInUse(Dir + 'Wipriss.Voice.exe')
    or IsInUse(Dir + 'Wipriss.Updater.exe') or IsInUse(Dir + 'Wipriss.Helper.exe') or IsInUse(Dir + 'Wipriss.AgentHook.exe');
end;

{ Asks a running Wipriss to exit (it saves everything itself) and waits until its files are free. }
function StopWipriss(Silent: Boolean): Boolean;
var
  Exe: String;
  Code, I, Tries: Integer;
begin
  Result := True;
  Exe := ExpandConstant('{app}\{#AppExe}');
  if CheckForMutexes(InstanceMutex) and FileExists(Exe) then
  begin
    StoppedForUpdate := True;
    Exec(Exe, '--exit', '', SW_HIDE, ewWaitUntilTerminated, Code);
  end;
  if Silent then Tries := 120
  else if FileExists(Exe) then Tries := 40
  else Tries := 2; { a copy from another folder: only the user can close it }
  while True do
  begin
    for I := 1 to Tries do
    begin
      if not AnyInUse then Exit;
      Sleep(250);
    end;
    if Silent or (MsgBox(CustomMessage('CloseWindows'), mbError, MB_RETRYCANCEL) <> IDRETRY) then
    begin
      Result := False;
      Exit;
    end;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
begin
  if StopWipriss(WizardSilent) then Result := '' else Result := CustomMessage('StillRunning');
end;

{ There is no "ready" page: the first page starts the installation. }
procedure CurPageChanged(CurPageID: Integer);
begin
  if CurPageID = wpSelectTasks then WizardForm.NextButton.Caption := SetupMessage(msgButtonInstall);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then Installed := True;
end;

{ An update that could not go on gives the old version back. }
procedure DeinitializeSetup;
var
  Code: Integer;
begin
  if StoppedForUpdate and IsUpdate and not Installed then
    Exec(ExpandConstant('{app}\{#AppExe}'), '--autostart', '', SW_SHOWNORMAL, ewNoWait, Code);
end;

{ ---- Explorer's menu DLL ---- }

function MenuDllChanged: Boolean;
var
  Old: String;
begin
  if MenuDllState = 0 then
  begin
    MenuDllState := 2;
    Old := ExpandConstant('{app}\{#MenuDll}');
    if FileExists(Old) then
    try
      ExtractTemporaryFile('{#MenuDll}');
      if GetSHA256OfFile(Old) = GetSHA256OfFile(ExpandConstant('{tmp}\{#MenuDll}')) then MenuDllState := 1;
    except
      MenuDllState := 2;
    end;
  end;
  Result := MenuDllState = 2;
end;

{ A loaded DLL can't be overwritten, but it can be renamed. }
procedure MoveMenuDllAside;
var
  Old: String;
begin
  Old := ExpandConstant('{app}\{#MenuDll}');
  if FileExists(Old) then
    RenameFile(Old, ExpandConstant('{app}\WiprissExplorerMenu.old-') + GetDateTimeString('yyyymmddhhnnss', #0, #0) + '.dll');
end;

{ ---- Uninstall ---- }

function InitializeUninstall: Boolean;
begin
  Result := StopWipriss(UninstallSilent);
end;

{ A real folder, not a link to somewhere else. }
function IsPlainFolder(const Name: String): Boolean;
var
  Found: TFindRec;
begin
  Result := False;
  if FindFirst(Name, Found) then
  try
    Result := (Found.Attributes and FILE_ATTRIBUTE_DIRECTORY <> 0) and (Found.Attributes and $400 = 0);
  finally
    FindClose(Found);
  end;
end;

procedure DeleteData;
var
  Root: String;
begin
  if not RegQueryStringValue(HKCU, 'Software\Wipriss', 'Folder', Root) or (Root = '') then
    Root := GetEnv('USERPROFILE') + '\Wipriss';
  if not IsPlainFolder(Root) or not IsPlainFolder(Root + '\Служебное') then Exit;
  if MsgBox(FmtMessage(CustomMessage('DeleteData'), [Root]), mbConfirmation, MB_YESNO or MB_DEFBUTTON2) <> IDYES then Exit;
  { Only the folder Wipriss made for itself; the others go only when they are empty. }
  DelTree(Root + '\Служебное', True, True, True);
  RemoveDir(Root + '\Записи');
  RemoveDir(Root + '\Скриншоты');
  if RemoveDir(Root) then
  begin
    RegDeleteValue(HKCU, 'Software\Wipriss', 'Folder');
    RegDeleteKeyIfEmpty(HKCU, 'Software\Wipriss');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Code: Integer;
  Dll: String;
begin
  if CurUninstallStep = usUninstall then
  begin
    Exec(ExpandConstant('{app}\{#AppExe}'), '--remove-traces', '', SW_HIDE, ewWaitUntilTerminated, Code);
    { Explorer may keep the DLL loaded until it restarts: out of the way, so the folder can go. }
    Dll := ExpandConstant('{app}\{#MenuDll}');
    if FileExists(Dll) and not DeleteFile(Dll) then
      RenameFile(Dll, GetTempDir + 'WiprissExplorerMenu.old-' + GetDateTimeString('yyyymmddhhnnss', #0, #0) + '.dll');
  end;
  if (CurUninstallStep = usPostUninstall) and not UninstallSilent then DeleteData;
end;
