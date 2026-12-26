$ErrorActionPreference = "Stop"
$dest = "$env:LOCALAPPDATA\CapturaJa"
New-Item -ItemType Directory -Force -Path $dest | Out-Null
$key = "HKCU:\Control Panel\Keyboard"
if (!(Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
$origFile = "$dest\print_orig.txt"
if (-not (Test-Path $origFile)) {
    $val = Get-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -ErrorAction SilentlyContinue
    if ($null -ne $val) { Set-Content -Path $origFile -Value $val.PrintScreenKeyForSnippingEnabled -Encoding ASCII } else { Set-Content -Path $origFile -Value "__MISSING__" -Encoding ASCII }
}
function Restore-Orig {
    if (Test-Path $origFile) {
        $orig = Get-Content $origFile -Raw
        if ($orig -and $orig.Trim() -ne "__MISSING__") {
            Set-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -Value ([int]$orig.Trim()) -Type DWord -ErrorAction SilentlyContinue
        } else {
            Remove-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -ErrorAction SilentlyContinue
        }
    }
}
try {
    Get-Process CapturaJa -ErrorAction SilentlyContinue | Stop-Process -Force
    Copy-Item "$PSScriptRoot\CapturaJa.exe" -Destination $dest -Force
    Copy-Item "$PSScriptRoot\ffmpeg.exe" -Destination $dest -Force -ErrorAction SilentlyContinue
    Copy-Item "$PSScriptRoot\uninstall.ps1" -Destination $dest -Force -ErrorAction SilentlyContinue
    Copy-Item "$PSScriptRoot\version.json" -Destination $dest -Force -ErrorAction SilentlyContinue
    $ver = "1.1.1"
    if (Test-Path "$PSScriptRoot\version.json") {
        try { $j = Get-Content "$PSScriptRoot\version.json" -Raw | ConvertFrom-Json; $ver = $j.versionName } catch { }
    }
    Set-Content -Path "$dest\version.txt" -Value $ver -Encoding ASCII
    Set-ItemProperty -Path $key -Name "PrintScreenKeyForSnippingEnabled" -Value 0 -Type DWord

    $startup = Join-Path $env:APPDATA "Microsoft\Windows\Start Menu\Programs\Startup"
    $lnk = Join-Path $startup "CapturaJá.lnk"
    if (Test-Path $lnk) { Remove-Item $lnk -Force }
    $wsh = New-Object -ComObject WScript.Shell
    $sc = $wsh.CreateShortcut($lnk)
    $sc.TargetPath = "$dest\CapturaJa.exe"
    $sc.WorkingDirectory = $dest
    $sc.Save()

    $reg = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CapturaJa"
    New-Item -Path $reg -Force | Out-Null
    Set-ItemProperty -Path $reg -Name "DisplayName" -Value "CapturaJá"
    Set-ItemProperty -Path $reg -Name "DisplayVersion" -Value $ver
    Set-ItemProperty -Path $reg -Name "UninstallString" -Value "powershell -ExecutionPolicy Bypass -File `"$dest\uninstall.ps1`""
    Set-ItemProperty -Path $reg -Name "InstallLocation" -Value $dest

    try {
        $regHlkm = "HKLM:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CapturaJa"
        New-Item -Path $regHlkm -Force | Out-Null
        Set-ItemProperty -Path $regHlkm -Name "DisplayName" -Value "CapturaJá"
        Set-ItemProperty -Path $regHlkm -Name "DisplayVersion" -Value $ver
        Set-ItemProperty -Path $regHlkm -Name "UninstallString" -Value "powershell -ExecutionPolicy Bypass -File `"$dest\uninstall.ps1`""
        Set-ItemProperty -Path $regHlkm -Name "InstallLocation" -Value $dest
    } catch { }

    Start-Process "$dest\CapturaJa.exe"
    Write-Host "CapturaJá $ver instalado, autostart criado e iniciado."
} catch {
    Restore-Orig
    Write-Host "Falha ao instalar: $_"
    exit 1
}