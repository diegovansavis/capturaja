$ErrorActionPreference = "Stop"
$dest = "$env:ProgramFiles\CapturaJa"
New-Item -ItemType Directory -Force -Path $dest | Out-Null
Copy-Item -Path "$PSScriptRoot\CapturaJa.exe" -Destination $dest -Force
Copy-Item -Path "$PSScriptRoot\ffmpeg.exe" -Destination $dest -Force -ErrorAction SilentlyContinue
# restauração fiel do PrintScreen: salva original SÓ na primeira instalação
$key = "HKCU:\Control Panel\Keyboard"
if (!(Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
$origFile = "$dest\print_orig.txt"
if (-not (Test-Path $origFile)) {
    $val = Get-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -ErrorAction SilentlyContinue
    if ($null -ne $val) { Set-Content -Path $origFile -Value $val.PrintScreenKeyForSnippingEnabled } else { Set-Content -Path $origFile -Value "__MISSING__" }
}
Set-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -Value 0 -Type DWord
# registra desinstalador
$un = "$dest\uninstall.ps1"
Copy-Item -Path "$PSScriptRoot\uninstall.ps1" -Destination $un -Force
$reg = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CapturaJa"
New-Item -Path $reg -Force | Out-Null
Set-ItemProperty -Path $reg -Name "DisplayName" -Value "CapturaJá"
Set-ItemProperty -Path $reg -Name "UninstallString" -Value "powershell -ExecutionPolicy Bypass -File `"$un`""
# inicia o programa
Start-Process "$dest\CapturaJa.exe"
Write-Host "CapturaJá instalado e iniciado."
