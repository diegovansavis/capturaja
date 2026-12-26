$ErrorActionPreference = "Stop"
$dest = "$env:LOCALAPPDATA\CapturaJa"
New-Item -ItemType Directory -Force -Path $dest | Out-Null
Copy-Item -Path "$PSScriptRoot\CapturaJa.exe" -Destination $dest -Force
Copy-Item -Path "$PSScriptRoot\ffmpeg.exe" -Destination $dest -Force -ErrorAction SilentlyContinue
$key = "HKCU:\Control Panel\Keyboard"
if (!(Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
$origFile = "$dest\print_orig.txt"
if (-not (Test-Path $origFile)) {
    $val = Get-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -ErrorAction SilentlyContinue
    if ($null -ne $val) { Set-Content -Path $origFile -Value $val.PrintScreenKeyForSnippingEnabled } else { Set-Content -Path $origFile -Value "__MISSING__" }
}
Set-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -Value 0 -Type DWord
# autostart sozinho
$startup = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Startup"
$lnk = Join-Path $startup "CapturaJá.lnk"
if (Test-Path $lnk) { Remove-Item $lnk -Force }
$wsh = New-Object -ComObject WScript.Shell
$sc = $wsh.CreateShortcut($lnk)
$sc.TargetPath = "$dest\CapturaJa.exe"
$sc.WorkingDirectory = $dest
$sc.Save()
# iniciar agora
Start-Process "$dest\CapturaJa.exe"
# registro em Programas (se admin)
try {
    $reg = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CapturaJa"
    New-Item -Path $reg -Force | Out-Null
    Set-ItemProperty -Path $reg -Name "DisplayName" -Value "CapturaJá"
    Set-ItemProperty -Path $reg -Name "UninstallString" -Value "powershell -ExecutionPolicy Bypass -File `"$dest\uninstall.ps1`""
} catch { }
Write-Host "CapturaJá instalado, autostart criado e iniciado."


