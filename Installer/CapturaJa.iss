#define MyAppName "CapturaJá"
#ifndef MyAppVersion
  #define MyAppVersion "2.0.0"
#endif
#define MyAppPublisher "CapturaJá"
#define MyAppExeName "CapturaJa.exe"
#define MyAppId "{{8C4E1A2B-9D3F-4E5A-B7C6-1D2E3F4A5B6C}"

[Setup]
AppId={#MyAppId}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
DefaultDirName={localappdata}\Programs\{#MyAppName}
DefaultGroupName={#MyAppName}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=Output
OutputBaseFilename=CapturaJa-Setup-{#MyAppVersion}
SetupIconFile=..\Assets\app.ico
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
VersionInfoDescription={#MyAppName} - captura de tela e gravacao de video
VersionInfoCopyright={#MyAppPublisher}

[Languages]
Name: "brazilian"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[CustomMessages]
brazilian.AppComment=Captura de tela por area, janela ou tela inteira, e gravacao de video
brazilian.UninstallName=Desinstalar o {#MyAppName}
brazilian.LaunchApp=Abrir o {#MyAppName} agora

[Tasks]
Name: "desktopicon"; Description: "Criar atalho na área de trabalho"; GroupDescription: "Atalhos:"; Flags: unchecked
Name: "autostart"; Description: "Iniciar com o Windows"; GroupDescription: "Atalhos:"; Flags: checkedonce

[Code]
// Print Screen do Windows: desligamos a opção "usar Print Screen para recorte"
// para a nossa tecla funcionar, e guardamos o valor original para restaurar
// na desinstalação (Programas e Recursos ou LimpaApp — mesmo desinstalador).
var
  OriginalPrintScreen: string;

function GetPrintScreenValue(Var OutVal: string): Boolean;
begin
  Result := False;
  OutVal := '';
  if RegQueryStringValue(HKEY_CURRENT_USER, 'Control Panel\Keyboard',
       'PrintScreenKeyForSnippingEnabled', OutVal) then
    Result := True
  else
    OutVal := '__MISSING__';
end;

procedure SaveOriginal;
begin
  GetPrintScreenValue(OriginalPrintScreen);
  RegWriteStringValue(HKEY_CURRENT_USER, 'Software\CapturaJa', 'PrintScreenBackup', OriginalPrintScreen);
end;

procedure ApplyPrintScreenOff;
begin
  RegWriteDwordValue(HKEY_CURRENT_USER, 'Control Panel\Keyboard',
    'PrintScreenKeyForSnippingEnabled', 0);
end;

procedure RestorePrintScreen;
var
  Val: string;
begin
  if RegQueryStringValue(HKEY_CURRENT_USER, 'Software\CapturaJa',
       'PrintScreenBackup', Val) then
  begin
    if Val = '__MISSING__' then
      RegDeleteValue(HKEY_CURRENT_USER, 'Control Panel\Keyboard',
        'PrintScreenKeyForSnippingEnabled')
    else
      RegWriteDwordValue(HKEY_CURRENT_USER, 'Control Panel\Keyboard',
        'PrintScreenKeyForSnippingEnabled', StrToInt64Def(Val, 0));
    RegDeleteValue(HKEY_CURRENT_USER, 'Software\CapturaJa', 'PrintScreenBackup');
  end;
end;

function InitializeSetup: Boolean;
begin
  SaveOriginal;
  ApplyPrintScreenOff;
  Result := True;
end;

function UninstallInitialize: Boolean;
begin
  // Restaura o Print Screen original antes de remover os arquivos.
  RestorePrintScreen;
  Result := True;
end;

[Files]
Source: "..\publish-out\CapturaJa.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\publish-out\ffmpeg.exe"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\Assets\app.ico"; DestDir: "{app}"; Flags: ignoreversion

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "{cm:AppComment}"
Name: "{autoprograms}\{#MyAppName}\{cm:UninstallName}"; Filename: "{uninstallexe}"
Name: "{userstartup}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "Iniciar com o Windows"; Tasks: autostart
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchApp}"; Flags: shellexec nowait postinstall skipifsilent
