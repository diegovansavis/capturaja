$ErrorActionPreference = "SilentlyContinue"
Get-Process CapturaJa -ErrorAction SilentlyContinue | Stop-Process -Force
$dest = "$env:LOCALAPPDATA\CapturaJa"
$key = "HKCU:\Control Panel\Keyboard"
$origFile = "$dest\print_orig.txt"
if (Test-Path $origFile) {
    $orig = Get-Content $origFile -Raw -ErrorAction SilentlyContinue
    if ($orig -and $orig.Trim() -ne "__MISSING__") {
        Set-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -Value ([int]$orig.Trim()) -Type DWord -ErrorAction SilentlyContinue
    } else {
        Remove-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -ErrorAction SilentlyContinue
    }
}
$startup = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Startup"
$lnk = Join-Path $startup "CapturaJá.lnk"
if (Test-Path $lnk) { Remove-Item $lnk -Force }
Remove-Item -Recurse -Force -Path $dest -ErrorAction SilentlyContinue
Remove-Item -Path "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CapturaJa" -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item -Path "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CapturaJa" -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "CapturaJá removido. PrintScreen do Windows restaurado."