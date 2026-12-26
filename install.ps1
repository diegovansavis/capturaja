$ErrorActionPreference = "Stop"
$dest = "$env:ProgramFiles\CapturaJa"
New-Item -ItemType Directory -Force -Path $dest | Out-Null
Copy-Item -Path "$PSScriptRoot\CapturaJa.exe" -Destination $dest -Force
Copy-Item -Path "$PSScriptRoot\ffmpeg.exe" -Destination $dest -Force -ErrorAction SilentlyContinue
# guarda o PrintScreen original
$key = "HKCU:\Control Panel\Keyboard"
if (!(Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
$orig = Get-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -ErrorAction SilentlyContinue
if ($null -ne $orig) { Set-Content -Path "$dest\print_orig.txt" -Value $orig.PrintScreenKeyForSnippingEnabled }
Set-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -Value 0 -Type DWord
# registra desinstalador
$un = "$dest\uninstall.ps1"
Copy-Item -Path "$PSScriptRoot\uninstall.ps1" -Destination $un -Force
$reg = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CapturaJa"
New-Item -Path $reg -Force | Out-Null
Set-ItemProperty -Path $reg -Name "DisplayName" -Value "CapturaJá"
Set-ItemProperty -Path $reg -Name "UninstallString" -Value "powershell -ExecutionPolicy Bypass -File `"$un`""
Write-Host "CapturaJá instalado. Reinicie para aplicar o PrintScreen."
