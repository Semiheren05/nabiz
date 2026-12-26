# Nabız

İnternet gecikmesini, sıcaklıkları ve kullanımı canlı gösteren Windows programı. Bağlantı bozulduğunda sorunun Wi-Fi'da mı, sağlayıcıda mı olduğunu da yorumlar.

## Kullanım

- `Ctrl+Shift+M` küçük göstergeyi açıp kapatır. Kısayolu, göstergedeki değerleri ve uyarı sınırlarını **Ayarlar** sekmesinden değiştirebilirsin.
- Genel sekmesinde bir göstergeye tıklayınca son 5 dakikanın grafiği açılır. Ekran kartında dış halka sıcaklık, iç halka doluluktur.
- Oyun göstergesini **Ayarlar → Biçim** ile halkalı ya da sade, tek satır yapabilirsin. **Boyut** ile yarısına kadar küçültüp iki katına kadar büyütebilirsin; göstergeyi taşırken fare tekerleği de aynı işi yapar.
- Pencereyi kapatınca program saatin yanında çalışmaya devam eder. Çıkmak için simgeye sağ tıkla → **Çıkış**.
- Gösterge oyunda görünmüyorsa oyunu çerçevesiz pencere moduna al.
- İşlemci sıcaklığı için [PawnIO](https://pawnio.eu) sürücüsü ve yönetici izni gerekir. Bazı oyunların hile korumaları bu tür sürücülerden rahatsız olabilir.

## Oyunlar

**Ayarlar → Oyun** bölümünden **FPS ölçümünü aç** dersen Nabız oyunda FPS'i gösterir, takılmaların olası nedenini bulur ve oyun bitince **Oyunlar** sekmesine rapor yazar.

- Ekranı kaplayan oyunlar kendiliğinden tanınır. Yanlış tanırsa **Bu bir oyun** ya da **Bu oyun değil** düğmesini kullan.
- Üç saniyeye kadar süren yükleme donmaları takılma sayılabilir. Bir süre düşüp toparlanan FPS, "FPS düştü" diye ayrıca yazılır.
- FPS 1-2 saniye geriden gelir. 2 dakikadan kısa oyunların raporu tutulmaz.
- Nedenler olasılıktır; emin olunamıyorsa "Neden belli değil" yazar.
- Hesabın bir kez Windows'un "Performans Günlüğü Kullanıcıları" grubuna eklenir ve oturumu kapatıp açman gerekir. Bundan sonra hesabınla çalışan her program bu kayıtları okuyabilir. İzni aynı yerden geri alabilirsin.
- CS2, Valorant ve FiveM gibi bilinen hile korumalı oyunlar açıkken FPS ölçümü durur. İstersen **Bu bir oyun** ile tek tek izin verebilirsin. FACEIT ya da Riot Vanguard çalışırken izin versen de ölçüm yapılmaz. Liste her oyunu içermez.
- Ölçümü Intel'in [PresentMon](https://github.com/GameTechDev/PresentMon) aracı yapar (MIT lisansı, `tools` klasöründe). Oyunun içine girmez, ama her hile korumasının bunu kabul edeceği garanti değildir.

Program internete yalnızca ping için (modem, 1.1.1.1, 8.8.8.8) ve sen hız testini başlatınca (Cloudflare) bağlanır. Ayarlar, oyun raporları ve hata günlüğü `%APPDATA%\Nabiz` klasöründedir.

## Derleme

.NET 10 SDK gerekir.

```powershell
dotnet test --project tests/Nabiz.Core.Tests
dotnet publish src/Nabiz.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
```

Kurulum dosyasını üretmek için (Inno Setup 6 gerekir):

```powershell
powershell -ExecutionPolicy Bypass -File scripts\paketle.ps1
```

Sonuç `cikti` klasöründedir.

## Denenmedi

- AMD ve Intel ekran kartları, dizüstüler
- PawnIO ile işlemci sıcaklığı, yönetici modu ve yönetici başlangıç görevi
- Kurulum programı ve kaldırma
- Microsoft Store (UWP) oyunlarının tanınması
- Minecraft gibi OpenGL oyunlarında ve hile korumalı oyunlarda FPS
- Wi-Fi'ı kapatıp açma, uykudan uyanma

## Lisans ve sorumluluk

Nabız [MIT lisansıyla](LICENSE) dağıtılır. Olduğu gibi sunulur, garanti verilmez; kullanımından doğabilecek zararlardan yazarı sorumlu tutulamaz. Kullanılan parçaların lisansları [lisanslar](lisanslar/UCUNCU-TARAF.txt) klasöründedir.
