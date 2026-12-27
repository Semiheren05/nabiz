# Nabız

İnternet gecikmesini, sıcaklıkları ve oyunlardaki FPS'i canlı gösteren ücretsiz Windows programı. Bağlantı bozulduğunda sorunun Wi-Fi'da mı, sağlayıcıda mı olduğunu, oyun takıldığında da olası nedenini söyler.

![Nabız ana ekranı](gorseller/genel.png)

Oyunun üstünde duran küçük gösterge:

![Oyun göstergesi](gorseller/gosterge.png)

## İndir ve kur

1. [Son sürümü aç](https://github.com/Semiheren05/nabiz/releases/latest) ve `NabizKurulum-….exe` dosyasını indir.
2. Dosyaya çift tıkla, yönetici onayını ver ve **Kur** de.

64 bit Windows 10 (22H2) ya da Windows 11 gerekir. Başka bir şey kurman gerekmez.

**"Windows bilgisayarınızı korudu" uyarısı:** Program ücretli bir sertifikayla imzalanmadığı için Windows yayımcıyı tanımaz. Dosyayı bu sayfadan indirdiysen **Ek bilgi → Yine de çalıştır** ile devam edebilirsin. Dosyanın değişmediğini görmek istersen PowerShell'deki `Get-FileHash` sonucunu sürüm sayfasındaki SHA-256 değeriyle karşılaştır.

- **Güncelleme:** Nabız günde bir kez yeni sürüm var mı diye bakar ve haber verir, kendisi bir şey indirmez. Yeni kurulum dosyasını eskisinin üzerine kur; ayarların ve raporların kalır.
- **Kaldırma:** **Windows Ayarları → Uygulamalar → Yüklü uygulamalar → Nabız → Kaldır**. Ayarlarının, raporlarının ve FPS izninin silinip silinmeyeceği ayrı ayrı sorulur.

## Kullanım

- `Ctrl+Shift+M` küçük göstergeyi açıp kapatır. Kısayolu, göstergedeki değerleri ve uyarı sınırlarını **Ayarlar** sekmesinden değiştirebilirsin.
- Sayfalar soldaki raydadır. Üstteki nabız çizgisinde her atış bir saniyelik gecikmedir; gecikme arttıkça büyür, sorun olunca kırmızıya döner.
- Genel sekmesinde bir göstergeye tıklayınca son 5 dakikanın grafiği açılır. Ekran kartında dış halka sıcaklık, iç halka doluluktur.
- Rengi **Ayarlar → Tema** bölümünden değiştirebilirsin: Gece, Kor, Derin mor, Siyah ve Gündüz.
- Oyun göstergesinin biçimini **Ayarlar → Biçim** ile seçersin: Hap, Tek kadran, Kart ya da Sade. Tek kadranda halkalar dıştan içe seçtiğin değerlerin sırasıyla durur; trafiğe ve "neyin sınırladığı" yazısına yer yoktur.
- **Boyut** ile yarısına kadar küçültüp iki katına kadar büyütebilirsin; göstergeyi taşırken fare tekerleği de aynı işi yapar.
- Pencereyi kapatınca program saatin yanında çalışmaya devam eder. Çıkmak için simgeye sağ tıkla → **Çıkış**.
- Gösterge oyunda görünmüyorsa oyunu çerçevesiz pencere moduna al.
- İşlemci sıcaklığı için [PawnIO](https://pawnio.eu) sürücüsü ve yönetici izni gerekir. Bazı oyunların hile korumaları bu tür sürücülerden rahatsız olabilir.

## Oyunlar

![Oyun raporu](gorseller/oyunlar.png)

**Ayarlar → Oyun** bölümünden **FPS ölçümünü aç** dersen Nabız oyunda FPS'i gösterir, takılmaların olası nedenini bulur ve oyun bitince **Oyunlar** sekmesine rapor yazar.

- Ekranı kaplayan oyunlar kendiliğinden tanınır. Yanlış tanırsa **Bu bir oyun** ya da **Bu oyun değil** düğmesini kullan.
- Üç saniyeye kadar süren yükleme donmaları takılma sayılabilir. Bir süre düşüp toparlanan FPS, "FPS düştü" diye ayrıca yazılır.
- FPS 1-2 saniye geriden gelir. 2 dakikadan kısa oyunların raporu tutulmaz.
- Nedenler olasılıktır; emin olunamıyorsa "Neden belli değil" yazar.
- Hesabın bir kez Windows'un "Performans Günlüğü Kullanıcıları" grubuna eklenir ve oturumu kapatıp açman gerekir. Bundan sonra hesabınla çalışan her program bu kayıtları okuyabilir. İzni aynı yerden geri alabilirsin.
- CS2, Valorant ve FiveM gibi bilinen hile korumalı oyunlar açıkken FPS ölçümü durur. İstersen **Bu bir oyun** ile tek tek izin verebilirsin. Liste her oyunu içermez.
- FACEIT ya da Riot Vanguard çalışırken Nabız öteki programlara hiç bakmaz: FPS ölçümü durur, Programlar sayfası boşalır. Yine de korumanın hiçbir izleme programına tepki vermeyeceği garanti değildir; bu tür maçlarda en güvenlisi Nabız'ı kapatmaktır.
- Ölçümü Intel'in [PresentMon](https://github.com/GameTechDev/PresentMon) aracı yapar (MIT lisansı, `tools` klasöründe). Oyunun içine girmez, ama her hile korumasının bunu kabul edeceği garanti değildir.

## Gizlilik

Nabız internete yalnızca şunlar için bağlanır:

- Gecikmeyi ölçmek için modemine, 1.1.1.1 ve 8.8.8.8 adreslerine ping atar.
- Günde bir kez GitHub'dan son sürüm numarasını okur. **Ayarlar → Güncelleme** bölümünden kapatabilirsin.
- Hız testini sen başlatınca Cloudflare'e bağlanır.

Ayarların, oyun raporların ve hata günlüğü yalnızca bilgisayarında, `%APPDATA%\Nabiz` klasöründe durur.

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
- Windows 10 ve başka bilgisayarlar: kurulum, güncelleme ve kaldırma yalnızca bir Windows 11 bilgisayarda denendi
- Oyun sürerken güncelleme
- PawnIO ile işlemci sıcaklığı
- Microsoft Store (UWP) oyunlarının tanınması
- Minecraft gibi OpenGL oyunlarında FPS (Path of Exile 2 ve Counter-Strike 2 ile denendi)
- Wi-Fi'ı kapatıp açma, uykudan uyanma

## Lisans ve sorumluluk

Nabız [MIT lisansıyla](LICENSE) dağıtılır. Olduğu gibi sunulur, garanti verilmez; kullanımından doğabilecek zararlardan yazarı sorumlu tutulamaz. Kullanılan parçaların lisansları [lisanslar](lisanslar/UCUNCU-TARAF.txt) klasöründedir.
