$ErrorActionPreference = "SilentlyContinue"
# fecha o programa antes de apagar
Get-Process CapturaJa -ErrorAction SilentlyContinue | Stop-Process -Force
$dest = "$env:ProgramFiles\CapturaJa"
# restaura o PrintScreen original
$key = "HKCU:\Control Panel\Keyboard"
if (Test-Path "$dest\print_orig.txt") {
    $orig = Get-Content "$dest\print_orig.txt"
    Set-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -Value ([int]$orig) -Type DWord -ErrorAction SilentlyContinue
} else {
    Set-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -Value 1 -Type DWord
}
Remove-Item -Recurse -Force -Path $dest -ErrorAction SilentlyContinue
$reg = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CapturaJa"
Remove-Item -Path $reg -Recurse -Force -ErrorAction SilentlyContinue
Write-Host "CapturaJá removido. PrintScreen do Windows restaurado."
