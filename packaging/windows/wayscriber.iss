#ifndef MyAppVersion
  #error MyAppVersion must be defined with /DMyAppVersion=...
#endif
#ifndef MyBundleDir
  #error MyBundleDir must be defined with /DMyBundleDir=...
#endif
#ifndef MyOutputDir
  #error MyOutputDir must be defined with /DMyOutputDir=...
#endif
#ifndef MyOutputBaseFilename
  #error MyOutputBaseFilename must be defined with /DMyOutputBaseFilename=...
#endif
#ifndef MyIconFile
  #error MyIconFile must be defined with /DMyIconFile=...
#endif
#ifndef MyLicenseFile
  #error MyLicenseFile must be defined with /DMyLicenseFile=...
#endif

[Setup]
AppId={{E1A366A2-0552-4A11-AF22-25DFCE45B46F}
AppName=Wayscriber
AppVersion={#MyAppVersion}
AppVerName=Wayscriber {#MyAppVersion}
AppPublisher=devmobasa
AppPublisherURL=https://wayscriber.com
AppSupportURL=https://github.com/devmobasa/wayscriber/issues
AppUpdatesURL=https://github.com/devmobasa/wayscriber/releases
DefaultDirName={localappdata}\Programs\Wayscriber
DefaultGroupName=Wayscriber
DisableDirPage=yes
DisableProgramGroupPage=yes
MinVersion=10.0.22000
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=no
RestartApplications=no
UninstallDisplayName=Wayscriber
UninstallDisplayIcon={app}\Wayscriber.exe
SetupIconFile={#MyIconFile}
LicenseFile={#MyLicenseFile}
OutputDir={#MyOutputDir}
OutputBaseFilename={#MyOutputBaseFilename}
ChangesEnvironment=yes
Compression=lzma2
SolidCompression=yes
WizardStyle=modern

[InstallDelete]
; Clear any prior direct or active-bundle install payload so upgrades never leave stale files inside {app}\app.
Type: filesandordirs; Name: "{app}\app"
Type: files; Name: "{app}\active-bundle"
Type: filesandordirs; Name: "{app}\bundles"

[Files]
Source: "{#MyBundleDir}\launcher\Wayscriber.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "{#MyBundleDir}\launcher\bin\wayscriber.exe"; DestDir: "{app}\bin"; Flags: ignoreversion
Source: "{#MyBundleDir}\*"; DestDir: "{app}\app"; Excludes: "\launcher,\launcher\*"; Flags: ignoreversion recursesubdirs
Source: "{#MyIconFile}"; DestDir: "{app}"; DestName: "application.ico"; Flags: ignoreversion

[Tasks]
Name: "addtopath"; Description: "Add wayscriber command to PATH"
Name: "autostart"; Description: "Start Wayscriber in the background at sign-in"; Flags: unchecked
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; Flags: unchecked

[Registry]
Root: HKCU; Subkey: "Software\Microsoft\Windows\CurrentVersion\Run"; ValueType: string; ValueName: "Wayscriber"; ValueData: """{app}\Wayscriber.exe"" --background"; Flags: uninsdeletevalue; Tasks: autostart

[Icons]
Name: "{group}\Wayscriber"; Filename: "{app}\Wayscriber.exe"; WorkingDir: "{app}"; IconFilename: "{app}\application.ico"
Name: "{group}\Wayscriber Settings"; Filename: "{app}\app\companion\wayscriber-configurator.exe"; WorkingDir: "{app}\app\companion"; IconFilename: "{app}\application.ico"
Name: "{autodesktop}\Wayscriber"; Filename: "{app}\Wayscriber.exe"; WorkingDir: "{app}"; IconFilename: "{app}\application.ico"; Tasks: desktopicon

[Run]
Filename: "{app}\Wayscriber.exe"; Description: "{cm:LaunchProgram,Wayscriber}"; Flags: nowait postinstall skipifsilent

[Code]
const
  EnvironmentKey = 'Environment';
  PathValueName = 'Path';
  RunKey = 'Software\Microsoft\Windows\CurrentVersion\Run';
  RunValueName = 'Wayscriber';

function IsFileLocked(const FileName: string): Boolean;
var
  Stream: TFileStream;
begin
  Result := False;
  if not FileExists(FileName) then
    Exit;

  try
    Stream := TFileStream.Create(FileName, fmOpenReadWrite);
    Stream.Free;
  except
    Result := True;
  end;
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  BundlesDir, BundleDir, RunningMessage: string;
  FindRec: TFindRec;
begin
  Result := '';
  RunningMessage := 'Wayscriber or Wayscriber Settings is still running from this folder. Close it and run the installer again.';

  if IsFileLocked(ExpandConstant('{app}\Wayscriber.exe')) or
     IsFileLocked(ExpandConstant('{app}\bin\wayscriber.exe')) or
     IsFileLocked(ExpandConstant('{app}\app\wayscriber.exe')) or
     IsFileLocked(ExpandConstant('{app}\app\companion\wayscriber-configurator.exe')) then
  begin
    Result := RunningMessage;
    Exit;
  end;

  BundlesDir := ExpandConstant('{app}\bundles');
  if DirExists(BundlesDir) then
  begin
    if FindFirst(BundlesDir + '\*', FindRec) then
    begin
      try
        repeat
          if ((FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0) and
             (FindRec.Name <> '.') and (FindRec.Name <> '..') then
          begin
            BundleDir := BundlesDir + '\' + FindRec.Name;
            if IsFileLocked(BundleDir + '\wayscriber.exe') or
               IsFileLocked(BundleDir + '\companion\wayscriber-configurator.exe') then
            begin
              Result := RunningMessage;
              Exit;
            end;
          end;
        until not FindNext(FindRec);
      finally
        FindClose(FindRec);
      end;
    end;
  end;
end;

function NormalizePathEntry(const Value: string): string;
var
  Trimmed: string;
begin
  Trimmed := Trim(Value);
  if (Length(Trimmed) >= 2) and (Trimmed[1] = '"') and (Trimmed[Length(Trimmed)] = '"') then
    Trimmed := Copy(Trimmed, 2, Length(Trimmed) - 2);
  while (Length(Trimmed) > 0) and (Trimmed[Length(Trimmed)] = '\') do
    Delete(Trimmed, Length(Trimmed), 1);
  Result := Uppercase(Trimmed);
end;

function PathContainsEntry(const PathValue, Target: string): Boolean;
var
  Remaining, Entry, NormalizedTarget: string;
  SepPos: Integer;
begin
  Result := False;
  NormalizedTarget := NormalizePathEntry(Target);
  Remaining := PathValue;
  while Length(Remaining) > 0 do
  begin
    SepPos := Pos(';', Remaining);
    if SepPos > 0 then
    begin
      Entry := Copy(Remaining, 1, SepPos - 1);
      Delete(Remaining, 1, SepPos);
    end
    else
    begin
      Entry := Remaining;
      Remaining := '';
    end;
    if NormalizePathEntry(Entry) = NormalizedTarget then
    begin
      Result := True;
      Exit;
    end;
  end;
end;

procedure AddToUserPath(const Directory: string);
var
  CurrentPath, NewPath: string;
begin
  if RegValueExists(HKEY_CURRENT_USER, EnvironmentKey, PathValueName) then
  begin
    if not RegQueryStringValue(HKEY_CURRENT_USER, EnvironmentKey, PathValueName, CurrentPath) then
      Exit;
  end
  else
    CurrentPath := '';

  if PathContainsEntry(CurrentPath, Directory) then
    Exit;

  if (Length(CurrentPath) > 0) and (CurrentPath[Length(CurrentPath)] <> ';') then
    NewPath := CurrentPath + ';' + Directory
  else
    NewPath := CurrentPath + Directory;

  RegWriteExpandStringValue(HKEY_CURRENT_USER, EnvironmentKey, PathValueName, NewPath);
end;

procedure RemoveFromUserPath(const Directory: string);
var
  CurrentPath, Remaining, Entry, NewPath, NormalizedTarget: string;
  SepPos: Integer;
  Changed: Boolean;
begin
  if not RegQueryStringValue(HKEY_CURRENT_USER, EnvironmentKey, PathValueName, CurrentPath) then
    Exit;

  NormalizedTarget := NormalizePathEntry(Directory);
  Remaining := CurrentPath;
  NewPath := '';
  Changed := False;

  while Length(Remaining) > 0 do
  begin
    SepPos := Pos(';', Remaining);
    if SepPos > 0 then
    begin
      Entry := Copy(Remaining, 1, SepPos - 1);
      Delete(Remaining, 1, SepPos);
    end
    else
    begin
      Entry := Remaining;
      Remaining := '';
    end;

    if NormalizePathEntry(Entry) = NormalizedTarget then
      Changed := True
    else if Length(Trim(Entry)) > 0 then
    begin
      if Length(NewPath) > 0 then
        NewPath := NewPath + ';';
      NewPath := NewPath + Entry;
    end;
  end;

  if Changed then
  begin
    if Length(NewPath) > 0 then
      RegWriteExpandStringValue(HKEY_CURRENT_USER, EnvironmentKey, PathValueName, NewPath)
    else
      RegDeleteValue(HKEY_CURRENT_USER, EnvironmentKey, PathValueName);
  end;
end;

procedure RemoveAutostartIfOwned;
var
  CurrentValue, ExpectedValue: string;
begin
  if not RegQueryStringValue(HKEY_CURRENT_USER, RunKey, RunValueName, CurrentValue) then
    Exit;

  ExpectedValue := '"' + ExpandConstant('{app}\Wayscriber.exe') + '" --background';
  if CurrentValue = ExpectedValue then
    RegDeleteValue(HKEY_CURRENT_USER, RunKey, RunValueName);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then
  begin
    if WizardIsTaskSelected('addtopath') then
      AddToUserPath(ExpandConstant('{app}\bin'))
    else
      RemoveFromUserPath(ExpandConstant('{app}\bin'));

    if not WizardIsTaskSelected('autostart') then
      RemoveAutostartIfOwned;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usPostUninstall then
    RemoveFromUserPath(ExpandConstant('{app}\bin'));
end;
