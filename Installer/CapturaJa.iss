#define MyAppName "CapturaJá"
#ifndef MyAppVersion
  #error MyAppVersion nao definido: compile com /DMyAppVersion=X.Y.Z lido do CapturaJa.csproj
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
// Instalador pequeno: baixa a versão mais nova direto do manifesto da release
// (sem API do GitHub, que tem limite de requisições), confere tamanho e
// SHA-256, e não baixa de novo arquivo que já está igual na pasta do programa.
// Print Screen do Windows: desligamos a opção "usar Print Screen para recorte"
// para a nossa tecla funcionar, e guardamos o valor original para restaurar
// na desinstalação (Programas e Recursos ou LimpaApp — mesmo desinstalador).
var
  OriginalPrintScreen: string;
  StagingDir: String;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ScriptPath, PsCmd, StatusPath, StatusText, AppDir: String;
  StatusRaw: AnsiString;
  ResultCode: Integer;
begin
  Result := '';
  StagingDir := ExpandConstant('{tmp}\cj_stage');
  AppDir := ExpandConstant('{app}');
  ForceDirectories(StagingDir);
  ScriptPath := ExpandConstant('{tmp}\cj_fetch.ps1');
  StatusPath := ExpandConstant('{tmp}\cj_fetch_status.txt');
  DeleteFile(StatusPath);

  SaveStringToFile(ScriptPath,
    '$ErrorActionPreference = "Stop"' + #13#10 +
    '[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12' + #13#10 +
    '$statusPath = "' + StatusPath + '"' + #13#10 +
    'function Get-Status($err) {' + #13#10 +
    '  $e = $err' + #13#10 +
    '  while ($e) {' + #13#10 +
    '    if ($e -is [System.Net.WebException]) {' + #13#10 +
    '      if ($null -eq $e.Response) { return "internet" }' + #13#10 +
    '      try { return [string][int]$e.Response.StatusCode } catch { }' + #13#10 +
    '    }' + #13#10 +
    '    $e = $e.InnerException' + #13#10 +
    '  }' + #13#10 +
    '  return "github"' + #13#10 +
    '}' + #13#10 +
    'try {' + #13#10 +
    '  $hdr = @{ "User-Agent" = "CapturaJa-Installer" }' + #13#10 +
    '  $manifest = Invoke-RestMethod -Uri "https://github.com/diegovansavis/capturaja/releases/latest/download/manifest.json" -Headers $hdr -TimeoutSec 15' + #13#10 +
    '  if (-not $manifest.files) { throw "manifest_missing" }' + #13#10 +
    '  $stage = "' + StagingDir + '"' + #13#10 +
    '  $appDir = "' + AppDir + '"' + #13#10 +
    '  foreach ($f in $manifest.files) {' + #13#10 +
    '    $existing = Join-Path $appDir $f.name' + #13#10 +
    '    if ((Test-Path $existing) -and ((Get-Item $existing).Length -eq [int64]$f.size) -and ((Get-FileHash $existing -Algorithm SHA256).Hash.ToLower() -eq $f.sha256.ToLower())) { continue }' + #13#10 +
    '    $dst = Join-Path $stage $f.name' + #13#10 +
    '    New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null' + #13#10 +
    '    Invoke-WebRequest -Uri $f.url -OutFile $dst -UseBasicParsing -TimeoutSec 120' + #13#10 +
    '    $sz = (Get-Item $dst).Length' + #13#10 +
    '    $hash = (Get-FileHash $dst -Algorithm SHA256).Hash.ToLower()' + #13#10 +
    '    if ($sz -ne [int64]$f.size -or $hash -ne $f.sha256.ToLower()) { throw "integrity_fail" }' + #13#10 +
    '  }' + #13#10 +
    '  Set-Content -Path $statusPath -Value "ok" -Encoding ASCII' + #13#10 +
    '  exit 0' + #13#10 +
    '} catch {' + #13#10 +
    '  $msg = $_.Exception.Message' + #13#10 +
    '  $code = Get-Status $_.Exception' + #13#10 +
    '  if ($msg -match "integrity_fail") { $line = "integrity" }' + #13#10 +
    '  elseif ($msg -match "manifest_missing") { $line = "manifest" }' + #13#10 +
    '  elseif ($code -eq "internet") { $line = "internet" }' + #13#10 +
    '  elseif ($code -and $code -ne "github") { $line = "github|" + $code }' + #13#10 +
    '  else { $line = "github" }' + #13#10 +
    '  Set-Content -Path $statusPath -Value $line -Encoding ASCII' + #13#10 +
    '  exit 1' + #13#10 +
    '}' + #13#10,
    False);

  PsCmd := '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "' + ScriptPath + '"';
  if not Exec('powershell.exe', PsCmd, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) or (ResultCode <> 0) then
  begin
    StatusRaw := '';
    LoadStringFromFile(StatusPath, StatusRaw);
    StatusText := Trim(String(StatusRaw));
    if StatusText = 'internet' then
      Result := 'Sem internet para baixar o CapturaJá agora. Conecte-se à internet e tente de novo.'
    else if Copy(StatusText, 1, 7) = 'github|' then
      Result := 'O GitHub respondeu erro ' + Copy(StatusText, 8, Length(StatusText)) + ' ao baixar o CapturaJá. Tente de novo mais tarde.'
    else if StatusText = 'github' then
      Result := 'O GitHub respondeu com erro ao baixar o CapturaJá. Tente de novo mais tarde.'
    else if StatusText = 'integrity' then
      Result := 'O arquivo baixado não passou na conferência de integridade. Tente de novo.'
    else if StatusText = 'manifest' then
      Result := 'O GitHub não publicou os arquivos desta versão. Tente de novo mais tarde.'
    else
      Result := 'Não foi possível baixar o CapturaJá do GitHub agora. Verifique sua internet e tente de novo.';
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
    PsCopy := '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command "Copy-Item -Path ''' + StagingDir + '\*'' -Destination ''' + ExpandConstant('{app}') + ''' -Recurse -Force -ErrorAction SilentlyContinue; Remove-Item -Path ''' + StagingDir + ''' -Recurse -Force -ErrorAction SilentlyContinue"';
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
