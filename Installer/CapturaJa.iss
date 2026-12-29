#define MyAppName "CapturaJá"
#ifndef MyAppVersion
  #define MyAppVersion "2.4.0"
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
  StagingDir: String;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ScriptPath, PsCmd: String;
  ResultCode: Integer;
begin
  Result := '';
  StagingDir := ExpandConstant('{tmp}\cj_stage');
  ForceDirectories(StagingDir);
  ScriptPath := ExpandConstant('{tmp}\cj_fetch.ps1');

  SaveStringToFile(ScriptPath,
    '$ErrorActionPreference = "Stop"' + #13#10 +
    '[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12' + #13#10 +
    '$hdr = @{ "User-Agent" = "CapturaJa-Installer"; "Accept" = "application/vnd.github+json" }' + #13#10 +
    '$rel = Invoke-RestMethod -Uri "https://api.github.com/repos/diegovansavis/capturaja/releases/latest" -Headers $hdr -TimeoutSec 15' + #13#10 +
    '$mAsset = $rel.assets | Where-Object { $_.name -eq "manifest.json" } | Select-Object -First 1' + #13#10 +
    'if (-not $mAsset) { throw "manifest_missing" }' + #13#10 +
    '$manifest = Invoke-RestMethod -Uri $mAsset.browser_download_url -Headers $hdr -TimeoutSec 15' + #13#10 +
    '$stage = "' + StagingDir + '"' + #13#10 +
    'foreach ($f in $manifest.files) {' + #13#10 +
    '  $dst = Join-Path $stage $f.name' + #13#10 +
    '  New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null' + #13#10 +
    '  Invoke-WebRequest -Uri $f.url -OutFile $dst -UseBasicParsing -TimeoutSec 120' + #13#10 +
    '  $sz = (Get-Item $dst).Length' + #13#10 +
    '  $hash = (Get-FileHash $dst -Algorithm SHA256).Hash.ToLower()' + #13#10 +
    '  if ($sz -ne [int64]$f.size -or $hash -ne $f.sha256.ToLower()) { throw "integrity_fail" }' + #13#10 +
    '}' + #13#10,
    False);

  PsCmd := '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "' + ScriptPath + '"';
  if not Exec('powershell.exe', PsCmd, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
  begin
    Result := 'Sem internet ou não foi possível baixar os arquivos do GitHub agora. Conecte-se à internet e tente de novo.';
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
  PsCopy: String;
begin
  if CurStep = ssPostInstall then
  begin
    ForceDirectories(ExpandConstant('{app}'));
    PsCopy := '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command "Copy-Item -Path ''' + StagingDir + '\*'' -Destination ''' + ExpandConstant('{app}') + ''' -Recurse -Force; Remove-Item -Path ''' + StagingDir + ''' -Recurse -Force -ErrorAction SilentlyContinue"';
    Exec('powershell.exe', PsCopy, '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
    if WizardSilent() then
    begin
      Exec(ExpandConstant('{app}\{#MyAppExeName}'), '', '', SW_SHOWNORMAL, ewNoWait, ResultCode);
    end;
  end;
end;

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
Source: "..\Assets\app.ico"; DestDir: "{app}"; Flags: ignoreversion

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Icons]
Name: "{autoprograms}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "{cm:AppComment}"
Name: "{autoprograms}\{#MyAppName}\{cm:UninstallName}"; Filename: "{uninstallexe}"
Name: "{userstartup}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Comment: "Iniciar com o Windows"; Tasks: autostart
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchApp}"; Flags: shellexec nowait postinstall skipifsilent
