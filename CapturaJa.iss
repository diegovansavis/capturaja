#define MyAppName "CapturaJá"
#ifndef MyAppVersion
  #define MyAppVersion "1.2.1"
#endif
#define MyAppPublisher "CapturaJá"
#define MyAppExeName "CapturaJa.exe"

[Setup]
AppId={{E4F2A1B3-5C6D-4E7F-8A9B-0C1D2E3F4A5B}}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={autopf}\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=Installer\Output
OutputBaseFilename=CapturaJa-Setup-{#MyAppVersion}
SetupIconFile=Assets/icon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}
UninstallDisplayName={#MyAppName}
Compression=lzma2/max
SolidCompression=yes
WizardStyle=modern
CloseApplications=yes
RestartApplications=no
ShowLanguageDialog=no
VersionInfoVersion={#MyAppVersion}.0
VersionInfoProductName={#MyAppName}
VersionInfoDescription={#MyAppName} setup - captura de tela e gravação de vídeo
VersionInfoCopyright={#MyAppPublisher}

[Languages]
Name: "brazilian"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[CustomMessages]
brazilian.AppComment=Captura de tela, seleção de área, janela e gravação de vídeo
brazilian.UninstallName=Desinstalar o {#MyAppName}
brazilian.LaunchApp=Abrir o {#MyAppName} agora

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; GroupDescription: "Atalhos:"; Flags: unchecked
Name: "autostart"; Description: "Iniciar com o Windows"; GroupDescription: "Atalhos:"; Flags: checkedonce

[Code]
var
  OriginalPrintScreen: string;

function GetPrintScreenValue: string;
var
  Val: string;
begin
  if RegValueExists(HKEY_CURRENT_USER, 'Control Panel\Keyboard', 'PrintScreenKeyForSnippingEnabled') then
    RegQueryStringValue(HKEY_CURRENT_USER, 'Control Panel\Keyboard', 'PrintScreenKeyForSnippingEnabled', Val);
  if Val = '' then
    Result := '__MISSING__'
  else
    Result := Val;
end;

procedure SetPrintScreenValue(const Value: string);
begin
  if Value = '__MISSING__' then
    RegDeleteValue(HKEY_CURRENT_USER, 'Control Panel\Keyboard', 'PrintScreenKeyForSnippingEnabled')
  else
    RegWriteStringValue(HKEY_CURRENT_USER, 'Control Panel\Keyboard', 'PrintScreenKeyForSnippingEnabled', Value);
end;

procedure SavePrintScreenBackup;
begin
  RegWriteStringValue(HKEY_CURRENT_USER, 'Software\CapturaJá', 'PrintScreenBackup', OriginalPrintScreen);
end;

procedure RestorePrintScreenBackup;
var
  Val: string;
begin
  if RegValueExists(HKEY_CURRENT_USER, 'Software\CapturaJá', 'PrintScreenBackup') then
  begin
    RegQueryStringValue(HKEY_CURRENT_USER, 'Software\CapturaJá', 'PrintScreenBackup', Val);
    SetPrintScreenValue(Val);
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\CapturaJá', 'PrintScreenBackup');
  end;
end;

function InitializeSetup: Boolean;
begin
  OriginalPrintScreen := GetPrintScreenValue();
  SavePrintScreenBackup;
  SetPrintScreenValue('0');
  Result := True;
end;

procedure DeinitializeSetup;
begin
end;

function UninstallInitialize: Boolean;
begin
  RestorePrintScreenBackup;
  Result := True;
end;

[Files]
Source: "publish-out\CapturaJa.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "publish-out\ffmpeg.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "publish-out\uninstall.ps1"; DestDir: "{app}"; Flags: ignoreversion
Source: "publish-out\version.json"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "{cm:AppComment}"
Name: "{autoprograms}\{#MyAppName}\{cm:UninstallName}"; Filename: "{uninstallexe}"
Name: "{userstartup}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "Iniciar com o Windows"; Tasks: autostart
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchApp}"; Flags: shellexec nowait postinstall skipifsilent
