# Nabız

İnternet gecikmesini, sıcaklıkları ve kullanımı canlı gösteren Windows programı. Bağlantı bozulduğunda sorunun Wi-Fi'da mı, sağlayıcıda mı olduğunu da yorumlar.

## Kullanım

- `Ctrl+Shift+M` küçük göstergeyi açıp kapatır. Kısayolu, göstergedeki değerleri ve uyarı sınırlarını **Ayarlar** sekmesinden değiştirebilirsin.
- Pencereyi kapatınca program saatin yanında çalışmaya devam eder. Çıkmak için simgeye sağ tıkla → **Çıkış**.
- Gösterge oyunda görünmüyorsa oyunu çerçevesiz pencere moduna al.
- İşlemci sıcaklığı için [PawnIO](https://pawnio.eu) sürücüsü ve yönetici izni gerekir. Bazı oyunların hile korumaları bu tür sürücülerden rahatsız olabilir.

Program internete yalnızca ping için (modem, 1.1.1.1, 8.8.8.8) ve sen hız testini başlatınca (Cloudflare) bağlanır. Ayarlar ve hata günlüğü `%APPDATA%\Nabiz` klasöründedir.

## Derleme

.NET 10 SDK gerekir.

```powershell
dotnet test --project tests/Nabiz.Core.Tests
dotnet publish src/Nabiz.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
```

`publish\Nabiz.App.exe` kurulmadan da çalışır. `Program Files` altına kurmak için yönetici PowerShell'de:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\kur.ps1
```

Kaldırmak için sonuna `-Kaldir` ekle.

## Denenmedi

- AMD ve Intel ekran kartları, dizüstüler, birden çok monitör
- PawnIO ile işlemci sıcaklığı, yönetici modu ve yönetici başlangıç görevi
- `kur.ps1` ile kurulum ve kaldırma
- Gerçek bir oyunun üstünde gösterge
- Wi-Fi'ı kapatıp açma, uykudan uyanma
