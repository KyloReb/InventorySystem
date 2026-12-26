; Inno Setup 6 script — Inventory Management System single-file installer
; Compile after scripts\publish.ps1 and placing SqlLocalDB.msi in publish\ClientPackage:
;   iscc.exe /DMyAppVersion=1.1.0.0 deploy\installer\InventorySystem.iss

#ifndef MyAppVersion
  #define MyAppVersion "1.1.0.0"
#endif
#define MyAppName "Inventory Management System"
#define MyAppPublisher "Inventory Management System"

[Setup]
AppId={{9D4A6E1B-7C3F-4B28-A1D5-6E2F0C8B4A91}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\InventorySystem
DefaultGroupName={#MyAppName}
DisableDirPage=no
PrivilegesRequired=admin
PrivilegesRequiredOverridesAllowed=dialog
; LocalDB MSI requires elevation; {localappdata} still resolves to the interactive user under UAC.
UsedUserAreasWarning=no
MinVersion=10.0
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
OutputDir=..\..\dist
OutputBaseFilename=InventorySystem-Setup-{#MyAppVersion}
Compression=lzma2/ultra64
SolidCompression=yes
WizardStyle=modern
UninstallDisplayIcon={app}\setup.exe

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"

[Tasks]
Name: "desktopicon"; Description: "Create a &desktop shortcut"; GroupDescription: "Additional icons:"
Name: "removeuserdata"; Description: "Also remove saved settings and the local database when uninstalling"; GroupDescription: "Uninstall options:"; Flags: unchecked

[Files]
Source: "..\..\publish\ClientPackage\setup.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\publish\ClientPackage\SqlLocalDB.msi"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\publish\ClientPackage\DEPLOY.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\..\publish\ClientPackage\app\*"; DestDir: "{app}\app"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#MyAppName}"; Filename: "{app}\app\InventorySystem.exe"
Name: "{group}\Uninstall {#MyAppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\app\InventorySystem.exe"; Tasks: desktopicon

[Run]
Filename: "{app}\setup.exe"; Description: "Install SQL Server LocalDB if needed and finish setup"; Flags: postinstall skipifsilent

[UninstallDelete]
; setup.exe copies app\* into {app} root; remove those leftovers too.
Type: filesandordirs; Name: "{app}\*"

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
var
  ConfigDir: string;
begin
  if CurStep = ssPostInstall then
  begin
    ConfigDir := ExpandConstant('{userappdata}\InventorySystem');
    if not DirExists(ConfigDir) then
      CreateDir(ConfigDir);
    if WizardIsTaskSelected('removeuserdata') then
      SaveStringToFile(ConfigDir + '\.remove-userdata', '1', False)
    else
      DeleteFile(ConfigDir + '\.remove-userdata');
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Marker: string;
  ResultCode: Integer;
begin
  if CurUninstallStep = usPostUninstall then
  begin
    Marker := ExpandConstant('{userappdata}\InventorySystem\.remove-userdata');
    if FileExists(Marker) then
    begin
      if MsgBox('Also delete saved settings and the local InventoryManagement database? This cannot be undone.',
                mbConfirmation, MB_YESNO) = IDYES then
      begin
        Exec('cmd.exe', '/c rmdir /s /q "' + ExpandConstant('{userappdata}\InventorySystem') + '"',
             '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
        Exec('sqllocaldb.exe', 'delete MSSQLLocalDB', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
      end;
      DeleteFile(Marker);
    end;
  end;
end;
