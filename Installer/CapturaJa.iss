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
// Isso só acontece no ssPostInstall, depois que os arquivos baixados foram
// copiados e conferidos: cancelar o instalador antes (ou o download falhar)
// não mexe na opção do Windows. O backup só é gravado na primeira vez; numa
// reinstalação o valor já guardado é preservado (senão o backup viraria o
// próprio "desligado" que nós mesmos aplicamos).
var
  OriginalPrintScreen: string;
  StagingDir: String;
  DownloadPidPath: String;
  DownloadStarted: Boolean;
  DownloadFinished: Boolean;
  InstallSucceeded: Boolean;
  PrintScreenAppliedThisRun: Boolean;
  HadPreviousInstall: Boolean;

// Escapa um caminho para entrar entre aspas duplas num script PowerShell
// gerado (pasta escolhida pelo usuário pode ter $ ou crase).
function PsEscape(const S: String): String;
begin
  Result := S;
  StringChangeEx(Result, '`', '``', True);
  StringChangeEx(Result, '$', '`$', True);
  StringChangeEx(Result, '"', '`"', True);
end;

// Mata o PowerShell do download e os filhos dele (curl.exe) em árvore, para
// nenhum download continuar concorrendo depois de timeout/cancelamento.
// O .part no cache fica intacto para a próxima tentativa retomar.
procedure KillDownloadTree;
var
  PidRaw: AnsiString;
  Pid, ResultCode: Integer;
begin
  if (DownloadPidPath = '') or not FileExists(DownloadPidPath) then
    Exit;
  PidRaw := '';
  if not LoadStringFromFile(DownloadPidPath, PidRaw) then
    Exit;
  Pid := StrToIntDef(Trim(String(PidRaw)), 0);
  if Pid <= 0 then
    Exit;
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/PID ' + IntToStr(Pid) + ' /T /F',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  // Dá um instante para os arquivos .part fecharem antes de devolver o erro,
  // senão a retomada imediata pode esbarrar em arquivo ainda travado.
  Sleep(500);
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  ScriptPath, PsCmd, StatusPath, ProgressPath, PidPath, VerifyPath, StatusText, AppDir: String;
  StatusRaw, ProgressRaw: AnsiString;
  ResultCode, WaitedMs, Pct, Sep1, Sep2: Integer;
  ProgressText, DoneMB, TotalMB: String;
begin
  Result := '';
  StagingDir := ExpandConstant('{tmp}\cj_stage');
  AppDir := ExpandConstant('{app}');
  ForceDirectories(StagingDir);
  ForceDirectories(AppDir);
  ScriptPath := ExpandConstant('{tmp}\cj_fetch.ps1');
  StatusPath := ExpandConstant('{tmp}\cj_fetch_status.txt');
  ProgressPath := ExpandConstant('{tmp}\cj_fetch_progress.txt');
  PidPath := ExpandConstant('{tmp}\cj_fetch_pid.txt');
  VerifyPath := ExpandConstant('{tmp}\cj_verify.txt');
  DownloadPidPath := PidPath;
  DeleteFile(StatusPath);
  DeleteFile(ProgressPath);
  DeleteFile(PidPath);
  DeleteFile(VerifyPath);

  // Download rapido: curl.exe do Windows baixando os arquivos ao mesmo tempo
  // (o Invoke-WebRequest do PowerShell 5.1 e muito lento e era a causa da
  // demora de mais de 1 minuto em "Preparando"), com retomada se cair,
  // cache na pasta do programa para nao baixar de novo o que ja baixou, e
  // progresso de verdade escrito num arquivo que o instalador le e mostra.
  SaveStringToFile(ScriptPath,
    '$ErrorActionPreference = "Stop"' + #13#10 +
    '$ProgressPreference = "SilentlyContinue"' + #13#10 +
    '[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12' + #13#10 +
    '$statusPath = "' + PsEscape(StatusPath) + '"' + #13#10 +
    '$progressPath = "' + PsEscape(ProgressPath) + '"' + #13#10 +
    '$pidPath = "' + PsEscape(PidPath) + '"' + #13#10 +
    '$verifyPath = "' + PsEscape(VerifyPath) + '"' + #13#10 +
    'Set-Content -Path $pidPath -Value $PID -Encoding ASCII' + #13#10 +
    'function Set-Progress($done, $total) {' + #13#10 +
    '  $pct = 0' + #13#10 +
    '  if ($total -gt 0) { $pct = [int](100 * $done / $total) }' + #13#10 +
    '  if ($pct -gt 100) { $pct = 100 }' + #13#10 +
    '  $line = "$pct|" + [math]::Round($done / 1MB, 1) + "|" + [math]::Round($total / 1MB, 1)' + #13#10 +
    '  Set-Content -Path $progressPath -Value $line -Encoding ASCII' + #13#10 +
    '}' + #13#10 +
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
    'function Test-FileOk($path, $size, $sha) {' + #13#10 +
    '  if (-not (Test-Path $path)) { return $false }' + #13#10 +
    '  if ((Get-Item $path).Length -ne [int64]$size) { return $false }' + #13#10 +
    '  return ((Get-FileHash $path -Algorithm SHA256).Hash.ToLower() -eq $sha.ToLower())' + #13#10 +
    '}' + #13#10 +
    'try {' + #13#10 +
    '  $hdr = @{ "User-Agent" = "CapturaJa-Installer" }' + #13#10 +
    '  $manifest = $null' + #13#10 +
    '  for ($i = 0; $i -lt 3 -and -not $manifest; $i++) {' + #13#10 +
    '    try { $manifest = Invoke-RestMethod -Uri "https://github.com/diegovansavis/capturaja/releases/latest/download/manifest.json" -Headers $hdr -TimeoutSec 15 }' + #13#10 +
    '    catch { if ($i -eq 2) { throw } ; Start-Sleep -Seconds 2 }' + #13#10 +
    '  }' + #13#10 +
    '  if (-not $manifest.files) { throw "manifest_missing" }' + #13#10 +
    '  $stage = "' + PsEscape(StagingDir) + '"' + #13#10 +
    '  $appDir = "' + PsEscape(AppDir) + '"' + #13#10 +
    // Lista nome|tamanho|sha256 do manifesto: o ssPostInstall usa para
    // conferir cada arquivo ja copiado na pasta do programa.
    '  $verifyLines = @($manifest.files | ForEach-Object { "$($_.name)|$($_.size)|$($_.sha256)" })' + #13#10 +
    '  Set-Content -Path $verifyPath -Value $verifyLines -Encoding ASCII' + #13#10 +
    '  $cacheDir = Join-Path $appDir ".download-cache"' + #13#10 +
    '  New-Item -ItemType Directory -Force $cacheDir | Out-Null' + #13#10 +
    // Cache so serve durante download/retomada desta versao: apaga o que
    // sobrou de versoes antigas (inclusive de instalacoes anteriores a esta
    // limpeza) e mantem so os arquivos do manifesto atual e seus .part.
    // O cache desta versao e apagado no ssPostInstall apos instalar e
    // conferir; se falhar antes, fica para retomar.
    '  $keepCache = @()' + #13#10 +
    '  foreach ($f in $manifest.files) { $keepCache += ($f.sha256.ToLower() + "-" + $f.name); $keepCache += ($f.sha256.ToLower() + "-" + $f.name + ".part") }' + #13#10 +
    '  foreach ($old in @(Get-ChildItem $cacheDir -File)) {' + #13#10 +
    '    if ($keepCache -notcontains $old.Name) { try { Remove-Item $old.FullName -Force } catch { } }' + #13#10 +
    '  }' + #13#10 +
    '  $total = [int64]0' + #13#10 +
    '  foreach ($f in $manifest.files) { $total += [int64]$f.size }' + #13#10 +
    '  $doneBase = [int64]0' + #13#10 +
    '  $jobs = @()' + #13#10 +
    '  foreach ($f in $manifest.files) {' + #13#10 +
    '    $existing = Join-Path $appDir $f.name' + #13#10 +
    '    if (Test-FileOk $existing $f.size $f.sha256) { $doneBase += [int64]$f.size; continue }' + #13#10 +
    '    $cached = Join-Path $cacheDir ($f.sha256.ToLower() + "-" + $f.name)' + #13#10 +
    '    if (Test-FileOk $cached $f.size $f.sha256) {' + #13#10 +
    '      $dst = Join-Path $stage $f.name' + #13#10 +
    '      New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null' + #13#10 +
    '      Copy-Item $cached $dst -Force' + #13#10 +
    '      $doneBase += [int64]$f.size; continue' + #13#10 +
    '    }' + #13#10 +
    '    $jobs += [pscustomobject]@{ File = $f; Cached = $cached; Part = $cached + ".part" }' + #13#10 +
    '  }' + #13#10 +
    '  Set-Progress $doneBase $total' + #13#10 +
    '  if ($jobs.Count -gt 0) {' + #13#10 +
    '    $curl = Join-Path $env:SystemRoot "System32\curl.exe"' + #13#10 +
    '    if (-not (Test-Path $curl)) { $curl = "curl.exe" }' + #13#10 +
    '    $procs = @()' + #13#10 +
    '    foreach ($j in $jobs) {' + #13#10 +
    '      $args = @("-L", "--fail", "--silent", "--show-error", "--retry", "3", "--retry-delay", "2", "--connect-timeout", "15", "--speed-limit", "1024", "--speed-time", "60", "-C", "-", "-o", $j.Part, $j.File.url)' + #13#10 +
    '      $procs += Start-Process -FilePath $curl -ArgumentList $args -WindowStyle Hidden -PassThru' + #13#10 +
    '    }' + #13#10 +
    '    while (@($procs | Where-Object { -not $_.HasExited }).Count -gt 0) {' + #13#10 +
    '      $done = $doneBase' + #13#10 +
    '      foreach ($j in $jobs) { if (Test-Path $j.Part) { $done += (Get-Item $j.Part).Length } }' + #13#10 +
    '      Set-Progress $done $total' + #13#10 +
    '      Start-Sleep -Milliseconds 300' + #13#10 +
    '    }' + #13#10 +
    '    foreach ($j in $jobs) {' + #13#10 +
    '      if (-not (Test-FileOk $j.Part $j.File.size $j.File.sha256)) {' + #13#10 +
    '        Remove-Item $j.Part -Force' + #13#10 +
    '        & $curl -L --fail --silent --show-error --retry 3 --retry-delay 2 --connect-timeout 15 -o $j.Part $j.File.url' + #13#10 +
    '      }' + #13#10 +
    '      if (-not (Test-FileOk $j.Part $j.File.size $j.File.sha256)) { throw "integrity_fail" }' + #13#10 +
    '      Move-Item $j.Part $j.Cached -Force' + #13#10 +
    '      $dst = Join-Path $stage $j.File.name' + #13#10 +
    '      New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null' + #13#10 +
    '      Copy-Item $j.Cached $dst -Force' + #13#10 +
    '    }' + #13#10 +
    '  }' + #13#10 +
    '  Set-Progress $total $total' + #13#10 +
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
  if not Exec('powershell.exe', PsCmd, '', SW_HIDE, ewNoWait, ResultCode) then
  begin
    Result := 'Não foi possível iniciar o download do CapturaJá. Tente de novo.';
    Exit;
  end;
  DownloadStarted := True;
  DownloadFinished := False;

  // Mostra o progresso de verdade enquanto baixa, em vez de ficar parado
  // em "Preparando" sem dizer nada.
  WaitedMs := 0;
  while not FileExists(StatusPath) do
  begin
    Sleep(250);
    WaitedMs := WaitedMs + 250;
    ProgressRaw := '';
    if LoadStringFromFile(ProgressPath, ProgressRaw) then
    begin
      ProgressText := Trim(String(ProgressRaw));
      Sep1 := Pos('|', ProgressText);
      Sep2 := Pos('|', Copy(ProgressText, Sep1 + 1, Length(ProgressText)));
      if (Sep1 > 0) and (Sep2 > 0) then
      begin
        Sep2 := Sep1 + Sep2;
        Pct := StrToIntDef(Copy(ProgressText, 1, Sep1 - 1), 0);
        DoneMB := Copy(ProgressText, Sep1 + 1, Sep2 - Sep1 - 1);
        TotalMB := Copy(ProgressText, Sep2 + 1, Length(ProgressText));
        WizardForm.PreparingLabel.Caption :=
          'Baixando o CapturaJá: ' + DoneMB + ' de ' + TotalMB + ' MB (' + IntToStr(Pct) + '%)';
        WizardForm.PreparingLabel.Update;
        WizardForm.StatusLabel.Caption := WizardForm.PreparingLabel.Caption;
        WizardForm.ProgressGauge.Position := Pct;
      end;
    end;
    if (WaitedMs > 900000) and not FileExists(StatusPath) then
    begin
      // Timeout: mata o PowerShell e os curl filhos em arvore, para nenhum
      // download continuar concorrendo com a proxima tentativa. O .part
      // fica no cache e a retomada continua de onde parou.
      KillDownloadTree;
      DownloadFinished := True;
      Result := 'O download do CapturaJá demorou demais e foi interrompido. Verifique sua internet e tente de novo; o que já baixou fica guardado e continua de onde parou.';
      Exit;
    end;
  end;
  DownloadFinished := True;

  StatusRaw := '';
  LoadStringFromFile(StatusPath, StatusRaw);
  StatusText := Trim(String(StatusRaw));
  if StatusText <> 'ok' then
  begin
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

function GetPrintScreenValue(Var OutVal: string): Boolean;
var
  DwordVal: Cardinal;
begin
  Result := False;
  OutVal := '';
  // O valor do Windows e DWORD: ler como DWORD primeiro, senao o backup
  // poderia virar "__MISSING__" mesmo com a opcao gravada pelo usuario.
  if RegQueryDWordValue(HKEY_CURRENT_USER, 'Control Panel\Keyboard',
       'PrintScreenKeyForSnippingEnabled', DwordVal) then
  begin
    OutVal := IntToStr(DwordVal);
    Result := True;
  end
  else if RegQueryStringValue(HKEY_CURRENT_USER, 'Control Panel\Keyboard',
       'PrintScreenKeyForSnippingEnabled', OutVal) then
    Result := True
  else
    OutVal := '__MISSING__';
end;

procedure SaveOriginal;
var
  Existing: string;
begin
  // So na primeira vez: se ja existe backup guardado, preserva. Numa
  // reinstalacao o valor atual ja e o "desligado" que nos aplicamos, e
  // gravar por cima destruiria o original do usuario.
  if RegQueryStringValue(HKEY_CURRENT_USER, 'Software\CapturaJa',
       'PrintScreenBackup', Existing) then
  begin
    OriginalPrintScreen := Existing;
    Exit;
  end;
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

procedure CurStepChanged(CurStep: TSetupStep);
var
  ResultCode: Integer;
  ScriptPath, ErrorPath, VerifyPath, AppDir, PsCmd, Detail: String;
  ErrorRaw: AnsiString;
begin
  if CurStep = ssDone then
    InstallSucceeded := True;

  if CurStep <> ssPostInstall then
    Exit;

  // Copia os arquivos baixados e confere tamanho + SHA-256 de cada arquivo
  // do manifesto ja na pasta do programa. Sem SilentlyContinue: qualquer
  // falha de copia ou divergencia aborta a instalacao com mensagem clara,
  // em vez de terminar "com sucesso" com programa faltando ou corrompido.
  // O cache de download so e apagado depois dessa conferencia passar; se
  // falhar, fica guardado para a proxima tentativa nao baixar tudo de novo.
  AppDir := ExpandConstant('{app}');
  ForceDirectories(AppDir);
  ScriptPath := ExpandConstant('{tmp}\cj_install.ps1');
  ErrorPath := ExpandConstant('{tmp}\cj_install_error.txt');
  VerifyPath := ExpandConstant('{tmp}\cj_verify.txt');
  DeleteFile(ErrorPath);
  SaveStringToFile(ScriptPath,
    '$ErrorActionPreference = "Stop"' + #13#10 +
    '$stage = "' + PsEscape(StagingDir) + '"' + #13#10 +
    '$appDir = "' + PsEscape(AppDir) + '"' + #13#10 +
    '$verifyPath = "' + PsEscape(VerifyPath) + '"' + #13#10 +
    '$errorPath = "' + PsEscape(ErrorPath) + '"' + #13#10 +
    'try {' + #13#10 +
    '  if (-not (Test-Path $verifyPath)) { throw "a lista de conferencia do manifesto nao foi encontrada" }' + #13#10 +
    '  $lines = @(Get-Content $verifyPath | Where-Object { $_ })' + #13#10 +
    '  if ($lines.Count -eq 0) { throw "a lista de conferencia do manifesto esta vazia" }' + #13#10 +
    '  foreach ($line in $lines) {' + #13#10 +
    '    $parts = $line -split "\|"' + #13#10 +
    '    if ($parts.Count -ne 3) { throw "linha invalida na lista de conferencia: $line" }' + #13#10 +
    '    $name = $parts[0]; $size = [int64]$parts[1]; $sha = $parts[2]' + #13#10 +
    '    $src = Join-Path $stage $name' + #13#10 +
    '    $dst = Join-Path $appDir $name' + #13#10 +
    '    if (Test-Path $src) {' + #13#10 +
    '      New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null' + #13#10 +
    '      Copy-Item $src $dst -Force' + #13#10 +
    '    }' + #13#10 +
    '    if (-not (Test-Path $dst)) { throw "o arquivo $name nao chegou na pasta do programa" }' + #13#10 +
    '    if ((Get-Item $dst).Length -ne $size) { throw "o tamanho de $name nao confere com o manifesto" }' + #13#10 +
    '    if ((Get-FileHash $dst -Algorithm SHA256).Hash.ToLower() -ne $sha.ToLower()) { throw "o SHA-256 de $name nao confere com o manifesto" }' + #13#10 +
    '  }' + #13#10 +
    // Instalou e conferiu: o cache cumpriu o papel (download/retomada) e
    // nao pode ficar ocupando ~160 MB para sempre na pasta do programa.
    // Falha so ao limpar nao desfaz uma instalacao ja conferida; a proxima
    // execucao poda o que sobrar de versao antiga.
    '  try {' + #13#10 +
    '    $cacheDir = Join-Path $appDir ".download-cache"' + #13#10 +
    '    if (Test-Path $cacheDir) { Remove-Item $cacheDir -Recurse -Force }' + #13#10 +
    '    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }' + #13#10 +
    '  } catch { }' + #13#10 +
    '  exit 0' + #13#10 +
    '} catch {' + #13#10 +
    '  Set-Content -Path $errorPath -Value $_.Exception.Message -Encoding Default' + #13#10 +
    '  exit 1' + #13#10 +
    '}' + #13#10,
    False);

  PsCmd := '-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File "' + ScriptPath + '"';
  if (not Exec('powershell.exe', PsCmd, '', SW_HIDE, ewWaitUntilTerminated, ResultCode))
     or (ResultCode <> 0) then
  begin
    Detail := '';
    ErrorRaw := '';
    if LoadStringFromFile(ErrorPath, ErrorRaw) then
      Detail := Trim(String(ErrorRaw));
    if Detail = '' then
      Detail := 'erro desconhecido ao copiar os arquivos baixados';
    // Falha de verdade, com o motivo: nada de Print Screen desligado nem
    // programa aberto pela metade. O cache fica para tentar de novo.
    RaiseException('Não foi possível concluir a instalação do CapturaJá: ' + Detail +
      '. Feche o CapturaJá se ele estiver aberto e tente de novo; o que já baixou fica guardado e não precisa baixar tudo outra vez.');
  end;

  // So agora, com a instalacao confirmada e conferida, desliga o Print
  // Screen do Windows (backup gravado so na primeira vez).
  SaveOriginal;
  ApplyPrintScreenOff;
  PrintScreenAppliedThisRun := True;
  InstallSucceeded := True;

  if WizardSilent() then
    Exec(ExpandConstant('{app}\{#MyAppExeName}'), '', '', SW_SHOWNORMAL, ewNoWait, ResultCode);
end;

function InitializeSetup: Boolean;
var
  Existing: string;
begin
  // Nao mexe no Print Screen aqui: quem cancela no comeco nao pode ficar
  // com a opcao do Windows desligada sem ter instalado nada.
  DownloadStarted := False;
  DownloadFinished := False;
  InstallSucceeded := False;
  PrintScreenAppliedThisRun := False;
  HadPreviousInstall :=
    RegValueExists(HKEY_CURRENT_USER,
      'Software\Microsoft\Windows\CurrentVersion\Uninstall\{8C4E1A2B-9D3F-4E5A-B7C6-1D2E3F4A5B6C}_is1',
      'InstallLocation') or
    RegQueryStringValue(HKEY_CURRENT_USER, 'Software\CapturaJa',
      'PrintScreenBackup', Existing);
  Result := True;
end;

procedure DeinitializeSetup;
begin
  // Fechou/cancelou com download ainda rodando: mata a arvore para nao
  // concorrer com a proxima tentativa (o .part fica para retomar).
  if DownloadStarted and not DownloadFinished then
    KillDownloadTree;
  // Se esta execucao desligou o Print Screen mas a instalacao nao
  // concluiu, e nao havia CapturaJa instalado antes, devolve a opcao do
  // Windows ao original. Com instalacao anterior, mantem desligado e o
  // backup preservado, porque o programa antigo continua instalado.
  if PrintScreenAppliedThisRun and not InstallSucceeded
     and not HadPreviousInstall then
    RestorePrintScreen;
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
