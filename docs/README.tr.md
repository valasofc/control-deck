<div align="center">

<img src="images/icon.png" width="72" alt="">

# Control Deck

**Eski tabletinizi veya telefonunuzu Windows bilgisayarınız için bir kontrol paneline dönüştürün.**

[English](../README.md) · [فارسی](README.fa.md) &lrm;·&lrm; [العربية](README.ar.md) · **Türkçe** · [Deutsch](README.de.md) · [Español](README.es.md)

### [⬇ ControlDeckSetup.exe dosyasını indir](https://github.com/valasofc/control-deck/releases/latest/download/ControlDeckSetup.exe)

<img src="images/demo.gif" width="760" alt="Tablette panel">

</div>

## Hikâyesi

iOS 9'dan ileri gidemeyen eski bir iPad'im vardı. Yeni uygulamalar artık üzerinde çalışmıyordu ve neredeyse kullanılamaz hâldeydi. Ama ekranı ve dokunması hâlâ iyiydi ve onu yeniden kullanmayı hep istedim.

Böylece bilgisayarımın kontrol paneli oldu: uygulamalarımı açıyor, bilgisayarın ne kadar meşgul olduğunu gösteriyor ve notlarımı hatırlatıyor. Bu kadar eski bir tablette akıcı çalışması gerektiği için panel çok hafif; diğer telefon ve tabletlerde de aynı şekilde iyi çalışıyor.

Çekmecenizde eski bir tablet varsa bu proje tam size göre.

## Neler yapar

| Sayfa | |
|---|---|
| **Apps** | Uygulama, klasör, dosya, web sitesi veya bir uygulama grubunu tek dokunuşla açar. Sayfa başına 12, 16 veya 20. |
| **Yan panel** | Saat, pil, işlemci, ekran kartı, bellek, ağ hızı, parlaklık, ses, ekran görüntüsü ve kilit. Bölümleri ve sıralarını siz seçersiniz. |
| **Notes** | Bilgisayarda `Ctrl` + `Alt` + `N` ile yazın, cihazda işaretleyin. Hatırlatıcılar cihazda çalar. |
| **Tools** | Odak zamanlayıcısı, dokunmatik yüzey ve tuşlar, cihaz ile bilgisayar arasında metin aktarımı. |
| **Files** | Bilgisayardan PDF, fotoğraf veya herhangi bir dosya gönderin ve cihazda açın. |
| **System** | İşlemci, ekran kartı, bellek ve ağ için canlı grafikler. |
| **Manage** | En çok bellek kullanan uygulamaları görün ve kapatın. Sleep ve Restart. |
| **Games** | XOX, 2048, Yılan ve Hafıza. Yalnızca cihazda çalışır. |
| **Claude** | Claude Code plan sınırları ve kullanılan token sayısı. Varsayılan olarak kapalıdır. |

Ayrıca: 12 tema, 10 saat görünümü, beş takvim (Miladi, İran, Hicri, İbrani, Budist), düşük pil, ısı ve dolu bellek uyarıları, ayarları dışa ve içe aktarma. Programın ve panelin dili İngilizcedir.

<table>
<tr><td width="50%"><img src="images/notes.png" alt="Notlar"></td><td width="50%"><img src="images/tools.png" alt="Araçlar"></td></tr>
<tr><td width="50%"><img src="images/system.png" alt="Sistem"></td><td width="50%"><img src="images/clock.png" alt="Büyük saat"></td></tr>
<tr><td width="50%"><img src="images/games.png" alt="Oyunlar"></td><td width="50%"><img src="images/program.png" alt="Bilgisayardaki program"></td></tr>
</table>

## Kurulum

**Gerekenler:** Windows 10 veya 11 yüklü 64 bit bir bilgisayar ve aynı ağda, tarayıcısı olan dokunmatik bir cihaz. Geri kalan her şey kurulum dosyasındadır; cihaza hiçbir şey kurulmaz.

1. [ControlDeckSetup.exe](https://github.com/valasofc/control-deck/releases/latest/download/ControlDeckSetup.exe) dosyasını indirip çalıştırın.
2. Dosya dijital olarak imzalı değildir, bu yüzden Windows *Windows protected your PC* uyarısını gösterebilir. **More info**, ardından **Run anyway** seçin. Önce dosyanın SHA-256 değerini [sürüm sayfasındakiyle](https://github.com/valasofc/control-deck/releases/latest) karşılaştırabilirsiniz.
3. **Let devices on my Wi-Fi connect** seçeneğini açık bırakın. Windows, kendi ağınız için bir güvenlik duvarı kuralı eklemek üzere bir kez onay ister.
4. Programdaki kodu cihazınızla tarayın veya adresi tarayıcısına yazın.
5. Programda görünen PIN'i girin.
6. Uygulama gibi görünmesi için:
   - **iPad ve iPhone:** Safari'de Share, ardından *Add to Home Screen*.
   - **Android:** Chrome'da ⋮ menüsü, ardından *Add to Home screen*.

**Güncelleme:** yeni kurulum dosyasını çalıştırıp **Update** seçin. Uygulamalarınız, notlarınız ve PIN'iniz korunur.

**Başka bir bilgisayar:** General sayfasındaki **Export** ve **Import** seçeneklerini kullanın. PIN dosyada yer almaz.

**Kaldırma:** Windows ayarlarındaki *Installed apps* bölümünden veya General sayfasından.

## Güvenlik

- **Yalnızca ev ağı için.** Yerel ağınızın dışındaki cihazlar reddedilir. Yönlendiricinizde bu portu açmayın: bağlantı `http` üzerindendir ve şifreli değildir, bu nedenle herkese açık Wi-Fi ağlarında da kullanmayın.
- **PIN'inizi bilen herkes bilgisayarı kontrol edebilir.** En az 6 haneli bir PIN kullanın. 5 yanlış denemeden sonra cihaz 5 dakika beklemek zorundadır.
- **Verileriniz sizde kalır.** Hesap, reklam ve izleme yoktur. Notlar ve ayarlar bilgisayarınızda kalır. İsteğe bağlı Claude sayfası kendi Claude Code oturumunuzu kullanır.

## Bilmekte fayda var

- Windows 11'de ve iOS 9.3.6 yüklü bir iPad'de denendi. Windows 10 için de tasarlandı ancak **orada henüz denenmedi**; sonucu [bana bildirin](https://github.com/valasofc/control-deck/issues).
- Ekran kartı kullanımı ve sıcaklığı için NVIDIA kart gerekir.
- Bazı harici monitörler Windows'un parlaklığı değiştirmesine izin vermez; bu durumda çubuk gizlenir.

**Panel açılmıyor mu?** İkisinin aynı ağda olduğunu, programda *Panel is on* yazdığını ve Connect sayfasında güvenlik duvarı uyarısı olmadığını kontrol edin. Misafir Wi-Fi ağları genellikle cihazları birbirinden ayırır.

## Ne kadar hafif?

1.2.3 sürümüyle bir Windows 11 dizüstünde ölçüldü: program ve sunucusu başlangıçtan sonra birlikte yaklaşık 59 MB bellek kullanır, sayfa yaklaşık 32 KB'tır. Yaklaşık 40 MB'lık yardımcı bölüm yalnızca panel kullanılırken çalışır ve 3 dakika sonra kapanır.

## Kaynaktan derleme

Olağan klasöründe kurulu 64 bit [Node.js](https://nodejs.org) 26 gerekir. C# derleyicisi Windows'un parçasıdır; başka paket gerekmez.

```powershell
powershell -ExecutionPolicy Bypass -File app\package.ps1
```

Her sürümdeki değişiklikler [değişiklik günlüğünde](../CHANGELOG.md) (İngilizce).

## Lisans

[MIT](../LICENSE) © 2026 Valas. Telif hakkı bildirimi korunduğu sürece kullanmak, değiştirmek ve paylaşmak serbesttir.

Kurulum dosyası ayrıca [Node.js](../app/node-license.txt) ve Saber Rastikerdar'ın [Vazirmatn](https://github.com/rastikerdar/vazirmatn) yazı tipini ([SIL OFL](../app/vazirmatn-license.txt)) içerir; yazı tipinin satır konumu eski Safari sürümleri için değiştirilmiştir. Ürün adları ve logoları sahiplerine aittir; bu projenin onlarla bağlantısı yoktur.
