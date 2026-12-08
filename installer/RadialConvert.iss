#ifndef Payload
  #error Build with scripts\package.ps1
#endif
#define ReleaseVersion GetVersionNumbersString(Payload + "\RadialConvert.exe")
[Setup]
SetupIconFile=..\assets\icon.ico
AppId={{7F3D9FA7-FCB0-4DAC-AEB8-A3C2618F269C}
AppName=RadialConvert
AppVersion={#AppVersion}
VersionInfoVersion={#ReleaseVersion}
DefaultDirName={localappdata}\Programs\RadialConvert
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
UninstallDisplayIcon={app}\RadialConvert.exe
OutputDir={#ReleaseDir}
OutputBaseFilename=RadialConvert-{#AppVersion}-win-x64-setup
Compression=lzma2/fast
SolidCompression=yes
CloseApplications=no
RestartApplications=no

[Files]
Source: "{#Payload}\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs
Source: "{#Manifest}"; DestName: "payload-list.txt"; Flags: dontcopy

[Code]
var
  CurrentFiles: TStringList;
  PreviousFiles: String;

function ShellCommand(Flag: String): Boolean;
var
  Code: Integer;
begin
  Result := Exec(ExpandConstant('{app}\RadialConvert.exe'), Flag, ExpandConstant('{app}'),
    SW_HIDE, ewWaitUntilTerminated, Code) and (Code = 0);
  if not Result then Log(Format('RadialConvert %s failed (%d)', [Flag, Code]));
end;

procedure RemoveRetiredFiles;
var
  Prior: TStringList;
  I: Integer;
  Name, Target: String;
begin
  Prior := TStringList.Create;
  try
    Prior.Text := PreviousFiles;
    for I := 0 to Prior.Count - 1 do begin
      Name := Prior[I];
      if (Name <> '') and (Name[1] <> '\') and (Pos(':', Name) = 0) and
         (Pos('..', Name) = 0) and (Pos('/', Name) = 0) and (CurrentFiles.IndexOf(Name) < 0) then begin
        Target := ExpandConstant('{app}\') + Name;
        if FileExists(Target) and not DeleteFile(Target) then
          RaiseException('Could not remove retired package file: ' + Name);
        if Pos('\', Name) > 0 then RemoveDir(ExtractFileDir(Target));
      end;
    end;
  finally
    Prior.Free;
  end;
end;

procedure InitializeWizard;
begin
  PreviousFiles := GetPreviousData('PayloadFiles', '');
  ExtractTemporaryFile('payload-list.txt');
  CurrentFiles := TStringList.Create;
  CurrentFiles.LoadFromFile(ExpandConstant('{tmp}\payload-list.txt'));
end;

procedure RegisterPreviousData(PreviousDataKey: Integer);
begin
  SetPreviousData(PreviousDataKey, 'PayloadFiles', CurrentFiles.Text);
end;

procedure CurStepChanged(CurStep: TSetupStep);
begin
  if CurStep = ssPostInstall then begin
    if not ShellCommand('--install-shell') then
      RaiseException('Explorer registration failed. Check the existing RadialConvert registration.');
    RemoveRetiredFiles;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
    if not ShellCommand('--uninstall-shell') then
      RaiseException('Could not unregister RadialConvert before removing its files.');
end;
