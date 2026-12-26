#Requires -RunAsAdministrator
# Nabız'ı C:\Program Files\Nabiz altına kurar. Kaldırmak için: kur.ps1 -Kaldir
param([switch]$Kaldir)
$ErrorActionPreference = 'Stop'

$kaynak = Join-Path $PSScriptRoot '..\publish'
$hedef = Join-Path $env:ProgramFiles 'Nabiz'
$exe = Join-Path $hedef 'Nabiz.App.exe'
$kisayol = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\Nabız.lnk'

if (-not $Kaldir -and -not (Test-Path (Join-Path $kaynak 'Nabiz.App.exe'))) {
    throw 'publish klasöründe Nabiz.App.exe yok. Önce README''deki paketleme komutunu çalıştır.'
}

# Yalnızca kurulu kopyayı kapat.
Get-Process Nabiz.App -ErrorAction SilentlyContinue | Where-Object Path -eq $exe | ForEach-Object {
    Stop-Process -Id $_.Id -Force
    $_.WaitForExit(5000) | Out-Null
}

if ($Kaldir) {
    Get-ScheduledTask -TaskName Nabiz -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false
    Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name Nabiz -ErrorAction SilentlyContinue
    if (Test-Path $kisayol) { Remove-Item $kisayol }
    if (Test-Path $hedef) { Remove-Item $hedef -Recurse -Force }
    # Yarıda kesilen bir FPS ölçümünden kalan Windows kaydını kapat.
    cmd /c "logman stop NabizFps -ets >nul 2>&1"
    'Nabız kaldırıldı. Ayarların ve oyun raporların %APPDATA%\Nabiz klasöründe duruyor.'
    'FPS izni verdiysen hesabın hâlâ Performans Günlüğü Kullanıcıları grubunda. Çıkarmak için:'
    '  Remove-LocalGroupMember -SID S-1-5-32-559 -Member <hesap adın>'
    return
}

New-Item -ItemType Directory -Force $hedef | Out-Null
Copy-Item (Join-Path $kaynak '*') $hedef -Exclude *.pdb -Recurse -Force
$k = (New-Object -ComObject WScript.Shell).CreateShortcut($kisayol)
$k.TargetPath = $exe
$k.Save()
"Nabız kuruldu: $exe"
