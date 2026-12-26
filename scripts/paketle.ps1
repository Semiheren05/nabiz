# Testleri çalıştırır ve cikti klasöründe kurulum dosyasını üretir. İnternete hiçbir şey yüklemez.
# Gereken: .NET 10 SDK ve Inno Setup 6 (winget install JRSoftware.InnoSetup)
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
function Denetle($ad) { if ($LASTEXITCODE -ne 0) { throw "$ad başarısız oldu (kod $LASTEXITCODE)" } }

if (git status --porcelain) { throw 'Kaydedilmemiş değişiklik var. Kurulum dosyası yalnızca kaydedilmiş koddan üretilir.' }
[xml]$ayar = Get-Content Directory.Build.props -Raw
$surum = @($ayar.Project.PropertyGroup.Version | Where-Object { $_ })[0]
$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 bulunamadı.' }
if (Test-Path cikti) { Remove-Item cikti -Recurse -Force }

dotnet test --project tests/Nabiz.Core.Tests; Denetle 'Testler'

# Pakete giren her parçanın lisansı yazılmış olmalı.
$liste = dotnet list src/Nabiz.App package --include-transitive --format json | Out-String | ConvertFrom-Json; Denetle 'Paket listesi'
$cerceve = $liste.projects.frameworks
$yazili = Get-Content lisanslar\UCUNCU-TARAF.txt -Raw -Encoding UTF8
$eksik = @($cerceve.topLevelPackages) + @($cerceve.transitivePackages) | Where-Object { $_ -and $_.id -notlike 'runtime.*' } |
    ForEach-Object { "$($_.id) $($_.resolvedVersion)" } | Where-Object { -not $yazili.Contains($_) }
if ($eksik) { throw "lisanslar\UCUNCU-TARAF.txt içinde eksik: $($eksik -join ', ')" }

# DebugType=none: programın içinde geliştiricinin klasör yolları kalmaz.
dotnet publish src/Nabiz.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:DebugType=none -o cikti\paket; Denetle 'Paketleme'
& $iscc /Qp "/DSurum=$surum" kurulum\nabiz.iss; Denetle 'Kurulum dosyası'

$dosya = Get-Item "cikti\NabizKurulum-$surum.exe"
$ozet = (Get-FileHash $dosya -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$($dosya.FullName).sha256", "$ozet  $($dosya.Name)`n")
"{0}: {1:0.0} MB, SHA-256 {2}" -f $dosya.Name, ($dosya.Length / 1MB), $ozet
